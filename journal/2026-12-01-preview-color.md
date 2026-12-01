# 待确认落子配色与 HEX 归档

关联 [#6](https://github.com/cancan7777777/black-and-white/issues/6)。用户确认新版 HEX 解决实体板问题，并要求修改待确认落子灯色、备份清理旧镜像。以用户已验证的 `f334081` 为基线。

## 变更

- `app_led_board_pixel()` 给被选中的空格使用更偏黄的琥珀色或偏蓝色，分别对应黑方和白方。预览随原光标周期闪烁。落定棋子的橙色、青色及其亮度维持原值。
- 统一 ATK-XISP 固件路径为 `build/Othello_Reset_Welcome.hex`。以后编译通过的固件发布到同一路径，并归档上一版本。

## 验证与发布

- 原生回归通过，核对黑方预览 GRB `0x1C3800`、白方预览 GRB `0x1C0038`、落定棋子和灭灯的数值。Keil 0 错误、0 警告。1132 条 Intel HEX 记录通过校验和及 STM32F103C8 写入地址检查。
- 项目目录中 17 份原有 HEX 已归档至 `build/hex-backups/Othello-HEX-20261201-095912.zip`，内含原相对路径及 `SHA256SUMS.txt`。逐件从 ZIP 解压到内存核对哈希后移除散放副本，项目内只保留统一发布镜像。
- 当前发布镜像 SHA-256 为 `F3CFF2F419D1B4F735648DD5FE3F3DF2C223326EEFFC2AE08E904E76A6822C92`。新色的实体观感待烧录确认。
