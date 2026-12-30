# Mimi-mods · 逃离后室与求生之路 2 模组管理器

> **请勿商用。** 含新版界面的 Mimi-mods 仅供非商业使用。可按[非商业许可](LICENSE)学习、修改和分享。分发时请保留署名和许可声明。此前按 MIT 发布的代码及第三方组件的许可见[下方说明](#源码来源与许可)。

[**下载 Windows 安装器**](https://mimi.pwpxx.top/Mimi-mods-Setup.exe)　·　[官网与图文教程](https://mimi.pwpxx.top/)　·　[GitHub 发行版](https://github.com/xxbbm/Mimi-mods/releases/tag/v4.11.2.9)　·　[备用官网](https://mimi-mods.vercel.app/)

在一个 Windows 窗口里管理《逃离后室》和《求生之路 2》的模组、按键、手柄和按键宏。可以在[官网](https://mimi.pwpxx.top/)直接点选卡片、打开工具、切换配色。网页体验不会修改本机游戏文件。

## 4.11.2.9 修复滚轮双向下蹲

退出游戏，在「按键」中选一个动作，连续按下想用的键，最后点「确认保存」。全部 27 个键鼠动作都能绑定多个按键，每个键可独立触发。添加新键会保留原键，点键名旁的 × 可单独移除。要全部重选，点「清空」后再添加。

**从 4.11.2.8 更新**　如果原来绑定了滚轮上下，退出游戏后打开「按键」→「下蹲」，再点一次「滚轮双向」并确认保存。启动器会把两个方向合成一条 `MouseWheelAxis`。已显示为一个「滚轮双向」按键时，无需重设。

**同时用滚轮和右键下蹲**　选择「下蹲」，点「滚轮双向」，再按鼠标右键。想保留左 Ctrl 或添加其他键，可以一起保存。点 × 只移除对应的键。右键默认也用于「次要操作」，保存前会提示共用按键，确认保存后两个动作都保留。需要撤销时点「恢复备份」。

## 游戏内菜单和导航

**已经装过旧版？** 先退出游戏，用新版安装器选原来的文件夹更新。保留原来的 `.pack`，打开新版启动器，核对勾选后点 **应用并更新 → 确认应用**。只有完成这一步，新菜单和修复才会写进游戏目录。

| 默认按键 | 功能 |
| --- | --- |
| F1 | 房主查看成员和房间保护，顶部跟随当前关卡变化 |
| M | 导航与目标选择，局部地图显示实测轮廓，改进洞穴高低差和断路后的重试 |
| B | 枪械商店，选择狂徒或幻影。成员管理统一放在 F1 |

这三项共用一个靠左上角的菜单，选中一项时会联动选择，打开后可以用鼠标切换。更好的聊天可独立安装，平时自动收起。退出游戏后在启动器左上角打开 **MM → 游戏内设置**，可修改三个快捷键、菜单大小和聊天框宽高。普通游戏操作在「按键」里改。

修正了部分开镜命中、实体识别、幻影击倒队友及跨地图导航的问题。画像解谜增加顺序提示。导航小地图只反映已探测的附近区域，关卡机关、隧道和移动物体请以游戏画面为准。

[加入 QQ 交流群](https://qm.qq.com/q/bkAeZlsJB8) · [在爱发电支持作者](https://afdian.com/a/hook0)

## 自动检查 Windows 组件

双击 [Mimi-mods-Setup.exe](https://mimi.pwpxx.top/Mimi-mods-Setup.exe) 即可。安装器会自动检查 .NET Framework 4.8，系统已有 4.8 或更高版本时直接进入安装界面。

- 看到「还差一个 Windows 组件」时，点 **安装并继续**。安装器会从微软下载约 121 MB，核对文件和数字签名。按 Windows 和微软的提示确认后，安装会自动继续。
- 如需重启，请先保存工作，重启后再打开安装器。程序不会自动重启电脑。下载失败可以点「重试」，也可以从[微软官网](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48)选择 4.8 运行时。
- 直接打开启动器、离线包和补丁需要电脑已有运行环境。只有 Windows 安装器自带上述检测和补装入口。

## 4.11.2.5 修复 Steam 目录链接导致的卸载失败

如果旧版提示「文件夹或文件含链接」，请完全退出启动器，下载[更新补丁](https://mimi.pwpxx.top/Mimi-mods-4.11.2.9-Backrooms-Patch.zip)，把解压出的 `Mimi-mods.exe` 复制到原安装文件夹，替换同名文件。保留已有的 `.pack`，从原目录打开新版再卸载。

Steam 库或游戏文件夹使用本机目录联接时，确认窗口展示实际有安装记录的游戏路径。没有安装记录的游戏会跳过。游戏内部的文件、备份与模组目录仍会检查链接，无法核实的旧版已还原备份会保留。不要手动删除游戏文件夹或改动 Steam 链接。

## 导出崩溃记录

游戏闪退后，先保留当时的模组配置。点左上角 **MM → 导出崩溃记录**，核对摘要后点 **保存到桌面** 或 **复制摘要**。把文本发给作者时，请附上出错前的操作、所在地图、房主或加入者身份。无需发送存档、完整日志或转储文件。

仅在点击后读取本机两个游戏最近 30 天的报错，每款最多 5 条。摘要列出能确认的时间、异常类型、模块偏移和当前模组状态。不会自动上传。若只有转储文件，仅检查出现时间。未检测到报错，也可导出当前模组状态。网页预览无法读取本机记录。

## 一键卸载

退出游戏，打开启动器，点左上角 **MM → 卸载 Mimi-mods**，核对路径后点 **确认卸载**。用 4.11.2.4 或更新的安装器安装或更新的玩家，也可以在 Windows「设置 → 应用 → 已安装的应用」中找到 Mimi-mods。解压版直接在启动器内操作。

- 清理当前启动器、配套资源包、对应的桌面快捷方式、设置、按键宏、手柄映射和内置浏览器缓存。想保留按键宏，请先导出。
- 根据安装记录移除这两款游戏中的模组，核对备份后恢复原件。旧版用过其他游戏目录时，可在确认前点「补充游戏目录」。游戏、存档、其他来源的模组、单独下载的压缩包和共享驱动会保留。
- 遇到文件被改过或备份不完整，程序会保留相关文件或暂停卸载，显示需要核对的位置。还有另一份安装时，会保留共用设置和游戏模组。只想移除后室模组时，仍可在「后室」页点「卸载模组」。

### 下载与更新

安装器和启动器里的「下载模组包」现在支持 GitHub 直连、R2 和 **12 条备用镜像**。点下载后自动测速，慢了或断了就换线续传，不用自己挑地址。多条线路速度相近时，不同玩家会分散到不同线路。每个分卷都要通过程序内置的 SHA-256 校验。

**所有旧版用户**均可复用校验通过的资源包。更新启动器后，请重新核对勾选并点一次「应用并更新」。

下载完整离线包时，可在电脑版 Chrome 或 Edge 打开[官网](https://mimi.pwpxx.top/)的「更多下载」，选择「试试多线路下载」。它会从 5 条第三方镜像中自动换线，按 4 MiB 分块校验和保存。请保留网页直到显示保存完成。浏览器不支持时，仍可直接下载。

| 使用情况 | 下载 |
| --- | --- |
| 第一次安装，或还想选装求生之路 2 | [Windows 安装器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.9/Mimi-mods-Setup.exe) |
| 只玩后室，想一次下完后离线装 | [后室完整包，约 625 MB](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.9/Mimi-mods-4.11.2.9-Backrooms-Offline.zip) |
| 已有 `Mimi-4.11-backrooms.pack` | [更新补丁，约 294 MB](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.9/Mimi-mods-4.11.2.9-Backrooms-Patch.zip) |
| 仍有联机闪退，想检查本机报错 | [联机排查工具，约 109 KB](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.9/Mimi-mods-4.11.2.9-Report-Only.zip) |

完整包和补丁已附带排查工具。解压后请先阅读「使用说明」。如果需要反馈，请在检查本机生成的摘要后，只分享文本和出错步骤。请勿发送账号、存档或转储文件。工具不会自动上传资料。多人游戏仍需要网络和游戏本体。

## 下载安装

1. 在 64 位 Windows 10 或 11 上打开 `Mimi-mods-Setup.exe`。请先安装游戏本体。安装器会自动检查 .NET Framework 4.8。
2. 只玩后室就点「开始安装」，共约 **632 MB**。打开「求生之路 2」开关会额外下载 **2.77 GB**。默认优先在 `D:\Mimi-mods` 安装、自动建文件夹并创建桌面快捷方式。D 盘不可用会优先寻找其他非系统盘，安装到系统盘前会提示。
3. 安装好后点「打开 Mimi-mods」。退出游戏，确认游戏目录，勾选模组，再点「应用并更新」。下载模组包本身不会改动游戏。

**后面再装求生也可以。** 在启动器里点「求生 2」→「下载模组包」，确认后即可补装。也可以重新打开安装器，选择原目录再勾选。

安装器和启动器补装功能会在下载资源前对 GitHub 和备用线路进行小范围测速，优先选择响应快的线路。连接失败、长时间过慢或文件损坏会自动尝试其他线路。备用线路见[下载说明](installer/README.md)，每卷都按程序内置的 SHA-256 校验。下载中断后，请保留未完成的文件，选择同一个安装位置继续。安装器未做代码签名，可核对[文件校验值](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.9/SHA256SUMS.txt)。

**离线安装**　请取用 [4.11.2.9 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.9/Mimi-mods.exe)和 [4.11 资源分卷](https://github.com/xxbbm/Mimi-mods/releases/tag/v4.11)。将 `Mimi-mods.exe` 和 `backrooms-01.bin` 至 `backrooms-04.bin`，放在安装器旁的 `Mimi-mods-files` 文件夹。选装求生 2 时再放入 `l4d2-01.bin` 至 `l4d2-28.bin`。安装器只会下载缺失或校验失败的文件。

[新版界面](ui)用 WPF 承载 WebView2，界面与图片都内置在程序里。缺少 [WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)时会启用兼容界面。使用 `Mimi-mods.exe --classic` 也可以主动打开兼容界面。

## 已经安装过，怎么更新？

- **从 4.11 升级**　先退出旧版，运行[新版安装器](https://mimi.pwpxx.top/Mimi-mods-Setup.exe)，确认是原来的 `Mimi-mods` 文件夹，点「更新启动器」。已通过校验的模组包会继续使用。安装器只会替换已知的官方旧版程序。自行修改过的程序请保留，另选空目录安装。
- **从 4.11.1 开始**　启动时会在后台查询 [GitHub 最新正式版](https://github.com/xxbbm/Mimi-mods/releases/latest)。检查只请求版本和发行文件信息，GitHub 不通时会查询官网。点顶部新版提示，再选「下载更新」才会保存安装器。下载完成后可选「稍后安装」或「退出并打开安装器」。也可点左上角 **MM → 检查更新**。离线时仍能使用现有版本。

![Mimi-mods 新版界面，左侧为导航，右侧是模组卡片、手柄映射与按键宏](docs/launcher.png)

## 从源码运行

在 64 位 Windows 10 或 11 上，使用 .NET Framework 4.8 和 Windows PowerShell 5.1 或新版 PowerShell。打开项目根目录，运行下面两条命令。

```powershell
.\build.ps1
.\bin\Mimi-mods.exe
```

若 Windows PowerShell 提示本机禁用了脚本，请先检查脚本内容。对于可信的本地源码，可在系统策略允许时用 `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1` 构建，此设置只对本次进程生效。

使用系统自带的 C# 编译器。首次构建从 NuGet 获取 [Nefarius.ViGEm.Client 1.21.256](https://www.nuget.org/packages/Nefarius.ViGEm.Client/1.21.256) 和 [WebView2 SDK 1.0.3405.78](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3405.78)，从驱动作者的 GitHub 发行页获取官方离线安装包。构建时核对 SHA-256，文件缓存在 `.cache`。离线构建可以传入 `-ClientPackage`、`-WebViewPackage` 和 `-DriverInstaller` 指向本地文件。

## 已有本地文件时怎么用

**编译前需要对应的界面素材。** 首次构建会自动获取并校验 [开发者素材包](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.9/Mimi-menu-art-4.11.2.9.zip)。离线构建可传入 `-MenuPackage`，详见[游戏菜单构建](resources/menus/public/README.md)。 已有 4.11 配套文件时，将编译出的 `Mimi-mods.exe` 放在它们旁边即可。请保留配套文件的原名。

| 本地文件 | 可用功能 |
| --- | --- |
| 只有 `Mimi-mods.exe` | 使用新版界面，浏览两款游戏的模组，编辑按键、设置宏、管理本地备份、更换背景 |
| `Mimi-4.11-backrooms.pack` | 在线安装器下载的后室模组包 |
| `Mimi-4.11-l4d2.pack` | 可选的求生之路 2 模组包 |
| 原版 `mmsjdy-mods.pack` | 旧版整包，包含上面两部分。保留原名即可直接使用 |
| 原版 `mmsjdy-mods.exe` | 可选，读取原版动态壁纸 |

桌面界面、游戏图标和游戏菜单脚本随源码提供。菜单贴图与播放组件见同版本的开发者素材包。模组包按游戏分卷存放在 GitHub Releases，普通用户只需下载安装器。原版程序不随安装器分发。新版界面内置走廊场景和分层动态背景，不需要原版程序。原版整包大小为 3,102,277,884 字节。

键鼠模拟手柄需要 ViGEmBus。在「手柄映射」点「一键安装驱动」即可使用内置的 [ViGEmBus 1.22.0](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0)。请确认 Windows 提示的发布者为 Nefarius Software Solutions e.U.。驱动已停止维护，仅在使用此功能时安装。实体手柄转键鼠无需该驱动。构建时加 `-WithoutDriver` 可排除安装包。

## 第一次使用

安装器和启动器都有首次使用教程。点「下一步」才会继续，也可以点「跳过教程」。首次打开「手柄映射」和「按键宏」时分别有独立教程。随时点左上角 **MM** 打开设置，就能重看对应的教程，或切换简体中文、繁體中文、English。启动器设置里还能调节动效和卡片展开速度。

1. 退出游戏。在「逃离后室」页核对自动识别的游戏目录，或点击「选择目录」。
2. 勾选要保留的模组，点击「应用并更新」。确认窗口会列出新增、更新和移出的文件数量。**取消勾选已安装的项目会将其移出。**
3. 若要撤销，点击「恢复上一步」。后室文件备份位于游戏目录的 `.mmsjdy-mods-backups`，操作中断时先恢复再继续。
4. 「后室按键」单独管理 `Input.ini`，保存前会检测其他程序的改动。首页分别提供「手柄映射」和「按键宏」，F12 可紧急停用按键宏。

求生之路 2 的部分选项会改动游戏程序或安装第三方插件。使用前请核实来源与游戏版本，遵守服务器规则。清理功能会先列出计划，请逐项核对后再确认。

## 开发与测试

```powershell
.\build.ps1 -Test
.\build.ps1 -DesktopTest -Screenshots .cache\screens
```

测试包括模拟输入、宏录制与回放、按键配置的写入和恢复、路径检查、同名文件保护、4.11 脚本校验、兼容界面的四个页面。`-DesktopTest` 需要 WebView2 运行时，检查新版六个页面、日夜切换、本地按键恢复、映射与宏保存、教程回放、语言切换和更新提示。运行前请退出游戏。测试使用临时目录，不写入实际游戏目录。

将 `bin\LauncherTests.exe` 复制到资源所在的临时文件夹，可用 `--base-only` 验证仅后室安装，用 `--pack-only` 验证两个独立包或原版整包，用 `--paired` 验证原版程序及整包。加上 `--all-files` 会逐项读取并校验文件，无需运行游戏或第三方插件。测试还会在临时游戏目录检查安装与回滚。

安装器、官网和资源分卷的构建步骤见[发布说明](installer/README.md)。

| 目录 | 主要内容 |
| --- | --- |
| [src/Backrooms](src/Backrooms) | 游戏定位、安装计划、文件校验、备份恢复与按键配置 |
| [ui](ui) | 两端共用的布局、动效、主题，分别连接 Windows 功能与网页体验 |
| [src/Desktop](src/Desktop) | WebView2 宿主、托盘、文件操作与本地消息接口 |
| [src/DawnUI](src/DawnUI) | 兼容界面、主题、控件与对话框 |
| [src/UI](src/UI) | WPF 主窗口、界面状态、托盘和退出逻辑 |
| [src/Mapping](src/Mapping) | 键鼠与手柄映射、宏编辑器和回放 |
| [src/Left4Dead2](src/Left4Dead2) | 工坊清单、载入顺序、批量操作与清理预览 |
| [resources](resources) | 模组索引、资源摘要、默认键位、应用图标和三连 ESC 脚本 |
| [resources/overlays](resources/overlays) | 自动寻路、盖亚枪械、房间管理的脚本与配图 |
| [installer](installer) | Windows 安装器，分卷校验、断点续传及资源发布工具 |
| [site](site) | 官网、DawnUI 交互组件和实机截图 |
| [tests](tests) | 无需实际游戏文件即可运行的测试 |

## 源码来源与许可

界面与交互设计由米米世界大玉（xxbbm）主导。项目基于作者的 4.11 版，手柄、托盘、兼容界面和求生之路 2 模块来自原开发工程。缺失的主窗口、安装管理和键位处理代码经作者授权从对应的 .NET 程序恢复，4.11 的更新脚本也取自该版本。程序内可在「外观」页底部查看许可与署名。

- **当前完整版本仅供非商业使用。** 新界面、新增脚本、安装器、官网及整合改动采用 [PolyForm Noncommercial 1.0.0](LICENSE)。请保留米米世界大玉（xxbbm）及相关作者的署名。
- [此前发布的版本](https://github.com/xxbbm/Mimi-mods/tree/770b8108e7d8f3b3886a9643ec2e95d8d98dbb3b)中已按 [MIT](LICENSES/Core-MIT.txt) 授权的代码继续适用该许可。该授权不涵盖后续加入的非商业内容。
- 兼容界面、安装器、官网与部分游戏脚本沿用清晨方白晓的 [DawnUI](https://github.com/csuyincs-creator/dawnui) 组件。请保留 [DawnUI 许可与署名](THIRD_PARTY/DawnUI.md)和 [Uiverse Galaxy 组件说明](THIRD_PARTY/UiverseGalaxy.txt)。
- 随附组件各自适用其原许可，详见 [ViGEm.NET](THIRD_PARTY/ViGEm.NET.txt)、[ViGEmBus](THIRD_PARTY/ViGEmBus.txt)、[WebView2 SDK](THIRD_PARTY/WebView2-LICENSE.txt)和[相关声明](THIRD_PARTY/WebView2-NOTICE.txt)。游戏和工坊内容的权利归各自权利人所有。
