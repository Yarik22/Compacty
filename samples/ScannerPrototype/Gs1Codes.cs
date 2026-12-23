namespace Compacty.Palletization.ScanPrototype;

internal enum ParsedCodeKind
{
    Gtin14,
    Sscc,
    Opaque,
}

internal sealed record ParsedCode(
    ParsedCodeKind Kind,
    string Value,
    string Raw,
    string ItemReference = "",
    string Gtin13 = "")
{
    public string KindName => Kind switch
    {
        ParsedCodeKind.Gtin14 => "GTIN-14",
        ParsedCodeKind.Sscc => "SSCC",
        _ => "code",
    };
}

internal static class Gs1Codes
{
    private static readonly string[] SymbologyPrefixes = ["]C1", "]d2", "]Q3", "]e0", "]J1"];
    private static readonly Dictionary<string, int> FixedLengthAis = new(StringComparer.Ordinal)
    {
        ["00"] = 18,
        ["01"] = 14,
        ["02"] = 14,
        ["11"] = 6,
        ["12"] = 6,
        ["13"] = 6,
        ["15"] = 6,
        ["16"] = 6,
        ["17"] = 6,
        ["20"] = 2,
    };
    private static readonly HashSet<string> VariableAis = new(StringComparer.Ordinal)
    {
        "10", "21", "22", "30", "37",
        "90", "91", "92", "93", "94", "95", "96", "97", "98", "99",
    };

    public static bool TryParse(string rawInput, out ParsedCode? parsed, out string? error)
    {
        parsed = null;
        error = null;
        var original = rawInput.Trim();
        if (original.Length == 0)
        {
            parsed = new ParsedCode(ParsedCodeKind.Opaque, "", original);
            return true;
        }

        var input = StripSymbologyPrefix(original);
        input = input.Trim();
        if (input.Length == 0)
        {
            parsed = new ParsedCode(ParsedCodeKind.Opaque, "", original);
            return true;
        }

        if (input.StartsWith('('))
        {
            return ParseParenthesized(input, original, out parsed, out error);
        }

        if (IsAllDigits(input))
        {
            switch (input.Length)
            {
                case 14:
                    return TryMakeGtin(input, original, out parsed, out error);
                case 13:
                case 12:
                case 8:
                    if (!ValidateCheckDigit(input, out var gtinError))
                    {
                        error = gtinError;
                        return false;
                    }

                    var gtin14 = input.Length switch
                    {
                        13 => "0" + input,
                        12 => "00" + input,
                        _ => "000000" + input,
                    };
                    return TryMakeGtin(gtin14, original, out parsed, out error, alreadyValidated: true);
                case 18:
                    return TryMakeSscc(input, original, out parsed, out error);
            }

            if (input.Length >= 16 && (input.StartsWith("00", StringComparison.Ordinal) ||
                                       input.StartsWith("01", StringComparison.Ordinal) ||
                                       input.StartsWith("02", StringComparison.Ordinal)))
            {
                return ParseElementString(input, original, out parsed, out error);
            }
        }
        else if (input.Contains('\u001D') || input.StartsWith("00", StringComparison.Ordinal) ||
                 input.StartsWith("01", StringComparison.Ordinal) || input.StartsWith("02", StringComparison.Ordinal))
        {
            return ParseElementString(input, original, out parsed, out error);
        }

        parsed = new ParsedCode(ParsedCodeKind.Opaque, input, original);
        return true;
    }

    public static char ComputeCheckDigit(string body)
    {
        var sum = 0;
        var weight = 3;
        for (var i = body.Length - 1; i >= 0; i--)
        {
            var digit = body[i] - '0';
            sum += digit * weight;
            weight = weight == 3 ? 1 : 3;
        }

        return (char)('0' + ((10 - (sum % 10)) % 10));
    }

    private static string StripSymbologyPrefix(string input)
    {
        var value = input;
        if (value.Length > 0 && value[0] == '\u001D')
        {
            value = value[1..];
        }

        foreach (var prefix in SymbologyPrefixes)
        {
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                value = value[prefix.Length..];
                break;
            }
        }

        if (value.Length > 0 && value[0] == '\u001D')
        {
            value = value[1..];
        }

