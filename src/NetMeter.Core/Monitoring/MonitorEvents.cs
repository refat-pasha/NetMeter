using NetMeter.Core.History;
using NetMeter.Core.Models;
using NetMeter.Core.Networking;
using NetMeter.Core.Settings;

namespace NetMeter.Core.Monitoring;

/// <summary>Raised every time the monitor samples the network.</summary>
/// <param name="OccurredAtUtc">When the sample was taken.</param>
/// <param name="ScopeId">Interface the sample is for, or the aggregate id.</param>
/// <param name="ScopeName">Display name of that scope.</param>
/// <param name="Rates">Live download and upload speeds.</param>
/// <param name="PerInterface">Per-interface readings, for the interface picker.</param>
public sealed record TrafficTick(
    DateTimeOffset OccurredAtUtc,
    string ScopeId,
    string ScopeName,
    TrafficRates Rates,
    IReadOnlyList<InterfaceTraffic> PerInterface);

/// <summary>Raised when a daily or monthly download allowance is passed.</summary>
/// <param name="Period">Which allowance was exceeded.</param>
/// <param name="PeriodStartUtc">Start of the period the total covers.</param>
/// <param name="BytesReceived">Total downloaded in the period.</param>
/// <param name="QuotaBytes">The allowance that was exceeded.</param>
public sealed record QuotaAlert(
    QuotaPeriod Period,
    DateTimeOffset PeriodStartUtc,
    long BytesReceived,
    long QuotaBytes);

/// <summary>
/// Raised when part of a sample fails, so the UI can surface it without crashing.
/// </summary>
/// <param name="Operation">What was being attempted.</param>
/// <param name="Failure">What went wrong.</param>
public sealed record MonitorFault(string Operation, Exception Failure);
