using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreTemporalAudit;

/// <summary>Configuration helpers for the model and the context options.</summary>
public static class AuditExtensions
{
    /// <summary>
    /// Maps the history table and adds a global query filter hiding soft-deleted entities. Call it at the end of
    /// <c>OnModelCreating</c>.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <returns>The same builder.</returns>
    public static ModelBuilder UseTemporalAudit(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<AuditEntry>(builder =>
        {
            builder.ToTable("AuditEntries");
            builder.HasKey(a => a.Id);
            builder.Property(a => a.EntityType).HasMaxLength(512).IsRequired();
            builder.Property(a => a.EntityKey).HasMaxLength(512).IsRequired();
            builder.Property(a => a.UserId).HasMaxLength(AuditLimits.MaxUserLength).IsRequired();
            builder.Property(a => a.Changes).IsRequired();
            builder.HasIndex(a => new { a.EntityType, a.EntityKey, a.TimestampUtc });
        });
        var roots = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && !t.IsOwned() && typeof(ISoftDeletable).IsAssignableFrom(t.ClrType))
            .Select(t => t.ClrType)
            .ToList();
        foreach (var clrType in roots)
        {
            var parameter = Expression.Parameter(clrType, "e");
            var filter = Expression.Lambda(Expression.Not(Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted))), parameter);
            modelBuilder.Entity(clrType).HasQueryFilter(filter);
        }
        return modelBuilder;
    }

    /// <summary>Registers the <see cref="AuditInterceptor"/> on the context options.</summary>
    /// <param name="builder">The options builder.</param>
    /// <param name="userProvider">Returns the current user.</param>
    /// <param name="clock">Optional time source.</param>
    /// <returns>The same builder.</returns>
    public static DbContextOptionsBuilder AddTemporalAudit(this DbContextOptionsBuilder builder, Func<string?> userProvider, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddInterceptors(new AuditInterceptor(userProvider, clock));
    }
}
