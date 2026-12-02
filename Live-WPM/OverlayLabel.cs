using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LiveWPM
{
    /// <summary>
    /// A label that draws its text as smooth, optionally outlined shapes. The standard label
    /// uses ClearType, which leaves coloured fringes on a see-through window; this does not,
    /// and the outline keeps the text readable on both light and dark backgrounds.
    /// </summary>
    public class OverlayLabel : Label
    {
        /// <summary>Outline thickness as a fraction of the font size; 0 for no outline.</summary>
        public float OutlineRatio { get; set; }

        public Color OutlineColor { get; set; } = Color.FromArgb(30, 30, 30);

        /// <summary>Draws a frame around the label, used while the overlay is being moved.</summary>
        public bool ShowFrame { get; set; }

        public OverlayLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float emSize = g.DpiY * Font.SizeInPoints / 72f;
            float outline = emSize * OutlineRatio;
            float pad = Padding.Left + outline;

            var area = new RectangleF(pad, 0, ClientSize.Width - pad, ClientSize.Height);
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.Alignment = StringAlignment.Near;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags |= StringFormatFlags.NoWrap;

                // Winding fill: letters made of overlapping contours must not cut holes in each other.
                using (var path = new GraphicsPath(FillMode.Winding))
                {
                    path.AddString(Text, Font.FontFamily, (int)Font.Style, emSize, area, format);

                    if (outline > 0)
                    {
                        using (var pen = new Pen(OutlineColor, outline) { LineJoin = LineJoin.Round })
                            g.DrawPath(pen, path);
                    }
                    using (var brush = new SolidBrush(ForeColor))
                        g.FillPath(brush, path);
                }
            }

            if (ShowFrame)
            {
                using (var pen = new Pen(ForeColor, 2f))
                    g.DrawRectangle(pen, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
            }
        }
    }
}
