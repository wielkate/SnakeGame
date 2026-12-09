using System;
using System.IO;
using System.Media;

namespace SnakeGame
{
    internal static class Sounds
    {
        // Next to the executable, so the game can be started from any folder
        private static SoundPlayer Player(string file) =>
            new SoundPlayer(Path.Combine(AppContext.BaseDirectory, "Sounds", file));

        internal static readonly SoundPlayer countdownSound = Player("countdown.wav");
        internal static readonly SoundPlayer gameOverSound = Player("game_over.wav");
        internal static readonly SoundPlayer introSound = Player("intro.wav");
        internal static readonly SoundPlayer pickSound = Player("pick.wav");
        internal static readonly SoundPlayer selectSound = Player("select.wav");
    }
}
