using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace NetMeter.Data.History;

/// <summary>Creates ready-to-use <see cref="TrafficDbContext"/> instances.</summary>
public static class TrafficDbContextFactory
{
    /// <summary>
    /// Creates a context backed by the SQLite database at <paramref name="databasePath"/>,
    /// creating the containing folder if needed.
    /// </summary>
    public static TrafficDbContext Create(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var fullPath = Path.GetFullPath(databasePath);

        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            // Allow the connection to be shared between the sampling monitor and the UI.
            Pooling = true,
        }.ToString();

        var options = new DbContextOptionsBuilder<TrafficDbContext>()
            .UseSqlite(connectionString)
            .Options;

        return new TrafficDbContext(options);
    }
}
