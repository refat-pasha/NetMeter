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
            // this is the index that matters — and it is unique, because the store's
            // upsert is a read-then-write and one row per (scope, minute) must hold even
            // if two writes ever race. The name is fixed so InitializeAsync can replace
            // the plain index that older databases carry with this one.
            entity.HasIndex(static bucket => new { bucket.ScopeId, bucket.MinuteUtcMs })
                .HasDatabaseName("IX_TrafficBuckets_ScopeId_MinuteUtcMs")
                .IsUnique();
        });

        base.OnModelCreating(modelBuilder);
    }
}
