using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Sahyog.Api.Domain;

/// <summary>
/// Indian mobile numbers are stored in one standard form, "+91XXXXXXXXXX", so that
/// "98765 43210", "09876543210" and "+91-98765-43210" are all the same account.
/// The phone number is the login name (Identity UserName).
/// </summary>
public static partial class PhoneNumber
{
    [GeneratedRegex(@"^[6-9]\d{9}$")]
    private static partial Regex TenDigitMobile();

    public static bool TryNormalize(string? input, [NotNullWhen(true)] out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(input)) return false;

        // Keep digits only (drops spaces, dashes, brackets and the leading '+').
        var digits = new string(input.Where(char.IsDigit).ToArray());

        if (digits.Length == 12 && digits.StartsWith("91")) digits = digits[2..];
        else if (digits.Length == 11 && digits.StartsWith('0')) digits = digits[1..];

        if (!TenDigitMobile().IsMatch(digits)) return false;

        normalized = "+91" + digits;
        return true;
    }
}
