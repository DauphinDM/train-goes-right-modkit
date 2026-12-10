using System;
using System.Collections.Concurrent;
using System.Threading;

namespace TrainGoesRight.ModKit.Core
{
    /// <summary>
    /// Executes work on Unity's main thread for TCP clients.
    /// </summary>
    public sealed class MainThreadDispatcher
    {
        private readonly ConcurrentQueue<Action> _queue = new ConcurrentQueue<Action>();

        public int Pending => _queue.Count;

        public void Process()
        {
            while (_queue.TryDequeue(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    ModKitMod.Instance?.Error("Dispatcher: " + ex);
                }
            }
        }

        public string Invoke(Func<string> action, int timeoutMs = 30000)
        {
            if (action == null)
            {
                return "No action";
            }

            string result = null;
            Exception error = null;
            using var done = new ManualResetEventSlim(false);

            _queue.Enqueue(() =>
            {
                try
                {
                    result = action();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
                finally
                {
                    done.Set();
                }
            });

            if (!done.Wait(timeoutMs))
            {
                return "Timed out waiting for Unity main thread";
            }

            if (error != null)
            {
                return "Error: " + error.Message;
            }

            return result ?? string.Empty;
        }
    }
}
