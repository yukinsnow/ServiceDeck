using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace ServiceDeck
{
    public sealed class SidebarPanel : Control
    {
        private sealed class NavEntry
        {
            public string Key;
            public string Label;
            public IconKind Icon;
            public int Count;
        }

        private readonly List<NavEntry> _items = new List<NavEntry>();
        private readonly bool _previewMode;
        private readonly bool _admin;
        private string _selectedKey = "running";
        private string _hoverKey;
        private bool _hoverElevate;

        public event Action<string> ViewRequested;
        public event EventHandler ElevateRequested;

        public string SelectedKey
        {
            get { return _selectedKey; }
            set { if (_selectedKey != value) { _selectedKey = value; Invalidate(); } }
        }

        public SidebarPanel(bool previewMode, bool admin)
        {
            _previewMode = previewMode;
            _admin = admin;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.SidebarTop;
            TabStop = false;
            _items.Add(new NavEntry { Key = "running", Label = "正在运行", Icon = IconKind.Pulse });
            _items.Add(new NavEntry { Key = "all", Label = "全部服务", Icon = IconKind.Grid });
            _items.Add(new NavEntry { Key = "auto", Label = "自动启动", Icon = IconKind.Bolt });
            _items.Add(new NavEntry { Key = "manual", Label = "手动启动", Icon = IconKind.PlayCircle });
            _items.Add(new NavEntry { Key = "stopped", Label = "已停止", Icon = IconKind.CircleMinus });
            _items.Add(new NavEntry { Key = "disabled", Label = "已禁用", Icon = IconKind.Lock });
            _items.Add(new NavEntry { Key = "system", Label = "系统服务", Icon = IconKind.Shield });
            _items.Add(new NavEntry { Key = "user", Label = "用户安装", Icon = IconKind.Box });
            _items.Add(new NavEntry { Key = "unknown", Label = "待确认", Icon = IconKind.Info });
        }

        public void SetCounts(Dictionary<string, int> counts)
        {
            foreach (NavEntry item in _items)
            {
                int count;
                item.Count = counts != null && counts.TryGetValue(item.Key, out count) ? count : 0;
            }
            Invalidate();
        }

        private const float NavTop = 116f;
        private const float NavHeight = 34f;
        private const float NavGap = 3f;
        private const float SectionGap = 20f;
        private const int SourceStartIndex = 6;

        private static float NavY(int index)
        {
            return NavTop + index * (NavHeight + NavGap) + (index >= SourceStartIndex ? SectionGap : 0f);
        }

        private int ItemAt(float logicalY)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                float top = NavY(i);
                if (logicalY >= top && logicalY <= top + NavHeight) return i;
            }
            return -1;
        }

        private bool ElevateContains(float x, float y)
        {
            if (_admin || _previewMode) return false;
            float w = Width / Ui.Scale;
            float h = Height / Ui.Scale;
            return x >= 28f && x <= w - 28f && y >= h - 99f && y <= h - 59f;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            float x = e.X / Ui.Scale, y = e.Y / Ui.Scale;
            int index = ItemAt(y);
            string key = index >= 0 ? _items[index].Key : null;
            bool elevate = ElevateContains(x, y);
            if (key != _hoverKey || elevate != _hoverElevate)
            {
                _hoverKey = key;
                _hoverElevate = elevate;
                Cursor = (key != null || elevate) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverKey = null;
            _hoverElevate = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            float y = e.Y / Ui.Scale;
            if (y < 84f)
            {
                MainForm form = FindForm() as MainForm;
                if (form != null) form.BeginWindowDrag();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && e.Y / Ui.Scale < 84f)
            {
                MainForm form = FindForm() as MainForm;
                if (form != null) form.ToggleMaximize();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            float x = e.X / Ui.Scale, y = e.Y / Ui.Scale;
            int index = ItemAt(y);
            if (index >= 0)
            {
                _selectedKey = _items[index].Key;
                Invalidate();
                if (ViewRequested != null) ViewRequested(_selectedKey);
                return;
            }
            if (ElevateContains(x, y) && ElevateRequested != null) ElevateRequested(this, EventArgs.Empty);
        }

        private void DrawNav(Graphics g, float w, int index, string key, string label, IconKind icon, int count)
        {
            float y = NavY(index);
            RectangleF rect = new RectangleF(14f, y, w - 28f, NavHeight);
            bool selected = key == _selectedKey;
            bool hover = key == _hoverKey;
            if (selected)
            {
                using (LinearGradientBrush gradient = new LinearGradientBrush(new RectangleF(rect.X, rect.Y, rect.Width + 1f, rect.Height + 1f), Palette.Primary, Color.FromArgb(59, 130, 246), 0f))
                {
                    Ui.FillRound(g, rect, 10f, gradient);
                }
                Ui.FillRound(g, new RectangleF(rect.X + 1f, rect.Y + 1f, rect.Width - 2f, rect.Height / 2f), 9f, Color.FromArgb(18, 255, 255, 255));
            }
            else if (hover)
            {
                Ui.FillRound(g, rect, 10f, Color.FromArgb(22, 40, 68));
            }
            Color iconColor = selected ? Color.White : (hover ? Color.FromArgb(196, 211, 238) : Color.FromArgb(137, 158, 195));
            Color textColor = selected ? Color.White : (hover ? Color.White : Palette.SidebarText);
            Icons.Draw(g, icon, new RectangleF(rect.X + 15f, rect.Y + (NavHeight - 17f) / 2f, 17f, 17f), iconColor, 1.8f);
            Ui.TextLeft(g, label, Ui.Font(13.2f, selected ? FontStyle.Bold : FontStyle.Regular), textColor, rect.X + 43f, rect.Y, rect.Width - 92f, NavHeight, false);

            string countText = count.ToString();
            Font countFont = Ui.Font(11f, FontStyle.Bold);
            float tw = Ui.Measure(g, countText, countFont).Width;
            float pw = Math.Max(27f, tw + 15f);
            RectangleF pill = new RectangleF(rect.Right - 11f - pw, rect.Y + (NavHeight - 20f) / 2f, pw, 20f);
            Ui.FillRound(g, pill, 10f, selected ? Color.FromArgb(52, 255, 255, 255) : Color.FromArgb(20, 36, 62));
            Ui.TextCenter(g, countText, countFont, selected ? Color.White : Color.FromArgb(144, 164, 198), pill, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Palette.SidebarTop);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = Width / Ui.Scale, h = Height / Ui.Scale;
                using (LinearGradientBrush bg = new LinearGradientBrush(new RectangleF(0, 0, w, h), Palette.SidebarTop, Palette.SidebarBottom, 90f))
                {
                    g.FillRectangle(bg, 0, 0, w, h);
                }
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(17, 99, 102, 241)))
                {
                    g.FillEllipse(glow, w - 150f, -170f, 310f, 310f);
                }
                using (SolidBrush glow2 = new SolidBrush(Color.FromArgb(10, 34, 211, 238)))
                {
                    g.FillEllipse(glow2, -180f, h - 240f, 330f, 330f);
                }

                // Brand mark
                RectangleF logo = new RectangleF(23f, 21f, 42f, 42f);
                Ui.Shadow(g, logo, 13f, 3f);
                using (LinearGradientBrush brand = new LinearGradientBrush(new RectangleF(logo.X, logo.Y, logo.Width + 1f, logo.Height + 1f), Color.FromArgb(99, 102, 241), Color.FromArgb(14, 165, 233), 45f))
                {
                    Ui.FillRound(g, logo, 13f, brand);
                }
                Icons.Draw(g, IconKind.Server, new RectangleF(logo.X + 10f, logo.Y + 10f, 22f, 22f), Color.White, 2f);
                Ui.FillRound(g, new RectangleF(logo.Right - 7f, logo.Bottom - 7f, 8f, 8f), 4f, Color.FromArgb(52, 211, 153));
                Ui.TextLeft(g, "服务管家", Ui.Font(20.5f, FontStyle.Bold), Color.White, 75f, 20f, w - 88f, 29f, false);
                Ui.TextLeft(g, "SERVICE DECK  ·  1.2.0", Ui.Font(9.5f, FontStyle.Bold), Color.FromArgb(125, 148, 187), 76f, 48f, w - 88f, 16f, false);

                Ui.FillRound(g, new RectangleF(24f, 86f, w - 48f, 1f), 0.5f, Color.FromArgb(27, 46, 79));
                Ui.TextLeft(g, "状态与启动方式", Ui.Font(10.2f, FontStyle.Bold), Color.FromArgb(107, 131, 173), 28f, 94f, w - 42f, 18f, false);
                for (int i = 0; i < _items.Count; i++)
                {
                    NavEntry item = _items[i];
                    DrawNav(g, w, i, item.Key, item.Label, item.Icon, item.Count);
                }
                Ui.TextLeft(g, "按来源筛选", Ui.Font(10.2f, FontStyle.Bold), Color.FromArgb(107, 131, 173), 28f, NavY(SourceStartIndex) - 20f, w - 42f, 18f, false);

                // Privilege / preview status card
                float cardH = 122f;
                RectangleF card = new RectangleF(14f, h - 160f, w - 28f, cardH);
                Ui.FillRound(g, card, 15f, Palette.SidebarCard);
                Ui.DrawRound(g, card, 15f, Palette.SidebarBorder, 1f);
                Color accent = _previewMode ? Color.FromArgb(56, 189, 248) : (_admin ? Color.FromArgb(52, 211, 153) : Color.FromArgb(251, 191, 36));
                RectangleF badge = new RectangleF(card.X + 14f, card.Y + 11f, 32f, 32f);
                Ui.FillRound(g, badge, 10f, Ui.Alpha(accent, 28));
                Icons.Draw(g, _previewMode ? IconKind.PlayCircle : (_admin ? IconKind.Shield : IconKind.Lock), new RectangleF(badge.X + 7f, badge.Y + 7f, 18f, 18f), accent, 1.8f);
                string title = _previewMode ? "演示预览" : (_admin ? "管理员模式" : "标准用户");
                string sub = _previewMode ? "操作只影响示例数据" : (_admin ? "可停止与重启本机服务" : "当前仅可查看服务列表");
                Ui.TextLeft(g, title, Ui.Font(13.5f, FontStyle.Bold), Color.White, card.X + 56f, card.Y + 7f, card.Width - 66f, 22f, false);
                Ui.TextLeft(g, sub, Ui.Font(10.5f), Palette.SidebarMuted, card.X + 56f, card.Y + 27f, card.Width - 66f, 18f, false);
                Ui.FillRound(g, new RectangleF(card.X + 15f, card.Y + 52f, card.Width - 30f, 1f), 0.5f, Palette.SidebarBorder);

                if (!_admin && !_previewMode)
                {
                    RectangleF elevate = new RectangleF(card.X + 14f, card.Y + 63f, card.Width - 28f, 38f);
                    Color fill = _hoverElevate ? Color.FromArgb(99, 102, 241) : Palette.Primary;
                    Ui.FillRound(g, elevate, 10f, fill);
                    Icons.Draw(g, IconKind.Shield, new RectangleF(elevate.X + 23f, elevate.Y + 10f, 17f, 17f), Color.White, 1.8f);
                    Ui.Text(g, "获取管理员权限", Ui.Font(12.2f, FontStyle.Bold), Color.White, new RectangleF(elevate.X + 32f, elevate.Y, elevate.Width - 38f, elevate.Height), StringAlignment.Center, StringAlignment.Center, false);
                }
                else
                {
                    using (SolidBrush dot = new SolidBrush(accent)) { g.FillEllipse(dot, card.X + 19f, card.Y + 79f, 8f, 8f); }
                    string stateText = _previewMode ? "离线示例，不触碰系统服务" : "控制通道已就绪";
                    Ui.TextLeft(g, stateText, Ui.Font(11.5f, FontStyle.Bold), Color.FromArgb(187, 214, 236), card.X + 34f, card.Y + 72f, card.Width - 42f, 22f, false);
                }

                Ui.TextCenter(g, "GitHub @Yukinsnow  ·  v1.2.0", Ui.Font(10.2f, FontStyle.Bold), Color.FromArgb(111, 132, 167), new RectangleF(0, h - 29f, w, 22f), false);
            }
            finally { g.Restore(state); }
        }
    }

    public sealed class SummaryPanel : Control
    {
        private readonly string[] _keys = { "system", "user", "running", "stopped" };
        private readonly string[] _labels = { "系统服务", "用户安装", "运行中", "已停止" };
        private readonly IconKind[] _icons = { IconKind.Shield, IconKind.Box, IconKind.Pulse, IconKind.CircleMinus };
        private readonly Color[] _accents = { Palette.Primary, Palette.Blue, Palette.Green, Palette.Muted };
        private readonly Color[] _softs = { Palette.PrimarySoft, Color.FromArgb(239, 248, 255), Palette.GreenSoft, Color.FromArgb(242, 244, 247) };
        private int _system, _user, _running, _stopped;
        private string _selectedKey = "running";
        private int _hover = -1;

        public event Action<string> ViewRequested;

        public string SelectedKey
        {
            get { return _selectedKey; }
            set { if (_selectedKey != value) { _selectedKey = value; Invalidate(); } }
        }

        public SummaryPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Background;
            TabStop = false;
        }

        public void SetCounts(int system, int user, int running, int stopped)
        {
            _system = system; _user = user; _running = running; _stopped = stopped;
            Invalidate();
        }

        private int IndexAt(float logicalX)
        {
            float w = Width / Ui.Scale;
            float gap = 14f;
            float cardW = (w - gap * 3f) / 4f;
            if (logicalX < 0 || logicalX >= w) return -1;
            int index = (int)(logicalX / (cardW + gap));
            if (index < 0 || index > 3) return -1;
            if (logicalX > index * (cardW + gap) + cardW) return -1;
            return index;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int next = IndexAt(e.X / Ui.Scale);
            if (next != _hover) { _hover = next; Cursor = next >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int index = IndexAt(e.X / Ui.Scale);
            if (index >= 0 && ViewRequested != null) ViewRequested(_keys[index]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Palette.Background);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = Width / Ui.Scale, h = Height / Ui.Scale;
                float gap = 14f;
                float cardW = (w - gap * 3f) / 4f;
                float[] values = { _system, _user, _running, _stopped };
                for (int i = 0; i < 4; i++)
                {
                    RectangleF card = new RectangleF(i * (cardW + gap), 0f, cardW, h);
                    bool hover = _hover == i;
                    bool selected = _selectedKey == _keys[i];
                    Ui.Shadow(g, card, 15f, 2.5f);
                    Ui.FillRound(g, card, 15f, hover ? Palette.SurfaceHover : Color.White);
                    Color border = selected ? Ui.Alpha(Palette.Primary, 135) : (hover ? Color.FromArgb(195, 205, 231) : Palette.Border);
                    Ui.DrawRound(g, card, 15f, border, selected ? 1.35f : 1f);

                    RectangleF tile = new RectangleF(card.X + 16f, (h - 42f) / 2f, 42f, 42f);
                    Ui.FillRound(g, tile, 12f, _softs[i]);
                    Icons.Draw(g, _icons[i], new RectangleF(tile.X + 10f, tile.Y + 10f, 22f, 22f), _accents[i], 2f);
                    float tx = tile.Right + 13f;
                    Ui.TextLeft(g, _labels[i], Ui.Font(12.5f, FontStyle.Bold), Palette.Muted, tx, 16f, card.Right - tx - 8f, 21f, false);
                    Ui.TextLeft(g, values[i].ToString("N0"), Ui.Font(31f, FontStyle.Bold), Palette.Ink, tx - 1.5f, 33f, card.Right - tx - 6f, 44f, false);
                }
            }
            finally { g.Restore(state); }
        }
    }

    public sealed class ContentCanvas : Panel
    {
        public string Heading { get; private set; }
        public string Subheading { get; private set; }
        public string SyncText { get; private set; }
        public string HintText { get; private set; }
        public bool Syncing { get; set; }

        public ContentCanvas()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Background;
            Heading = "正在运行的服务";
            Subheading = "";
            SyncText = "准备同步";
            HintText = "F5 刷新  ·  Ctrl+F 搜索  ·  双击标题栏最大化";
        }

        public void SetHeader(string heading, string subheading)
        {
            Heading = heading ?? "";
            Subheading = subheading ?? "";
            Invalidate();
        }

        public void SetFooter(string syncText, string hintText)
        {
            SyncText = syncText ?? "";
            HintText = hintText ?? "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Palette.Background);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = Width / Ui.Scale, h = Height / Ui.Scale;

                Ui.TextLeft(g, Heading, Ui.Font(28f, FontStyle.Bold), Palette.Ink, 32f, 48f, w - 230f, 40f, true);
                Ui.TextLeft(g, Subheading, Ui.Font(13f), Palette.Muted, 33f, 89f, w - 220f, 23f, true);

                Ui.FillRound(g, new RectangleF(32f, h - 39f, w - 64f, 1f), 0.5f, Color.FromArgb(226, 231, 241));
                if (Syncing)
                {
                    Ui.DrawSpinner(g, 39f, h - 22f, 5f, 1.8f, 30f, Palette.Primary);
                }
                else
                {
                    using (SolidBrush dot = new SolidBrush(Palette.Green)) { g.FillEllipse(dot, 35f, h - 27f, 7f, 7f); }
                }
                Ui.TextLeft(g, SyncText, Ui.Font(11.5f), Palette.Muted, 49f, h - 34f, (w - 64f) * 0.56f, 23f, true);
                float hintW = Math.Min(420f, (w - 64f) * 0.42f);
                Ui.Text(g, HintText, Ui.Font(11.2f), Palette.Subtle, new RectangleF(w - 32f - hintW, h - 34f, hintW, 23f), StringAlignment.Far, StringAlignment.Center, false);
            }
            finally { g.Restore(state); }
        }
    }

    public sealed class ServiceListPanel : Control
    {
        private enum HoverAction { None, Primary, Secondary, Scrollbar, Clear }

        private const float RowHeight = 94f;
        private const float RowGap = 10f;
        private const float TopPad = 4f;
        private const float ActionHeight = 36f;
        private const int HoverTipDelayMs = 1600;
        private const int HoverTipDurationMs = 6500;

        private readonly List<ServiceInfo> _items = new List<ServiceInfo>();
        private readonly Timer _animTimer;
        private readonly Timer _tipTimer;
        private readonly ToolTip _tip;
        private float _scroll;
        private float _logicalW, _logicalH;
        private int _hoverRow = -1;
        private HoverAction _hoverAction = HoverAction.None;
        private bool _dragging;
        private float _dragStartY;
        private float _dragStartScroll;
        private int _tick;
        private bool _loading = true;
        private string _busyName;
        private ServiceAction? _busyAction;
        private string _emptyTitle = "没有找到匹配的服务";
        private string _emptySub = "换个关键词，或清除当前筛选条件后再试。";
        private bool _showEmptyAction;
        private RectangleF _clearRect;
        private bool _tipVisible;
        private bool _tipSuppressed;
        private int _tipPendingRow = -1;
        private string _tipPendingText;
        private Point _tipMousePoint;
        private bool _tooltipTestActive;
        private bool _syntheticInput;

        public event Action<ServiceInfo, ServiceAction> ActionRequested;
        public event EventHandler ClearRequested;
        public bool ReadOnlyMode { get; set; }
        internal int TooltipDelayMilliseconds { get { return HoverTipDelayMs; } }
        internal bool IsTooltipPending { get { return _tipTimer.Enabled; } }
        internal bool IsTooltipVisible { get { return _tipVisible; } }
        internal string TooltipDebugState
        {
            get
            {
                return "enabled=" + _tipTimer.Enabled + ", visible=" + _tipVisible + ", pendingRow=" + _tipPendingRow
                    + ", hoverRow=" + _hoverRow + ", action=" + _hoverAction + ", suppressed=" + _tipSuppressed
                    + ", loading=" + _loading + ", dragging=" + _dragging + ", testLock=" + _tooltipTestActive
                    + ", mouseButtons=" + Control.MouseButtons + ", point=" + _tipMousePoint + ", inside=" + ClientRectangle.Contains(_tipMousePoint)
                    + ", rowAtPoint=" + RowAt(_tipMousePoint.Y / Ui.Scale);
            }
        }

        public ServiceListPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Palette.Background;
            TabStop = true;
            _animTimer = new Timer();
            _animTimer.Interval = 70;
            _animTimer.Tick += delegate { _tick++; Invalidate(); };
            _tip = new ToolTip();
            _tip.InitialDelay = HoverTipDelayMs;
            _tip.ReshowDelay = 900;
            _tip.AutoPopDelay = HoverTipDurationMs;
            _tip.ShowAlways = false;
            _tipTimer = new Timer();
            _tipTimer.Interval = HoverTipDelayMs;
            _tipTimer.Tick += delegate { ShowHoverTip(); };
        }

        public void SetItems(List<ServiceInfo> items, bool preserveScroll)
        {
            HideHoverTip();
            _tipSuppressed = false;
            _items.Clear();
            if (items != null) _items.AddRange(items);
            if (!preserveScroll) _scroll = 0f;
            ClampScroll();
            UpdateAnimation();
            Invalidate();
        }

        public void SetLoading(bool loading)
        {
            HideHoverTip();
            _loading = loading;
            UpdateAnimation();
            Invalidate();
        }

        public void SetBusy(string serviceName, ServiceAction? action)
        {
            HideHoverTip();
            _busyName = serviceName;
            _busyAction = action;
            UpdateAnimation();
            Invalidate();
        }

        public void SetEmptyState(string title, string sub, bool showAction)
        {
            _emptyTitle = title ?? "";
            _emptySub = sub ?? "";
            _showEmptyAction = showAction;
            Invalidate();
        }

        public void ScrollToTop()
        {
            HideHoverTip();
            _tipSuppressed = true;
            _scroll = 0f;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) _animTimer.Dispose();
                if (_tipTimer != null) _tipTimer.Dispose();
                if (_tip != null) _tip.Dispose();
            }
            base.Dispose(disposing);
        }

        private void UpdateAnimation()
        {
            bool need = _loading || !string.IsNullOrEmpty(_busyName);
            if (_animTimer.Enabled != need) _animTimer.Enabled = need;
            if (!need) _tick = 0;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_tipTimer != null) HideHoverTip();
            _logicalW = Width / Ui.Scale;
            _logicalH = Height / Ui.Scale;
            ClampScroll();
        }

        private float RowWidth { get { return Math.Max(20f, _logicalW - 18f); } }

        private float ContentHeight
        {
            get { return _items.Count == 0 ? 0f : TopPad * 2f + _items.Count * RowHeight + (_items.Count - 1) * RowGap; }
        }

        private float MaxScroll { get { return Math.Max(0f, ContentHeight - _logicalH); } }

        private void ClampScroll()
        {
            if (_scroll < 0f) _scroll = 0f;
            if (_scroll > MaxScroll) _scroll = MaxScroll;
        }

        private RectangleF GetRowRect(int index)
        {
            return new RectangleF(0f, TopPad + index * (RowHeight + RowGap) - _scroll, RowWidth, RowHeight);
        }

        private void GetButtonRects(ServiceInfo item, RectangleF row, out RectangleF primary, out RectangleF secondary, out ServiceAction primaryAction, out ServiceAction secondaryAction)
        {
            primary = RectangleF.Empty;
            secondary = RectangleF.Empty;
            primaryAction = ServiceAction.Stop;
            secondaryAction = ServiceAction.Restart;
            float y = row.Y + (RowHeight - ActionHeight) / 2f;
            if (item.State == ServiceState.Running || item.State == ServiceState.Paused)
            {
                primary = new RectangleF(row.Right - 12f - 88f - 8f - 76f, y, 76f, ActionHeight);
                secondary = new RectangleF(row.Right - 12f - 88f, y, 88f, ActionHeight);
                primaryAction = ServiceAction.Stop;
                secondaryAction = ServiceAction.Restart;
            }
            else if (item.State == ServiceState.Stopped)
            {
                primary = new RectangleF(row.Right - 12f - 92f, y, 92f, ActionHeight);
                primaryAction = ServiceAction.Start;
                secondaryAction = ServiceAction.Restart;
                secondary = RectangleF.Empty;
            }
            else
            {
                primary = new RectangleF(row.Right - 12f - 112f, y, 112f, ActionHeight);
                primaryAction = ServiceAction.Restart;
                secondaryAction = ServiceAction.Restart;
            }
        }

        private int RowAt(float logicalY)
        {
            if (_items.Count == 0) return -1;
            float relative = logicalY - TopPad + _scroll;
            if (relative < 0) return -1;
            int index = (int)(relative / (RowHeight + RowGap));
            if (index < 0 || index >= _items.Count) return -1;
            float within = relative - index * (RowHeight + RowGap);
            return within <= RowHeight ? index : -1;
        }

        private RectangleF GetThumb(float logicalH)
        {
            float trackTop = 6f, trackHeight = Math.Max(20f, logicalH - 12f);
            float content = ContentHeight;
            float thumbHeight = Math.Max(38f, Math.Min(trackHeight, trackHeight * logicalH / Math.Max(content, 1f)));
            float travel = Math.Max(1f, trackHeight - thumbHeight);
            float y = trackTop + (MaxScroll <= 0f ? 0f : travel * (_scroll / MaxScroll));
            return new RectangleF(_logicalW - 7f, y, 6f, thumbHeight);
        }

        private void UpdateHover(Point clientPoint, bool fromMouseMove)
        {
            float x = clientPoint.X / Ui.Scale, y = clientPoint.Y / Ui.Scale;
            int newRow = -1;
            HoverAction newAction = HoverAction.None;
            ServiceInfo hovered = null;

            if (!_loading && _items.Count == 0 && _showEmptyAction && _clearRect.Contains(x, y))
            {
                newAction = HoverAction.Clear;
            }
            else if (_items.Count > 0)
            {
                if (MaxScroll > 0f && x >= _logicalW - 16f)
                {
                    newAction = HoverAction.Scrollbar;
                }
                else
                {
                    newRow = RowAt(y);
                    if (newRow >= 0)
                    {
                        hovered = _items[newRow];
                        RectangleF row = GetRowRect(newRow);
                        if (!(newRow == _hoverRow && !fromMouseMove) || true)
                        {
                            RectangleF p, s;
                            ServiceAction pa, sa;
                            GetButtonRects(hovered, row, out p, out s, out pa, out sa);
                            if (!ReadOnlyMode && !IsBusyOrTransitional(hovered))
                            {
                                if (p.Contains(x, y)) newAction = HoverAction.Primary;
                                else if (s.Contains(x, y)) newAction = HoverAction.Secondary;
                            }
                        }
                    }
                }
            }

            if (newRow != _hoverRow || newAction != _hoverAction)
            {
                _hoverRow = newRow;
                _hoverAction = newAction;
                Invalidate();
            }
            Cursor = (newAction == HoverAction.Primary || newAction == HoverAction.Secondary || newAction == HoverAction.Clear) ? Cursors.Hand : Cursors.Default;
        }

        private static string BuildHoverTip(ServiceInfo hovered)
        {
            string tip = hovered.DisplayName + "\n服务名：" + hovered.Name
                + "\n来源分类：" + hovered.OriginLabel + "（" + hovered.OriginReason + "）"
                + "\n登录身份：" + hovered.Account;
            if (!string.IsNullOrEmpty(hovered.BinaryPath)) tip += "\n可执行路径：" + hovered.BinaryPath;
            return tip;
        }

        private void PrepareHoverTip(ServiceInfo hovered, Point clientPoint)
        {
            if (_tipTimer == null) return;
            if (_tipVisible)
            {
                _tip.Hide(this);
                _tipVisible = false;
            }
            _tipTimer.Stop();
            _tipMousePoint = clientPoint;
            _tipPendingRow = _hoverRow;
            _tipPendingText = BuildHoverTip(hovered);
            if (!_tipSuppressed) _tipTimer.Start();
        }

        private void HideHoverTip()
        {
            if (_tipTimer != null) _tipTimer.Stop();
            if (_tipVisible && _tip != null)
            {
                _tip.Hide(this);
                _tipVisible = false;
            }
            _tipPendingRow = -1;
            _tipPendingText = null;
        }

        private void ShowHoverTip()
        {
            _tipTimer.Stop();
            if (_tipSuppressed || _dragging || _loading || _hoverRow < 0 || _hoverRow >= _items.Count || _hoverAction != HoverAction.None) return;
            if (_tipPendingRow != _hoverRow || string.IsNullOrEmpty(_tipPendingText)) return;
            if (!_tooltipTestActive && Control.MouseButtons != MouseButtons.None) return;
            if (!ClientRectangle.Contains(_tipMousePoint)) return;
            if (RowAt(_tipMousePoint.Y / Ui.Scale) != _hoverRow) return;
            Point anchor = new Point(_tipMousePoint.X + 14, _tipMousePoint.Y + 22);
            _tip.Show(_tipPendingText, this, anchor, HoverTipDurationMs);
            _tipVisible = true;
        }

        internal void SimulateHoverForTest(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _items.Count) return;
            _tooltipTestActive = true;
            RectangleF row = GetRowRect(rowIndex);
            Point point = new Point(Ui.D(120f), Ui.D(row.Y + 22f));
            _tipSuppressed = false;
            _syntheticInput = true;
            try { OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, point.X, point.Y, 0)); }
            finally { _syntheticInput = false; }
        }

        internal void SimulateWheelForTest(int delta)
        {
            _syntheticInput = true;
            try { OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 0, 0, delta)); }
            finally { _syntheticInput = false; }
        }

        internal void EndTooltipTest()
        {
            _tooltipTestActive = false;
            _syntheticInput = false;
            HideHoverTip();
            _tipSuppressed = true;
        }

        private bool IsBusyOrTransitional(ServiceInfo item)
        {
            return (item != null && _busyName != null && string.Equals(item.Name, _busyName, StringComparison.OrdinalIgnoreCase))
                || (item != null && (item.State == ServiceState.Starting || item.State == ServiceState.Stopping || item.State == ServiceState.Unknown));
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _tipSuppressed = false;
            if (!_dragging) Focus();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_tooltipTestActive && !_syntheticInput) return;
            HideHoverTip();
            _tipSuppressed = false;
            if (!_dragging)
            {
                _hoverRow = -1;
                _hoverAction = HoverAction.None;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_tooltipTestActive && !_syntheticInput) return;
            if (_dragging)
            {
                HideHoverTip();
                float logicalY = e.Y / Ui.Scale;
                float trackHeight = Math.Max(20f, _logicalH - 12f);
                float thumbHeight = GetThumb(_logicalH).Height;
                float travel = Math.Max(1f, trackHeight - thumbHeight);
                _scroll = _dragStartScroll + (logicalY - _dragStartY) * MaxScroll / travel;
                ClampScroll();
                Invalidate();
                return;
            }
            _tipSuppressed = false;
            UpdateHover(e.Location, true);
            if (_hoverRow >= 0 && _hoverRow < _items.Count && _hoverAction == HoverAction.None && !_loading)
            {
                PrepareHoverTip(_items[_hoverRow], e.Location);
            }
            else
            {
                HideHoverTip();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_tooltipTestActive && !_syntheticInput) return;
            if (_items.Count == 0 || _loading || MaxScroll <= 0f) return;
            HideHoverTip();
            _tipSuppressed = true;
            _scroll -= (e.Delta / 120f) * 108f;
            ClampScroll();
            UpdateHover(PointToClient(Cursor.Position), true);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_tooltipTestActive && !_syntheticInput) return;
            if (e.Button != MouseButtons.Left) return;
            HideHoverTip();
            _tipSuppressed = true;
            Focus();
            float x = e.X / Ui.Scale, y = e.Y / Ui.Scale;
            if (_items.Count > 0 && MaxScroll > 0f && x >= _logicalW - 16f)
            {
                RectangleF thumb = GetThumb(_logicalH);
                if (y >= thumb.Top && y <= thumb.Bottom)
                {
                    _dragging = true;
                    _dragStartY = y;
                    _dragStartScroll = _scroll;
                    Capture = true;
                }
                else
                {
                    float trackHeight = Math.Max(20f, _logicalH - 12f);
                    float page = Math.Max(120f, _logicalH * 0.82f);
                    _scroll += y < thumb.Top ? -page : page;
                    ClampScroll();
                    Invalidate();
                }
                return;
            }

            if (!_loading && _items.Count == 0 && _showEmptyAction && _clearRect.Contains(x, y))
            {
                if (ClearRequested != null) ClearRequested(this, EventArgs.Empty);
                return;
            }

            int index = RowAt(y);
            if (index < 0) return;
            ServiceInfo item = _items[index];
            if (ReadOnlyMode || IsBusyOrTransitional(item)) return;
            RectangleF row = GetRowRect(index);
            RectangleF primary, secondary;
            ServiceAction primaryAction, secondaryAction;
            GetButtonRects(item, row, out primary, out secondary, out primaryAction, out secondaryAction);
            if (primary.Contains(x, y))
            {
                if (ActionRequested != null) ActionRequested(item, primaryAction);
            }
            else if (!secondary.IsEmpty && secondary.Contains(x, y))
            {
                if (ActionRequested != null) ActionRequested(item, secondaryAction);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_tooltipTestActive && !_syntheticInput) return;
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                HideHoverTip();
                _tipSuppressed = true;
                UpdateHover(e.Location, true);
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) _dragging = false;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.PageDown || keyData == Keys.PageUp || keyData == Keys.Home || keyData == Keys.End) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (MaxScroll <= 0f) return;
            if (e.KeyCode == Keys.PageDown) _scroll += _logicalH * 0.86f;
            else if (e.KeyCode == Keys.PageUp) _scroll -= _logicalH * 0.86f;
            else if (e.KeyCode == Keys.Home) _scroll = 0f;
            else if (e.KeyCode == Keys.End) _scroll = MaxScroll;
            else return;
            e.Handled = true;
            HideHoverTip();
            _tipSuppressed = true;
            ClampScroll();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Palette.Background);
            GraphicsState state = g.Save();
            _logicalW = Width / Ui.Scale;
            _logicalH = Height / Ui.Scale;
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                if (_loading)
                {
                    DrawLoading(g);
                    return;
                }
                if (_items.Count == 0)
                {
                    DrawEmpty(g);
                    return;
                }
                for (int i = 0; i < _items.Count; i++)
                {
                    RectangleF row = GetRowRect(i);
                    if (row.Bottom < -4f) continue;
                    if (row.Top > _logicalH + 4f) break;
                    DrawRow(g, _items[i], row, i);
                }
                DrawScrollbar(g);
            }
            finally { g.Restore(state); }
        }

        private void DrawLoading(Graphics g)
        {
            float cx = _logicalW / 2f, cy = Math.Max(120f, _logicalH * 0.38f);
            Ui.FillRound(g, new RectangleF(cx - 34f, cy - 38f, 68f, 68f), 20f, Palette.PrimarySoft);
            Ui.DrawSpinner(g, cx, cy - 4f, 17f, 3.2f, (_tick * 22f) % 360f, Palette.Primary);
            Ui.TextCenter(g, "正在读取本机服务…", Ui.Font(15f, FontStyle.Bold), Palette.InkSoft, new RectangleF(cx - 180f, cy + 42f, 360f, 28f), false);
            Ui.TextCenter(g, "正在连接 Windows 服务控制管理器", Ui.Font(12.5f), Palette.Muted, new RectangleF(cx - 180f, cy + 70f, 360f, 24f), false);
        }

        private void DrawEmpty(Graphics g)
        {
            float cx = _logicalW / 2f, cy = Math.Max(120f, _logicalH * 0.36f);
            Ui.FillRound(g, new RectangleF(cx - 35f, cy - 46f, 70f, 70f), 21f, Palette.PrimarySoft);
            Icons.Draw(g, IconKind.Search, new RectangleF(cx - 15f, cy - 26f, 30f, 30f), Palette.Primary, 2.1f);
            Ui.TextCenter(g, _emptyTitle, Ui.Font(18f, FontStyle.Bold), Palette.Ink, new RectangleF(cx - 260f, cy + 39f, 520f, 30f), false);
            Ui.TextCenter(g, _emptySub, Ui.Font(13f), Palette.Muted, new RectangleF(cx - 280f, cy + 70f, 560f, 24f), true);
            if (_showEmptyAction)
            {
                _clearRect = new RectangleF(cx - 62f, cy + 108f, 124f, 38f);
                Color fill = _hoverAction == HoverAction.Clear ? Color.FromArgb(224, 231, 255) : Palette.PrimarySoft;
                Ui.FillRound(g, _clearRect, 11f, fill);
                Ui.TextCenter(g, "清除筛选", Ui.Font(12.8f, FontStyle.Bold), Palette.Primary, _clearRect, false);
            }
        }

        private Color StateFill(ServiceState state)
        {
            switch (state)
            {
                case ServiceState.Running: return Palette.GreenSoft;
                case ServiceState.Paused:
                case ServiceState.Starting:
                case ServiceState.Stopping: return Palette.AmberSoft;
                default: return Color.FromArgb(242, 244, 247);
            }
        }

        private Color StateColor(ServiceState state)
        {
            switch (state)
            {
                case ServiceState.Running: return Color.FromArgb(6, 118, 71);
                case ServiceState.Paused:
                case ServiceState.Starting:
                case ServiceState.Stopping: return Color.FromArgb(181, 71, 8);
                default: return Color.FromArgb(71, 84, 103);
            }
        }

        private Color StateDot(ServiceState state)
        {
            switch (state)
            {
                case ServiceState.Running: return Color.FromArgb(18, 183, 106);
                case ServiceState.Paused:
                case ServiceState.Starting:
                case ServiceState.Stopping: return Palette.Amber;
                default: return Palette.Subtle;
            }
        }

        private void DrawStatusPill(Graphics g, float x, float cy, ServiceInfo item)
        {
            string label = item.StateLabel;
            Font font = Ui.Font(11.5f, FontStyle.Bold);
            float tw = Ui.Measure(g, label, font).Width;
            float pw = tw + 34f;
            RectangleF pill = new RectangleF(x, cy - 11f, pw, 22f);
            Ui.FillRound(g, pill, 11f, StateFill(item.State));
            using (SolidBrush dot = new SolidBrush(StateDot(item.State))) { g.FillEllipse(dot, pill.X + 10f, cy - 3f, 6f, 6f); }
            Ui.Text(g, label, font, StateColor(item.State), new RectangleF(pill.X + 21f, pill.Y, tw + 8f, pill.Height), StringAlignment.Near, StringAlignment.Center, false);
        }

        private float DrawOriginPill(Graphics g, float x, float cy, ServiceInfo item)
        {
            string label = item.OriginLabel;
            Color bg, fg, dot;
            if (item.Origin == ServiceOrigin.System)
            {
                bg = Color.FromArgb(238, 242, 255); fg = Color.FromArgb(67, 56, 202); dot = Color.FromArgb(79, 70, 229);
            }
            else if (item.Origin == ServiceOrigin.UserInstalled)
            {
                bg = Color.FromArgb(239, 248, 255); fg = Color.FromArgb(23, 92, 211); dot = Color.FromArgb(14, 165, 233);
            }
            else
            {
                bg = Color.FromArgb(242, 244, 247); fg = Color.FromArgb(71, 84, 103); dot = Palette.Subtle;
            }
            Font font = Ui.Font(11.5f, FontStyle.Bold);
            float tw = Ui.Measure(g, label, font).Width;
            float pw = tw + 31f;
            RectangleF pill = new RectangleF(x, cy - 11f, pw, 22f);
            Ui.FillRound(g, pill, 11f, bg);
            using (SolidBrush brush = new SolidBrush(dot)) { g.FillEllipse(brush, pill.X + 10f, cy - 3f, 6f, 6f); }
            Ui.Text(g, label, font, fg, new RectangleF(pill.X + 21f, pill.Y, tw + 8f, pill.Height), StringAlignment.Near, StringAlignment.Center, false);
            return pw;
        }

        private float DrawStartupPill(Graphics g, float x, float cy, ServiceInfo item)
        {
            string label = item.StartKindLabel;
            Color bg, fg;
            if (item.StartKind == StartKind.Auto) { bg = Palette.PrimarySoft; fg = Color.FromArgb(67, 56, 202); }
            else if (item.StartKind == StartKind.AutoDelayed) { bg = Color.FromArgb(239, 246, 255); fg = Color.FromArgb(3, 105, 161); }
            else if (item.StartKind == StartKind.Disabled) { bg = Palette.RedSoft; fg = Palette.RedDark; }
            else { bg = Color.FromArgb(242, 244, 247); fg = Color.FromArgb(71, 84, 103); }
            Font font = Ui.Font(11.5f, FontStyle.Bold);
            float tw = Ui.Measure(g, label, font).Width;
            float pw = tw + 20f;
            RectangleF pill = new RectangleF(x, cy - 11f, pw, 22f);
            Ui.FillRound(g, pill, 11f, bg);
            Ui.TextCenter(g, label, font, fg, pill, false);
            return pw;
        }

        private float DrawCriticalPill(Graphics g, float x, float cy)
        {
            string label = "核心服务";
            Font font = Ui.Font(11f, FontStyle.Bold);
            float tw = Ui.Measure(g, label, font).Width;
            RectangleF pill = new RectangleF(x, cy - 11f, tw + 20f, 22f);
            Ui.FillRound(g, pill, 11f, Palette.AmberSoft);
            Ui.TextCenter(g, label, font, Color.FromArgb(181, 71, 8), pill, false);
            return pill.Width;
        }

        private void DrawRowButton(Graphics g, RectangleF rect, string label, IconKind icon, Color fill, Color hoverFill, Color border, Color fore, bool hovered)
        {
            Color actualFill = hovered ? hoverFill : fill;
            Ui.FillRound(g, rect, 11f, actualFill);
            if (border.A > 0) Ui.DrawRound(g, rect, 11f, border, 1f);
            Font font = Ui.Font(12.5f, FontStyle.Bold);
            float iconSize = 14f;
            float textW = Ui.Measure(g, label, font).Width;
            float groupW = iconSize + 4.5f + textW;
            float x = rect.X + (rect.Width - groupW) / 2f - 0.5f;
            Icons.Draw(g, icon, new RectangleF(x, rect.Y + (rect.Height - iconSize) / 2f, iconSize, iconSize), fore, 2f);
            Ui.Text(g, label, font, fore, new RectangleF(x + iconSize + 4.5f, rect.Y, textW + 8f, rect.Height), StringAlignment.Near, StringAlignment.Center, false);
        }

        private void DrawRow(Graphics g, ServiceInfo item, RectangleF row, int index)
        {
            bool hoveredRow = _hoverRow == index;
            bool busy = _busyName != null && string.Equals(item.Name, _busyName, StringComparison.OrdinalIgnoreCase);
            bool transitional = item.State == ServiceState.Starting || item.State == ServiceState.Stopping || item.State == ServiceState.Unknown;

            Ui.Shadow(g, row, 14f, 2f);
            Ui.FillRound(g, row, 14f, hoveredRow ? Color.FromArgb(252, 253, 255) : Color.White);
            Color border = hoveredRow ? Color.FromArgb(199, 210, 254) : Palette.Border;
            Ui.DrawRound(g, row, 14f, border, hoveredRow ? 1.25f : 1f);

            float cy = row.Y + RowHeight / 2f;
            RectangleF tile = new RectangleF(row.X + 16f, cy - 23f, 46f, 46f);
            Color tileBg, tileFg;
            if (item.IsCritical) { tileBg = Palette.AmberSoft; tileFg = Color.FromArgb(181, 71, 8); }
            else if (item.State == ServiceState.Running) { tileBg = Palette.GreenSoft; tileFg = Color.FromArgb(13, 148, 136); }
            else if (item.State == ServiceState.Paused) { tileBg = Palette.AmberSoft; tileFg = Color.FromArgb(181, 71, 8); }
            else { tileBg = Color.FromArgb(242, 244, 247); tileFg = Palette.Muted; }
            Ui.FillRound(g, tile, 13f, tileBg);
            Icons.Draw(g, IconKind.Server, new RectangleF(tile.X + 12f, tile.Y + 12f, 22f, 22f), tileFg, 1.9f);

            bool active = item.State == ServiceState.Running || item.State == ServiceState.Paused;
            float actionsWidth = ReadOnlyMode ? 112f : (active ? 184f : (item.State == ServiceState.Stopped ? 108f : 128f));
            float textX = row.X + 76f;
            float textW = Math.Max(80f, row.Right - actionsWidth - textX - 8f);

            Ui.TextLeft(g, item.DisplayName, Ui.Font(16.5f, FontStyle.Bold), item.State == ServiceState.Stopped ? Palette.InkSoft : Palette.Ink, textX, row.Y + 11f, textW, 25f, true);

            float pillY = row.Y + 51f;
            float px = textX;
            // Measure status pill width by drawing it and estimating from its label.
            Font pillFont = Ui.Font(11.5f, FontStyle.Bold);
            float statusW = Ui.Measure(g, item.StateLabel, pillFont).Width + 34f;
            DrawStatusPill(g, px, pillY, item);
            px += statusW + 7f;
            px += DrawOriginPill(g, px, pillY, item) + 7f;

            if (px + 76f < textX + textW)
            {
                float sw = Ui.Measure(g, item.StartKindLabel, pillFont).Width + 20f;
                if (px + sw <= textX + textW)
                {
                    px += DrawStartupPill(g, px, pillY, item) + 7f;
                }
            }
            if (item.IsCritical)
            {
                float cw = Ui.Measure(g, "核心服务", Ui.Font(11f, FontStyle.Bold)).Width + 20f;
                if (px + cw <= textX + textW) px += DrawCriticalPill(g, px, pillY) + 9f;
            }
            string pidText = item.State == ServiceState.Stopped ? "未运行" : (item.Pid > 0 ? "PID " + item.Pid : "");
            if (pidText.Length > 0 && px + 48f < textX + textW)
            {
                Ui.TextLeft(g, pidText, Ui.Font(11.5f), Palette.Subtle, px, pillY - 11f, textX + textW - px, 22f, true);
            }

            Ui.TextLeft(g, item.Description ?? "", Ui.Font(12.5f), Palette.Muted, textX, row.Y + 66f, textW, 21f, true);

            RectangleF primary, secondary;
            ServiceAction primaryAction, secondaryAction;
            GetButtonRects(item, row, out primary, out secondary, out primaryAction, out secondaryAction);

            if (busy)
            {
                RectangleF area = new RectangleF(primary.X, primary.Y, row.Right - 12f - primary.X, ActionHeight);
                Ui.FillRound(g, area, 11f, Palette.PrimarySoft);
                string verb = _busyAction == ServiceAction.Stop ? "正在停止…" : (_busyAction == ServiceAction.Restart ? "正在重启…" : "正在启动…");
                float tw = Ui.Measure(g, verb, Ui.Font(12.5f, FontStyle.Bold)).Width;
                float totalW = 19f + tw;
                float ax = area.X + (area.Width - totalW) / 2f;
                Ui.DrawSpinner(g, ax + 7f, area.Y + area.Height / 2f, 6f, 1.9f, (_tick * 24f) % 360f, Palette.Primary);
                Ui.TextLeft(g, verb, Ui.Font(12.5f, FontStyle.Bold), Palette.Primary, ax + 18f, area.Y, tw + 8f, area.Height, false);
                return;
            }
            if (transitional)
            {
                RectangleF area = new RectangleF(primary.X, primary.Y, row.Right - 12f - primary.X, ActionHeight);
                Ui.FillRound(g, area, 11f, Palette.AmberSoft);
                Ui.TextCenter(g, "状态切换中…", Ui.Font(12f, FontStyle.Bold), Color.FromArgb(181, 71, 8), area, false);
                return;
            }
            if (ReadOnlyMode)
            {
                RectangleF badge = new RectangleF(row.Right - 12f - 98f, row.Y + (RowHeight - 34f) / 2f, 98f, 34f);
                Ui.FillRound(g, badge, 10f, Color.FromArgb(247, 249, 252));
                Ui.DrawRound(g, badge, 10f, Color.FromArgb(228, 233, 242), 1f);
                Icons.Draw(g, IconKind.Lock, new RectangleF(badge.X + 13f, badge.Y + 10f, 14f, 14f), Palette.Muted, 1.8f);
                Ui.TextLeft(g, "需管理员", Ui.Font(12f, FontStyle.Bold), Palette.Muted, badge.X + 32f, badge.Y, badge.Width - 38f, badge.Height, false);
                return;
            }

            bool hoverPrimary = hoveredRow && _hoverAction == HoverAction.Primary;
            bool hoverSecondary = hoveredRow && _hoverAction == HoverAction.Secondary;
            if (active)
            {
                DrawRowButton(g, primary, "停止", IconKind.Stop, Color.White, Palette.RedSoft, Palette.RedBorder, Color.FromArgb(180, 35, 24), hoverPrimary);
                DrawRowButton(g, secondary, "重启", IconKind.Restart, Palette.Primary, Palette.PrimaryHover, Color.Empty, Color.White, hoverSecondary);
            }
            else if (item.State == ServiceState.Stopped)
            {
                DrawRowButton(g, primary, "启动", IconKind.Play, Palette.Primary, Palette.PrimaryHover, Color.Empty, Color.White, hoverPrimary);
            }
        }

        private void DrawScrollbar(Graphics g)
        {
            if (MaxScroll <= 0f) return;
            RectangleF track = new RectangleF(_logicalW - 7f, 6f, 6f, Math.Max(20f, _logicalH - 12f));
            Ui.FillRound(g, track, 3f, Color.FromArgb(231, 235, 243));
            RectangleF thumb = GetThumb(_logicalH);
            Color color = _dragging || _hoverAction == HoverAction.Scrollbar ? Color.FromArgb(129, 140, 248) : Color.FromArgb(180, 190, 208);
            Ui.FillRound(g, thumb, 3f, color);
        }
    }
}
