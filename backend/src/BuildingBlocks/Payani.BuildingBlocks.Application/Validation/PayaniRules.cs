using System.Text.RegularExpressions;
using FluentValidation;

namespace Payani.BuildingBlocks.Application.Validation;

/// <summary>Reusable FluentValidation rules for Sri Lankan data.</summary>
public static partial class PayaniRules
{
    /// <summary>
    /// Phone numbers in E.164 form. Sri Lankan mobiles are +947XXXXXXXX; diaspora payers can use any country code.
    /// </summary>
    public static IRuleBuilderOptions<T, string> E164Phone<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches(E164Regex()).WithMessage("Enter the phone number in international form, for example +94771234567.");

    public static IRuleBuilderOptions<T, string> SriLankaMobile<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches(SriLankaMobileRegex()).WithMessage("Enter a Sri Lankan mobile number, for example +94771234567.");

    /// <summary>Old NIC (9 digits + V/X) or new NIC (12 digits).</summary>
    public static IRuleBuilderOptions<T, string> SriLankaNic<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches(NicRegex()).WithMessage("Enter a valid NIC number (123456789V or 200012345678).");

    /// <summary>Normalises 07XXXXXXXX, 947XXXXXXXX and +947XXXXXXXX to +947XXXXXXXX; returns the input trimmed otherwise.</summary>
    public static string NormalizeSriLankaPhone(string phone)
    {
        ArgumentNullException.ThrowIfNull(phone);
        var digits = new string(phone.Where(c => char.IsDigit(c) || c == '+').ToArray());
        if (digits.StartsWith("07", StringComparison.Ordinal) && digits.Length == 10)
        {
            return "+94" + digits[1..];
        }

        if (digits.StartsWith("947", StringComparison.Ordinal) && digits.Length == 11)
        {
            return "+" + digits;
        }

        return digits;
    }

    [GeneratedRegex(@"^\+[1-9]\d{7,14}$")]
    private static partial Regex E164Regex();

    [GeneratedRegex(@"^\+947\d{8}$")]
    private static partial Regex SriLankaMobileRegex();

    [GeneratedRegex(@"^(\d{9}[VvXx]|\d{12})$")]
    private static partial Regex NicRegex();
}
