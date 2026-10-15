using System.Text.Json;
using NetMeter.Core.Settings;

namespace NetMeter.Core.Settings;

/// <summary>
/// Persists settings as JSON under the user's roaming application data folder.
/// </summary>
/// <remarks>
/// Writes go to a temporary file first and are then moved over the real file. That keeps
/// the settings from ending up half-written (an empty file) if the process dies mid-save.
/// </remarks>
public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _path;

    /// <summary>Creates a store backed by <paramref name="path"/>.</summary>
    public JsonSettingsStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    /// <inheritdoc />
    public NetMeterSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new NetMeterSettings().Normalize();
            }

            var json = File.ReadAllText(_path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new NetMeterSettings().Normalize();
            }

            var loaded = JsonSerializer.Deserialize<NetMeterSettings>(json, SerializerOptions);
            return (loaded ?? new NetMeterSettings()).Normalize();
        }
        catch (JsonException)
        {
            return new NetMeterSettings().Normalize();
        }
        catch (IOException)
        {
            return new NetMeterSettings().Normalize();
        }
        catch (UnauthorizedAccessException)
        {
            return new NetMeterSettings().Normalize();
        }
    }

    /// <inheritdoc />
    public void Save(NetMeterSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var payload = JsonSerializer.Serialize(settings, SerializerOptions);
        var temporaryPath = _path + ".tmp";

        File.WriteAllText(temporaryPath, payload);

        try
        {
            File.Move(temporaryPath, _path, overwrite: true);
        }
        catch (IOException)
        {
            // Some anti-virus or backup tools hold the file briefly; retry once before giving up.
            Thread.Sleep(50);
            if (File.Exists(temporaryPath))
            {
                File.Move(temporaryPath, _path, overwrite: true);
            }
        }
    }

    /// <summary>The full path of the JSON file this store reads and writes.</summary>
    public string FilePath => _path;
}
