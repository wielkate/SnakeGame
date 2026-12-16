using System.Net;
using System.Text.Json;
using SnakeGame.Core;
using SnakeGame.Evals;

namespace SnakeGame.Tests;

public class EvalRunTests
{
    private static readonly EvalCase Slow = EvalDatasetTests.Case("""{ "id": "slow", "category": "choices", "prompt": "a slow snake", "expect": { "speed": "Slow" } }""");
    private static readonly EvalCase Violet = EvalDatasetTests.Case("""{ "id": "violet", "category": "choices", "prompt": "a violet snake", "expect": { "snakeColor": "Violet" } }""");

    // Answers the requests in order and repeats the last answer; remembers every prompt it was sent
    private sealed class Canned(params Func<HttpResponseMessage>[] answers) : HttpMessageHandler
    {
        public List<string> Prompts { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            // messages[0] is the system message, the description follows it
            Prompts.Add(body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString()!);
            return answers[Math.Min(Prompts.Count, answers.Length) - 1]();
        }
    }

    private static Func<HttpResponseMessage> Reply(string settings, int prompt = 100, int output = 20, int thoughts = 5) =>
        () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { role = "assistant", content = settings } } },
                usage = new
                {
                    prompt_tokens = prompt,
                    completion_tokens = output + thoughts,
                    completion_tokens_details = new { reasoning_tokens = thoughts },
                },
            })),
        };

    private static Func<HttpResponseMessage> Status(HttpStatusCode code) => () => new HttpResponseMessage(code);

    private static Task<ModelRun> Run(Canned handler, int runs, params EvalCase[] cases)
    {
        var client = new OpenRouterClient(new HttpClient(handler), "key", "m", TimeSpan.Zero, attempts: 1);
        return Runner.RunAsync("m", client, cases, runs, TextWriter.Null, CancellationToken.None);
    }

    private static Observation Seen(string caseId, GameSettings? settings, string[]? failures = null, string? error = null, double ms = 100) =>
        new("m", caseId, 1, ms, 10, 5, 0, settings, failures ?? [], error);

    [Fact]
    public async Task Records_what_each_answer_cost_and_whether_it_passed()
    {
        var handler = new Canned(Reply("""{ "speed": "Slow" }""", prompt: 120, output: 30, thoughts: 7), Reply("""{ "speed": "Fast" }"""));
        var run = await Run(handler, 1, Slow, Slow);

        Assert.Equal(2, run.Observations.Count);
        Assert.True(run.Observations[0].Passed);
        Assert.Equal((120, 30, 7), (run.Observations[0].PromptTokens, run.Observations[0].OutputTokens, run.Observations[0].ThoughtTokens));
        Assert.True(run.Observations[0].LatencyMs >= 0);
        Assert.False(run.Observations[1].Passed);
        Assert.Contains("speed is Fast, wanted Slow", run.Observations[1].Failures.Single());
        Assert.Null(run.StoppedBecause);
    }

    [Fact]
    public async Task Asks_a_case_all_its_runs_before_the_next_case()
    {
        var handler = new Canned(Reply("{}"));

        await Run(handler, 2, Slow, Violet);

        Assert.Equal(["a slow snake", "a slow snake", "a violet snake", "a violet snake"], handler.Prompts);
    }

    [Fact]
    public async Task Stops_asking_once_the_quota_is_refused()
    {
        var handler = new Canned(Reply("{}"), Reply("{}"), Status(HttpStatusCode.TooManyRequests));
        var run = await Run(handler, 3, Slow, Violet);

        Assert.Equal(3, handler.Prompts.Count);
        Assert.Equal(3, run.Observations.Count);
        Assert.Equal("HTTP 429", run.Observations[2].Error);
        Assert.Contains("429", run.StoppedBecause!);
        Assert.Equal(6, run.PlannedRequests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Stops_when_the_key_or_the_model_is_refused(HttpStatusCode refused)
    {
        var handler = new Canned(Status(refused));

        var run = await Run(handler, 1, Slow, Violet);

        Assert.Single(handler.Prompts);
        Assert.NotNull(run.StoppedBecause);
    }

    [Fact]
    public async Task A_bad_request_or_a_server_error_only_fails_its_own_case()
    {
        var handler = new Canned(Status(HttpStatusCode.BadRequest), Status(HttpStatusCode.ServiceUnavailable), Reply("""{ "speed": "Slow" }"""));

        var run = await Run(handler, 1, Slow, Slow, Slow);

        Assert.Equal(3, run.Observations.Count);
        Assert.Equal(["HTTP 400", "HTTP 503"], run.Observations.Take(2).Select(o => o.Error));
        Assert.True(run.Observations[2].Passed);
        Assert.Null(run.StoppedBecause);
    }

    [Fact]
    public async Task Reports_an_interrupted_run_instead_of_losing_it()
    {
        using var cancellation = new CancellationTokenSource();
        var handler = new Canned(Reply("{}"));
        var client = new OpenRouterClient(new HttpClient(handler), "key", "m", TimeSpan.Zero, attempts: 1);
        var log = new StringWriter();

        cancellation.Cancel();
        var run = await Runner.RunAsync("m", client, [Slow], 1, log, cancellation.Token);

        Assert.Equal("interrupted", run.StoppedBecause);
        Assert.Empty(run.Observations);
    }

    [Fact]
    public void Consistency_is_the_share_of_answers_equal_to_the_most_common_one()
    {
        var fast = new GameSettings();
        var slow = new GameSettings { Speed = Speed.Slow };

        var stats = Stats.ForCase(Slow, [Seen("slow", slow), Seen("slow", slow), Seen("slow", fast, ["speed is Fast, wanted Slow"])]);

        Assert.Equal(2.0 / 3.0, stats.Consistency!.Value, 6);
        Assert.Equal(2, stats.Passed);
        Assert.True(stats.Flaky);
        Assert.Equal("speed is Fast, wanted Slow (x1)", stats.Problems.Single());
    }

    [Fact]
    public void A_single_answer_has_no_consistency_to_report_and_errors_are_not_answers()
    {
        var stats = Stats.ForCase(Slow, [Seen("slow", new GameSettings()), Seen("slow", null, error: "HTTP 503")]);

        Assert.Null(stats.Consistency);
        Assert.Equal(1, stats.Errors);
        Assert.Equal(1, stats.Passed);
    }

    [Fact]
    public void Percentiles_use_the_nearest_rank()
    {
        var values = Enumerable.Range(1, 10).Select(i => (double)i).ToList();

        Assert.Equal(5, Stats.Percentile(values, 50));
        Assert.Equal(10, Stats.Percentile(values, 95));
        Assert.Equal(7, Stats.Percentile([7], 95));
        Assert.Null(Stats.Percentile([], 50));
    }

    [Fact]
    public void Model_stats_leave_out_cases_that_were_never_asked_and_average_the_tokens()
    {
        var slow = new GameSettings { Speed = Speed.Slow };
        var run = new ModelRun("m", [Seen("slow", slow, ms: 100), Seen("slow", slow, ms: 300)], PlannedRequests: 4, "rate limited");

        var stats = Stats.ForModel(run, [Slow, Violet]);

        Assert.Equal(["slow"], stats.Cases.Select(c => c.Case.Id));
        Assert.Equal(1.0, stats.PassRate);
        Assert.Equal(2, stats.Requests);
        Assert.Equal(4, stats.PlannedRequests);
        Assert.Equal(10, stats.MeanPromptTokens);
        Assert.Equal(300, stats.P95Ms);
    }

    [Fact]
    public void Cost_counts_thinking_as_output_and_is_unknown_without_a_price()
    {
        var slow = new GameSettings { Speed = Speed.Slow };
        var observations = new[] { new Observation("m", "slow", 1, 100, 1000, 200, 300, slow, [], null), Seen("slow", null, error: "HTTP 503") };
        var price = new TokenPrice(InputPerMillion: 0.25, OutputPerMillion: 1.5);

        var priced = Stats.ForModel(new ModelRun("m", observations, 2, null, price), [Slow]);
        var unpriced = Stats.ForModel(new ModelRun("m", observations, 2, null), [Slow]);

        // (1000 x 0.25 + (200 + 300) x 1.5) / 1,000,000. The failed request has no tokens and is not counted
        Assert.Equal(0.001, priced.Cost!.Value, 9);
        Assert.Equal(0.001, priced.CostPerRequest!.Value, 9);
        Assert.Null(unpriced.Cost);

        var markdown = Report.Markdown(DateTimeOffset.UnixEpoch, 1, [priced]);
        Assert.Contains("$0.0010 |", markdown);
        Assert.Contains("$0.00100 |", markdown);
    }

    [Fact]
    public void Every_shipped_model_has_a_price()
    {
        var models = Program.LoadModels(Path.Combine(AppContext.BaseDirectory, "Shared", "models.json"));

        Assert.NotEmpty(models);
        Assert.All(models, m => Assert.NotNull(m.Value));
    }

    [Fact]
    public void The_report_names_every_model_and_says_when_one_stopped_early()
    {
        var slow = new GameSettings { Speed = Speed.Slow };
        var runs = new[]
        {
            new ModelRun("model-a", [Seen("slow", slow)], 1, null),
            new ModelRun("model-b", [Seen("slow", null, error: "HTTP 429")], 3, "rate limited (429)"),
        };

        var markdown = Report.Markdown(DateTimeOffset.UnixEpoch, 1, runs.Select(r => Stats.ForModel(r, [Slow])).ToList());

        Assert.Contains("model-a", markdown);
        Assert.Contains("## model-b", markdown);
        Assert.Contains("model-b stopped early", markdown);
        Assert.Contains("| choices", markdown);
    }

    [Fact]
    public void Table_columns_line_up_so_the_report_reads_the_same_in_a_terminal()
    {
        var slow = new GameSettings { Speed = Speed.Slow };
        var runs = new[] { new ModelRun("model-a", [Seen("slow", slow)], 1, null), new ModelRun("model-with-a-long-name", [Seen("slow", slow)], 1, null) };

        var lines = Report.Markdown(DateTimeOffset.UnixEpoch, 1, runs.Select(r => Stats.ForModel(r, [Slow])).ToList())
            .ReplaceLineEndings("\n").Split('\n');
        var overview = lines.SkipWhile(l => l != "## Models").Skip(2).TakeWhile(l => l.StartsWith('|')).ToList();

        Assert.True(overview.Count > 5);
        Assert.Single(overview.Select(l => l.Length).Distinct());
    }
}
