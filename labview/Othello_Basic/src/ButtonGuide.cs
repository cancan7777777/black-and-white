using System.Drawing;
using System.Windows.Forms;

namespace Othello.Basic {
    public sealed partial class OthelloPanel {
        readonly UiButton navGuide=new UiButton { Name="navButtonGuide" };
        Control guidePage, guideReturn;

        // Keycap order. The STM32 converts physical scan positions before handling these key numbers.
        static readonly string[,] KeypadGuide={
            { "AI 对弈", "需连接上位机并配置 Egaroucid" },
            { "悔棋", "撤销最近的落子或编辑" },
            { "结束对局", "提前退出本局" },
            { "开局 / 待机", "欢迎动画与棋盘切换" },
            { "未分配", "当前固件没有绑定功能" },
            { "开始 / 下一关", "结算后开下一局或进下一关" },
            { "向右 →", "光标右移一格" },
            { "暂停 / 继续", "暂停时双方时钟冻结" },
            { "计时模式", "黑白双方分别计时" },
            { "向上 ↑", "光标上移一格" },
            { "确认落子", "编辑时循环切换空、黑、白" },
            { "向下 ↓", "光标下移一格" },
            { "开启 / 退出编辑", "修改选中格的棋子" },
            { "重开本局", "按当前模式重新开局" },
            { "向左 ←", "光标左移一格" },
            { "闯关模式", "STM32 对手自动应手" }
        };

        void OpenButtonGuide() {
            if(currentPage==guidePage) return;
            guideReturn=currentPage;
            ShowPage(guidePage);
        }

        Control BuildButtonGuide() {
            var page=Grid(1,59,34,0,41);
            page.Name="buttonGuidePage";
            page.Padding=new Padding(8,3,8,6);

            var header=Grid(2,0);
            header.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,142);
            var title=Label("实体键盘说明");
            title.ForeColor=Ink;
            title.Font=new Font("STZhongsong",23,FontStyle.Bold);
            title.Margin=new Padding(6,0,0,0);
            var back=new UiButton { Name="buttonGuideBack" };
            Button(back,"返回上一页",delegate {
                ShowPage(guideReturn??menuPage);
                if(currentPage==matchPage) FocusBoard();
            });
            back.Margin=new Padding(3,8,0,7);
            header.Controls.Add(title,0,0);
            header.Controls.Add(back,1,0);
            page.Controls.Add(header,0,0);

            var subtitle=Label("4 × 4 矩阵键盘 · 按键帽编号 S1–S16 查找");
            subtitle.Margin=new Padding(6,0,0,0);
            subtitle.Font=new Font(Font.FontFamily,11);
            page.Controls.Add(subtitle,0,1);

            var matrix=Grid(4,0,0,0,0);
            matrix.Name="physicalKeypadGuide";
            matrix.AccessibleName="实体矩阵键盘键位";
            for(int i=0;i<KeypadGuide.GetLength(0);i++) {
                matrix.Controls.Add(BuildKeycap(i+1,KeypadGuide[i,0],KeypadGuide[i,1]),i%4,i/4);
            }
            page.Controls.Add(matrix,0,2);

            var foot=Label("上电或板载 RESET 后按 S4 开局。S1、S9、S16 再按同一键回普通模式。");
            foot.Margin=new Padding(6,3,0,0);
            foot.Font=new Font(Font.FontFamily,11);
            page.Controls.Add(foot,0,3);
            return page;
        }

        Control BuildKeycap(int key,string action,string detail) {
            bool movement=key==7 || key==10 || key==11 || key==12 || key==15;
            var cap=Card(Grid(2,0,25));
            cap.Name="keyGuideS"+key;
            cap.AccessibleName="S"+key+" "+action;
            cap.Margin=new Padding(4,3,4,4);
            cap.Padding=new Padding(10,4,7,3);
            cap.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,47);
            if(movement) cap.BackColor=Warm;
            if(key==5) cap.BackColor=Tint;

            var number=Label("S"+key);
            number.Margin=new Padding(0,0,7,0);
            number.BackColor=movement?Color.FromArgb(110,69,34):Ink;
            number.ForeColor=Color.White;
            number.TextAlign=ContentAlignment.MiddleCenter;
            number.Font=new Font(Font.FontFamily,11,FontStyle.Bold);

            var heading=Label(action);
            heading.Margin=Padding.Empty;
            heading.ForeColor=key==5?Muted:Ink;
            heading.Font=new Font(Font.FontFamily,12.5f,FontStyle.Bold);

            var description=Label(detail);
            description.Margin=Padding.Empty;
            description.Padding=new Padding(0,1,0,0);
            description.Font=new Font(Font.FontFamily,10.5f);
            cap.Controls.Add(number,0,0);
            cap.Controls.Add(heading,1,0);
            cap.Controls.Add(description,0,1);
            cap.SetColumnSpan(description,2);
            return cap;
        }
    }
}