        return value.Trim();
    }

    private static bool ParseParenthesized(string input, string original, out ParsedCode? parsed, out string? error)
    {
        parsed = null;
        error = null;
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var index = 0;
        while (index < input.Length)
        {
            if (input[index] != '(')
            {
                error = $"unexpected character '{input[index]}' in GS1 data";
                return false;
            }

            var close = input.IndexOf(')', index + 1);
            if (close < 0)
            {
                error = "unclosed '(' in GS1 data";
                return false;
            }

            var ai = input[(index + 1)..close].Trim();
            if (ai.Length == 0 || !IsAllDigits(ai))
            {
                error = $"invalid GS1 AI '({ai})'";
                return false;
            }

            index = close + 1;
            if (FixedLengthAis.TryGetValue(ai, out var length))
            {
                if (index + length > input.Length)
                {
                    error = $"AI ({ai}) expects {length} characters";
                    return false;
                }

                var value = input.Substring(index, length);
                fields.TryAdd(ai, value);
                index += length;
            }
            else if (VariableAis.Contains(ai))
            {
                var next = input.IndexOf('(', index);
                var value = next >= 0 ? input[index..next] : input[index..];
                value = value.Replace("\u001D", "", StringComparison.Ordinal);
                fields.TryAdd(ai, value);
                index = next >= 0 ? next : input.Length;
            }
            else
            {
                error = $"unsupported GS1 AI ({ai})";
                return false;
            }
        }

        return BuildFromFields(fields, original, out parsed, out error);
    }

    private static bool ParseElementString(string input, string original, out ParsedCode? parsed, out string? error)
    {
        parsed = null;
        error = null;
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var index = 0;
        while (index < input.Length)
        {
            while (index < input.Length && input[index] == '\u001D')
            {
                index++;
            }

            if (index >= input.Length)
            {
                break;
            }

            if (index + 2 > input.Length)
            {
                error = "truncated GS1 AI";
                return false;
            }

            var ai = input.Substring(index, 2);
            if (!IsAllDigits(ai))
            {
                error = $"invalid GS1 AI '{ai}'";
                return false;
            }

            index += 2;
            if (FixedLengthAis.TryGetValue(ai, out var length))
            {
                if (index + length > input.Length)
                {
                    error = $"AI ({ai}) expects {length} characters";
                    return false;
                }

                var value = input.Substring(index, length);
                fields.TryAdd(ai, value);
                index += length;
            }
            else if (VariableAis.Contains(ai))
            {
                var separator = input.IndexOf('\u001D', index);
                var value = separator >= 0 ? input[index..separator] : input[index..];
                fields.TryAdd(ai, value);
                index = separator >= 0 ? separator : input.Length;
            }
            else
            {
                error = $"unsupported GS1 AI ({ai})";
                return false;
            }
        }

        return BuildFromFields(fields, original, out parsed, out error);
    }

    private static bool BuildFromFields(
        Dictionary<string, string> fields,
        string original,
        out ParsedCode? parsed,
        out string? error)
    {
        parsed = null;
        error = null;
        var hasSscc = fields.TryGetValue("00", out var sscc);
        var hasGtin = fields.TryGetValue("01", out var gtin);
        if (hasSscc && hasGtin)
        {
            error = "GS1 data contains both AI (00) SSCC and AI (01) GTIN-14";
            return false;
        }

        if (hasSscc)
        {
            return TryMakeSscc(sscc!, original, out parsed, out error);
        }

        if (hasGtin)
        {
            if (gtin!.Length != 14)
            {
                error = "AI (01) GTIN-14 must be 14 digits";
                return false;
            }

            return TryMakeGtin(gtin, original, out parsed, out error);
        }

        error = "GS1 data has no AI (01) GTIN-14 or AI (00) SSCC";
        return false;
    }

    private static bool TryMakeGtin(string gtin14, string original, out ParsedCode? parsed, out string? error, bool alreadyValidated = false)
    {
        parsed = null;
        error = null;
        if (gtin14.Length != 14 || !IsAllDigits(gtin14))
        {
            error = "GTIN-14 must be 14 digits";
            return false;
        }

        if (!alreadyValidated && !ValidateCheckDigit(gtin14, out error))
        {
            return false;
        }

        var itemReference = gtin14.Substring(1, 12);
        var gtin13 = itemReference + ComputeCheckDigit(itemReference);
        parsed = new ParsedCode(ParsedCodeKind.Gtin14, gtin14, original, itemReference, gtin13);
        return true;
    }

    private static bool TryMakeSscc(string sscc, string original, out ParsedCode? parsed, out string? error)
    {
        parsed = null;
        error = null;
        if (sscc.Length != 18 || !IsAllDigits(sscc))
        {
            error = "SSCC must be 18 digits";
            return false;
        }

        if (!ValidateCheckDigit(sscc, out error))
        {
            return false;
        }

        parsed = new ParsedCode(ParsedCodeKind.Sscc, sscc, original);
        return true;
    }

    private static bool ValidateCheckDigit(string digits, out string? error)
    {
        error = null;
        if (digits.Length < 2 || !IsAllDigits(digits))
        {
            error = "code must contain digits only";
            return false;
        }

        var body = digits[..^1];
        var expected = ComputeCheckDigit(body);
        if (digits[^1] != expected)
        {
            error = $"invalid check digit (expected {expected}, got {digits[^1]})";
            return false;
        }

        return true;
    }

    private static bool IsAllDigits(string value)
    {
        if (value.Length == 0)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (ch < '0' || ch > '9')
            {
                return false;
            }
        }

        return true;
    }
}
