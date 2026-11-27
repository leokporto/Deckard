using Deckard.Infrastructure.Jobs;
using Deckard.Infrastructure.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace Deckard.UnitTests.Jobs;

/// <summary>The scheduler with a fake clock (research R1, R2; US2 scenario 1).</summary>
public sealed class DailyRoutineSchedulerTests : IAsyncDisposable
{
    // 2026-03-15 02:00 in São Paulo (UTC-3).
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 3, 15, 5, 0, 0, TimeSpan.Zero));
    private readonly FakeRunner runner = new();
    private DailyRoutineScheduler? scheduler;

    private sealed class FakeRunner : IDailyRoutineRunner
    {
        private readonly Lock gate = new();
        private readonly List<string> calls = [];

        public bool Busy { get; set; }

        public IReadOnlyList<string> Calls
        {
            get
            {
                lock (gate)
                {
                    return calls.ToList();
                }
            }
        }

        public Task<bool> TryRunAsync(string origin, CancellationToken cancellationToken)
        {
            lock (gate)
            {
                calls.Add(origin);
            }

            return Task.FromResult(!Busy);
        }
    }

    private async Task StartAsync(bool enabled = true)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new RoutineOptions { DailyAt = new TimeOnly(3, 0), SchedulerEnabled = enabled });
        scheduler = new DailyRoutineScheduler(runner, options, time, NullLogger<DailyRoutineScheduler>.Instance);
        await scheduler.StartAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Moves the fake clock and gives the scheduler loop time to react.</summary>
    private async Task AdvanceAsync(TimeSpan by)
    {
        time.Advance(by);
        await Task.Delay(100, TestContext.Current.CancellationToken);
    }

    private async Task WaitForCallsAsync(int count)
    {
        for (var i = 0; i < 50 && runner.Calls.Count < count; i++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Runs_once_at_three_in_the_morning_and_again_the_next_day()
    {
        await StartAsync();

        await AdvanceAsync(TimeSpan.FromMinutes(59));
        runner.Calls.ShouldBeEmpty();

        await AdvanceAsync(TimeSpan.FromSeconds(90));
        await WaitForCallsAsync(1);
        runner.Calls.ShouldBe([DailyRoutine.SchedulerOrigin]);

        await AdvanceAsync(TimeSpan.FromHours(1));
        runner.Calls.Count.ShouldBe(1);

        await AdvanceAsync(TimeSpan.FromHours(23));
        await WaitForCallsAsync(2);
        runner.Calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_busy_routine_is_skipped_without_retry()
    {
        runner.Busy = true;
        await StartAsync();

        await AdvanceAsync(TimeSpan.FromMinutes(59));
        await AdvanceAsync(TimeSpan.FromMinutes(2));
        await WaitForCallsAsync(1);
        await AdvanceAsync(TimeSpan.FromMinutes(5));

        runner.Calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_disabled_scheduler_never_runs()
    {
        await StartAsync(enabled: false);

        await AdvanceAsync(TimeSpan.FromHours(2));

        runner.Calls.ShouldBeEmpty();
    }

    public async ValueTask DisposeAsync()
    {
        if (scheduler is not null)
        {
            await scheduler.StopAsync(CancellationToken.None);
            scheduler.Dispose();
        }
    }
}
