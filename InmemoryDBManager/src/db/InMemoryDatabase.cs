using System.Collections.Generic;

namespace InmemoryDBManager.db;

using System.Collections.Concurrent;

/// <summary>
/// 極小インメモリ DB インターフェース。  
/// Key は文字列、Value はバイナリ配列として汎用データを格納出来る。
/// </summary>
public interface IDatabase<TKey>

{
    byte[]? Get(TKey key);
    void    Set(TKey key, byte[] value);
    bool    Remove(TKey key);
    void    Clear();
    int     Count { get; }

    /// <summary>現在保持している全エントリを列挙します。</summary>
    IEnumerable<KeyValuePair<TKey, byte[]>> Enumerate();

}

/// <summary>
/// スレッドセーフなインメモリ実装。
/// </summary>
public sealed class InMemoryDatabase<TKey> : IDatabase<TKey>
    where TKey : notnull
{
    private readonly ConcurrentDictionary<TKey, byte[]> _store = new();

    public byte[]? Get(TKey key) =>
        _store.TryGetValue(key, out var val) ? val : null;

    public void Set(TKey key, byte[] value) =>
        _store[key] = value;

    public bool Remove(TKey key) =>
        _store.TryRemove(key, out _);

    public void Clear() => _store.Clear();

    public int Count => _store.Count;
    
    public IEnumerable<KeyValuePair<TKey, byte[]>> Enumerate() => _store;

}