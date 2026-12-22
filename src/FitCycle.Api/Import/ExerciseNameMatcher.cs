using System.Text.RegularExpressions;

namespace FitCycle.Api.Import;

/// <summary>
/// Maps exercise names from Strong/Hevy (English, "Name (Equipment)") to the app's Spanish
/// catalog so imported history joins the user's own (1RM chart, last weights, PRs). Names
/// that don't match keep their original text and get a muscle group guessed from keywords.
/// </summary>
public static class ExerciseNameMatcher
{
    // Key: normalized full name ("bench press (dumbbell)") or base name ("bench press").
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["bench press"] = "Press banca", ["bench press (barbell)"] = "Press banca", ["flat bench press"] = "Press banca",
        ["bench press (dumbbell)"] = "Press banca",
        ["incline bench press"] = "Press inclinado", ["incline press"] = "Press inclinado", ["incline dumbbell press"] = "Press inclinado",
        ["chest fly"] = "Aperturas", ["dumbbell fly"] = "Aperturas", ["cable fly"] = "Aperturas", ["cable crossover"] = "Aperturas",
        ["pec deck"] = "Aperturas", ["butterfly"] = "Aperturas", ["chest fly (dumbbell)"] = "Aperturas",
        ["chest dip"] = "Fondos", ["dip"] = "Fondos", ["dips"] = "Fondos",
        ["pull up"] = "Dominadas", ["pull ups"] = "Dominadas", ["chin up"] = "Dominadas", ["chin ups"] = "Dominadas",
        ["bent over row"] = "Remo con barra", ["bent over row (barbell)"] = "Remo con barra", ["barbell row"] = "Remo con barra",
        ["pendlay row"] = "Remo con barra",
        ["lat pulldown"] = "Jalón al pecho", ["lat pull down"] = "Jalón al pecho", ["pulldown"] = "Jalón al pecho",
        ["bent over row (dumbbell)"] = "Remo con mancuerna", ["dumbbell row"] = "Remo con mancuerna",
        ["bent over one arm row"] = "Remo con mancuerna", ["one arm dumbbell row"] = "Remo con mancuerna", ["single arm row"] = "Remo con mancuerna",
        ["overhead press"] = "Press militar", ["shoulder press"] = "Press militar", ["military press"] = "Press militar",
        ["strict military press"] = "Press militar", ["seated shoulder press"] = "Press militar",
        ["lateral raise"] = "Elevaciones laterales", ["side lateral raise"] = "Elevaciones laterales",
        ["front raise"] = "Elevaciones frontales",
        ["reverse fly"] = "Pájaros", ["rear delt fly"] = "Pájaros", ["rear delt reverse fly"] = "Pájaros", ["reverse pec deck"] = "Pájaros",
        ["bicep curl"] = "Curl con barra", ["biceps curl"] = "Curl con barra", ["bicep curl (barbell)"] = "Curl con barra",
        ["ez bar curl"] = "Curl con barra", ["barbell curl"] = "Curl con barra",
        ["bicep curl (dumbbell)"] = "Curl con mancuernas", ["biceps curl (dumbbell)"] = "Curl con mancuernas", ["dumbbell curl"] = "Curl con mancuernas",
        ["hammer curl"] = "Curl martillo", ["concentration curl"] = "Curl concentrado",
        ["triceps dip"] = "Fondos en paralelas", ["bench dip"] = "Fondos en paralelas",
        ["triceps pushdown"] = "Extensión con polea", ["tricep pushdown"] = "Extensión con polea", ["triceps rope pushdown"] = "Extensión con polea",
        ["triceps extension (cable)"] = "Extensión con polea", ["cable triceps extension"] = "Extensión con polea",
        ["skullcrusher"] = "Press francés", ["skull crusher"] = "Press francés", ["lying triceps extension"] = "Press francés",
        ["triceps kickback"] = "Patada de tríceps", ["tricep kickback"] = "Patada de tríceps",
        ["squat"] = "Sentadilla", ["back squat"] = "Sentadilla", ["squat (barbell)"] = "Sentadilla", ["full squat"] = "Sentadilla",
        ["leg press"] = "Prensa", ["leg press horizontal"] = "Prensa",
        ["leg extension"] = "Extensión de cuádriceps",
        ["leg curl"] = "Curl femoral", ["lying leg curl"] = "Curl femoral", ["seated leg curl"] = "Curl femoral",
        ["lunge"] = "Zancadas", ["lunges"] = "Zancadas", ["walking lunge"] = "Zancadas",
        ["crunch"] = "Crunch", ["crunches"] = "Crunch", ["cable crunch"] = "Crunch",
        ["plank"] = "Plancha",
        ["leg raise"] = "Elevación de piernas", ["hanging leg raise"] = "Elevación de piernas", ["lying leg raise"] = "Elevación de piernas",
        ["russian twist"] = "Russian twist",
        ["hip thrust"] = "Hip thrust",
        ["romanian deadlift"] = "Peso muerto rumano", ["rdl"] = "Peso muerto rumano", ["stiff leg deadlift"] = "Peso muerto rumano",
        ["glute kickback"] = "Patada de glúteo",
        ["glute bridge"] = "Puente de glúteos",
    };

    // Keyword → muscle group (Spanish DB names), checked in order.
    private static readonly (string Keyword, string Group)[] GroupHints =
    [
        ("calf", "Piernas"), ("leg raise", "Abdominales"),
        ("tricep", "Tríceps"), ("skull", "Tríceps"), ("pushdown", "Tríceps"),
        ("curl", "Bíceps"), ("bicep", "Bíceps"),
        ("glute", "Glúteos"), ("hip thrust", "Glúteos"),
        ("bench", "Pecho"), ("chest", "Pecho"), ("fly", "Pecho"), ("push up", "Pecho"), ("pec", "Pecho"),
        ("row", "Espalda"), ("pull", "Espalda"), ("lat ", "Espalda"), ("deadlift", "Espalda"), ("shrug", "Espalda"), ("back", "Espalda"),
        ("shoulder", "Hombros"), ("lateral", "Hombros"), ("overhead", "Hombros"), ("delt", "Hombros"), ("arnold", "Hombros"), ("raise", "Hombros"),
        ("squat", "Piernas"), ("leg", "Piernas"), ("lunge", "Piernas"), ("calf", "Piernas"), ("step up", "Piernas"),
        ("crunch", "Abdominales"), ("plank", "Abdominales"), ("ab ", "Abdominales"), ("sit up", "Abdominales"), ("twist", "Abdominales"),
    ];

    public static string Normalize(string name)
    {
        var s = name.Trim().ToLowerInvariant().Replace('-', ' ').Replace('_', ' ');
        s = Regex.Replace(s, @"\s+", " ");
        s = Regex.Replace(s, @"\s*\(\s*", " (");
        return s.Replace(" )", ")").Trim();
    }

    private static string Base(string normalized) => Regex.Replace(normalized, @"\s*\(.*?\)", "").Trim();

    /// <summary>
    /// Catalog name for an imported name, or null. <paramref name="catalog"/> holds the
    /// catalog names (any case); an exact case-insensitive match wins over the aliases.
    /// </summary>
    public static string? Match(string name, IEnumerable<string> catalog)
    {
        var n = Normalize(name);
        var direct = catalog.FirstOrDefault(c => string.Equals(Normalize(c), n, StringComparison.Ordinal));
        if (direct is not null) return direct;
        if (Aliases.TryGetValue(n, out var full)) return full;
        var b = Base(n);
        if (Aliases.TryGetValue(b, out var baseHit)) return baseHit;
        var singular = b.EndsWith('s') ? b[..^1] : b;
        return Aliases.TryGetValue(singular, out var sing) ? sing : null;
    }

    public static string GuessGroup(string name)
    {
        var n = " " + Normalize(name) + " ";
        foreach (var (k, g) in GroupHints)
            if (n.Contains(k, StringComparison.Ordinal)) return g;
        return string.Empty;
    }
}
