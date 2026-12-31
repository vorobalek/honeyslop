using Honeyslop.Data.Entities;
using Honeyslop.Data.Enums;
using Microsoft.EntityFrameworkCore;

namespace Honeyslop.Data;

public sealed partial class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options)
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder
            .UseNpgsql(builder =>
            {
                builder.MigrationsHistoryTable("__ef_migrations_history");
                builder.MigrationsAssembly("Honeyslop.Migrator");
            })
            .UseSnakeCaseNamingConvention();
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder
            .Entity<Entry>()
            .OwnsMany(x => x.ResponseHeaders, builder => builder.ToJson());
        modelBuilder
            .Entity<Entry>()
            .HasIndex(x => x.KeyHash)
            .IsUnique()
            .HasFilter($"status <> {(int)EntryStatus.Expired}");
        modelBuilder
            .Entity<Entry>()
            .ToTable(x => x.HasCheckConstraint(
                "ck_entry_request",
                "num_nulls(method, host, target) = case when for_static then 3 else 0 end"));
        modelBuilder
            .Entity<AbuseReport>()
            .HasIndex(x => x.ClientIp, "ix_abuse_report_client_ip_pending")
            .HasDatabaseName("ix_abuse_report_client_ip_pending")
            .IsUnique()
            .HasFilter($"status = {(int)AbuseReportStatus.Pending}");
        modelBuilder
            .Entity<RequestHoneytoken>()
            .HasOne<RequestRecord>()
            .WithMany()
            .HasForeignKey(x => x.RequestId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<RequestHoneytoken>()
            .HasOne<Honeytoken>()
            .WithMany()
            .HasForeignKey(x => x.HoneytokenId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<EntryHoneytoken>()
            .HasOne<Entry>()
            .WithMany()
            .HasForeignKey(x => x.EntryId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<EntryHoneytoken>()
            .HasOne<Honeytoken>()
            .WithMany()
            .HasForeignKey(x => x.HoneytokenId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder
            .Entity<ResourceLock>()
            .HasData(
                new ResourceLock
                {
                    Name = ResourceLock.DataProtectionKeys
                },
                new ResourceLock
                {
                    Name = ResourceLock.Settings
                });
    }
}