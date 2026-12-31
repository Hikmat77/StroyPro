namespace StroyPro.Domain.Rules;

public static class PhoneNumber
{
    /// <summary>«93 123-45-67», «992931234567», «+992 93…» → «+992931234567». Иначе null.</summary>
    public static string? Normalize(string? input)
    {
        var digits = new string((input ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.StartsWith("00992"))
            digits = digits[2..];
        if (digits.Length == 9)
            digits = "992" + digits;
        return digits.Length == 12 && digits.StartsWith("992") ? "+" + digits : null;
    }
}
