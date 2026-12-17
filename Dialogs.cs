using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ServiceDeck
{
    public enum DialogKind
    {
        Info,
        Warning,
        Danger,
        Error
    }

    public sealed class ModalDialog : Form
    {
        private readonly string _titleText;
        private readonly string _messageText;
        private readonly List<string> _items;
        private readonly DialogKind _kind;
        private readonly bool _allowCancel;
        private readonly bool _primaryDanger;
        private readonly float _logicalWidth = 540f;
        private float _logicalHeight;
        private float _messageHeight;
        private float _contentBottom;
        private PillButton _primaryButton;
        private PillButton _cancelButton;

        private ModalDialog(string title, string message, List<string> items, string primaryText, ButtonStyle primaryStyle, bool allowCancel, DialogKind kind)
        {
            _titleText = title ?? "";
            _messageText = message ?? "";
            _items = items ?? new List<string>();
            _kind = kind;
            _allowCancel = allowCancel;
            _primaryDanger = primaryStyle == ButtonStyle.DangerSolid;
            AutoScaleMode = AutoScaleMode.None;
            Text = title ?? "服务管家";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            BackColor = Color.White;
            Font = Ui.Font(13f);
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            _primaryButton = new PillButton();
            _primaryButton.Text = primaryText ?? "确定";
            _primaryButton.Style = primaryStyle;
            _primaryButton.Icon = null;
            _primaryButton.SurfaceColor = Color.White;
            _primaryButton.BackColor = Color.White;
            _primaryButton.Click += delegate { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(_primaryButton);

            if (allowCancel)
            {
                _cancelButton = new PillButton();
                _cancelButton.Text = "取消";
                _cancelButton.Style = ButtonStyle.Secondary;
                _cancelButton.Icon = null;
                _cancelButton.SurfaceColor = Color.White;
                _cancelButton.BackColor = Color.White;
                _cancelButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(_cancelButton);
            }

            MeasureAndSize();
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

        private void MeasureAndSize()
        {
            float contentWidth = _logicalWidth - 88f - 30f;
            using (Graphics g = CreateGraphics())
            {
                _messageHeight = MeasureWrapped(g, _messageText, Ui.Font(13.5f), contentWidth);
                _contentBottom = 60f + _messageHeight;
                if (_items.Count > 0) _contentBottom += 14f + _items.Count * 36f;
            }
            float minHeight = _allowCancel ? 252f : 216f;
            _logicalHeight = Math.Max(minHeight, _contentBottom + 24f + 42f + 26f);
            ClientSize = new Size(Ui.D(_logicalWidth), Ui.D(_logicalHeight));
            DoLayout();
        }

        private void DoLayout()
        {
            Font buttonFont = Ui.Font(13.5f, FontStyle.Bold);
            float buttonY = _logicalHeight - 26f - 42f;
            using (Graphics g = CreateGraphics())
            {
                float pw = Math.Max(104f, Ui.Measure(g, _primaryButton.Text, buttonFont).Width + 42f);
                float x = _logicalWidth - 28f - pw;
                _primaryButton.Bounds = Ui.Rect(x, buttonY, pw, 42f);
                if (_cancelButton != null)
                {
                    float cw = Math.Max(86f, Ui.Measure(g, _cancelButton.Text, buttonFont).Width + 36f);
                    _cancelButton.Bounds = Ui.Rect(x - 10f - cw, buttonY, cw, 42f);
                }
            }
        }

        private static float MeasureWrapped(Graphics g, string text, Font font, float width)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            {
                format.FormatFlags &= ~StringFormatFlags.NoWrap;
                format.Trimming = StringTrimming.None;
                SizeF size = g.MeasureString(text, font, new SizeF(width, 3000f), format);
                return (float)Math.Ceiling(size.Height) + 2f;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && _allowCancel)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
            else if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.White);
            GraphicsState state = g.Save();
            try
            {
                g.ScaleTransform(Ui.Scale, Ui.Scale);
                float w = _logicalWidth, h = _logicalHeight;
                g.Clear(Color.White);
                Ui.DrawRound(g, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 18f, Color.FromArgb(222, 228, 238), 1f);

                Color soft, accent;
                IconKind icon;
                switch (_kind)
                {
                    case DialogKind.Danger:
                    case DialogKind.Error:
                        soft = Palette.RedSoft; accent = Palette.Red; icon = _kind == DialogKind.Error ? IconKind.Error : IconKind.Warning; break;
                    case DialogKind.Warning:
                        soft = Palette.AmberSoft; accent = Palette.Amber; icon = IconKind.Warning; break;
                    default:
                        soft = Palette.PrimarySoft; accent = Palette.Primary; icon = IconKind.Info; break;
                }
                RectangleF badge = new RectangleF(26f, 25f, 46f, 46f);
                Ui.FillRound(g, badge, 14f, soft);
                Icons.Draw(g, icon, new RectangleF(badge.X + 11f, badge.Y + 11f, 24f, 24f), accent, 2f);

                Ui.TextLeft(g, _titleText, Ui.Font(19.5f, FontStyle.Bold), Palette.Ink, 88f, 25f, w - 88f - 26f, 32f, true);

                float x = 88f, width = w - 88f - 30f;
                using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
                using (SolidBrush brush = new SolidBrush(Palette.Muted))
                {
                    format.FormatFlags &= ~StringFormatFlags.NoWrap;
                    format.Trimming = StringTrimming.None;
                    g.DrawString(_messageText, Ui.Font(13.5f), brush, new RectangleF(x, 61f, width, _messageHeight + 4f), format);
                }

                float y = 61f + _messageHeight + 14f;
                for (int i = 0; i < _items.Count; i++)
                {
                    RectangleF chip = new RectangleF(88f, y, w - 88f - 28f, 30f);
                    Ui.FillRound(g, chip, 9f, Color.FromArgb(247, 249, 252));
                    Ui.DrawRound(g, chip, 9f, Color.FromArgb(234, 238, 246), 1f);
                    using (SolidBrush dot = new SolidBrush(i == _items.Count - 1 && _items[i].StartsWith("另有", StringComparison.Ordinal) ? Palette.Subtle : accent))
                    {
                        g.FillEllipse(dot, chip.X + 12f, chip.Y + 12f, 6f, 6f);
                    }
                    Ui.TextLeft(g, _items[i], Ui.Font(12.3f, FontStyle.Bold), Palette.InkSoft, chip.X + 26f, chip.Y, chip.Width - 36f, chip.Height, true);
                    y += 36f;
                }

                Ui.FillRound(g, new RectangleF(28f, h - 78f, w - 56f, 1f), 0.5f, Color.FromArgb(234, 238, 246));
            }
            finally { g.Restore(state); }
        }

        public static bool Confirm(Form owner, OperationPlan plan)
        {
            using (ModalDialog dialog = CreateConfirm(plan))
            {
                return dialog.ShowDialog(owner) == DialogResult.OK;
            }
        }

        public static ModalDialog CreateConfirm(OperationPlan plan)
        {
            if (plan == null || plan.Target == null) throw new ArgumentNullException("plan");
            string name = plan.Target.DisplayName;
            List<string> items = new List<string>();
            string title, message, primaryText;
            ButtonStyle primaryStyle;
            DialogKind kind;

            if (plan.Action == ServiceAction.Start)
            {
                kind = plan.IsCritical ? DialogKind.Warning : DialogKind.Info;
                title = "同时启动依赖服务？";
                message = "启动「" + name + "」前，需要先启动 " + plan.StoppedDependencies.Count + " 个它依赖的服务。";
                AddItems(items, plan.StoppedDependencies, "依赖服务", "另有");
                primaryText = "全部启动";
                primaryStyle = ButtonStyle.Primary;
            }
            else if (plan.Action == ServiceAction.Stop)
            {
                bool deps = plan.RunningDependents.Count > 0;
                kind = plan.IsCritical ? DialogKind.Danger : (deps ? DialogKind.Warning : DialogKind.Info);
                title = plan.IsCritical ? (deps ? "停止核心服务及其依赖项？" : "停止核心系统服务？") : "停止服务及其依赖项？";
                message = "";
                if (plan.IsCritical) message += "「" + name + "」是 Windows 核心服务，停止后可能导致桌面、网络或系统功能异常。\n\n";
                if (deps) message += "停止「" + name + "」前，需要先停止 " + plan.RunningDependents.Count + " 个依赖它的服务。操作完成后，这些依赖服务不会自动恢复。";
                else message += "确定要停止「" + name + "」吗？依赖此服务的功能将立即不可用。";
                AddItems(items, plan.RunningDependents, "依赖服务", "另有");
                primaryText = deps ? "确认停止" : "仍要停止";
                primaryStyle = ButtonStyle.DangerSolid;
            }
            else
            {
                bool deps = plan.RunningDependents.Count > 0;
                kind = plan.IsCritical ? DialogKind.Danger : (deps ? DialogKind.Warning : DialogKind.Info);
                title = plan.IsCritical ? "重启核心系统服务？" : (deps ? "重启服务及依赖项？" : "重启服务？");
                message = "";
                if (plan.IsCritical) message += "「" + name + "」是 Windows 核心服务，重启期间或重启失败时可能导致桌面、网络或系统功能异常。\n\n";
                message += "将先停止「" + name + "」，再重新启动它";
                if (deps) message += "，并同步重启 " + plan.RunningDependents.Count + " 个依赖它的服务。相关功能会短暂不可用。";
                else message += "。相关功能会短暂不可用。";
                AddItems(items, plan.RunningDependents, "依赖服务", "另有");
                primaryText = "确认重启";
                primaryStyle = ButtonStyle.Primary;
            }

            return new ModalDialog(title, message, items, primaryText, primaryStyle, true, kind);
        }

        private static void AddItems(List<string> items, List<ServiceInfo> services, string kindLabel, string morePrefix)
        {
            if (services == null || services.Count == 0) return;
            int shown = Math.Min(4, services.Count);
            for (int i = 0; i < shown; i++)
            {
                items.Add(services[i].DisplayName + "  ·  " + services[i].Name);
            }
            if (services.Count > shown)
            {
                items.Add(morePrefix + " " + (services.Count - shown) + " 个" + kindLabel);
            }
        }

        public static void Alert(Form owner, string title, string message, List<string> steps, DialogKind kind)
        {
            string primary = kind == DialogKind.Error ? "知道了" : "确定";
            ButtonStyle style = kind == DialogKind.Danger || kind == DialogKind.Error ? ButtonStyle.DangerSolid : ButtonStyle.Primary;
            using (ModalDialog dialog = new ModalDialog(title, message, steps, primary, style, false, kind))
            {
                dialog.ShowDialog(owner);
            }
        }
    }
}
