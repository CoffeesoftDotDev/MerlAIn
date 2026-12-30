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
    public DbSet<ChatThread> Threads => Set<ChatThread>();
    public DbSet<ChatMessageRecord> Messages => Set<ChatMessageRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>().HasIndex(a => new { a.Provider, a.Subject }).IsUnique();
        modelBuilder.Entity<LoginSession>().HasKey(s => s.TokenHash);
        modelBuilder.Entity<LoginSession>().HasOne<Account>().WithMany().HasForeignKey(s => s.AccountId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Book>().HasIndex(b => b.Sha256).IsUnique();
        modelBuilder.Entity<Book>().Property(b => b.Status).HasConversion<string>();
        modelBuilder.Entity<BookPage>().HasKey(p => new { p.BookId, p.PageNumber });
        modelBuilder.Entity<BookPage>().HasOne<Book>().WithMany().HasForeignKey(p => p.BookId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ChatThread>().Property(t => t.Kind).HasConversion<string>();
        modelBuilder.Entity<ChatMessageRecord>().ToTable("Messages");
        modelBuilder.Entity<ChatMessageRecord>().HasOne<ChatThread>().WithMany().HasForeignKey(m => m.ThreadId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Lets `dotnet ef` create migrations without starting the application.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MerlAInDbContext>
{
    public MerlAInDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MerlAInDbContext>().UseNpgsql("Host=localhost;Database=merlain").Options);
}
