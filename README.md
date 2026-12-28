# MMSJDY · 逃离后室启动器

用一个 Windows 窗口管理《逃离后室》的模组、按键和手柄映射，也可管理《求生之路 2》的本地模组。**安装前可以预览文件改动，安装后可以恢复上一步。**

![开源版主界面，展示模组选项、手柄映射入口和恢复按钮](docs/launcher.png)

## 从源码运行

在 64 位 Windows 10 或 11 上，使用 .NET Framework 4.8 和 Windows PowerShell 5.1 或新版 PowerShell。打开项目根目录，运行下面两条命令。

```powershell
.\build.ps1
.\bin\MMSJDY.Open.exe
```

若 Windows PowerShell 提示本机禁用了脚本，请先检查脚本内容。对于可信的本地源码，可在系统策略允许时用 `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1` 构建，此设置只对本次进程生效。

脚本调用系统自带的 C# 编译器。首次构建从 NuGet 下载 [Nefarius.ViGEm.Client 1.21.256](https://www.nuget.org/packages/Nefarius.ViGEm.Client/1.21.256)，核对包与 DLL 的 SHA-256 后缓存到 `.cache`。离线构建可传入 `-ClientPackage` 和该版本的本地 `.nupkg` 路径。

## 需要哪些本地文件

**源码可独立编译和启动。** 仓库不提供游戏、原版程序或模组资源包。已有 4.11 配套文件的用户，可把编译出的 `MMSJDY.Open.exe` 放在它们旁边，保留原来的文件名。

| 本地文件 | 可用功能 |
| --- | --- |
| 只有 `MMSJDY.Open.exe` | 浏览 12 项后室模组与 91 项求生之路 2 工坊条目，编辑按键、设置宏、管理本地备份、更换背景 |
| 同目录另有 `mmsjdy-mods.pack` | 安装资源包中的常规模组，支持求生之路 2 的资源管理 |
| 同目录再放入原版 `mmsjdy-mods.exe` | 读取自动寻路、盖亚武器、F1 房间管理所需的更新文件，以及原版动态壁纸资源 |

应用会检查原版程序的文件大小和 SHA-256，只以反射只读模式提取资源。版本不符时，受影响的模组会停止安装。配套的 `.pack` 大小为 3,102,277,884 字节。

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

测试包括模拟输入、宏录制与回放、按键配置的写入和恢复、路径检查、同名文件保护以及四个 WPF 页面的创建与切换。运行前请退出游戏。测试使用临时目录，不写入实际游戏目录。

若要验证配套资源，可将 `bin\LauncherTests.exe` 复制到资源所在的临时文件夹。只有资源包时运行 `.\LauncherTests.exe --pack-only`，配有原版程序和资源包时运行 `.\LauncherTests.exe --paired`。两种模式都会在临时游戏目录测试视野模组的安装、重复安装检查与回滚。

| 目录 | 主要内容 |
| --- | --- |
| [src/Backrooms](src/Backrooms) | 游戏定位、安装计划、文件校验、备份恢复与按键配置 |
| [src/UI](src/UI) | WPF 主窗口、外观、托盘和退出对话框 |
| [src/Mapping](src/Mapping) | 键鼠与手柄映射、宏编辑器和回放 |
| [src/Left4Dead2](src/Left4Dead2) | 工坊清单、载入顺序、批量操作与清理预览 |
| [resources](resources) | 模组索引、资源摘要、默认键位、应用图标和三连 ESC 脚本 |
| [tests](tests) | 无需实际游戏文件即可运行的测试 |

## 源码来源与许可

本项目基于米米世界大玉的 4.11 版。手柄、托盘、基础界面扩展和求生之路 2 模块来自开发工程。缺失的主窗口、安装管理和键位处理代码经作者授权从对应的 .NET 程序恢复，再整理为可直接编译的源码。开源版采用基础 WPF 界面和内置静态背景，未打包 DawnUI。

本项目自有代码采用 [MIT 许可证](LICENSE)。ViGEm.NET 的许可保留在 [THIRD_PARTY](THIRD_PARTY/ViGEm.NET.txt)。第三方游戏、工坊内容、壁纸、驱动及原版程序中的 [DawnUI](https://github.com/csuyincs-creator/dawnui/blob/main/LICENSE.md) 等组件由各自的权利人授权，均不在本项目 MIT 授权范围内。
