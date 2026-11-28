# 架构地图

入口项目位于 [src/DesktopCards](src/DesktopCards/DesktopCards.csproj)。应用运行在用户的 Windows 会话中，主要依赖 WinForms、GDI+ 与 Explorer 的 Win32 接口。

| 模块 | 作用 | 主要源码 |
| --- | --- | --- |
| 应用生命周期 | 单实例、托盘菜单、定时刷新、设置窗口 | [Program.cs](src/DesktopCards/Program.cs) |
| 桌面窗口 | 查找 Explorer 桌面宿主，挂载、定位和重建卡片 | [ExplorerDesktop.cs](src/DesktopCards/ExplorerDesktop.cs) |
| 卡片渲染与输入 | 图标、标题、圆角及编辑手柄，接收拖放与鼠标输入 | [CardPanel.cs](src/DesktopCards/CardPanel.cs) · [WallpaperBackdrop.cs](src/DesktopCards/WallpaperBackdrop.cs) |
| 设置与布局 | 设置页面、布局草稿、吸附与四角缩放 | [SettingsForm.cs](src/DesktopCards/SettingsForm.cs) · [AppearancePanel.cs](src/DesktopCards/AppearancePanel.cs) · [LayoutEditSession.cs](src/DesktopCards/LayoutEditSession.cs) · [CardResize.cs](src/DesktopCards/CardResize.cs) |
| 应用偏好 | 使用界面语言资源，保存当前用户的登录自启注册项 | [UiText.cs](src/DesktopCards/UiText.cs) · [LoginStartup.cs](src/DesktopCards/LoginStartup.cs) |
| 本地状态 | 持久化布局和文件引用，记录并还原本程序设置的文件属性 | [CardStore.cs](src/DesktopCards/CardStore.cs) · [DesktopIconVisibility.cs](src/DesktopCards/DesktopIconVisibility.cs) |
| Shell 图标 | 从系统图标列表读取文件原始图标 | [ShellAppearance.cs](src/DesktopCards/ShellAppearance.cs) |

设置表单与桌面卡片共享 `LayoutEditSession` 草稿。保存后由 `CardStore` 替换持久状态，退出编辑后 Explorer 卡片使用已保存状态。可见卡片的条目决定哪些个人桌面文件应临时收起。恢复日志先于文件属性变更写入。

界面语言随布局保存在 `cards.json`。登录自启使用当前用户的 Windows Run 注册项，记录可执行文件的完整路径。如果布局保存失败，程序还原同一次保存中改动的自启注册项。

[桌面集成设计](docs/design-docs/desktop-shell.md) · [产品规格](docs/product-specs/desktop-cards.md) · [验证清单](docs/QUALITY_SCORE.md)
