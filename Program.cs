using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace ServiceDeck
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool demo = false;
            bool readOnly = false;
            string smokeDirectory = null;
            string captureDirectory = null;
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i] ?? "";
                if (string.Equals(arg, "--demo", StringComparison.OrdinalIgnoreCase)) demo = true;
                else if (string.Equals(arg, "--readonly", StringComparison.OrdinalIgnoreCase)) readOnly = true;
                else if (arg.StartsWith("--ui-smoke=", StringComparison.OrdinalIgnoreCase))
                {
                    smokeDirectory = arg.Substring("--ui-smoke=".Length).Trim('"');
                    demo = smokeDirectory.Length > 0;
                }
                else if (arg.StartsWith("--ui-capture=", StringComparison.OrdinalIgnoreCase))
                {
                    captureDirectory = arg.Substring("--ui-capture=".Length).Trim('"');
                }
            }
            Trace(smokeDirectory, "args=" + string.Join(" ", args));

            bool admin = IsAdministrator();
            Trace(smokeDirectory, "admin=" + admin + " demo=" + demo + " readonly=" + readOnly);
            if (!demo && !readOnly && !admin)
            {
                try
                {
                    ProcessStartInfo start = new ProcessStartInfo();
                    start.FileName = Application.ExecutablePath;
                    start.Arguments = "--elevated";
                    start.UseShellExecute = true;
                    start.Verb = "runas";
                    start.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                    Process.Start(start);
                    return;
                }
                catch (System.ComponentModel.Win32Exception ex)
                {
                    if (ex.NativeErrorCode != 1223)
                    {
                        MessageBox.Show("无法启动服务管家：\n" + ex.Message + "\n\n请确认系统允许以管理员身份运行本程序。", "服务管家", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("无法启动服务管家：\n" + ex.Message, "服务管家", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            try
            {
                Trace(smokeDirectory, "before DPI");
                NativeMethods.SetProcessDPIAware();
                Ui.Init();
                Trace(smokeDirectory, "ui scale=" + Ui.Scale);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    Trace(smokeDirectory, "THREAD EXCEPTION " + e.Exception);
                    if (string.IsNullOrEmpty(smokeDirectory) && string.IsNullOrEmpty(captureDirectory)) MessageBox.Show("服务管家遇到未处理的错误：\n" + e.Exception.Message, "服务管家", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                IServiceBackend backend = demo ? (IServiceBackend)new DemoServiceBackend() : new WindowsServiceBackend();
                Trace(smokeDirectory, "before Run");
                Application.Run(new MainForm(backend, demo, admin, smokeDirectory, captureDirectory));
                Trace(smokeDirectory, "after Run");
            }
            catch (Exception ex)
            {
                Trace(smokeDirectory, "FATAL " + ex);
                MessageBox.Show("服务管家遇到未处理的错误：\n" + ex.Message, "服务管家", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void Trace(string smokeDirectory, string message)
        {
            if (string.IsNullOrEmpty(smokeDirectory)) return;
            try { File.AppendAllText(smokeDirectory + ".startup.log", DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine, Encoding.UTF8); }
            catch { }
        }

        private static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }
    }
}
