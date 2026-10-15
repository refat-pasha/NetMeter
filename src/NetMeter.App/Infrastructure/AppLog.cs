namespace NetMeter.App.Infrastructure;

/// <summary>
/// Minimal append-only diagnostics file, so a failure on a user's machine can be read
/// after the fact without any extra tooling.
/// </summary>
internal static class AppLog
{
    private const long MaxLogBytes = 1024 * 1024;
    private static readonly Lock Gate = new();

    public static string Path => AppPaths.LogFile;

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message) => Write("WARN", message, null);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        try
        {
            lock (Gate)
            {
                var folder = System.IO.Path.GetDirectoryName(AppPaths.LogFile);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                TryRoll();

                var text = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}";

                if (exception is not null)
                {
                    text += Environment.NewLine + exception;
                }

                File.AppendAllText(AppPaths.LogFile, text + Environment.NewLine);
            }
        }
        catch (IOException)
        {
            // Logging must never be the reason the app fails.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryRoll()
    {
        var info = new FileInfo(AppPaths.LogFile);
        if (!info.Exists || info.Length < MaxLogBytes)
        {
            return;
        }

        try
        {
            File.Copy(AppPaths.LogFile, AppPaths.LogFile + ".1", overwrite: true);
            File.Delete(AppPaths.LogFile);
        }
        catch (IOException)
        {
            // Let this round keep writing to the same file.
        }
    }
}
