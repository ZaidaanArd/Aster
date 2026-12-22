using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace DynamicIsland.Services;

public enum ClipKind
{
    Link,
    Color,
    Math
}

/// <summary>
/// What the island offers for a piece of copied text: the label it shows, an optional detail,
/// and the value a click acts on (the link to open, or the text to copy).
/// </summary>
public sealed record ClipSuggestion(ClipKind Kind, string Label, string? Detail, string Value, Color? Swatch = null);

/// <summary>
/// Recognises links, colour codes and simple sums in copied text. Pure and offline: nothing is
/// evaluated with a script engine and nothing leaves the PC.
/// </summary>
public static class ClipboardSmart
{
    private const int MaxLinkLength = 2048;
    private const int MaxMathLength = 64;

    private static readonly Regex HexColor = new("^#(?<hex>[0-9a-fA-F]{3}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.Compiled);

    private static readonly Regex RgbColor = new(
        @"^rgba?\(\s*(?<r>\d{1,3})\s*,\s*(?<g>\d{1,3})\s*,\s*(?<b>\d{1,3})\s*(,\s*(?<a>0|1|0?\.\d+)\s*)?\)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Dates and phone numbers look like sums ("2026-12-11", "0812-3456") but aren't.
    private static readonly Regex DateLike = new(@"^\d{4}-\d{1,2}-\d{1,2}$|^\d{1,2}[/-]\d{1,2}[/-]\d{2,4}$", RegexOptions.Compiled);
    private static readonly Regex LeadingZeroNumber = new(@"(?<![\d.])0\d", RegexOptions.Compiled);
    private static readonly Regex Thousands = new(@"(?<=\d),(?=\d{3}(?!\d))", RegexOptions.Compiled);

    public static ClipSuggestion? Classify(string? text)
    {
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value) || value.Contains('\n') || value.Contains('\r'))
        {
            return null;
        }

        return AsColor(value) ?? AsLink(value) ?? AsMath(value);
    }

    // ───────────────────────── Links ─────────────────────────

    private static ClipSuggestion? AsLink(string text)
    {
        if (text.Length > MaxLinkLength || text.Contains(' '))
        {
            return null;
        }

        var candidate = text.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + text : text;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrEmpty(uri.Host))
        {
            return null;
        }

