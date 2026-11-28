# Windows 桌面卡片

[English](README.en.md)

![桌面卡片图标](docs/images/logo.png)

Windows 11 上的轻量桌面整理工具。用贴在 Explorer 桌面上的卡片收纳文件、文件夹和快捷方式，按 `Win+D` 回到桌面时即可使用。

## 下载

从 [GitHub Releases](https://github.com/windinternet/windows-desktop-cards/releases) 获取 `DesktopCards-portable.zip` 或 `DesktopCards-setup.exe`。便携版解压后运行 `DesktopCards.exe`。安装版为当前用户安装，并创建开始菜单快捷方式。

两个包均内置 .NET 运行时。Windows 11 x64 原生运行，Windows 11 Arm64 通过系统的 x64 模拟运行。[Microsoft 的 Windows on Arm 说明](https://learn.microsoft.com/windows/arm/apps-on-arm-x86-emulation)

## 截图

![中文布局设置与卡片预览](docs/images/settings-layout-zh.png)

[中文外观设置](docs/images/settings-appearance-zh.png) · [英文常规设置](docs/images/settings-general-en.png)

## 功能

- **桌面收纳**：拖入条目，双击打开，右键可移除。已加入可见卡片的个人桌面条目会暂时收起，原始路径保留。
- **布局编辑**：自由摆放或按网格吸附。所有卡片共用一个可选的桌面原点。可直接在桌面或设置预览里移动卡片，拖任意一角缩放。
- **外观定制**：统一设置默认外观，也可单卡覆盖。支持标题、图标大小与间距、图标名称、文字颜色、玻璃底色、透明度、模糊、圆角和细边框。
- **托盘操作**：打开设置、显示或隐藏卡片、退出。设置即时预览，保存后生效，取消恢复到上次保存状态。
- **常规设置**。界面默认使用简体中文，可切换为英文。可选择在当前用户登录 Windows 时自动启动。

## 从源码运行

需要 Windows 11 和 .NET 9 SDK。运行构建后的程序需要 .NET 9 Desktop Runtime。独立迁移保留了原项目的 .NET 9 目标，该版本已结束微软支持，升级计划见维护清单。[下载 .NET 9](https://dotnet.microsoft.com/download/dotnet/9.0) · [支持政策](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) · [维护清单](docs/exec-plans/tech-debt-tracker.md)

    git clone https://github.com/windinternet/windows-desktop-cards.git
    cd windows-desktop-cards
    dotnet run --project src/DesktopCards/DesktopCards.csproj -c Release

如果要启动后直接打开设置：

    dotnet run --project src/DesktopCards/DesktopCards.csproj -c Release -- --settings

也可以先构建，再直接运行 `src/DesktopCards/bin/Release/net9.0-windows/DesktopCards.exe`。

    dotnet build src/DesktopCards/DesktopCards.csproj -c Release

## 使用方法

1. 第一次打开会在主屏右上角创建三张卡片。把文件、文件夹或快捷方式拖到卡片上，或在卡片空白处右键选择添加文件。
2. 双击系统托盘图标，或右键选择「设置…」。添加、关闭或删除卡片后，可用「布局」页调整位置和尺寸。网格默认每 24 个逻辑像素吸附，间距可调。
3. 在「外观」页设置全局默认样式。选中单张卡片后，可以输入标题，也可以取消「跟随默认外观」单独调样式。
4. 在「常规」页选择界面语言或启用「登录 Windows 时启动」。自启默认关闭。移动便携版后，请从新位置运行并重新启用。
5. 点击「保存设置」应用改动。关闭或删除卡片、从卡片移除条目、隐藏全部卡片或正常退出后，相应个人桌面条目会还原。存在其他可见卡片引用时，桌面条目继续收起。

## 适用范围和故障恢复

- 布局使用 Windows 主屏的可用区域。玻璃效果取样自静态桌面壁纸。
- 自动收起范围是当前用户桌面目录中的文件、文件夹和快捷方式。公共桌面及回收站等系统图标由 Windows 管理。
- 如异常退出后桌面条目仍处于收起状态，可重新启动应用，再从托盘正常退出。不要在图标尚未还原时删除本地恢复记录。

## 开发与协作

源码位于 `src/DesktopCards/`，使用 C#、WinForms 和 Windows Shell API。布局与恢复记录存放于本机 `%LOCALAPPDATA%\AnyThing\DesktopCards\`，旧版本可直接使用同一份布局。提交前用 PowerShell 运行构建及文档链接检查：

    pwsh -File scripts/verify.ps1

推送形如 `v1.2.3` 的版本标签后，GitHub Actions 会验证、打包并创建 GitHub Release。安装了 Inno Setup 6.3 或更高版本时，可在本地构建同样的包。

    pwsh -File scripts/package.ps1 -Version 1.2.3

[Agent 协作入口](AGENTS.md) · [架构](ARCHITECTURE.md) · [文档索引](docs/README.md) · [问题反馈](https://github.com/windinternet/windows-desktop-cards/issues)

## 许可证

本项目采用 MIT 许可证。[LICENSE](LICENSE)
