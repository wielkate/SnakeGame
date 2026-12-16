using System.Text.Json;
using SnakeGame.Core;
using SnakeGame.Evals;

namespace SnakeGame.Tests;

public class EvalDatasetTests
{
    // The file that ships with the evals, copied next to the test assembly by the project reference
    private static IReadOnlyList<EvalCase> Shipped => EvalDataset.Load(Path.Combine(AppContext.BaseDirectory, "Call", "cases.json"));

    internal static EvalCase Case(string json) =>
        JsonSerializer.Deserialize<EvalCase>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    [Fact]
    public void The_shipped_cases_are_valid_and_cover_the_kinds_of_input_the_evals_exist_for()
    {
        var categories = Shipped.Select(c => c.Category).ToHashSet();

        Assert.True(Shipped.Count >= 40);
        foreach (var wanted in new[] { "contradictory", "ambiguous", "multilingual", "long", "injection", "noise" })
        {
            Assert.Contains(wanted, categories);
        }
    }

    [Fact]
    public void Rejects_a_misspelled_setting_a_range_on_a_choice_and_ids_used_twice()
    {
        var misspelled = Assert.Throws<InvalidDataException>(() => EvalDataset.Parse(
            """{ "cases": [ { "id": "x", "category": "c", "prompt": "p", "expect": { "speeed": "Slow" } } ] }"""));
        var range = Assert.Throws<InvalidDataException>(() => EvalDataset.Parse(
            """{ "cases": [ { "id": "y", "category": "c", "prompt": "p", "expect": { "speed": ">=3" } } ] }"""));
        var twice = Assert.Throws<InvalidDataException>(() => EvalDataset.Parse(
            """{ "cases": [ { "id": "z", "category": "c", "prompt": "p", "expect": {} }, { "id": "z", "category": "c", "prompt": "q", "expect": {} } ] }"""));

        Assert.Contains("speeed", misspelled.Message);
        Assert.Contains("'y'", range.Message);
        Assert.Contains("'z'", twice.Message);
    }

    [Fact]
    public void Choices_numbers_alternatives_and_ranges_are_compared_the_way_the_file_writes_them()
    {
        var settings = new GameSettings { SnakeColor = SnakeColor.Violet, BoardHeight = 24, Speed = Speed.Medium };

        Assert.Empty(Checks.Failures(Case("""{ "id": "a", "category": "c", "prompt": "p", "expect": { "snakeColor": "violet", "boardHeight": 24, "speed": "Medium|Fast" } }"""), settings));
        Assert.Empty(Checks.Failures(Case("""{ "id": "a", "category": "c", "prompt": "p", "expect": { "boardHeight": ">=22 <=26" } }"""), settings));
        Assert.Equal(["boardHeight is 24, wanted <=18"], Checks.Failures(Case("""{ "id": "a", "category": "c", "prompt": "p", "expect": { "boardHeight": "<=18" } }"""), settings));
        Assert.Equal(["snakeColor is Violet, wanted White"], Checks.Failures(Case("""{ "id": "a", "category": "c", "prompt": "p", "expect": { "snakeColor": "White" } }"""), settings));
    }

    [Fact]
    public void RestDefault_names_every_other_setting_that_changed()
    {
        var onlyViolet = Case("""{ "id": "a", "category": "c", "prompt": "p", "expect": { "snakeColor": "Violet" }, "restDefault": true }""");

        Assert.Empty(Checks.Failures(onlyViolet, new GameSettings { SnakeColor = SnakeColor.Violet }));
        Assert.Equal(["speed is Slow, default Fast"], Checks.Failures(onlyViolet, new GameSettings { SnakeColor = SnakeColor.Violet, Speed = Speed.Slow }));
    }
}
