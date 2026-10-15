using NetMeter.Core.Settings;

namespace NetMeter.Core.Settings;

/// <summary>Loads and saves <see cref="NetMeterSettings"/>.</summary>
public interface ISettingsStore
{
    /// <summary>
    /// Reads the settings file. A missing or corrupt file yields defaults, so a
    /// damaged file never stops the app from starting.
    /// </summary>
    NetMeterSettings Load();

    /// <summary>Writes the settings file, replacing the previous contents atomically.</summary>
    void Save(NetMeterSettings settings);
}
