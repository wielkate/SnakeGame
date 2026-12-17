using System.Text.RegularExpressions;

namespace SnakeGame.Core;

public enum SetupAnswer { Unclear, Manual, AiText, AiVoice }

/// <summary>Understands the player's spoken answer to "manually, with AI by typing or with AI by voice?".</summary>
public static class SetupAnswers
{
    private static readonly Regex ManualWords = new(@"\b(manual\w*|myself|by hand|hands?)\b", RegexOptions.IgnoreCase);
    private static readonly Regex AiWords = new(@"\b(ai|artificial|assistant|chat\w*|bot)\b", RegexOptions.IgnoreCase);
    private static readonly Regex TextWords = new(@"\b(text|typ\w*|keyboard|writ\w*)\b", RegexOptions.IgnoreCase);
    private static readonly Regex VoiceWords = new(@"\b(voice|speak\w*|talk\w*|microphone|say|aloud)\b", RegexOptions.IgnoreCase);

    /// <summary>
    /// Unclear when the text names no way or several, as when the player repeats the question.
    /// AI on its own means AI by voice, because the player is talking already.
    /// </summary>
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
        var typed = TextWords.IsMatch(heard);
        var spoken = VoiceWords.IsMatch(heard);

        if (manual)
        {
            return ai || typed || spoken ? SetupAnswer.Unclear : SetupAnswer.Manual;
        }
        if (typed && spoken)
        {
            return SetupAnswer.Unclear;
        }
        if (typed)
        {
            return SetupAnswer.AiText;
        }
        return spoken || ai ? SetupAnswer.AiVoice : SetupAnswer.Unclear;
    }
}
