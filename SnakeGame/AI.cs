using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SnakeGame.Core;

namespace SnakeGame
{
    internal static class AI
    {
        private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        /// <summary>Returns Gemini's answer to the chat so far, or throws if it can't be reached.</summary>
        internal static Task<ChatReply> Chat(IReadOnlyList<ChatTurn> history, CancellationToken cancellationToken)
        {
            var key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("GEMINI_API_KEY is not set.");
            }

            var model = Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? GeminiClient.DefaultModel;
            return new GeminiClient(client, key, model).ChatAsync(history, cancellationToken);
        }
    }
}
