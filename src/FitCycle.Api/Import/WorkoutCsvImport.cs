using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FitCycle.Api.Import;

/// <summary>One set read from the file (weight already in kg).</summary>
public record ImportedSet(double Weight, int Reps, int? Rir);

/// <summary>One exercise of an imported session, with its original (app) name.</summary>
public record ImportedExercise(string Name, List<ImportedSet> Sets);

/// <summary>One workout read from the file. Times are LOCAL wall-clock times (no zone in the files).</summary>
public record ImportedSession(DateTime StartLocal, DateTime EndLocal, string Title, List<ImportedExercise> Exercises);

public record ImportParseResult(string Format, List<ImportedSession> Sessions, int SkippedWarmups);

/// <summary>
/// Reads the workout CSV exports of Strong and Hevy. Detects the app and the delimiter from
/// the header, groups rows into sessions and exercises (file order), leaves out warm-up sets,
/// rest-timer rows and sets without reps (cardio), and converts pounds to kg.
/// </summary>
public static class WorkoutCsvImport
{
    public const double LbToKg = 0.45359237;

    public static ImportParseResult Parse(string csv, string strongUnit = "kg")
    {
        csv = (csv ?? string.Empty).TrimStart('\uFEFF');
        var firstLine = csv.Split('\n', 2)[0];
        var delimiter = firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',';
        var rows = ReadRows(csv, delimiter);
        if (rows.Count == 0) throw new FormatException("empty");

        var header = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Col(params string[] names)
        {
            foreach (var n in names)
            {
                var i = header.IndexOf(n);
                if (i >= 0) return i;
            }
            return -1;
        }

        var data = rows.Skip(1).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        string Cell(List<string> r, int i) => i >= 0 && i < r.Count ? r[i].Trim() : string.Empty;

        if (Col("exercise_title") >= 0 && Col("start_time") >= 0)
            return ParseHevy(data, Col, Cell);
        if (Col("exercise name") >= 0 && Col("date") >= 0)
            return ParseStrong(data, header, Col, Cell, strongUnit);
        throw new FormatException("unknown");
    }

    private static ImportParseResult ParseHevy(List<List<string>> data, Func<string[], int> col, Func<List<string>, int, string> cell)
    {
        int title = col(["title"]), start = col(["start_time"]), end = col(["end_time"]),
            exercise = col(["exercise_title"]), type = col(["set_type"]), reps = col(["reps"]), rpe = col(["rpe"]);
        int kg = col(["weight_kg"]), lbs = col(["weight_lbs"]);
        var builder = new SessionBuilder();
        foreach (var r in data)
        {
            if (!TryDate(cell(r, start), out var s)) continue;
            var e = TryDate(cell(r, end), out var en) && en > s ? en : s.AddHours(1);
            var setType = cell(r, type).ToLowerInvariant();
            var name = cell(r, exercise);
            if (setType == "warmup") { builder.Warmups++; continue; }
            var weight = kg >= 0 ? Num(cell(r, kg)) : Num(cell(r, lbs)) * LbToKg;
            builder.Add(cell(r, start) + "|" + cell(r, title), s, e, cell(r, title), name, weight, Num(cell(r, reps)), Num(cell(r, rpe)));
        }
        return new ImportParseResult("hevy", builder.Sessions, builder.Warmups);
    }

