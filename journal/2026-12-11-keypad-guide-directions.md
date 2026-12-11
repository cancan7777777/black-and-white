# 实体按键说明的方向更正

1. 关联 Issue #12。用户确认现场 S7 向上、S10 向左。按此前[同组实测](2026-11-24-welcome-keypad.md)补齐 S12 向右和 S15 向下，更新「按钮说明」里的标题、箭头、移动描述和无障碍名称。
2. 以本机当前安装的上位机版本 `d7be9c9` 为基线，从对应源码编译发布。本轮范围为上位机显示。
3. 运行 `tools/build-labview.ps1`，原生测试和 287 项上位机回归通过，其中包含四个实体方向键标签检查。生成 1000×660、展开串口参数的 1000×660 和 1360×800 预览，并检查按键说明的箭头与文字。本机预览位于 `build/labview/keypad-guide-directions-preview`。
4. 已替换 `labview/Othello_Basic/bin` 下的程序集与测试程序并逐一核对哈希。原组件备份在 `build/labview/keypad-guide-directions-backup-20261211-091742`。LabVIEW 重新启动后加载新版说明。
