using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Payani.BuildingBlocks.Domain;

namespace Payani.BuildingBlocks.Infrastructure.Persistence;

public static class ModelBuilderExtensions
{
    private static readonly ValueConverter<DateTime, DateTime> UtcConverter = new(
        value => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime(),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static readonly ValueConverter<DateTime?, DateTime?> NullableUtcConverter = new(
        value => value.HasValue ? (value.Value.Kind == DateTimeKind.Utc ? value.Value : value.Value.ToUniversalTime()) : value,
        value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : value);

    /// <summary>
    /// Applies the Payani conventions to every entity: soft-delete query filter, rowversion on aggregates,
    /// audit column sizes and UTC <see cref="DateTime"/> values.
    /// </summary>
    public static ModelBuilder ApplyPayaniConventions(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(type => !type.IsOwned()))
        {
            var clrType = entityType.ClrType;
            var builder = modelBuilder.Entity(clrType);

            if (typeof(ISoftDeletable).IsAssignableFrom(clrType) && entityType.BaseType is null)
            {
                builder.HasQueryFilter(BuildNotDeletedFilter(clrType));
                builder.HasIndex(nameof(ISoftDeletable.IsDeleted));
            }

            if (typeof(AggregateRoot).IsAssignableFrom(clrType) && entityType.BaseType is null)
            {
                builder.Property(nameof(AggregateRoot.RowVersion)).IsRowVersion();
            }

            if (typeof(IAuditable).IsAssignableFrom(clrType))
            {
                builder.Property(nameof(IAuditable.CreatedBy)).HasMaxLength(64);
                builder.Property(nameof(IAuditable.UpdatedBy)).HasMaxLength(64);
            }

            if (typeof(ISoftDeletable).IsAssignableFrom(clrType))
            {
                builder.Property(nameof(ISoftDeletable.DeletedBy)).HasMaxLength(64);
            }
        }

        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(type => type.GetProperties()))
        {
            if (property.ClrType == typeof(DateTime))
            {
                property.SetValueConverter(UtcConverter);
            }
            else if (property.ClrType == typeof(DateTime?))
            {
                property.SetValueConverter(NullableUtcConverter);
            }
        }

        return modelBuilder;
    }

    private static LambdaExpression BuildNotDeletedFilter(Type entityType)
    {
        var parameter = Expression.Parameter(entityType, "entity");
        var isDeleted = Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted));
        return Expression.Lambda(Expression.Not(isDeleted), parameter);
    }
}
