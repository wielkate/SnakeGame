using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SnakeGame.Evals;

/// <summary>
/// Turns the numbers into a Markdown report and a JSON file with every answer. The tables are padded so that the same text
/// reads well in a terminal and renders as tables in a Markdown viewer.
/// </summary>
internal static class Report
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Markdown(DateTimeOffset startedAt, int runsPerCase, IReadOnlyList<ModelStats> models)
    {
        var text = new StringBuilder();
        text.AppendLine($"# Eval run {startedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC").AppendLine();
        text.AppendLine($"Each case was asked up to {runsPerCase} time(s) per model. *Flaky* cases passed some runs and failed others. " +
                        "*Consistency* is the share of answers equal to the most common one. Errors count as failures. " +
                        "Tokens are prompt / output / thinking per request. Cost uses the prices in models.json, thinking counts as output, failed requests are left out.").AppendLine();

        Overview(text, models);
        Categories(text, models);
        foreach (var model in models)
        {
            Details(text, model);
        }

        return text.ToString();
    }

    public static string Json(DateTimeOffset startedAt, int runsPerCase, IReadOnlyList<ModelRun> runs) =>
        JsonSerializer.Serialize(new { startedAt, runsPerCase, models = runs }, JsonOptions);

    private static void Overview(StringBuilder text, IReadOnlyList<ModelStats> models)
    {
        text.AppendLine("## Models").AppendLine();
        Table(text, "l" + new string('r', models.Count), ["Metric", .. models.Select(m => m.Model)],
        [
            Row("Cases", models, m => $"{m.Cases.Count}"),
            Row("Requests", models, m => m.Requests == m.PlannedRequests ? $"{m.Requests}" : $"{m.Requests} of {m.PlannedRequests}"),
            Row("Pass rate", models, m => Percent(m.PassRate)),
            Row("Always pass", models, m => $"{m.AlwaysPassing}"),
            Row("Flaky", models, m => $"{m.Flaky}"),
            Row("Errors", models, m => $"{m.Errors}"),
            Row("Consistency", models, m => Percent(m.Consistency)),
            Row("Latency p50 / p95", models, m => $"{Ms(m.P50Ms)} / {Ms(m.P95Ms)}"),
            Row("Tokens in / out / thinking", models, m => $"{m.MeanPromptTokens:F0} / {m.MeanOutputTokens:F0} / {m.MeanThoughtTokens:F0}"),
            Row("Cost of the run", models, m => Money(m.Cost, "F4")),
            Row("Cost per request", models, m => Money(m.CostPerRequest, "F5")),
        ]);

        foreach (var m in models.Where(m => m.StoppedBecause is not null))
        {
            text.AppendLine($"> **{m.Model} stopped early:** {m.StoppedBecause}. Only the requests above were made.").AppendLine();
        }
    }

    private static void Categories(StringBuilder text, IReadOnlyList<ModelStats> models)
    {
        var categories = models.SelectMany(m => m.Cases).Select(c => c.Case.Category).Distinct().ToList();
        if (categories.Count == 0)
        {
            return;
        }

        text.AppendLine("## Pass rate by category").AppendLine();
        Table(text, "l" + new string('r', models.Count), ["Category", .. models.Select(m => m.Model)],
            categories.Select(category => Row(category, models, m =>
            {
                var inCategory = m.Cases.Where(c => c.Case.Category == category).ToList();
                var runs = inCategory.Sum(c => c.Runs);
                return runs == 0 ? "-" : Percent((double)inCategory.Sum(c => c.Passed) / runs);
            })));
    }

    private static void Details(StringBuilder text, ModelStats model)
    {
        text.AppendLine($"## {model.Model}").AppendLine();
        Table(text, "lrrrl", ["Case", "Passed", "Consistency", "Latency p50", "What went wrong"],
            model.Cases.Select(c => new[]
            {
                c.Case.Id,
                $"{c.Passed}/{c.Runs}{(c.Flaky ? " (flaky)" : "")}",
                Percent(c.Consistency),
                Ms(c.P50Ms),
                Cell(string.Join("; ", c.Problems)),
            }));
    }

    private static string[] Row(string label, IReadOnlyList<ModelStats> models, Func<ModelStats, string> value) =>
        [label, .. models.Select(value)];

    /// <summary>
    /// A Markdown table with every column as wide as its widest cell. <paramref name="align"/> has one letter per
    /// column, "l" or "r". A text column at the end is not padded, so one long line does not stretch the whole table.
    /// </summary>
    private static void Table(StringBuilder text, string align, string[] header, IEnumerable<string[]> rows)
    {
        var body = rows.ToList();
        var last = header.Length - 1;
        var width = header
            .Select((h, i) => i == last && align[i] == 'l' ? Math.Max(h.Length, 3) : Math.Max(3, body.Select(r => r[i].Length).Append(h.Length).Max()))
            .ToArray();

        string Pad(string value, int i) => align[i] == 'r' ? value.PadLeft(width[i]) : value.PadRight(width[i]);
        string Line(string[] cells) => "| " + string.Join(" | ", cells.Select((c, i) => Pad(c, i))) + " |";
        var rule = "|" + string.Join("|", width.Select((w, i) => align[i] == 'r' ? $" {new string('-', w - 1)}: " : $" {new string('-', w)} ")) + "|";

        text.AppendLine(Line(header)).AppendLine(rule);
        foreach (var row in body)
        {
            text.AppendLine(Line(row));
        }

        text.AppendLine();
    }

    private static string Percent(double? value) => value is null ? "-" : value.Value.ToString("0%", CultureInfo.InvariantCulture);

    private static string Ms(double? value) => value is null ? "-" : $"{value.Value.ToString("F0", CultureInfo.InvariantCulture)} ms";

    private static string Money(double? value, string format) => value is null ? "-" : $"${value.Value.ToString(format, CultureInfo.InvariantCulture)}";

    // A pipe or a line break would end the table cell early
    private static string Cell(string text) => text.ReplaceLineEndings(" ").Replace("|", "/");
}
