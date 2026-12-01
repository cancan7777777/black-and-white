using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Othello.Basic {
    sealed class ArchiveWindow : Form {
        readonly BoardView board=new BoardView { Dock=DockStyle.Fill, Enabled=false };
        readonly ComboBox games=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Dock=DockStyle.Fill };
        readonly TrackBar step=new TrackBar { Dock=DockStyle.Fill, TickStyle=TickStyle.None };
        readonly Label frame=new Label { AutoSize=true, Dock=DockStyle.Fill };
        readonly OthelloPanel.UiButton previous=new OthelloPanel.UiButton { Text="上一步", Dock=DockStyle.Fill, Margin=new Padding(3,0,3,6) };
        readonly OthelloPanel.UiButton next=new OthelloPanel.UiButton { Text="下一步", Dock=DockStyle.Fill, Margin=new Padding(3,0,3,6) };
        readonly OthelloPanel.UiButton analyze=new OthelloPanel.UiButton { Text="分析对局", Dock=DockStyle.Fill, Margin=new Padding(3,0,3,6), Enabled=false, ButtonTone=OthelloPanel.Tone.Primary };
        readonly List<GameRecord> records;
        readonly GameMode[] rankModes;
        readonly ComboBox mode=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=156 };
        readonly ListView standings=new ListView { Dock=DockStyle.Fill, View=View.Details, FullRowSelect=true };
        readonly OthelloPanel.UiButton export=new OthelloPanel.UiButton { Text="导出 CSV", Size=new Size(110,40), ButtonTone=OthelloPanel.Tone.Primary };
        readonly ComboBox source=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Width=110 };
        readonly Label rankSummary=new Label { Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, Padding=new Padding(8,0,0,0) };

        public ArchiveWindow(GameArchive archive,Func<string> enginePath=null) {
            Text="棋局回放与排行榜"; StartPosition=FormStartPosition.CenterParent;
            ClientSize=new Size(770,610); MinimumSize=new Size(600,510);
            Font=new Font("Microsoft YaHei UI",10);
            int unreadable;
            records=archive.Load(out unreadable);
            rankModes=Enum.GetValues(typeof(GameMode)).Cast<GameMode>()
                .Where(value=>value!=GameMode.Ai||records.Exists(record=>record.Mode==GameMode.Ai)).ToArray();
            if(unreadable>0) Text+="（跳过 "+unreadable+" 个无法读取的记录）";
            var tabs=new TabControl { Dock=DockStyle.Fill };
            var replay=new TabPage("棋局回放") { BackColor=OthelloPanel.Canvas }; var ranking=new TabPage("排行榜") { BackColor=OthelloPanel.Canvas };
            tabs.TabPages.Add(replay); tabs.TabPages.Add(ranking); Controls.Add(tabs);

            var layout=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=4, Padding=new Padding(9) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,50)); layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
            var toolbar=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=4, RowCount=1, Margin=Padding.Empty };
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,108));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            games.Margin=new Padding(0,9,9,0);
            toolbar.Controls.Add(games,0,0);toolbar.Controls.Add(previous,1,0);toolbar.Controls.Add(next,2,0);
            toolbar.Controls.Add(analyze,3,0);
            layout.Controls.Add(toolbar,0,0); layout.Controls.Add(board,0,1); layout.Controls.Add(step,0,2); layout.Controls.Add(frame,0,3);
            replay.Controls.Add(layout);
            foreach(GameRecord game in records) games.Items.Add(string.Format("{0:g} · {1} · {2} · {3:0.#} 分 · {4}{5}",
                game.EndedUtc.ToLocalTime(),GameArchive.ModeName(game.Mode)+(game.Stage>0?" 第 "+game.Stage+" 关":""),
                game.Simulated?"模拟":"实体",game.Score,GameArchive.Outcome(game),game.Complete?"":" · 部分记录"));
            games.SelectedIndexChanged+=delegate {
                if(games.SelectedIndex<0) return;
                step.Value=0;
                step.Maximum=records[games.SelectedIndex].Frames.Count-1;
                step.Enabled=step.Maximum>0;
                RenderFrame();
            };
            step.ValueChanged+=delegate { RenderFrame(); };
            previous.Click+=delegate { if(step.Value>0) step.Value--; };
            next.Click+=delegate { if(games.SelectedIndex>=0 && step.Value<step.Maximum) step.Value++; };
            analyze.Click+=delegate {
                using(var review=new GameAnalysisWindow(records[games.SelectedIndex],enginePath)) review.ShowDialog(this);
            };
            if(games.Items.Count==0) { frame.Text="还没有已保存的棋局"; games.Enabled=step.Enabled=previous.Enabled=next.Enabled=false; }
            else games.SelectedIndex=0;

            var filters=new FlowLayoutPanel { Dock=DockStyle.Top, Height=56, Padding=new Padding(5), BackColor=OthelloPanel.Canvas };
            mode.Margin=source.Margin=new Padding(3,10,5,0);
            mode.Items.AddRange(rankModes.Select(GameArchive.ModeName).ToArray());
            source.Items.AddRange(new object[]{"实体棋盘","离线模拟"});
            filters.Controls.Add(mode); filters.Controls.Add(source); filters.Controls.Add(export);
            standings.Columns.Add("排名",50); standings.Columns.Add("结束时间",185); standings.Columns.Add("本局得分 (分)",106);
            standings.Columns.Add("总分 (分)",88); standings.Columns.Add("用时 (s)",74); standings.Columns.Add("结果",90);
            standings.SizeChanged+=delegate { standings.Columns[1].Width=Math.Max(150,standings.ClientSize.Width-428); };
            var rankingLayout=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=3 };
            rankingLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,56));
            rankingLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            rankingLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,32));
            rankingLayout.Controls.Add(filters,0,0);rankingLayout.Controls.Add(standings,0,1);
            rankingLayout.Controls.Add(rankSummary,0,2);
            ranking.Controls.Add(rankingLayout);
            mode.SelectedIndexChanged+=delegate { RenderRank(); }; source.SelectedIndexChanged+=delegate { RenderRank(); };
            source.SelectedIndex=0; mode.SelectedIndex=0;
            export.Click+=delegate {
                using(var dialog=new SaveFileDialog { Filter="CSV 文件 (*.csv)|*.csv", FileName="黑白棋排行榜.csv" }) {
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                    try { GameArchive.Export(dialog.FileName,CurrentRank()); }
                    catch(Exception error) { MessageBox.Show(this,error.Message,"导出失败"); }
                }
            };
        }

        void RenderFrame() {
            int index=games.SelectedIndex;
            if(index<0) return;
            GameRecord game=records[index];
            var displayed=game.Frames[step.Value];
            board.Board=displayed.ToBoard();
            board.Row=board.Column=-1;
            previous.Enabled=step.Value>0;
            next.Enabled=step.Value<step.Maximum;
            analyze.Enabled=GameArchive.IsSettled(game.Result) && game.Frames[game.Frames.Count-1].Status==1;
            frame.Text=string.Format("{0}/{1} · 黑 {2} 白 {3} · {4}",step.Value+1,game.Frames.Count,board.Board.Black,board.Board.White,
                game.Complete?"开局至终局":"连接期间记录，可能缺少步骤");
            int square=displayed.EditSquare-1, before=displayed.EditBefore, after=displayed.EditAfter;
            if(displayed.Action==BoardAction.None && game.Edited && step.Value>0) {
                var previousFrame=game.Frames[step.Value-1];
                if(displayed.Revision==previousFrame.Revision+1) {
                    for(int i=0;i<64;i++) {
                        if(displayed.Cells[i]==previousFrame.Cells[i]) continue;
                        if(square>=0) { square=-1;break; }
                        square=i;before=previousFrame.Cells[i]-'0';after=displayed.Cells[i]-'0';
                    }
                }
            }
            if(displayed.Action==BoardAction.Undo) frame.Text+=" · 悔棋";
            else if(square>=0 && square<64 && before>=0 && before<=2 && after>=0 && after<=2) {
                board.Column=square%8;board.Row=square/8;
                string[] pieces={"空","黑棋","白棋"};
                frame.Text=string.Format("{0}/{1} · 编辑 {2}{3}  {4} → {5}",step.Value+1,game.Frames.Count,
                    (char)('A'+board.Column),board.Row+1,pieces[before],pieces[after]);
            }
            if(step.Value==step.Maximum) frame.Text+=" · "+GameArchive.Outcome(game);
            board.Invalidate();
        }
        IEnumerable<GameRecord> SourceRecords() {
            return records.Where(record=>record.Simulated==(source.SelectedIndex==1));
        }
        List<GameRecord> CurrentRank() {
            return GameArchive.Rank(SourceRecords(),rankModes[mode.SelectedIndex]);
        }
        void RenderRank() {
            if(mode.SelectedIndex<0 || source.SelectedIndex<0) return;
            List<GameRecord> rank=CurrentRank();
            standings.BeginUpdate(); standings.Items.Clear();
            for(int i=0;i<rank.Count;i++) {
                GameRecord game=rank[i];
                standings.Items.Add(new ListViewItem(new[]{(i+1).ToString(),game.EndedUtc.ToLocalTime().ToString("g"),
                    game.Score.ToString("0.#"),game.Total.ToString("0.#"),(game.ElapsedMs/1000.0).ToString("F2"),
                    GameArchive.Outcome(game)}));
            }
            standings.EndUpdate(); export.Enabled=rank.Count>0;
            rankSummary.Text=rank.Count==0?"当前筛选下没有有效成绩":"共 "+rank.Count+" 条有效成绩";
            if(rankModes[mode.SelectedIndex]==GameMode.ExternalAi) {
                var stats=GameArchive.CountAiMatches(SourceRecords());
                rankSummary.Text=stats.Total==0?"历史胜率 · 暂无已完成 AI 对局":string.Format(
                    "历史胜率 · {0} 局    黑胜 {1:0.#%}    白胜 {2:0.#%}    平局 {3:0.#%}",
                    stats.Total,(decimal)stats.BlackWins/stats.Total,(decimal)stats.WhiteWins/stats.Total,
                    (decimal)stats.Draws/stats.Total);
            }
        }
    }
}
