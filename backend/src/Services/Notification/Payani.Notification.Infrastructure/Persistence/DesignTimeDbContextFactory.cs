using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Notification.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<NotificationDbContext>
{
    protected override string ConnectionName => "notifydb";

    protected override string DatabaseName => "NotifyDb";

    protected override NotificationDbContext Create(DbContextOptions<NotificationDbContext> options) => new(options);
}
