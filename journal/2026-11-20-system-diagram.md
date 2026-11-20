# 课程设计总体系统框图

- 任务 [#32](https://github.com/cancan7777777/black-and-white/issues/32)，分支 `task/32-system-diagram`。
- 目标是为课程报告绘制总体架构图，覆盖实体棋盘、串口、上位机、本地记录及可选 AI 链路。
- 依据根目录《黑白棋课程设计总体方案》第 2 节、`docs/plan.md` 与 `docs/requirements.md`。AI 支路采用总体方案中的 Python 本机 TCP 桥接表示。
- 在基于 `origin/main` 的独立工作树交付，避开实验工作区正在进行的修改。

## 进度

- 使用内嵌 SVG 绘制水平、垂直直连布局，分开标记 USB-UART 下行请求和上行状态，同一端点的连接使用不同端口位置。
- 用本机 Chromium 无界面渲染进行几何检查。初查发现 AI 链路的两行文字边界过近，调宽行距后复查通过。7 个模块、7 条连线、34 个文字标签的检查覆盖端点、箭头方向、线条交叉及标签碰撞。
- 打开成品复核了分区、箭头方向、文字和边距。交付 `docs/system-diagram.html` 和 `docs/system-diagram.png`，PNG 为 2880 × 1680 像素。
- 框图提交为 `5935ac2`。三次 Git HTTPS 推送均返回 `RPC failed; curl 55 Send failure: Connection was reset`，GitHub Git 数据 API 的分支查询两次因 TLS 握手超时退出。远端文件未核实，Issue 暂保持开放。
