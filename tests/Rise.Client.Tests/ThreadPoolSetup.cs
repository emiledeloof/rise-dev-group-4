using System.Runtime.CompilerServices;

namespace Rise.Client;

/// <summary>
/// the sync WaitFor* and Click calls of bUnit block a thread pool thread each, with many tests in parallel on a busy CI
/// runner the pool starves and the renderer never gets to check the wait condition before the timeout (as bUnit advises)
/// </summary>
internal static class ThreadPoolSetup
{
    [ModuleInitializer]
    internal static void RaiseMinThreads()
    {
        ThreadPool.GetMinThreads(out var workers, out var io);
        ThreadPool.SetMinThreads(Math.Max(workers, Environment.ProcessorCount * 4), io);
    }
}
