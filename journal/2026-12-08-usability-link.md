# 界面易用性、串口恢复与 AI 验收

## 目标

按 12 月 8 日的要求检查项目名称和团队姓名、界面可读性、串口可靠性及 AI。第 3 项按用户补充跳过。关联 [上位机 #12](https://github.com/cancan7777777/black-and-white/issues/12) 和 [串口协议 #4](https://github.com/cancan7777777/black-and-white/issues/4)。

## 方案

- 沿用 [棋室界面和音乐](2026-12-04-chessroom-music.md)。放大主要操作和回合信息，允许在页眉填写团队姓名并保存在本机。
- 基于 [现有通信约定](../docs/protocol-advanced.md) 协商新版帧，加入显式长度。保留旧版协商和棋盘权威状态。超时后查询完整盘面，避免重发可能已执行的操作。
- 用新版固件共用的模拟器和收发故障注入核验通信，用现有 Egaroucid 验证 AI 应手和复盘。离线编译固件和上位机，发布前备份产物。

## 进度

1. 已核对上一轮工作树和公开 PR #52。从 `25490ad` 建立 `task/12-usability-link`，主目录包含早期未提交改动。
2. 上位机放大项目名称、导航、对局操作和回合文字。团队姓名在页眉填写并保存在本机用户目录。用实际控件绘制核对 1000×660、1360×800，预览在主目录 `build/labview/usability-link-preview`。
3. 实现 `SYNC10` 协商、显式长度和 CRC 校验。两端可从下一帧头重新接收。上位机用新序号恢复只读同步，可超时重试握手，可定期查询以补回新版下位机丢失的主动上报。通信约定及示例已写入 `docs/protocol-advanced.md`。
4. 初次上位机检查仍按人工刷新断言握手超时，调整为检查自动重试。完整回归随后检出空闲轮询延迟影响双钟计时，修正为只延后空闲轮询。故障注入用的棋盘帧补齐执棋颜色前的动作位。针对截断帧、错误帧长、迟到应答、自动恢复和团队姓名重开保存的检查通过。
5. Keil 构建为 0 错误、0 警告。Intel HEX 共 1250 条记录，共 19940 字节，已校验范围 0x08000000–0x08004DE3、每条校验和及复位向量 0x0800019D。原生用例验证新版握手、坏长度、坏 CRC、重复命令和旧版主机协商。
6. x86 上位机通过 641 项检查，包括真实 Egaroucid 完整对局、串口模拟下的限时搜索和局面胜率更新、回放、计时、姓名记忆、丢包恢复。构建日志在本机 `build/build-validation-final.log` 和 `build/managed-validation-final.log`。
7. 核对构建及发布文件的 SHA-256。该轮上位机组件为 `58981714C4339F2227C96081B5BC537E5479CD14A343C9F574554220D7FEA693`，主目录唯一发布镜像 `build/Othello_Reset_Welcome.hex` 为 `209F572F08BBDBB7FEEC243F552D56BE3F20B949753E1FE3218A3741EF87F054`。原件保存在 `build/labview/usability-link-backup-20261208-210912` 和 `build/hex-backups/Othello-HEX-20261208-210912.zip`。
8. 部署后实际加载并运行主目录的 `Main.vi`，LabVIEW 状态由空闲 1 变为运行 2，结束后回到 1。

## 现场验收

实体 STM32 的新版协议需烧录本轮 HEX 后联调。旧固件可由新版 LabVIEW 通过旧帧协议连接。

## GitHub 留痕

实现提交 `f7e7712` 已推送到 `task/12-usability-link`，[PR #53](https://github.com/cancan7777777/black-and-white/pull/53) 承接棋室界面和音乐分支。实体联调保留在对应任务中。
