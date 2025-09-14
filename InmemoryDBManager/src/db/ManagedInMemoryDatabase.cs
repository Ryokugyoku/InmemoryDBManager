using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InmemoryDBManager.db;

/// <summary>
/// ・秒単位のデータは 1 分ごとに初期化（ローテーション）<br/>
/// ・分単位のデータはメモリに保持しつつ、JSON ファイルへ自動永続化<br/>
///   – 起動時にロード / 終了時 & 30 秒おきに保存
/// </summary>
public sealed class ManagedInMemoryDatabase : IAsyncDisposable
{
    // -------------------- 内部 DB --------------------
    private IDatabase<PcManageKey> _perSecDb = new InMemoryDatabase<PcManageKey>();
    private readonly IDatabase<PcManageKey> _perMinDb = new InMemoryDatabase<PcManageKey>();

    // -------------------- タイマ --------------------
    private readonly Timer _rotationTimer; // 秒 DB のローテーション
    private readonly Timer _autosaveTimer; // 分 DB の自動保存

    // -------------------- 設定 --------------------
    private const string PersistFile = "perMinDb.json";

    public ManagedInMemoryDatabase()
    {
        // ① 起動時にファイルからロード
        LoadFromFile();

        // ② 秒 DB を 1 分ごとにクリア
        var now = DateTimeOffset.UtcNow;
        var msToNextMinute = 60_000 - (now.Second * 1000 + now.Millisecond);
        _rotationTimer = new Timer(_ => _perSecDb.Clear(),
                                   null, msToNextMinute, 60_000);

        // ③ 分 DB を 30 秒ごとに保存
        _autosaveTimer = new Timer(_ => SaveToFile(),
                                   null, 30_000, 30_000);
    }

    // ---------- 公開 API ----------
    public void SetSec(PcManageKey key, byte[] value) => _perSecDb.Set(key, value);
    public byte[]? GetSec(PcManageKey key)           => _perSecDb.Get(key);

    public void SetMin(PcManageKey key, byte[] value) => _perMinDb.Set(key, value);
    public byte[]? GetMin(PcManageKey key)            => _perMinDb.Get(key);

    // ---------- 永続化 ----------
    private void SaveToFile()
    {
        try
        {
            var dict = new Dictionary<string, string>(_perMinDb.Count);
            foreach (var (k, v) in _perMinDb.Enumerate())             // ★ 変更
                dict[KeyToString(k)] = Convert.ToBase64String(v);
            var json = JsonSerializer.Serialize(dict);
            File.WriteAllText(PersistFile, json, Encoding.UTF8);

        }
        catch
        {
            // ログフレームワーク未導入のため swallow。実運用では出力推奨。
        }
    }

    private void LoadFromFile()
    {
        if (!File.Exists(PersistFile)) return;

        try
        {
            var json = File.ReadAllText(PersistFile, Encoding.UTF8);
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (dict is null) return;

            foreach (var (k, v) in dict)
                _perMinDb.Set(StringToKey(k), Convert.FromBase64String(v));
        }
        catch
        {
            // 壊れたファイルは無視して新規作成
        }
    }

    // ---------- 変換ユーティリティ ----------
    private static string KeyToString(in PcManageKey k)
        => $"{(int)k.ValueType}|{k.TimestampUtc:O}";

    private static PcManageKey StringToKey(string s)
    {
        var parts = s.Split('|');
        return new PcManageKey(
            (EnumValueType)int.Parse(parts[0]),
            DateTime.Parse(parts[1], null,
                System.Globalization.DateTimeStyles.RoundtripKind));
    }

    // _perMinDb 内部の ConcurrentDictionary をリフレクションで取り出して列挙
    private IEnumerable<KeyValuePair<PcManageKey, byte[]>> EnumerateMinDb()
    {
        var field = _perMinDb.GetType()
            .GetField("_store", BindingFlags.NonPublic | BindingFlags.Instance);

        return field?.GetValue(_perMinDb) is ConcurrentDictionary<PcManageKey, byte[]> dict
            ? dict
            : Array.Empty<KeyValuePair<PcManageKey, byte[]>>();
    }

    // ---------- 終了処理 ----------
    public async ValueTask DisposeAsync()
    {
        _rotationTimer.Dispose();
        _autosaveTimer.Dispose();
        SaveToFile(); // 最終保存

        if (_perSecDb is IAsyncDisposable asyncSec)
            await asyncSec.DisposeAsync();
    }
}

// -------------------- キー型 --------------------
public readonly record struct PcManageKey(EnumValueType ValueType, DateTime TimestampUtc);

public enum EnumValueType
{
    CPUUTILIZATION = 1,
    CPUTEMP        = 2,
    GPUUTILIZATION = 3,
    GPUTEMP        = 4,
    MEMORYUSAGE    = 5,
}