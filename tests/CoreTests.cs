using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ServiceDeck;

internal static class CoreTests
{
    private static int passed;
    private static int failed;

    private static void Check(bool condition, string name)
    {
        if (condition)
        {
            passed++;
            Console.WriteLine("[PASS] " + name);
        }
        else
        {
            failed++;
            Console.WriteLine("[FAIL] " + name);
        }
    }

    private static int Main()
    {
        try
        {
            TestRealEnumeration();
            TestQuery();
            TestOriginClassification();
            TestDemoLifecycle();
            TestStoppedServiceStart();
            TestCriticalPlan();
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine("[FAIL] Unhandled: " + ex);
        }
        Console.WriteLine();
        Console.WriteLine("RESULT " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    private static void TestRealEnumeration()
    {
        Console.WriteLine("== Real Windows service enumeration ==");
        WindowsServiceBackend backend = new WindowsServiceBackend();
        List<ServiceInfo> all = backend.GetServices();
        Console.WriteLine("services=" + all.Count + ", running=" + all.Count(s => s.State == ServiceState.Running) + ", auto=" + all.Count(s => s.StartKind == StartKind.Auto || s.StartKind == StartKind.AutoDelayed));
        Console.WriteLine("origins: system=" + all.Count(s => s.Origin == ServiceOrigin.System) + ", user=" + all.Count(s => s.Origin == ServiceOrigin.UserInstalled) + ", unknown=" + all.Count(s => s.Origin == ServiceOrigin.Unknown));
        Check(all.Count > 20, "enumerates system services");
        Check(all.Any(s => s.State == ServiceState.Running), "sees running services");
        Check(all.All(s => !string.IsNullOrWhiteSpace(s.Name) && !string.IsNullOrWhiteSpace(s.DisplayName)), "every row has name and display name");
        Check(all.All(s => !s.DisplayName.StartsWith("@", StringComparison.Ordinal)), "display names are resolved");
        Check(all.Any(s => s.State == ServiceState.Running && s.Pid > 0), "reads process IDs for running services");
        Check(all.Any(s => s.State == ServiceState.Running && s.IsCritical), "flags core system services");
        Check(all.Any(s => s.StartKind != StartKind.Unknown), "reads startup kinds");
        Check(all.All(s => !string.IsNullOrWhiteSpace(s.Description)), "provides a description for every row");
        Check(all.Count(s => s.Origin == ServiceOrigin.System) > 0, "classifies Windows system services");
        Check(all.Count(s => s.Origin == ServiceOrigin.UserInstalled) > 0, "classifies user-installed services");
        Check(all.All(s => !string.IsNullOrWhiteSpace(s.OriginLabel) && !string.IsNullOrWhiteSpace(s.OriginReason)), "provides origin label and reason for every real service");

        ServiceInfo sample = all.Where(s => s.State == ServiceState.Running && !s.IsCritical && s.Name != "ServiceDeck").FirstOrDefault();
        if (sample != null)
        {
            OperationPlan plan = backend.BuildPlan(sample, ServiceAction.Restart);
            Check(plan.Target != null && plan.Action == ServiceAction.Restart, "builds a read-only restart plan");
            Console.WriteLine("plan sample=" + sample.Name + ", dependents=" + plan.RunningDependents.Count);
        }
        foreach (string n in new[] { "RpcSs", "Dnscache", "Spooler", "VaultDb" })
        {
            ServiceInfo found = all.FirstOrDefault(s => string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase));
            if (found != null) Console.WriteLine("  " + found.Name + " | " + found.DisplayName + " | " + found.StateLabel + " | " + found.StartKindLabel + " | pid=" + found.Pid + " | " + found.Account);
        }
        foreach (ServiceInfo s in all.Where(x => x.Origin == ServiceOrigin.Unknown).Take(5)) Console.WriteLine("  UNKNOWN: " + s.Name + " | " + s.OriginReason);
        foreach (ServiceInfo s in all.Where(x => x.Origin == ServiceOrigin.UserInstalled).Take(4)) Console.WriteLine("  USER: " + s.Name + " | " + s.OriginReason);
    }

    private static void TestQuery()
    {
        Console.WriteLine("== Search, filter, sort ==");
        List<ServiceInfo> data = new DemoServiceBackend().GetServices();
        Check(ServiceQuery.Apply(data, "running", "", "name").Count == 8, "running filter count");
        Check(ServiceQuery.Apply(data, "stopped", "", "name").Count == 6, "stopped filter count");
        Check(ServiceQuery.Apply(data, "auto", "", "name").All(s => s.StartKind == StartKind.Auto || s.StartKind == StartKind.AutoDelayed), "auto filter semantics");
        Check(ServiceQuery.Apply(data, "manual", "", "name").Count == 6, "manual filter count");
        Check(ServiceQuery.Apply(data, "disabled", "", "name").Count == 1, "disabled filter count");
        Check(ServiceQuery.Apply(data, "system", "", "name").Count == 6, "system origin filter count");
        Check(ServiceQuery.Apply(data, "user", "", "name").Count == 7, "user-installed origin filter count");
        Check(ServiceQuery.Apply(data, "unknown", "", "name").Count == 1, "unknown origin filter count");
        Check(ServiceQuery.Apply(data, "all", "用户安装", "name").Count == 7, "search matches origin label");
        List<ServiceInfo> search = ServiceQuery.Apply(data, "all", "数据库", "name");
        Check(search.Count >= 1 && search.Any(s => s.Name == "VaultDb"), "search matches Chinese description");
        Check(ServiceQuery.Apply(data, "all", "VaultDb", "service").First().Name == "VaultDb", "search matches service name");
        List<ServiceInfo> bothTerms = ServiceQuery.Apply(data, "all", "团队 同步", "service");
        Check(bothTerms.Count == 1 && bothTerms[0].Name == "SyncWorker", "search terms use AND matching");
        List<ServiceInfo> byStatus = ServiceQuery.Apply(data, "all", "", "status");
        Check(byStatus.First().State == ServiceState.Running && byStatus.Last().State == ServiceState.Stopped, "status sort order");
    }

    private static void TestOriginClassification()
    {
        Console.WriteLine("== Service origin classification ==");
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string reason;

        string svchost = Path.Combine(win, @"System32\svchost.exe");
        string normalized = ServiceOriginClassifier.NormalizeExecutablePath("\"%SystemRoot%\\System32\\svchost.exe\" -k netsvcs -p");
        Check(string.Equals(normalized, svchost, StringComparison.OrdinalIgnoreCase), "normalizes quoted environment-variable path");
        Check(ServiceOriginClassifier.Classify(normalized, "Microsoft Corporation", "Microsoft Windows Operating System", true, out reason) == ServiceOrigin.System, "Microsoft binary under Windows is system");

        string unquoted = ServiceOriginClassifier.NormalizeExecutablePath(Path.Combine(pf, @"Acme Suite\acme-svc.exe") + " --background --port 8080");
        Check(string.Equals(unquoted, Path.Combine(pf, @"Acme Suite\acme-svc.exe"), StringComparison.OrdinalIgnoreCase), "normalizes unquoted path containing spaces and arguments");
        Check(ServiceOriginClassifier.Classify(unquoted, "Acme Corp", "Acme Suite", true, out reason) == ServiceOrigin.UserInstalled, "third-party Program Files service is user-installed");
        Check(ServiceOriginClassifier.Classify(Path.Combine(win, @"System32\vmnetdhcp.exe"), "VMware, Inc.", "VMware Workstation", true, out reason) == ServiceOrigin.UserInstalled, "non-Microsoft company inside System32 is user-installed");
        Check(ServiceOriginClassifier.Classify(Path.Combine(win, @"System32\wallpaperservice64.exe"), "", "", true, out reason) == ServiceOrigin.Unknown, "missing metadata inside System32 stays unknown");
        Check(ServiceOriginClassifier.Classify(Path.Combine(win, @"System32\OpenSSH\sshd.exe"), "", "OpenSSH for Windows", true, out reason) == ServiceOrigin.System, "OpenSSH optional Windows feature is system");
        Check(ServiceOriginClassifier.Classify(Path.Combine(win, @"System32\DriverStore\FileRepository\nv\x\NVDisplay.Container.exe"), "", "", true, out reason) == ServiceOrigin.UserInstalled, "third-party DriverStore service is user-installed");
        Check(ServiceOriginClassifier.Classify(Path.Combine(pd, @"Microsoft\Windows Defender\Platform\4.18\MsMpEng.exe"), "Microsoft Corporation", "Microsoft Defender", true, out reason) == ServiceOrigin.System, "Defender under ProgramData is system");
        Check(ServiceOriginClassifier.Classify(Path.Combine(pf, @"Windows Defender Advanced Threat Protection\MsSense.exe"), "Microsoft Corporation", "Microsoft Defender for Endpoint", true, out reason) == ServiceOrigin.System, "Defender ATP under Program Files is system");
        Check(ServiceOriginClassifier.Classify(Path.Combine(pf, @"Microsoft Visual Studio\Installer\VSInstallerElevationService.exe"), "Microsoft", "Visual Studio Installer", true, out reason) == ServiceOrigin.UserInstalled, "separately installed Microsoft app is user-installed");
        Check(ServiceOriginClassifier.Classify(Path.Combine(pf86, @"Acme\helper.exe"), "", "", false, out reason) == ServiceOrigin.UserInstalled, "missing third-party binary outside Windows is user-installed");
        Check(ServiceOriginClassifier.Classify("", "", "", false, out reason) == ServiceOrigin.Unknown, "empty executable path is unknown");
        Check(string.Equals(ServiceOriginClassifier.NormalizeExecutablePath(@"\SystemRoot\System32\svchost.exe -k netsvcs"), svchost, StringComparison.OrdinalIgnoreCase), "normalizes native SystemRoot prefix");
        Check(string.Equals(ServiceOriginClassifier.NormalizeExecutablePath(@"\??\" + svchost + " -k netsvcs"), svchost, StringComparison.OrdinalIgnoreCase), "normalizes device-prefixed executable path");
    }

    private static void TestDemoLifecycle()
    {
        Console.WriteLine("== Demo restart / stop / dependency cascade ==");
        DemoServiceBackend backend = new DemoServiceBackend();
        ServiceInfo vault = backend.GetServices().First(s => s.Name == "VaultDb");
        int oldVaultPid = vault.Pid;
        int oldApiPid = backend.GetServices().First(s => s.Name == "ApiGateway").Pid;

        OperationPlan restart = backend.BuildPlan(vault, ServiceAction.Restart);
        Check(restart.RequiresConfirmation, "restart with dependents asks for confirmation");
        Check(restart.RunningDependents.Count == 1 && restart.RunningDependents[0].Name == "ApiGateway", "collects running dependent service");
        OperationResult result = backend.Execute(restart);
        Check(result.Success, "restart succeeds");
        List<ServiceInfo> afterRestart = backend.GetServices();
        Check(afterRestart.First(s => s.Name == "VaultDb").Pid != oldVaultPid, "target pid changes after restart");
        Check(afterRestart.First(s => s.Name == "ApiGateway").Pid != oldApiPid && afterRestart.First(s => s.Name == "ApiGateway").State == ServiceState.Running, "dependent is restored after restart");
        Check(backend.GetActionLog().Contains("restart:VaultDb:dependents=1:dependencies=0"), "action log records restart");

        OperationPlan stop = backend.BuildPlan(vault, ServiceAction.Stop);
        Check(stop.RunningDependents.Count == 1, "stop plan includes running dependent");
        OperationResult stopResult = backend.Execute(stop);
        Check(stopResult.Success, "stop succeeds");
        List<ServiceInfo> afterStop = backend.GetServices();
        Check(afterStop.First(s => s.Name == "VaultDb").State == ServiceState.Stopped, "target stops");
        Check(afterStop.First(s => s.Name == "ApiGateway").State == ServiceState.Stopped, "dependent stops");
        Check(afterStop.First(s => s.Name == "ReportingWorker").State == ServiceState.Stopped, "stopped dependent is untouched");
        Check(backend.BuildPlan(afterStop.First(s => s.Name == "VaultDb"), ServiceAction.Stop).IsNoOp, "stopping a stopped service is a no-op");
    }

    private static void TestStoppedServiceStart()
    {
        Console.WriteLine("== Demo start with dependencies ==");
        DemoServiceBackend backend = new DemoServiceBackend();
        ServiceInfo vault = backend.GetServices().First(s => s.Name == "VaultDb");
        backend.Execute(backend.BuildPlan(vault, ServiceAction.Stop));
        ServiceInfo reporting = backend.GetServices().First(s => s.Name == "ReportingWorker");
        OperationPlan start = backend.BuildPlan(reporting, ServiceAction.Start);
        Check(start.Action == ServiceAction.Start, "start action preserved");
        Check(start.StoppedDependencies.Any(s => s.Name == "VaultDb"), "start plan collects stopped dependency");
        Check(start.RequiresConfirmation, "starting dependency asks for confirmation");
        OperationResult r = backend.Execute(start);
        Check(r.Success && backend.GetServices().First(s => s.Name == "VaultDb").State == ServiceState.Running && backend.GetServices().First(s => s.Name == "ReportingWorker").State == ServiceState.Running, "dependency starts before target");
    }

    private static void TestCriticalPlan()
    {
        Console.WriteLine("== Critical service guard ==");
        DemoServiceBackend backend = new DemoServiceBackend();
        ServiceInfo broker = backend.GetServices().First(s => s.Name == "SystemBroker");
        OperationPlan plan = backend.BuildPlan(broker, ServiceAction.Stop);
        Check(plan.IsCritical && plan.RequiresConfirmation, "critical service always asks for confirmation");
        OperationResult r = backend.Execute(plan);
        Check(r.Success && backend.GetServices().First(s => s.Name == "SystemBroker").State == ServiceState.Stopped, "confirmed critical stop is allowed");
    }
}
