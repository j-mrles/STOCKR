using Microsoft.EntityFrameworkCore;
using Stockr.Domain.Agent;
using Stockr.Domain.Robinhood;
using Stockr.Domain.Signals;
using Stockr.Domain.Trading;
using Stockr.Domain.Users;
using Stockr.Domain.Watchlist;

namespace Stockr.Infrastructure.Data;

public class StockrDbContext : DbContext
{
    public StockrDbContext(DbContextOptions<StockrDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<TradingDailyLog> TradingDailyLogs { get; set; }
    public DbSet<RobinhoodToken> RobinhoodTokens { get; set; }
    public DbSet<RobinhoodAuthState> RobinhoodAuthStates { get; set; }
    public DbSet<RobinhoodClientRegistration> RobinhoodClientRegistrations { get; set; }
    public DbSet<WatchlistItem> WatchlistItems { get; set; }
    public DbSet<TradeRecommendation> TradeRecommendations { get; set; }
    public DbSet<OrderAttempt> OrderAttempts { get; set; }
    public DbSet<PipelineRun> PipelineRuns { get; set; }
    public DbSet<PipelineRunUserResult> PipelineRunUserResults { get; set; }
    public DbSet<RecommendationOutcome> RecommendationOutcomes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure User entity
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();

            entity.Property(e => e.Username)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.PasswordHash)
                .IsRequired()
                .HasMaxLength(255);

            entity.Property(e => e.Email)
                .IsRequired()
                .HasMaxLength(255);
        });

        modelBuilder.Entity<RobinhoodToken>(entity =>
        {
            entity.ToTable("RobinhoodTokens");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.UserId);
            entity.Property(e => e.AccessToken).IsRequired();
            entity.Property(e => e.RefreshToken).IsRequired();
        });

        modelBuilder.Entity<RobinhoodAuthState>(entity =>
        {
            entity.ToTable("RobinhoodAuthStates");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.State).IsUnique();
            entity.Property(e => e.State).IsRequired().HasMaxLength(128);
            entity.Property(e => e.CodeVerifier).IsRequired().HasMaxLength(128);
        });

        modelBuilder.Entity<RobinhoodClientRegistration>(entity =>
        {
            entity.ToTable("RobinhoodClientRegistrations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ClientId).IsRequired();
            entity.Property(e => e.AuthorizationServerUrl).IsRequired();
        });

        modelBuilder.Entity<TradingDailyLog>(entity =>
        {
            entity.ToTable("TradingDailyLogs");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.Date }).IsUnique();
        });

        modelBuilder.Entity<WatchlistItem>(entity =>
        {
            entity.ToTable("WatchlistItems");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.Symbol }).IsUnique();
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
        });

        modelBuilder.Entity<TradeRecommendation>(entity =>
        {
            entity.ToTable("TradeRecommendations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Side).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Strength).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Evidence).IsRequired();
            entity.Property(e => e.Reasoning).IsRequired();
            entity.Property(e => e.RiskLevel).IsRequired().HasMaxLength(10);
            entity.HasIndex(e => new { e.UserId, e.ExpiresAt });
            entity.Property(e => e.OrderId).HasMaxLength(50).IsConcurrencyToken();
        });

        modelBuilder.Entity<OrderAttempt>(entity =>
        {
            entity.ToTable("OrderAttempts");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.RecommendationId);
            entity.HasIndex(e => new { e.UserId, e.AttemptedAt });
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Outcome).IsRequired().HasMaxLength(30);
        });

        modelBuilder.Entity<RecommendationOutcome>(entity =>
        {
            entity.ToTable("RecommendationOutcomes");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.RecommendationId).IsUnique();
            entity.HasIndex(e => new { e.IsComplete, e.GeneratedAt });
            entity.Property(e => e.Symbol).IsRequired().HasMaxLength(10);
            entity.Property(e => e.Action).IsRequired().HasMaxLength(10);
            entity.Property(e => e.SentimentModel).HasMaxLength(20);
            entity.HasOne<TradeRecommendation>()
                .WithMany()
                .HasForeignKey(e => e.RecommendationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PipelineRun>(entity =>
        {
            entity.ToTable("PipelineRuns");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
            entity.Property(e => e.LastError).HasMaxLength(2000);
            entity.HasIndex(e => new { e.Status, e.CreatedAt });
            entity.HasMany(e => e.UserResults)
                .WithOne()
                .HasForeignKey(r => r.PipelineRunId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PipelineRunUserResult>(entity =>
        {
            entity.ToTable("PipelineRunUserResults");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.PipelineRunId, e.UserId }).IsUnique();
            entity.Property(e => e.Error).HasMaxLength(2000);
        });
    }
}

