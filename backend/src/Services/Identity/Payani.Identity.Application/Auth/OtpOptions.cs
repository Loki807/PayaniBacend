using System.ComponentModel.DataAnnotations;

namespace Payani.Identity.Application.Auth;

/// <summary>Bound from the "Otp" section.</summary>
public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    [Range(4, 8)]
    public int CodeLength { get; set; } = 6;

    [Range(60, 1800)]
    public int LifetimeSeconds { get; set; } = 300;

    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Minimum wait before another code can be sent to the same phone.</summary>
    [Range(0, 600)]
    public int ResendCooldownSeconds { get; set; } = 60;

    /// <summary>Codes per phone number per hour.</summary>
    [Range(1, 100)]
    public int MaxSendsPerHour { get; set; } = 5;

    /// <summary>
    /// When true, the seeded test numbers (DemoData.Phones) always get code 123456 and no SMS is sent.
    /// Never enable in production.
    /// </summary>
    public bool EnableTestNumbers { get; set; }
}
