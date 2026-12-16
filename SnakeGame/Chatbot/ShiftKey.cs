using System;
using System.Runtime.InteropServices;

namespace SnakeGame
{
    /// <summary>
    /// Notices a tap on the Shift key. The console never reports Shift on its own, so this asks Windows,
    /// and a Shift that was held for a capital letter does not count as a tap.
    /// </summary>
    internal sealed class ShiftKey
    {
        private const int VirtualShift = 0x10;

        private bool down;
        private bool used; // a key was typed while Shift was held

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        /// <summary>Tell it about every key read from the console, before asking <see cref="Tapped"/>.</summary>
        internal void Observe(ConsoleKeyInfo key)
        {
            if ((key.Modifiers & ConsoleModifiers.Shift) != 0)
            {
                used = true;
            }
        }

        /// <summary>True once, when Shift is let go and nothing else was pressed with it.</summary>
        internal bool Tapped()
        {
            var now = (GetAsyncKeyState(VirtualShift) & 0x8000) != 0;
            var tapped = down && !now && !used;
            if (!now)
            {
                used = false;
            }
            down = now;
            return tapped;
        }
    }
}
