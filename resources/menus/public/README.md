# 游戏菜单构建

玩家只需运行 [Mimi-mods 安装器](https://mimi.pwpxx.top/)。已经安装过旧版模组的玩家，请先退出游戏，在新版启动器核对选择，点「应用并更新」后确认。房间管理、自动寻路和盖亚枪械共用一套菜单，选择任一项会同时选中三项。更好的聊天可以独立安装。

## 从源码构建

在 Windows x64、.NET Framework 4.8 环境中，从仓库根目录运行 `.\build.ps1`。脚本会下载并校验 [Mimi-menu-art-4.11.2.10.zip](https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.10/Mimi-menu-art-4.11.2.10.zip)，缓存到 `.cache`。已有这个文件时可以直接指定路径。

```powershell
.\build.ps1 -MenuPackage .\Mimi-menu-art-4.11.2.10.zip -Test
```

此 ZIP 共 284,073,413 字节，SHA-256 为 `0775F43D9F36563CD024C5B1934C2C7BBDBF7979E899DAD589BA253A29F26372`。它含 113 张场景与界面图片、5 份署名及许可文件、1 个播放组件。构建脚本将原 ZIP 嵌入启动器，玩家无需单独下载或手动解压。

| 源码 | 用途 |
| --- | --- |
| `MMSHost.lua` | 共享菜单、房间管理、按键分发、场景与外观设置 |
| `ETBGuide.lua` | 寻路、俯视路线、地形与画像提示 |
| `GaiaRifle.lua` | 武器商店、射击与联机状态 |
| `MimiInput.lua` | 菜单、导航与武器共用的输入焦点及重键判断，由构建脚本嵌入这三个模块 |
| `QuietChat.lua` | 聊天框的新消息提示、大小和自动收起 |
| `mods.txt`、`mods.json` | 新装 UE4SS 的默认加载项 |

[`Build-Travel.ps1`](../../Build-Travel.ps1) 会将 [换关保护逻辑](../../overlays/MimiTravel.lua) 分别嵌入各脚本，输出到 `.cache/travel`，并核对 [安装清单](../../backrooms.tsv)。这四个菜单脚本以本目录的源码为准。`resources/overlays` 中同名脚本和旧版商店贴图保留供旧版兼容测试使用。

播放组件的 [C 源码与测试](../local_client/audio) 可用 Zig 0.14.1 单独重建。若已安装该版本并可从命令行调用 `zig`，在根目录执行以下命令。构建使用独立临时目录，不读取或播放游戏音频。

```powershell
$work = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString('N')))
.\resources\menus\local_client\audio\build.ps1 -Zig (Get-Command zig).Source -Workspace $work.FullName -Snapshot $work.FullName
```

## 校验与升级

`-Test` 会检查内嵌 ZIP 内所有文件的 SHA-256 和菜单依赖。如果已有配套的 `Mimi-4.11-backrooms.pack`，在独立测试目录中将它与 `bin/LauncherTests.exe` 放在一起，运行以下命令。测试会逐项验证 189 个有效文件，并在隔离目录验证旧版配置升级与回滚。

```powershell
.\bin\LauncherTests.exe --base-only --all-files
```

原版 4.11 分卷沿用原有字节和校验值。安装时优先使用启动器内的新版脚本、界面素材和播放组件，其他资源从原始分卷读取。安装器会校验写入的每个文件。旧版样例脚本只有在安装记录、哈希和目录内容都吻合时才会移出。自定义加载器配置和第三方文件会保留。
