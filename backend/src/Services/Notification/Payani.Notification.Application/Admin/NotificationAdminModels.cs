using Payani.BuildingBlocks.Contracts.Common;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Admin;

public sealed record TemplateResponse(
    Guid Id,
    string Key,
    NotificationChannel Channel,
    Language Language,
    string? Subject,
    string Body,
    bool IsActive,
    IReadOnlyList<string> Placeholders,
    DateTime? UpdatedAt);

/// <summary>New wording for a template. Subject is the push title or e-mail subject and is ignored for SMS.</summary>
public sealed record UpdateTemplateRequest(string? Subject, string Body, bool IsActive);

public sealed record MessageResponse(
    Guid Id,
    Guid? UserId,
    NotificationChannel Channel,
    string Recipient,
    string? TemplateKey,
    Language Language,
    string? Subject,
    string Body,
    string? CorrelationId,
    MessageStatus Status,
    string? ProviderMessageId,
    string? Error,
    int Attempts,
    DateTime CreatedAt,
    DateTime? SentAt,
    bool CanResend);

/// <summary>Filters for the message log. Search matches the recipient or the booking reference.</summary>
public sealed record MessageFilter(NotificationChannel? Channel, MessageStatus? Status, string? Search);

/// <summary>A test SMS or e-mail, to check the Text.lk or SMTP settings.</summary>
public sealed record TestMessageRequest(NotificationChannel Channel, string Recipient, string Text);
