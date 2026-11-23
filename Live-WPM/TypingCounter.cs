using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace LiveWPM
{
    /// <summary>
    /// Turns raw key presses into a net count of typed characters and words.
    /// Only keys that produce text count; shortcuts and navigation do not, and
    /// deleting text subtracts what it removes.
    ///
    /// A word is counted when it is finished, i.e. when a space (or Enter) is typed
    /// after at least one non-space character.
    /// </summary>
    public class TypingCounter
    {
        /// <summary>Average length of a word, used when the text a deletion removes is unknown.</summary>
        public const int AVERAGE_WORD_LENGTH = 5;

        private const int MAX_TYPED_BUFFER = 256;

        // Whether each recently typed character was whitespace (true) or not (false).
        // Only this flag is kept, never the character itself. It lets a deletion subtract
        // the length of what was actually removed.
        private readonly List<bool> typedBuffer = new List<bool>();

        private int characters;
        private int words;

        // Keys that move the caret: what a later deletion would remove is no longer known.
        private static readonly Keys[] CARET_KEYS = new Keys[] {
            Keys.Escape, Keys.Tab, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown,
            Keys.Left, Keys.Right, Keys.Up, Keys.Down
        };

        /// <summary>Whether pressing this key on its own types a character.</summary>
        public static bool IsTextKey(Keys key)
        {
            int code = (int)key;
            return (code >= (int)Keys.A && code <= (int)Keys.Z)
                || (code >= (int)Keys.D0 && code <= (int)Keys.D9)
                || (code >= (int)Keys.NumPad0 && code <= (int)Keys.NumPad9)
                || key == Keys.Multiply || key == Keys.Add || key == Keys.Subtract
                || key == Keys.Decimal || key == Keys.Divide
                || key == Keys.Space || key == Keys.Enter
                || (code >= (int)Keys.Oem1 && code <= (int)Keys.Oem3)       // ; = , - . / `
                || (code >= (int)Keys.Oem4 && code <= (int)Keys.Oem8)       // [ \ ] ' and the 8th OEM key
                || key == Keys.OemBackslash
                || key == Keys.ProcessKey || key == Keys.Packet;           // IME and unicode input
        }

        /// <summary>
        /// Registers a key press. <paramref name="ctrl"/>, <paramref name="alt"/> and
        /// <paramref name="win"/> tell which modifiers are held. Ctrl+Alt together is
        /// AltGr, which types characters such as @ or the euro sign.
        /// </summary>
        public void KeyPressed(Keys key, bool ctrl, bool alt, bool win)
        {
            if (CARET_KEYS.Contains(key))
            {
                typedBuffer.Clear();
                return;
            }

            bool deletes = key == Keys.Back || key == Keys.Delete;
            if (!deletes && !IsTextKey(key))
                return;

            // Ctrl+Alt (AltGr) falls through to normal typing below.
            bool command = win || (alt && !ctrl);      // Win+<key>, Alt+<key>
            bool ctrlOnly = ctrl && !alt;

            if (command)
            {
                // Window and application shortcuts: not typing, and they may change the text.
                typedBuffer.Clear();
                return;
            }

            if (key == Keys.Back)
            {
                if (ctrlOnly)
                    DeleteWordBackwards();
                else
                    DeleteCharBackwards();
            }
            else if (key == Keys.Delete)
            {
                // Deletes ahead of the caret, so the typed buffer behind it is unaffected.
                characters -= ctrlOnly ? AVERAGE_WORD_LENGTH : 1;
            }
            else if (ctrlOnly)
            {
                // Ctrl+C, Ctrl+V, Ctrl+Z, ... are not typing and may change the text.
                typedBuffer.Clear();
            }
            else
            {
                Type(key == Keys.Space || key == Keys.Enter);
            }
        }

        /// <summary>
        /// Returns the net characters and words since the last call and resets them.
        /// Values are negative when more was deleted than typed.
        /// </summary>
        public void Take(out int netCharacters, out int netWords)
        {
            netCharacters = characters;
            netWords = words;
            characters = 0;
            words = 0;
        }

        private void Type(bool whitespace)
        {
            characters++;
            if (whitespace && typedBuffer.Count > 0 && !typedBuffer[typedBuffer.Count - 1])
                words++;     // a word was just finished

            typedBuffer.Add(whitespace);
            if (typedBuffer.Count > MAX_TYPED_BUFFER)
                typedBuffer.RemoveAt(0);
        }

        private void DeleteCharBackwards()
        {
            characters--;
            if (typedBuffer.Count == 0)
                return;

            bool removedWhitespace = typedBuffer[typedBuffer.Count - 1];
            typedBuffer.RemoveAt(typedBuffer.Count - 1);

            // Removing the space after a finished word makes that word unfinished again.
            if (removedWhitespace && typedBuffer.Count > 0 && !typedBuffer[typedBuffer.Count - 1])
                words--;
        }

        // Ctrl+Backspace removes the whitespace before the caret plus the word before it.
        // With nothing known about the text, it is assumed to remove an average word.
        private void DeleteWordBackwards()
        {
            if (typedBuffer.Count == 0)
            {
                characters -= AVERAGE_WORD_LENGTH;
                return;
            }

            int spaces = 0, letters = 0;
            while (typedBuffer.Count > 0 && typedBuffer[typedBuffer.Count - 1])
            {
                typedBuffer.RemoveAt(typedBuffer.Count - 1);
                spaces++;
            }
            while (typedBuffer.Count > 0 && !typedBuffer[typedBuffer.Count - 1])
            {
                typedBuffer.RemoveAt(typedBuffer.Count - 1);
                letters++;
            }

            characters -= spaces + letters;
            if (spaces > 0 && letters > 0)
                words--;     // the word had been finished (and counted)
        }
    }
}
