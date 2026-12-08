namespace Payani.BuildingBlocks.Infrastructure.Caching;

/// <summary>Central place for Redis key formats so services never collide.</summary>
public static class RedisKeys
{
    /// <summary>Hold on one seat of a trip: payani:booking:hold:{tripId}:{seatNo}.</summary>
    public static string SeatHold(Guid tripId, string seatNumber) =>
        $"payani:booking:hold:{tripId:N}:{seatNumber.Trim().ToUpperInvariant()}";

    /// <summary>All seats held by one hold id: payani:booking:holdset:{holdId}.</summary>
    public static string HoldSet(Guid holdId) => $"payani:booking:holdset:{holdId:N}";

    /// <summary>OTP attempts per phone for rate limiting: payani:identity:otp:{phone}.</summary>
    public static string OtpAttempts(string phoneNumber) => $"payani:identity:otp:{phoneNumber}";

    public static string Cache(string service, string key) => $"payani:{service}:cache:{key}";
}
