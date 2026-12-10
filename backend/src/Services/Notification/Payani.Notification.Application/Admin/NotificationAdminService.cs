using System.Net.Mail;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.Notification.Application.Delivery;
using Payani.Notification.Application.Templates;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Admin;

internal sealed class UpdateTemplateRequestValidator : AbstractValidator<UpdateTemplateRequest>
{
    public UpdateTemplateRequestValidator()
    {
        RuleFor(request => request.Body).NotEmpty().MaximumLength(2000);
        RuleFor(request => request.Subject).MaximumLength(150);
    }
}

internal sealed class TestMessageRequestValidator : AbstractValidator<TestMessageRequest>
{
    public TestMessageRequestValidator()
    {
        RuleFor(request => request.Channel)
            .Must(channel => channel is NotificationChannel.Sms or NotificationChannel.Email)
            .WithMessage("Test messages are SMS or e-mail.");
        RuleFor(request => request.Text).NotEmpty().MaximumLength(500);
        RuleFor(request => request.Recipient).NotEmpty().SriLankaMobile().When(request => request.Channel == NotificationChannel.Sms);
        RuleFor(request => request.Recipient)
            .NotEmpty()
            .Must(address => MailAddress.TryCreate(address, out _))
            .WithMessage("Enter a valid e-mail address.")
            .When(request => request.Channel == NotificationChannel.Email);
    }
}

/// <summary>Admin panel: template wording, the message log, re-sending failed messages and provider tests.</summary>
public sealed class NotificationAdminService(
    INotificationDbContext db,
    NotificationDispatcher dispatcher,
    IValidator<UpdateTemplateRequest> templateValidator,
    IValidator<TestMessageRequest> testValidator)
{
    public async Task<IReadOnlyList<TemplateResponse>> TemplatesAsync(CancellationToken cancellationToken)
    {
        var templates = await db.Templates.AsNoTracking()
            .OrderBy(template => template.Key).ThenBy(template => template.Channel).ThenBy(template => template.Language)
            .ToListAsync(cancellationToken);
        return templates.Select(ToResponse).ToList();
    }

    public async Task<Result<TemplateResponse>> UpdateTemplateAsync(Guid templateId, UpdateTemplateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await templateValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var template = await db.Templates.FirstOrDefaultAsync(item => item.Id == templateId, cancellationToken);
        if (template is null)
        {
            return NotificationErrors.TemplateNotFound;
        }

        var subject = template.Channel == NotificationChannel.Sms ? null : request.Subject;
        var unknown = TemplateCatalog.UnknownPlaceholders(template.Key, request.Body).Concat(TemplateCatalog.UnknownPlaceholders(template.Key, subject)).Distinct().ToList();
        if (unknown.Count > 0)
        {
            return NotificationErrors.PlaceholderUnknown with
            {
                Message = $"Unknown placeholder(s): {string.Join(", ", unknown.Select(name => "{{" + name + "}}"))}. This template has: {string.Join(", ", TemplateCatalog.PlaceholdersFor(template.Key).Select(name => "{{" + name + "}}"))}.",
            };
        }

        template.Update(subject, request.Body, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(template);
    }

    public async Task<PagedResult<MessageResponse>> MessagesAsync(MessageFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);
        var query = db.Messages.AsNoTracking();
        if (filter.Channel is { } channel)
        {
            query = query.Where(message => message.Channel == channel);
        }

        if (filter.Status is { } status)
        {
            query = query.Where(message => message.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            query = query.Where(message => message.CorrelationId == search || message.Recipient.Contains(search));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(message => message.CreatedAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<MessageResponse>(items.Select(ToResponse).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<Result<MessageResponse>> ResendAsync(Guid messageId, CancellationToken cancellationToken)
    {
        var message = await db.Messages.FirstOrDefaultAsync(item => item.Id == messageId, cancellationToken);
        if (message is null)
        {
            return NotificationErrors.MessageNotFound;
        }

        if (!NotificationDispatcher.CanResend(message))
        {
            return NotificationErrors.NotRetryable;
        }

        await dispatcher.ResendAsync(message, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(message);
    }

    public async Task<Result<MessageResponse>> SendTestAsync(TestMessageRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request = request with
        {
            Recipient = request.Channel == NotificationChannel.Sms ? PayaniRules.NormalizeSriLankaPhone(request.Recipient ?? string.Empty) : request.Recipient?.Trim() ?? string.Empty,
        };
        if (await testValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var message = await dispatcher.SendTextAsync(request.Channel, request.Recipient, "Payani test", request.Text.Trim(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(message);
    }

    private static TemplateResponse ToResponse(NotificationTemplate template) =>
        new(template.Id, template.Key, template.Channel, template.Language, template.Subject, template.Body, template.IsActive, TemplateCatalog.PlaceholdersFor(template.Key), template.UpdatedAt);

    private static MessageResponse ToResponse(NotificationMessage message) =>
        new(
            message.Id,
            message.UserId,
            message.Channel,
            message.Recipient,
            message.TemplateKey,
            message.Language,
            message.Subject,
            message.Body,
            message.CorrelationId,
            message.Status,
            message.ProviderMessageId,
            message.Error,
            message.Attempts,
            message.CreatedAt,
            message.SentAt,
            NotificationDispatcher.CanResend(message));
}
