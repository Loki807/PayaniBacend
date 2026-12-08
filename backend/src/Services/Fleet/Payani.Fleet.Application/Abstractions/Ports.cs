using Microsoft.EntityFrameworkCore;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Abstractions;

public interface IFleetDbContext
{
    DbSet<Owner> Owners { get; }

    DbSet<Vehicle> Vehicles { get; }

    DbSet<Driver> Drivers { get; }

    DbSet<FleetDocument> Documents { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Where uploaded documents and photos are kept (local disk in development, blob storage later).</summary>
public interface IDocumentStorage
{
    /// <summary>Saves the file and returns its storage path.</summary>
    Task<string> SaveAsync(Guid ownerId, string extension, Stream content, CancellationToken cancellationToken);

    Task<Stream?> OpenAsync(string storagePath, CancellationToken cancellationToken);

    Task DeleteAsync(string storagePath, CancellationToken cancellationToken);
}
