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

        /// <summary>Returns the model's answer to the chat so far, or throws if OpenRouter can't be reached.</summary>
        internal static Task<ChatReply> Chat(IReadOnlyList<ChatTurn> history, SettingsDraft settled, CancellationToken cancellationToken)
        {
            var key = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("OPENROUTER_API_KEY is not set.");
            }

            var model = Environment.GetEnvironmentVariable("OPENROUTER_MODEL");
            if (string.IsNullOrWhiteSpace(model))
            {
                model = OpenRouterClient.DefaultModel;
            }

            return new OpenRouterClient(client, key, model).ChatAsync(history, settled, cancellationToken);
        }
    }
}
