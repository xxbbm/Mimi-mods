# Mimi-mods · 逃离后室启动器

> **请勿商用。** 含新版界面的 Mimi-mods 4.11 仅供非商业使用。可按[非商业许可](LICENSE)学习、修改和分享。分发时请保留署名和许可声明。此前按 MIT 发布的代码及第三方组件的许可见[下方说明](#源码来源与许可)。

用一个 Windows 窗口管理《逃离后室》的模组、按键和手柄映射，也可管理《求生之路 2》的本地模组。**安装前可以预览文件改动，安装后可以恢复上一步。**

默认构建使用 4.11 的[新版 WPF 界面](src/DawnUI)。从左侧切换游戏、按键和外观，首页可直接进入手柄映射或按键宏。下图为只用仓库源码编译的界面。

![Mimi-mods 4.11 新版界面，左侧为导航，右侧是模组卡片、手柄映射与按键宏](docs/launcher.png)

## 从源码运行

在 64 位 Windows 10 或 11 上，使用 .NET Framework 4.8 和 Windows PowerShell 5.1 或新版 PowerShell。打开项目根目录，运行下面两条命令。

```powershell
.\build.ps1
.\bin\Mimi-mods.exe
```

若 Windows PowerShell 提示本机禁用了脚本，请先检查脚本内容。对于可信的本地源码，可在系统策略允许时用 `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1` 构建，此设置只对本次进程生效。

脚本调用系统自带的 C# 编译器。首次构建从 NuGet 下载 [Nefarius.ViGEm.Client 1.21.256](https://www.nuget.org/packages/Nefarius.ViGEm.Client/1.21.256)，核对包与 DLL 的 SHA-256 后缓存到 `.cache`。离线构建可传入 `-ClientPackage` 和该版本的本地 `.nupkg` 路径。

## 需要哪些本地文件

**源码可独立编译和启动。** 已有 4.11 配套文件时，将编译出的 `Mimi-mods.exe` 放在它们旁边即可。请保留配套文件的原名。

| 本地文件 | 可用功能 |
| --- | --- |
| 只有 `Mimi-mods.exe` | 使用新版界面，浏览两款游戏的模组，编辑按键、设置宏、管理本地备份、更换背景 |
| 同目录另有 `mmsjdy-mods.pack` | 安装资源包中的常规模组，包括自动寻路、F1 房间管理，管理求生之路 2 的本地模组 |
| 同目录再放入原版 `mmsjdy-mods.exe` | 安装盖亚枪械时读取武器菜单配图，界面可使用原版游戏图标和动态壁纸 |

新版界面、自动寻路、盖亚枪械与房间管理的脚本均随源码提供。仓库不提供游戏、第三方模组包、配套原版程序或其中的游戏美术资源。未提供原版程序时会显示项目图标和内置静态背景。应用核对原版程序的大小和 SHA-256 后，只读提取所需资源。配套的 `.pack` 大小为 3,102,277,884 字节。

键鼠模拟虚拟手柄需要本机安装 ViGEmBus。默认构建不打包驱动。需要离线安装入口时，可给构建脚本传入 `-DriverInstaller` 及本机的 `ViGEmBus_1.22.0_x64_x86_arm64.exe` 路径，脚本会验证文件摘要。手柄转键鼠不依赖该驱动。

## 第一次使用

1. 退出游戏。在「逃离后室」页核对自动识别的游戏目录，或点击「选择目录」。
2. 勾选要保留的模组，点击「应用并更新」。确认窗口会列出新增、更新和移出的文件数量。**取消勾选已安装的项目会将其移出。**
3. 若要撤销，点击「恢复上一步」。后室文件备份位于游戏目录的 `.mmsjdy-mods-backups`，操作中断时先恢复再继续。
4. 「后室按键」单独管理 `Input.ini`，保存前会检测其他程序的改动。手柄映射和按键宏可在「手柄映射」中配置。

求生之路 2 的部分选项会改动游戏程序或安装第三方插件。使用前请核实来源与游戏版本，遵守服务器规则。清理功能会先列出计划，请逐项核对后再确认。

## 开发与测试

```powershell
.\build.ps1 -Test
```

测试包括模拟输入、宏录制与回放、按键配置的写入和恢复、路径检查、同名文件保护、4.11 脚本校验、新版导航与四个 WPF 页面的切换。运行前请退出游戏。测试使用临时目录，不写入实际游戏目录。

若要验证配套资源，可将 `bin\LauncherTests.exe` 复制到资源所在的临时文件夹。只有资源包时运行 `.\LauncherTests.exe --pack-only`，配有原版程序和资源包时运行 `.\LauncherTests.exe --paired`。两种模式都会在临时游戏目录测试视野模组的安装、重复安装检查与回滚。

| 目录 | 主要内容 |
| --- | --- |
| [src/Backrooms](src/Backrooms) | 游戏定位、安装计划、文件校验、备份恢复与按键配置 |
| [src/DawnUI](src/DawnUI) | 4.11 新版界面、侧栏、模组卡片、主题、设置与对话框 |
| [src/UI](src/UI) | WPF 主窗口、界面状态、托盘和退出逻辑 |
| [src/Mapping](src/Mapping) | 键鼠与手柄映射、宏编辑器和回放 |
| [src/Left4Dead2](src/Left4Dead2) | 工坊清单、载入顺序、批量操作与清理预览 |
| [resources](resources) | 模组索引、资源摘要、默认键位、应用图标和三连 ESC 脚本 |
| [resources/overlays](resources/overlays) | 自动寻路、盖亚枪械和房间管理的 4.11 版 Lua 脚本及确认界面 |
| [tests](tests) | 无需实际游戏文件即可运行的测试 |

## 源码来源与许可

本项目基于米米世界大玉的 4.11 版。新版界面、手柄、托盘和求生之路 2 模块来自开发工程。缺失的主窗口、安装管理和键位处理代码经作者授权从对应的 .NET 程序恢复，4.11 的更新脚本也取自该版本。程序内可在「外观」页底部查看许可与署名。

- **当前完整版本仅供非商业使用。** 新界面、新增脚本及整合改动采用 [PolyForm Noncommercial 1.0.0](LICENSE)。请保留米米世界大玉（xxbbm）及相关作者的署名。
- [此前发布的版本](https://github.com/xxbbm/Mimi-mods/tree/770b8108e7d8f3b3886a9643ec2e95d8d98dbb3b)中已按 [MIT](LICENSES/Core-MIT.txt) 授权的代码继续适用该许可。该授权不涵盖后续加入的非商业内容。
- 界面和部分脚本参考清晨方白晓的 [DawnUI](https://github.com/csuyincs-creator/dawnui)。请一并保留 [DawnUI 许可与署名](THIRD_PARTY/DawnUI.md)及 [ViGEm.NET 许可](THIRD_PARTY/ViGEm.NET.txt)。游戏、工坊内容、壁纸及驱动的权利归各自权利人所有。
