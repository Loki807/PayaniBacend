using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payani.Identity.Application.Abstractions;

namespace Payani.Identity.Infrastructure.Otp;

/// <summary>
/// Development OTP delivery: writes the code to the log (console, Seq and the Aspire dashboard) instead of sending
/// an SMS. Outside Development it refuses to run, so a real code is never logged in production. Phase 7 adds the
/// SMS-gateway sender through Notification Service.
/// </summary>
public sealed class LoggingOtpSender(IHostEnvironment environment, ILogger<LoggingOtpSender> logger) : IOtpSender
{
    public Task SendAsync(string phoneNumber, string code, string languageCode, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
        {
            throw new InvalidOperationException("No SMS sender is configured. The logging OTP sender only runs in Development.");
        }

        logger.LogWarning("DEV OTP for {Phone} ({Language}): {Code}", phoneNumber, languageCode, code);
        return Task.CompletedTask;
    }
}
