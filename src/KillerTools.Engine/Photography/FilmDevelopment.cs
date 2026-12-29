using KillerTools.Engine.Reference;

namespace KillerTools.Engine.Photography;

public sealed record FilmDeveloperDilution(string Label, int DevParts, int WaterParts);
public sealed record FilmDeveloper(string Id, string Name, FilmDeveloperDilution[] Dilutions, int DefaultDilution);
/// <summary>A film with the times of its maker's data sheet, in seconds, one for each dilution of a developer in its order.</summary>
public sealed record DevelopmentFilm(string Name, int IsoBase, string Source, Dictionary<string, double?[]> Times, double? BaseTemp, string? Process,
    Dictionary<string, string>? OtherSources = null, Dictionary<string, double[]?[]>? Ranges = null, string[]? NotRecommended = null);
internal sealed record FilmDevelopmentCatalog(FilmDeveloper[] Developers, DevelopmentFilm[] FilmStocks);
/// <summary><paramref name="Source"/> is the data sheet of the time, or null when the caller gave the time.</summary>
public readonly record struct FilmDevelopmentResult(double BaseSeconds, double TemperatureAdjustedSeconds, double FinalSeconds, string DisplayTime, string Dilution, double DevMl, double WaterMl, string Process, string? Source, string[] Warnings);

public static class FilmDevelopment
{
    private static readonly Lazy<FilmDevelopmentCatalog> Options = new(() =>
        EmbeddedCatalog.DeserializeBrotliBase64<FilmDevelopmentCatalog>("KillerTools.Engine.Data.film-development.br64"));

    public static IReadOnlyList<FilmDeveloper> Developers => Options.Value.Developers;
    public static IReadOnlyList<DevelopmentFilm> Films => Options.Value.FilmStocks;

    public static FilmDevelopmentResult Calculate(string filmName, string developerId, int? dilutionIndex = null, double? baseSeconds = null, double? temperatureC = null, double pushPullStops = 0, double tankMl = 500)
    {
        var film = Films.FirstOrDefault(item => item.Name == filmName) ?? throw new KeyNotFoundException("Unknown film or developer");
        var developer = Developers.FirstOrDefault(item => item.Id == developerId) ?? throw new KeyNotFoundException("Unknown film or developer");
        // Only film for a color process names one.
        if (film.Process is null && developer.Id is "c41" or "e6")
            throw new InvalidOperationException($"{film.Name} is black and white film, and {developer.Name} is for color film. Choose a black and white developer.");
        var index = dilutionIndex ?? developer.DefaultDilution;
        if (index < 0 || index >= developer.Dilutions.Length) throw new ArgumentOutOfRangeException(nameof(dilutionIndex), "Invalid dilution index");
        var dilution = developer.Dilutions[index];
        string[] advice = film.NotRecommended?.Contains(developerId) == true ? [$"The maker of {film.Name} advises against {developer.Name}."] : [];
        var times = film.Times.GetValueOrDefault(developerId);
        var baseTime = baseSeconds ?? times?[index] ?? throw new InvalidOperationException(NoTime(film, developer, dilution, times, advice));
        var baseTemperature = film.BaseTemp ?? 20;
        var temperatureAdjusted = baseTime * System.Math.Pow(2, (baseTemperature - (temperatureC ?? baseTemperature)) / 10);
        var final = temperatureAdjusted * System.Math.Pow(1.4, pushPullStops);
        var developerMl = dilution.WaterParts == 0
            ? tankMl
            : JsRound(tankMl * dilution.DevParts / (dilution.DevParts + dilution.WaterParts));
        var source = baseSeconds is null ? film.OtherSources?.GetValueOrDefault(developerId) ?? film.Source : null;
        // Kodak and Ilford warn about short times for black and white film. Color processes have short times of their own.
        string[] warnings = film.Process is null && final < 300 ? [.. advice, "Development times under 5 minutes can be uneven."] : advice;
        return new(baseTime, temperatureAdjusted, final, FormatTime(final), dilution.Label, developerMl, dilution.WaterParts == 0 ? 0 : tankMl - developerMl, film.Process ?? "bw", source, warnings);
    }

    private static string NoTime(DevelopmentFilm film, FilmDeveloper developer, FilmDeveloperDilution dilution, double?[]? times, string[] advice)
    {
        var others = developer.Dilutions.Where((_, index) => times?[index] is not null).Select(item => item.Label).ToArray();
        string[] sentences =
        [
            $"No data sheet has a time for {film.Name} in {developer.Name}, {dilution.Label}.",
            .. advice,
            .. others.Length > 0 ? [$"There is a time for {string.Join(" and ", others)}."] : Array.Empty<string>(),
            "A base development time is required for this combination.",
        ];
        return string.Join(' ', sentences);
    }

    private static string FormatTime(double seconds)
    {
        // Rounded before it is split, so 119.7 seconds is 2m and not 1m 60s.
        var (minutes, remaining) = System.Math.DivRem(JsRound(seconds), 60);
        if (minutes == 0) return $"{remaining}s";
        return remaining == 0 ? $"{minutes}m" : $"{minutes}m {remaining}s";
    }

    private static int JsRound(double value) => (int)System.Math.Floor(value + 0.5);
}
