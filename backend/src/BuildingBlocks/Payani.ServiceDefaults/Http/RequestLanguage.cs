using Microsoft.AspNetCore.Http;
using Payani.BuildingBlocks.Application.Abstractions;

namespace Payani.ServiceDefaults.Http;

/// <summary>
/// Language for stop names: the ?lang= query value, then the signed-in user's language, then Accept-Language,
/// then English. Payani supports en, ta and si.
/// </summary>
public static class RequestLanguage
{
    private static readonly string[] Supported = ["en", "ta", "si"];

    public static string Resolve(HttpContext http, ICurrentUser currentUser, string? lang)
    {
        if (Normalize(lang) is { } fromQuery)
        {
            return fromQuery;
        }

        if (currentUser.IsAuthenticated)
        {
            return Normalize(currentUser.LanguageCode) ?? "en";
        }

        var header = http.Request.Headers.AcceptLanguage.ToString();
        foreach (var part in header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Normalize(part.Split(';')[0]) is { } fromHeader)
            {
                return fromHeader;
            }
        }

        return "en";
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length < 2)
        {
            return null;
        }

        var code = value[..2].ToLowerInvariant();
        return Supported.Contains(code) ? code : null;
    }
}
