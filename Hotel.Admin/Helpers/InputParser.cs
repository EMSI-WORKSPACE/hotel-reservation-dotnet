using System.Globalization;

namespace Hotel.Admin.Helpers;

// Parses numbers typed in forms. Accepts "12.5" and "12,5" whatever the Windows culture.
public static class InputParser
{
    public static bool TryDecimal(string? text, out decimal value)
    {
        return decimal.TryParse((text ?? "").Trim().Replace(" ", "").Replace(',', '.'),
            NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryInt(string? text, out int value)
    {
        return int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}