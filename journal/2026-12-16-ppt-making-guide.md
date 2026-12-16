# PPT 制作速查文档整理

- 关联答辩材料 Issue #12。沿用答辩工作分支 `task/12-defense-three-presenter`（隔离工作树 `build/worktrees/defense-deck-polish`，基线 `f02ffba`），并同步一份至主工作区根目录 `ppt制作.md` 方便直接交付使用。
- 目标：编写精简的 `ppt制作.md`，汇总项目方案与运行流程基础知识点（统一对齐 2026-12-14 最新四关固件口径：最差 / 1/3 分位 / 单步贪心 / 3 层 Alpha-Beta 256 节点剪枝）、精简必读文档清单、所需图片素材清单，并明确区分“必须复用项目真实素材的图片”与“Codex 制作 PPT 时可直接通过脚本生成的示意图/数据图”。
- 授权范围：新增 `ppt制作.md` 与本次日志，不改固件、上位机或已有 PPT 文件。

## 进度

### 2026-12-16 · 编写与路径核验

1. 核查现有文档（`docs/requirements.md`、`系统框图与程序流程图.md`、`docs/protocol-advanced.md`、`智能黑白棋对弈系统-三人分工知识点与基础答辩题库.md`）及实物图、上位机截图、仿真图、SVG 原理图路径。
2. 编写 `ppt制作.md`（约 95 行，精简无冗余），覆盖基础方案、核心流程、5 份必读文档、已有实拍/截图清单、7 类 Codex 可自生成配图说明及制作约束。
3. 执行路径存在性校验脚本，文档内引用的全部 22 个路径均存在（`ALL_OK count=22`）。
4. 同步 `ppt制作.md` 至 `build/worktrees/defense-deck-polish`，准备提交并推送至 `origin/task/12-defense-three-presenter`。
