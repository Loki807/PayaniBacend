using Payani.Identity.Application.Abstractions;

namespace Payani.Identity.Api.Services;

public sealed class HttpClientContext(IHttpContextAccessor accessor) : IClientContext
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent
    {
        get
        {
            var value = accessor.HttpContext?.Request.Headers.UserAgent.ToString();
            return string.IsNullOrWhiteSpace(value) ? null : value.Length <= 100 ? value : value[..100];
        }
    }
}
