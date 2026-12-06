using NetMeter.Core.History;
using NetMeter.Data.History;

namespace NetMeter.App.Tests;

/// <summary>
/// Exercises the SQLite store against a real database file.
/// </summary>
/// <remarks>
/// The data layer had no automated coverage at all, which is why the stored per-minute
/// maxima could sit unread for months without anything noticing. A LINQ query that does
/// not translate is a runtime failure on somebody's machine rather than a failing test,
/// so the aggregates are checked against an actual file rather than a fake.
/// <para>
/// Each test gets its own database in a temp folder, deleted afterwards, so they do not
/// interfere with each other or with the app's real history.
/// </para>
/// </remarks>
public sealed class TrafficHistoryStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "netmeter-store-" + Guid.NewGuid().ToString("N"));

    private readonly TrafficDbContext _context;
    private readonly TrafficHistoryStore _store;

    public TrafficHistoryStoreTests()
    {
        Directory.CreateDirectory(_directory);

        _context = TrafficDbContextFactory.Create(Path.Combine(_directory, "traffic.db"));
        _store = new TrafficHistoryStore(_context);

        _store.InitializeAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        _context.Dispose();

        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp folder is not worth failing a test over.
        }
    }

    private static DateTimeOffset At(int hour, int minute = 0) =>
        new(2026, 10, 16, hour, minute, 0, TimeSpan.Zero);

    private static TrafficBucket Bucket(
        DateTimeOffset minute,
        long received,
        long sent,
        double maxReceivedBps = 0,
        double maxSentBps = 0) =>
        new(minute, received, sent, maxReceivedBps, maxSentBps, 0, 0);

    private Task Record(string scope, params TrafficBucket[] buckets)
    {
        foreach (var bucket in buckets)
        {
            _store.UpsertBucketAsync(scope, bucket).GetAwaiter().GetResult();
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task The_peak_is_the_fastest_stored_minute()
    {
        await Record("wifi", Bucket(At(9, 0), 1_000, 2_000, 400_000, 90_000),
                              Bucket(At(9, 1), 1_000, 2_000, 250_000, 900_000),
                              Bucket(At(9, 2), 1_000, 2_000, 800_000, 120_000));

        var peak = await _store.GetPeakRatesAsync("wifi", At(0), At(23, 59));

        Assert.Equal(800_000, peak.MaxReceivedBps, 3);
        Assert.Equal(900_000, peak.MaxSentBps, 3);
        Assert.True(peak.HasAny);
    }

    [Fact]
    public async Task An_empty_range_reports_no_peak_rather_than_zero_or_null()
    {
        var peak = await _store.GetPeakRatesAsync("wifi", At(0), At(23, 59));

        Assert.False(peak.HasAny);
        Assert.Equal(0, peak.MaxReceivedBps);
        Assert.Equal(0, peak.MaxSentBps);
    }

    [Fact]
    public async Task The_peak_ignores_minutes_outside_the_range()
    {
        await Record("wifi", Bucket(At(2, 0), 1_000, 1_000, 5_000_000, 5_000_000),
                              Bucket(At(10, 0), 1_000, 1_000, 700_000, 300_000));

        // The 5 MB/s minute is at 02:00 and must not count towards a window from 09:00.
        var peak = await _store.GetPeakRatesAsync("wifi", At(9), At(11));

        Assert.Equal(700_000, peak.MaxReceivedBps, 3);
        Assert.Equal(300_000, peak.MaxSentBps, 3);
    }

    [Fact]
    public async Task The_peak_is_scoped_to_one_adapter()
    {
        await Record("wifi", Bucket(At(10, 0), 1_000, 1_000, 100_000, 100_000));
        await Record("ethernet", Bucket(At(10, 0), 1_000, 1_000, 9_000_000, 9_000_000));

        var wifi = await _store.GetPeakRatesAsync("wifi", At(0), At(23, 59));
        var ethernet = await _store.GetPeakRatesAsync("ethernet", At(0), At(23, 59));

        Assert.Equal(100_000, wifi.MaxReceivedBps, 3);
        Assert.Equal(9_000_000, ethernet.MaxReceivedBps, 3);
    }

    [Fact]
    public async Task A_revised_minute_replaces_the_earlier_figures()
    {
        // The monitor rewrites a minute as more samples land in it, so a peak recorded
        // first can go down as well as up. Reading the peak must reflect what is stored
        // now, not the first value ever written.
        var minute = At(11, 0);

        await Record("wifi", Bucket(minute, 1_000, 1_000, 9_000_000, 9_000_000));
        await Record("wifi", Bucket(minute, 1_500, 1_500, 2_000_000, 1_000_000));

        var peak = await _store.GetPeakRatesAsync("wifi", At(0), At(23, 59));

        Assert.Equal(2_000_000, peak.MaxReceivedBps, 3);
        Assert.Equal(1_000_000, peak.MaxSentBps, 3);
    }

    [Fact]
    public async Task Totals_and_the_peak_agree_about_the_same_day()
    {
        await Record("wifi", Bucket(At(9, 0), 1_000_000, 2_000_000, 300_000, 150_000),
                              Bucket(At(9, 1), 3_000_000, 4_000_000, 900_000, 450_000));

        var totals = await _store.GetTotalsAsync("wifi", At(0), At(23, 59));
        var daily = await _store.GetDailyTotalsAsync("wifi", At(0), At(23, 59), TimeSpan.Zero);
        var peak = await _store.GetPeakRatesAsync("wifi", At(0), At(23, 59));

        Assert.Equal(4_000_000, totals.BytesReceived);
        Assert.Equal(6_000_000, totals.BytesSent);
        Assert.Equal(totals.BytesReceived, Assert.Single(daily).BytesReceived);

        // The peak is a rate, so it is not bounded by the day's byte total; it is simply
        // the fastest of the recorded minutes and must be at least the mean of the day.
        Assert.Equal(900_000, peak.MaxReceivedBps, 3);
        Assert.True(peak.MaxReceivedBps > 0);
    }

    [Fact]
    public async Task Pruning_removes_old_minutes_and_leaves_the_rest()
    {
        await Record("wifi", Bucket(At(1, 0), 100, 100, 10, 10),
                              Bucket(At(20, 0), 200, 200, 20, 20));

        var removed = await _store.PruneAsync(At(12));

        Assert.Equal(1, removed);

        var peak = await _store.GetPeakRatesAsync("wifi", At(0), At(23, 59));

        Assert.Equal(20, peak.MaxReceivedBps, 3);
    }

    [Fact]
    public async Task A_store_can_be_reopened_over_the_same_file()
    {
        await Record("wifi", Bucket(At(10, 0), 1_000, 1_000, 555_000, 666_000));

        // The app reopens its history on every launch, so whatever it needs has to survive
        // the context being thrown away and the schema already existing.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _context.Dispose();

        using var reopenedContext = TrafficDbContextFactory.Create(Path.Combine(_directory, "traffic.db"));
        var reopened = new TrafficHistoryStore(reopenedContext);

        await reopened.InitializeAsync();

        var peak = await reopened.GetPeakRatesAsync("wifi", At(0), At(23, 59));

        Assert.Equal(555_000, peak.MaxReceivedBps, 3);
        Assert.Equal(666_000, peak.MaxSentBps, 3);
    }

    [Fact]
    public async Task Daily_totals_follow_the_day_boundary_offset()
    {
        // Two buckets on the same UTC day that fall on different days at UTC+6: 05:00
        // UTC is 11:00 local on the 16th, and 20:00 UTC is 02:00 local on the 17th — so
        // grouping by the offset must split them, with each day starting at local
        // midnight expressed in UTC (18:00 the evening before).
        await Record("wifi", Bucket(At(5, 0), 100, 0), Bucket(At(20, 0), 200, 0));

        var daily = await _store.GetDailyTotalsAsync("wifi", At(0), At(23, 59), TimeSpan.FromHours(6));

        Assert.Equal(2, daily.Count);
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 18, 0, 0, TimeSpan.Zero), daily[0].PeriodStartUtc);
        Assert.Equal(100, daily[0].BytesReceived);
        Assert.Equal(new DateTimeOffset(2026, 10, 16, 18, 0, 0, TimeSpan.Zero), daily[1].PeriodStartUtc);
        Assert.Equal(200, daily[1].BytesReceived);
    }

    [Fact]
    public async Task Daily_totals_still_group_by_utc_when_the_offset_is_zero()
    {
        await Record("wifi", Bucket(At(5, 0), 100, 0), Bucket(At(20, 0), 200, 0));

        var daily = await _store.GetDailyTotalsAsync("wifi", At(0), At(23, 59), TimeSpan.Zero);

        var day = Assert.Single(daily);
        Assert.Equal(new DateTimeOffset(2026, 10, 16, 0, 0, 0, TimeSpan.Zero), day.PeriodStartUtc);
        Assert.Equal(300, day.BytesReceived);
    }

    [Fact]
    public async Task Opening_an_older_database_heals_its_duplicate_minutes()
    {
        // A database from an older build: a plain index, and two rows for one minute —
        // the damage the store's old read-then-write race could do, double-counted by
        // every total from then on. Built by hand, because the store itself can no
        // longer produce it.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _context.Dispose();

        var path = Path.Combine(_directory, "legacy.db");

        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path}"))
        {
            connection.Open();

            using var schema = connection.CreateCommand();
            schema.CommandText =
                """
                CREATE TABLE TrafficBuckets (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ScopeId TEXT NOT NULL,
                    MinuteUtcMs INTEGER NOT NULL,
                    BytesReceived INTEGER NOT NULL,
                    BytesSent INTEGER NOT NULL,
                    MaxReceivedBps REAL NOT NULL,
                    MaxSentBps REAL NOT NULL,
                    AverageReceivedBps REAL NOT NULL,
                    AverageSentBps REAL NOT NULL
                );
                CREATE INDEX IX_TrafficBuckets_ScopeId_MinuteUtcMs
                    ON TrafficBuckets (ScopeId, MinuteUtcMs);
                INSERT INTO TrafficBuckets
                    (ScopeId, MinuteUtcMs, BytesReceived, BytesSent, MaxReceivedBps, MaxSentBps, AverageReceivedBps, AverageSentBps)
                VALUES
                    ('wifi', 1799136000000, 100, 0, 1, 1, 1, 1),
                    ('wifi', 1799136000000, 100, 0, 1, 1, 1, 1);
                """;
            schema.ExecuteNonQuery();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        using var upgradedContext = TrafficDbContextFactory.Create(path);
        var upgraded = new TrafficHistoryStore(upgradedContext);

        await upgraded.InitializeAsync();

        var totals = await upgraded.GetTotalsAsync(
            "wifi", DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

        // The duplicate minute counts once, not twice.
        Assert.Equal(100, totals.BytesReceived);
    }
}