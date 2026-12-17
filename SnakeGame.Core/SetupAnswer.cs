using System.Text.RegularExpressions;

namespace SnakeGame.Core;

public enum SetupAnswer { Unclear, Manual, AI }

/// <summary>Understands the player's spoken answer to "manually or with AI?".</summary>
public static class SetupAnswers
{
    private static readonly Regex ManualWords = new(@"\b(manual\w*|myself|by hand|hands?)\b", RegexOptions.IgnoreCase);
    private static readonly Regex AiWords = new(@"\b(ai|artificial|assistant|chat\w*|bot)\b", RegexOptions.IgnoreCase);

    /// <summary>Unclear when the text names neither way or both, as when the player repeats the question.</summary>
    public static SetupAnswer Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return SetupAnswer.Unclear;
        }

        var heard = text.Replace(".", "").Replace("-", " "); // "A.I." and "A I" are AI
        heard = Regex.Replace(heard, @"\b[Aa] [Ii]\b", "AI");
        var manual = ManualWords.IsMatch(heard);
        var ai = AiWords.IsMatch(heard);
        return manual == ai ? SetupAnswer.Unclear : manual ? SetupAnswer.Manual : SetupAnswer.AI;
    }
}
