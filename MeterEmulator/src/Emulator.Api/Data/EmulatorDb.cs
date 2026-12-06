using Microsoft.EntityFrameworkCore;

namespace Emulator.Api.Data;

public class EmulatorDb : DbContext
{
    public EmulatorDb(DbContextOptions<EmulatorDb> options) : base(options) { }

    public DbSet<MeterEntity> Meters => Set<MeterEntity>();
    public DbSet<ProfileRecordEntity> ProfileRecords => Set<ProfileRecordEntity>();
    public DbSet<EventEntity> Events => Set<EventEntity>();
    public DbSet<RequestLogEntity> RequestLog => Set<RequestLogEntity>();
    public DbSet<SettingEntity> Settings => Set<SettingEntity>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<MeterEntity>().HasIndex(m => m.SerialNumber).IsUnique();

        b.Entity<ProfileRecordEntity>().HasIndex(r => new { r.MeterId, r.Time });
        b.Entity<ProfileRecordEntity>().HasOne<MeterEntity>().WithMany()
            .HasForeignKey(r => r.MeterId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<EventEntity>().HasIndex(e => new { e.MeterId, e.Time });
        b.Entity<EventEntity>().HasOne<MeterEntity>().WithMany()
            .HasForeignKey(e => e.MeterId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<SettingEntity>().HasKey(s => s.Key);
    }
}
