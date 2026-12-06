using System.Reflection;
using NetMeter.App.Controls;
using NetMeter.Core.History;
using NetMeter.Core.Models;
using NetMeter.Core.Monitoring;
using NetMeter.Core.Networking;
using NetMeter.Core.Settings;

namespace NetMeter.App.Tests;

/// <summary>
/// Checks that the peak card really means "peak today".
/// </summary>
/// <remarks>
/// The card said "peak today" while showing the fastest rate seen since the process
/// started, so restarting the app in the afternoon threw away the day's high-water mark.
/// The per-minute maxima needed to recover it were written to the database all along and
/// never read, so this also covers the read that now exists.
/// </remarks>
[Collection(UiCollection.Name)]
public class PeakCardTests
{
    private static StatBlock PeakCard(Form form)
    {
        foreach (Control child in Descendants(form))
        {
            if (child is StatBlock card && card.Name == "statPeak")
            {
                return card;
            }
        }

        throw new InvalidOperationException("The main window has no statPeak card.");
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;

            foreach (var grandchild in Descendants(child))
            {
                yield return grandchild;
            }
        }
    }

    private static void Pump(Func<bool> until, int timeoutMs = 5_000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);

        while (DateTime.UtcNow < deadline)
        {
            Application.DoEvents();

            if (until())
            {
                Application.DoEvents();
                return;
            }

            Thread.Sleep(20);
        }

        throw new TimeoutException("The peak card never reached the expected value.");
    }

    private static (Forms.MainForm Form, TrafficMonitor Monitor, HistoryTests.FakeHistoryStore Store) Build(
        PeakRates peaks)
    {
        var store = new HistoryTests.FakeHistoryStore { Peaks = peaks };

        // Both zone seams pinned to UTC, so "midnight" in the assertions below is a
        // value the test chose rather than one inherited from the machine's zone.
        var monitor = new TrafficMonitor(
            new NetworkInterfaceProbe(),
            new FakeSettingsStore(),
            store,
            timeZone: TimeZoneInfo.Utc);

        var form = new Forms.MainForm(TimeZoneInfo.Utc);
        form.Attach(monitor, store);

        return (form, monitor, store);
    }

    [Fact]
    public void The_peak_survives_a_restart_because_it_comes_from_history()
    {
        StaRunner.Run(() =>
        {
            // 5 MB/s down and 1 MB/s up were recorded earlier today, before this launch.
            var (form, _, _) = Build(new PeakRates(5 * 1024 * 1024, 1 * 1024 * 1024));

            using (form)
            {
                var card = PeakCard(form);

                Pump(() => card.Value != "—");

                Assert.Equal("5.0 MB/s", card.Value);
                Assert.Equal("fastest download", card.Detail);
            }
        });
    }

    [Fact]
    public void A_day_with_no_recorded_traffic_shows_no_peak()
    {
        StaRunner.Run(() =>
        {
            var (form, _, store) = Build(PeakRates.None);

            using (form)
            {
                var card = PeakCard(form);

                // Wait on the restore having run, not on the card changing. With nothing
                // recorded the card correctly stays on its empty value, so waiting for it
                // to differ would wait forever.
                Pump(() => store.PeakQueries > 0);

                Assert.Equal("—", card.Value);
                Assert.Equal(string.Empty, card.Detail);
            }
        });
    }

    [Fact]
    public void The_store_is_asked_for_todays_peak_and_not_all_of_history()
    {
        StaRunner.Run(() =>
        {
            var (form, _, store) = Build(new PeakRates(1_000_000, 1_000_000));

            using (form)
            {
                Pump(() => store.PeakQueries > 0);

                Assert.True(store.PeakQueries > 0, "The peak was never restored from history.");

                // The window must ask only about today, or a peak from last week would be
                // reported as today's.
                Assert.NotNull(store.PeakFrom);
                Assert.True(
                    store.PeakFrom.Value.UtcDateTime.TimeOfDay == TimeSpan.Zero,
                    $"The peak query started at {store.PeakFrom:O}, not at midnight.");
            }
        });
    }

    /// <summary>A settings store that hands out defaults, since the monitor only reads from it.</summary>
    private sealed class FakeSettingsStore : ISettingsStore
    {
        public NetMeterSettings Load() => new();

        public void Save(NetMeterSettings settings)
        {
        }
    }
}