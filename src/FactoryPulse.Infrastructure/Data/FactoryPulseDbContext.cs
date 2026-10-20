using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Infrastructure.Data;

public sealed class FactoryPulseDbContext(DbContextOptions<FactoryPulseDbContext> options)
    : DbContext(options)
{
    public DbSet<MachineEntity> Machines => Set<MachineEntity>();
    public DbSet<TagEntity> Tags => Set<TagEntity>();
    public DbSet<SensorReadingEntity> SensorReadings => Set<SensorReadingEntity>();
    public DbSet<AlarmEntity> Alarms => Set<AlarmEntity>();
    public DbSet<ProductEntity> Products => Set<ProductEntity>();
    public DbSet<WorkOrderEntity> WorkOrders => Set<WorkOrderEntity>();
    public DbSet<DowntimeEntity> Downtimes => Set<DowntimeEntity>();
    public DbSet<UserEntity> Users => Set<UserEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MachineEntity>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(50);
        });

        modelBuilder.Entity<TagEntity>(e =>
        {
            e.HasIndex(x => x.TagName).IsUnique();
            e.HasOne(x => x.Machine).WithMany(m => m.Tags)
                .HasForeignKey(x => x.MachineId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SensorReadingEntity>(e =>
        {
            e.HasIndex(x => new { x.TagId, x.Timestamp });
            e.HasOne(x => x.Tag).WithMany()
                .HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AlarmEntity>(e =>
        {
            e.HasIndex(x => x.TriggeredAt);
            e.HasOne(x => x.Tag).WithMany()
                .HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.IsActive);
        });

        modelBuilder.Entity<ProductEntity>(e => e.HasIndex(x => x.Code).IsUnique());

        modelBuilder.Entity<UserEntity>(e => e.HasIndex(x => x.Username).IsUnique());

        modelBuilder.Entity<WorkOrderEntity>(e =>
        {
            e.HasOne(x => x.Product).WithMany()
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Machine).WithMany()
                .HasForeignKey(x => x.MachineId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