    private static ImportParseResult ParseStrong(List<List<string>> data, List<string> header, Func<string[], int> col, Func<List<string>, int, string> cell, string unit)
    {
        int date = col(["date"]), name = col(["workout name"]), exercise = col(["exercise name"]),
            order = col(["set order"]), weight = col(["weight"]), reps = col(["reps"]), rpe = col(["rpe"]),
            unitCol = col(["weight unit"]);
        var durCol = header.FindIndex(h => h.StartsWith("duration", StringComparison.Ordinal));
        var durHeader = durCol >= 0 ? header[durCol] : "";
        var builder = new SessionBuilder();
        foreach (var r in data)
        {
            if (!TryDate(cell(r, date), out var s)) continue;
            var setOrder = cell(r, order).ToUpperInvariant();
            if (setOrder == "W") { builder.Warmups++; continue; }
            if (setOrder.Length > 0 && !char.IsDigit(setOrder[0]) && setOrder is not ("D" or "F")) continue; // e.g. "Rest Timer"
            var rowUnit = unitCol >= 0 && cell(r, unitCol).Length > 0 ? cell(r, unitCol) : unit;
            var w = Num(cell(r, weight));
            if (rowUnit.StartsWith("lb", StringComparison.OrdinalIgnoreCase)) w *= LbToKg;
            var minutes = Duration(cell(r, durCol), durHeader);
            builder.Add(cell(r, date) + "|" + cell(r, name), s, s.AddMinutes(minutes ?? 60), cell(r, name),
                cell(r, exercise), w, Num(cell(r, reps)), Num(cell(r, rpe)));
        }
        return new ImportParseResult("strong", builder.Sessions, builder.Warmups);
    }

    private sealed class SessionBuilder
    {
        private readonly Dictionary<string, ImportedSession> _byKey = new();
        public List<ImportedSession> Sessions { get; } = [];
        public int Warmups { get; set; }

        public void Add(string key, DateTime start, DateTime end, string title, string exercise, double weight, double reps, double rpe)
        {
            if (string.IsNullOrWhiteSpace(exercise)) return;
            if (!_byKey.TryGetValue(key, out var session))
            {
                session = new ImportedSession(start, end, title, []);
                _byKey[key] = session;
                Sessions.Add(session);
            }
            var r = (int)Math.Round(reps);
            if (r < 1) return; // cardio / timed rows carry no reps
            var ex = session.Exercises.LastOrDefault(e => string.Equals(e.Name, exercise.Trim(), StringComparison.OrdinalIgnoreCase));
            if (ex is null)
            {
                ex = new ImportedExercise(exercise.Trim(), []);
                session.Exercises.Add(ex);
            }
            int? rir = rpe >= 6 && rpe <= 10 ? Math.Clamp((int)Math.Round(10 - rpe), 0, 4) : null;
            ex.Sets.Add(new ImportedSet(Math.Round(Math.Max(0, weight), 2), r, rir));
        }
    }

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm",
        "d MMM yyyy, HH:mm", "d MMM yyyy HH:mm", "d MMM yyyy, H:mm", "dd MMM yyyy, HH:mm",
        "yyyy/MM/dd HH:mm:ss", "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss", "M/d/yyyy H:mm", "M/d/yyyy h:mm tt",
    ];

    public static bool TryDate(string s, out DateTime value)
    {
        s = s.Trim();
        if (DateTime.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out value)) return true;
        return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out value);
    }

    /// <summary>Strong durations: "1h 5m", "45m", "50s", or a bare number (seconds if the header says so, else minutes).</summary>
    public static double? Duration(string s, string header = "")
    {
        s = s.Trim().ToLowerInvariant();
        if (s.Length == 0) return null;
        var m = Regex.Matches(s, @"(\d+(?:[.,]\d+)?)\s*(h|m|s)");
        if (m.Count > 0)
        {
            double total = 0;
            foreach (Match x in m)
            {
                var v = Num(x.Groups[1].Value);
                total += x.Groups[2].Value switch { "h" => v * 60, "m" => v, _ => v / 60 };
            }
            return total > 0 ? total : null;
        }
        var n = Num(s);
        if (n <= 0) return null;
        return header.Contains("sec") || n >= 600 ? n / 60 : n;
    }

    public static double Num(string s)
    {
        s = (s ?? string.Empty).Trim();
        if (s.Length == 0) return 0;
        if (s.Contains(',') && !s.Contains('.')) s = s.Replace(',', '.');
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
    }

    /// <summary>RFC 4180-ish reader: quoted fields, doubled quotes, newlines inside quotes.</summary>
    public static List<List<string>> ReadRows(string text, char delimiter)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else quoted = false;
                }
                else field.Append(c);
                continue;
            }
            if (c == '"') quoted = true;
            else if (c == delimiter) { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                rows.Add(row); row = [];
            }
            else field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
        return rows;
    }
}
