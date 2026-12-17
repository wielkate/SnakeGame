using System;
using System.IO;
using System.Media;
using NAudio.Wave;

namespace SnakeGame
{
    internal static class Sounds
    {
        // Next to the executable, so the game can be started from any folder
        private static SoundPlayer Player(string file) =>
            new SoundPlayer(Path.Combine(AppContext.BaseDirectory, "Sounds", file));

        /// <summary>How long a sound lasts, so something can start when it is over. SoundPlayer does not tell.</summary>
        internal static TimeSpan Length(string file)
        {
            try
            {
                using var reader = new WaveFileReader(Path.Combine(AppContext.BaseDirectory, "Sounds", file));
                return reader.TotalTime;
            }
            catch (Exception)
            {
                return TimeSpan.FromSeconds(3);
            }
        }

        internal static readonly SoundPlayer countdownSound = Player("countdown.wav");
        internal static readonly SoundPlayer gameOverSound = Player("game_over.wav");
        internal static readonly SoundPlayer introSound = Player("intro.wav");
        internal static readonly SoundPlayer pickSound = Player("pick.wav");
        internal static readonly SoundPlayer selectSound = Player("select.wav");
    }
}
