# 计时模式名称统一

关联 Issue #12，承接 [PR #53](https://github.com/cancan7777777/black-and-white/pull/53) 和 [上一轮界面与通信更新](2026-12-08-usability-link.md)。

1. 在 `task/12-usability-link` 的 `1ba011e` 上，把主菜单、对局、设置及棋谱相关的模式名称统一为「计时模式」。界面共用 `GameArchive.ModeName` 中的名称，黑白各自计时与超时判负仍按原规则。
2. 通过 `tools/build-labview.ps1` 的原生测试和 269 项上位机检查，涵盖独立计时、超时判负、模式切换和棋谱。实际绘制的界面预览位于主目录 `build/labview/timed-mode-preview`。
3. 已替换本机 LabVIEW 工程的程序集和测试程序，核对源文件和部署文件 SHA-256。程序集为 `277E23337ADC32184728D50556B557EA7534ED5A693000D6141A643D72ACF092`，备份位于 `build/labview/timed-mode-backup-20261208-211736`。
