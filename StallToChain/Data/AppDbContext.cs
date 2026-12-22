using Microsoft.EntityFrameworkCore;
using StallToChain.Data.Entities;

namespace StallToChain.Data;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Operation> Operations => Set<Operation>();
    public DbSet<GameState> GameStates => Set<GameState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Name).IsRequired().HasMaxLength(200);
            entity.Property(x => x.Category).HasConversion<string>().IsRequired();
            entity.Property(x => x.PurchasePrice).HasPrecision(18, 2);
            entity.Property(x => x.BasePrice).HasPrecision(18, 2);
            entity.Property(x => x.CurrentPrice).HasPrecision(18, 2);
            entity.Property(x => x.Elasticity).HasPrecision(5, 2);
            entity.Property(x => x.LastElasticityMessage).HasMaxLength(1000);
        });

        modelBuilder.Entity<Store>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Name).IsRequired().HasMaxLength(200);
        });

        modelBuilder.Entity<Operation>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Type).HasConversion<string>().IsRequired();
            entity.Property(x => x.Source).HasConversion<string>().IsRequired();
            entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.CashDelta).HasPrecision(18, 2);
            entity.HasOne(x => x.Store)
                .WithMany()
                .HasForeignKey(x => x.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GameState>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Stage).HasConversion<string>().IsRequired();
            entity.Property(x => x.MarketingBudget).HasPrecision(18, 2);
            entity.Property(x => x.TargetStockDays).HasPrecision(5, 2);
            entity.Property(x => x.ThresholdDays).HasPrecision(5, 2);
            entity.Property(x => x.WeightDrinks).HasPrecision(5, 2);
            entity.Property(x => x.WeightSnacks).HasPrecision(5, 2);
            entity.Property(x => x.WeightHome).HasPrecision(5, 2);
            entity.Property(x => x.LastWeightMessage).HasMaxLength(1000);
            entity.Property(x => x.LastThresholdMessage).HasMaxLength(1000);
            entity.Property(x => x.LastAutoRunMessage).HasMaxLength(4000);
        });
    }
}
