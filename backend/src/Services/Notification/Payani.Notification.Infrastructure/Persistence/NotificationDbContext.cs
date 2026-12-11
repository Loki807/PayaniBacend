using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Notification.Application;
using Payani.Notification.Domain;

namespace Payani.Notification.Infrastructure.Persistence;

/// <summary>
/// NotifyDb: message templates in en/ta/si, the sent-message log, push device tokens, campaigns and the contacts of
/// confirmed bookings (copied from BookingConfirmed for later messages).
/// </summary>
public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : PayaniDbContext(options), INotificationDbContext
{
    public const string SchemaName = "notify";

    public DbSet<NotificationTemplate> Templates => Set<NotificationTemplate>();

    public DbSet<NotificationMessage> Messages => Set<NotificationMessage>();

    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<BookingContact> BookingContacts => Set<BookingContact>();

    public DbSet<AudienceMember> AudienceMembers => Set<AudienceMember>();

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

        modelBuilder.Entity<BookingContact>(builder =>
        {
            builder.ToTable("BookingContacts");
            builder.Property(contact => contact.Reference).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(contact => contact.ContactName).HasMaxLength(150).IsRequired();
            builder.Property(contact => contact.ContactPhone).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(contact => contact.ContactEmail).HasMaxLength(256);
            builder.Property(contact => contact.Language).HasConversion<byte>();
            builder.Property(contact => contact.FromName).HasMaxLength(150).IsRequired();
            builder.Property(contact => contact.ToName).HasMaxLength(150).IsRequired();
            builder.Property(contact => contact.Seats).HasMaxLength(200).IsRequired();
            builder.HasIndex(contact => contact.TripId);
            builder.HasIndex(contact => new { contact.IsCancelled, contact.RemindedAt, contact.DepartureUtc });
            builder.HasIndex(contact => contact.RouteId).HasFilter("[RouteId] IS NOT NULL");
        });

        modelBuilder.Entity<AudienceMember>(builder =>
        {
            builder.ToTable("AudienceMembers");
            builder.Property(member => member.PhoneNumber).HasMaxLength(20).IsUnicode(false).IsRequired();
            builder.Property(member => member.Language).HasConversion<byte>();
            builder.HasIndex(member => member.PhoneNumber).IsUnique();
            builder.HasIndex(member => member.UserId).HasFilter("[UserId] IS NOT NULL");
            builder.HasIndex(member => member.OwnerId).HasFilter("[OwnerId] IS NOT NULL");
        });

        NotificationSeed.Apply(modelBuilder);
    }
}
