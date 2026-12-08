using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Notification.Domain;

namespace Payani.Notification.Infrastructure.Persistence;

/// <summary>NotifyDb: message templates in en/ta/si, the sent-message log, push device tokens and campaigns.</summary>
public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : PayaniDbContext(options)
{
    public const string SchemaName = "notify";

    public DbSet<NotificationTemplate> Templates => Set<NotificationTemplate>();

    public DbSet<NotificationMessage> Messages => Set<NotificationMessage>();

    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificationTemplate>(builder =>
        {
            builder.ToTable("Templates");
            builder.Property(template => template.Key).HasMaxLength(60).IsUnicode(false).IsRequired();
            builder.Property(template => template.Channel).HasConversion<byte>();
            builder.Property(template => template.Language).HasConversion<byte>();
            builder.Property(template => template.Subject).HasMaxLength(150);
            builder.Property(template => template.Body).HasMaxLength(2000).IsRequired();
            builder.HasIndex(template => new { template.Key, template.Channel, template.Language }).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        modelBuilder.Entity<NotificationMessage>(builder =>
        {
            builder.ToTable("Messages");
            builder.Property(message => message.Channel).HasConversion<byte>();
            builder.Property(message => message.Language).HasConversion<byte>();
            builder.Property(message => message.Status).HasConversion<byte>();
            builder.Property(message => message.Recipient).HasMaxLength(256).IsRequired();
            builder.Property(message => message.TemplateKey).HasMaxLength(60).IsUnicode(false);
            builder.Property(message => message.Subject).HasMaxLength(150);
            builder.Property(message => message.Body).HasMaxLength(2000).IsRequired();
            builder.Property(message => message.CorrelationId).HasMaxLength(64).IsUnicode(false);
            builder.Property(message => message.ProviderMessageId).HasMaxLength(100).IsUnicode(false);
            builder.Property(message => message.Error).HasMaxLength(1000);
            builder.HasIndex(message => new { message.UserId, message.CreatedAt });
            builder.HasIndex(message => new { message.Status, message.CreatedAt });
            builder.HasIndex(message => message.CorrelationId).HasFilter("[CorrelationId] IS NOT NULL");
            builder.HasIndex(message => message.CampaignId).HasFilter("[CampaignId] IS NOT NULL");
            builder.HasOne<Campaign>().WithMany().HasForeignKey(message => message.CampaignId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DeviceToken>(builder =>
        {
            builder.ToTable("DeviceTokens");
            builder.Property(device => device.Token).HasMaxLength(200).IsUnicode(false).IsRequired();
            builder.Property(device => device.Platform).HasConversion<byte>();
            builder.Property(device => device.Language).HasConversion<byte>();
            builder.Property(device => device.AppName).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.HasIndex(device => device.Token).IsUnique();
            builder.HasIndex(device => new { device.UserId, device.IsActive });
        });

        modelBuilder.Entity<Campaign>(builder =>
        {
            builder.ToTable("Campaigns");
            builder.Property(campaign => campaign.Name).HasMaxLength(120).IsRequired();
            builder.Property(campaign => campaign.Channel).HasConversion<byte>();
            builder.Property(campaign => campaign.Audience).HasConversion<byte>();
            builder.Property(campaign => campaign.Status).HasConversion<byte>();
            builder.Property(campaign => campaign.TitleEn).HasMaxLength(150).IsRequired();
            builder.Property(campaign => campaign.TitleTa).HasMaxLength(150).IsRequired();
            builder.Property(campaign => campaign.TitleSi).HasMaxLength(150).IsRequired();
            builder.Property(campaign => campaign.BodyEn).HasMaxLength(1000).IsRequired();
            builder.Property(campaign => campaign.BodyTa).HasMaxLength(1000).IsRequired();
            builder.Property(campaign => campaign.BodySi).HasMaxLength(1000).IsRequired();
            builder.HasIndex(campaign => new { campaign.Status, campaign.ScheduledAt });
        });

        NotificationSeed.Apply(modelBuilder);
    }
}
