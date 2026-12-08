using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Payani.Booking.Infrastructure.Persistence;
using Payani.Fleet.Infrastructure.Persistence;
using Payani.Identity.Infrastructure.Persistence;
using Payani.Notification.Infrastructure.Persistence;
using Payani.Payment.Infrastructure.Persistence;
using Payani.Reporting.Infrastructure.Persistence;
using Payani.Tracking.Infrastructure.Persistence;
using Payani.Trip.Infrastructure.Persistence;

namespace Payani.DbMigrator;

/// <summary>
/// Writes docs/database-er.md: one Mermaid ER diagram per database, read from the EF Core relational model, so the
/// diagrams always match the migrations. Run from backend/: dotnet run --project src/Tools/Payani.DbMigrator -- --write-er-docs
/// </summary>
internal static class ErDiagramWriter
{
    private const string MessagingSchema = "messaging";

    private static readonly (string Database, string Service, Func<DbContextOptionsBuilder, DbContext> Create)[] Databases =
    [
        ("IdentityDb", "Identity", options => new IdentityDbContext(Typed<IdentityDbContext>(options))),
        ("FleetDb", "Fleet", options => new FleetDbContext(Typed<FleetDbContext>(options))),
        ("TripDb", "Trip", options => new TripDbContext(Typed<TripDbContext>(options))),
        ("BookingDb", "Booking", options => new BookingDbContext(Typed<BookingDbContext>(options))),
        ("PaymentDb", "Payment", options => new PaymentDbContext(Typed<PaymentDbContext>(options))),
        ("TrackingDb", "Tracking", options => new TrackingDbContext(Typed<TrackingDbContext>(options))),
        ("NotifyDb", "Notification", options => new NotificationDbContext(Typed<NotificationDbContext>(options))),
        ("ReportDb", "Reporting", options => new ReportingDbContext(Typed<ReportingDbContext>(options))),
    ];

    /// <summary>docs/database-er.md in the repository that contains this build.</summary>
    public static string DefaultPath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "backend", "Payani.slnx")))
            {
                return Path.Combine(directory.FullName, "docs", "database-er.md");
            }
        }

        throw new InvalidOperationException("Could not find the repository root. Pass the output path: --write-er-docs <path>");
    }

    public static async Task WriteAsync(string path)
    {
        var text = new StringBuilder();
        text.AppendLine("# Payani database diagrams");
        text.AppendLine();
        text.AppendLine("Generated from the EF Core model by `dotnet run --project src/Tools/Payani.DbMigrator -- --write-er-docs`");
        text.AppendLine("(run from `backend/`). Do not edit by hand. The design notes are in [database.md](database.md).");
        text.AppendLine();
        text.AppendLine("To keep the diagrams readable they leave out the audit columns (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`,");
        text.AppendLine("`IsDeleted`, `DeletedAt`, `DeletedBy`), the `RowVersion` concurrency column, and the MassTransit outbox tables");
        text.AppendLine("(`InboxState`, `OutboxState`, `OutboxMessage`) that every database has in its `messaging` schema.");
        text.AppendLine("PK = primary key, FK = foreign key, UK = unique, \"null\" = nullable column.");

        foreach (var (database, service, create) in Databases)
        {
            var builder = new DbContextOptionsBuilder();
            builder.UseSqlServer("Server=diagram-only");
            await using var context = create(builder);
            var model = context.GetService<IDesignTimeModel>().Model.GetRelationalModel();
            var tables = model.Tables.Where(table => table.Schema != MessagingSchema).OrderBy(table => table.Name, StringComparer.Ordinal).ToList();

            text.AppendLine();
            text.AppendLine($"## {database} ({service} service, schema `{tables[0].Schema}`)");
            text.AppendLine();
            text.AppendLine("```mermaid");
            text.AppendLine("erDiagram");
            foreach (var table in tables)
            {
                WriteTable(text, table);
            }

            foreach (var table in tables)
            {
                foreach (var foreignKey in table.ForeignKeyConstraints.OrderBy(key => key.Name, StringComparer.Ordinal))
                {
                    var optional = foreignKey.Columns.Any(column => column.IsNullable);
                    var unique = table.UniqueConstraints.Select(constraint => constraint.Columns)
                        .Concat(table.Indexes.Where(index => index.IsUnique).Select(index => index.Columns))
                        .Any(columns => columns.SequenceEqual(foreignKey.Columns));
                    var parent = optional ? "|o" : "||";
                    var children = unique ? "o|" : "o{";
                    var label = string.Join(", ", foreignKey.Columns.Select(column => column.Name));
                    text.AppendLine($"    {foreignKey.PrincipalTable.Name} {parent}--{children} {table.Name} : \"{label}\"");
                }
            }

            text.AppendLine("```");
        }

        await File.WriteAllTextAsync(path, text.ToString().Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static void WriteTable(StringBuilder text, ITable table)
    {
        var primaryKey = table.PrimaryKey?.Columns.Select(column => column.Name).ToHashSet() ?? [];
        var foreignKeys = table.ForeignKeyConstraints.SelectMany(key => key.Columns).Select(column => column.Name).ToHashSet();
        var uniqueColumns = table.Indexes.Where(index => index.IsUnique && index.Columns.Count == 1)
            .Select(index => index.Columns[0].Name).ToHashSet();

        text.AppendLine($"    {table.Name} {{");
        foreach (var column in table.Columns.OrderBy(column => column.Order ?? int.MaxValue))
        {
            if (IsAuditColumn(column.Name))
            {
                continue;
            }

            var keys = new List<string>();
            if (primaryKey.Contains(column.Name))
            {
                keys.Add("PK");
            }

            if (foreignKeys.Contains(column.Name))
            {
                keys.Add("FK");
            }

            if (uniqueColumns.Contains(column.Name))
            {
                keys.Add("UK");
            }

            var type = column.StoreType.Replace("(", "_", StringComparison.Ordinal).Replace(")", string.Empty, StringComparison.Ordinal)
                .Replace(",", "_", StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal);
            var nullable = column.IsNullable ? " \"null\"" : string.Empty;
            text.AppendLine($"        {type} {column.Name}{(keys.Count > 0 ? " " + string.Join(",", keys) : string.Empty)}{nullable}");
        }

        text.AppendLine("    }");
    }

    private static bool IsAuditColumn(string name) =>
        name is "CreatedAt" or "CreatedBy" or "UpdatedAt" or "UpdatedBy" or "IsDeleted" or "DeletedAt" or "DeletedBy" or "RowVersion";

    private static DbContextOptions<T> Typed<T>(DbContextOptionsBuilder options)
        where T : DbContext
    {
        var typed = new DbContextOptionsBuilder<T>();
        foreach (var extension in options.Options.Extensions)
        {
            ((IDbContextOptionsBuilderInfrastructure)typed).AddOrUpdateExtension(extension);
        }

        return typed.Options;
    }
}
