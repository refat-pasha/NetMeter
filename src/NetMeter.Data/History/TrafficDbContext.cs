using Microsoft.EntityFrameworkCore;
using NetMeter.Core.History;
using NetMeter.Data.History;

namespace NetMeter.Data.History;

/// <summary>EF Core context for the traffic history database.</summary>
public sealed class TrafficDbContext : DbContext
{
    public TrafficDbContext(DbContextOptions<TrafficDbContext> options)
        : base(options)
    {
    }

    public DbSet<TrafficBucketEntity> Buckets => Set<TrafficBucketEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<TrafficBucketEntity>(entity =>
        {
            entity.ToTable("TrafficBuckets");
            entity.HasKey(static bucket => bucket.Id);

            entity.Property(static bucket => bucket.ScopeId)
                .IsRequired()
                .HasMaxLength(64);

            // Every chart and report query filters by scope and walks back in time, so
            // this is the index that matters.
            entity.HasIndex(static bucket => new { bucket.ScopeId, bucket.MinuteUtcMs });
        });

        base.OnModelCreating(modelBuilder);
    }
}
