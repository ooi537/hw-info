# HwInfoCS (WinUI 3) - 拉取式硬件信息管理系统

C/S 架构的硬件信息采集与资产管理工具。服务端发现局域网内在线客户端，**选中后主动拉取**其硬件信息。
本项目是 `hw-info-cs`（WPF 版）的 WinUI 3 重构版：通信协议、采集逻辑、端口完全一致，界面改用 WinUI 3（Windows App SDK 2.7）。

## 与 WPF 版（hw-info-cs）的差异

| 项目 | WPF 版 | WinUI 3 版 |
|------|--------|------------|
| 界面框架 | WPF | WinUI 3 / Windows App SDK 2.7.2 |
| 目标框架 | `net10.0-windows` | `net10.0-windows10.0.26100.0`（最低 Windows 10 1809） |
| 窗口尺寸/位置/标题栏 | `Window.Width/Height` 等 | `AppWindow.Resize/Move/TitleBar`（`src/Common/WindowHelper.cs`） |
| 托盘图标 | `System.Windows.Forms.NotifyIcon` | 纯 Win32 `Shell_NotifyIcon`（`Shared/TrayIcon.cs`） |
| 提示框 | `MessageBox` | `ContentDialog`；启动失败时用 Win32 `MessageBox` |
| 保存文件 | `Microsoft.Win32.SaveFileDialog` | `FileSavePicker` |
| 客户端列表 | `DataGrid` | `ListView` + 固定列宽表格（WinAppSDK 2.7.2 程序集中没有 `DataGrid`） |
| 时间/状态列 | `Binding StringFormat` + `IValueConverter` | 视图模型上的文本属性（WinUI 3 的 `Binding` 没有 `StringFormat`） |
| 后台线程更新界面 | `Dispatcher.Invoke` | `DispatcherQueue.TryEnqueue` |
| 在线客户端数据 | 后台线程直接改界面绑定的对象 | 界面持有副本，在 UI 线程同步（`OnlineClient.Clone/CopyFrom`） |
| 采集拉取 | 在 UI 线程上同步读网络，最长卡 3 秒 | 整体放到后台线程 |
| 项目分层 | `ServerService`/`OnlineClient` 在 Server 项目 | 全部移入 Shared，Client/Server 只剩界面；测试项目只引用 Shared |

## 目录结构

```
<工程根目录>/
├── HwInfoCS.slnx
├── assets/rwl.ico                 # 窗口与托盘图标（取自原项目 HW_info\rwl.ico）
└── src/
    ├── Common/WindowHelper.cs     # 两个应用共用的窗口初始化（链接进各工程）
    ├── HwInfoCS.Shared/           # 与 UI 无关的核心库
    │   ├── NetConst.cs            # 端口 51528 / 51529
    │   ├── HwInfo.cs              # 数据模型（26 项）
    │   ├── HwInfoText.cs          # 明细行 / 纯文本预览
    │   ├── HwInfoCsv.cs           # CSV 导出
    │   ├── Protocol.cs            # NetMessage / HeartbeatInfo
    │   ├── TcpFrame.cs            # 4 字节长度前缀帧
    │   ├── SysinfoCollector.cs    # WMI / 注册表 / EDID 采集
    │   ├── ClientSettings.cs      # client_settings.json
    │   ├── ClientService.cs       # 心跳定时器 + 指令监听
    │   ├── ServerService.cs       # 心跳监听 + 在线列表 + PullAsync
    │   ├── OnlineClient.cs        # 在线客户端
    │   ├── CrashLogger.cs         # 崩溃日志
    │   ├── NativeMethods.cs       # Win32 MessageBox / GetDpiForWindow
    │   └── TrayIcon.cs            # Win32 托盘图标
    ├── HwInfoCS.Client/           # 客户端 (exe: HwInfoClient)
    ├── HwInfoCS.Server/           # 服务端 (exe: HwInfoServer)
    └── HwInfoCS.Test/             # 联调测试（控制台）
```

## 通信流程与端口

1. 客户端启动 → 每 5 秒 UDP 心跳（HostName / Ip / CmdPort / UserName）发到 `51528`
2. 服务端监听 `51528` → 维护在线客户端（30 秒无心跳剔除）
3. 服务端选中客户端 → 点"采集选中客户端" → TCP 连接其 `51529` 发送 `CollectRequest`
4. 客户端收到指令 → `SysinfoCollector.Collect()` 采集并回传 `CollectResponse`
5. 服务端右侧显示详情，可导出 CSV（当前 / 全部）

