# 最新固件与上位机代码整合、AI 味注释清理与全量回归验证

## 目标与授权范围

- 关联 Issue：`#12`、`#11`。
- 起因：主工作区停留在早期分支 `task/11-challenge-next-and-ai-timeout`（`f4f016e`），且混有未提交的旧重构与注释改动；而最新下位机固件（`task/11-stage4-single-step-score` `7a249bd`，四关梯度为最差 / 1/3 / 单步贪心 / 后算 3 步 256 节点）与最新 LabVIEW 上位机（`task/12-keypad-guide-directions` `babf83d`，含无日志右侧栏与一键演示）分散在不同分支，尚未合流。
- 用户授权范围：
  1. 保留主工作区未提交内容不动，在干净隔离工作树 `build/worktrees/final-code-integration`（分支 `task/12-final-code-integration`）合并最新固件与最新上位机代码；
  2. 核对并重新校准一键闯关演示（`演示 WIN` / `演示 OVER`）以适配最新四关算法；
  3. 清理合并后最新固件与上位机源码中的 AI 说教式注释，保留接口契约、单位、硬件实测限制与关键排障说明；
  4. 执行 Keil 固件编译、原生测试与上位机 + Egaroucid 7.8.2 全量回归验证，并部署验证通过的上位机二进制产物。
- 边界声明：不接线、不烧录实板，不触碰主工作区既有未提交修改与 `Main.vi`。

## 执行进展

1. **分支合流（零冲突）**：
   - 基于 `babf83d` 新建 `task/12-final-code-integration`，合并 `7a249bd`（`ort` 策略无冲突合入 `app_keypad.h`、`ot_match.c`、`MatchTests.c` 及对应历史日志）。
2. **重新校准 `ChallengeDemo.cs` 适配最新四关算法**：
   - 合并后首次运行 `build-labview.ps1` 证实原 `OverDemoStages` 与新四关板载 AI 不再匹配（`FAIL OVER demo`）。
   - 直接链接合并后的 `othello.c` 与 `ot_match.c` 求解并端到端复演，更新 `labview/Othello_Basic/src/ChallengeDemo.cs`（零编辑、纯合法标准协议序列）：
     - `演示 WIN`：4 关共 69 手，`13.5 + 15.0 + 67.5 + 92.0 = 188.0` 精确命中 `OT_RESULT_WIN`；
     - `演示 OVER`：2 关共 43 手（第 1 关 `B=11 W=18`，第 2 关 `B=27 W=37`）两连败触发 `OT_RESULT_OVER`。
   - 同步更新 `labview/Othello_Basic/tests/BasicTests.cs` 注释中的手数说明。
3. **清理 AI 味注释（共涉及 10 个源码文件，零逻辑变更）**：
   - 固件：`main.c`（删 3 条说教式规则宣告）、`app_basic.h`（删 1 条）、`app_platform.h`（删 1 条）、`app_config.h`（精简亮度电流与光标色差说明）、`app_platform.c`（精简 DMA 合并刷新说明）、`othello.c`（精简仅判轮走方说明）、`ot_match.c`（精简白方视角说明）；保留所有单位、键号映射、四关分位与 DMA 位图说明。
   - 上位机：`EgaroucidEngine.cs`、`HostSession.cs` 改为简洁中文陈述；`OthelloPanel.cs` 删除 9 条自明型 XML 样式摘要并中文化键盘钩子说明。
4. **全量编译、测试与二进制部署**：
   - Keil MDK 编译（`tools/build-keil.ps1`）：`KEIL_EXIT=0`，`0 Error(s), 0 Warning(s)`，`Program Size: Code=19074 RO-data=758 RW-data=96 ZI-data=13192`。生成 HEX SHA-256 为 `575C6D67E5162B21F163207CC122CFB13A18EAB2E5CCA353B73181F83847131F`，与已发布的 `build/Othello_Reset_Welcome.hex` **逐字节完全一致**（证实注释清理未引入任何机器码偏差）。
   - 原生与上位机离线回归（`tools/build-labview.ps1`）：
     - `Legal stage scores against the computer: 21 46 63 80 -> 210`
     - `PASS native match and winning LED heart`
     - `PASS 287 checks: framing, modes, editor, timers, replay, ranking, reconnect, panel actions`
   - 真实 Egaroucid 7.8.2 全量回归（`BasicTests.exe <EgaroucidPath>`）：
     - `Egaroucid offline match: 52 moves, black 23, white 33`
     - `PASS 663 checks: framing, modes, editor, timers, replay, ranking, reconnect, panel actions`
   - 备份原 `labview/Othello_Basic/bin/` 至 `build/labview/final-integration-backup-20261214/`，部署新版上位机产物：
     - `Othello.Basic.dll`：`D3D7DBC76B1730DF129332F02CAB37D45AE4652A9BDC2E37AE386B62D6E3899A`
     - `BasicTests.exe`：`FC08B4B15615E6A18530EA1BD6A44D293B72B26BB1B3D6E18931E29968525DD8`
     - `native/OthelloSimulatorV5.dll`：`7E29ACE717D8C5D2A966BA7DC040209FD75CAEB1E6553C73EBFC20B409A3579F`
     - `Main.vi` 未改动：`033EE28AA3A9963862F75E2ECA55FC41FDFAD742480CEA3C286ABC0F3B9609F4`。

## 遗留与需现场核对项

- 实体板需烧录已验证一致的 `build/Othello_Reset_Welcome.hex` 后，现场实测新版 `演示 WIN`（69 手精确 188.0）与 `演示 OVER`（43 手两连败）。
- 根目录 `d:\black&white` 既有旧分支未提交改动按规则原样保留；如后续需要提交课程最终源码压缩包，应直接从本整合分支 `task/12-final-code-integration` 导出。
- `gh` CLI 未安装，远端 Issue `#12` / `#11` 评论待手动补充。
