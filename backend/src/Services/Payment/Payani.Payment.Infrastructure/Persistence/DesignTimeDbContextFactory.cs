using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Payment.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<PaymentDbContext>
{
    protected override string ConnectionName => "paymentdb";

    protected override string DatabaseName => "PaymentDb";

    protected override PaymentDbContext Create(DbContextOptions<PaymentDbContext> options) => new(options);
}