| 端口 | 协议 | 用途 |
|------|------|------|
| 51528 | UDP | 客户端心跳 → 服务端 |
| 51529 | TCP | 服务端采集指令 → 客户端 |

客户端设置里的服务端 IP 默认 `255.255.255.255`（同网段广播）；跨网段需填服务端实际 IP。

## 构建与运行

环境要求：

- Windows 10 1809 及以上 / Windows 11，x64
- .NET 10 SDK（本机当前**没有安装**，见下方"验证状态"）
- 首次构建需联网还原 NuGet 包：`Microsoft.WindowsAppSDK` 2.7.2、`System.Management` 8.0.0
- 用 Visual Studio 打开 `HwInfoCS.slnx` 时需要"WinUI 应用程序开发"工作负载；只用命令行构建则不需要 VS

```bash
cd <工程根目录>   # 本地目录名是 hw-info-winui3，克隆仓库后就是仓库目录
dotnet restore HwInfoCS.slnx
dotnet build HwInfoCS.slnx

dotnet run --project src/HwInfoCS.Server      # 服务端
dotnet run --project src/HwInfoCS.Client      # 客户端（另一台机器或本机）
dotnet run --project src/HwInfoCS.Test        # 联调：服务端 + 内嵌客户端自采集
```

两个应用都是非打包（unpackaged）WinUI 3 应用，工程里已设 `WindowsAppSDKSelfContained=true`，构建产物自带 Windows App SDK 运行时。

## 发布

WinUI 3 应用发布为**文件夹**（exe + 依赖），目标机器不需要安装 .NET 或 Windows App SDK 运行时：

```bash
dotnet publish src/HwInfoCS.Server -c Release -r win-x64 --self-contained true -o publish/Server
dotnet publish src/HwInfoCS.Client -c Release -r win-x64 --self-contained true -o publish/Client
```

两个 publish 不要并行执行（NuGet 还原会因文件锁冲突失败）。

> WPF 版用的是单文件 exe。WinAppSDK 2.7 的单文件发布需要额外配置（`EnableMsixTooling`、`IncludeAllContentForSelfExtract`、`WindowsAppSdkUndockedRegFreeWinRTInitialize`，且要在程序入口前设置 `MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY`），本工程没有配置也没有验证，请使用上面的文件夹发布。

## 客户端配置

界面可设置服务端 IP、是否附带已安装应用程序列表，以及姓名 / 位置 / 主机条码 / 显示器条码 / 备注等资产登记字段。
配置保存在程序目录的 `client_settings.json`，随采集结果一并上报。关闭按钮只是隐藏到托盘，右键托盘图标 →"退出"才真正结束。

## 已知限制

- 仅支持 x64。
- 发布方式为文件夹发布，单文件发布未配置、未验证。
- 图标 `assets/rwl.ico` 是二进制文件：如果克隆或下载的工程里没有它（例如通过只支持文本的方式上传），工程仍可构建，窗口和托盘会使用系统默认图标；把原项目的 `rwl.ico` 放到 `assets/` 即可恢复。

## 验证状态

本机没有 .NET SDK（只有 .NET 8 运行时和 Visual Studio 18 的 MSBuild），因此**没有执行 `dotnet build` / MSBuild 的 XAML 编译，也没有实际运行过界面和联调**。已做的静态验证：

- 用 Visual Studio 自带的 Roslyn 对四个工程做语义编译（引用本机 NuGet 缓存中的 WinAppSDK 2.7.2 与 Windows SDK 10.0.26100 程序集，XAML 生成的 `x:Name` 字段用桩代码代替）：0 错误
- 逐个 XAML 元素、属性、事件、附加属性、`{StaticResource}` 键、`{Binding}` 路径对照 WinAppSDK 2.7.2 元数据校验：0 错误
- 托盘图标的 `NOTIFYICONDATAW` 结构按 MSDN 定义核对

首次在有 .NET SDK 的机器上构建时如遇问题，最可能出在 XAML 编译环节和托盘图标（Win32 P/Invoke）上。
