# LabVIEW 前面板居中与放大操作

对应上位机 Issue #12，基于 `task/12-button-guide` 的 `f3c74e6`。用户询问如何在 LabVIEW 内操作，本次核对菜单和控件尺寸。

1. 在 `Main.vi` 前面板停止运行，选中承载 `OthelloPanel` 的 .NET 容器。用定位工具拖角放大，再拖动容器调节留白。源码中控件最小尺寸为 1000×660，建议屏幕允许时从 1280×720 的容器尺寸试起。按 Ctrl+S 保存，并重新运行核对右侧和底部按钮。见 [NI 定位和缩放对象](https://www.ni.com/docs/en-US/bundle/labview/page/moving-objects.html)。
2. 窗口运行时居中在「文件 → VI 属性 → 窗口运行时位置」选择 `Centered`。迎检占满屏幕可在同一项选 `Maximized`。见 [NI 窗口运行时位置](https://knowledge.ni.com/KnowledgeArticleDetails?id=kA00Z0000019KYeSAM)。
3. 需要单个容器随窗口变化时，若右键菜单提供 `Scale Object with Pane` 可启用。若同窗格还有其他控件，则不以 `Fit Control to Pane` 为前提。见 [NI 窗格缩放](https://www.ni.com/en/support/documentation/supplemental/06/labview-spliter-bars-explained.html)。

核对依据为当前上位机 README、`OthelloPanel` 的尺寸约束，以及 NI 文档。未在用户的 VI 上执行编辑。
