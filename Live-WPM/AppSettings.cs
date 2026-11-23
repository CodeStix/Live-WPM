using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace LiveWPM
{
    /// <summary>
    /// User preferences stored as simple key=value lines in
    /// %APPDATA%\Live-WPM\settings.ini. Missing or invalid values fall back to defaults.
    /// </summary>
    public class AppSettings
    {
        public Point? Location;
        public int AveragingSeconds = FormWPM.MOVING_AVERAGE;
        public bool ShowSuffix = true;
        public bool EnableSmoothing = true;
        public int ThemeIndex = 0;
        public int SizeIndex = FormWPM.DEFAULT_SIZE_INDEX;
        public bool CountWords = false;

        private static string FilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Live-WPM", "settings.ini");
            }
        }

        private static bool TryInt(string value, out int number)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            try
            {
                if (!File.Exists(FilePath))
                    return settings;

                int x = 0, y = 0;
                bool hasX = false, hasY = false;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string value = line.Substring(eq + 1).Trim();
                    int number;
                    bool flag;

                    switch (key)
                    {
                        case "x":
                            hasX = TryInt(value, out x);
                            break;
                        case "y":
                            hasY = TryInt(value, out y);
                            break;
                        case "averagingseconds":
                            if (TryInt(value, out number)) settings.AveragingSeconds = number;
                            break;
                        case "theme":
                            if (TryInt(value, out number)) settings.ThemeIndex = number;
                            break;
                        case "size":
                            if (TryInt(value, out number)) settings.SizeIndex = number;
                            break;
                        case "showsuffix":
                            if (bool.TryParse(value, out flag)) settings.ShowSuffix = flag;
                            break;
                        case "enablesmoothing":
                            if (bool.TryParse(value, out flag)) settings.EnableSmoothing = flag;
                            break;
                        case "countwords":
                            if (bool.TryParse(value, out flag)) settings.CountWords = flag;
                            break;
                    }
                }
                if (hasX && hasY)
                    settings.Location = new Point(x, y);
            }
            catch (Exception)
            {
                // Unreadable settings must never stop the overlay from starting.
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var lines = new List<string>();
                if (Location.HasValue)
                {
                    lines.Add("x=" + Location.Value.X.ToString(CultureInfo.InvariantCulture));
                    lines.Add("y=" + Location.Value.Y.ToString(CultureInfo.InvariantCulture));
                }
                lines.Add("averagingSeconds=" + AveragingSeconds.ToString(CultureInfo.InvariantCulture));
                lines.Add("theme=" + ThemeIndex.ToString(CultureInfo.InvariantCulture));
                lines.Add("size=" + SizeIndex.ToString(CultureInfo.InvariantCulture));
                lines.Add("countWords=" + CountWords);
                lines.Add("showSuffix=" + ShowSuffix);
                lines.Add("enableSmoothing=" + EnableSmoothing);
                File.WriteAllLines(FilePath, lines);
            }
            catch (Exception)
            {
                // Not being able to save preferences is not worth interrupting the user.
            }
        }
    }
}
