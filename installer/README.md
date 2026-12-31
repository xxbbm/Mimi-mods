# Mimi-mods 4.11.2.10 安装器和官网

普通玩家请直接使用[官网](https://mimi.pwpxx.top/)的「下载 Windows 安装器」。本页供维护者使用。

## 安装器启动流程

安装器的 Win32 外层不依赖 .NET 或 PowerShell。它先按[微软说明](https://learn.microsoft.com/zh-cn/dotnet/framework/install/how-to-determine-which-versions-are-installed)读取 64 位注册表的 Release 值。达到 528040 时跳过下载。读取失败会提示重新检查，只有缺失或低于要求时才询问玩家。

玩家同意后，安装器才会下载[微软原版 4.8 运行时](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/thank-you/net48-offline-installer)，核对大小、SHA-256 和 Authenticode 签名。微软安装器显示自己的交互提示。返回 3010 或 1641 时提示玩家保存工作并重启。成功后重新检查组件版本再打开安装界面。不会通过第三方镜像获取系统组件。

打包只发布外层 Mimi-mods-Setup.exe。内部 WPF 程序在本次专用临时目录运行，退出后清理。安装文件和离线分卷仍按外层安装器的原目录查找。构建命令的 -Test 包含组件检测、三种语言的交互、取消、重启和外层程序启动测试。可额外运行 bin\RuntimeTests.exe --verify-download 真实下载并校验微软运行时，测试不会执行该安装包。更新微软文件时须一并检查 installer/runtime/Microsoft.h 中的地址、长度和摘要。

## 构建

在项目根目录打开 64 位 Windows PowerShell，使用 .NET Framework 4.8。构建在线安装器还需要 [Zig 0.14.1 x64](https://ziglang.org/download/)。把 zig.exe 所在目录添加到 PATH，或给 Build-Setup.ps1 传入 -Zig 参数指定完整路径。普通玩家无需安装编译器。

```powershell
.\build.ps1 -Test
.\installer\Build-Setup.ps1 -Test -GuideTest
.\support\Build-Report.ps1 -Test
node --test tests/UpdateRelay.mjs tests/Delivery.mjs tests/OfflineDownload.mjs tests/R2Delivery.mjs
.\installer\Build-Offline.ps1 -Volumes .\.cache\volumes
.\installer\Stage-Release.ps1 -PreviousLauncher .\.cache\v4.11\Mimi-mods.exe -PreviousUpdate .\.cache\v4.11.1\Mimi-mods.exe -Previous4121 .\.cache\v4.11.2.1\Mimi-mods.exe -Previous4122 .\.cache\v4.11.2.2\Mimi-mods.exe -Previous4123 .\.cache\v4.11.2.3\Mimi-mods.exe -Previous4124 .\.cache\v4.11.2.4\Mimi-mods.exe -Previous4125 .\.cache\v4.11.2.5\Mimi-mods.exe -Previous4126 .\.cache\v4.11.2.6\Mimi-mods.exe -PreviousWeb .\.cache\www-previous -MenuPackage .\.cache\Mimi-menu-art-4.11.2.10.zip
```

构建离线包前，把 [v4.11](https://github.com/xxbbm/Mimi-mods/releases/tag/v4.11) 的 4 个后室分卷放到 `.cache\volumes`，或按下文从原始整包拆分。正式部署时，将 [v4.11 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11/Mimi-mods.exe) 和 [v4.11.1 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.1/Mimi-mods.exe) 和 [v4.11.2.1 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.1/Mimi-mods.exe) 以及 [v4.11.2.2 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.2/Mimi-mods.exe) 和 [v4.11.2.3 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.3/Mimi-mods.exe)、[v4.11.2.4 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.4/Mimi-mods.exe)、[v4.11.2.5 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.5/Mimi-mods.exe) 以及 [v4.11.2.6 启动器](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.6/Mimi-mods.exe) 分别放在上面八个路径，供旧安装器使用。打包脚本会核对原版文件摘要。`-PreviousWeb` 指向保留了 4.11.2.3 至 4.11.2.6 补丁、4.11.2.3 至 4.11.2.9 排查包和分块索引的上一版生产站目录。接口测试需要 Node.js 20 或更新版本。

- `bin\Mimi-mods.exe` 是启动器。它能读原版 U 盘整包和在线安装器写入的两个独立资源包。
- `bin\Mimi-mods-Setup.exe` 是在线安装器。它内置刚编译的启动器和所有资源分卷的长度、名称与 SHA-256。
- `bin\SHA256SUMS.txt` 列出安装器、启动器、分卷和三个 ZIP 的摘要。完整离线包只含后室，补丁不含分卷，单独的联机排查工具只生成本地文本。
- `.cache\www-4.11.2.10` 是可部署到 Vercel 的官网目录，包含互动预览、安装器、版本化的下载转发、校验值和许可声明。`api/latest.mjs` 作为 Vercel 函数提供版本查询。新版主程序、更新补丁与离线包通过 307 转到已启用的下载站或 GitHub Releases。

构建脚本需要 [ViGEm.NET](../THIRD_PARTY/ViGEm.NET.txt) 客户端和 Microsoft WebView2 SDK，默认还会嵌入 Nefarius 的官方 ViGEmBus 安装包。离线构建时给第一条命令追加 `-ClientPackage`、`-WebViewPackage` 和 `-DriverInstaller` 指向本地文件。启动器和安装器需要成对构建、发布。重新编译的 EXE 可能产生不同摘要，本地新编译的安装器不能假定旧发行版中的 EXE 与它匹配。

## 资源拆分

同一个 4.11 原版整包的前 333,161,614 字节为后室数据，剩下 2,769,116,270 字节为求生之路 2 数据。脚本以只读方式打开整包，按游戏切开，再分成最大 96 MiB 的文件。请使用新的输出目录。

```powershell
.\installer\Split-Pack.ps1 -Pack 'D:\mmsjdy-mods.pack' -Destination .\.cache\volumes
Compare-Object (Get-Content .\installer\pack-manifest.txt) (Get-Content .\.cache\volumes\pack-manifest.txt) -SyncWindow 0
```

对照本版原始数据时，第二条命令应无输出。仅发布有权分发的文件。若更新资源，先核对内部文件索引、分段位置与版本，再更新清单并重新构建。不要在旧版本的下载地址替换成内容不同的文件。

## 测试

下列测试使用输出目录中的真实分卷，模拟 GitHub 不可用、镜像返回错误数据、取消、断点续传、只装后室、补装求生之路 2 和再次校验。加上 `-PreviousLauncher` 还会验证旧版升级、复用已有两款模组包和同名文件保护。测试目录必须是一个不存在的新路径，须保留至少 5 GB 空间。

```powershell
.\installer\Build-Setup.ps1 -Test -Volumes .\.cache\volumes -TestFolder .\.cache\trial -PreviousLauncher .\.cache\v4.11\Mimi-mods.exe
Copy-Item .\bin\LauncherTests.exe .\.cache\trial\LauncherTests.exe
.\.cache\trial\LauncherTests.exe --pack-only --all-files
```

安装器和启动器对每组资源和主程序分别测速。每条线路只请求开头的 64 KiB，同时最多测 4 条，得到 4 个有效结果或达到 6 秒上限就结束。每组随机打乱镜像测速顺序，未测完的镜像仍可在下载失败时接替。预计用时相差 15% 以内的最快几条线路会随机分担下载。单个用户只用一条连接传输正文，每 6 秒检查速度，低于 128 KiB/s 且预计还需 8 秒以上时换线续传。所有线路都慢时，尽量沿用实测速度较好的一条完成下载。遇到 HTTP 429 或 503 时暂停使用对应线路，参考 Retry-After 等待。启动器本体也有官网备用下载地址。若已有离线文件，把同版启动器和所需分卷放到安装器旁的 `Mimi-mods-files` 目录即可复用。

### GitHub Releases 备用镜像

Windows 安装器、启动器补下载和用户确认后的更新下载共用 `Downloader.Prefixes` 中的 12 条 HTTPS 镜像。版本查询只访问 GitHub 和官网。官网的多线路下载另需支持浏览器跨域请求并公开 `Content-Range`。

| 支持范围 | 镜像域名 |
| --- | --- |
| Windows 和官网多线路下载 | `gh-proxy.org`、`gh-proxy.com`、`fastgit.cc`、`gh.monlor.com`、`ghm.078465.xyz` |
| Windows | `ghproxy.net`、`github.ednovas.xyz`、`ghproxy.icu`、`git.yylx.win`、`gh.dpik.top`、`proxy.gitwarp.top`、`hub.glowp.xyz` |

新增线路前，用本项目的真实 Release 文件检查完整下载和非零偏移的 206 响应，核对长度、范围和 SHA-256。不能只验证镜像首页可访问。高校镜像站只收录部分项目，本次验证未找到 Mimi-mods 的对应分卷。

第三方镜像会收到公开的下载地址和网络请求。镜像可用性随地区和网络而异。安装器按内置的摘要核对每个分卷，校验通过后才将临时文件改为正式文件名。如果中断，请保留 `.downloading` 文件。安装器在当前用户的本地应用数据目录保存最近的安装位置和选项，重新运行时会检查文件是否还在。

## 崩溃记录导出

MM 设置里的导出操作按需读取 `EscapeTheBackrooms\Saved\Crashes`、两款游戏的 Windows 应用程序错误或无响应事件，以及匹配的转储文件时间。每款游戏最多列出最近 30 天的 5 条。同一次崩溃以 UE4 记录为主，补充 Windows 故障模块。只使用核准的模块名、异常分类、数字和内置模组名称，不导出原始事件、转储内容、玩家目录、账号或命令行。兼容界面可保存到桌面。新版界面也可预览、复制和定位文件。用户自己保存的报告不会随卸载清除。

`support/Build-Report.ps1 -Test` 检查筛选、归并、隐私、空状态和文件重名处理。独立的联机排查工具仍可单独运行，用于后室的最近一次报错。

## 安装和卸载记录

安装器成功后在当前用户的 Windows 卸载列表登记本次安装路径。解压版保留便携用法。MM 的卸载入口和 Windows 的 `--uninstall` 都打开同一个本机确认窗口，没有静默删除参数。关闭游戏后再确认，程序会先验证安装记录和备份，处理游戏文件，清理对应的快捷方式、资源和配置。最后由 Windows PowerShell 在启动器退出后复核并移除程序和已加载的 WebView2 组件文件。不会卸载系统运行时或共享驱动。

`build.ps1 -Test` 包括临时目录中的卸载测试，覆盖占用、取消、旧安装位置、快捷方式指向、配置恢复和退出后收尾。完整资源测试需要另取两份已校验的测试包副本，和测试用启动器、RemovalTests.exe 放在全新 `%TEMP%\MimiRemoval-<32 位小写 GUID>\Mimi-mods` 目录，运行其中的 `RemovalTests.exe --with-packs`。测试会清理这两份副本，不能用真实游戏目录。

## 发布与更新提醒

1. 同步修改程序、安装器和排查工具的版本、下载地址、官网、离线说明、打包脚本和测试。构建后用文件版本、字节数和 SHA-256 在 `known-launchers.txt` 追加本次发布的启动器。安装器识别已知旧版和同版本较早的离线构建，跳过当前文件，保留无法识别的同名程序。
2. 运行上述测试并核对清单。向 GitHub 发布正式版 `v4.11.2.10`，附上 `Mimi-mods-Setup.exe`、`Mimi-mods.exe`、三个玩家 ZIP、开发者素材 `Mimi-menu-art-4.11.2.10.zip` 和 `SHA256SUMS.txt`，设为 Latest。32 个未变化的 `.bin` 分卷继续从 [v4.11](https://github.com/xxbbm/Mimi-mods/releases/tag/v4.11) 获取。请保留这个发行版和原附件。
3. 将 `.cache\www-4.11.2.10` 部署到官网，保留 `vercel.json` 和 `api` 下两个函数。根目录、`v4.11.1/`、`v4.11.2.1/`、`v4.11.2.2/`、`v4.11.2.3/`、`v4.11.2.4/`、`v4.11.2.5/` 和 `v4.11.2.6/` 内的启动器分别留给旧安装器，保留 4.11.2.7 至 4.11.2.9 的主程序、补丁转发、离线索引和排查工具。新主程序在 `v4.11.2.10/Mimi-mods.exe`。确认官网和 GitHub 的安装器摘要一致，且 `/api/latest` 和 `/update.json` 均指向正式版。可用 `.\bin\UpdateTests.exe --live` 从本机验证查询。

**以后发布新版时**，使用递增的数字标签（如 `v4.11.2.11`）并同步更新安装器文件版本。只提交代码、创建草稿或发行预览版不会触发正式版提醒。启动器先查 GitHub Latest，再尝试官网的只读接口和静态快照。只有点「下载更新」才从固定地址下载安装器。启动器会核对摘要、产品名和版本号，等待玩家再次确认才打开。请保持附件文件名和程序标识不变。

## 可选的文件加速

### Cloudflare R2

安装器和启动器补下载通过官网预留的分卷入口测速，GitHub 直连与原有 12 条镜像保留。官网「试试多线路下载」只在用户选择保存位置后测速，从支持浏览器分段读取的 5 条镜像和已启用的 R2 线路中择优。每条线路试读 64 KiB，同时最多 4 条。未启用 R2 或查询不到配置时继续使用镜像。

1. 使用独立的私有 R2 Standard 存储桶，关闭公开访问。先检查账户的剩余额度和 Workers Free 计划。R2 按账户合计，超过免费额度会计费。
2. 用 Node.js 20 或更高版本运行下方命令。第二个目录应包含主程序、更新补丁和后室完整包。发布准备程序按 `distribution/release-4.11.2.10.json` 中的固定字节数和 SHA-256 核对这三份文件。每次发布新版本时，先单独核验本次构建与清单，再更新对应的发布记录。

~~~powershell
node distribution/prepare-r2.mjs .\.cache\volumes .\bin .\.cache\delivery
~~~

3. 按 upload-local.json 的文件名上传缺失的分卷和 `split` 目录中 7 个新版片段到桶根目录。清单包含本机路径，禁止公开上传。Cloudflare Pages Direct Upload 仅部署 pages 目录中的两个文件。用 PACKS 绑定私有桶，绑定变动后重新部署。给 Pages 设置下载子域名 dl.pwpxx.top，现有官网保留在 Vercel。
4. 在启用前，核验每个 HTTPS 文件的摘要、长度、206 响应、跨域访问和断点续传。每次公开请求最多读取三个对象。保留 Workers Free 的每日配额并核对同账户其他使用量，避免其他服务消耗 R2 剩余额度。详见 [R2 计价](https://developers.cloudflare.com/r2/pricing/) 和 [Pages 请求限制](https://developers.cloudflare.com/pages/functions/pricing/)。
   在仓库根目录运行 `node distribution/verify-r2.mjs .\.cache\delivery`，会从下载域名读取全部文件并核对 SHA-256 和范围响应。只验证后室和离线 ZIP 时追加 `--backrooms`。全量验证要接收约 4.32 GB 数据，不会改动线上配置。
5. 验证通过后按下方配置 Vercel 开关。未通过时保持关闭。回退时先关闭开关并重新部署官网，确认原有下载正常，再考虑移除下载域名和绑定。

### 下载入口和开关

官网直接提供安装器和排查工具。当前启动器、更新补丁和完整离线包默认从 GitHub Releases 下载。资源地址 `/dist/v4.11/<分卷名>` 默认返回 204，安装器跳过未配置的线路，继续使用 GitHub 和镜像。函数仅接受指定的文件名，不代理任意网址。

在支持文件保存接口的浏览器里，「更多下载」下方还提供多线路下载。它只在用户选择保存位置后才请求镜像，不发送账户或来源信息。打包脚本会根据本次离线 ZIP 生成同源的 `offline-4.11.2.10.json`。浏览器每收到 4 MiB 就检查 SHA-256，通过后才写入临时文件。慢速、连接中断、异常范围和内容错误都会尝试下一条线路。请保留网页直到保存完成。取消或关页后不支持跨会话续传，长时间断网时更推荐 Windows 安装器。

流量有限时，可只上传四个后室分卷和本版主程序、更新补丁及完整离线包，验证这些文件后将 `MIMI_CDN_READY` 设为 `backrooms`。求生 2 的 28 个分卷仍走 GitHub 和镜像。完整包地址包含版本号，每次发布前都必须重新验证，未上传时请先关闭该配置。

本版 39 个 Standard 对象合计约 4.32 GB。32 个资源分卷不变。保留 4.11.2.3 至 4.11.2.6 的八个片段和 4.11.2.7 至 4.11.2.9 的二十一个片段后，共有 68 个对象，对应 48 条下载路径，合计约 9.34 GB。单独使用这条只读线路时，按 Workers Free 每天 10 万次请求、每次最多三次 R2 读取估算，31 天最多约 930 万次读取，低于 R2 Standard 每月 1000 万次免费读取额度。其他项目、管理操作和新版本资源也会占用同一账户的额度。不要公开桶或开启 r2.dev。用量提醒只发通知，[Workers 支出限制](https://developers.cloudflare.com/workers/platform/spend-management/)不覆盖 R2。不能接受超额计费时，请保持 R2 未开通。

如已配置对象存储和 CDN，将 32 个原始分卷放在 `https://dl.pwpxx.top/releases/download/v4.11/`，新版主程序、补丁及完整离线包放在同域名的 `/releases/download/v4.11.2.10/`。先逐个核对 HTTPS、SHA-256、Range 断点续传响应和流量预算，再将 Vercel 环境变量 `MIMI_CDN_READY` 设为 `1` 并重新部署。函数只做 307 跳转，文件流量直接走下载域名。删除该变量并重新部署即可恢复默认路径。

## 界面与许可

桌面安装器沿用 Mimi-mods 的手柄、键帽、应用图标和波纹图形。网页和安装器基于清晨方白晓的 [DawnUI](https://github.com/csuyincs-creator/dawnui/tree/fd3a5a3dce0560cdc41053b831cd1b07e5f2c47a/registry/components) 适配了 `elastic-switch`、`elastic-tabs`、`download-ring` 和 `accordion`。网站用原生 HTML、CSS 和 JavaScript，安装器用 WPF，运行时都无需联网加载 UI 组件。

请保留[本项目许可](../LICENSE)和 [DawnUI 的完整许可与署名](../THIRD_PARTY/DawnUI.md)。游戏、工坊和其他第三方内容仍按各自条款使用。
