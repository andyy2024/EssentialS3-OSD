using System;
using System.Collections.Generic;
using System.Threading;

namespace EssentialS3Osd
{
    /// <summary>
    /// Background thread for DDC/CI traffic so the UI never waits on the slow monitor bus.
    /// Writes are coalesced per code (dragging a slider only sends the latest value);
    /// arbitrary jobs (reads) run in order after pending writes.
    /// </summary>
    class DdcWorker : IDisposable
    {
        readonly object gate = new object();
        readonly Dictionary<byte, int> writes = new Dictionary<byte, int>();
        readonly List<byte> writeOrder = new List<byte>();
        readonly Queue<Action> jobs = new Queue<Action>();
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        readonly Thread thread;
        volatile bool stopping;

        public DdcWorker()
        {
            thread = new Thread(Loop) { IsBackground = true, Name = "DDC/CI" };
            thread.Start();
        }

        public void Write(byte code, int value)
        {
            lock (gate)
            {
                if (!writes.ContainsKey(code)) writeOrder.Add(code);
                writes[code] = value;
            }
            signal.Set();
        }

        public void Run(Action job)
        {
            lock (gate) jobs.Enqueue(job);
            signal.Set();
        }

        void Loop()
        {
            while (!stopping)
            {
                signal.WaitOne();
                while (!stopping)
                {
                    bool haveWrite = false;
                    byte code = 0;
                    int value = 0;
                    Action job = null;
                    lock (gate)
                    {
                        if (writeOrder.Count > 0)
                        {
                            code = writeOrder[0];
                            writeOrder.RemoveAt(0);
                            value = writes[code];
                            writes.Remove(code);
                            haveWrite = true;
                        }
                        else if (jobs.Count > 0)
                        {
                            job = jobs.Dequeue();
                        }
                    }
                    try
                    {
                        if (haveWrite) Ddc.Write(code, value);
                        else if (job != null) job();
                        else break;
                    }
                    catch (Exception)
                    {
                        // A flaky bus or a closed window must not kill the worker.
                    }
                }
            }
        }

        public void Dispose()
        {
            stopping = true;
            signal.Set();
        }
    }
}
