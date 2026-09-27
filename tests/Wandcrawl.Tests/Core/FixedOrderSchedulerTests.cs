using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core;

public class FixedOrderSchedulerTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 7)]
    [InlineData(3, 1)]
    [InlineData(3, 10)]
    [InlineData(4, 100)]
    public void Every_item_runs_exactly_once(int workers, int count)
    {
        using var scheduler = new FixedOrderScheduler(workers);
        for (var round = 0; round < 5; round++)
        {
            var runs = new int[count];

            scheduler.Run(count, i => Interlocked.Increment(ref runs[i]));

            Assert.All(runs, n => Assert.Equal(1, n));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Started_items_are_all_done_once_finished_or_once_the_next_run_begins(int workers)
    {
        using var scheduler = new FixedOrderScheduler(workers);
        var started = new int[50];
        var next = new int[50];

        scheduler.Start(started.Length, i => Interlocked.Increment(ref started[i]));
        scheduler.Run(next.Length, i => next[i] = Volatile.Read(ref started[i]) + started.Sum());
        scheduler.Start(started.Length, i => Interlocked.Increment(ref started[i]));
        scheduler.Finish();
        scheduler.Finish();

        Assert.All(started, n => Assert.Equal(2, n));
        Assert.All(next, n => Assert.Equal(1 + started.Length, n));
    }

    [Fact]
    public void Back_to_back_runs_of_changing_sizes_never_lose_or_repeat_an_item()
    {
        // A worker still leaving one Run must not take an item of the next against the new count.
        using var scheduler = new FixedOrderScheduler(4);
        var wrong = 0;
        for (var round = 0; round < 20000; round++)
        {
            var runs = new int[((round * 7) + (round / 3)) % 40];
            scheduler.Run(runs.Length, i => Interlocked.Increment(ref runs[i]));
            wrong += runs.Count(n => n != 1);
        }

        Assert.Equal(0, wrong);
    }

    [Fact]
    public void Workers_asleep_between_runs_all_wake_for_the_next()
    {
        // Each item waits for every thread to hold one, so a Run completes only if every worker woke.
        const int Workers = 4;
        using var scheduler = new FixedOrderScheduler(Workers);
        using var all = new Barrier(Workers);
        var met = 0;
        for (var round = 0; round < 10; round++)
        {
            Thread.Sleep(20);
            scheduler.Run(Workers, _ =>
            {
                if (all.SignalAndWait(TimeSpan.FromSeconds(1)))
                {
                    Interlocked.Increment(ref met);
                }
            });
        }

        Assert.Equal(10 * Workers, met);
    }

    [Fact]
    public void Worker_failures_surface_on_the_caller()
    {
        using var scheduler = new FixedOrderScheduler(3);

        var error = Assert.Throws<InvalidOperationException>(() => scheduler.Run(9, i =>
        {
            if (i == 4)
            {
                throw new InvalidOperationException("item 4");
            }
        }));

        Assert.Equal("item 4", error.Message);
        scheduler.Run(3, _ => { });
    }

    [Fact]
    public void Disposed_scheduler_refuses_work()
    {
        var scheduler = new FixedOrderScheduler(2);
        scheduler.Dispose();
        scheduler.Dispose();

        Assert.Throws<ObjectDisposedException>(() => scheduler.Run(2, _ => { }));
    }
}
