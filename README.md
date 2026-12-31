# 白熊启动器 · Windows x64

[下载已发布版本](https://github.com/IcebearHound/icebear-launcher/releases/latest) · [发行记录](https://github.com/IcebearHound/icebear-launcher/releases)

1.3.3 起，游戏库左下角分别显示**山大云盘**和 **GitHub** 的版本核对状态。悬停查看启动器和两款游戏各自的核对结果。云盘可用时，GitHub 显示「待命」，无需额外联网。「部分可用」表示只有部分版本通过核对，安装包的下载状态请看下载管理。

## 更新山大云盘：只覆盖一个信息文件

适用于接入单文件索引的客户端。1.3.2 及更早版本仍需通过 GitHub 查版本。

1. 正常发布启动器或游戏，保留 GitHub 上的更新清单和全部附件。要让玩家在 GitHub 不可用时也能安装，先把同版安装包放到下表对应的云盘子目录。
2. 在发布机双击 **生成更新信息.cmd**。它从已发布的发行版中按数字版本号选择三个渠道，核对清单、安装程序和分卷的元数据，再用本机发布证书签名。成功后资源管理器会选中 `out/UpdateInfo.json`；失败时不替换旧文件。
3. 将选中的 **UpdateInfo.json** 原名覆盖到 **GamePublish / UpdateInfo**。不要上传整个 out 目录、另存为带序号的副本或手动编辑内容。每次只更新一个游戏也要重新生成该文件。

| GamePublish 下的子目录 | 内容 |
| --- | --- |
| UpdateInfo | `UpdateInfo.json`，含启动器安装程序版本和校验信息、两款游戏的完整清单、更新说明、分卷索引及签名 |
| Launcher | `IcebearSetup-<版本>-x64.exe` |
| NewYearFailed | `NewYearFailed-<版本>-Windows.zip` |
| FloorProtocol | `FloorProtocol-<游戏版本>-Win64.zip` 或从 `.zip.001` 开始的连续分卷 |

每轮检查只读取一次信息文件。签名不通过、文件缺失、网络不可用时回退到 GitHub。单个渠道缺失、清单不符或早于本机版本时，仅该渠道回退。两边均不可用时保留本机已知版本。**只更新 GitHub 而不更新云盘时，已有的有效云盘索引不会自动发现 GitHub 的新版本。**

默认下载先在父分享的对应子目录中找同版文件，保留原有独立分享与 GitHub 同版下载作为备用。信息文件不包含安装包本体。自定义游戏镜像仍只改变分卷下载地址。

### 发布机

Windows、Python 3.11+、已登录的 GitHub CLI、Windows PowerShell 5.1。也可从项目根目录运行 `py -3 -X utf8 tools/export_update.py`。生成工具只读 GitHub，不自动上传。

签名证书 **Icebear UpdateInfo Publisher** 在发布者 Windows 当前用户的“个人”证书库，客户端只内置 `client/publisher.xml` 公钥。换机前通过 `certmgr.msc` 将该证书及私钥备份为受密码保护的 PFX，离线保管，在新发布账号下导入。不要上传 PFX。丢失原私钥后，须通过可信的客户端更新更换公钥，不能只改云盘信息。

## 客户端工程与检查入口

仓库保留新的更新模块、接入脚本和测试。1.3.2 的发行标签只有索引，没有原始 WPF 工程。开发机上的 `local/IcebearLauncher.csproj` 来自官方 1.3.2 安装程序的本地恢复，引用 `client/` 下的源码。已有 local 工程时直接打开，不要重新生成。恢复过程不执行安装程序。

在空工作副本恢复：

1. 准备 .NET 8 运行时、.NET Framework 4.8 和 [1.3.2 官方安装程序](https://github.com/IcebearHound/icebear-launcher/releases/tag/launcher-1.3.2)。将 GamePublish 的公开只读父目录分享网址单独一行保存到仓库根目录 `GamePublish.txt`（UTF-8 无 BOM），作为本地嵌入资源。该链接将随客户端提供给玩家，分享中只放可公开发行的文件。
2. 下载并解压 [ilspycmd 9.1.0.7988](https://www.nuget.org/packages/ilspycmd/9.1.0.7988) 的 `tools/net8.0/any` 到 `tools-local/ilspy-9.1.0.7988`，将 [Microsoft.Net.Compilers.Toolset 4.12.0](https://www.nuget.org/packages/Microsoft.Net.Compilers.Toolset/4.12.0) 的 `tasks/net472` 解压到 `tools-local/roslyn-4.12.0`。
3. 运行下列命令。恢复脚本先核对官方安装包摘要；已有 local 目录时会停止。常规编辑可用 Visual Studio 2022 17.12 的 .NET 桌面开发工作负载及 .NET Framework 4.8 开发包。

```powershell
py -3 -X utf8 tools/prepare_client.py <安装包路径> tools-local/ilspy-9.1.0.7988/ilspycmd.dll
```

生成信息文件后，以下检查只使用临时测试目录，不启动游戏或安装启动器：

```powershell
$csc = './tools-local/roslyn-4.12.0/csc.exe'
./tests/Check-Info.ps1 -Csc $csc                  # 签名、优先级、回退、缓存和防降级
./tests/Check-Info.ps1 -Csc $csc -Mode cloud      # 上传后从父分享读回，核对签名、内容和版本
./tests/Check-Info.ps1 -Csc $csc -Mode package    # 解析同版《跨年失败》ZIP 下载地址
```

正式发布客户端时，先用 `./tools/Build-Client.ps1` 生成同一候选的 EXE 和旧版启动器需要的 `icebear-update.json`。运行 `./tests/Check-Candidate.ps1 -Previous '上版官方安装包路径'`，在隔离目录中核对旧版接收、替换和回滚，查看 `out/preview-*.png` 中的安装页、游戏库及两盏指示灯。公开前用本地签名预览模拟候选版本，不上传预览文件。另做独立启动检查。发布页保留 EXE 和旧版更新清单；公开后按上方步骤重新生成云盘信息。
