using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ServiceDeck
{
    public sealed class MainForm : Form
    {
        private const int WM_NCHITTEST = 0x0084;

        private readonly IServiceBackend _backend;
        private readonly bool _previewMode;
        private readonly bool _isAdmin;
        private readonly string _smokeDirectory;
        private readonly string _captureDirectory;
        private bool _smokeAutoConfirm;

        private readonly Panel _root;
        private readonly SidebarPanel _sidebar;
        private readonly ContentCanvas _canvas;
        private readonly SummaryPanel _summary;
        private readonly SearchBox _searchBox;
        private readonly PillButton _sortButton;
        private readonly PillButton _refreshButton;
        private readonly ServiceListPanel _list;
        private readonly WindowButtons _windowButtons;
        private readonly WindowDragStrip _dragStrip;
        private readonly GitHubLink _githubLink;
        private readonly ToastControl _toast;
        private readonly Timer _toastTimer;
        private readonly Timer _autoTimer;

        private List<ServiceInfo> _all = new List<ServiceInfo>();
        private readonly string[] _sortKeys = { "name", "service", "status", "startup" };
        private readonly string[] _sortLabels = { "名称排序", "服务名排序", "状态排序", "启动方式排序" };
        private readonly string[] _sortNames = { "显示名称", "服务名称", "运行状态", "启动方式" };
        private string _view = "running";
        private int _sortIndex;
        private int _visibleCount;
        private int _countRunning, _countStopped, _countAuto, _countManual, _countDisabled;
        private int _countSystem, _countUser, _countUnknown;
        private bool _busy, _refreshing, _dialogOpen, _everLoaded;
        private string _loadError;
        private DateTime _lastSync = DateTime.MinValue;

        public MainForm(IServiceBackend backend, bool previewMode, bool isAdmin, string smokeDirectory, string captureDirectory)
        {
            _backend = backend;
            _previewMode = previewMode;
            _isAdmin = isAdmin;
            _smokeDirectory = smokeDirectory;
            _captureDirectory = captureDirectory;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Palette.Background;
            DoubleBuffered = true;
            KeyPreview = true;
            Text = previewMode ? "服务管家 · 演示预览" : "服务管家";
            Padding = new Padding(Ui.D(6));
            ClientSize = new Size(Ui.D(1180), Ui.D(740));
            MinimumSize = new Size(Ui.D(990), Ui.D(650));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            _root = new Panel();
            _root.Dock = DockStyle.Fill;
            _root.BackColor = Palette.Background;
            _root.Margin = Padding.Empty;
            Controls.Add(_root);

            _sidebar = new SidebarPanel(previewMode, isAdmin);
            _sidebar.Dock = DockStyle.Left;
            _sidebar.Width = Ui.D(226);
            _root.Controls.Add(_sidebar);

            _canvas = new ContentCanvas();
            _canvas.Location = new Point(Ui.D(226), 0);
            _canvas.Size = new Size(Ui.D(954), Ui.D(728));
            _root.Controls.Add(_canvas);

            _summary = new SummaryPanel();
            _summary.ViewRequested += delegate(string key) { SwitchView(key); };
            _canvas.Controls.Add(_summary);

            _searchBox = new SearchBox();
            _searchBox.QueryChanged += delegate { if (!_busy) ApplyFilter(false); };
            _canvas.Controls.Add(_searchBox);

            _sortButton = new PillButton();
            _sortButton.Text = _sortLabels[0];
            _sortButton.Icon = IconKind.Sort;
            _sortButton.Style = ButtonStyle.Secondary;
            _sortButton.SurfaceColor = Palette.Background;
            _sortButton.Click += delegate { CycleSort(); };
            _canvas.Controls.Add(_sortButton);

            _refreshButton = new PillButton();
            _refreshButton.Text = "刷新";
            _refreshButton.Icon = IconKind.Refresh;
            _refreshButton.Style = ButtonStyle.Primary;
            _refreshButton.SurfaceColor = Palette.Background;
            _refreshButton.Click += delegate { FireAndForget(RefreshServicesAsync(false)); };
            _canvas.Controls.Add(_refreshButton);

            _list = new ServiceListPanel();
            _list.ReadOnlyMode = !isAdmin && !previewMode;
            _list.ActionRequested += delegate(ServiceInfo service, ServiceAction action) { FireAndForget(HandleActionAsync(service, action)); };
            _list.ClearRequested += delegate { ResetFilters(); };
            _canvas.Controls.Add(_list);

            _dragStrip = new WindowDragStrip(BeginWindowDrag, ToggleMaximize);
            _dragStrip.BackColor = Palette.Background;
            _canvas.Controls.Add(_dragStrip);

            _windowButtons = new WindowButtons();
            _windowButtons.SurfaceColor = Palette.Background;
            _windowButtons.MinimizeRequested += delegate { WindowState = FormWindowState.Minimized; };
            _windowButtons.MaximizeRequested += delegate { ToggleMaximize(); };
            _windowButtons.CloseRequested += delegate { Close(); };
            _canvas.Controls.Add(_windowButtons);

            _githubLink = new GitHubLink();
            _githubLink.SurfaceColor = Palette.Background;
            _canvas.Controls.Add(_githubLink);
            _githubLink.BringToFront();

            _toast = new ToastControl();
            _canvas.Controls.Add(_toast);

            _toastTimer = new Timer();
            _toastTimer.Interval = 3600;
            _toastTimer.Tick += delegate { _toastTimer.Stop(); _toast.Visible = false; };

            _autoTimer = new Timer();
            _autoTimer.Interval = 12000;
            _autoTimer.Tick += delegate
            {
                if (!_busy && !_refreshing && !_dialogOpen && Visible && WindowState != FormWindowState.Minimized && !_searchBox.InputFocused)
                {
                    FireAndForget(RefreshServicesAsync(false));
                }
            };

            _sidebar.ViewRequested += delegate(string key) { SwitchView(key); };
            _sidebar.ElevateRequested += delegate { TryElevate(); };

            UpdateSortLabel();
            UpdateCounts();
            UpdateHeader();
            RefreshFooter();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2;
            try { NativeMethods.DwmSetWindowAttribute(Handle, 33, ref round, 4); }
            catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            DoLayout();
            FireAndForget(LoadInitialAndMaybeSmoke());
        }

        private static void FireAndForget(Task task)
        {
            if (task == null) return;
            task.ContinueWith(delegate(Task t) { Exception ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        }

        private async Task LoadInitialAndMaybeSmoke()
        {
            await RefreshServicesAsync(true);
            if (_smokeDirectory != null)
            {
                try { await RunSmokeAsync(_smokeDirectory); }
                catch (Exception ex)
                {
                    try
                    {
                        Directory.CreateDirectory(_smokeDirectory);
                        File.WriteAllText(Path.Combine(_smokeDirectory, "ui-smoke-error.log"), ex.ToString(), Encoding.UTF8);
                    }
                    catch { }
                    Close();
                }
            }
            else if (_captureDirectory != null)
            {
                try { await RunCaptureAsync(_captureDirectory); }
                catch (Exception ex)
                {
                    try
                    {
                        Directory.CreateDirectory(_captureDirectory);
                        File.WriteAllText(Path.Combine(_captureDirectory, "ui-capture-error.log"), ex.ToString(), Encoding.UTF8);
                    }
                    catch { }
                    Close();
                }
            }
            else
            {
                _autoTimer.Start();
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_root == null) return;
            bool maximized = WindowState == FormWindowState.Maximized;
            Padding = maximized ? new Padding(0) : new Padding(Ui.D(6));
            if (_windowButtons != null) _windowButtons.IsMaximized = maximized;
            DoLayout();
        }

        private void DoLayout()
        {
            if (_root == null || _canvas == null) return;
            int rw = _root.ClientSize.Width, rh = _root.ClientSize.Height;
            if (rw <= 0 || rh <= 0) return;
            _sidebar.Bounds = new Rectangle(0, 0, Ui.D(226), rh);
            _canvas.Bounds = new Rectangle(Ui.D(226), 0, Math.Max(1, rw - Ui.D(226)), rh);
            float cw = _canvas.Width / Ui.Scale;
            float ch = _canvas.Height / Ui.Scale;

            _windowButtons.Bounds = Ui.Rect(cw - 28f - 124f, 8f, 124f, 32f);
            _dragStrip.Bounds = new Rectangle(0, 0, Math.Max(20, Ui.D(cw - 28f - 124f - 12f)), Ui.D(46));
            _githubLink.Bounds = Ui.Rect(cw - 28f - 124f - 12f - 416f, 8f, 416f, 32f);

            _summary.Bounds = Ui.Rect(32f, 120f, cw - 64f, 90f);

            float toolbarY = 224f;
            const float refreshW = 106f, sortW = 142f, gap = 10f, toolbarH = 42f;
            _refreshButton.Bounds = Ui.Rect(cw - 32f - refreshW, toolbarY, refreshW, toolbarH);
            _sortButton.Bounds = Ui.Rect(cw - 32f - refreshW - gap - sortW, toolbarY, sortW, toolbarH);
            float searchW = Math.Max(180f, cw - 64f - refreshW - sortW - gap * 2f);
            _searchBox.Bounds = Ui.Rect(32f, toolbarY, searchW, toolbarH);

            float listH = Math.Max(90f, ch - 278f - 46f);
            _list.Bounds = Ui.Rect(32f, 278f, cw - 64f, listH);
            PositionToast();
        }

        private void PositionToast()
        {
            if (_toast == null || _canvas == null) return;
            float cw = _canvas.Width / Ui.Scale, ch = _canvas.Height / Ui.Scale;
            int pixelWidth = _toast.PreferredWidth > 0 ? _toast.PreferredWidth : Ui.D(300);
            float tw = pixelWidth / Ui.Scale;
            _toast.Bounds = Ui.Rect((cw - tw) / 2f, ch - 98f, tw, 44f);
        }

        private void UpdateMaximized()
        {
            _windowButtons.IsMaximized = WindowState == FormWindowState.Maximized;
            _windowButtons.Invalidate();
        }

        public void BeginWindowDrag()
        {
            if (WindowState == FormWindowState.Maximized) return;
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
        }

        public void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized)
            {
                WindowState = FormWindowState.Normal;
            }
            else
            {
                MaximizedBounds = Screen.FromControl(this).WorkingArea;
                WindowState = FormWindowState.Maximized;
            }
            UpdateMaximized();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                if ((int)m.Result == 1)
                {
                    long lp = m.LParam.ToInt64();
                    int sx = unchecked((short)(lp & 0xFFFF));
                    int sy = unchecked((short)((lp >> 16) & 0xFFFF));
                    Point p = PointToClient(new Point(sx, sy));
                    int edge = Math.Max(5, Ui.D(7));
                    bool left = p.X < edge, right = p.X >= ClientSize.Width - edge;
                    bool top = p.Y < edge, bottom = p.Y >= ClientSize.Height - edge;
                    if (left && top) m.Result = (IntPtr)13;
                    else if (right && top) m.Result = (IntPtr)14;
                    else if (left && bottom) m.Result = (IntPtr)16;
                    else if (right && bottom) m.Result = (IntPtr)17;
                    else if (left) m.Result = (IntPtr)10;
                    else if (right) m.Result = (IntPtr)11;
                    else if (top) m.Result = (IntPtr)12;
                    else if (bottom) m.Result = (IntPtr)15;
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.F5 && !_busy && !_refreshing)
            {
                e.Handled = true;
                FireAndForget(RefreshServicesAsync(false));
            }
            else if (e.Control && e.KeyCode == Keys.F)
            {
                e.Handled = true;
                _searchBox.FocusInput();
            }
            else if (e.Control && e.KeyCode == Keys.R)
            {
                e.Handled = true;
                if (!_busy && !_refreshing) FireAndForget(RefreshServicesAsync(false));
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy && e.CloseReason != CloseReason.ApplicationExitCall)
            {
                e.Cancel = true;
                ShowToast("操作正在执行，请等待完成后再关闭窗口。", false);
                return;
            }
            _autoTimer.Stop();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _autoTimer.Stop();
            _toastTimer.Stop();
            base.OnFormClosed(e);
        }

        private void TryElevate()
        {
            if (_isAdmin || _previewMode) return;
            try
            {
                ProcessStartInfo start = new ProcessStartInfo();
                start.FileName = Application.ExecutablePath;
                start.Arguments = "--elevated";
                start.UseShellExecute = true;
                start.Verb = "runas";
                start.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                Process.Start(start);
                Application.Exit();
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1223) ShowToast("获取管理员权限失败：" + ex.Message, true);
            }
            catch (Exception ex) { ShowToast("获取管理员权限失败：" + ex.Message, true); }
        }

        private static bool IsValidView(string key)
        {
            return key == "running" || key == "all" || key == "auto" || key == "manual" || key == "stopped" || key == "disabled"
                || key == "system" || key == "user" || key == "unknown";
        }

        private void SwitchView(string key)
        {
            if (!IsValidView(key) || _busy) return;
            _view = key;
            _sidebar.SelectedKey = key;
            _summary.SelectedKey = key;
            ApplyFilter(false);
        }

        private void ResetFilters()
        {
            if (_busy) return;
            if (_searchBox.Query.Length > 0) _searchBox.Query = "";
            if (_view != "all")
            {
                _view = "all";
                _sidebar.SelectedKey = _view;
                _summary.SelectedKey = _view;
                ApplyFilter(false);
            }
        }

        private void CycleSort()
        {
            if (_busy) return;
            _sortIndex = (_sortIndex + 1) % _sortKeys.Length;
            UpdateSortLabel();
            ApplyFilter(false);
            ShowToast("已按" + _sortNames[_sortIndex] + "排序", false);
        }

        private void UpdateSortLabel()
        {
            _sortButton.Text = _sortLabels[_sortIndex];
        }

        private void ApplyFilter(bool preserveScroll)
        {
            string query = _searchBox.Query.Trim();
            List<ServiceInfo> visible = ServiceQuery.Apply(_all, _view, query, _sortKeys[_sortIndex]);
            _visibleCount = visible.Count;
            _list.SetItems(visible, preserveScroll);
            bool canReset = query.Length > 0 || _view != "all";
            _list.SetEmptyState("没有找到匹配的服务", query.Length > 0 ? "换个关键词，或清除筛选后重新查看。" : "当前视图下暂时没有服务。", canReset);
            UpdateHeader();
        }

        private void UpdateCounts()
        {
            _countRunning = _all.Count(s => s.State == ServiceState.Running || s.State == ServiceState.Paused);
            _countStopped = _all.Count(s => s.State == ServiceState.Stopped);
            _countAuto = _all.Count(s => s.StartKind == StartKind.Auto || s.StartKind == StartKind.AutoDelayed);
            _countManual = _all.Count(s => s.StartKind == StartKind.Manual);
            _countDisabled = _all.Count(s => s.StartKind == StartKind.Disabled);
            _countSystem = _all.Count(s => s.Origin == ServiceOrigin.System);
            _countUser = _all.Count(s => s.Origin == ServiceOrigin.UserInstalled);
            _countUnknown = _all.Count(s => s.Origin == ServiceOrigin.Unknown);
            Dictionary<string, int> counts = new Dictionary<string, int>();
            counts["running"] = _countRunning;
            counts["all"] = _all.Count;
            counts["auto"] = _countAuto;
            counts["manual"] = _countManual;
            counts["stopped"] = _countStopped;
            counts["disabled"] = _countDisabled;
            counts["system"] = _countSystem;
            counts["user"] = _countUser;
            counts["unknown"] = _countUnknown;
            _sidebar.SetCounts(counts);
            _summary.SetCounts(_countSystem, _countUser, _countRunning, _countStopped);
        }

        private void UpdateHeader()
        {
            if (_canvas == null) return;
            if (_loadError != null && !_everLoaded)
            {
                _canvas.SetHeader("读取服务失败", "未能取得本机服务列表，请检查 Windows 服务控制管理器。");
                return;
            }
            if (!_everLoaded)
            {
                _canvas.SetHeader("正在读取本机服务…", "正在连接 Windows 服务控制管理器，请稍候。");
                return;
            }
            string title, sub;
            bool readOnly = !_isAdmin && !_previewMode;
            string originSummary = "系统服务 " + _countSystem + " 个、用户安装 " + _countUser + " 个" + (_countUnknown > 0 ? "、来源待确认 " + _countUnknown + " 个" : "");
            string readOnlyNote = " 当前为只读模式，操作前请先获取管理员权限。";
            switch (_view)
            {
                case "all": title = "全部服务"; sub = "共 " + _all.Count + " 个 Windows 服务（" + originSummary + "）。" + (readOnly ? readOnlyNote : "查看状态、来源、启动方式并执行控制操作。"); break;
                case "system": title = "系统服务"; sub = "共 " + _countSystem + " 个由 Windows 自带或系统组件提供的服务，停止前请确认用途。" + (readOnly ? readOnlyNote : ""); break;
                case "user": title = "用户安装的服务"; sub = "共 " + _countUser + " 个由第三方软件、驱动或单独安装的应用添加的服务。" + (readOnly ? readOnlyNote : "可按需停止、启动或重启。"); break;
                case "unknown": title = "来源待确认的服务"; sub = "共 " + _countUnknown + " 个服务的可执行文件缺少足够的发布者或位置信息，请结合路径确认来源。" + (readOnly ? readOnlyNote : ""); break;
                case "auto": title = "自动启动的服务"; sub = "共 " + _countAuto + " 个服务已设为随系统自动启动。" + (readOnly ? "当前为只读模式。" : ""); break;
                case "manual": title = "手动启动的服务"; sub = "共 " + _countManual + " 个服务按需手动启动。" + (readOnly ? "当前为只读模式。" : ""); break;
                case "stopped": title = "已停止的服务"; sub = "共 " + _countStopped + " 个服务当前处于停止状态，" + (readOnly ? "获取管理员权限后可按需启动。" : "可按需启动。"); break;
                case "disabled": title = "已禁用的服务"; sub = "共 " + _countDisabled + " 个服务已被禁用，可在系统服务管理器中更改启动方式。" + (readOnly ? "当前为只读模式。" : ""); break;
                default: title = "正在运行的服务"; sub = "共 " + _countRunning + " 个服务正在后台运行，" + (readOnly ? "获取管理员权限后即可停止或重启。" : "可一键停止或重启。"); break;
            }
            string query = _searchBox == null ? "" : _searchBox.Query.Trim();
            if (query.Length > 0)
            {
                string shown = query.Length > 24 ? query.Substring(0, 23) + "…" : query;
                sub = "找到 " + _visibleCount + " 个与“" + shown + "”匹配的服务。";
            }
            _canvas.SetHeader(title, sub);
        }

        private void RefreshFooter()
        {
            if (_canvas == null) return;
            string sync;
            if (_refreshing || (_canvas.Syncing && !_busy)) sync = "正在同步服务状态…";
            else if (_busy) sync = "正在执行服务控制操作，请稍候…";
            else if (_lastSync == DateTime.MinValue) sync = _loadError != null ? "同步失败，可按 F5 重试" : "等待首次同步";
            else sync = "上次同步 " + _lastSync.ToString("HH:mm:ss") + " · 每 12 秒自动检查";
            _canvas.SetFooter(sync, "F5 刷新  ·  Ctrl+F 搜索  ·  双击标题栏最大化");
        }

        private async Task RefreshServicesAsync(bool initial)
        {
            if (_refreshing || _busy) return;
            _refreshing = true;
            _refreshButton.Enabled = false;
            _refreshButton.Text = "刷新中…";
            _canvas.Syncing = true;
            RefreshFooter();
            if (initial)
            {
                _list.SetLoading(true);
                _loadError = null;
                UpdateHeader();
            }
            try
            {
                List<ServiceInfo> data = await Task.Run(delegate { return _backend.GetServices(); });
                _all = data ?? new List<ServiceInfo>();
                _everLoaded = true;
                _loadError = null;
                _lastSync = DateTime.Now;
                _list.SetLoading(false);
                ApplyFilter(!initial);
                UpdateCounts();
            }
            catch (Exception ex)
            {
                _list.SetLoading(false);
                if (!_everLoaded)
                {
                    _loadError = ex.Message;
                    _all.Clear();
                    _list.SetItems(_all, false);
                    _list.SetEmptyState("读取服务列表失败", "请确认 Windows 服务控制管理器可用，然后按 F5 重试。", true);
                }
                else
                {
                    ShowToast("刷新失败：" + ex.Message, true);
                }
            }
            finally
            {
                _refreshing = false;
                _refreshButton.Enabled = !_busy;
                _refreshButton.Text = "刷新";
                _canvas.Syncing = false;
                RefreshFooter();
                UpdateHeader();
            }
            if (!_everLoaded && _loadError != null && !_smokeAutoConfirm)
            {
                _dialogOpen = true;
                try { ModalDialog.Alert(this, "读取服务列表失败", _loadError + "\n\n请确认 Windows 服务控制管理器可用后重试。", null, DialogKind.Error); }
                finally { _dialogOpen = false; }
            }
        }

        private void ShowToast(string message, bool error)
        {
            if (string.IsNullOrEmpty(message)) return;
            _toast.SetMessage(message, error);
            PositionToast();
            _toast.Visible = true;
            _toast.BringToFront();
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void SetBusyState(bool busy)
        {
            _busy = busy;
            _refreshButton.Enabled = !busy && !_refreshing;
            _sortButton.Enabled = !busy && !_refreshing;
            _searchBox.Enabled = !busy && !_refreshing;
            _sidebar.Enabled = !busy && !_refreshing;
            _summary.Enabled = !busy && !_refreshing;
            _canvas.Syncing = busy;
            RefreshFooter();
        }

        private async Task HandleActionAsync(ServiceInfo service, ServiceAction action)
        {
            if (_busy)
            {
                ShowToast("有操作正在执行，请稍候。", false);
                return;
            }
            if (_refreshing)
            {
                ShowToast("正在同步服务列表，请稍候再试。", false);
                return;
            }
            if (service == null) return;

            SetBusyState(true);
            _list.SetBusy(service.Name, action);
            RefreshFooter();

            OperationPlan plan;
            try
            {
                plan = await Task.Run(delegate { return _backend.BuildPlan(service, action); });
            }
            catch (Exception ex)
            {
                _list.SetBusy(null, null);
                SetBusyState(false);
                RefreshFooter();
                _dialogOpen = true;
                try { ModalDialog.Alert(this, "无法准备此操作", ex.Message + "\n\n请刷新服务列表后重试。", null, DialogKind.Error); }
                finally { _dialogOpen = false; }
                return;
            }

            if (plan == null || plan.IsNoOp)
            {
                _list.SetBusy(null, null);
                SetBusyState(false);
                RefreshFooter();
                ShowToast(plan == null ? "服务状态没有变化。" : plan.NoOpMessage, false);
                FireAndForget(RefreshServicesAsync(false));
                return;
            }

            if (plan.RequiresConfirmation)
            {
                bool confirmed;
                if (_smokeAutoConfirm) confirmed = true;
                else
                {
                    _dialogOpen = true;
                    try { confirmed = ModalDialog.Confirm(this, plan); }
                    finally { _dialogOpen = false; }
                }
                if (!confirmed)
                {
                    _list.SetBusy(null, null);
                    SetBusyState(false);
                    RefreshFooter();
                    ShowToast("已取消，服务没有发生变化。", false);
                    return;
                }
            }

            _list.SetBusy(service.Name, plan.Action);
            RefreshFooter();

            OperationResult result;
            try
            {
                result = await Task.Run(delegate { return _backend.Execute(plan); });
            }
            catch (Exception ex)
            {
                result = new OperationResult();
                result.Success = false;
                result.Message = "执行操作时发生未预期的错误";
                result.Detail = ex.Message;
            }
            if (result == null)
            {
                result = new OperationResult();
                result.Success = false;
                result.Message = "执行操作时没有返回结果";
            }

            try
            {
                List<ServiceInfo> fresh = await Task.Run(delegate { return _backend.GetServices(); });
                if (fresh != null)
                {
                    _all = fresh;
                    _lastSync = DateTime.Now;
                    _everLoaded = true;
                }
            }
            catch { }

            _list.SetBusy(null, null);
            SetBusyState(false);
            ApplyFilter(true);
            UpdateCounts();
            RefreshFooter();
            UpdateHeader();

            if (result.Success)
            {
                ShowToast(result.Message, false);
            }
            else
            {
                List<string> steps = result.Steps != null && result.Steps.Count > 0 ? result.Steps : null;
                _dialogOpen = true;
                try
                {
                    ModalDialog.Alert(this, "操作未完成", result.Message + "\n\n" + (result.Detail ?? "系统没有返回更多信息。") + "\n\n请以当前显示的服务状态为准，必要时按 F5 重新同步。", steps, DialogKind.Error);
                }
                finally { _dialogOpen = false; }
            }
        }

        // ---------- Built-in UI smoke test (demo mode only) ----------

        private async Task RunCaptureAsync(string directory)
        {
            Directory.CreateDirectory(directory);
            _autoTimer.Stop();
            await Task.Delay(450);
            CaptureForm(this, Path.Combine(directory, "real-running.png"));
            _view = "all"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; ApplyFilter(false);
            await Task.Delay(250);
            CaptureForm(this, Path.Combine(directory, "real-all-services.png"));
            _view = "user"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; ApplyFilter(false);
            await Task.Delay(250);
            CaptureForm(this, Path.Combine(directory, "real-user-installed.png"));
            List<string> lines = new List<string>();
            lines.Add("services=" + _all.Count + " running=" + _countRunning + " stopped=" + _countStopped + " auto=" + _countAuto + " manual=" + _countManual + " disabled=" + _countDisabled);
            lines.Add("origins: system=" + _countSystem + " user=" + _countUser + " unknown=" + _countUnknown);
            lines.Add("lastSync=" + _lastSync.ToString("HH:mm:ss"));
            lines.Add("admin=" + _isAdmin + " preview=" + _previewMode);
            lines.Add("RESULT PASS");
            File.WriteAllLines(Path.Combine(directory, "ui-capture.log"), lines.ToArray(), Encoding.UTF8);
            Close();
        }

        private async Task RunSmokeAsync(string directory)
        {
            Directory.CreateDirectory(directory);
            _autoTimer.Stop();
            List<string> lines = new List<string>();
            await Task.Delay(300);
            if (_all.Count == 0) throw new Exception("Demo data did not load before UI snapshot.");
            lines.Add("initial services=" + _all.Count + " visible=" + _visibleCount + " view=" + _view);

            CaptureForm(this, Path.Combine(directory, "01-running.png"));
            lines.Add("capture=01-running");

            _view = "all"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; ApplyFilter(false);
            await Task.Delay(220);
            CaptureForm(this, Path.Combine(directory, "02-all-services.png"));
            lines.Add("capture=02-all-services visible=" + _visibleCount);

            _searchBox.Query = "数据库";
            await Task.Delay(220);
            lines.Add("search='数据库' visible=" + _visibleCount + " first=" + (_visibleCount > 0 ? ServiceQuery.Apply(_all, _view, "数据库", _sortKeys[_sortIndex])[0].Name : ""));
            if (_visibleCount < 1) throw new Exception("Chinese search returned no results in UI.");
            CaptureForm(this, Path.Combine(directory, "03-search.png"));
            lines.Add("capture=03-search");

            _searchBox.Query = "";
            _view = "user"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; _list.ScrollToTop(); ApplyFilter(false);
            await Task.Delay(220);
            lines.Add("user-installed visible=" + _visibleCount);
            if (_visibleCount != 7) throw new Exception("User-installed filter count mismatch in UI.");
            CaptureForm(this, Path.Combine(directory, "03b-user-installed.png"));
            lines.Add("capture=03b-user-installed");

            _view = "system"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; _list.ScrollToTop(); ApplyFilter(false);
            await Task.Delay(180);
            lines.Add("system-services visible=" + _visibleCount);
            if (_visibleCount != 6) throw new Exception("System-services filter count mismatch in UI.");
            _view = "unknown"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; _list.ScrollToTop(); ApplyFilter(false);
            await Task.Delay(180);
            lines.Add("unknown-origin visible=" + _visibleCount);
            if (_visibleCount != 1) throw new Exception("Unknown-origin filter count mismatch in UI.");

            _view = "running"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; ApplyFilter(false);
            await Task.Delay(220);
            ServiceInfo vault = _all.FirstOrDefault(s => s.Name == "VaultDb");
            if (vault == null) throw new Exception("VaultDb missing from demo data.");
            _smokeAutoConfirm = true;
            await HandleActionAsync(vault, ServiceAction.Restart);
            await Task.Delay(260);
            _toast.Refresh();
            Refresh();
            CaptureForm(this, Path.Combine(directory, "04-after-restart.png"));
            lines.Add("capture=04-after-restart");

            OperationPlan dialogPlan = await Task.Run(delegate { return _backend.BuildPlan(_all.FirstOrDefault(s => s.Name == "VaultDb"), ServiceAction.Stop); });
            using (ModalDialog dialog = ModalDialog.CreateConfirm(dialogPlan))
            {
                Timer closeTimer = new Timer();
                closeTimer.Interval = 480;
                closeTimer.Tick += delegate
                {
                    closeTimer.Stop();
                    CaptureForm(dialog, Path.Combine(directory, "05-confirm-dialog.png"));
                    dialog.DialogResult = DialogResult.Cancel;
                    dialog.Close();
                };
                closeTimer.Start();
                _dialogOpen = true;
                try { dialog.ShowDialog(this); }
                finally { _dialogOpen = false; closeTimer.Dispose(); }
            }
            lines.Add("capture=05-confirm-dialog");

            // Exercise stop and start through the same action path.
            _smokeAutoConfirm = true;
            ServiceInfo currentVault = _all.FirstOrDefault(s => s.Name == "VaultDb");
            await HandleActionAsync(currentVault, ServiceAction.Stop);
            await Task.Delay(220);
            ServiceInfo stoppedVault = _all.FirstOrDefault(s => s.Name == "VaultDb");
            lines.Add("after-stop state=" + (stoppedVault == null ? "missing" : stoppedVault.StateLabel));
            if (stoppedVault == null || stoppedVault.State != ServiceState.Stopped) throw new Exception("Stop did not update UI state.");
            CaptureForm(this, Path.Combine(directory, "06-after-stop.png"));
            lines.Add("capture=06-after-stop");

            _toast.Visible = false;
            _toastTimer.Stop();
            ClientSize = new Size(Ui.D(990), Ui.D(650));
            WindowState = FormWindowState.Normal;
            _view = "user"; _sidebar.SelectedKey = _view; _summary.SelectedKey = _view; _list.ScrollToTop(); ApplyFilter(false);
            DoLayout();
            await Task.Delay(300);
            CaptureForm(this, Path.Combine(directory, "07-compact.png"));
            lines.Add("capture=07-compact client=" + ClientSize.Width + "x" + ClientSize.Height);
            lines.Add("github-link handle=GitHub " + _githubLink.HandleText + " address=" + _githubLink.AddressText + " url=" + _githubLink.ProjectUrl);
            lines.Add("github-link bounds=" + _githubLink.Bounds + " z=" + _canvas.Controls.GetChildIndex(_githubLink) + " dragZ=" + _canvas.Controls.GetChildIndex(_dragStrip) + " visible=" + _githubLink.Visible);
            if (_githubLink.Right > _windowButtons.Left || _githubLink.Left < 0) throw new Exception("GitHub link overlaps window controls or leaves the title bar.");

            lines.Add("tooltip-delay-ms=" + _list.TooltipDelayMilliseconds);
            if (_list.TooltipDelayMilliseconds < 1500) throw new Exception("Tooltip delay is shorter than expected.");
            _list.SimulateHoverForTest(0);
            await Task.Delay(450);
            bool tooltipEarly = _list.IsTooltipVisible;
            string stateAt450 = _list.TooltipDebugState;
            lines.Add("tooltip-visible-at-450ms=" + tooltipEarly + " pending=" + _list.IsTooltipPending);
            if (tooltipEarly) throw new Exception("Tooltip appeared before the configured hover delay. state=[" + stateAt450 + "]");
            if (!_list.IsTooltipPending) throw new Exception("Tooltip was not scheduled while the pointer rested on a row. state=[" + stateAt450 + "]");
            await Task.Delay(1500);
            bool tooltipVisible = _list.IsTooltipVisible;
            string stateAfter = _list.TooltipDebugState;
            lines.Add("tooltip-visible-after-delay=" + tooltipVisible);
            if (!tooltipVisible) throw new Exception("Tooltip did not appear after the configured hover delay. at450=[" + stateAt450 + "] after=[" + stateAfter + "]");
            CaptureForm(this, Path.Combine(directory, "08-tooltip.png"));
            _list.SimulateWheelForTest(-120);
            lines.Add("tooltip-after-wheel visible=" + _list.IsTooltipVisible + " pending=" + _list.IsTooltipPending);
            if (_list.IsTooltipVisible || _list.IsTooltipPending) throw new Exception("Tooltip remained visible or pending after scrolling.");
            _list.EndTooltipTest();

            DemoServiceBackend demo = _backend as DemoServiceBackend;
            if (demo != null) lines.Add("actionLog=" + string.Join(",", demo.GetActionLog().ToArray()));
            lines.Add("RESULT PASS");
            File.WriteAllLines(Path.Combine(directory, "ui-smoke.log"), lines.ToArray(), Encoding.UTF8);
            Close();
        }

        private void CaptureForm(Control control, string path)
        {
            control.Refresh();
            Form form = control as Form;
            if (form != null && form.IsHandleCreated)
            {
                using (Bitmap windowBitmap = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics graphics = Graphics.FromImage(windowBitmap))
                    {
                        IntPtr hdc = graphics.GetHdc();
                        bool captured = false;
                        try { captured = NativeMethods.PrintWindow(form.Handle, hdc, 2); }
                        finally { graphics.ReleaseHdc(hdc); }
                        if (captured)
                        {
                            windowBitmap.Save(path, ImageFormat.Png);
                            return;
                        }
                    }
                }
            }
            using (Bitmap bitmap = new Bitmap(control.Width, control.Height, PixelFormat.Format32bppArgb))
            {
                control.DrawToBitmap(bitmap, new Rectangle(0, 0, control.Width, control.Height));
                bitmap.Save(path, ImageFormat.Png);
            }
        }
    }
}
