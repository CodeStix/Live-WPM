using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace LiveWPM
{
    public partial class FormWPM : Form
    {
        public const int MOVING_AVERAGE = 5;

        // Averaging periods offered in the context menu, in seconds.
        private static readonly int[] AVERAGING_PERIODS = new int[] { 5, 30, 60, 5 * 60, 30 * 60 };

        // Text sizes offered in the context menu, in points.
        private static readonly string[] SIZE_NAMES = new string[] { "Small", "Medium", "Large", "Extra large" };
        private static readonly float[] SIZE_POINTS = new float[] { 24f, 36f, 54f, 72f };
        public const int DEFAULT_SIZE_INDEX = 1;

        private readonly TypingCounter counter = new TypingCounter();
        private int[] characterHistory;     // net characters typed in each of the last seconds
        private int[] wordHistory;          // net words finished in each of the last seconds
        private int elapsedSeconds = 0;

        private AppSettings settings;
        private bool settingsReady = false;
        private int averagingSeconds = MOVING_AVERAGE;
        private int themeIndex = 0;
        private int sizeIndex = DEFAULT_SIZE_INDEX;
        private bool countWords = false;
        private bool showSuffix = true;
        private bool enableSmoothing = true;

        private ToolStripMenuItem moveToolStripMenuItem;
        private Font createdFont;
        private Point dragStart;
        private float lerpingWPM = 0f;
        private float currentWPM = 0f;

        public FormWPM()
        {
            InitializeComponent();
            settings = AppSettings.Load();
            showSuffix = settings.ShowSuffix;
            enableSmoothing = settings.EnableSmoothing;
            countWords = settings.CountWords;
            if (AVERAGING_PERIODS.Contains(settings.AveragingSeconds))
                averagingSeconds = settings.AveragingSeconds;
            if (settings.ThemeIndex >= 0 && settings.ThemeIndex < DisplayTheme.All.Length)
                themeIndex = settings.ThemeIndex;
            if (settings.SizeIndex >= 0 && settings.SizeIndex < SIZE_POINTS.Length)
                sizeIndex = settings.SizeIndex;

            FormClosing += FormWPM_FormClosing;
            showWPMSuffixToolStripMenuItem.Checked = showSuffix;
            enableSmoothingToolStripMenuItem.Checked = enableSmoothing;
            BuildMenu();
            ApplyAppearance();
            RestoreLocation();

            labelWPM.MouseDown += labelWPM_MouseDown;
            labelWPM.MouseMove += labelWPM_MouseMove;
            labelWPM.MouseUp += labelWPM_MouseUp;
            settingsReady = true;
        }

        // ---------------------------------------------------------------- settings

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
            settings.ThemeIndex = themeIndex;
            settings.SizeIndex = sizeIndex;
            settings.CountWords = countWords;
            settings.ShowSuffix = showSuffix;
            settings.EnableSmoothing = enableSmoothing;
            settings.Save();
        }

        // ---------------------------------------------------------------- menu

        private void BuildMenu()
        {
            moveToolStripMenuItem = new ToolStripMenuItem("Move overlay") { CheckOnClick = true };
            moveToolStripMenuItem.CheckedChanged += moveToolStripMenuItem_CheckedChanged;

            var themeMenu = CreateChoiceMenu("Theme",
                DisplayTheme.All.Select(theme => theme.Name).ToArray(), themeIndex,
                index => { themeIndex = index; ApplyAppearance(); SaveSettings(); });

            var sizeMenu = CreateChoiceMenu("Text size", SIZE_NAMES, sizeIndex,
                index => { sizeIndex = index; ApplyAppearance(); SaveSettings(); });

            var averagingMenu = CreateChoiceMenu("Averaging period",
                AVERAGING_PERIODS.Select(FormatPeriod).ToArray(), Array.IndexOf(AVERAGING_PERIODS, averagingSeconds),
                index => SetAveragingPeriod(AVERAGING_PERIODS[index]));

            var countMenu = CreateChoiceMenu("Count by",
                new string[] { "Characters / 5 (standard)", "Words (separated by spaces)" }, countWords ? 1 : 0,
                index => { countWords = index == 1; currentWPM = CalculateWPM(); SaveSettings(); });

            contextMenuStrip1.Items.Clear();
            contextMenuStrip1.Items.AddRange(new ToolStripItem[] {
                moveToolStripMenuItem,
                themeMenu,
                sizeMenu,
                averagingMenu,
                countMenu,
                showWPMSuffixToolStripMenuItem,
                enableSmoothingToolStripMenuItem,
                toolStripSeparator1,
                exitToolStripMenuItem
            });
        }

        /// <summary>Creates a submenu where exactly one entry is ticked at a time.</summary>
        private static ToolStripMenuItem CreateChoiceMenu(string title, string[] labels, int selected, Action<int> onChosen)
        {
            var parent = new ToolStripMenuItem(title);
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var item = new ToolStripMenuItem(labels[i]) { Checked = i == selected };
                item.Click += (sender, e) =>
                {
                    foreach (ToolStripMenuItem other in parent.DropDownItems)
                        other.Checked = other == item;
                    onChosen(index);
                };
                parent.DropDownItems.Add(item);
            }
            return parent;
        }

        private static string FormatPeriod(int seconds)
        {
            if (seconds < 60) return seconds + " seconds";
            return seconds / 60 == 1 ? "1 minute" : (seconds / 60) + " minutes";
        }

        // ---------------------------------------------------------------- appearance

        /// <summary>Applies the current theme and text size, and fits the window around the text.</summary>
        private void ApplyAppearance()
        {
            DisplayTheme theme = DisplayTheme.All[themeIndex];
            bool moving = moveToolStripMenuItem.Checked;

            // Without a box the background is the transparency key colour (black), so only the
            // text is solid. While moving, a grey box is shown so the whole window can be grabbed.
            labelWPM.ForeColor = theme.TextColor;
            labelWPM.BackColor = theme.BoxColor ?? (moving ? Color.FromArgb(64, 64, 64) : Color.Black);
            labelWPM.OutlineRatio = theme.BoxColor.HasValue ? 0f : theme.OutlineRatio;
            labelWPM.ShowFrame = moving;
            labelWPM.Cursor = moving ? Cursors.SizeAll : Cursors.Default;

            Font previous = createdFont;
            createdFont = new Font(labelWPM.Font.FontFamily, SIZE_POINTS[sizeIndex], FontStyle.Regular, GraphicsUnit.Point);
            labelWPM.Font = createdFont;
            if (previous != null)
                previous.Dispose();

            FitToText(FormatValue(lerpingWPM));
            labelWPM.Invalidate();
        }

        private string FormatValue(float wpm)
        {
            return $"{Math.Round(wpm)}" + (showSuffix ? " WPM" : "");
        }

        /// <summary>Sizes the window around the given text.</summary>
        private void FitToText(string value)
        {
            Size text = TextRenderer.MeasureText(value, labelWPM.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);

            float em;
            using (Graphics g = CreateGraphics())
                em = g.DpiY * labelWPM.Font.SizeInPoints / 72f;

            int padding = (int)Math.Round(em * 0.3f);
            int outline = (int)Math.Ceiling(em * labelWPM.OutlineRatio);
            labelWPM.Padding = new Padding(padding, 0, padding, 0);
            ClientSize = new Size(
                (int)(text.Width * 1.04f) + 2 * (padding + outline),
                text.Height + padding + 2 * outline);
        }

        private void moveToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        {
            ApplyAppearance();
            if (!moveToolStripMenuItem.Checked)
                SaveSettings();
        }

        // ---------------------------------------------------------------- dragging

        // The overlay is a small window: drag it to move it (also across monitors).
        private void labelWPM_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                dragStart = Control.MousePosition;
        }

        private void labelWPM_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;
            Point now = Control.MousePosition;
            Location = new Point(Location.X + now.X - dragStart.X, Location.Y + now.Y - dragStart.Y);
            dragStart = now;
        }

        private void labelWPM_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                SaveSettings();
        }

        // ---------------------------------------------------------------- counting

        private void FormWPM_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSettings();
            WindowsKeyboardHook.OnGlobalKey -= WindowsKeyboardHook_OnGlobalKey;
        }

        private void FormWPM_Load(object sender, EventArgs e)
        {
            characterHistory = new int[averagingSeconds];
            wordHistory = new int[averagingSeconds];
            WindowsKeyboardHook.OnGlobalKey += WindowsKeyboardHook_OnGlobalKey;
        }

        private void WindowsKeyboardHook_OnGlobalKey(Keys key)
        {
            counter.KeyPressed(key,
                WindowsKeyboardHook.IsKeyDown(Keys.ControlKey),
                WindowsKeyboardHook.IsKeyDown(Keys.Menu),
                WindowsKeyboardHook.IsKeyDown(Keys.LWin) || WindowsKeyboardHook.IsKeyDown(Keys.RWin));
        }

        /// <summary>Resizes the history window, keeping the most recent seconds.</summary>
        private void SetAveragingPeriod(int seconds)
        {
            averagingSeconds = seconds;
            characterHistory = ResizeHistory(characterHistory, seconds);
            wordHistory = ResizeHistory(wordHistory, seconds);
            currentWPM = CalculateWPM();
            SaveSettings();
        }

        private static int[] ResizeHistory(int[] history, int length)
        {
            var resized = new int[length];
            int keep = Math.Min(length, history.Length);
            Array.Copy(history, history.Length - keep, resized, length - keep, keep);
            return resized;
        }

        private static void ShiftHistory(int[] history, int lastValue)
        {
            for (int i = 0; i < history.Length - 1; i++)
                history[i] = history[i + 1];

            history[history.Length - 1] = lastValue;
        }

        private float CalculateWPM()
        {
            // Net amount typed (deletions subtracted) over the period actually covered so far.
            int covered = Math.Min(characterHistory.Length, elapsedSeconds);
            if (covered == 0)
                return 0f;

            int[] history = countWords ? wordHistory : characterHistory;
            int total = 0;
            for (int i = history.Length - covered; i < history.Length; i++)
                total += history[i];

            float words = countWords ? total : total / (float)TypingCounter.AVERAGE_WORD_LENGTH;
            return Math.Max(0f, words * 60f / covered);
        }

        private void updateTimer_Tick(object sender, EventArgs e)
        {
            int characters, words;
            counter.Take(out characters, out words);
            ShiftHistory(characterHistory, characters);
            ShiftHistory(wordHistory, words);
            if (elapsedSeconds < int.MaxValue)
                elapsedSeconds++;
            currentWPM = CalculateWPM();
        }

        // ---------------------------------------------------------------- other menu items

        private void exitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void showWPMSuffixToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        {
            showSuffix = showWPMSuffixToolStripMenuItem.Checked;
            if (settingsReady)
                FitToText(FormatValue(lerpingWPM));
            SaveSettings();
        }

        private void enableSmoothingToolStripMenuItem_Click(object sender, EventArgs e)
        {
            enableSmoothing = enableSmoothingToolStripMenuItem.Checked;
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

            string value = FormatValue(lerpingWPM);
            if (value != labelWPM.Text)
            {
                labelWPM.Text = value;
                FitToText(value);
            }
        }
    }
}
