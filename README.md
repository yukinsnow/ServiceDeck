# 服务管家 · ServiceDeck

[![GitHub @Yukinsnow](https://img.shields.io/badge/GitHub-@Yukinsnow-181717?logo=github)](https://github.com/yukinsnow) [![Latest Release](https://img.shields.io/github/v/release/yukinsnow/ServiceDeck?label=release)](https://github.com/yukinsnow/ServiceDeck/releases/latest)

**项目地址：** [github.com/yukinsnow/ServiceDeck](https://github.com/yukinsnow/ServiceDeck)　·　**作者：** [GitHub @Yukinsnow](https://github.com/yukinsnow)　·　**下载正式版：** [Releases](https://github.com/yukinsnow/ServiceDeck/releases/latest)

一个面向 Windows 的轻量桌面工具：集中查看本机后台服务，区分 **Windows 系统服务** 与 **用户自己安装的服务**，一键停止、启动或重启。原生 WinForms 界面，单文件程序，无第三方运行库、无网络请求、无遥测。

![服务管家主界面（演示模式）](screenshots/01-running.png)

> 上图使用内置演示数据展示完整操作界面；真实本机服务列表见[只读模式截图](screenshots/04-real-services.png)，真实「用户安装」筛选见[来源筛选截图](screenshots/06-user-installed.png)。

**操作前确认与完成反馈**

| 依赖项确认弹窗 | 重启完成提示 |
| --- | --- |
| ![停止服务及依赖项确认](screenshots/02-confirm-dialog.png) | ![重启成功提示](screenshots/03-restart-success.png) |

## 怎么用

1. 前往 [Releases](https://github.com/yukinsnow/ServiceDeck/releases/latest) 下载 `ServiceDeck-1.2.0-win.zip`（或从源码运行 `build.cmd` 后再打包），解压到任意本地目录。
2. **推荐双击 `启动服务管家.cmd`**。它会把程序复制到 `%LOCALAPPDATA%\ServiceDeck` 并启动，适合直接从下载目录、网盘同步目录或工作区运行。
3. 在 Windows 的 UAC 提示中选择「是」。程序启动后默认显示「正在运行的服务」。
4. 在服务行右侧点击 **停止** 或 **重启**；已停止的服务显示 **启动**。

也可以直接双击 `ServiceDeck.exe`，或创建它的桌面快捷方式。首次启动需要管理员权限；如果取消 UAC，程序会退出，不会修改任何服务。

> 如果只想先看看，而不申请管理员权限：在命令行运行 `启动服务管家.cmd --readonly`，或运行 `ServiceDeck.exe --readonly`。只读模式仍会读取真实服务列表，但操作列显示「需管理员」，点击左下角「获取管理员权限」后重新以管理员身份打开。
>
> 离线体验完整界面：运行 `启动服务管家.cmd --demo`。演示模式只操作示例数据，不会触碰真实服务。

## 功能

- **后台服务一目了然**：显示名称、服务名、来源、运行状态、启动方式、PID、登录身份、描述与可执行路径（悬停查看完整信息和来源判定依据）。
- **悬停详情不挡操作**：鼠标在服务行上停稳约 **1.6 秒** 后才显示完整详情；移动鼠标、滚动滚轮、拖动滚动条、按翻页键或点击时立即收起。滚轮滚动后不会马上重新弹出，需要再次移动鼠标并重新停稳计时。
- **GitHub 入口**：窗口右上角固定显示可点击的 **GitHub @Yukinsnow** 与 **github.com/yukinsnow/ServiceDeck**，点击在浏览器打开项目仓库；左下角同时显示作者和版本号。
- **九种内置视图**：状态与启动方式视图（正在运行、全部服务、自动启动、手动启动、已停止、已禁用）和服务来源视图（系统服务、用户安装、待确认）；顶部概览卡片显示系统服务、用户安装、运行中、已停止的数量，也可点击切换视图。
- **系统服务 / 用户安装区分**：每行用不同颜色的圆点徽标标明「Windows 系统」「用户安装」或「待确认」；侧边栏可按来源单独筛选，顶部卡片直接显示两类服务的数量。判断规则见下文。
- **即时搜索与排序**：支持中文/英文、服务名、显示名称、描述、来源标签和判定依据；多个关键词用空格分隔（同时满足）。点击排序按钮可在显示名称、服务名、状态、启动方式之间切换。
- **一键控制**：运行中的服务提供「停止 / 重启」，已停止的服务提供「启动」。按钮在后台异步执行，界面不会卡死，行内会显示进行中动画和结果提示。
- **依赖关系感知**：停止或重启前自动检查依赖此服务的后台服务；启动前检查它依赖的服务。涉及额外服务时会先列出清单并确认。
- **核心服务保护**：对 RPC、DCOM、组策略、事件日志、Defender 等 Windows 核心服务做醒目标记，执行停止或重启前额外确认。
- **自动刷新**：每 12 秒在后台同步一次状态；按 `F5` 或点击「刷新」可立即同步。操作进行中、弹窗打开或正在输入搜索时不会自动刷新。
- **原生高 DPI 界面**：根据屏幕和 DPI 计算清晰的界面比例；窗口可拖动、缩放、最大化和最小化，小窗口会自动压缩为三行服务卡片。
- **完全本地**：只管理本机 Windows 服务，不连接远程主机，不写入系统设置，不修改服务启动类型，不联网。

## 服务来源怎么区分

程序按 Windows 服务的可执行文件路径与文件版本资源里的发布者/产品信息做透明分类；鼠标悬停在服务行上会显示具体判定依据。

| 徽标 | 含义 | 主要判定规则 |
| --- | --- | --- |
| **Windows 系统** | Windows 自带或系统组件提供的服务 | 可执行文件位于 Windows 目录且发布者为 Microsoft（如 `svchost.exe`）；`OpenSSH for Windows` 等 Windows 可选功能；Microsoft 系统组件目录（Windows Defender、Windows Media Player、WSL）中的 Microsoft 发布二进制。 |
| **用户安装** | 用户后来安装的应用、驱动或工具添加的服务 | 可执行文件位于 Windows 目录之外（如 `Program Files`、`Program Files (x86)`、`ProgramData`、用户目录、其他盘符）；位于 Windows 目录内但发布者不是 Microsoft（如 VMware、Realtek 放入 `System32` 的组件）；`DriverStore` 中缺少 Microsoft 发布者信息的第三方驱动服务。单独安装的 Microsoft 应用组件（如 Edge 更新服务、Visual Studio Installer 服务）也归入此类。 |
| **待确认** | 信息不足，暂不武断归类 | 没有有效的可执行文件路径；或可执行文件位于 Windows 目录但缺少发布者与产品信息（例如部分直接拷入 `System32` 的第三方服务）；或系统目录中的文件当前不可访问。 |

这是在“Windows 目录 + 发布者元数据”基础上的启发式分类，**不是加密数字签名验签**。系统服务列表中也包含 Windows 可选功能（如 OpenSSH、WSL）；建议先看徽标，再结合完整路径和来源判定依据决定是否操作。

本机实测分类结果（快照，随系统状态变化）：共 314 个服务 —— **Windows 系统 273 个、用户安装 39 个、待确认 2 个**。例如 `123SyncCloud`、`AntiCheatExpert`、`BaiduNetdiskUtility`、VMware、NVIDIA 等服务会进入「用户安装」；`RpcSs`、`Dnscache`、`WinDefend`、`Sense` 和 `OpenSSH` 会进入「Windows 系统」；`Wallpaper Engine Service` 和缺少路径的 `McmSvc` 会进入「待确认」。

![真实本机服务的用户安装筛选](screenshots/06-user-installed.png)

## 操作规则

| 目标当前状态 | 可用按钮 | 后台行为 |
| --- | --- | --- |
| 运行中 / 已暂停 | 停止、重启 | 停止：先停运行中的依赖服务，再停目标，**不会自动恢复依赖服务**。重启：停依赖与目标，再启动目标并恢复依赖服务。 |
| 已停止 | 启动 | 先启动缺失的依赖服务，再启动目标。 |
| 启动中 / 停止中 / 未知 | 无按钮 | 显示「状态切换中…」，等待系统完成后再刷新。 |

需要弹出确认框的情况：

1. 目标有正在运行的依赖服务，或启动目标需要额外启动依赖服务；
2. 目标是 Windows 核心系统服务；
3. 同一操作涉及多个服务时，确认框会列出将要处理的服务（最多显示 4 个，其余汇总为「另有 N 个」）。

确认后才会真正调用 Windows 服务控制管理器。停止等待上限为 40 秒，启动等待上限为 55 秒；失败时会显示原因、已执行的步骤，并重新读取最新状态。核心服务被停止或重启后可能造成桌面、网络或系统功能异常，请只操作自己了解的服务。

## 快捷键

| 按键 | 作用 |
| --- | --- |
| `F5` / `Ctrl+R` | 立即刷新服务列表 |
| `Ctrl+F` | 聚焦搜索框并全选 |
| `Esc`（搜索框内） | 清空搜索词 |
| 鼠标滚轮 / `PageUp` / `PageDown` / `Home` / `End` | 滚动服务列表 |
| `Tab` / `Enter` / `Space` | 在对话框、按钮间键盘导航与确认 |
| 双击标题栏空白处 | 最大化 / 还原窗口 |
| 拖动标题栏空白处 | 移动窗口 |

## 已验证内容

- **真实 Windows 服务枚举与来源分类**：在当前 Windows 机器读取到 314 个服务（采集时 149 个运行中、165 个已停止；自动启动 100 个、手动启动 204 个、已禁用 9 个——数字随系统状态实时变化），来源分类为系统 273 个、用户安装 39 个、来源待确认 2 个。已核对中文/英文显示名、描述、PID、启动方式、登录身份、来源判定依据与核心服务标记。
- **真实界面渲染**：在 3840×2160 / 200% 缩放下以 1888×1184 物理像素渲染；同时验证了 990×650 逻辑像素的紧凑窗口布局（包含九个导航项、来源徽标和用户安装视图）。真实服务只读截图见 [04-real-services.png](screenshots/04-real-services.png) 与 [06-user-installed.png](screenshots/06-user-installed.png)。
- **核心自动化测试**：`58 passed, 0 failed`。在原有真实枚举、过滤/搜索/排序、停止、重启、依赖级联恢复、依赖启动、核心服务确认与幂等操作基础上，新增路径规范化、Windows 系统/用户安装/待确认分类、Microsoft 系统组件目录（含 Defender ATP）、单独安装的 Microsoft 应用、DriverStore 第三方驱动与来源筛选测试。
- **界面冒烟测试**：用内置演示后台走完「加载 → 切换全部服务 → 中文搜索数据库 → 切换到用户安装（7 个）→ 重启 Vault 数据库并恢复 ApiGateway → 查看确认弹窗 → 停止并验证列表和计数更新 → 紧凑窗口下的用户安装视图」全流程；两次经真实界面按钮路径执行的演示操作分别为重启和停止。悬停计时验证：450ms 时未显示且处于等待状态 → 1600ms 延迟后显示 → 滚轮后立即隐藏且不排队。GitHub 入口验证：`GitHub @Yukinsnow`、`github.com/yukinsnow/ServiceDeck`、链接地址与窗口控制按钮不重叠。结果全部 PASS，并已人工检查生成的界面截图。
- **启动器验证**：从项目目录执行 `启动服务管家.cmd --demo --ui-smoke=...`，成功复制程序到 `%LOCALAPPDATA%\ServiceDeck` 并运行完整界面测试。

> 真实系统服务会被工具实际停止或重启；自动化测试没有停止或重启本机任何真实服务，演示模式使用 14 个独立示例服务。真实控制操作在 UAC 授权后由 Windows `ServiceController` 执行。

## 文件与源码

```
service-deck/
├─ ServiceDeck.exe              # 可直接运行的 AnyCPU 程序（约 185 KB）
├─ 启动服务管家.cmd              # 推荐入口：复制到 LocalAppData 后启动
├─ screenshots/                 # 真实窗口渲染的界面截图
├─ Core.cs                      # 数据模型、查询、Windows 服务后端、演示后端
├─ Theme.cs                     # 调色板、字体、矢量图标与绘制工具
├─ Controls.cs                  # 按钮、搜索框、提示条、自定义标题栏
├─ Panels.cs                    # 侧边栏、概览卡片、虚拟化服务列表
├─ Dialogs.cs                   # 依赖项/核心服务确认与错误弹窗
├─ MainForm.cs                  # 主窗口、交互流程、自动刷新、冒烟测试
├─ Program.cs                   # 入口、UAC 自提升、DPI 与只读模式
├─ app.manifest                 # DPI 与通用控件清单
├─ assets/ServiceDeck.ico       # 多分辨率应用图标
├─ tests/CoreTests.cs           # 核心自动化测试（58 项）
├─ build.ps1 / build.cmd        # 无 SDK 依赖的编译脚本
├─ tools/make_icon.py           # 图标生成脚本（Pillow）
├─ tools/package.py             # 发布包生成脚本
└─ .gitignore                   # 忽略本地构建缓存和发布压缩包
```

## 重新编译与测试

环境要求：Windows 10/11，系统自带的 .NET Framework 4.8（包含 `csc.exe`）。不需要安装 Visual Studio、.NET SDK 或 Python。

```bat
build.cmd
build.cmd -Test
```

脚本会在项目目录生成 `ServiceDeck.exe`；加 `-Test` 还会编译并运行核心测试。运行 `python tools\package.py` 可重新生成发布压缩包。直接调用 PowerShell 版本：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

内部诊断用参数（通常不需要）：

- `ServiceDeck.exe --readonly`：无管理员权限的只读真实服务视图。
- `ServiceDeck.exe --demo`：离线演示后台。
- `ServiceDeck.exe --elevated`：由程序自身或脚本以管理员身份启动时使用。
- `ServiceDeck.exe --demo --ui-smoke=<目录>`：运行界面冒烟测试并输出截图和日志。
- `ServiceDeck.exe --readonly --ui-capture=<目录>`：读取真实服务并输出来源分类只读预览截图。

## 说明

- 管理的是 **Windows 服务**（服务控制管理器中的 `Win32` 服务），不是任务管理器中的任意桌面进程，也不包含内核驱动。需要管理普通后台进程时，这不在本工具当前范围内。
- 程序不会修改启动类型、登录身份、恢复策略或可执行路径；「启动中/停止中」由系统状态实时给出。
- 界面使用微软雅黑 UI 字体；缺少该字体的精简 Windows 环境会使用系统回退字体，布局可能略有差异。
- 所有文件均可在本机离线编译，无需联网下载依赖。
