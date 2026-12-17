using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace ServiceDeck
{
    public enum ServiceState
    {
        Running,
        Stopped,
        Starting,
        Stopping,
        Paused,
        Unknown
    }

    public enum StartKind
    {
        Auto,
        AutoDelayed,
        Manual,
        Disabled,
        Boot,
        System,
        Unknown
    }

    public enum ServiceAction
    {
        Start,
        Stop,
        Restart
    }

    public enum ServiceOrigin
    {
        System,
        UserInstalled,
        Unknown
    }

    public class ServiceInfo
    {
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string Account { get; set; }
        public string BinaryPath { get; set; }
        public ServiceState State { get; set; }
        public StartKind StartKind { get; set; }
        public ServiceOrigin Origin { get; set; }
        public string OriginReason { get; set; }
        public int Pid { get; set; }
        public bool IsCritical { get; set; }
        public bool CanStop { get; set; }

        public bool IsActive
        {
            get { return State == ServiceState.Running || State == ServiceState.Paused; }
        }

        public string StateLabel
        {
            get
            {
                switch (State)
                {
                    case ServiceState.Running: return "运行中";
                    case ServiceState.Stopped: return "已停止";
                    case ServiceState.Starting: return "正在启动";
                    case ServiceState.Stopping: return "正在停止";
                    case ServiceState.Paused: return "已暂停";
                    default: return "未知";
                }
            }
        }

        public string StartKindLabel
        {
            get
            {
                switch (StartKind)
                {
                    case StartKind.Auto: return "自动启动";
                    case StartKind.AutoDelayed: return "延迟启动";
                    case StartKind.Manual: return "手动启动";
                    case StartKind.Disabled: return "已禁用";
                    case StartKind.Boot: return "引导启动";
                    case StartKind.System: return "系统启动";
                    default: return "未知方式";
                }
            }
        }

        public string OriginLabel
        {
            get
            {
                switch (Origin)
                {
                    case ServiceOrigin.System: return "Windows 系统";
                    case ServiceOrigin.UserInstalled: return "用户安装";
                    default: return "来源待确认";
                }
            }
        }

        public ServiceInfo Clone()
        {
            return (ServiceInfo)MemberwiseClone();
        }
    }

    public class OperationPlan
    {
        public ServiceAction Action { get; set; }
        public ServiceInfo Target { get; set; }
        public List<ServiceInfo> RunningDependents { get; set; }
        public List<ServiceInfo> StoppedDependencies { get; set; }
        public bool IsCritical { get; set; }
        public bool IsNoOp { get; set; }
        public string NoOpMessage { get; set; }
        public bool RequiresConfirmation { get; set; }

        public OperationPlan()
        {
            RunningDependents = new List<ServiceInfo>();
            StoppedDependencies = new List<ServiceInfo>();
        }
    }

    public class OperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string Detail { get; set; }
        public List<string> Steps { get; set; }

        public OperationResult()
        {
            Steps = new List<string>();
        }
    }

    public interface IServiceBackend
    {
        List<ServiceInfo> GetServices();
        OperationPlan BuildPlan(ServiceInfo target, ServiceAction action);
        OperationResult Execute(OperationPlan plan);
    }

    /// <summary>Search, view filtering and sorting used by the desktop UI and unit tests.</summary>
    public static class ServiceQuery
    {
        public static List<ServiceInfo> Apply(IEnumerable<ServiceInfo> source, string view, string search, string sort)
        {
            IEnumerable<ServiceInfo> query = source ?? new List<ServiceInfo>();
            if (!string.IsNullOrEmpty(view))
            {
                switch (view)
                {
                    case "running": query = query.Where(s => s.State == ServiceState.Running || s.State == ServiceState.Paused); break;
                    case "stopped": query = query.Where(s => s.State == ServiceState.Stopped); break;
                    case "auto": query = query.Where(s => s.StartKind == StartKind.Auto || s.StartKind == StartKind.AutoDelayed); break;
                    case "manual": query = query.Where(s => s.StartKind == StartKind.Manual); break;
                    case "disabled": query = query.Where(s => s.StartKind == StartKind.Disabled); break;
                    case "system": query = query.Where(s => s.Origin == ServiceOrigin.System); break;
                    case "user": query = query.Where(s => s.Origin == ServiceOrigin.UserInstalled); break;
                    case "unknown": query = query.Where(s => s.Origin == ServiceOrigin.Unknown); break;
                }
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string[] terms = search.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                query = query.Where(delegate(ServiceInfo s)
                {
                    string haystack = ((s.Name ?? "") + " " + (s.DisplayName ?? "") + " " + (s.Description ?? "") + " " + (s.Account ?? "") + " " + (s.OriginLabel ?? "") + " " + (s.OriginReason ?? "")).ToLowerInvariant();
                    for (int i = 0; i < terms.Length; i++)
                    {
                        if (haystack.IndexOf(terms[i].ToLowerInvariant(), StringComparison.Ordinal) < 0) return false;
                    }
                    return true;
                });
            }

            List<ServiceInfo> result = query.ToList();
            StringComparer ci = StringComparer.Create(CultureInfo.GetCultureInfo("zh-CN"), true);
            Comparison<ServiceInfo> comparison;
            switch (sort)
            {
                case "service":
                    comparison = delegate(ServiceInfo a, ServiceInfo b)
                    {
                        int c = ci.Compare(a.Name, b.Name);
                        return c != 0 ? c : ci.Compare(a.DisplayName, b.DisplayName);
                    };
                    break;
                case "status":
                    comparison = delegate(ServiceInfo a, ServiceInfo b)
                    {
                        int c = StateRank(a.State).CompareTo(StateRank(b.State));
                        return c != 0 ? c : ci.Compare(a.DisplayName, b.DisplayName);
                    };
                    break;
                case "startup":
                    comparison = delegate(ServiceInfo a, ServiceInfo b)
                    {
                        int c = StartupRank(a.StartKind).CompareTo(StartupRank(b.StartKind));
                        return c != 0 ? c : ci.Compare(a.DisplayName, b.DisplayName);
                    };
                    break;
                default:
                    comparison = delegate(ServiceInfo a, ServiceInfo b)
                    {
                        int c = ci.Compare(a.DisplayName, b.DisplayName);
                        return c != 0 ? c : StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
                    };
                    break;
            }
            result.Sort(comparison);
            return result;
        }

        private static int StateRank(ServiceState state)
        {
            switch (state)
            {
                case ServiceState.Running: return 0;
                case ServiceState.Paused: return 1;
                case ServiceState.Starting: return 2;
                case ServiceState.Stopping: return 3;
                case ServiceState.Stopped: return 4;
                default: return 5;
            }
        }

        private static int StartupRank(StartKind kind)
        {
            switch (kind)
            {
                case StartKind.Auto: return 0;
                case StartKind.AutoDelayed: return 1;
                case StartKind.Manual: return 2;
                case StartKind.Disabled: return 3;
                case StartKind.Boot: return 4;
                case StartKind.System: return 5;
                default: return 6;
            }
        }
    }

    public class ServiceOperationException : Exception
    {
        public ServiceOperationException(string message) : base(message) { }
        public ServiceOperationException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Classifies a service by where its executable lives and its publisher metadata.
    /// This is a transparent origin heuristic, not a cryptographic signature check.
    /// </summary>
    public static class ServiceOriginClassifier
    {
        public static string NormalizeExecutablePath(string binaryPath)
        {
            if (string.IsNullOrWhiteSpace(binaryPath)) return "";
            string raw = binaryPath.Trim();
            if (raw.StartsWith("\"", StringComparison.Ordinal))
            {
                int end = raw.IndexOf('"', 1);
                raw = end > 1 ? raw.Substring(1, end - 1) : raw.Trim('"');
            }
            else
            {
                raw = TrimUnquotedExecutable(raw);
            }
            raw = raw.Trim().Trim('"');
            if (raw.StartsWith(@"\??\", StringComparison.Ordinal)) raw = raw.Substring(4);
            string windows = GetWindowsDirectory();
            if (raw.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase))
                raw = Path.Combine(windows, raw.Substring(@"\SystemRoot\".Length));
            else if (raw.StartsWith(@"SystemRoot\", StringComparison.OrdinalIgnoreCase))
                raw = Path.Combine(windows, raw.Substring(@"SystemRoot\".Length));
            raw = Environment.ExpandEnvironmentVariables(raw);
            if (raw.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith(@"SysWOW64\", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith(@"System32/", StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith(@"SysWOW64/", StringComparison.OrdinalIgnoreCase))
            {
                raw = Path.Combine(windows, raw);
            }
            try { return Path.GetFullPath(raw); }
            catch { return raw; }
        }

        private static string TrimUnquotedExecutable(string text)
        {
            string expanded = Environment.ExpandEnvironmentVariables(text).Trim();
            for (int i = 0; i <= expanded.Length - 4; i++)
            {
                if (expanded[i] != '.') continue;
                if (string.Compare(expanded, i + 1, "exe", 0, 3, StringComparison.OrdinalIgnoreCase) == 0 ||
                    string.Compare(expanded, i + 1, "com", 0, 3, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    int end = i + 4;
                    if (end >= expanded.Length || char.IsWhiteSpace(expanded[end]) || expanded[end] == '"')
                        return expanded.Substring(0, end).Trim('"');
                }
            }
            int space = expanded.IndexOfAny(new[] { ' ', '\t' });
            return (space > 0 ? expanded.Substring(0, space) : expanded).Trim('"');
        }

        public static ServiceOrigin Classify(string executablePath, string company, string product, bool exists, out string reason)
        {
            string path = executablePath ?? "";
            string windows = GetWindowsDirectory();
            string companyText = (company ?? "").Trim();
            string productText = (product ?? "").Trim();
            bool isMicrosoft = ContainsMicrosoft(companyText) || ContainsMicrosoft(productText);

            if (path.Length == 0 || !Path.IsPathRooted(path))
            {
                reason = "没有读取到有效的可执行文件路径。";
                return ServiceOrigin.Unknown;
            }

            if (IsUnder(path, windows))
            {
                if (isMicrosoft)
                {
                    reason = "可执行文件位于 Windows 目录，发布者为 Microsoft。";
                    return ServiceOrigin.System;
                }
                if (companyText.Length > 0)
                {
                    reason = "可执行文件位于 Windows 目录，但发布者为 " + companyText + "（非 Microsoft）。";
                    return ServiceOrigin.UserInstalled;
                }
                if (productText.IndexOf("OpenSSH for Windows", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    reason = "OpenSSH for Windows 是 Windows 提供的可选系统功能。";
                    return ServiceOrigin.System;
                }
                if (path.IndexOf(@"\DriverStore\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    reason = "位于 DriverStore 且缺少 Microsoft 发布者信息，按第三方驱动服务归类。";
                    return ServiceOrigin.UserInstalled;
                }
                reason = exists
                    ? "可执行文件位于 Windows 目录，但缺少发布者和产品信息，来源待确认。"
                    : "可执行文件位于 Windows 目录但当前不可访问，来源待确认。";
                return ServiceOrigin.Unknown;
            }

            if (isMicrosoft && IsInManagedSystemDirectory(path))
            {
                reason = "位于 Windows 系统组件目录，并且发布者为 Microsoft。";
                return ServiceOrigin.System;
            }
            if (isMicrosoft)
            {
                reason = "位于 Windows 目录之外，属于单独安装的 Microsoft 应用组件或工具。";
                return ServiceOrigin.UserInstalled;
            }
            if (companyText.Length > 0)
            {
                reason = "位于 Windows 目录之外，发布者为 " + companyText + "。";
                return ServiceOrigin.UserInstalled;
            }
            reason = exists
                ? "位于 Windows 目录之外，属于第三方软件、驱动或工具安装的服务。"
                : "位于 Windows 目录之外（安装目录中的可执行文件当前不可访问）。";
            return ServiceOrigin.UserInstalled;
        }

        private static bool ContainsMicrosoft(string value)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetWindowsDirectory()
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
        }

        private static bool IsUnder(string path, string directory)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(directory)) return false;
            string normalizedPath, normalizedDirectory;
            try
            {
                normalizedPath = Path.GetFullPath(path);
                normalizedDirectory = Path.GetFullPath(directory);
            }
            catch
            {
                normalizedPath = path;
                normalizedDirectory = directory;
            }
            if (string.Equals(normalizedPath, normalizedDirectory, StringComparison.OrdinalIgnoreCase)) return true;
            if (!normalizedDirectory.EndsWith("\\", StringComparison.Ordinal)) normalizedDirectory += "\\";
            return normalizedPath.StartsWith(normalizedDirectory, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInManagedSystemDirectory(string path)
        {
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string[] directories =
            {
                Path.Combine(programData, @"Microsoft\Windows Defender"),
                Path.Combine(programFiles, @"Windows Defender"),
                Path.Combine(programFiles, @"Windows Defender Advanced Threat Protection"),
                Path.Combine(programFilesX86, @"Windows Defender"),
                Path.Combine(programFiles, @"Microsoft Defender"),
                Path.Combine(programFiles, @"Windows Media Player"),
                Path.Combine(programFiles, @"WSL")
            };
            for (int i = 0; i < directories.Length; i++)
            {
                if (directories[i].Length > 0 && IsUnder(path, directories[i])) return true;
            }
            return false;
        }
    }

    /// <summary>Real Windows service backend. Works with the local machine only.</summary>
    public sealed class WindowsServiceBackend : IServiceBackend
    {
        private static readonly HashSet<string> CriticalServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RpcSs", "DcomLaunch", "gpsvc", "SamSs", "EventLog", "Power", "PlugPlay", "LSM",
            "BrokerInfrastructure", "StateRepository", "SystemEventsBroker", "UserManager",
            "ProfSvc", "CoreMessagingRegistrar", "WinDefend", "SecurityHealthService"
        };

        private sealed class BinaryIdentity
        {
            public string Company;
            public string Product;
            public bool Exists;
        }

        private readonly Dictionary<string, BinaryIdentity> _binaryCache = new Dictionary<string, BinaryIdentity>(StringComparer.OrdinalIgnoreCase);

        public List<ServiceInfo> GetServices()
        {
            ServiceController[] controllers = ServiceController.GetServices();
            Dictionary<string, ServiceInfo> map = new Dictionary<string, ServiceInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (ServiceController controller in controllers)
            {
                try
                {
                    using (controller)
                    {
                        ServiceInfo info = ReadService(controller);
                        if (info != null) map[info.Name] = info;
                    }
                }
                catch
                {
                    // A single protected service must not hide the rest of the system service list.
                }
            }
            return map.Values.OrderBy(s => s.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private ServiceInfo ReadService(ServiceController controller)
        {
            string name = controller.ServiceName;
            if (string.IsNullOrEmpty(name)) return null;

            NativeServiceData native = NativeServiceQuery.Read(name);
            ServiceState state = native.HasStatus ? MapState(native.StateCode) : MapState(controller.Status);
            string display = Safe(() => controller.DisplayName, "");
            if (string.IsNullOrWhiteSpace(display)) display = native.DisplayName;
            display = ResolveIndirect(display);
            if (string.IsNullOrWhiteSpace(display)) display = name;

            string description = ReadDescription(name);
            description = ResolveIndirect(description);
            description = Regex.Replace(description ?? "", @"\s+", " ").Trim();
            if (description.Length > 600) description = description.Substring(0, 597) + "…";
            if (description.Length == 0) description = "Windows 后台服务，登录身份为 " + (native.Account ?? "LocalSystem") + "。";

            StartKind startKind = ToStartKind(native.StartType, ReadDelayedAutoStart(name));
            ServiceInfo info = new ServiceInfo();
            info.Name = name;
            info.DisplayName = display;
            info.Description = description;
            info.Account = string.IsNullOrWhiteSpace(native.Account) ? "LocalSystem" : native.Account;
            info.BinaryPath = native.BinaryPath ?? "";
            info.State = state;
            info.StartKind = startKind;
            info.Pid = (state == ServiceState.Stopped || state == ServiceState.Unknown) ? 0 : native.Pid;
            info.IsCritical = CriticalServices.Contains(name);
            info.CanStop = state != ServiceState.Running || Safe(() => controller.CanStop, true);
            ClassifyOrigin(info, native.BinaryPath);
            return info;
        }

        private void ClassifyOrigin(ServiceInfo info, string rawBinaryPath)
        {
            string executable = ServiceOriginClassifier.NormalizeExecutablePath(rawBinaryPath);
            BinaryIdentity identity = GetBinaryIdentity(executable);
            string reason;
            info.Origin = ServiceOriginClassifier.Classify(executable, identity.Company, identity.Product, identity.Exists, out reason);
            info.OriginReason = reason;
        }

        private BinaryIdentity GetBinaryIdentity(string executable)
        {
            if (string.IsNullOrEmpty(executable)) return new BinaryIdentity();
            lock (_binaryCache)
            {
                BinaryIdentity cached;
                if (_binaryCache.TryGetValue(executable, out cached)) return cached;
            }
            BinaryIdentity identity = new BinaryIdentity();
            try
            {
                identity.Exists = File.Exists(executable);
                if (identity.Exists)
                {
                    FileVersionInfo version = FileVersionInfo.GetVersionInfo(executable);
                    identity.Company = (version.CompanyName ?? "").Trim();
                    if (identity.Company.Length == 0 && !string.IsNullOrEmpty(version.LegalCopyright) &&
                        version.LegalCopyright.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        identity.Company = "Microsoft Corporation";
                    }
                    identity.Product = (version.ProductName ?? "").Trim();
                }
            }
            catch { }
            lock (_binaryCache) { _binaryCache[executable] = identity; }
            return identity;
        }

        private static T Safe<T>(Func<T> getter, T fallback)
        {
            try { return getter(); }
            catch { return fallback; }
        }

        private static string ReadDescription(string name)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name))
                {
                    if (key == null) return "";
                    object value = key.GetValue("Description");
                    return value == null ? "" : Convert.ToString(value);
                }
            }
            catch { return ""; }
        }

        private static bool ReadDelayedAutoStart(string name)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name))
                {
                    if (key == null) return false;
                    object value = key.GetValue("DelayedAutostart");
                    return value != null && Convert.ToInt32(value) == 1;
                }
            }
            catch { return false; }
        }

        private static StartKind ToStartKind(uint startType, bool delayed)
        {
            switch (startType)
            {
                case 0: return StartKind.Boot;
                case 1: return StartKind.System;
                case 2: return delayed ? StartKind.AutoDelayed : StartKind.Auto;
                case 3: return StartKind.Manual;
                case 4: return StartKind.Disabled;
                default: return StartKind.Unknown;
            }
        }

        private static ServiceState MapState(uint code)
        {
            switch (code)
            {
                case 1: return ServiceState.Stopped;
                case 2: return ServiceState.Starting;
                case 3: return ServiceState.Stopping;
                case 4: return ServiceState.Running;
                case 5: return ServiceState.Starting;
                case 6: return ServiceState.Stopping;
                case 7: return ServiceState.Paused;
                default: return ServiceState.Unknown;
            }
        }

        private static ServiceState MapState(ServiceControllerStatus status)
        {
            switch (status)
            {
                case ServiceControllerStatus.Running: return ServiceState.Running;
                case ServiceControllerStatus.Stopped: return ServiceState.Stopped;
                case ServiceControllerStatus.StartPending: return ServiceState.Starting;
                case ServiceControllerStatus.StopPending: return ServiceState.Stopping;
                case ServiceControllerStatus.Paused: return ServiceState.Paused;
                case ServiceControllerStatus.PausePending: return ServiceState.Stopping;
                case ServiceControllerStatus.ContinuePending: return ServiceState.Starting;
                default: return ServiceState.Unknown;
            }
        }

        private static string ResolveIndirect(string value)
        {
            if (string.IsNullOrEmpty(value) || !value.StartsWith("@", StringComparison.Ordinal)) return value ?? "";
            try
            {
                StringBuilder buffer = new StringBuilder(2048);
                int hr = NativeMethods.SHLoadIndirectString(value, buffer, buffer.Capacity, IntPtr.Zero);
                string resolved = buffer.ToString();
                return hr == 0 && resolved.Length > 0 ? resolved : value;
            }
            catch { return value; }
        }

        public OperationPlan BuildPlan(ServiceInfo target, ServiceAction action)
        {
            if (target == null) throw new ServiceOperationException("未选择服务。");
            List<ServiceInfo> all = GetServices();
            ServiceInfo live = all.FirstOrDefault(s => string.Equals(s.Name, target.Name, StringComparison.OrdinalIgnoreCase));
            if (live == null) throw new ServiceOperationException("服务「" + target.DisplayName + "」不存在，可能已被卸载。");
            Dictionary<string, ServiceInfo> map = all.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);

            OperationPlan plan = new OperationPlan();
            plan.Target = live;
            plan.Action = action;
            plan.IsCritical = live.IsCritical;

            bool active = live.IsActive;
            if (action == ServiceAction.Stop)
            {
                if (!active)
                {
                    plan.IsNoOp = true;
                    plan.NoOpMessage = "「" + live.DisplayName + "」已经停止。";
                    return plan;
                }
                using (ServiceController controller = new ServiceController(live.Name))
                {
                    CollectRunningDependents(controller, new HashSet<string>(StringComparer.OrdinalIgnoreCase), new HashSet<string>(StringComparer.OrdinalIgnoreCase), plan.RunningDependents, map);
                }
            }
            else if (action == ServiceAction.Restart)
            {
                if (!active)
                {
                    plan.Action = ServiceAction.Start;
                    action = ServiceAction.Start;
                }
                else
                {
                    using (ServiceController controller = new ServiceController(live.Name))
                    {
                        CollectRunningDependents(controller, new HashSet<string>(StringComparer.OrdinalIgnoreCase), new HashSet<string>(StringComparer.OrdinalIgnoreCase), plan.RunningDependents, map);
                    }
                }
            }

            if (action == ServiceAction.Start)
            {
                if (live.State == ServiceState.Running)
                {
                    plan.IsNoOp = true;
                    plan.NoOpMessage = "「" + live.DisplayName + "」已经在运行。";
                    return plan;
                }
                using (ServiceController controller = new ServiceController(live.Name))
                {
                    CollectStoppedDependencies(controller, new HashSet<string>(StringComparer.OrdinalIgnoreCase), plan.StoppedDependencies, map);
                }
            }

            plan.RequiresConfirmation = plan.IsCritical || plan.RunningDependents.Count > 0 || plan.StoppedDependencies.Count > 0;
            return plan;
        }

        private static bool IsWin32Service(ServiceController controller)
        {
            try
            {
                return (controller.ServiceType & ServiceType.Win32OwnProcess) == ServiceType.Win32OwnProcess
                    || (controller.ServiceType & ServiceType.Win32ShareProcess) == ServiceType.Win32ShareProcess
                    || (controller.ServiceType & ServiceType.InteractiveProcess) == ServiceType.InteractiveProcess;
            }
            catch { return false; }
        }

        private static void CollectRunningDependents(ServiceController parent, HashSet<string> visiting, HashSet<string> added, List<ServiceInfo> stopOrder, Dictionary<string, ServiceInfo> map)
        {
            if (!visiting.Add(parent.ServiceName)) return;
            ServiceController[] dependents;
            try { dependents = parent.DependentServices; }
            catch (Exception ex) { throw new ServiceOperationException("读取「" + parent.ServiceName + "」的依赖关系失败：" + ex.Message, ex); }

            foreach (ServiceController dependent in dependents)
            {
                using (dependent)
                {
                    if (!IsWin32Service(dependent)) continue;
                    string name = dependent.ServiceName;
                    if (string.Equals(name, parent.ServiceName, StringComparison.OrdinalIgnoreCase)) continue;
                    dependent.Refresh();
                    if (dependent.Status == ServiceControllerStatus.Stopped) continue;
                    CollectRunningDependents(dependent, visiting, added, stopOrder, map);
                    if (added.Add(name))
                    {
                        ServiceInfo info;
                        if (map.TryGetValue(name, out info)) stopOrder.Add(info);
                        else stopOrder.Add(new ServiceInfo { Name = name, DisplayName = dependent.DisplayName, State = ServiceState.Running });
                    }
                }
            }
            visiting.Remove(parent.ServiceName);
        }

        private static void CollectStoppedDependencies(ServiceController parent, HashSet<string> visited, List<ServiceInfo> startOrder, Dictionary<string, ServiceInfo> map)
        {
            ServiceController[] dependencies;
            try { dependencies = parent.ServicesDependedOn; }
            catch (Exception ex) { throw new ServiceOperationException("读取「" + parent.ServiceName + "」依赖的服务失败：" + ex.Message, ex); }

            foreach (ServiceController dependency in dependencies)
            {
                using (dependency)
                {
                    if (!IsWin32Service(dependency)) continue;
                    string name = dependency.ServiceName;
                    if (string.Equals(name, parent.ServiceName, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!visited.Add(name)) continue;
                    dependency.Refresh();
                    if (dependency.Status == ServiceControllerStatus.Running) continue;
                    CollectStoppedDependencies(dependency, visited, startOrder, map);
                    ServiceInfo info;
                    if (map.TryGetValue(name, out info)) startOrder.Add(info);
                    else startOrder.Add(new ServiceInfo { Name = name, DisplayName = dependency.DisplayName, State = ServiceState.Stopped });
                }
            }
        }

        public OperationResult Execute(OperationPlan plan)
        {
            OperationResult result = new OperationResult();
            result.Success = false;
            if (plan == null || plan.Target == null) { result.Message = "没有可执行的操作。"; return result; }
            if (plan.IsNoOp)
            {
                result.Success = true;
                result.Message = plan.NoOpMessage ?? "服务状态未发生变化。";
                return result;
            }

            string targetName = plan.Target.DisplayName;
            int dependents = plan.RunningDependents.Count;
            try
            {
                if (plan.Action == ServiceAction.Start)
                {
                    foreach (ServiceInfo dependency in plan.StoppedDependencies)
                    {
                        result.Steps.Add("启动依赖服务：" + dependency.DisplayName);
                        StartAndWait(dependency.Name);
                    }
                    result.Steps.Add("启动目标服务：" + targetName);
                    StartAndWait(plan.Target.Name);
                    result.Success = true;
                    result.Message = "已启动「" + targetName + "」" + (plan.StoppedDependencies.Count > 0 ? "，并启动 " + plan.StoppedDependencies.Count + " 个依赖服务" : "");
                }
                else if (plan.Action == ServiceAction.Stop)
                {
                    foreach (ServiceInfo dependent in plan.RunningDependents)
                    {
                        result.Steps.Add("停止依赖服务：" + dependent.DisplayName);
                        StopAndWait(dependent.Name);
                    }
                    result.Steps.Add("停止目标服务：" + targetName);
                    StopAndWait(plan.Target.Name);
                    result.Success = true;
                    result.Message = "已停止「" + targetName + "」" + (dependents > 0 ? "及 " + dependents + " 个依赖服务" : "");
                }
                else if (plan.Action == ServiceAction.Restart)
                {
                    foreach (ServiceInfo dependent in plan.RunningDependents)
                    {
                        result.Steps.Add("停止依赖服务：" + dependent.DisplayName);
                        StopAndWait(dependent.Name);
                    }
                    if (plan.Target.State != ServiceState.Stopped)
                    {
                        result.Steps.Add("停止目标服务：" + targetName);
                        StopAndWait(plan.Target.Name);
                    }
                    result.Steps.Add("启动目标服务：" + targetName);
                    StartAndWait(plan.Target.Name);

                    for (int i = plan.RunningDependents.Count - 1; i >= 0; i--)
                    {
                        ServiceInfo dependent = plan.RunningDependents[i];
                        result.Steps.Add("恢复依赖服务：" + dependent.DisplayName);
                        StartAndWait(dependent.Name);
                    }
                    result.Success = true;
                    result.Message = "已重启「" + targetName + "」" + (dependents > 0 ? "，并恢复 " + dependents + " 个依赖服务" : "");
                }
                else
                {
                    result.Message = "不支持的操作。";
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = (plan.Action == ServiceAction.Restart ? "重启" : plan.Action == ServiceAction.Stop ? "停止" : "启动") + "「" + targetName + "」未完成";
                result.Detail = FriendlyError(ex);
            }
            return result;
        }

        private static void StartAndWait(string serviceName)
        {
            using (ServiceController controller = new ServiceController(serviceName))
            {
                controller.Refresh();
                if (controller.Status == ServiceControllerStatus.Running) return;
                if (controller.Status == ServiceControllerStatus.StartPending || controller.Status == ServiceControllerStatus.ContinuePending)
                {
                    WaitFor(controller, ServiceControllerStatus.Running, 55, "启动");
                    return;
                }
                if (controller.Status == ServiceControllerStatus.Paused)
                {
                    try { controller.Continue(); }
                    catch (Exception ex) { throw new ServiceOperationException("恢复运行请求被系统拒绝：" + FriendlyError(ex), ex); }
                    WaitFor(controller, ServiceControllerStatus.Running, 55, "启动");
                    return;
                }
                try { controller.Start(); }
                catch (Exception ex) { throw new ServiceOperationException("启动请求被系统拒绝：" + FriendlyError(ex), ex); }
                WaitFor(controller, ServiceControllerStatus.Running, 55, "启动");
            }
        }

        private static void StopAndWait(string serviceName)
        {
            using (ServiceController controller = new ServiceController(serviceName))
            {
                controller.Refresh();
                if (controller.Status == ServiceControllerStatus.Stopped) return;
                if (controller.Status == ServiceControllerStatus.StopPending || controller.Status == ServiceControllerStatus.PausePending)
                {
                    WaitFor(controller, ServiceControllerStatus.Stopped, 40, "停止");
                    return;
                }
                try { controller.Stop(); }
                catch (Exception ex) { throw new ServiceOperationException("停止请求被系统拒绝：" + FriendlyError(ex), ex); }
                WaitFor(controller, ServiceControllerStatus.Stopped, 40, "停止");
            }
        }

        private static void WaitFor(ServiceController controller, ServiceControllerStatus desired, int timeoutSeconds, string verb)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(240);
                try { controller.Refresh(); }
                catch (InvalidOperationException ex) { throw new ServiceOperationException("服务在" + verb + "过程中被移除：" + ex.Message, ex); }
                ServiceControllerStatus status = controller.Status;
                if (status == desired) return;
                if (desired == ServiceControllerStatus.Running && status == ServiceControllerStatus.Stopped)
                    throw new ServiceOperationException("服务启动后立即退出，请查看 Windows 事件查看器中的服务日志。");
                if (desired == ServiceControllerStatus.Stopped && status == ServiceControllerStatus.Paused)
                {
                    try { controller.Stop(); } catch { }
                }
            }
            throw new ServiceOperationException("等待服务" + verb + "超时（" + timeoutSeconds + " 秒），请稍后刷新查看最新状态。");
        }

        private static string FriendlyError(Exception ex)
        {
            Win32Exception win32 = ex as Win32Exception;
            if (win32 != null)
            {
                switch (win32.NativeErrorCode)
                {
                    case 5: return "权限不足（错误 5）。请确认已在 UAC 提示中允许管理员权限。";
                    case 1051: return "有其他服务依赖此服务（错误 1051）。请刷新后重试。";
                    case 1052: return "此服务不接受该控制请求（错误 1052）。";
                    case 1053: return "服务没有及时响应启动或控制请求（错误 1053）。";
                    case 1060: return "指定的服务不存在（错误 1060）。它可能已被卸载。";
                    case 1072: return "此服务已被标记为删除（错误 1072）。";
                    case 1073: return "服务已经存在（错误 1073）。";
                    default: return win32.Message + "（错误 " + win32.NativeErrorCode + "）";
                }
            }
            return ex.Message;
        }
    }

    /// <summary>Offline sample backend used by the built-in preview and automated UI smoke tests.</summary>
    public sealed class DemoServiceBackend : IServiceBackend
    {
        private readonly object sync = new object();
        private readonly Dictionary<string, ServiceInfo> services = new Dictionary<string, ServiceInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string[]> dependencies = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> actionLog = new List<string>();
        private int pidSeed = 8240;

        public DemoServiceBackend()
        {
            Add("VaultDb", "Vault 数据库", "为团队应用保存业务数据，并自动维护本地快照与恢复点。", ServiceState.Running, StartKind.Auto, 4812, "NT SERVICE\\VaultDb", false, ServiceOrigin.UserInstalled);
            Add("ApiGateway", "团队 API 网关", "统一转发内部接口请求，采集响应耗时和访问指标。", ServiceState.Running, StartKind.Auto, 5308, "NT SERVICE\\ApiGateway", false, ServiceOrigin.UserInstalled);
            Add("ReportingWorker", "报表生成工作进程", "每天定时汇总业务数据，并在后台生成团队日报。", ServiceState.Stopped, StartKind.Manual, 0, "NT SERVICE\\ReportingWorker", false, ServiceOrigin.UserInstalled);
            Add("SyncWorker", "云盘同步守护服务", "监听本地文件变更并同步到团队空间，支持断点续传。", ServiceState.Running, StartKind.AutoDelayed, 6120, "LocalSystem", false, ServiceOrigin.UserInstalled);
            Add("MediaIndexer", "媒体索引服务", "监听素材目录，为图片和视频生成缩略图与元数据。", ServiceState.Running, StartKind.Manual, 7332, "LocalService", false, ServiceOrigin.UserInstalled);
            Add("PrintQueue", "打印队列服务", "管理本地和网络打印任务，并将作业发送到正确的打印设备。", ServiceState.Running, StartKind.Auto, 2684, "LocalSystem", false, ServiceOrigin.System);
            Add("DnsRelay", "DNS 缓存中继", "缓存最近访问过的域名解析结果，加快本地应用连接速度。", ServiceState.Running, StartKind.Auto, 3440, "NT AUTHORITY\\NetworkService", false, ServiceOrigin.System);
            Add("BackupScheduler", "备份计划调度器", "按照计划创建增量备份，并清理过期的本地备份文件。", ServiceState.Running, StartKind.Manual, 8940, "LocalSystem", false, ServiceOrigin.UserInstalled);
            Add("SystemBroker", "系统核心代理", "演示用的核心服务条目，用于展示停止或重启核心服务前的额外确认。", ServiceState.Running, StartKind.Auto, 920, "LocalSystem", true, ServiceOrigin.System);
            Add("SearchIndexer", "桌面搜索索引器", "扫描常用文档目录并维护全文搜索所需的本地索引。", ServiceState.Stopped, StartKind.AutoDelayed, 0, "LocalSystem", false, ServiceOrigin.System);
            Add("UpdateBroker", "更新协调服务", "检查并下载应用更新，等待合适的时间安装。", ServiceState.Stopped, StartKind.Manual, 0, "LocalSystem", false, ServiceOrigin.System);
            Add("BluetoothRelay", "蓝牙连接中继", "管理已配对蓝牙设备的连接状态和后台通知。", ServiceState.Stopped, StartKind.Manual, 0, "LocalService", false, ServiceOrigin.UserInstalled);
            Add("FaxRelay", "传真中继服务", "处理传真队列与传真设备之间的数据传输。", ServiceState.Stopped, StartKind.Disabled, 0, "LocalSystem", false, ServiceOrigin.System);
            Add("CrashReporter", "应用崩溃收集器", "收集本地应用的异常退出记录，便于开发团队排查问题。", ServiceState.Stopped, StartKind.Manual, 0, "LocalService", false, ServiceOrigin.Unknown);
            dependencies["ApiGateway"] = new[] { "VaultDb" };
            dependencies["ReportingWorker"] = new[] { "VaultDb" };
        }

        private void Add(string name, string displayName, string description, ServiceState state, StartKind startKind, int pid, string account, bool critical, ServiceOrigin origin)
        {
            string reason;
            switch (origin)
            {
                case ServiceOrigin.System: reason = "演示数据：Windows 自带或由系统组件提供的服务。"; break;
                case ServiceOrigin.UserInstalled: reason = "演示数据：由第三方应用安装程序添加的服务。"; break;
                default: reason = "演示数据：缺少可确认的发布者或安装位置信息。"; break;
            }
            services[name] = new ServiceInfo
            {
                Name = name,
                DisplayName = displayName,
                Description = description,
                Account = account,
                BinaryPath = origin == ServiceOrigin.System ? "C:\\Windows\\System32\\" + name.ToLowerInvariant() + ".exe"
                    : (origin == ServiceOrigin.Unknown ? "C:\\ProgramData\\UnknownVendor\\" + name + ".exe" : "C:\\Program Files\\ServiceDeck Demo\\" + name + ".exe"),
                State = state,
                StartKind = startKind,
                Origin = origin,
                OriginReason = reason,
                Pid = pid,
                IsCritical = critical,
                CanStop = true
            };
        }

        public List<ServiceInfo> GetServices()
        {
            Thread.Sleep(160);
            lock (sync)
            {
                return services.Values.Select(s => s.Clone()).ToList();
            }
        }

        public List<string> GetActionLog()
        {
            lock (sync) { return new List<string>(actionLog); }
        }

        public OperationPlan BuildPlan(ServiceInfo target, ServiceAction action)
        {
            lock (sync)
            {
                ServiceInfo live;
                if (target == null || !services.TryGetValue(target.Name, out live)) throw new ServiceOperationException("未找到演示服务。");
                live = live.Clone();
                OperationPlan plan = new OperationPlan();
                plan.Target = live;
                plan.Action = action;
                plan.IsCritical = live.IsCritical;

                if (action == ServiceAction.Stop)
                {
                    if (!live.IsActive) { plan.IsNoOp = true; plan.NoOpMessage = "「" + live.DisplayName + "」已经停止。"; return plan; }
                    AddDemoDependents(live.Name, plan.RunningDependents, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                }
                else if (action == ServiceAction.Restart)
                {
                    if (!live.IsActive)
                    {
                        plan.Action = ServiceAction.Start;
                        action = ServiceAction.Start;
                    }
                    else
                    {
                        AddDemoDependents(live.Name, plan.RunningDependents, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    }
                }

                if (action == ServiceAction.Start)
                {
                    if (live.State == ServiceState.Running) { plan.IsNoOp = true; plan.NoOpMessage = "「" + live.DisplayName + "」已经在运行。"; return plan; }
                    AddDemoDependencies(live.Name, plan.StoppedDependencies, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                }
                plan.RequiresConfirmation = plan.IsCritical || plan.RunningDependents.Count > 0 || plan.StoppedDependencies.Count > 0;
                return plan;
            }
        }

        private void AddDemoDependents(string parent, List<ServiceInfo> stopOrder, HashSet<string> visiting)
        {
            if (!visiting.Add(parent)) return;
            foreach (KeyValuePair<string, string[]> pair in dependencies)
            {
                if (!pair.Value.Contains(parent, StringComparer.OrdinalIgnoreCase)) continue;
                ServiceInfo dependent;
                if (!services.TryGetValue(pair.Key, out dependent) || !dependent.IsActive) continue;
                AddDemoDependents(pair.Key, stopOrder, visiting);
                if (!stopOrder.Any(s => string.Equals(s.Name, dependent.Name, StringComparison.OrdinalIgnoreCase))) stopOrder.Add(dependent.Clone());
            }
        }

        private void AddDemoDependencies(string child, List<ServiceInfo> startOrder, HashSet<string> visited)
        {
            string[] deps;
            if (!dependencies.TryGetValue(child, out deps)) return;
            foreach (string name in deps)
            {
                if (!visited.Add(name)) continue;
                ServiceInfo dependency;
                if (!services.TryGetValue(name, out dependency) || dependency.State == ServiceState.Running) continue;
                AddDemoDependencies(name, startOrder, visited);
                if (!startOrder.Any(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))) startOrder.Add(dependency.Clone());
            }
        }

        public OperationResult Execute(OperationPlan plan)
        {
            OperationResult result = new OperationResult();
            result.Success = false;
            if (plan == null || plan.Target == null) { result.Message = "没有可执行的操作。"; return result; }
            if (plan.IsNoOp) { result.Success = true; result.Message = plan.NoOpMessage; return result; }
            lock (sync)
            {
                ServiceInfo target;
                if (!services.TryGetValue(plan.Target.Name, out target)) { result.Message = "演示服务不存在。"; return result; }
                try
                {
                    if (plan.Action == ServiceAction.Start)
                    {
                        foreach (ServiceInfo item in plan.StoppedDependencies) { StartDemo(item.Name, result); Thread.Sleep(280); }
                        StartDemo(target.Name, result);
                    }
                    else if (plan.Action == ServiceAction.Stop)
                    {
                        foreach (ServiceInfo item in plan.RunningDependents) { StopDemo(item.Name, result); Thread.Sleep(280); }
                        StopDemo(target.Name, result);
                    }
                    else
                    {
                        foreach (ServiceInfo item in plan.RunningDependents) { StopDemo(item.Name, result); Thread.Sleep(280); }
                        StopDemo(target.Name, result);
                        StartDemo(target.Name, result);
                        for (int i = plan.RunningDependents.Count - 1; i >= 0; i--)
                        {
                            StartDemo(plan.RunningDependents[i].Name, result);
                            Thread.Sleep(280);
                        }
                    }
                    Thread.Sleep(420);
                    actionLog.Add(plan.Action.ToString().ToLowerInvariant() + ":" + plan.Target.Name + ":dependents=" + plan.RunningDependents.Count + ":dependencies=" + plan.StoppedDependencies.Count);
                    result.Success = true;
                    if (plan.Action == ServiceAction.Restart)
                    {
                        result.Message = "已重启「" + target.DisplayName + "」" + (plan.RunningDependents.Count > 0 ? "，并恢复 " + plan.RunningDependents.Count + " 个依赖服务" : "");
                    }
                    else if (plan.Action == ServiceAction.Stop)
                    {
                        result.Message = "已停止「" + target.DisplayName + "」" + (plan.RunningDependents.Count > 0 ? "及 " + plan.RunningDependents.Count + " 个依赖服务" : "");
                    }
                    else
                    {
                        result.Message = "已启动「" + target.DisplayName + "」" + (plan.StoppedDependencies.Count > 0 ? "，并启动 " + plan.StoppedDependencies.Count + " 个依赖服务" : "");
                    }
                }
                catch (Exception ex)
                {
                    result.Message = "演示操作未完成";
                    result.Detail = ex.Message;
                }
            }
            return result;
        }

        private void StartDemo(string name, OperationResult result)
        {
            ServiceInfo info = services[name];
            if (info.State == ServiceState.Running) return;
            info.State = ServiceState.Running;
            info.Pid = ++pidSeed;
            result.Steps.Add("启动：" + info.DisplayName);
        }

        private void StopDemo(string name, OperationResult result)
        {
            ServiceInfo info = services[name];
            if (info.State == ServiceState.Stopped) return;
            info.State = ServiceState.Stopped;
            info.Pid = 0;
            result.Steps.Add("停止：" + info.DisplayName);
        }
    }

    internal sealed class NativeServiceData
    {
        public bool HasConfig;
        public bool HasStatus;
        public uint StartType;
        public uint ServiceType;
        public uint StateCode;
        public int Pid;
        public string Account;
        public string BinaryPath;
        public string DisplayName;
    }

    internal static class NativeServiceQuery
    {
        private const uint SC_MANAGER_CONNECT = 0x0001;
        private const uint SERVICE_QUERY_CONFIG = 0x0001;
        private const uint SERVICE_QUERY_STATUS = 0x0004;
        private const int SC_STATUS_PROCESS_INFO = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_STATUS_PROCESS
        {
            public uint dwServiceType;
            public uint dwCurrentState;
            public uint dwControlsAccepted;
            public int dwWin32ExitCode;
            public int dwServiceSpecificExitCode;
            public uint dwCheckPoint;
            public uint dwWaitHint;
            public uint dwProcessId;
            public uint dwServiceFlags;
        }

        public static NativeServiceData Read(string name)
        {
            NativeServiceData data = new NativeServiceData();
            IntPtr manager = IntPtr.Zero;
            IntPtr service = IntPtr.Zero;
            try
            {
                manager = NativeMethods.OpenSCManager(null, null, SC_MANAGER_CONNECT);
                if (manager == IntPtr.Zero) return data;
                service = NativeMethods.OpenService(manager, name, SERVICE_QUERY_CONFIG | SERVICE_QUERY_STATUS);
                if (service == IntPtr.Zero) return data;
                ReadConfig(service, data);
                ReadStatus(service, data);
            }
            finally
            {
                if (service != IntPtr.Zero) NativeMethods.CloseServiceHandle(service);
                if (manager != IntPtr.Zero) NativeMethods.CloseServiceHandle(manager);
            }
            return data;
        }

        private static void ReadConfig(IntPtr service, NativeServiceData data)
        {
            int needed = 0;
            NativeMethods.QueryServiceConfig(service, IntPtr.Zero, 0, out needed);
            if (needed <= 0) return;
            IntPtr buffer = Marshal.AllocHGlobal(needed);
            try
            {
                if (!NativeMethods.QueryServiceConfig(service, buffer, needed, out needed)) return;
                // QUERY_SERVICE_CONFIGW contains pointers to variable-length strings. Reading them
                // through IntPtr avoids relying on marshaler layout for embedded LPWSTR fields.
                bool x64 = IntPtr.Size == 8;
                data.HasConfig = true;
                data.ServiceType = unchecked((uint)Marshal.ReadInt32(buffer, 0));
                data.StartType = unchecked((uint)Marshal.ReadInt32(buffer, 4));
                data.BinaryPath = ReadPointerString(buffer, x64 ? 16 : 12);
                data.Account = ReadPointerString(buffer, x64 ? 48 : 28);
                data.DisplayName = ReadPointerString(buffer, x64 ? 56 : 32);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static string ReadPointerString(IntPtr buffer, int offset)
        {
            IntPtr pointer = Marshal.ReadIntPtr(buffer, offset);
            return pointer == IntPtr.Zero ? "" : (Marshal.PtrToStringUni(pointer) ?? "");
        }

        private static void ReadStatus(IntPtr service, NativeServiceData data)
        {
            int size = Marshal.SizeOf(typeof(SERVICE_STATUS_PROCESS));
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                int needed = 0;
                if (!NativeMethods.QueryServiceStatusEx(service, SC_STATUS_PROCESS_INFO, buffer, size, out needed)) return;
                SERVICE_STATUS_PROCESS status = (SERVICE_STATUS_PROCESS)Marshal.PtrToStructure(buffer, typeof(SERVICE_STATUS_PROCESS));
                data.HasStatus = true;
                data.StateCode = status.dwCurrentState;
                data.Pid = unchecked((int)status.dwProcessId);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }

    internal static class NativeMethods
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr OpenSCManager(string machineName, string databaseName, uint access);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr OpenService(IntPtr serviceManager, string serviceName, uint access);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool QueryServiceConfig(IntPtr service, IntPtr serviceConfig, int bufferSize, out int bytesNeeded);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool QueryServiceStatusEx(IntPtr service, int infoLevel, IntPtr buffer, int bufferSize, out int bytesNeeded);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool CloseServiceHandle(IntPtr handle);

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        public static extern int SHLoadIndirectString(string source, StringBuilder outputBuffer, int outputBufferSize, IntPtr reserved);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
        public static extern IntPtr SendMessageText(IntPtr hwnd, uint message, IntPtr wParam, string lParam);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    }
}
