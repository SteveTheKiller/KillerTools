using System.Globalization;
using CronExpressionDescriptor;

namespace KillerTools.Engine.SystemTools;

public static class CronDescriptions
{
    private const string Invalid = "Invalid cron expression.";
    private static readonly string[] Months = ["JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"];
    private static readonly string[] Days = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];

    private sealed record Field(string Name, int Minimum, int Maximum, string[]? Names = null, int FirstName = 0);
    private static readonly Field Second = new("second", 0, 59), Minute = new("minute", 0, 59), Hour = new("hour", 0, 23),
        DayOfMonth = new("day of the month", 1, 31), Month = new("month", 1, 12, Months, 1), Year = new("year", 1970, 2099);

    /// <summary>
    /// Describes a cron expression of five to seven fields, or one of the names from @hourly to @yearly.
    /// A number its field can't hold is refused with the field and what it takes.
    /// </summary>
    public static string Describe(string expression, bool use24HourTimeFormat = true, bool dayOfWeekStartIndexZero = true)
    {
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > 128) throw new FormatException(Invalid);
        var schedule = expression.Trim();
        if (schedule[0] == '@') schedule = Named(schedule);
        Check(schedule.Split(' ', StringSplitOptions.RemoveEmptyEntries), dayOfWeekStartIndexZero);
        try
        {
            return ExpressionDescriptor.GetDescription(schedule, new Options
            {
                Verbose = true,
                DayOfWeekStartIndexZero = dayOfWeekStartIndexZero,
                Use24HourTimeFormat = use24HourTimeFormat,
                ThrowExceptionOnParseError = true,
            });
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new FormatException(Invalid, exception);
        }
    }

    private static string Named(string name) => name.ToLowerInvariant() switch
    {
        "@hourly" => "0 * * * *",
        "@daily" or "@midnight" => "0 0 * * *",
        // By name, since Sunday is 0 or 1 depending on where the week's numbers start.
        "@weekly" => "0 0 * * SUN",
        "@monthly" => "0 0 1 * *",
        "@yearly" or "@annually" => "0 0 1 1 *",
        _ => throw new FormatException("Unknown schedule name. Use @hourly, @daily, @weekly, @monthly or @yearly."),
    };

    private static void Check(string[] parts, bool startsAtZero)
    {
        var dayOfWeek = startsAtZero ? new Field("day of the week", 0, 7, Days) : new Field("day of the week", 1, 7, Days, 1);
        Field[] usual = [Minute, Hour, DayOfMonth, Month, dayOfWeek];
        Field[] fields = parts.Length switch
        {
            5 => usual,
            // Six fields end with a year or begin with the seconds. The describer decides it the same way.
            6 when EndsWithYear(parts[5]) || parts[4] == "?" || parts[2] == "?" => [.. usual, Year],
            6 => [Second, .. usual],
            7 => [Second, .. usual, Year],
            _ => throw new FormatException("A cron expression has five fields, or up to seven with the seconds and the year."),
        };
        for (var index = 0; index < fields.Length; index++)
            foreach (var item in parts[index].Split(','))
                if (!Fits(item, fields[index]))
                    throw new FormatException($"The {fields[index].Name} field can't be {parts[index]}. It takes {fields[index].Minimum} to {fields[index].Maximum}.");
    }

    private static bool EndsWithYear(string text) => text.Length >= 4 && text[^4..].All(char.IsAsciiDigit);

    private static bool Fits(string item, Field field)
    {
        var step = item.Split('/');
        if (step.Length > 2) return false;
        // A step as wide as the field, such as every 60 minutes, is in use and means once.
        if (step.Length == 2 && !(Number(step[1], out var every) && every >= 1 && every <= field.Maximum - field.Minimum + 1)) return false;
        var value = step[0].ToUpperInvariant();
        if (value is "*" or "?") return true;
        if (field == DayOfMonth && FitsMonthDay(value)) return true;
        if (field.Names == Days && FitsWeekDay(value, field)) return true;
        var range = value.Split('-');
        return range.Length <= 2 && range.All(end => Holds(end, field));
    }

    // L is the last day, W the nearest weekday, and L-3 the third day before the last.
    private static bool FitsMonthDay(string value) => value is "L" or "LW" or "WL"
        || (value.EndsWith('W') && Holds(value[..^1], DayOfMonth))
        || (value.StartsWith('W') && Holds(value[1..], DayOfMonth))
        || (value.StartsWith("L-", StringComparison.Ordinal) && Number(value[2..], out var before) && before is >= 1 and <= 30);

    // 5L is the month's last Friday, and 1#2 its second Monday.
    private static bool FitsWeekDay(string value, Field field) => value == "L"
        || (value.EndsWith('L') && Holds(value[..^1], field))
        || (value.Split('#') is [var day, var week] && Holds(day, field) && Number(week, out var count) && count is >= 1 and <= 5);

    private static bool Holds(string text, Field field) => Number(text, out var number)
        ? number >= field.Minimum && number <= field.Maximum
        : field.Names?.Contains(text, StringComparer.Ordinal) is true;

    private static bool Number(string text, out int number) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
}
