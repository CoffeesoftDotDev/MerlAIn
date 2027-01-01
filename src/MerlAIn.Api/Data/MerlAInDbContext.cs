using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MerlAIn.Api.Data;

/// <summary>Application database (PostgreSQL; SQLite in tests).</summary>
public sealed class MerlAInDbContext(DbContextOptions<MerlAInDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<LoginSession> Sessions => Set<LoginSession>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<BookPage> BookPages => Set<BookPage>();
    public DbSet<ImportLog> ImportLogs => Set<ImportLog>();
    public DbSet<StoredConversation> Conversations => Set<StoredConversation>();
    public DbSet<StoredMessage> ConversationMessages => Set<StoredMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>().HasIndex(a => new { a.Provider, a.Subject }).IsUnique();
        modelBuilder.Entity<LoginSession>().HasKey(s => s.TokenHash);
        modelBuilder.Entity<LoginSession>().HasOne<Account>().WithMany().HasForeignKey(s => s.AccountId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Book>().HasIndex(b => b.Sha256).IsUnique();
        modelBuilder.Entity<Book>().Property(b => b.Status).HasConversion<string>();
        modelBuilder.Entity<Book>().Property(b => b.LeaseOwner).HasMaxLength(128);
        modelBuilder.Entity<BookPage>().HasKey(p => new { p.BookId, p.PageNumber });
        modelBuilder.Entity<BookPage>().HasOne<Book>().WithMany().HasForeignKey(p => p.BookId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ImportLog>().HasOne<Book>().WithMany().HasForeignKey(l => l.BookId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ImportLog>().Property(l => l.Level).HasConversion<string>();

        modelBuilder.Entity<StoredConversation>().HasOne<Account>().WithMany().HasForeignKey(c => c.AccountId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<StoredConversation>().HasIndex(c => new { c.AccountId, c.UpdatedAt });
        modelBuilder.Entity<StoredMessage>().HasOne<StoredConversation>().WithMany().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Lets `dotnet ef` create migrations without starting the application.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MerlAInDbContext>
{
    public MerlAInDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MerlAInDbContext>().UseNpgsql("Host=localhost;Database=merlain").Options);
}
