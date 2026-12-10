using Payani.BuildingBlocks.Application.Results;

namespace Payani.Notification.Application;

public static class NotificationErrors
{
    public static readonly Error TemplateNotFound = Error.NotFound("notification.template_not_found", "This template does not exist.");

    public static readonly Error MessageNotFound = Error.NotFound("notification.message_not_found", "This message does not exist.");

    public static readonly Error NotRetryable = Error.BusinessRule(
        "notification.not_retryable",
        "Only a failed SMS or e-mail can be sent again. Login codes are never re-sent: the customer asks for a new code.");

    public static readonly Error PlaceholderUnknown = Error.BusinessRule(
        "notification.placeholder_unknown",
        "The text uses a placeholder this template does not have.");
}
