# Explorer 桌面集成

- `ExplorerDesktop` 寻找 Explorer 桌面宿主，并将 WinForms 分层子窗口放在桌面层。刷新时重新确认宿主，Explorer 重建后按当前布局重挂卡片。
- `WallpaperBackdrop` 读取静态壁纸，按卡片坐标取样并用 GDI+ 绘制。毛玻璃外观由纹理、模糊和底色合成，失焦并不改变样式。
- 编辑期间，原生卡片和设置预览共用布局草稿。缩放固定对角，移动边按统一原点和网格间距吸附。
- `DesktopIconVisibility` 只追踪当前用户桌面目录下的文件型条目。它先记录原始文件标识与本次增加的属性，再设置收起所需属性。还原时仅撤销本程序记录的变更。
- 现场验证覆盖按 `Win+D` 后的可见性、Explorer 重启、关闭卡片及正常退出后图标归位。测试文件和恢复记录留在隔离环境。

[源码地图](../../ARCHITECTURE.md) · [手工验证](../QUALITY_SCORE.md)
