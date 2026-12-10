# LabVIEW 闯关 WIN / OVER 快捷演示入口

关联 [#12](https://github.com/cancan7777777/black-and-white/issues/12)、[#11](https://github.com/cancan7777777/black-and-white/issues/11)。用户确认在 LabVIEW 上位机增加快捷演示入口，连接后自动下完纯合法闯关对局以驱动 STM32 8×8 点阵与上位机显示 `WIN` 和 `OVER`。基线 `4d1b4e9`（`task/12-ai-member-panel` 最新已部署版本），分支 `task/12-challenge-demo`，工作树 `build/worktrees/challenge-demo`。

- 授权范围：`labview/Othello_Basic/src/` 新增 `ChallengeDemo.cs` 并接入 `OthelloPanel.cs`、`tools/build-labview.ps1`、相应测试 `BasicTests.cs` 与 `README.md`。不改 STM32 固件、`Main.vi`、棋规和串口协议；不接线、不刷机。
- 设计原则：
  - 全部通过现行串口协议发送纯合法 `@CTL` / `@PLAY` 指令（零编辑、不触发「已编辑」标志、保留正式记录，兼容离线模拟与真实 STM32 串口）。
  - 预设两套经同源 `ot_match.c` 实测校验的最短纯合法走法：
    - **演示 WIN（4 关共 64 手黑棋，总分恰好 `188.0`，精准对应任务书“总分等于 188”）**：第 1 关 8 手（B=17, W=3，8.5 分）→ 第 2 关 8 手（B=19, W=0，19.0 分）→ 第 3 关 18 手（B=39, W=0，58.5 分）→ 第 4 关 30 手（B=51, W=12，102.0 分），累计恰好 `188.0` 分触发 `OT_RESULT_WIN`。
    - **演示 OVER（2 关共 21 手黑棋，两连败）**：第 1 关 9 手（B=7, W=14，连败 1）→ 第 2 关 12 手（B=10, W=17，连败 2）触发 `OT_RESULT_OVER`。
  - 入口放在「当前对局」左侧操作栏（非 AI 模式下显示，避免挤占 AI 模式的「显示/隐藏胜率」高度），支持从任意已连接非待机状态一键自动切入闯关（黑方）开打；运行中按钮切换为「停止演示」，状态栏实时显示当前关卡与手数；任意手动控制、暂停、编辑、断开或盘面异常时立即安全中止。

## 步骤

1. **基线核对与分支创建**：
   - 核对现行部署 `labview/Othello_Basic/bin/Othello.Basic.dll`（原 SHA-256 `461781D300A8619A0433137ED699DCC6B7CAFA1398FDF74307F9C546FB6C4AB8`）对应最新 UI 基线 `4d1b4e9`（`task/12-ai-member-panel`），且确认 `ot_match.c` / `othello.c` 与固件最新分支 `task/6-keypad-direction`（`9c20cce`）完全一致。
   - 从 `4d1b4e9` 创建工作树 `build/worktrees/challenge-demo` 与分支 `task/12-challenge-demo`。
2. **纯合法最短演示序列求解与固件同源验证**：
   - 基于下位机 `ot_match.c` 确定性闯关 AI（`OT_COMPUTER_DELAY_MS = 250`、`OT_WIN_SCORE = 188`、`OT_CHALLENGE_STAGES = 4`）搜索并验证两套零编辑纯合法黑棋走法：
     - `WinDemoStages`：4 关共 64 手，累计得分 `8.5 + 19.0 + 58.5 + 102.0 = 188.0`，命中 `OT_RESULT_WIN`。
     - `OverDemoStages`：2 关共 21 手，两连败（`B=7, W=14` → `B=10, W=17`，总分 `13.5`），命中 `OT_RESULT_OVER`。
3. **代码实现与文档更新**：
   - 新增 `labview/Othello_Basic/src/ChallengeDemo.cs`：实现 `OthelloPanel` 局部类，内置两套序列、左侧按钮 `演示 WIN`（`demoChallengeWin`）与 `演示 OVER`（`demoChallengeOver`）、自动切入闯关并强制黑方开局（含白方执子自动发送 `StartWithSide(1)`）、关间自动发送 `START`、超时/未确认最多 2 次重试、运行中一键切换为 `停止演示`、任意手动控制/暂停/编辑/断开/盘面不一致安全中止。
   - 修改 `labview/Othello_Basic/src/OthelloPanel.cs`：将 `TickChallengeDemo()` 接入定时刷新，`ScheduleChallengeDemoTick()` 接入串口与盘面变更回调，在手动操作/模式切换/断连时自动中止演示；通过动态 `RowStyle` 在非 AI 视图的左侧操作栏显示 `演示 WIN` / `演示 OVER`（各 44px），在状态栏实时播报当前关卡与手数，并在演示运行期间锁定手动落子与换边按钮。
   - 修改 `tools/build-labview.ps1`：将 `ChallengeDemo.cs` 加入编译列表。
   - 修改 `labview/Othello_Basic/tests/BasicTests.cs`：新增 `CheckChallengeDemo()`，覆盖 1000×660 可见性与点击区域校验、纯合法两连败 `OVER` 完整演示、从 `OVER` 结束态一键直连 4 关纯合法恰好 `188.0` 分 `WIN` 演示、运行中手动 `停止演示` 中止、以及未编辑对局存档校验。
   - 修改 `labview/Othello_Basic/README.md`：补充「闯关快捷演示」说明。
4. **编译、自动化测试与可视化巡检**：
   - 执行 `tools/build-labview.ps1`：原生模拟器 `OthelloSimulatorV5.dll`、`MatchTests.exe`（`PASS native match and winning LED heart`）、`Othello.Basic.dll`、`BasicTests.exe` 全部 0 错误通过。
   - 离线完整回归 `build/worktrees/challenge-demo/labview/Othello_Basic/bin/BasicTests.exe`：`PASS 284 checks: framing, modes, editor, timers, replay, ranking, reconnect, panel actions`（退出码 0）。
   - Egaroucid 7.8.2 完整回归（沙箱禁止执行工作区外路径 `D:\Egaroucid_...`，已单独放行执行 `BasicTests.exe <EgaroucidPath>`）：`PASS 660 checks: framing, modes, editor, timers, replay, ranking, reconnect, panel actions`（退出码 0，耗时 2m18s）。
   - 渲染并人工核对 4 张界面预览图（`build/labview/challenge-demo-preview/`）：`challenge-ready-1000.png`、`challenge-expanded-1000.png`、`challenge-over-1000.png`、`challenge-over-1360.png`，确认 1000×660（常规与展开串口参数）和 1360×800 下 `演示 WIN` / `演示 OVER` 与 `执白开局` 等全部左侧按钮完整可见、无裁切与重叠。
5. **二进制备份、部署与冒烟验证**：
   - 确认 `LabVIEW` 进程未运行；先将原 `labview/Othello_Basic/bin/Othello.Basic.dll` 与 `BasicTests.exe` 备份至 `build/labview/challenge-demo-backup-20261210-202426`。
   - 部署新构建产物并校验 SHA-256 与工作树一致：
     - `Othello.Basic.dll`：`53214553B60714CAE88FE02977C9B900291830D1A68FBD5CE26F0A55CE6D0562`
     - `BasicTests.exe`：`4B5E732B9F3D828DB3B307D17129EB99B98CC246D828081B5570BF6BA3207369`
     - `Main.vi`：`033EE28AA3A9963862F75E2ECA55FC41FDFAD742480CEA3C286ABC0F3B9609F4`（未改动）
   - 在现行 LabVIEW 目录执行部署后冒烟测试 `labview/Othello_Basic/bin/BasicTests.exe`：`PASS 284 checks: framing, modes, editor, timers, replay, ranking, reconnect, panel actions`（退出码 0，耗时 1m49s）。

## 遗留与待验证

- 实板串口联调（连接真实 STM32 后按 `S4` 退出待机并点击 `演示 OVER` / `演示 WIN`，确认 8×8 点阵先播放 2.46s 胜方爱心后循环显示红色 `OVER` / 绿色 `WIN`）待用户上板实测。
- 本机未安装 `gh` CLI，未自动向远端 GitHub Issue #12 / #11 写入评论。
- 本任务仅在工作树 `build/worktrees/challenge-demo` 内提交并推送分支 `task/12-challenge-demo`，未改动主工作区既有未提交文件。
