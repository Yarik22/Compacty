using System.Globalization;
using System.Text.Json;
using Compacty.Palletization.Domain;

namespace Compacty.Palletization.Host;

public static partial class HostContract
{
    private static Ratio ParseRatio(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var raw = element.GetString();
            if (raw is null)
            {
                throw new HostProtocolException(ErrorInvalidRequest, $"{path}: ratio string must not be null.");
            }

            return ParseRatioString(raw, path);
        }

        if (element.ValueKind == JsonValueKind.Number)
        {
            // Parse exactly from the JSON number token to avoid binary float drift.
            var raw = element.GetRawText();
            return ParseRatioString(raw, path);
        }

        throw new HostProtocolException(ErrorInvalidRequest, $"{path}: ratio must be a string or number.");
    }

    private static Ratio? ParseOptionalRatio(JsonElement? element, string path)
    {
        if (element is null)
        {
            return null;
        }

        var value = element.Value;
        if (value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return ParseRatio(value, path);
    }

    private static Ratio ParseRatioString(string raw, string path)
    {
        raw = raw.Trim();
        if (raw.Length == 0)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"{path}: ratio must not be empty.");
        }

        var slash = raw.IndexOf('/');
        try
        {
            if (slash >= 0)
            {
                if (raw.IndexOf('/', slash + 1) >= 0)
                {
                    throw new HostProtocolException(ErrorInvalidRequest, $"{path}: invalid ratio '{raw}'.");
                }

                var numText = raw[..slash].Trim();
                var denText = raw[(slash + 1)..].Trim();
                if (!long.TryParse(numText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) ||
                    !long.TryParse(denText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var den))
                {
                    throw new HostProtocolException(ErrorInvalidRequest, $"{path}: invalid ratio '{raw}'.");
                }

                return Ratio.Create(num, den);
            }

            if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole))
            {
                return Ratio.FromWhole(whole);
            }

            if (TryParseDecimalRatio(raw, out var ratio))
            {
                return ratio;
            }
        }
        catch (HostProtocolException)
        {
            throw;
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or OverflowException or FormatException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"{path}: invalid ratio '{raw}' ({ex.Message}).");
        }

        throw new HostProtocolException(ErrorInvalidRequest, $"{path}: invalid ratio '{raw}'.");
    }

    private static bool TryParseDecimalRatio(string raw, out Ratio ratio)
    {
        ratio = default;
        var s = raw.Trim();
        var sign = 1;
        if (s.StartsWith('+'))
        {
            s = s[1..];
        }
        else if (s.StartsWith('-'))
        {
            sign = -1;
            s = s[1..];
        }

        if (s.Length == 0)
        {
            return false;
        }

        var dot = s.IndexOf('.');
        string intPart;
        string fracPart;
        if (dot < 0)
        {
            intPart = s;
            fracPart = string.Empty;
        }
        else
        {
            if (s.IndexOf('.', dot + 1) >= 0)
            {
                return false;
            }

            intPart = s[..dot];
            fracPart = s[(dot + 1)..];
        }

        if (intPart.Length == 0)
        {
            intPart = "0";
        }

        if (!intPart.All(char.IsAsciiDigit) || !fracPart.All(char.IsAsciiDigit))
        {
            return false;
        }

        if (sign < 0)
        {
            if (intPart.Trim('0').Length != 0 || fracPart.Trim('0').Length != 0)
            {
                return false;
            }
        }

        // Exact decimal: value = (intPart.fracPart) / 10^fracDigits
        var digits = (intPart + fracPart).TrimStart('0');
        if (digits.Length == 0)
        {
            ratio = Ratio.Zero;
            return true;
        }

        if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var numerator))
        {
            // Too many digits for Int64 numerator; fall back to decimal parsing with checked scale.
            // This keeps it exact for reasonable inputs.
            if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var dec) || dec < 0)
            {
                return false;
            }

            return TryDecimalToRatio(dec, out ratio);
        }

        var scale = fracPart.Length;
        long denominator = 1;
        for (var i = 0; i < scale; i++)
        {
            checked { denominator *= 10; }
        }

        ratio = Ratio.Create(numerator, denominator);
        return true;
    }

    private static bool TryDecimalToRatio(decimal value, out Ratio ratio)
    {
        ratio = default;
        if (value < 0)
        {
            return false;
        }

        // decimal has a 96-bit integer mantissa and a scale 0..28.
        var bits = decimal.GetBits(value);
        var mantissa = (new Int128((uint)bits[2], (ulong)(uint)bits[1] << 32 | (uint)bits[0]));
        var scale = (bits[3] >> 16) & 0xFF;
        Int128 den = 1;
        for (var i = 0; i < scale; i++)
        {
            den *= 10;
        }

        // Reduce via Ratio.Create by converting through long if possible.
        if (mantissa <= long.MaxValue && den <= long.MaxValue)
        {
            ratio = Ratio.Create((long)mantissa, (long)den);
            return true;
        }

        // Manual reduction for large decimal mantissa.
        var g = Gcd(mantissa, den);
        mantissa /= g;
        den /= g;
        if (mantissa > long.MaxValue || den > long.MaxValue)
        {
            throw new HostProtocolException(ErrorInvalidRequest, "Ratio is too large.");
        }

        ratio = Ratio.Create((long)mantissa, (long)den);
        return true;
    }

    private static Int128 Gcd(Int128 a, Int128 b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }

    private static OrientationSet ParseOrientations(List<string>? names, string path)
    {
        if (names is null)
        {
            return OrientationSet.All;
        }

        if (names.Count == 0)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"{path}: allowedOrientations must not be empty.");
        }

        var list = new List<Orientation>(names.Count);
        for (var i = 0; i < names.Count; i++)
        {
            list.Add(ParseOrientation(names[i], $"{path}[{i}]"));
        }

        try
        {
            return new OrientationSet(list.ToArray());
        }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"{path}: {ex.Message}");
        }
    }

    private static Orientation ParseOrientation(string? name, string path)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"{path}: orientation must not be empty.");
        }

        // Numeric names are forbidden.
        if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            throw new HostProtocolException(ErrorInvalidRequest, $"{path}: numeric orientation '{name}' is not allowed; use a name like WDH.");
        }

        if (Enum.TryParse<Orientation>(name, ignoreCase: true, out var value) && Enum.IsDefined(value))
        {
            return value;
        }

        throw new HostProtocolException(ErrorInvalidRequest, $"{path}: unknown orientation '{name}'. Allowed: {string.Join(", ", OrientationNames)}.");
    }
}

