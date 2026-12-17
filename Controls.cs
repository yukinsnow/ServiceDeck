using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ServiceDeck
{
    public enum ButtonStyle
    {
        Primary,
        Secondary,
        DangerOutline,
        DangerSolid,
        SoftGreen,
        Ghost
    }

    public sealed class PillButton : Control
    {
        private bool _hover;
        private bool _pressed;
        private IconKind? _icon;

        public ButtonStyle Style { get; set; }
        public Color SurfaceColor { get; set; }
        public IconKind? Icon { get { return _icon; } set { _icon = value; Invalidate(); } }

        public PillButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Style = ButtonStyle.Secondary;
            SurfaceColor = Palette.Background;
            BackColor = SurfaceColor;
            ForeColor = Palette.Ink;
            Font = Ui.Font(13.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(Ui.D(104), Ui.D(42));
            SetStyle(ControlStyles.StandardDoubleClick, false);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                Focus();
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) OnClick(EventArgs.Empty);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(SurfaceColor);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = Width / Ui.Scale;
                float h = Height / Ui.Scale;
                RectangleF body = new RectangleF(1.6f, 1.6f, w - 3.2f, h - 3.2f);
                Color fill = Color.White, border = Palette.Border, fore = Palette.InkSoft, focus = Palette.Primary;
                float borderWidth = 1f;
                switch (Style)
                {
                    case ButtonStyle.Primary:
                        fill = _pressed ? Palette.PrimaryDark : (_hover ? Palette.PrimaryHover : Palette.Primary);
                        border = fill; fore = Color.White; focus = Palette.PrimaryDark; break;
                    case ButtonStyle.Secondary:
                        fill = _pressed ? Color.FromArgb(238, 242, 247) : (_hover ? Color.FromArgb(248, 250, 252) : Color.White);
                        border = _hover ? Color.FromArgb(190, 200, 216) : Color.FromArgb(213, 219, 230); fore = Palette.InkSoft; break;
                    case ButtonStyle.DangerOutline:
                        fill = _pressed ? Color.FromArgb(254, 228, 226) : (_hover ? Palette.RedSoft : Color.White);
                        border = _hover ? Color.FromArgb(253, 162, 155) : Palette.RedBorder; fore = Color.FromArgb(180, 35, 24); break;
                    case ButtonStyle.DangerSolid:
                        fill = _pressed ? Color.FromArgb(145, 32, 24) : (_hover ? Palette.RedHover : Palette.Red);
                        border = fill; fore = Color.White; focus = Color.FromArgb(145, 32, 24); break;
                    case ButtonStyle.SoftGreen:
                        fill = _pressed ? Color.FromArgb(166, 244, 197) : (_hover ? Color.FromArgb(209, 250, 223) : Palette.GreenSoft);
                        border = Color.FromArgb(166, 244, 197); fore = Color.FromArgb(6, 118, 71); break;
                    case ButtonStyle.Ghost:
                        fill = _pressed ? Color.FromArgb(238, 242, 247) : (_hover ? Color.FromArgb(246, 248, 251) : SurfaceColor);
                        border = fill; fore = Palette.InkSoft; break;
                }
                if (!Enabled)
                {
                    fill = Color.FromArgb(233, 237, 244); border = fill; fore = Color.FromArgb(152, 162, 179); _hover = false;
                }
                Ui.FillRound(g, body, 11f, fill);
                if (border != fill) Ui.DrawRound(g, body, 11f, border, borderWidth);
                if (Focused && Enabled)
                {
                    Ui.DrawRound(g, new RectangleF(0.6f, 0.6f, w - 1.2f, h - 1.2f), 12f, Ui.Alpha(focus, 120), 1.5f);
                }

                string label = Text ?? "";
                Font font = Ui.Font(13.5f, FontStyle.Bold);
                float iconSize = 16f;
                float gap = _icon.HasValue && label.Length > 0 ? 6f : 0f;
                float textWidth = label.Length > 0 ? Ui.Measure(g, label, font).Width : 0f;
                float contentWidth = (_icon.HasValue ? iconSize : 0f) + gap + textWidth;
                float x = (w - contentWidth) / 2f;
                if (_icon.HasValue)
                {
                    Icons.Draw(g, _icon.Value, new RectangleF(x, (h - iconSize) / 2f, iconSize, iconSize), fore, 2f);
                    x += iconSize + gap;
                }
                if (label.Length > 0)
                {
                    Ui.Text(g, label, font, fore, new RectangleF(x - 1f, 0, textWidth + 10f, h), StringAlignment.Near, StringAlignment.Center, false);
                }
            }
            finally { g.Restore(state); }
        }
    }

    public sealed class ToastControl : Control
    {
        private string _message = "";
        private bool _error;

        public ToastControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(17, 28, 46);
            Visible = false;
            TabStop = false;
        }

        public string Message { get { return _message; } }
        public bool IsError { get { return _error; } }
        public int PreferredWidth { get; private set; }

        public void SetMessage(string message, bool error)
        {
            _message = message ?? "";
            _error = error;
            BackColor = error ? Color.FromArgb(122, 39, 26) : Color.FromArgb(17, 28, 46);
            using (Graphics g = CreateGraphics())
            {
                SizeF measured = Ui.Measure(g, _message, Ui.Font(13.5f, FontStyle.Bold));
                PreferredWidth = Ui.D(Math.Max(210f, measured.Width + 74f));
            }
            UpdateRegion();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 1 || Height <= 1) return;
            using (GraphicsPath path = Ui.RoundPath(new RectangleF(0, 0, Width, Height), Height / 2f + 1f))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (Width <= 1 || Height <= 1) return;
            float w = Width / Ui.Scale;
            float h = Height / Ui.Scale;
            if (w <= 0.5f || h <= 0.5f) return;
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                using (LinearGradientBrush brush = new LinearGradientBrush(new RectangleF(0, 0, w, h), BackColor, _error ? Color.FromArgb(146, 48, 31) : Color.FromArgb(29, 45, 74), 0f))
                {
                    Ui.FillRound(g, new RectangleF(0, 0, w, h), h / 2f, brush);
                }
                Color iconColor = _error ? Color.FromArgb(254, 205, 202) : Color.FromArgb(110, 231, 183);
                Icons.Draw(g, _error ? IconKind.Error : IconKind.CheckCircle, new RectangleF(16f, (h - 19f) / 2f, 19f, 19f), iconColor, 1.9f);
                Ui.TextLeft(g, _message, Ui.Font(13.5f, FontStyle.Bold), Color.White, 44f, 0, w - 58f, h, true);
            }
            finally { g.Restore(state); }
        }
    }

    public sealed class WindowButtons : Control
    {
        private int _hover = -1;

        public event EventHandler MinimizeRequested;
        public event EventHandler MaximizeRequested;
        public event EventHandler CloseRequested;
        public bool IsMaximized { get; set; }
        public Color SurfaceColor { get; set; }

        public WindowButtons()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SurfaceColor = Palette.Background;
            BackColor = SurfaceColor;
            TabStop = false;
        }

        private int HitTest(int x)
        {
            float logicalX = x / Ui.Scale;
            float each = (Width / Ui.Scale) / 3f;
            if (logicalX < 0 || logicalX >= each * 3f) return -1;
            return Math.Min(2, (int)(logicalX / each));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int next = HitTest(e.X);
            if (next != _hover)
            {
                _hover = next;
                Cursor = next >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int hit = HitTest(e.X);
            if (hit == 0) { if (MinimizeRequested != null) MinimizeRequested(this, EventArgs.Empty); }
            else if (hit == 1) { if (MaximizeRequested != null) MaximizeRequested(this, EventArgs.Empty); }
            else if (hit == 2) { if (CloseRequested != null) CloseRequested(this, EventArgs.Empty); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(SurfaceColor);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = Width / Ui.Scale;
                float h = Height / Ui.Scale;
                float each = w / 3f;
                for (int i = 0; i < 3; i++)
                {
                    RectangleF hit = new RectangleF(i * each + 2f, 2f, each - 4f, h - 4f);
                    if (_hover == i)
                    {
                        Color hoverColor = i == 2 ? Color.FromArgb(229, 72, 77) : Color.FromArgb(231, 235, 243);
                        Ui.FillRound(g, hit, 8f, hoverColor);
                    }
                    Color iconColor = (_hover == i && i == 2) ? Color.White : (_hover == i ? Palette.Ink : Palette.Muted);
                    float size = 14f;
                    IconKind kind = i == 0 ? IconKind.Minimize : (i == 1 ? (IsMaximized ? IconKind.Restore : IconKind.Maximize) : IconKind.Close);
                    Icons.Draw(g, kind, new RectangleF(i * each + (each - size) / 2f, (h - size) / 2f, size, size), iconColor, 1.65f);
                }
            }
            finally { g.Restore(state); }
        }
    }

    public sealed class WindowDragStrip : Control
    {
        private readonly Action _drag;
        private readonly Action _toggleMaximize;

        public WindowDragStrip(Action drag, Action toggleMaximize)
        {
            _drag = drag;
            _toggleMaximize = toggleMaximize;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Background;
            TabStop = false;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && _drag != null) _drag();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && _toggleMaximize != null) _toggleMaximize();
        }
    }

    public sealed class GitHubLink : Control
    {
        private bool _hover;
        private bool _pressed;

        public Color SurfaceColor { get; set; }
        public string HandleText { get; private set; }
        public string AddressText { get; private set; }
        public string ProjectUrl { get; private set; }

        public GitHubLink()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SurfaceColor = Palette.Background;
            BackColor = SurfaceColor;
            Cursor = Cursors.Hand;
            TabStop = true;
            HandleText = "@Yukinsnow";
            AddressText = "github.com/yukinsnow/ServiceDeck";
            ProjectUrl = "https://github.com/yukinsnow/ServiceDeck";
            AccessibleName = "GitHub @Yukinsnow";
            AccessibleDescription = "在浏览器中打开项目地址 " + ProjectUrl;
            Size = new Size(Ui.D(416), Ui.D(32));
        }

        private void OpenRepository()
        {
            try
            {
                Process.Start(new ProcessStartInfo(ProjectUrl) { UseShellExecute = true });
            }
            catch { }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Enabled) { _pressed = true; Focus(); Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) OnClick(EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            OpenRepository();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(SurfaceColor);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = Width / Ui.Scale, h = Height / Ui.Scale;
                RectangleF body = new RectangleF(1f, 1f, w - 2f, h - 2f);
                Color fill = _pressed ? Color.FromArgb(238, 242, 255) : (_hover ? Color.FromArgb(248, 250, 255) : Color.White);
                Color border = _hover ? Color.FromArgb(165, 180, 252) : Color.FromArgb(224, 230, 240);
                Ui.Shadow(g, body, h / 2f - 1f, 1.5f);
                Ui.FillRound(g, body, h / 2f - 1f, fill);
                Ui.DrawRound(g, body, h / 2f - 1f, border, 1f);
                if (Focused) Ui.DrawRound(g, new RectangleF(0.2f, 0.2f, w - 0.4f, h - 0.4f), h / 2f, Ui.Alpha(Palette.Primary, 130), 1.4f);

                float iconSize = 19f;
                Icons.Draw(g, IconKind.GitHub, new RectangleF(11f, (h - iconSize) / 2f, iconSize, iconSize), Color.FromArgb(24, 24, 27), 1.8f);
                Font handleFont = Ui.Font(12.2f, FontStyle.Bold);
                string handle = "GitHub " + HandleText;
                float handleWidth = Ui.Measure(g, handle, handleFont).Width;
                Ui.TextLeft(g, handle, handleFont, Palette.Ink, 36f, 0f, handleWidth + 8f, h, false);

                float dividerX = 36f + handleWidth + 8f;
                using (Pen divider = new Pen(Color.FromArgb(210, 217, 230), 1f))
                {
                    g.DrawLine(divider, dividerX, h / 2f - 6f, dividerX, h / 2f + 6f);
                }
                float addressX = dividerX + 10f;
                float addressWidth = w - addressX - 27f;
                Ui.TextLeft(g, AddressText, Ui.Font(11.2f), _hover ? Palette.Primary : Palette.Muted, addressX, 0f, addressWidth, h, true);
                Icons.Draw(g, IconKind.ArrowRight, new RectangleF(w - 23f, (h - 13f) / 2f, 13f, 13f), _hover ? Palette.Primary : Palette.Subtle, 1.8f);
            }
            finally { g.Restore(state); }
        }
    }

    public sealed class SearchBox : Control
    {
        private readonly TextBox _input;
        private bool _hover;
        private bool _clearHover;
        private bool _focused;

        public event EventHandler QueryChanged;

        public string Query
        {
            get { return _input.Text; }
            set
            {
                string next = value ?? "";
                if (_input.Text != next) _input.Text = next;
            }
        }

        public bool InputFocused { get { return _input.Focused; } }

        public SearchBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Margin = Padding.Empty;
            _input = new TextBox();
            _input.BorderStyle = BorderStyle.None;
            _input.BackColor = Color.White;
            _input.ForeColor = Palette.Ink;
            _input.Font = Ui.Font(14.5f);
            _input.AutoSize = false;
            _input.TabStop = true;
            _input.ShortcutsEnabled = true;
            _input.TextChanged += delegate
            {
                Invalidate();
                if (QueryChanged != null) QueryChanged(this, EventArgs.Empty);
            };
            _input.Enter += delegate { _focused = true; Invalidate(); };
            _input.Leave += delegate { _focused = false; Invalidate(); };
            _input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape && _input.Text.Length > 0)
                {
                    _input.Clear();
                    e.SuppressKeyPress = true;
                }
            };
            Controls.Add(_input);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Native cue banner keeps its placeholder crisp and supports Chinese IME input.
            NativeMethods.SendMessageText(_input.Handle, 0x1501, new IntPtr(1), "搜索服务名称、显示名称或描述…");
        }

        public void FocusInput()
        {
            _input.Focus();
            _input.SelectAll();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (_input == null) return;
            float logicalW = Width / Ui.Scale;
            float logicalH = Height / Ui.Scale;
            float textX = 43f;
            float textTop = (logicalH - 24f) / 2f;
            float textW = Math.Max(20f, logicalW - textX - 44f);
            _input.Bounds = Ui.Rect(textX, textTop - 1f, textW, 25f);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _clearHover = false; Invalidate(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool overClear = HasClearButton() && e.X >= Ui.D(Width / Ui.Scale - 38f);
            if (overClear != _clearHover) { _clearHover = overClear; Cursor = overClear ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_clearHover && HasClearButton())
            {
                _input.Clear();
                _input.Focus();
            }
            else FocusInput();
        }

        private bool HasClearButton() { return _input != null && _input.Text.Length > 0; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Palette.Background);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = Width / Ui.Scale;
                float h = Height / Ui.Scale;
                RectangleF body = new RectangleF(1f, 1f, w - 2f, h - 2f);
                Ui.FillRound(g, body, 12f, Color.White);
                Color borderColor = _focused ? Palette.Primary : (_hover ? Color.FromArgb(190, 200, 222) : Color.FromArgb(220, 226, 236));
                Ui.DrawRound(g, body, 12f, borderColor, _focused ? 1.6f : 1f);
                if (_focused) Ui.DrawRound(g, new RectangleF(2.8f, 2.8f, w - 5.6f, h - 5.6f), 10f, Ui.Alpha(Palette.Primary, 38), 1.2f);
                Icons.Draw(g, IconKind.Search, new RectangleF(15f, (h - 18f) / 2f, 18f, 18f), _focused ? Palette.Primary : Palette.Subtle, 1.9f);
                if (HasClearButton())
                {
                    RectangleF cb = new RectangleF(w - 35f, (h - 25f) / 2f, 25f, 25f);
                    if (_clearHover) Ui.FillRound(g, cb, 8f, Color.FromArgb(238, 242, 247));
                    Icons.Draw(g, IconKind.Close, new RectangleF(cb.X + 6f, cb.Y + 6f, 13f, 13f), _clearHover ? Palette.InkSoft : Palette.Subtle, 1.8f);
                }
            }
            finally { g.Restore(state); }
        }
    }
}
