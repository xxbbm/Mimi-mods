# Mimi-mods 4.11.1 安装器和官网

普通玩家请直接使用[官网](https://mimi.pwpxx.top/)的「下载 Windows 安装器」。本页供维护者使用。

## 构建

在项目根目录打开 64 位 Windows PowerShell，使用 .NET Framework 4.8。

```powershell
.\build.ps1 -Test
.\installer\Build-Setup.ps1 -Test -GuideTest
node --test tests/UpdateRelay.mjs
.\installer\Stage-Release.ps1 -PreviousLauncher .\.cache\v4.11\Mimi-mods.exe
```

请将 [v4.11 原版启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11/Mimi-mods.exe)先放在 `.cache\v4.11\Mimi-mods.exe`，正式部署需要它来兼容旧安装器。仅本地调试可省略 `-PreviousLauncher`。接口测试需要 Node.js 20 或更新版本。

- `bin\Mimi-mods.exe` 是启动器。它能读原版 U 盘整包和在线安装器写入的两个独立资源包。
- `bin\Mimi-mods-Setup.exe` 是在线安装器。它内置刚编译的启动器和所有资源分卷的长度、名称与 SHA-256。
- `bin\SHA256SUMS.txt` 列出安装器、启动器和分卷的摘要。
- `.cache\www-4.11.1` 是可部署到 Vercel 的官网目录，包含互动预览、安装器、启动器备用下载、校验值和许可声明。`api/latest.mjs` 作为 Vercel 函数提供版本查询。大资源由 GitHub Releases 提供。

构建脚本需要 [ViGEm.NET](../THIRD_PARTY/ViGEm.NET.txt) 客户端和 Microsoft WebView2 SDK，默认还会嵌入 Nefarius 的官方 ViGEmBus 安装包。离线构建时给第一条命令追加 `-ClientPackage`、`-WebViewPackage` 和 `-DriverInstaller` 指向本地文件。启动器和安装器需要成对构建、发布。重新编译的 EXE 可能产生不同摘要，本地新编译的安装器不能假定旧发行版中的 EXE 与它匹配。

## 资源拆分

同一个 4.11 原版整包的前 333,161,614 字节为后室数据，剩下 2,769,116,270 字节为求生之路 2 数据。脚本以只读方式打开整包，按游戏切开，再分成最大 96 MiB 的文件。请使用新的输出目录。

```powershell
.\installer\Split-Pack.ps1 -Pack 'D:\mmsjdy-mods.pack' -Destination .\.cache\volumes
Compare-Object (Get-Content .\installer\pack-manifest.txt) (Get-Content .\.cache\volumes\pack-manifest.txt) -SyncWindow 0
```

对照本版原始数据时，第二条命令应无输出。仅发布有权分发的文件。若更新资源，先核对内部文件索引、分段位置与版本，再更新清单并重新构建。不要在旧版本的下载地址替换成内容不同的文件。

## 测试

下列测试使用输出目录中的真实分卷，模拟 GitHub 不可用、镜像返回错误数据、取消、断点续传、只装后室、补装求生之路 2 和再次校验。加上 `-PreviousLauncher` 还会验证旧版升级、复用已有两款模组包和同名文件保护。测试目录必须是一个不存在的新路径，须保留约 3.2 GB 空间。

```powershell
.\installer\Build-Setup.ps1 -Test -Volumes .\.cache\volumes -TestFolder .\.cache\trial -PreviousLauncher .\.cache\v4.11\Mimi-mods.exe
Copy-Item .\bin\LauncherTests.exe .\.cache\trial\LauncherTests.exe
.\.cache\trial\LauncherTests.exe --pack-only --all-files
```

安装器和启动器从 GitHub Releases 获取资源，遇到访问失败、下载过慢或校验失败时会尝试 `gh-proxy.com`、`ghproxy.net`、`fastgit.cc`、`github.ednovas.xyz` 和 `gh-proxy.org`。启动器本体也有官网备用下载地址。若已有离线文件，把同版启动器和所需分卷放到安装器旁的 `Mimi-mods-files` 目录即可复用。

第三方镜像会收到公开的下载地址和网络请求。镜像可用性随地区和网络而异。安装器按内置的摘要核对每个分卷，校验通过后才将临时文件改为正式文件名。如果中断，请保留 `.downloading` 文件。安装器在当前用户的本地应用数据目录保存最近的安装位置和选项，重新运行时会检查文件是否还在。

## 发布与更新提醒

1. 同步修改程序与安装器的文件版本号、界面显示、官网版本号、`Downloader.cs` 的主程序地址和 `Stage-Release.ps1` 中的发布版本。构建完成后，用文件版本、字节数和 SHA-256 在 `known-launchers.txt` 追加当次发布的启动器。安装器只会把比自己旧的已知程序列为可升级对象。
2. 运行上述测试并核对清单。向 GitHub 发布正式版 `v4.11.1`，附上 `Mimi-mods-Setup.exe`、`Mimi-mods.exe` 和 `SHA256SUMS.txt`，设为 Latest。32 个未变化的 `.bin` 分卷继续从 [v4.11](https://github.com/xxbbm/Mimi-mods/releases/tag/v4.11) 获取。请保留这个发行版和原附件。
3. 将 `.cache\www-4.11.1` 部署到官网，保留 `vercel.json` 和 `api/latest.mjs`。根目录 `Mimi-mods.exe` 为 4.11 兼容地址，新主程序在 `v4.11.1/Mimi-mods.exe`。确认官网和 GitHub 的安装器摘要一致，且 `/api/latest` 和 `/update.json` 均指向正式版。可用 `.\bin\UpdateTests.exe --live` 从本机验证查询。

**以后发布新版时**，使用递增的数字标签（如 `v4.11.2`）并同步更新安装器文件版本。只提交代码、创建草稿或发行预览版不会触发正式版提醒。启动器先查 GitHub Latest，再尝试官网的只读接口和静态快照。只有点「下载更新」才从固定地址下载安装器。启动器会核对摘要、产品名和版本号，等待玩家再次确认才打开。请保持附件文件名和程序标识不变。

## 界面与许可

桌面安装器沿用 Mimi-mods 的手柄、键帽、应用图标和波纹图形。网页和安装器基于清晨方白晓的 [DawnUI](https://github.com/csuyincs-creator/dawnui/tree/fd3a5a3dce0560cdc41053b831cd1b07e5f2c47a/registry/components) 适配了 `elastic-switch`、`elastic-tabs`、`download-ring` 和 `accordion`。网站用原生 HTML、CSS 和 JavaScript，安装器用 WPF，运行时都无需联网加载 UI 组件。

请保留[本项目许可](../LICENSE)和 [DawnUI 的完整许可与署名](../THIRD_PARTY/DawnUI.md)。游戏、工坊和其他第三方内容仍按各自条款使用。
