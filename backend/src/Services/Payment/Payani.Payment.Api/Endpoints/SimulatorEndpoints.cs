using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Common;
using Payani.Payment.Application.Notifications;
using Payani.Payment.Domain;

namespace Payani.Payment.Api.Endpoints;

/// <summary>
/// A stand-in for PayHere's payment page, for development without a PayHere account (PayHere:Mode = Simulator).
/// It checks the checkout hash like PayHere does, lets you pick Pay, Cancel or Fail, sends a correctly signed
/// notification through the real webhook code, then sends the browser to return_url or cancel_url.
/// The endpoints answer 404 in any other mode.
/// </summary>
public static class SimulatorEndpoints
{
    public static IEndpointRouteBuilder MapSimulatorEndpoints(this IEndpointRouteBuilder app)
    {
        var simulator = app.MapGroup("/api/payment/simulator").AllowAnonymous().DisableAntiforgery().ExcludeFromDescription();

        simulator.MapPost("/checkout", async (HttpRequest request, IOptions<PayHereOptions> options, CancellationToken cancellationToken) =>
        {
            var payHere = options.Value;
            if (payHere.Mode != PayHereMode.Simulator || !request.HasFormContentType)
            {
                return Results.NotFound();
            }

            var form = await request.ReadFormAsync(cancellationToken);
            string Get(string name) => form[name].ToString();
            var amount = decimal.TryParse(Get("amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : -1m;
            var expected = PayHereSignature.CheckoutHash(Get("merchant_id"), Get("order_id"), amount, Get("currency"), payHere.MerchantSecret ?? string.Empty);
            if (amount <= 0 || !string.Equals(expected, Get("hash"), StringComparison.Ordinal) || Get("merchant_id") != payHere.MerchantId)
            {
                return Results.Content(Page("Payment request rejected", "<p>The hash or merchant id does not match. PayHere would refuse this request.</p>"), "text/html; charset=utf-8", statusCode: StatusCodes.Status400BadRequest);
            }

            var hidden = new StringBuilder();
            foreach (var name in new[] { "order_id", "amount", "currency", "custom_1" })
            {
                hidden.Append(CultureInfo.InvariantCulture, $"<input type=\"hidden\" name=\"{name}\" value=\"{WebUtility.HtmlEncode(Get(name))}\">");
            }

            var body = $"""
                <p class="muted">Payani PayHere simulator. No money moves.</p>
                <h2>{WebUtility.HtmlEncode(Get("items"))}</h2>
                <p class="amount">{WebUtility.HtmlEncode(Get("currency"))} {WebUtility.HtmlEncode(Get("amount"))}</p>
                <p>{WebUtility.HtmlEncode(Get("first_name"))} {WebUtility.HtmlEncode(Get("last_name"))} · {WebUtility.HtmlEncode(Get("phone"))}</p>
                <p class="muted">Order {WebUtility.HtmlEncode(Get("order_id"))}</p>
                <form method="post" action="complete">
                  {hidden}
                  <button name="outcome" value="paid" class="pay">Pay now</button>
                  <button name="outcome" value="cancelled">Cancel</button>
                  <button name="outcome" value="failed">Card declined</button>
                </form>
                """;
            return Results.Content(Page("Pay with PayHere (simulator)", body), "text/html; charset=utf-8");
        });

        simulator.MapPost("/complete", async (HttpRequest request, IOptions<PayHereOptions> options, IPaymentDbContext db, PayHereNotificationService notifications, CancellationToken cancellationToken) =>
        {
            var payHere = options.Value;
            if (payHere.Mode != PayHereMode.Simulator || !request.HasFormContentType)
            {
                return Results.NotFound();
            }

            var form = await request.ReadFormAsync(cancellationToken);
            var orderId = form["order_id"].ToString();
            var payment = await db.Payments.AsNoTracking().FirstOrDefaultAsync(item => item.OrderId == orderId, cancellationToken);
            if (payment is null)
            {
                return Results.NotFound();
            }

            var (status, message) = form["outcome"].ToString() switch
            {
                "paid" => ("2", "Successfully completed the payment."),
                "cancelled" => ("-1", "Payment cancelled by the customer."),
                _ => ("-2", "Card declined by the issuing bank."),
            };
            var amount = PayHereSignature.FormatAmount(payment.Amount);
            var merchantId = payHere.MerchantId ?? string.Empty;
            var fields = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["merchant_id"] = merchantId,
                ["order_id"] = payment.OrderId,
                ["payment_id"] = "SIM" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture)[^10..],
                ["payhere_amount"] = amount,
                ["payhere_currency"] = payment.Currency,
                ["status_code"] = status,
                ["status_message"] = message,
                ["method"] = "TEST",
                ["card_no"] = "************1292",
                ["custom_1"] = payment.BookingId.ToString(),
                ["md5sig"] = PayHereSignature.NotifySignature(merchantId, payment.OrderId, amount, payment.Currency, status, payHere.MerchantSecret ?? string.Empty),
            };
            await notifications.HandleAsync(fields, cancellationToken);

            // Only ever redirect to the configured pages, never to a URL taken from the form.
            var target = status == "2" ? payHere.ReturnUrl : payHere.CancelUrl;
            return Results.Redirect(target.Replace("{bookingId}", payment.BookingId.ToString(), StringComparison.Ordinal));
        });

        return app;
    }

    private static string Page(string title, string body) => $$"""
        <!DOCTYPE html>
        <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{{WebUtility.HtmlEncode(title)}}</title>
        <style>
          body { font-family: system-ui, sans-serif; background: #f4f6f8; margin: 0; padding: 2rem 1rem; color: #1f2933; }
          main { max-width: 420px; margin: 0 auto; background: #fff; border-radius: 12px; padding: 1.5rem; box-shadow: 0 2px 12px rgba(0,0,0,.08); }
          h1 { font-size: 1.1rem; margin-top: 0; } h2 { font-size: 1rem; }
          .amount { font-size: 1.8rem; font-weight: 700; margin: .5rem 0; }
          .muted { color: #6b7785; font-size: .85rem; }
          button { display: block; width: 100%; padding: .8rem; margin-top: .6rem; border-radius: 8px; border: 1px solid #c5ccd3; background: #fff; font-size: 1rem; cursor: pointer; }
          button.pay { background: #0b6e4f; color: #fff; border-color: #0b6e4f; }
        </style></head>
        <body><main><h1>{{WebUtility.HtmlEncode(title)}}</h1>{{body}}</main></body></html>
        """;
}
