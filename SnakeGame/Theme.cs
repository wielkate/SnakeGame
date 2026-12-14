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

        // Flat colors for the manual setup preview, where emoji do not fit
        internal static string PixelHead(SnakeColor color) => color switch
        {
            SnakeColor.White => Colors.GREY,
            SnakeColor.Violet => Colors.LILAC,
            _ => Colors.RAIN_HEAD,
        };

        internal static string PixelBody(SnakeColor color) => color switch
        {
            SnakeColor.White => Colors.WHITE,
            SnakeColor.Violet => Colors.VIOLET,
            _ => Colors.GREEN,
        };

        internal static int Delay(Speed speed) => speed switch
        {
            Speed.Slow => 200,
            Speed.Medium => 150,
            _ => 100,
        };
    }
}
