using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace SnakeGame
{
    internal class AI
    {
        private const string URL = "https://generativelanguage.googleapis.com/v1beta/models";
        private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        /// <summary>Returns the model's text, or throws if the request fails.</summary>
        internal static async Task<string> Call(string text)
        {
            var key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("GEMINI_API_KEY is not set.");
            }

            var model = Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-2.5-flash-lite";
            var request = new HttpRequestMessage(HttpMethod.Post, $"{URL}/{model}:generateContent")
            {
                Content = JsonContent.Create(new { contents = new[] { new { parts = new[] { new { text = CreatePrompt(text) } } } } }),
            };
            request.Headers.Add("x-goog-api-key", key);

            var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();

            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return body.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();
        }

        private static string CreatePrompt(string text)
        {
            return $@"
You are a Snake game configurator. Extract game settings from the user's description: ""{text}"".

Return ONLY a valid JSON object — no markdown, no extra text, no wrapers — with these exact fields:
{{
  ""snakeColor"": ""White"" | ""Green"" | ""Violet"",
  ""boardColor"": ""Dim"" | ""Normal"" | ""Bright"",
  ""boardHeight"": integer 15-28,
  ""boardWidth"": integer 15-26,
  ""fruitsNumber"": integer 1-9,
  ""obstaclesNumber"": integer 0-10,
  ""speed"": ""Slow"" | ""Medium"" | ""Fast""
}}

For any setting not mentioned, pick a sensible value. 
Defaults are: Green color, Normal board, 20, 25, 5 fruits, 5 obstacles, and Medium speed.
Square boards have equal height and width.

Return ONLY the JSON object, nothing else.
";
        }
    }
}
