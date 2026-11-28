# Windows 桌面卡片协作地图

这是基于 C# 和 WinForms 的 Windows 11 桌面整理工具。仓库内的代码和文档是维护事实源。

## 按任务查阅

| 工作 | 入口 |
| --- | --- |
| 构建、运转和用户操作 | [中文说明](README.md) · [English](README.en.md) |
| 找入口、依赖与状态边界 | [架构](ARCHITECTURE.md) |
| 理解产品行为或修改交互 | [产品规格](docs/product-specs/index.md) |
| 修改 Explorer 集成、文件属性或恢复流程 | [设计文档](docs/design-docs/index.md) |
| 多阶段或跨模块的改动 | [执行计划约定](docs/PLANS.md) |
| 找维护资料与验证路径 | [文档索引](docs/README.md) |

- 小改动用简短计划。涉及 Explorer、设置迁移或图标恢复的跨模块改动，在 `docs/exec-plans/active/` 维护可执行计划。
- 用 `pwsh -File scripts/verify.ps1` 验证构建和本地 Markdown 链接。涉及交互时按[验证清单](docs/QUALITY_SCORE.md)在 Windows 11 实测。
- 每次改动通过适用验证后，自动提交本次改动并推送到当前分支的上游。用户明确要求暂缓时从其要求。
- 改变用户行为、运行要求或构建方式时，同步中文和英文 README 及相关规格。具体决策写进对应主题文档。
- 通过独立测试目录验证文件属性和恢复行为。示例和截图使用虚构数据。
