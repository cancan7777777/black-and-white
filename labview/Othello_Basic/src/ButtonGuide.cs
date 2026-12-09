using System;
using System.Drawing;
using System.Windows.Forms;

namespace Othello.Basic {
    public sealed partial class OthelloPanel {
        readonly UiButton navGuide=new UiButton { Name="navButtonGuide" };
        Control guidePage, guideReturn;

        static readonly string[] GuideCategories={
            "连接与菜单","对局控制","棋盘操作","回放与排行","设置"
        };
        static readonly string[][,] GuideEntries={
            new[,] {
                { "串口参数", "展开或收起波特率、数据位、校验和停止位。实体默认 115200 / 8N1。" },
                { "连接", "按当前方式连接。真实串口须先选 COM，显示「棋盘已同步」后再走棋。" },
                { "断开", "断开当前连接，界面清除当前棋盘。" },
                { "刷新棋盘", "读取当前完整盘面，适合板卡复位后或棋盘待同步时使用。" },
                { "主菜单 · 当前对局", "返回模式入口，或回到当前棋盘。切换页面不暂停计时。" },
                { "四种模式入口", "选择普通、闯关、计时或 AI 对弈。离线时直接进入，实机待机时先按 S4。" }
            },
            new[,] {
                { "开新局", "按右侧所选模式开局。计时模式可设置每方时长，AI 对弈可设置等级。" },
                { "开始", "在一局结束后开下一局。闯关未结算整轮时进入下一关。" },
                { "暂停 · 继续", "暂停时不能走棋，双方时钟冻结。点击「继续」恢复。" },
                { "重开本局", "按当前模式重新开局，棋盘与时钟回到新局状态。" },
                { "结束对局", "提前结束这一盘，棋谱结果显示为「未完成」。" },
                { "结束上位机", "关闭连接并退出 Main.vi 的运行循环。" }
            },
            new[,] {
                { "确认落子", "在选中格落子。至少能翻一枚对方棋子才会成功，等板端回执后更新。" },
                { "悔棋", "撤回最近的落子或编辑。人机局可撤回一组应手，已用时间不退还。" },
                { "开启编辑 · 退出编辑", "进入或退出棋盘编辑。编辑期间暂停走棋，双方时钟冻结。" },
                { "编辑选中格", "将选中格设为空、黑或白，以左边下拉框所选内容为准。" },
                { "执白开局 · 执黑开局", "闯关或 AI 对弈中切换你的执棋颜色并开新局，始终黑棋先走。" },
                { "开启 · 关闭实时胜率", "AI 模式中显示或隐藏当前盘面的黑白胜率和平局估计。" },
                { "键盘与鼠标", "方向键选格，Enter 或双击确认落子或编辑，Ctrl+Z 悔棋。" }
            },
            new[,] {
                { "对局回放", "选择保存的棋谱，拖动进度查看对应盘面、编辑位置或悔棋步。" },
                { "上一步 · 下一步", "在选中的棋谱中向前或向后移动一个记录步骤。" },
                { "AI 分析对局", "对照实战落点、引擎推荐、估计子差和胜率。" },
                { "返回回放", "退出分析页，回到所选棋谱和回放进度。" },
                { "排行榜", "按对局模式和来源筛选已结算且未编辑的棋局。" },
                { "导出 CSV", "把当前筛选到的排行榜保存为 CSV 文件。" }
            },
            new[,] {
                { "选择 Egaroucid 程序", "选择本机的 Egaroucid Console EXE，供 AI 对弈与棋谱分析使用。" },
                { "应用设置", "确认当前 AI 等级、实时胜率偏好和新局每方默认时长，返回之前的页面。" },
                { "开启音乐 · 关闭音乐", "立即播放或停止内置背景音乐，并记住开关状态。" },
                { "下一首", "切换到下一首内置曲目。也可在「曲目」下拉框直接选择。" }
            }
        };

        void OpenButtonGuide() {
            if(currentPage==guidePage) return;
            guideReturn=currentPage;
            ShowPage(guidePage);
        }

        Control BuildButtonGuide() {
            var page=Grid(1,63,46,0);
            page.Name="buttonGuidePage";
            page.Padding=new Padding(8,3,8,6);
            var header=Grid(2,0);
            header.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,142);
            var title=Label("按钮说明");
            title.ForeColor=Ink;
            title.Font=new Font("STZhongsong",23,FontStyle.Bold);
            title.Margin=new Padding(6,0,0,0);
            var back=new UiButton { Name="buttonGuideBack" };
            Button(back,"返回上一页",delegate {
                ShowPage(guideReturn??menuPage);
                if(currentPage==matchPage) FocusBoard();
            });
            back.Margin=new Padding(3,10,0,8);
            header.Controls.Add(title,0,0);
            header.Controls.Add(back,1,0);
            page.Controls.Add(header,0,0);

            var tabs=Grid(GuideCategories.Length,0);
            tabs.Margin=new Padding(0,0,0,7);
            var viewport=new Panel { Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White,
                AccessibleName="按钮说明内容" };
            var sections=new Control[GuideCategories.Length];
            var buttons=new UiButton[GuideCategories.Length];
            Action<int> select=delegate(int selected) {
                viewport.SuspendLayout();
                for(int i=0;i<sections.Length;i++) {
                    sections[i].Visible=i==selected;
                    HighlightNavigation(buttons[i],i==selected);
                }
                sections[selected].BringToFront();
                viewport.AutoScrollPosition=Point.Empty;
                viewport.ResumeLayout(true);
            };
            for(int i=0;i<GuideCategories.Length;i++) {
                int category=i;
                var button=new UiButton { Name="buttonGuideCategory"+i };
                Button(button,GuideCategories[i],delegate { select(category); });
                buttons[i]=button;
                tabs.Controls.Add(button,i,0);
                sections[i]=BuildGuideRows(GuideEntries[i],i);
                viewport.Controls.Add(sections[i]);
            }
            page.Controls.Add(tabs,0,1);
            page.Controls.Add(viewport,0,2);
            select(0);
            return page;
        }

        Control BuildGuideRows(string[,] entries,int category) {
            var rows=new TableLayoutPanel { Name="buttonGuideRows"+category,Dock=DockStyle.Top,
                AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,RowCount=entries.GetLength(0)+1,
                Margin=Padding.Empty,Padding=new Padding(1),BackColor=Color.White };
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,222));
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            rows.RowStyles.Add(new RowStyle(SizeType.Absolute,37));
            using(var normal=new Font(Font.FontFamily,11f)) {
                AddGuideCell(rows,"按钮",0,0,normal,true,Ink,Color.White);
                AddGuideCell(rows,"作用",1,0,normal,true,Ink,Color.White);
                for(int i=0;i<entries.GetLength(0);i++) {
                    rows.RowStyles.Add(new RowStyle(SizeType.Absolute,43));
                    Color fill=(i&1)==0?Color.White:Tint;
                    AddGuideCell(rows,entries[i,0],0,i+1,normal,true,fill,Ink);
                    AddGuideCell(rows,entries[i,1],1,i+1,normal,false,fill,Ink);
                }
            }
            return rows;
        }

        static void AddGuideCell(TableLayoutPanel rows,string value,int column,int row,Font font,bool bold,Color fill,Color ink) {
            var label=Label(value);
            label.Font=new Font(font,bold?FontStyle.Bold:FontStyle.Regular);
            label.ForeColor=ink;
            label.BackColor=fill;
            label.Padding=new Padding(15,0,10,0);
            label.Margin=Padding.Empty;
            rows.Controls.Add(label,column,row);
        }
    }
}