        var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        var path = uri.PathAndQuery == "/" ? null : Uri.UnescapeDataString(uri.PathAndQuery);
        return new ClipSuggestion(ClipKind.Link, host, path, uri.AbsoluteUri);
    }

    // ───────────────────────── Colours ─────────────────────────

    private static ClipSuggestion? AsColor(string text)
    {
        var hex = HexColor.Match(text);
        if (hex.Success)
        {
            var digits = hex.Groups["hex"].Value;
            if (digits.Length == 3)
            {
                digits = string.Concat(digits.Select(c => new string(c, 2)));
            }

            var r = Convert.ToByte(digits[..2], 16);
            var g = Convert.ToByte(digits[2..4], 16);
            var b = Convert.ToByte(digits[4..6], 16);
            // Eight digits are read the CSS way (#RRGGBBAA), as design tools and the web copy them.
            var a = digits.Length == 8 ? Convert.ToByte(digits[6..8], 16) : (byte)255;
            var rgb = FormatRgb(r, g, b, a);
            return new ClipSuggestion(ClipKind.Color, "#" + digits.ToUpperInvariant(), rgb, rgb, Color.FromArgb(a, r, g, b));
        }

        var match = RgbColor.Match(text);
        if (!match.Success)
        {
            return null;
        }

        if (!byte.TryParse(match.Groups["r"].Value, out var red) ||
            !byte.TryParse(match.Groups["g"].Value, out var green) ||
            !byte.TryParse(match.Groups["b"].Value, out var blue))
        {
            return null;
        }

        var alpha = match.Groups["a"].Success
            ? (byte)Math.Round(double.Parse(match.Groups["a"].Value, CultureInfo.InvariantCulture) * 255)
            : (byte)255;
        var hexText = alpha == 255
            ? $"#{red:X2}{green:X2}{blue:X2}"
            : $"#{red:X2}{green:X2}{blue:X2}{alpha:X2}";
        return new ClipSuggestion(ClipKind.Color, hexText, FormatRgb(red, green, blue, alpha), hexText, Color.FromArgb(alpha, red, green, blue));
    }

    private static string FormatRgb(byte r, byte g, byte b, byte a) =>
        a == 255
            ? $"rgb({r}, {g}, {b})"
            : $"rgba({r}, {g}, {b}, {(a / 255.0).ToString("0.##", CultureInfo.InvariantCulture)})";

    // ───────────────────────── Sums ─────────────────────────

    private static ClipSuggestion? AsMath(string text)
    {
        var expression = text.TrimEnd('=', ' ');
        if (expression.Length is 0 or > MaxMathLength || DateLike.IsMatch(expression))
        {
            return null;
        }

        // 1,000 is a thousands separator; any other comma is not something we read.
        expression = Thousands.Replace(expression, string.Empty);
        if (expression.Contains(',') || LeadingZeroNumber.IsMatch(expression))
        {
            return null;
        }

        var parser = new SumParser(expression);
        if (!parser.TryEvaluate(out var result) || double.IsNaN(result) || double.IsInfinity(result))
        {
            return null;
        }

        var answer = FormatNumber(result);
        return new ClipSuggestion(ClipKind.Math, "= " + answer, expression, answer);
    }

    public static string FormatNumber(double value)
    {
        if (Math.Abs(value) < 1e15 && Math.Abs(value - Math.Round(value)) < 1e-9)
        {
            return Math.Round(value).ToString("0", CultureInfo.InvariantCulture);
        }

        return value.ToString("G10", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A small recursive-descent reader for + − × ÷ ^ %, brackets and unary minus. "x" counts as
    /// times only with spaces around it, so "1920x1080" stays a screen size.
    /// </summary>
    private sealed class SumParser
    {
        private readonly List<string> _tokens = new();
        private int _pos;
        private int _binaryOps;
        private bool _valid = true;
        private bool _onlyTightMinus = true;

        public SumParser(string text)
        {
            Tokenize(text);
        }

        private void Tokenize(string text)
        {
            var i = 0;
            while (i < text.Length)
            {
                var c = text[i];
                if (c == ' ')
                {
                    i++;
                    continue;
                }

                if (char.IsAsciiDigit(c) || c == '.')
                {
                    var start = i;
                    while (i < text.Length && (char.IsAsciiDigit(text[i]) || text[i] == '.'))
                    {
                        i++;
                    }

                    _tokens.Add(text[start..i]);
                    continue;
                }

                var op = c switch
                {
                    '+' or '-' or '*' or '/' or '^' or '%' or '(' or ')' => c.ToString(),
                    '×' => "*",
                    '÷' => "/",
                    '−' => "-",
                    'x' or 'X' when IsSpaced(text, i) => "*",
                    _ => null
                };

                if (op is null)
                {
                    _valid = false;
                    return;
                }

                // "10-20" may well be a range, so an unspaced minus only counts next to other operators.
                if (op is "+" or "*" or "/" or "^" || (op == "-" && IsSpaced(text, i)))
                {
                    _onlyTightMinus = false;
                }

                _tokens.Add(op);
                i++;
            }
        }

        private static bool IsSpaced(string text, int i) =>
            i > 0 && i < text.Length - 1 && text[i - 1] == ' ' && text[i + 1] == ' ';

        public bool TryEvaluate(out double result)
        {
            result = 0;
            if (!_valid || _tokens.Count == 0 || _onlyTightMinus)
            {
                return false;
            }

            try
            {
                result = Expression();
                return _pos == _tokens.Count && _binaryOps > 0;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private string? Peek => _pos < _tokens.Count ? _tokens[_pos] : null;

        private double Expression()
        {
            var value = Term();
            while (Peek is "+" or "-")
            {
                var op = _tokens[_pos++];
                _binaryOps++;
                var right = Term();
                value = op == "+" ? value + right : value - right;
            }

            return value;
        }

        private double Term()
        {
            var value = Power();
            while (Peek is "*" or "/")
            {
                var op = _tokens[_pos++];
                _binaryOps++;
                var right = Power();
                value = op == "*" ? value * right : value / right;
            }

            return value;
        }

        private double Power()
        {
            var value = Unary();
            if (Peek == "^")
            {
                _pos++;
                _binaryOps++;
                // Right-associative: 2^3^2 is 2^9.
                value = Math.Pow(value, Power());
            }

            return value;
        }

        private double Unary()
        {
            if (Peek == "-")
            {
                _pos++;
                return -Unary();
            }

            if (Peek == "+")
            {
                _pos++;
                return Unary();
            }

            var value = Primary();
            while (Peek == "%")
            {
                _pos++;
                value /= 100;
            }

            return value;
        }

        private double Primary()
        {
            var token = Peek ?? throw new FormatException();
            _pos++;
            if (token == "(")
            {
                var inner = Expression();
                if (Peek != ")")
                {
                    throw new FormatException();
                }

                _pos++;
                return inner;
            }

            if (!double.TryParse(token, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ||
                token.Count(ch => ch == '.') > 1)
            {
                throw new FormatException();
            }

            return number;
        }
    }
}
