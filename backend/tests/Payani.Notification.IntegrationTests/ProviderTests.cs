using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Payani.Notification.Application;
using Payani.Notification.Infrastructure.Email;
using Payani.Notification.Infrastructure.Push;
using Payani.Notification.Infrastructure.Sms;

namespace Payani.Notification.IntegrationTests;

/// <summary>The provider clients against recorded answers (no network).</summary>
public sealed class ProviderTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TextLk_gets_the_number_without_plus_the_sender_id_and_the_bearer_key()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, """{"status":"success","message":"Your message was successfully delivered","data":{"uid":"6748abc","to":"94771234567","status":"Delivered","cost":"1","sms_count":1}}""");
        var sender = new TextLkSmsSender(
            new HttpClient(handler) { BaseAddress = new Uri("https://app.text.lk/api/v3/") },
            Options.Create(new SmsOptions { TextLk = new TextLkOptions { ApiKey = "test-key", SenderId = "Payani" } }),
            NullLogger<TextLkSmsSender>.Instance);

        var result = await sender.SendAsync("+94771234567", "வணக்கம்", Cancel);

        result.ShouldBe(DeliveryResult.Sent("6748abc"));
        handler.Request.ShouldNotBeNull().RequestUri!.ToString().ShouldBe("https://app.text.lk/api/v3/sms/send");
        handler.Request.Headers.Authorization!.ToString().ShouldBe("Bearer test-key");
        using var body = JsonDocument.Parse(handler.Body!);
        body.RootElement.GetProperty("recipient").GetString().ShouldBe("94771234567");
        body.RootElement.GetProperty("sender_id").GetString().ShouldBe("Payani");
        body.RootElement.GetProperty("type").GetString().ShouldBe("plain");
        body.RootElement.GetProperty("message").GetString().ShouldBe("வணக்கம்");
    }

    [Fact]
    public async Task TextLk_errors_become_failed_results()
    {
        var handler = new RecordingHandler(HttpStatusCode.Unauthorized, """{"status":"error","message":"Unauthenticated."}""");
        var sender = new TextLkSmsSender(
            new HttpClient(handler) { BaseAddress = new Uri("https://app.text.lk/api/v3/") },
            Options.Create(new SmsOptions { TextLk = new TextLkOptions { ApiKey = "wrong", SenderId = "Payani" } }),
            NullLogger<TextLkSmsSender>.Instance);

        var result = await sender.SendAsync("+94771234567", "Hi", Cancel);

        result.Succeeded.ShouldBeFalse();
        result.Error.ShouldBe("Text.lk 401: Unauthenticated.");
    }

    [Fact]
    public async Task Expo_tickets_map_to_results_and_DeviceNotRegistered_marks_the_token_gone()
    {
        var handler = new RecordingHandler(HttpStatusCode.OK, """
            {"data":[
              {"status":"ok","id":"XXXX-1"},
              {"status":"error","message":"\"ExponentPushToken[b]\" is not a registered push notification recipient","details":{"error":"DeviceNotRegistered"}},
              {"status":"error","message":"Message too big","details":{"error":"MessageTooBig"}}
            ]}
            """);
        var sender = new ExpoPushSender(
            new HttpClient(handler) { BaseAddress = new Uri("https://exp.host/--/api/v2/") },
            Options.Create(new PushOptions { ExpoAccessToken = "expo-secret" }),
            NullLogger<ExpoPushSender>.Instance);
        var data = new Dictionary<string, string> { ["type"] = "booking" };

        var results = await sender.SendAsync(
            [new PushMessage("ExponentPushToken[a]", "T", "B", data), new PushMessage("ExponentPushToken[b]", "T", "B", data), new PushMessage("ExponentPushToken[c]", "T", "B", data)],
            Cancel);

        results[0].ShouldBe(DeliveryResult.Sent("XXXX-1"));
        results[1].RecipientGone.ShouldBeTrue();
        results[2].Succeeded.ShouldBeFalse();
        results[2].RecipientGone.ShouldBeFalse();
        handler.Request!.Headers.Authorization!.ToString().ShouldBe("Bearer expo-secret");
        using var body = JsonDocument.Parse(handler.Body!);
        body.RootElement.GetArrayLength().ShouldBe(3);
        body.RootElement[0].GetProperty("to").GetString().ShouldBe("ExponentPushToken[a]");
        body.RootElement[0].GetProperty("channelId").GetString().ShouldBe("default");
        body.RootElement[0].GetProperty("data").GetProperty("type").GetString().ShouldBe("booking");
    }

    [Fact]
    public void Email_html_is_escaped_and_links_are_clickable()
    {
        var html = SmtpEmailSender.ToHtml("Booking <1>", "Hello <b>Kavitha</b>,\n\nTickets: https://payani.lk/t/AB12\nThanks");

        html.ShouldContain("<title>Booking &lt;1&gt;</title>");
        html.ShouldContain("Hello &lt;b&gt;Kavitha&lt;/b&gt;,");
        html.ShouldContain("<a href=\"https://payani.lk/t/AB12\"");
        html.ShouldContain("<br>Thanks");
    }

    private sealed class RecordingHandler(HttpStatusCode status, string response) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
}
