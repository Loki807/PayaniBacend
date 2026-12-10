using System.Globalization;
using Payani.BuildingBlocks.Domain;

namespace Payani.Notification.Application.Templates;

/// <summary>
/// How values look inside messages, the same in every language: dates and times in Sri Lanka time with Western
/// digits (what Sri Lankan SMS readers expect in all three languages) and amounts with two decimals.
/// </summary>
public static class MessageFormat
{
    /// <summary>What the log stores instead of a login code.</summary>
    public const string MaskedCode = "******";

    public static string Date(DateTime utc) => SriLankaTime.ToLocal(utc).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    public static string Time(DateTime utc) => SriLankaTime.ToLocal(utc).ToString("h:mm tt", CultureInfo.InvariantCulture);

    public static string Money(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);

    public static string Seats(IReadOnlyList<string> seatNumbers, int passengerCount) =>
        seatNumbers.Count > 0 ? string.Join(", ", seatNumbers) : passengerCount.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The public ticket page of the website: it draws one QR code per ticket code, so a passenger without the app
    /// (for example when family abroad booked for them) can still board. At most six codes keep the SMS short.
    /// </summary>
    public static string TicketLink(string webBaseUrl, IReadOnlyList<string> ticketCodes) =>
        ticketCodes.Count == 0
            ? webBaseUrl.TrimEnd('/') + "/bookings"
            : $"{webBaseUrl.TrimEnd('/')}/t/{string.Join('.', ticketCodes.Take(6))}";
}
