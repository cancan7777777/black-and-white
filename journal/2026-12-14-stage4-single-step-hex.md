# 现行固件第 4 关改为单步最高分算法

- 关联闯关 Issue #11。从现行发布固件源码分支 `task/6-keypad-direction`（`9c20cce`）建立 `task/11-stage4-single-step-score`（隔离工作树 `build/worktrees/stage4-single-step-score`），保留主工作区未提交内容不动。
- 目标：将现行发布固件 `build/Othello_Reset_Welcome.hex` 的第 4 关算法由「3 层迭代加深 + Alpha-Beta 剪枝（256 节点预算）」改为「单步局面最高分（`best_scored_move()`）」，保留前三关排序分位选点、执白视角归一化、键盘方向校正及所有既有功能。
- 授权范围：修改 `firmware/Othello_Basic/Core/Src/ot_match.c` 与对应回归测试 `labview/Othello_Basic/tests/MatchTests.c`，运行原生回归和 Keil 编译，校验 HEX、备份旧镜像并更新唯一发布文件 `build/Othello_Reset_Welcome.hex`。不烧录实板，不改 LabVIEW 界面或 PPT。
- 待定项：实体板需重新烧录后现场复核第 4 关落子表现；PPT 第 8 页原「256 节点剪枝 / 限 3 层」表述后续如需要再另行同步。

## 进度

### 2026-12-14 · 修改、测试与发布

1. 在 `firmware/Othello_Basic/Core/Src/ot_match.c` 移除 `corner()`、`greedy_move()`、`SEARCH_BOUND`、`SEARCH_NODES` 与 `search_position()`，改为单步局面最高分函数 `best_scored_move()`（遍历合法落点按 `position_value()` 取最高分，同分取行优先首格），保留 `m->player_side == OT_WHITE` 视角归一化与前三关 `practice_move()`。
2. 更新 `labview/Othello_Basic/tests/MatchTests.c` 第 4 关固定盘面断言（`late_choices[3]=63`、`early_choices[3]=30`）与 `prove_natural_win()` 种子（`{1,2,4,16}`）。
3. 原生与上位机回归：`pwsh -NoProfile -File build/worktrees/stage4-single-step-score/tools/build-labview.ps1` 退出码 0，输出：
   - `Legal stage scores against the computer: 21 38 69 68 -> 196`
   - `PASS native match and winning LED heart`
   - `PASS 269 checks: framing, modes, editor, timers, replay, ranking, reconnect, panel actions`
4. Keil 编译：`pwsh -NoProfile -File build/worktrees/stage4-single-step-score/tools/build-keil.ps1` 退出码 0，`0 Error(s), 0 Warning(s)`，`Program Size: Code=18786 RO-data=758 RW-data=96 ZI-data=13192`。
5. 产物校验：
   - Intel HEX 共 1231 条记录全部校验通过，文件 55295 字节，有效闪存 19640 字节（`0x08000000–0x08004CB7`），复位向量 `0x0800019D`。
   - AXF 符号确认包含 `best_scored_move` 与 `practice_move`，不含 `search_position`。
   - 新 HEX SHA-256：`EFE8898717200FA44C01C54294EB9E0C4E15CC261976E9615C2C88366E93EF9C`。
6. 备份与发布：
   - 旧 `build/Othello_Reset_Welcome.hex`（56076 字节，SHA-256 `871B52CA07E2A5D0E7BD414746463009CCE3571CC2A2983D86E87CD23F85ECCF`）备份至 `build/hex-backups/Othello-HEX-20261214-144629.zip`，读取压缩包条目复核哈希一致。
   - 覆盖更新 `build/Othello_Reset_Welcome.hex`，复核哈希与新 HEX 完全一致。
