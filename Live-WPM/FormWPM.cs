using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LiveWPM
{
    public partial class FormWPM : Form
    {
        private int[] history;
        private int currentKeyPresses = 0;
        private int elapsedSeconds = 0;
        private Point dragStart;
        private int averagingSeconds = MOVING_AVERAGE;
        private bool settingsReady = false;
        private AppSettings settings;
        private ToolStripMenuItem moveToolStripMenuItem;
        private bool showSuffix = true;
        private bool enableSmoothing = true;
        private float lerpingWPM = 0f;
        private float currentWPM = 0f;

        public const int MOVING_AVERAGE = 5;

        // Averaging periods offered in the context menu, in seconds.
        private static readonly int[] AVERAGING_PERIODS = new int[] { 5, 30, 60, 5 * 60, 30 * 60 };

        // Average length of a word, used for the WPM definition and to estimate
        // how much a word-delete removes when the typed text is unknown.
        public const int AVERAGE_WORD_LENGTH = 5;
        private const int MAX_TYPED_BUFFER = 256;

        // Whether each recently typed character was whitespace (true) or not (false).
        // Only this flag is kept, never the character itself. It lets Ctrl+Backspace
        // subtract the length of the word that was actually deleted.
        private readonly List<bool> typedBuffer = new List<bool>();

        // Keys that move the caret: what Ctrl+Backspace would delete is no longer known.
        public static readonly Keys[] CURSOR_KEYS = new Keys[] {
            Keys.Escape, Keys.Tab, Keys.Home, Keys.End, Keys.PageUp, Keys.PageDown,
            Keys.Left, Keys.Right, Keys.Up, Keys.Down
        };

        // Keys that do not produce text and are therefore not counted.
        public static readonly Keys[] IGNORED_KEYS = new Keys[] {
            Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey,
            Keys.Shift, Keys.Alt, Keys.Control, Keys.ControlKey, Keys.RControlKey, Keys.LControlKey,
            Keys.CapsLock, Keys.LWin, Keys.RWin, Keys.Menu, Keys.LMenu, Keys.RMenu,
            Keys.Insert, Keys.NumLock, Keys.Scroll, Keys.PrintScreen, Keys.Pause, Keys.Apps
        };

        public FormWPM()
        {
            InitializeComponent();
            settings = AppSettings.Load();
            showSuffix = settings.ShowSuffix;
            enableSmoothing = settings.EnableSmoothing;
            if (AVERAGING_PERIODS.Contains(settings.AveragingSeconds))
                averagingSeconds = settings.AveragingSeconds;
            RestoreLocation();

            FormClosing += FormWPM_FormClosing;
            showWPMSuffixToolStripMenuItem.Checked = showSuffix;
            enableSmoothingToolStripMenuItem.Checked = enableSmoothing;
            InitializeAveragingMenu();
            InitializeMoveMenu();
            labelWPM.MouseDown += labelWPM_MouseDown;
            labelWPM.MouseMove += labelWPM_MouseMove;
            labelWPM.MouseUp += labelWPM_MouseUp;
            settingsReady = true;
        }

        /// <summary>Uses the saved position, unless that spot is no longer on any screen.</summary>
        private void RestoreLocation()
        {
            if (!settings.Location.HasValue)
                return;
            var area = new Rectangle(settings.Location.Value, Size);
            if (Screen.AllScreens.Any(screen => screen.Bounds.IntersectsWith(area)))
                Location = settings.Location.Value;
        }

        private void SaveSettings()
        {
            if (!settingsReady)
                return;
            settings.Location = Location;
            settings.AveragingSeconds = averagingSeconds;
            settings.ShowSuffix = showSuffix;
            settings.EnableSmoothing = enableSmoothing;
            settings.Save();
        }

        private void InitializeMoveMenu()
        {
            moveToolStripMenuItem = new ToolStripMenuItem("Move overlay") { CheckOnClick = true };
            moveToolStripMenuItem.CheckedChanged += moveToolStripMenuItem_CheckedChanged;

            // Menu order: appearance and behaviour first, Exit last.
            var averaging = contextMenuStrip1.Items[contextMenuStrip1.Items.Count - 1];
            contextMenuStrip1.Items.Clear();
            contextMenuStrip1.Items.AddRange(new ToolStripItem[] {
                moveToolStripMenuItem,
                averaging,
                showWPMSuffixToolStripMenuItem,
                enableSmoothingToolStripMenuItem,
                toolStripSeparator1,
                exitToolStripMenuItem
            });
        }

        // While moving, the whole box is drawn and grabbable. Otherwise only the
        // yellow text is solid and everything else is click-through.
        private void moveToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        {
            bool moving = moveToolStripMenuItem.Checked;
            labelWPM.BackColor = moving ? Color.FromArgb(64, 64, 64) : Color.Black;
            labelWPM.Cursor = moving ? Cursors.SizeAll : Cursors.Default;
            if (!moving)
                SaveSettings();
        }

        private static string FormatPeriod(int seconds)
        {
            if (seconds < 60) return seconds + " seconds";
            return seconds / 60 == 1 ? "1 minute" : (seconds / 60) + " minutes";
        }

        private void InitializeAveragingMenu()
        {
            var parent = new ToolStripMenuItem("Averaging period");
            foreach (int seconds in AVERAGING_PERIODS)
            {
                var item = new ToolStripMenuItem(FormatPeriod(seconds)) { Tag = seconds, Checked = seconds == averagingSeconds };
                item.Click += averagingPeriodItem_Click;
                parent.DropDownItems.Add(item);
            }
            contextMenuStrip1.Items.Add(parent);
        }

        private void averagingPeriodItem_Click(object sender, EventArgs e)
        {
            var clicked = (ToolStripMenuItem)sender;
            foreach (ToolStripMenuItem item in ((ToolStripMenuItem)clicked.OwnerItem).DropDownItems)
                item.Checked = item == clicked;
            SetAveragingPeriod((int)clicked.Tag);
        }

        /// <summary>Resizes the history window, keeping the most recent seconds.</summary>
        private void SetAveragingPeriod(int seconds)
        {
            averagingSeconds = seconds;
            var resized = new int[seconds];
            int keep = Math.Min(seconds, history.Length);
            Array.Copy(history, history.Length - keep, resized, seconds - keep, keep);
            history = resized;
            currentWPM = CalculateWPM();
            SaveSettings();
        }

        // The overlay is a small transparent window: drag the text to move it (also across monitors).
        private void labelWPM_MouseDown(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                dragStart = Control.MousePosition;
        }

        private void labelWPM_MouseMove(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;
            Point now = Control.MousePosition;
            Location = new Point(Location.X + now.X - dragStart.X, Location.Y + now.Y - dragStart.Y);
            dragStart = now;
        }

        private void labelWPM_MouseUp(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                SaveSettings();
        }

        private void FormWPM_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSettings();
            WindowsKeyboardHook.OnGlobalKey -= WindowsKeyboardHook_OnGlobalKey;
        }

        private void FormWPM_Load(object sender, EventArgs e)
        {
            history = new int[averagingSeconds];
            WindowsKeyboardHook.OnGlobalKey += WindowsKeyboardHook_OnGlobalKey;
        }

        private void WindowsKeyboardHook_OnGlobalKey(Keys key)
        {
            if (CURSOR_KEYS.Contains(key))
            {
                typedBuffer.Clear();
                return;
            }
            if (IGNORED_KEYS.Contains(key))
                return;

            // Ctrl+<key> is a shortcut, not typing. Alt as well means AltGr (e.g. @ or €), which is typing.
            bool shortcut = WindowsKeyboardHook.IsKeyDown(Keys.ControlKey) && !WindowsKeyboardHook.IsKeyDown(Keys.Menu);

            if (key == Keys.Back)
            {
                currentKeyPresses -= shortcut ? DeleteWordBackwards() : DeleteCharBackwards();
            }
            else if (key == Keys.Delete)
            {
                // Deletes ahead of the caret, so the typed buffer behind it is unaffected.
                currentKeyPresses -= shortcut ? AVERAGE_WORD_LENGTH : 1;
            }
            else if (shortcut)
            {
                // Ctrl+V, Ctrl+Z, ... may change the text in unknown ways.
                typedBuffer.Clear();
            }
            else
            {
                currentKeyPresses++;
                typedBuffer.Add(key == Keys.Space || key == Keys.Enter);
                if (typedBuffer.Count > MAX_TYPED_BUFFER)
                    typedBuffer.RemoveAt(0);
            }
        }

        /// <summary>Returns how many characters a Backspace removes.</summary>
        private int DeleteCharBackwards()
        {
            if (typedBuffer.Count > 0)
                typedBuffer.RemoveAt(typedBuffer.Count - 1);
            return 1;
        }

        /// <summary>
        /// Returns how many characters Ctrl+Backspace removes: any whitespace before the caret
        /// plus the word before it. Falls back to an average word if nothing is known.
        /// </summary>
        private int DeleteWordBackwards()
        {
            if (typedBuffer.Count == 0)
                return AVERAGE_WORD_LENGTH;

            int removed = 0;
            while (typedBuffer.Count > 0 && typedBuffer[typedBuffer.Count - 1])
            {
                typedBuffer.RemoveAt(typedBuffer.Count - 1);
                removed++;
            }
            while (typedBuffer.Count > 0 && !typedBuffer[typedBuffer.Count - 1])
            {
                typedBuffer.RemoveAt(typedBuffer.Count - 1);
                removed++;
            }
            return removed;
        }

        private void ShiftHistory(int lastValue)
        {
            for(int i = 0; i < history.Length - 1; i++)
                history[i] = history[i + 1];

            history[history.Length - 1] = lastValue;
        }

        private float CalculateWPM()
        {
            // Net characters typed (corrections subtracted) over the period actually covered so far.
            int covered = Math.Min(history.Length, elapsedSeconds);
            if (covered == 0)
                return 0f;

            int characters = 0;
            for (int i = history.Length - covered; i < history.Length; i++)
                characters += history[i];

            return Math.Max(0f, characters / 5f * 60f / covered);
        }

        private void updateTimer_Tick(object sender, EventArgs e)
        {
            ShiftHistory(currentKeyPresses);
            currentKeyPresses = 0;
            if (elapsedSeconds < int.MaxValue)
                elapsedSeconds++;
            currentWPM = CalculateWPM();
        }

        private void exitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Close();
            //Environment.Exit(0);
        }

        private void showWPMSuffixToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        {
            showSuffix = showWPMSuffixToolStripMenuItem.Checked;
            SaveSettings();
        }

        private float Lerp(float a, float b, float t)
        {
            return (1f - t) * a + t * b;
        }

        private void lerpTimer_Tick(object sender, EventArgs e)
        {
            if (enableSmoothing)
            {
                lerpingWPM = Lerp(lerpingWPM, currentWPM, 0.1f);
            }
            else
            {
                lerpingWPM = currentWPM;
            }

            labelWPM.Text = $"{Math.Round(lerpingWPM)}" + (showSuffix ? " WPM" : "");
        }

        private void enableSmoothingToolStripMenuItem_Click(object sender, EventArgs e)
        {
            enableSmoothing = enableSmoothingToolStripMenuItem.Checked;
            SaveSettings();
        }
    }
}
