using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Application.Common;
using Payani.Identity.Domain.Otp;
using Payani.Identity.Domain.Tokens;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Application.Auth;

/// <summary>Phone OTP sign-in, token refresh with rotation, and sign-out.</summary>
public sealed class AuthService(
    IIdentityDbContext db,
    IOtpSender otpSender,
    IOtpThrottle throttle,
    ITokenFactory tokens,
    IIntegrationEventPublisher events,
    IClientContext client,
    IOptions<OtpOptions> otpOptions,
    TimeProvider time,
    IValidator<RequestOtpRequest> requestOtpValidator,
    IValidator<VerifyOtpRequest> verifyOtpValidator,
    IValidator<RefreshRequest> refreshValidator,
    IValidator<LogoutRequest> logoutValidator,
    ILogger<AuthService> logger)
{
    private OtpOptions Otp => otpOptions.Value;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public async Task<Result<RequestOtpResponse>> RequestOtpAsync(RequestOtpRequest request, CancellationToken cancellationToken)
    {
        if (await requestOtpValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var phone = PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber);
        var isTestNumber = Otp.EnableTestNumbers && DemoData.Phones.All.Contains(phone);

        if (!isTestNumber)
        {
            var throttled = await throttle.TryAcquireAsync(phone, cancellationToken);
            if (!throttled.Allowed)
            {
                return IdentityErrors.OtpThrottled(throttled.RetryAfter, throttled.Reason ?? "Please wait before asking for another code.");
            }
        }

        var code = isTestNumber ? DemoData.TestOtpCode : OtpChallenge.GenerateCode(Otp.CodeLength);
        var challenge = OtpChallenge.Create(phone, code, UtcNow, TimeSpan.FromSeconds(Otp.LifetimeSeconds), Otp.MaxAttempts, client.IpAddress);
        db.OtpChallenges.Add(challenge);

        if (isTestNumber)
        {
            logger.LogInformation("OTP requested for test number {Phone}; use the fixed test code", phone);
        }
        else
        {
            var language = request.LanguageCode
                ?? await db.Users.Where(user => user.PhoneNumber == phone).Select(user => user.LanguageCode).FirstOrDefaultAsync(cancellationToken)
                ?? "en";
            await otpSender.SendAsync(phone, code, language, TimeSpan.FromSeconds(Otp.LifetimeSeconds), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);

        return new RequestOtpResponse(challenge.Id, phone, challenge.ExpiresAt, Otp.ResendCooldownSeconds, isTestNumber ? DemoData.TestOtpCode.Length : Otp.CodeLength);
    }

    public async Task<Result<AuthResponse>> VerifyOtpAsync(VerifyOtpRequest request, CancellationToken cancellationToken)
    {
        if (await verifyOtpValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var challenge = await db.OtpChallenges.SingleOrDefaultAsync(otp => otp.Id == request.ChallengeId, cancellationToken);
        if (challenge is null)
        {
            return IdentityErrors.ChallengeNotFound;
        }

        var now = UtcNow;
        var outcome = challenge.Verify(request.Code, now);
        if (outcome != OtpVerificationResult.Success)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("OTP verification failed for {Phone}: {Outcome}", challenge.PhoneNumber, outcome);
            return outcome switch
            {
                OtpVerificationResult.Expired => IdentityErrors.OtpExpired,
                OtpVerificationResult.TooManyAttempts => IdentityErrors.OtpTooManyAttempts,
                OtpVerificationResult.AlreadyUsed => IdentityErrors.OtpAlreadyUsed,
                _ => IdentityErrors.OtpInvalid,
            };
        }

        var user = await db.Users.Include(existing => existing.Roles)
            .SingleOrDefaultAsync(existing => existing.PhoneNumber == challenge.PhoneNumber, cancellationToken);
        var isNewUser = user is null;
        if (user is null)
        {
            user = User.Register(challenge.PhoneNumber, request.LanguageCode ?? "en", now, request.FullName);
            db.Users.Add(user);
            await events.PublishAsync(
                new UserRegistered(user.Id, user.PhoneNumber, user.FullName, PayaniRoles.Customer, user.LanguageCode),
                cancellationToken);
        }
        else if (user.IsBlocked)
        {
            await db.SaveChangesAsync(cancellationToken);
            return IdentityErrors.UserBlocked;
        }

        user.RecordLogin(now);
        var response = IssueTokens(user, isNewUser, request.DeviceName, familyId: null, now);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} signed in (new user: {IsNewUser})", user.Id, isNewUser);
        return response;
    }

    public async Task<Result<AuthResponse>> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        if (await refreshValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var hash = RefreshToken.HashToken(request.RefreshToken);
        var current = await db.RefreshTokens.SingleOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (current is null)
        {
            return IdentityErrors.RefreshTokenInvalid;
        }

        var now = UtcNow;
        if (current.IsRevoked)
        {
            // A rotated token was used again: someone may have stolen it. End every session of this login.
            await RevokeFamilyAsync(current.FamilyId, now, "reuse_detected", cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("Refresh token reuse detected for user {UserId}; family {FamilyId} revoked", current.UserId, current.FamilyId);
            return IdentityErrors.RefreshTokenInvalid;
        }

        if (!current.IsActive(now))
        {
            return IdentityErrors.RefreshTokenInvalid;
        }

        var user = await db.Users.Include(existing => existing.Roles).SingleOrDefaultAsync(existing => existing.Id == current.UserId, cancellationToken);
        if (user is null || user.IsBlocked)
        {
            current.Revoke(now, user is null ? "user_missing" : "user_blocked");
            await db.SaveChangesAsync(cancellationToken);
            return user is null ? IdentityErrors.RefreshTokenInvalid : IdentityErrors.UserBlocked;
        }

        var rawToken = tokens.CreateRefreshToken();
        var replacement = current.Rotate(rawToken, now, tokens.RefreshTokenLifetime, client.IpAddress);
        db.RefreshTokens.Add(replacement);
        var access = tokens.CreateAccessToken(user);
        await db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(access.Token, access.ExpiresAtUtc, rawToken, replacement.ExpiresAt, false, ToAuthUser(user));
    }

    public async Task<Result> LogoutAsync(LogoutRequest request, CancellationToken cancellationToken)
    {
        if (await logoutValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var hash = RefreshToken.HashToken(request.RefreshToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(existing => existing.TokenHash == hash, cancellationToken);
        if (token is null)
        {
            // Signing out with an unknown token is not an error: the session is gone either way.
            return Result.Success();
        }

        var now = UtcNow;
        if (request.AllDevices)
        {
            var active = await db.RefreshTokens.Where(existing => existing.UserId == token.UserId && existing.RevokedAt == null).ToListAsync(cancellationToken);
            active.ForEach(existing => existing.Revoke(now, "logout_all"));
        }
        else
        {
            await RevokeFamilyAsync(token.FamilyId, now, "logout", cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    internal static AuthUser ToAuthUser(User user) =>
        new(user.Id, user.PhoneNumber, user.FullName, user.Email, user.LanguageCode, user.RoleNames, user.OwnerId, user.DriverId);

    private AuthResponse IssueTokens(User user, bool isNewUser, string? deviceName, Guid? familyId, DateTime now)
    {
        var rawToken = tokens.CreateRefreshToken();
        var refresh = RefreshToken.Issue(user.Id, rawToken, now, tokens.RefreshTokenLifetime, client.IpAddress, deviceName ?? client.UserAgent, familyId);
        db.RefreshTokens.Add(refresh);
        var access = tokens.CreateAccessToken(user);
        return new AuthResponse(access.Token, access.ExpiresAtUtc, rawToken, refresh.ExpiresAt, isNewUser, ToAuthUser(user));
    }

    private async Task RevokeFamilyAsync(Guid familyId, DateTime now, string reason, CancellationToken cancellationToken)
    {
        var family = await db.RefreshTokens.Where(token => token.FamilyId == familyId && token.RevokedAt == null).ToListAsync(cancellationToken);
        family.ForEach(token => token.Revoke(now, reason));
    }
}
