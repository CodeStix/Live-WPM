using System.Drawing;

namespace LiveWPM
{
    /// <summary>How the overlay looks: text colour, and either a solid box or a see-through background.</summary>
    public class DisplayTheme
    {
        public string Name;
        public Color TextColor;

        /// <summary>Colour of the box behind the text, or null for a see-through background.</summary>
        public Color? BoxColor;

        /// <summary>Outline thickness as a fraction of the font size (only used without a box).</summary>
        public float OutlineRatio;

        public static readonly DisplayTheme[] All = new DisplayTheme[] {
            new DisplayTheme { Name = "Yellow, no background", TextColor = Color.Yellow, BoxColor = null, OutlineRatio = 0.06f },
            new DisplayTheme { Name = "Dark", TextColor = Color.FromArgb(245, 245, 245), BoxColor = Color.FromArgb(28, 28, 30) },
            new DisplayTheme { Name = "Light", TextColor = Color.FromArgb(25, 25, 28), BoxColor = Color.FromArgb(245, 245, 247) },
            new DisplayTheme { Name = "Terminal", TextColor = Color.FromArgb(70, 255, 120), BoxColor = Color.FromArgb(8, 18, 10) },
        };
    }
}
