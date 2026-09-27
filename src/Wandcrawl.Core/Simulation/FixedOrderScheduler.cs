using System.Runtime.ExceptionServices;

namespace Wandcrawl.Core.Simulation;

/// <summary>
/// The deterministic scheduler for parallel simulation work (ADR 0002). <see cref="Run"/> runs
/// items 0..count-1, each exactly once, and returns only when all are done. The caller and the
/// workers take items in index order as they come free, so a slow or preempted thread holds back
/// only the item it is running. Callers must give it items that touch disjoint state, so the result
/// is the same as running them one by one, whichever thread runs which item. With one worker
/// everything runs inline on the caller. <see cref="Start"/> hands items to the workers alone while
/// the caller does other work, which must touch nothing the items touch, until <see cref="Finish"/>.
/// </summary>
public sealed class FixedOrderScheduler : IDisposable
{
    // Spins of a waiting worker before it sleeps: enough to catch the next Run of the same tick or
    // frame, short enough to sleep between frames even at 320 Hz.
    private const int SpinsBeforeSleep = 200;

    /// <summary>Most items one Run hands out; a larger Run runs on the caller alone.</summary>
    public const int MaxItems = ushort.MaxValue;

    private readonly Thread[] _threads;
    private readonly SemaphoreSlim[] _wake;
    private readonly int[] _asleep;
    private Action<int>? _work;
    private int _count;
    private int _done;

    // The Run in the high 32 bits, its item count in the next 16 and the next item in the low 16,
    // changed together, so a thread still finishing one Run can never take an item of the next,
    // nor take one of this Run against the next one's count.
    private long _cursor;
    private Exception? _failure;
    private volatile bool _stopping;
    private bool _started;

    public FixedOrderScheduler(int workers)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(workers);
        Workers = workers;
        _threads = new Thread[workers - 1];
        _wake = new SemaphoreSlim[workers - 1];
        _asleep = new int[workers - 1];
        for (var i = 0; i < _threads.Length; i++)
        {
            var worker = i;
            _wake[i] = new SemaphoreSlim(0);
            _threads[i] = new Thread(() => Loop(worker)) { IsBackground = true, Name = $"sim-worker-{worker + 1}" };
            _threads[i].Start();
        }
    }

    public int Workers { get; }

    public void Run(int count, Action<int> work)
    {
        Start(count, work);
        Finish();
    }

    /// <summary>Starts items 0..count-1 on the workers and returns at once. <see cref="Finish"/> joins in and waits; a later Run or Start finishes it first.</summary>
    public void Start(int count, Action<int> work)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ObjectDisposedException.ThrowIf(_stopping, this);
        Finish();
        if (_threads.Length == 0 || count <= 1 || count > MaxItems)
        {
            for (var i = 0; i < count; i++)
            {
                work(i);
            }

            return;
        }

        (_work, _count, _done, _failure, _started) = (work, count, 0, null, true);
        Interlocked.Exchange(ref _cursor, (((Volatile.Read(ref _cursor) >> 32) + 1) << 32) | ((long)count << 16));
        WakeSleepers();
    }

    /// <summary>Takes the items the workers have not taken yet of the last <see cref="Start"/> and returns once all are done.</summary>
    public void Finish()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        TakeItems(Volatile.Read(ref _cursor) >> 32);
        var spin = default(SpinWait);
        while (Volatile.Read(ref _done) < _count)
        {
            spin.SpinOnce(sleep1Threshold: -1);
        }

        _work = null;
        if (_failure is not null)
        {
            ExceptionDispatchInfo.Throw(_failure);
        }
    }

    public void Dispose()
    {
        if (_stopping)
        {
            return;
        }

        _stopping = true;
        Interlocked.Add(ref _cursor, 1L << 32);
        WakeSleepers();
        foreach (var thread in _threads)
        {
            thread.Join();
        }

        foreach (var wake in _wake)
        {
            wake.Dispose();
        }
    }

    private void WakeSleepers()
    {
        for (var i = 0; i < _asleep.Length; i++)
        {
            if (Interlocked.Exchange(ref _asleep[i], 0) == 1)
            {
                _wake[i].Release();
            }
        }
    }

    private void Loop(int worker)
    {
        var seen = 0L;
        while (true)
        {
            seen = WaitForRun(worker, seen);
            if (_stopping)
            {
                return;
            }

            TakeItems(seen);
        }
    }

    private long WaitForRun(int worker, long seen)
    {
        for (var i = 0; i < SpinsBeforeSleep; i++)
        {
            if (Volatile.Read(ref _cursor) >> 32 != seen)
            {
                return Volatile.Read(ref _cursor) >> 32;
            }

            Thread.SpinWait(20);
        }

        Volatile.Write(ref _asleep[worker], 1);

        // A Run that started while this worker lay down may already have cleared the flag; then it owes a release.
        if (Volatile.Read(ref _cursor) >> 32 == seen || Interlocked.Exchange(ref _asleep[worker], 0) == 0)
        {
            _wake[worker].Wait();
        }

        return Volatile.Read(ref _cursor) >> 32;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "A worker failure is rethrown on the calling thread.")]
    private void TakeItems(long run)
    {
        while (true)
        {
            var cursor = Volatile.Read(ref _cursor);
            var item = (int)(cursor & 0xffff);
            if (cursor >> 32 != run || item >= (int)((cursor >> 16) & 0xffff))
            {
                return;
            }

            if (Interlocked.CompareExchange(ref _cursor, cursor + 1, cursor) != cursor)
            {
                continue;
            }

            try
            {
                _work!(item);
            }
            catch (Exception e)
            {
                Interlocked.CompareExchange(ref _failure, e, null);
            }

            Interlocked.Increment(ref _done);
        }
    }
}
