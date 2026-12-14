using SnakeGame.Core;

namespace SnakeGame
{
    /// <summary>How the settings look and feel in the console.</summary>
    internal static class Theme
    {
        internal static readonly string[] FRUITS = { "🍎", "🍊", "🍐", "🍉", "🍌", "🍒", "🥝", "🥕", "🥦", "🥑" };
        internal const string OBSTACLE = "🧱";

        internal static string Board(BoardStyle style) => style switch
        {
            BoardStyle.Bright => "▓",
            BoardStyle.Normal => "▒",
            _ => "░",
        };

        internal static string WallColor(BoardStyle style) => style switch
        {
            BoardStyle.Bright => Colors.GREEN,
            BoardStyle.Normal => Colors.RAIN_MID,
            _ => Colors.PLATE_BORDER,
        };

        internal static string Head(SnakeColor color) => color switch
        {
            SnakeColor.White => "💀",
            SnakeColor.Violet => "😈",
            _ => "👽",
        };

        internal static string Body(SnakeColor color) => color switch
        {
            SnakeColor.White => "⚪",
            SnakeColor.Violet => "🟣",
            _ => "🟢",
        };

        internal static int Delay(Speed speed) => speed switch
        {
            Speed.Slow => 200,
            Speed.Medium => 150,
            _ => 100,
        };
    }
}
