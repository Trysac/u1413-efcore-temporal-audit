using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreTemporalAudit.Tests;

public sealed class Customer : ISoftDeletable
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Score { get; set; }

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAtUtc { get; set; }
}

public sealed class Note
{
    public Guid Id { get; set; }

    public string Text { get; set; } = string.Empty;
}

public sealed class TestDb : DbContext
{
    public TestDb(DbContextOptions<TestDb> options)
        : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Note> Notes => Set<Note>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.UseTemporalAudit();
    }
}

public sealed class TestClock : TimeProvider
{
    public TestClock(DateTime start)
    {
        Now = new DateTimeOffset(start);
    }

    public DateTimeOffset Now { get; set; }

    public override DateTimeOffset GetUtcNow() => Now;
}
