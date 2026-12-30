using System.Globalization;

namespace KillerTools.Engine.Security;

public readonly record struct PasswordStrengthResult(double Entropy, int CharsetLength, int PasswordLength, string CrackDurationFormatted, double SecondsToCrack, double Score)
{
    // A password people have used for decades, or a row of keys. An attacker tries those first, whatever is hung on them.
    public bool WellKnown { get; init; }
}

public static class PasswordStrength
{
    // About half a million variations of the well-known ones are tried before anything else.
    private const double WellKnownEntropy = 19;

    // Past 2^53 a double no longer counts single seconds.
    private const double LargestExactSeconds = 9_007_199_254_740_992;

    // Without capitals, look-alike signs and what stands before and after.
    private static readonly HashSet<string> WellKnownWords = new(
        """
        password passwort passw pass passwd mypassword newpassword changeme change letmein welcome admin administrator root toor user guest test testing tester temp temporary
        default login logon master secret access server system support service company office manager security backup network router cisco
        qwerty qwertz azerty qwertyuiop qwertzuiop asdf asdfgh asdfghjkl zxcvbn zxcvbnm yxcvbnm qazwsx qazwsxedc qweasd qweasdzxc
        iloveyou loveyou lovely sunshine princess monkey dragon football baseball basketball soccer hockey superman batman spiderman pokemon starwars
        shadow michael jennifer jordan michelle jessica ashley daniel charlie thomas hunter killer trustno whatever freedom flower cheese cookie
        summer winter spring autumn january february march april june july august september october november december monday friday
        hello hallo bonjour computer internet samsung google facebook microsoft windows linux apple android mustang ferrari porsche harley
        abc abcd abcabc xyz aaa love money god sex babygirl angel buster tigger ginger pepper maggie matrix phoenix diamond silver golden
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
    private static readonly HashSet<string> KeyRows = new(["1q2w3e", "1q2w3e4r", "1q2w3e4r5t", "1qaz2wsx", "1qaz2wsx3edc", "zaq12wsx", "q1w2e3r4", "a1b2c3", "a1b2c3d4", "abc123", "trustno1"], StringComparer.Ordinal);

    private static readonly (string Unit, double Seconds, string Plural)[] TimeUnits =
    [
        ("millennium", 31_536_000_000, "millennia"), ("century", 3_153_600_000, "centuries"),
        ("decade", 315_360_000, "decades"), ("year", 31_536_000, "years"),
        ("month", 2_592_000, "months"), ("week", 604_800, "weeks"),
        ("day", 86_400, "days"), ("hour", 3_600, "hours"),
        ("minute", 60, "minutes"), ("second", 1, "seconds"),
    ];

    public static PasswordStrengthResult Analyze(string password, double guessesPerSecond = 1e9)
    {
        var charsetLength = GetCharsetLength(password);
        var entropy = password.Length == 0 ? 0 : System.Math.Log2(charsetLength) * password.Length;
        var wellKnown = IsWellKnown(password);
        if (wellKnown) entropy = System.Math.Min(entropy, WellKnownEntropy);
        var secondsToCrack = System.Math.Pow(2, entropy) / guessesPerSecond;
        return new(entropy, charsetLength, password.Length, FormatDuration(secondsToCrack), secondsToCrack, System.Math.Min(entropy / 128, 1)) { WellKnown = wellKnown };
    }

    private static bool IsWellKnown(string password)
    {
        if (password.Length == 0) return false;
        var text = password.ToLowerInvariant();
        if (IsRow(text)) return true;
        var bare = TrimSigns(text, char.IsAsciiLetterOrDigit);
        if (KeyRows.Contains(bare)) return true;
        // "p@ssw0rd123!" loses its tail before the signs in it are read as letters, "@dm1n" loses nothing.
        return new[] { TrimSigns(text, char.IsAsciiLetter), text.TrimEnd([.. text.Where(character => !char.IsAsciiLetter(character))]) }
            .Select(word => string.Concat(word.Select(Letter))).Any(WellKnownWords.Contains);
    }

    // The same character, or one after the other in either direction, such as 1234567890 and hgfedc.
    private static bool IsRow(string text)
    {
        if (text.Length < 3) return false;
        int Next(int from, int by) => from is >= '0' and <= '9' ? '0' + (from - '0' + by + 10) % 10 : from + by;
        return new[] { 0, 1, -1 }.Any(by => text.Zip(text.Skip(1)).All(pair => pair.Second == Next(pair.First, by)));
    }

    private static string TrimSigns(string text, Func<char, bool> keep)
    {
        int start = 0, end = text.Length;
        while (start < end && !keep(text[start])) start++;
        while (end > start && !keep(text[end - 1])) end--;
        return text[start..end];
    }

    private static char Letter(char character) => character switch
    {
        '@' or '4' => 'a', '3' or '€' => 'e', '1' or '!' or '|' => 'i', '0' => 'o', '$' or '5' => 's', '7' or '+' => 't', '8' => 'b', _ => character,
    };

    public static int GetCharsetLength(string password)
    {
        var length = 0;
        if (password.Any(character => character is >= 'a' and <= 'z')) length += 26;
        if (password.Any(character => character is >= 'A' and <= 'Z')) length += 26;
        if (password.Any(character => character is >= '0' and <= '9')) length += 10;
        if (password.Any(character => character is not (>= 'a' and <= 'z') and not (>= 'A' and <= 'Z') and not (>= '0' and <= '9'))) length += 32;
        return length;
    }

    private static string FormatDuration(double seconds)
    {
        if (seconds <= 0.001) return "Instantly";
        if (seconds <= 1) return "Less than a second";
        if (seconds >= LargestExactSeconds) return RoundedMillennia(seconds / TimeUnits[0].Seconds);
        var parts = new List<string>(2);
        foreach (var (unit, secondsInUnit, plural) in TimeUnits)
        {
            var quantity = System.Math.Floor(seconds / secondsInUnit);
            seconds %= secondsInUnit;
            if (quantity <= 0) continue;
            parts.Add($"{quantity.ToString("#,0", CultureInfo.InvariantCulture)} {(quantity > 1 ? plural : unit)}");
            if (parts.Count == 2) break;
        }
        return string.Join(", ", parts);
    }

    // Three digits, because the rest of such a number, and any smaller unit after it, would be made up.
    private static string RoundedMillennia(double millennia)
    {
        if (double.IsInfinity(millennia)) return "more than 10^100 millennia";
        var parts = millennia.ToString("E2", CultureInfo.InvariantCulture).Split('E');
        var (digits, exponent) = (decimal.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
        return (exponent < 12
            ? (digits * (decimal)System.Math.Pow(10, exponent)).ToString("#,0", CultureInfo.InvariantCulture)
            : $"{digits.ToString("0.##", CultureInfo.InvariantCulture)} × 10^{exponent}") + " millennia";
    }
}
