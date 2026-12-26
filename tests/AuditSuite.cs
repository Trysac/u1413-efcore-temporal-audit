using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Trysac.EfcoreTemporalAudit.Tests;

/// <summary>Scenarios run against every database provider.</summary>
public abstract class AuditSuite
{
    private static readonly DateTime T0 = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    protected abstract bool Available { get; }

    protected abstract TestDb NewDb(TestClock clock, Func<string?> user);

    private static string Q(string text) => '"' + text + '"';

    private bool Skip()
    {
        if (Available)
        {
            return false;
        }
        Console.Error.WriteLine("WARNING: POSTGRES_URL is not set, the PostgreSQL audit suite is skipped.");
        return true;
    }

    private async Task<Guid> InsertCustomer(TestClock clock, string who, DateTime at, string name, int score)
    {
        clock.Now = at;
        var id = Guid.NewGuid();
        await using var db = NewDb(clock, () => who);
        db.Customers.Add(new Customer { Id = id, Name = name, Score = score });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task Mutate(TestClock clock, string who, Guid id, DateTime at, Action<Customer> change)
    {
        clock.Now = at;
        await using var db = NewDb(clock, () => who);
        var customer = await db.Customers.SingleAsync(c => c.Id == id);
        change(customer);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task InsertWritesHistoryWithUserTimeAndValues()
    {
        if (Skip())
        {
            return;
        }
        var clock = new TestClock(T0);
        var id = await InsertCustomer(clock, "alice", T0, "Ada", 1);
        await using var read = NewDb(clock, () => "alice");
        var entry = Assert.Single(await read.GetHistoryAsync<Customer>(id));
        Assert.Equal(AuditOperation.Insert, entry.Operation);
        Assert.Equal("alice", entry.UserId);
        Assert.Equal(T0, entry.TimestampUtc);
        var changes = entry.GetChanges();
        Assert.Equal(Q("Ada"), changes["Name"].New);
        Assert.Equal("null", changes["Name"].Old);
        Assert.Equal("1", changes["Score"].New);
    }

    [Fact]
    public async Task SyncSaveRecordsUpdateWithOnlyChangedProperties()
    {
        if (Skip())
        {
            return;
        }
        var clock = new TestClock(T0);
        var id = await InsertCustomer(clock, "alice", T0, "Ada", 1);
        clock.Now = T0.AddHours(1);
        using (var db = NewDb(clock, () => "bob"))
        {
            var customer = db.Customers.Single(c => c.Id == id);
            customer.Name = "Grace";
            db.SaveChanges();
        }
        using var read = NewDb(clock, () => "bob");
        var history = await read.GetHistoryAsync<Customer>(id);
        Assert.Equal(2, history.Count);
        var update = history[1];
        Assert.Equal(AuditOperation.Update, update.Operation);
        Assert.Equal("bob", update.UserId);
        Assert.Equal(T0.AddHours(1), update.TimestampUtc);
        var changes = update.GetChanges();
        Assert.Single(changes.Keys);
        Assert.Equal(Q("Ada"), changes["Name"].Old);
        Assert.Equal(Q("Grace"), changes["Name"].New);
    }

    [Fact]
    public async Task SyncInsertIsAlsoRecorded()
    {
        if (Skip())
        {
            return;
        }
        var clock = new TestClock(T0);
        var id = Guid.NewGuid();
        using (var db = NewDb(clock, () => "carol"))
        {
            db.Customers.Add(new Customer { Id = id, Name = "Sync" });
            db.SaveChanges();
        }
        using var read = NewDb(clock, () => "carol");
        Assert.Single(await read.GetHistoryAsync<Customer>(id));
    }

    [Fact]
    public async Task NoOpUpdateWritesNothing()
    {
        if (Skip())
        {
            return;
        }
        var clock = new TestClock(T0);
        var id = await InsertCustomer(clock, "alice", T0, "Ada", 1);
        await Mutate(clock, "alice", id, T0.AddHours(1), c => c.Name = "Ada");
        await using var read = NewDb(clock, () => "alice");
        Assert.Single(await read.GetHistoryAsync<Customer>(id));
    }

    [Fact]
    public async Task SoftDeleteHidesEntityAndRecordsDelete()
    {
        if (Skip())
        {
            return;
        }
        var clock = new TestClock(T0);
        var id = await InsertCustomer(clock, "alice", T0, "Ada", 1);
        var deletedAt = T0.AddDays(1);
        clock.Now = deletedAt;
        await using (var db = NewDb(clock, () => "dave"))
        {
            var customer = await db.Customers.SingleAsync(c => c.Id == id);
            db.Customers.Remove(customer);
            await db.SaveChangesAsync();
        }
        await using var read = NewDb(clock, () => "dave");
        Assert.Empty(await read.Customers.Where(c => c.Id == id).ToListAsync());
        var row = await read.Customers.IgnoreQueryFilters().SingleAsync(c => c.Id == id);
        Assert.True(row.IsDeleted);
        Assert.Equal(deletedAt, row.DeletedAtUtc);
        var history = await read.GetHistoryAsync<Customer>(id);
        var last = history[^1];
        Assert.Equal(AuditOperation.Delete, last.Operation);
        Assert.Equal("dave", last.UserId);
        Assert.Equal("true", last.GetChanges()["IsDeleted"].New);
    }

    [Fact]
    public async Task HardDeleteOfNonSoftEntityIsRecorded()
    {
        if (Skip())
        {
            return;
        }
        var clock = new TestClock(T0);
        var id = Guid.NewGuid();
        await using (var db = NewDb(clock, () => "alice"))
        {
            db.Notes.Add(new Note { Id = id, Text = "hello" });
            await db.SaveChangesAsync();
        }
        clock.Now = T0.AddHours(1);
        await using (var db = NewDb(clock, () => "erin"))
        {
            db.Notes.Remove(await db.Notes.SingleAsync(n => n.Id == id));
            await db.SaveChangesAsync();
        }
        await using var read = NewDb(clock, () => "erin");
        Assert.Empty(await read.Notes.Where(n => n.Id == id).ToListAsync());
        var history = await read.GetHistoryAsync<Note>(id);
        Assert.Equal(AuditOperation.Delete, history[^1].Operation);
        Assert.Equal(Q("hello"), history[^1].GetChanges()["Text"].Old);
        Assert.Null(await read.GetStateAtAsync<Note>(id, T0.AddHours(1)));
        var restored = await read.RestoreAsync<Note>(id, T0);
        await read.SaveChangesAsync();
        Assert.Equal("hello", restored.Text);
        await using var again = NewDb(clock, () => "erin");
        Assert.Equal("hello", (await again.Notes.SingleAsync(n => n.Id == id)).Text);
        await Assert.ThrowsAsync<AuditException>(() => again.RestoreAsync<Note>(id, T0.AddDays(-1)));
    }

    [Fact]
    public async Task RestoreRebuildsStateAfterUpdatesAndDelete()
    {
        if (Skip())
        {
            return;
        }
        var clock = new TestClock(T0);
        var t1 = T0.AddDays(1);
        var t2 = T0.AddDays(2);
        var t3 = T0.AddDays(3);
        var id = await InsertCustomer(clock, "alice", T0, "v1", 1);
        await Mutate(clock, "bob", id, t1, c => c.Name = "v2");
        await Mutate(clock, "carol", id, t2, c => c.Score = 5);
        await Mutate(clock, "dave", id, t3, c => { });
        clock.Now = t3;
        await using (var db = NewDb(clock, () => "dave"))
        {
            db.Customers.Remove(await db.Customers.SingleAsync(c => c.Id == id));
            await db.SaveChangesAsync();
        }

        await using var read = NewDb(clock, () => "zed");
        var s0 = await read.GetStateAtAsync<Customer>(id, T0);
        Assert.NotNull(s0);
        Assert.Equal("v1", s0["Name"]);
        Assert.Equal(1, s0["Score"]);
        Assert.False((bool)s0["IsDeleted"]!);
        var s1 = await read.GetStateAtAsync<Customer>(id, t1);
        Assert.Equal("v2", s1!["Name"]);
        Assert.Equal(1, s1["Score"]);
        var s2 = await read.GetStateAtAsync<Customer>(id, t2);
        Assert.Equal("v2", s2!["Name"]);
        Assert.Equal(5, s2["Score"]);
        var s3 = await read.GetStateAtAsync<Customer>(id, t3);
        Assert.True((bool)s3!["IsDeleted"]!);

        var restored = await read.RestoreAsync<Customer>(id, t1);
        await read.SaveChangesAsync();
        Assert.Equal("v2", restored.Name);
        await using var again = NewDb(clock, () => "zed");
        var row = await again.Customers.SingleAsync(c => c.Id == id);
        Assert.Equal("v2", row.Name);
        Assert.Equal(1, row.Score);
        Assert.False(row.IsDeleted);
    }
}

public sealed class SqliteAuditTests : AuditSuite, IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection = new("Data Source=:memory:");
    private bool _created;

    public SqliteAuditTests()
    {
        _connection.Open();
    }

    protected override bool Available => true;

    public void Dispose()
    {
        _connection.Dispose();
    }

    protected override TestDb NewDb(TestClock clock, Func<string?> user)
    {
        var options = new DbContextOptionsBuilder<TestDb>().UseSqlite(_connection).AddTemporalAudit(user, clock).Options;
        var db = new TestDb((DbContextOptions<TestDb>)options);
        if (!_created)
        {
            db.Database.EnsureCreated();
            _created = true;
        }
        return db;
    }
}

public sealed class PostgresAuditTests : AuditSuite
{
    private static readonly string? Url = Environment.GetEnvironmentVariable("POSTGRES_URL");

    protected override bool Available => !string.IsNullOrWhiteSpace(Url);

    protected override TestDb NewDb(TestClock clock, Func<string?> user)
    {
        var options = new DbContextOptionsBuilder<TestDb>().UseNpgsql(Url!).AddTemporalAudit(user, clock).Options;
        var db = new TestDb((DbContextOptions<TestDb>)options);
        db.Database.EnsureCreated();
        return db;
    }
}
