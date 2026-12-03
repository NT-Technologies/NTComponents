using System.Runtime.CompilerServices;

namespace NTComponents.Tests;

/// <summary>
///     Raises the thread-pool minimum before any test runs.
/// </summary>
/// <remarks>
///     bUnit's synchronous waits block a pool thread each, and collections run in parallel, so a busy run can use every pool thread
///     while the pool adds new ones only about twice a second. A wait then times out before its check ever runs, which bUnit reports
///     as thread-pool starvation.
/// </remarks>
internal static class ThreadPoolSetup {
    [ModuleInitializer]
    internal static void RaiseMinThreads() {
        ThreadPool.GetMinThreads(out var workers, out var io);
        ThreadPool.SetMinThreads(Math.Max(workers, Environment.ProcessorCount * 4), io);
    }
}
