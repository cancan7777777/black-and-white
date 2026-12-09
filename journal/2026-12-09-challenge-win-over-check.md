# 闯关下位机快速显示 OVER 与 WIN 核查

关联 [#11](https://github.com/cancan7777777/black-and-white/issues/11)（参考 `docs/requirements.md` A02、`task/12-defense-materials` 的 `docs/video-demo-script.md`）。本次为只读代码核查与模拟验证，不改动固件、上位机或口播稿源码。基线 `9c20cce`，分支 `task/11-challenge-win-over-check`。

## 核查结论

1. **能否直接利用以往的对局驱动下位机显示 `WIN` / `OVER`**：不能。
   - 上位机回放（`ArchiveWindow.cs`）只读本地 `%LOCALAPPDATA%\Othello.Basic\Games\*.xml` 并在 PC 端渲染，不向 STM32 发串口命令。
   - 串口协议（`ot_protocol.c`）仅支持同步、落子、AI 落子、控制命令和编辑单格，没有导入历史棋谱或直接写入总分/结果字段的指令；闯关累计分 `total`、连败 `losses` 和关卡 `stage` 仅保存在 STM32 RAM 中。
   - 录像剪辑上可按口播稿（`docs/video-demo-script.md`）直接切入预先录好的实机 `WIN` / `OVER` 画面；软件端回放与排行可直接复用既有存档。

2. **下位机点阵显示节奏**（`app_platform.c` + `app_led_heart.h`）：
   - 触发 `OT_RESULT_WIN` / `OT_RESULT_OVER` 且有胜方时，先播胜方颜色爱心 `2455 ms`，再滚字：`WIN` 绿字约 3.15 秒/轮，`OVER` 红字约 3.75 秒/轮；平局时跳过爱心直接滚字。拍摄至少停稳 6 秒以上。

3. **快速触发路径（用同源 `othello.c` + `ot_match.c` 编译本地探针实测通过）**：
   - **路径 A · 纯合法零编辑速出 `OVER`（两连败，共 22 步黑棋，可留作正式记录）**：
     - 第 1 关（9 步黑棋 → 黑 7 白 14，连败 1，累计 3.5）：`E6 F3 G2 C4 H1 G3 E2 F1 D1`
     - `S6` 进第 2 关（13 步黑棋 → 黑 11 白 18，连败 2，累计 14.5，触发 `OT_RESULT_OVER`）：`C4 F3 G2 F2 E6 C3 B5 D3 B6 B3 F1 H1 D1`
   - **路径 B · 编辑模式极速出 `OVER` 与精准 `188.0` 分 `WIN`（需已烧录 `c3e7737` 之后的新版 HEX，如 `build/Othello_Reset_Welcome.hex`；上位机会标「已编辑」且不入排行榜）**：
     - 极速 `OVER`（改 4 格）：第 1、2 关各开编辑将 `E4`、`D5` 改为白棋并退出编辑（黑 0 白 4 无合法位置立即结算），两连败触发 `OT_RESULT_OVER`。
     - 精准 `188.0` 分 `WIN`（改 100 格）：退出编辑时无白棋即立即结算；第 1 关 4 黑 0 白（改 `D4`、`E5`，得 2 分）→ 第 2 关 4 黑 0 白（得 4 分）→ 第 3 关 36 黑 0 白（得 54 分，累计 60 分）→ 第 4 关满盘 64 黑 0 白（得 128 分），累计恰好 `188.0` 分触发 `OT_RESULT_WIN`。
   - **路径 C · 纯合法零编辑打 `WIN` 提速技巧**：
     - `ot_match.c` 的 `OT_UNDO`（`S2` / `Ctrl+Z`）不置 `edited` 标志，对局结算前按 `S14` /「重开本局」只重开当前关而不清零前面关卡的累计分 `total`，可避免第 4 关失误被迫从第 1 关重打。
   - **文档核对注记**：`docs/protocol-advanced.md` 第 13 行仍写“编辑局跳过累计”，但 `c3e7737` 及当前发布固件 `ot_match.c`（`9c20cce`）已实现编辑局照常计分、推进关卡并触发 `WIN` / `OVER`（仅排行榜排除编辑局）。

## 验证记录

- 探针编译自 `build/worktrees/keypad-direction/firmware/Othello_Basic/Core/Src/{othello.c,ot_match.c}`（置入 scratch，不写入仓库）。
- 输出核对：
  - 编辑 `OVER`：`stage 1 -> res=1 losses=1`，`stage 2 -> res=5 (OT_RESULT_OVER) losses=2`。
  - 编辑 `WIN`：`stage 1..4` 总分依次 `2.0 → 6.0 → 60.0 → 188.0`，第 4 关 `res=4 (OT_RESULT_WIN)`。
  - 纯合法 `OVER`：第 1 关 `B=7 W=14 losses=1 total=3.5`，第 2 关 `B=11 W=18 losses=2 total=14.5 res=5 (OT_RESULT_OVER)`。
