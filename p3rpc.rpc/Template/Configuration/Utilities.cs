using System.Diagnostics;

namespace p3rpc.rpc.Template.Configuration;

public static class Utilities
{
    public static T TryGetValue<T>(Func<T> getValue, int timeoutMs, int sleepMs, CancellationToken token = default)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeoutMs)
        {
            if (token.IsCancellationRequested)
                return default!;

            try
            {
                return getValue();
            }
            catch
            {
                // External writer (Reloaded-II launcher) may still hold the file lock.
            }

            Thread.Sleep(sleepMs);
        }

        throw new TimeoutException($"Timed out reading configuration after {timeoutMs} ms.");
    }
}
