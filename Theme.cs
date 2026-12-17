using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ServiceDeck
{
    public static class Palette
    {
        public static readonly Color Background = Color.FromArgb(244, 246, 251);
        public static readonly Color Surface = Color.White;
        public static readonly Color SurfaceHover = Color.FromArgb(251, 252, 255);
        public static readonly Color Ink = Color.FromArgb(16, 24, 40);
        public static readonly Color InkSoft = Color.FromArgb(52, 64, 84);
        public static readonly Color Muted = Color.FromArgb(102, 112, 133);
        public static readonly Color Subtle = Color.FromArgb(152, 162, 179);
        public static readonly Color Border = Color.FromArgb(229, 233, 241);
        public static readonly Color BorderSoft = Color.FromArgb(238, 241, 247);
        public static readonly Color Primary = Color.FromArgb(79, 70, 229);
        public static readonly Color PrimaryHover = Color.FromArgb(67, 56, 202);
        public static readonly Color PrimaryDark = Color.FromArgb(55, 48, 163);
        public static readonly Color PrimarySoft = Color.FromArgb(238, 242, 255);
        public static readonly Color Blue = Color.FromArgb(37, 99, 235);
        public static readonly Color Sky = Color.FromArgb(14, 165, 233);
        public static readonly Color Teal = Color.FromArgb(13, 148, 136);
        public static readonly Color Green = Color.FromArgb(5, 150, 105);
        public static readonly Color GreenDark = Color.FromArgb(6, 95, 70);
        public static readonly Color GreenSoft = Color.FromArgb(236, 253, 245);
        public static readonly Color GreenBorder = Color.FromArgb(167, 243, 208);
        public static readonly Color Red = Color.FromArgb(217, 45, 32);
        public static readonly Color RedHover = Color.FromArgb(180, 35, 24);
        public static readonly Color RedDark = Color.FromArgb(180, 35, 24);
        public static readonly Color RedSoft = Color.FromArgb(254, 243, 242);
        public static readonly Color RedBorder = Color.FromArgb(254, 205, 202);
        public static readonly Color Amber = Color.FromArgb(217, 119, 6);
        public static readonly Color AmberSoft = Color.FromArgb(255, 250, 235);
        public static readonly Color AmberBorder = Color.FromArgb(254, 223, 137);
        public static readonly Color SidebarTop = Color.FromArgb(10, 18, 36);
        public static readonly Color SidebarBottom = Color.FromArgb(15, 27, 52);
        public static readonly Color SidebarCard = Color.FromArgb(20, 33, 58);
        public static readonly Color SidebarBorder = Color.FromArgb(35, 52, 82);
        public static readonly Color SidebarText = Color.FromArgb(218, 225, 242);
        public static readonly Color SidebarMuted = Color.FromArgb(132, 150, 183);
    }

    public enum IconKind
    {
        Search,
        GitHub,
        Refresh,
        Restart,
        Play,
        PlayCircle,
        Stop,
        Server,
        Box,
        Pulse,
        Grid,
        Bolt,
        CircleMinus,
        Shield,
        Lock,
        ChevronDown,
        Sort,
        Close,
        Minimize,
        Maximize,
        Restore,
        Check,
        CheckCircle,
        Warning,
        Error,
        Info,
        Clock,
        Trash,
        ArrowRight,
        Dot,
        Sliders
    }

    public static class Ui
    {
        public static float Scale = 1f;
        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();

        public static void Init()
        {
            float dpi;
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero)) { dpi = graphics.DpiX; }
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            float desired = Math.Max(0.88f, dpi / 120f);
            float fitWidth = (area.Width - 64f) / 1180f;
            float fitHeight = (area.Height - 84f) / 740f;
            Scale = Math.Min(desired, Math.Min(fitWidth, fitHeight));
            if (Scale < 0.7f) Scale = 0.7f;
        }

        public static int D(float logical)
        {
            return (int)Math.Round(logical * Scale);
        }

        public static float F(float logical)
        {
            return logical * Scale;
        }

        public static Rectangle Rect(float x, float y, float w, float h)
        {
            return new Rectangle(D(x), D(y), Math.Max(1, D(w)), Math.Max(1, D(h)));
        }

        public static Font Font(float pixelSize, FontStyle style)
        {
            string key = pixelSize.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            Font font;
            if (FontCache.TryGetValue(key, out font)) return font;
            FontFamily family;
            try { family = new FontFamily("Microsoft YaHei UI"); }
            catch { family = new FontFamily("Microsoft YaHei"); }
            font = new Font(family, pixelSize, style, GraphicsUnit.Pixel);
            FontCache[key] = font;
            return font;
        }

        public static Font Font(float pixelSize)
        {
            return Font(pixelSize, FontStyle.Regular);
        }

        public static Color Alpha(Color color, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color.R, color.G, color.B);
        }

        public static void Configure(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        public static GraphicsPath RoundPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                path.CloseFigure();
                return path;
            }
            RectangleF arc = new RectangleF(rect.X, rect.Y, d, d);
            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = rect.X;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (GraphicsPath path = RoundPath(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void FillRound(Graphics g, RectangleF rect, float radius, Brush brush)
        {
            using (GraphicsPath path = RoundPath(rect, radius)) { g.FillPath(brush, path); }
        }

        public static void DrawRound(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            using (GraphicsPath path = RoundPath(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.Alignment = PenAlignment.Inset;
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, path);
            }
        }

        public static void Shadow(Graphics g, RectangleF rect, float radius, float depth)
        {
            FillRound(g, new RectangleF(rect.X, rect.Y + depth, rect.Width, rect.Height), radius, Color.FromArgb(9, 16, 24, 40));
            FillRound(g, new RectangleF(rect.X - 1f, rect.Y + depth * 0.5f, rect.Width + 2f, rect.Height + 1f), radius + 1f, Color.FromArgb(5, 16, 24, 40));
        }

        public static SizeF Measure(Graphics g, string text, Font font)
        {
            if (text == null) text = "";
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags |= StringFormatFlags.NoWrap;
                return g.MeasureString(text, font, 10000, format);
            }
        }

        public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect, StringAlignment horizontal, StringAlignment vertical, bool ellipsis)
        {
            if (text == null) text = "";
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (SolidBrush brush = new SolidBrush(color))
            {
                format.Alignment = horizontal;
                format.LineAlignment = vertical;
                format.FormatFlags |= StringFormatFlags.NoWrap;
                if (ellipsis)
                {
                    format.Trimming = StringTrimming.EllipsisCharacter;
                    format.FormatFlags &= ~StringFormatFlags.NoClip;
                }
                g.DrawString(text, font, brush, rect, format);
            }
        }

        public static void TextLeft(Graphics g, string text, Font font, Color color, float x, float y, float width, float height, bool ellipsis)
        {
            Text(g, text, font, color, new RectangleF(x, y, width, height), StringAlignment.Near, StringAlignment.Center, ellipsis);
        }

        public static void TextCenter(Graphics g, string text, Font font, Color color, RectangleF rect, bool ellipsis)
        {
            Text(g, text, font, color, rect, StringAlignment.Center, StringAlignment.Center, ellipsis);
        }

        public static void DrawSpinner(Graphics g, float cx, float cy, float radius, float thickness, float angle, Color color)
        {
            using (Pen pen = new Pen(color, thickness))
            using (Pen faint = new Pen(Alpha(color, 50), thickness))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                RectangleF box = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);
                g.DrawEllipse(faint, box);
                g.DrawArc(pen, box, angle, 105f);
            }
        }

        public static Color Soften(Color color, float amount)
        {
            return Color.FromArgb(
                (int)Math.Round(color.R + (255 - color.R) * amount),
                (int)Math.Round(color.G + (255 - color.G) * amount),
                (int)Math.Round(color.B + (255 - color.B) * amount));
        }
    }

    public static class Icons
    {
        private static Pen MakePen(Color color, float width)
        {
            Pen pen = new Pen(color, width);
            pen.StartCap = LineCap.Round;
            pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            return pen;
        }

        public static void Draw(Graphics g, IconKind kind, RectangleF box, Color color, float stroke)
        {
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(box.X, box.Y);
                g.ScaleTransform(box.Width / 24f, box.Height / 24f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = MakePen(color, stroke))
                using (SolidBrush brush = new SolidBrush(color))
                {
                    switch (kind)
                    {
                        case IconKind.Search:
                            g.DrawEllipse(pen, 3.5f, 3.5f, 12.2f, 12.2f);
                            g.DrawLine(pen, 14.4f, 14.4f, 20.5f, 20.5f);
                            break;
                        case IconKind.GitHub:
                            using (SolidBrush badge = new SolidBrush(color))
                            using (SolidBrush white = new SolidBrush(Color.White))
                            using (SolidBrush cutout = new SolidBrush(color))
                            using (GraphicsPath body = Ui.RoundPath(new RectangleF(8.7f, 13.1f, 6.6f, 5.3f), 2.7f))
                            using (Pen tail = MakePen(Color.White, 1.65f))
                            {
                                g.FillEllipse(badge, 1f, 1f, 22f, 22f);
                                g.FillPolygon(white, new[] { new PointF(8.4f, 10.4f), new PointF(8.1f, 6.2f), new PointF(11.2f, 8.1f) });
                                g.FillPolygon(white, new[] { new PointF(15.6f, 10.4f), new PointF(15.9f, 6.2f), new PointF(12.8f, 8.1f) });
                                g.FillEllipse(white, 8.1f, 7.8f, 7.8f, 6.9f);
                                g.FillPath(white, body);
                                g.DrawBezier(tail, new PointF(14.5f, 15.2f), new PointF(16.3f, 16.4f), new PointF(17.8f, 15.1f), new PointF(17.2f, 13.2f));
                                g.FillEllipse(cutout, 10.35f, 10.55f, 1.15f, 1.35f);
                                g.FillEllipse(cutout, 12.95f, 10.55f, 1.15f, 1.35f);
                            }
                            break;
                        case IconKind.Refresh:
                        case IconKind.Restart:
                            g.DrawArc(pen, 3.7f, 3.8f, 16.6f, 16.6f, -48f, 282f);
                            g.DrawLines(pen, new[] { new PointF(7.1f, 5.7f), new PointF(7.9f, 1.3f), new PointF(11.9f, 4.2f) });
                            break;
                        case IconKind.Play:
                            using (GraphicsPath path = new GraphicsPath())
                            {
                                path.AddPolygon(new[] { new PointF(8f, 5.4f), new PointF(18.8f, 12f), new PointF(8f, 18.6f) });
                                path.CloseFigure();
                                g.FillPath(brush, path);
                                g.DrawPath(pen, path);
                            }
                            break;
                        case IconKind.PlayCircle:
                            g.DrawEllipse(pen, 3f, 3f, 18f, 18f);
                            using (GraphicsPath path = new GraphicsPath())
                            {
                                path.AddPolygon(new[] { new PointF(9.8f, 8f), new PointF(16.2f, 12f), new PointF(9.8f, 16f) });
                                path.CloseFigure();
                                g.FillPath(brush, path);
                            }
                            break;
                        case IconKind.Stop:
                            Ui.FillRound(g, new RectangleF(5.5f, 5.5f, 13f, 13f), 2.7f, color);
                            break;
                        case IconKind.Server:
                            g.DrawRoundRect(pen, 3f, 4f, 18f, 6.8f, 2.1f);
                            g.DrawRoundRect(pen, 3f, 13.2f, 18f, 6.8f, 2.1f);
                            g.FillEllipse(brush, 6.3f, 6.35f, 2.1f, 2.1f);
                            g.FillEllipse(brush, 6.3f, 15.55f, 2.1f, 2.1f);
                            g.DrawLine(pen, 11.1f, 7.4f, 17.1f, 7.4f);
                            g.DrawLine(pen, 11.1f, 16.6f, 17.1f, 16.6f);
                            break;
                        case IconKind.Box:
                            using (GraphicsPath path = new GraphicsPath())
                            {
                                path.AddLines(new[] { new PointF(3.8f, 8.2f), new PointF(12f, 3.8f), new PointF(20.2f, 8.2f), new PointF(20.2f, 19f), new PointF(3.8f, 19f) });
                                path.CloseFigure();
                                g.DrawPath(pen, path);
                                g.DrawLines(pen, new[] { new PointF(3.8f, 8.2f), new PointF(12f, 12.4f), new PointF(20.2f, 8.2f) });
                                g.DrawLine(pen, 12f, 12.4f, 12f, 19f);
                            }
                            break;
                        case IconKind.Pulse:
                            g.DrawLines(pen, new[] { new PointF(1.8f, 12.5f), new PointF(6f, 12.5f), new PointF(8.6f, 6.3f), new PointF(12.1f, 18f), new PointF(15f, 12.5f), new PointF(22.2f, 12.5f) });
                            break;
                        case IconKind.Grid:
                            g.DrawRoundRect(pen, 4f, 4f, 6.4f, 6.4f, 1.6f);
                            g.DrawRoundRect(pen, 13.6f, 4f, 6.4f, 6.4f, 1.6f);
                            g.DrawRoundRect(pen, 4f, 13.6f, 6.4f, 6.4f, 1.6f);
                            g.DrawRoundRect(pen, 13.6f, 13.6f, 6.4f, 6.4f, 1.6f);
                            break;
                        case IconKind.Bolt:
                            using (GraphicsPath path = new GraphicsPath())
                            {
                                PointF[] pts = { new PointF(13.4f, 2.4f), new PointF(4.7f, 13.8f), new PointF(11f, 13.8f), new PointF(10.2f, 21.6f), new PointF(19.3f, 9.7f), new PointF(13f, 9.7f) };
                                path.AddPolygon(pts);
                                path.CloseFigure();
                                g.FillPath(brush, path);
                            }
                            break;
                        case IconKind.CircleMinus:
                            g.DrawEllipse(pen, 3.2f, 3.2f, 17.6f, 17.6f);
                            g.DrawLine(pen, 8f, 12f, 16f, 12f);
                            break;
                        case IconKind.Shield:
                            using (GraphicsPath path = new GraphicsPath())
                            {
                                path.AddLines(new[] { new PointF(12f, 2.8f), new PointF(19.8f, 5.8f), new PointF(19.2f, 12.8f), new PointF(16.8f, 17.2f), new PointF(12f, 21.2f), new PointF(7.2f, 17.2f), new PointF(4.8f, 12.8f), new PointF(4.2f, 5.8f) });
                                path.CloseFigure();
                                g.DrawPath(pen, path);
                                g.DrawLines(pen, new[] { new PointF(8.3f, 11.7f), new PointF(11f, 14.4f), new PointF(15.8f, 9.4f) });
                            }
                            break;
                        case IconKind.Lock:
                            Ui.FillRound(g, new RectangleF(5f, 10.2f, 14f, 10.6f), 2.4f, color);
                            g.DrawArc(pen, 8f, 3.2f, 8f, 13.5f, 180f, 180f);
                            g.DrawLine(pen, 8f, 9.8f, 8f, 11f);
                            g.DrawLine(pen, 16f, 9.8f, 16f, 11f);
                            using (SolidBrush hole = new SolidBrush(Palette.SidebarCard)) g.FillEllipse(hole, 11.1f, 13.8f, 1.8f, 1.8f);
                            break;
                        case IconKind.ChevronDown:
                            g.DrawLines(pen, new[] { new PointF(6.5f, 9.2f), new PointF(12f, 14.7f), new PointF(17.5f, 9.2f) });
                            break;
                        case IconKind.Sort:
                            g.DrawLine(pen, 3.5f, 6.5f, 15f, 6.5f);
                            g.DrawLine(pen, 3.5f, 12f, 12f, 12f);
                            g.DrawLine(pen, 3.5f, 17.5f, 9f, 17.5f);
                            g.DrawLine(pen, 18f, 5f, 18f, 18.5f);
                            g.DrawLines(pen, new[] { new PointF(15.2f, 15.8f), new PointF(18f, 18.6f), new PointF(20.8f, 15.8f) });
                            break;
                        case IconKind.Close:
                            g.DrawLine(pen, 6.3f, 6.3f, 17.7f, 17.7f);
                            g.DrawLine(pen, 17.7f, 6.3f, 6.3f, 17.7f);
                            break;
                        case IconKind.Minimize:
                            g.DrawLine(pen, 5.8f, 12f, 18.2f, 12f);
                            break;
                        case IconKind.Maximize:
                            g.DrawRoundRect(pen, 6f, 6f, 12f, 12f, 1.5f);
                            break;
                        case IconKind.Restore:
                            g.DrawRoundRect(pen, 5f, 8f, 11f, 11f, 1.5f);
                            g.DrawLines(pen, new[] { new PointF(8.3f, 5f), new PointF(19f, 5f), new PointF(19f, 15.7f) });
                            break;
                        case IconKind.Check:
                            g.DrawLines(pen, new[] { new PointF(5f, 12.5f), new PointF(10f, 17.3f), new PointF(19f, 7f) });
                            break;
                        case IconKind.CheckCircle:
                            g.DrawEllipse(pen, 2.6f, 2.6f, 18.8f, 18.8f);
                            g.DrawLines(pen, new[] { new PointF(7.4f, 12.2f), new PointF(10.8f, 15.5f), new PointF(16.9f, 8.8f) });
                            break;
                        case IconKind.Warning:
                            using (GraphicsPath path = new GraphicsPath())
                            {
                                path.AddLines(new[] { new PointF(12f, 3.1f), new PointF(21.4f, 19.4f), new PointF(2.6f, 19.4f) });
                                path.CloseFigure();
                                g.DrawPath(pen, path);
                                g.DrawLine(pen, 12f, 8.8f, 12f, 13.7f);
                                g.FillEllipse(brush, 11f, 16f, 2f, 2f);
                            }
                            break;
                        case IconKind.Error:
                            g.DrawEllipse(pen, 2.8f, 2.8f, 18.4f, 18.4f);
                            g.DrawLine(pen, 12f, 7.2f, 12f, 13f);
                            g.FillEllipse(brush, 11f, 15.8f, 2f, 2f);
                            break;
                        case IconKind.Info:
                            g.DrawEllipse(pen, 2.8f, 2.8f, 18.4f, 18.4f);
                            g.DrawLine(pen, 12f, 11f, 12f, 16.8f);
                            g.FillEllipse(brush, 11f, 6.8f, 2f, 2f);
                            break;
                        case IconKind.Clock:
                            g.DrawEllipse(pen, 3f, 3f, 18f, 18f);
                            g.DrawLines(pen, new[] { new PointF(12f, 7f), new PointF(12f, 12.2f), new PointF(15.6f, 14.4f) });
                            break;
                        case IconKind.Trash:
                            g.DrawLine(pen, 4.5f, 7f, 19.5f, 7f);
                            g.DrawLines(pen, new[] { new PointF(9f, 7f), new PointF(9.6f, 4f), new PointF(14.4f, 4f), new PointF(15f, 7f) });
                            g.DrawRoundRect(pen, 6.3f, 7f, 11.4f, 13f, 2f);
                            g.DrawLine(pen, 10f, 10.5f, 10f, 16f);
                            g.DrawLine(pen, 14f, 10.5f, 14f, 16f);
                            break;
                        case IconKind.ArrowRight:
                            g.DrawLine(pen, 4.5f, 12f, 19.2f, 12f);
                            g.DrawLines(pen, new[] { new PointF(13.6f, 6.4f), new PointF(19.2f, 12f), new PointF(13.6f, 17.6f) });
                            break;
                        case IconKind.Dot:
                            g.FillEllipse(brush, 8f, 8f, 8f, 8f);
                            break;
                        case IconKind.Sliders:
                            g.DrawLine(pen, 4f, 7f, 20f, 7f);
                            g.DrawLine(pen, 4f, 17f, 20f, 17f);
                            g.FillEllipse(brush, 8.2f, 4.5f, 5f, 5f);
                            g.FillEllipse(brush, 12.8f, 14.5f, 5f, 5f);
                            break;
                    }
                }
            }
            finally { g.Restore(state); }
        }
    }

    internal static class GraphicsExtensions
    {
        public static void DrawRoundRect(this Graphics g, Pen pen, float x, float y, float width, float height, float radius)
        {
            using (GraphicsPath path = Ui.RoundPath(new RectangleF(x, y, width, height), radius))
            {
                g.DrawPath(pen, path);
            }
        }
    }
}
