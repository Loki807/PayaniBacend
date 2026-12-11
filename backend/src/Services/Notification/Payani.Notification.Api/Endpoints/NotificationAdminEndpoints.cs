using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Notification.Application.Admin;
using Payani.Notification.Application.Campaigns;
using Payani.Notification.Domain;
using Payani.ServiceDefaults.Http;

namespace Payani.Notification.Api.Endpoints;

/// <summary>Admin panel: templates in three languages, the message log and provider tests.</summary>
public static class NotificationAdminEndpoints
{
    public static IEndpointRouteBuilder MapNotificationAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/notification/admin").RequireAuthorization(PayaniPolicies.Admin);

        admin.MapGet("/templates", async (NotificationAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.TemplatesAsync(cancellationToken)))
            .WithTags("Admin: notification templates")
            .WithSummary("Every message template (key, channel, language) with the placeholders it may use")
            .Produces<IReadOnlyList<TemplateResponse>>();

        admin.MapPut("/templates/{templateId:guid}", async (Guid templateId, UpdateTemplateRequest request, NotificationAdminService service, CancellationToken cancellationToken) =>
                (await service.UpdateTemplateAsync(templateId, request, cancellationToken)).ToHttpResult())
            .WithTags("Admin: notification templates")
            .WithSummary("Change a template's wording or switch it off. Only the template's own {{placeholders}} are allowed.")
            .Produces<TemplateResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        admin.MapGet("/messages", async (NotificationChannel? channel, MessageStatus? status, string? search, int? page, int? pageSize, NotificationAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.MessagesAsync(new MessageFilter(channel, status, search), new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .WithTags("Admin: message log")
            .WithSummary("Sent and failed SMS, pushes and e-mails, newest first. Search by phone, e-mail or booking reference. Login codes are masked.")
            .Produces<PagedResult<MessageResponse>>();

        admin.MapPost("/messages/{messageId:guid}/resend", async (Guid messageId, NotificationAdminService service, CancellationToken cancellationToken) =>
                (await service.ResendAsync(messageId, cancellationToken)).ToHttpResult())
            .WithTags("Admin: message log")
            .WithSummary("Send a failed SMS or e-mail again")
            .Produces<MessageResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        admin.MapPost("/test", async (TestMessageRequest request, NotificationAdminService service, CancellationToken cancellationToken) =>
                (await service.SendTestAsync(request, cancellationToken)).ToHttpResult())
            .WithTags("Admin: message log")
            .WithSummary("Send a test SMS or e-mail to check the Text.lk or SMTP settings. The result shows the provider's answer.")
            .Produces<MessageResponse>()
            .ProducesValidationProblem();

        var campaigns = admin.MapGroup("/campaigns").WithTags("Admin: campaigns");
        campaigns.MapGet(string.Empty, async (CampaignStatus? status, int? page, int? pageSize, CampaignService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListAsync(status, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .WithSummary("Push and SMS campaigns, newest first")
            .Produces<PagedResult<CampaignResponse>>();
        campaigns.MapGet("/{campaignId:guid}", async (Guid campaignId, CampaignService service, CancellationToken cancellationToken) =>
                (await service.GetAsync(campaignId, cancellationToken)).ToHttpResult())
            .Produces<CampaignResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        campaigns.MapPost("/audience-count", async (AudienceCountRequest request, CampaignService service, CancellationToken cancellationToken) =>
                (await service.CountAsync(request, cancellationToken)).ToHttpResult())
            .WithSummary("How many phones (SMS) or app installs (push) an audience reaches right now")
            .Produces<AudienceCountResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        campaigns.MapPost(string.Empty, async (CampaignRequest request, CampaignService service, CancellationToken cancellationToken) =>
                (await service.CreateAsync(request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Create a draft campaign. SMS: up to 306 characters in English and 134 in Tamil or Sinhala. Push: a title and up to 178 characters.")
            .Produces<CampaignResponse>()
            .ProducesValidationProblem();
        campaigns.MapPut("/{campaignId:guid}", async (Guid campaignId, CampaignRequest request, CampaignService service, CancellationToken cancellationToken) =>
                (await service.UpdateAsync(campaignId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<CampaignResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        campaigns.MapPost("/{campaignId:guid}/schedule", async (Guid campaignId, ScheduleCampaignRequest request, CampaignService service, CancellationToken cancellationToken) =>
                (await service.ScheduleAsync(campaignId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Send at a later time (UTC), up to 60 days ahead")
            .Produces<CampaignResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        campaigns.MapPost("/{campaignId:guid}/send", async (Guid campaignId, CampaignService service, CancellationToken cancellationToken) =>
                (await service.SendNowAsync(campaignId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Send now (within a minute)")
            .Produces<CampaignResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        campaigns.MapPost("/{campaignId:guid}/unschedule", async (Guid campaignId, CampaignService service, CancellationToken cancellationToken) =>
                (await service.UnscheduleAsync(campaignId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Back to draft")
            .Produces<CampaignResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        campaigns.MapPost("/{campaignId:guid}/cancel", async (Guid campaignId, CampaignService service, CancellationToken cancellationToken) =>
                (await service.CancelAsync(campaignId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<CampaignResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
