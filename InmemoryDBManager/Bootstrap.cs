using System;
using System.Runtime.InteropServices;
using InmemoryDBManager.db;
using Microsoft.Extensions.DependencyInjection;

namespace InmemoryDBManager;

public static class Bootstrap
{
    private static ServiceProvider? _provider;

    // Swift から最初に呼ぶ関数
    [UnmanagedCallersOnly(EntryPoint = "InitInMemoryDb")]
    public static void Init()
    {
        if (_provider != null) return; // 既に初期化済み

        var services = new ServiceCollection();

        // --- ここで DB 関連サービス登録 ---
        services.AddSingleton<IDatabase, InMemoryDatabase>();
        _provider = services.BuildServiceProvider();
    }

    internal static IServiceProvider Provider =>
        _provider ?? throw new InvalidOperationException("ライブラリが初期化されていません。");
}