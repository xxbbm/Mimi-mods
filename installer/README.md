# Mimi-mods 4.11 安装器和官网

普通玩家请直接使用[官网](https://mimi-mods.vercel.app/)的「下载 Windows 安装器」。本页供维护者使用。

## 构建

在项目根目录打开 64 位 Windows PowerShell，使用 .NET Framework 4.8。

```powershell
.\build.ps1 -Test
.\installer\Build-Setup.ps1 -Test
.\installer\Stage-Release.ps1
```

- `bin\Mimi-mods.exe` 是启动器。它能读原版 U 盘整包和在线安装器写入的两个独立资源包。
- `bin\Mimi-mods-Setup.exe` 是在线安装器。它内置刚编译的启动器和所有资源分卷的长度、名称与 SHA-256。
- `bin\SHA256SUMS.txt` 列出安装器、启动器和分卷的摘要。
- `.cache\www` 是可直接部署到 Vercel 的静态目录，包含安装器、官网、校验值和许可声明。大资源由 GitHub Releases 提供。

构建脚本需要 [ViGEm.NET](../THIRD_PARTY/ViGEm.NET.txt) 客户端。离线构建时给第一条命令追加 `-ClientPackage` 和对应的本地 NuGet 包路径。启动器和安装器需要成对构建、发布。重新编译的 EXE 可能产生不同摘要，本地新编译的安装器不能假定旧发行版中的 EXE 与它匹配。

## 资源拆分

同一个 4.11 原版整包的前 333,161,614 字节为后室数据，剩下 2,769,116,270 字节为求生之路 2 数据。脚本以只读方式打开整包，按游戏切开，再分成最大 96 MiB 的文件。请使用新的输出目录。

```powershell
.\installer\Split-Pack.ps1 -Pack 'D:\mmsjdy-mods.pack' -Destination .\.cache\volumes
Compare-Object (Get-Content .\installer\pack-manifest.txt) (Get-Content .\.cache\volumes\pack-manifest.txt) -SyncWindow 0
```

对照本版原始数据时，第二条命令应无输出。仅发布有权分发的文件。若更新资源，先核对内部文件索引、分段位置与版本，再更新清单并重新构建。不要在旧版本的下载地址替换成内容不同的文件。

## 测试

下列测试使用输出目录中的真实分卷，模拟 GitHub 不可用、镜像返回错误数据、取消、断点续传、只装后室、补装求生之路 2 和再次校验。测试目录必须是一个不存在的新路径，须保留约 3.2 GB 空间。

```powershell
.\installer\Build-Setup.ps1 -Test -Volumes .\.cache\volumes -TestFolder .\.cache\trial
Copy-Item .\bin\LauncherTests.exe .\.cache\trial\LauncherTests.exe
.\.cache\trial\LauncherTests.exe --pack-only --all-files
```

安装器优先使用 GitHub Releases，访问失败后依次尝试 `gh-proxy.com` 和 `gh-proxy.org`。这些第三方服务只接收公开下载地址和网络请求，无法提供校验基准。安装器按内置的摘要核对每个分卷，校验通过后才将临时文件改为正式文件名。如果中断，请保留 `.downloading` 文件。安装器在当前用户的本地应用数据目录保存最近的安装位置和选项，重新运行时会检查文件是否还在。

## 发布

1. 在同一个版本的 GitHub Release 下上传 `backrooms-*.bin`、`l4d2-*.bin`、两个 EXE 和 `SHA256SUMS.txt`。4.11 使用标签 `v4.11`。新版本需要同步更新下载地址、包名、资源索引、官网文案和版本号。
2. 对照 SHA-256 清单检查发行附件，分别验证只装后室、选装和断点续传。
3. 将 `.cache\www` 作为静态目录发布到官网项目。它的 `vercel.json` 将 EXE 作为附件下载。确认从官网获取的文件与 GitHub 上的安装器摘要一致。

## 界面与许可

桌面安装器沿用 Mimi-mods 的手柄、键帽、应用图标和波纹图形。网页和安装器基于清晨方白晓的 [DawnUI](https://github.com/csuyincs-creator/dawnui/tree/fd3a5a3dce0560cdc41053b831cd1b07e5f2c47a/registry/components) 适配了 `elastic-switch`、`elastic-tabs`、`download-ring` 和 `accordion`。网站用原生 HTML、CSS 和 JavaScript，安装器用 WPF，运行时都无需联网加载 UI 组件。

请保留[本项目许可](../LICENSE)和 [DawnUI 的完整许可与署名](../THIRD_PARTY/DawnUI.md)。游戏、工坊和其他第三方内容仍按各自条款使用。
