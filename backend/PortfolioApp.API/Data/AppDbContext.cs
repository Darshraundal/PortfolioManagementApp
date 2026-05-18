using Microsoft.EntityFrameworkCore;
using PortfolioApp.API.Models.Entities;

namespace PortfolioApp.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Investment> Investments => Set<Investment>();
    public DbSet<MutualFundScheme> MutualFundSchemes => Set<MutualFundScheme>();
    public DbSet<FundHolding> FundHoldings => Set<FundHolding>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        modelBuilder.Entity<User>()
            .HasMany(u => u.Investments)
            .WithOne(i => i.User)
            .HasForeignKey(i => i.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<User>()
            .HasOne(u => u.Subscription)
            .WithOne(s => s.User)
            .HasForeignKey<Subscription>(s => s.UserId);

        modelBuilder.Entity<Subscription>()
            .HasMany(s => s.PaymentTransactions)
            .WithOne(p => p.Subscription)
            .HasForeignKey(p => p.SubscriptionId);

        modelBuilder.Entity<AiUsageLog>()
            .HasIndex(a => new { a.UserId, a.YearMonth })
            .IsUnique();

        modelBuilder.Entity<MutualFundScheme>()
            .HasIndex(m => m.SchemeCode)
            .IsUnique();
    }
}
