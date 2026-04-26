using Microsoft.EntityFrameworkCore;

namespace EventSourcedBank.Infrastructure.ReadModels;

public class ReadDbContext : DbContext
{
    public ReadDbContext(DbContextOptions<ReadDbContext> options) : base(options) { }

    public DbSet<AccountSummaryEntity> AccountSummaries => Set<AccountSummaryEntity>();
    public DbSet<TransactionEntity> Transactions => Set<TransactionEntity>();
    public DbSet<ProjectionCheckpointEntity> ProjectionCheckpoints => Set<ProjectionCheckpointEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AccountSummaryEntity>(e =>
        {
            e.ToTable("account_summaries");
            e.HasKey(x => x.AccountId);
            e.Property(x => x.OwnerName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Balance).HasPrecision(18, 2);
        });

        modelBuilder.Entity<TransactionEntity>(e =>
        {
            e.ToTable("transactions");
            e.HasKey(x => x.TransactionId);
            e.HasIndex(x => x.AccountId);
            e.Property(x => x.Type).HasMaxLength(20).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Reference).HasMaxLength(500);
        });

        modelBuilder.Entity<ProjectionCheckpointEntity>(e =>
        {
            e.ToTable("projection_checkpoints");
            e.HasKey(x => x.ProjectionName);
            e.Property(x => x.ProjectionName).HasMaxLength(100);
        });
    }
}
