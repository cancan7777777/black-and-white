using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Othello.Basic {
    sealed class ArchiveView : UserControl {
        readonly BoardView board=new BoardView { Dock=DockStyle.Fill, Enabled=false };
        readonly ComboBox games=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Dock=DockStyle.Fill, AccessibleName="已保存棋局" };
        readonly TrackBar step=new TrackBar { Dock=DockStyle.Fill, TickStyle=TickStyle.None, AccessibleName="回放进度" };
        readonly Label frame=OthelloPanel.Label("");
        readonly Button previous=new OthelloPanel.UiButton(),next=new OthelloPanel.UiButton();
        readonly Button analyze=new OthelloPanel.UiButton { Name="analyzeGame",Enabled=false };
        readonly List<GameRecord> records;
        readonly GameMode[] rankModes;
        readonly ComboBox mode=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Dock=DockStyle.Fill, AccessibleName="排行模式" };
        readonly ListView standings=new ListView { Dock=DockStyle.Fill, View=View.Details, FullRowSelect=true };
        readonly Button export=new OthelloPanel.UiButton();
        readonly ComboBox source=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Dock=DockStyle.Fill, AccessibleName="对局来源" };
        readonly Label rankSummary=new Label { Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, Padding=new Padding(8,0,0,0) };
        readonly Panel body=new Panel { Dock=DockStyle.Fill,Margin=Padding.Empty };
        readonly Control replay,ranking;
        readonly OthelloPanel.UiButton replayTab=new OthelloPanel.UiButton { Name="archiveReplay" };
        readonly OthelloPanel.UiButton rankingTab=new OthelloPanel.UiButton { Name="archiveRanking" };
        Control analysis;

        public ArchiveView(GameArchive archive,Func<string> enginePath=null) {
            int unreadable;
            records=archive.Load(out unreadable);
            rankModes=Enum.GetValues(typeof(GameMode)).Cast<GameMode>()
                .Where(value=>value!=GameMode.Ai||records.Exists(record=>record.Mode==GameMode.Ai)).ToArray();
            var layout=OthelloPanel.Grid(1,44,0);
            var tabs=OthelloPanel.Grid(3,0);
            tabs.Margin=new Padding(0,0,0,6);
            tabs.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,160);
            tabs.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,160);
            replay=BuildReplay(enginePath);
            ranking=BuildRanking();
            OthelloPanel.Button(replayTab,"对局回放",delegate { ShowContent(replay); });
            OthelloPanel.Button(rankingTab,"排行榜",delegate { ShowContent(ranking); });
            tabs.Controls.Add(replayTab,0,0);
            tabs.Controls.Add(rankingTab,1,0);
            if(unreadable>0) tabs.Controls.Add(OthelloPanel.Label("已跳过 "+unreadable+" 个无法读取的记录"),2,0);
            body.Controls.Add(replay);
            body.Controls.Add(ranking);
            layout.Controls.Add(tabs,0,0);
            layout.Controls.Add(body,0,1);
            Controls.Add(layout);
            ShowContent(replay);
        }

        void ShowContent(Control page) {
            if(analysis!=null && page!=analysis) {
                analysis.Dispose();
                analysis=null;
            }
            replay.Visible=page==replay;
            ranking.Visible=page==ranking;
            page.BringToFront();
            OthelloPanel.HighlightNavigation(replayTab,page!=ranking);
            OthelloPanel.HighlightNavigation(rankingTab,page==ranking);
        }
        protected override void OnVisibleChanged(EventArgs e) {
            base.OnVisibleChanged(e);
            if(!Visible && !Disposing && !IsDisposed && analysis!=null) ShowContent(replay);
        }
        void OpenAnalysis(Func<string> enginePath) {
            var game=records[games.SelectedIndex];
            var page=OthelloPanel.Grid(1,42,0);
            var header=OthelloPanel.Grid(2,0);
            header.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,148);
            var title=OthelloPanel.Label("AI 对局分析   ·   "+GameArchive.ModeName(game.Mode));
            title.Font=new Font(Font.FontFamily,13,FontStyle.Bold);
            var back=new OthelloPanel.UiButton { Name="returnToReplay" };
            OthelloPanel.Button(back,"返回回放",delegate { ShowContent(replay); });
            header.Controls.Add(title,0,0);
            header.Controls.Add(back,1,0);
            page.Controls.Add(header,0,0);
            var viewer=new GameAnalysisView(game,enginePath);
            page.Controls.Add(viewer,0,1);
            analysis=page;
            body.Controls.Add(page);
            ShowContent(page);
            viewer.StartAnalysis();
        }

        Control BuildReplay(Func<string> enginePath) {
            var replay=OthelloPanel.Grid(2,0);
            replay.Name="archiveReplayPage";
            replay.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,390);
            replay.Controls.Add(board,0,0);
            var details=OthelloPanel.Card(OthelloPanel.Grid(1,27,32,51,30,44,45,8,45,0));
            details.Padding=new Padding(14,10,14,10);
            details.Margin=new Padding(10,0,0,0);
            details.Controls.Add(OthelloPanel.Label("已保存棋局"),0,0);
            details.Controls.Add(games,0,1);
            details.Controls.Add(frame,0,2);
            details.Controls.Add(OthelloPanel.Label("回放进度"),0,3);
            details.Controls.Add(step,0,4);
            var playback=OthelloPanel.Grid(2,0);
            OthelloPanel.Button(previous,"上一步",delegate { if(step.Value>0) step.Value--; });
            OthelloPanel.Button(next,"下一步",delegate { if(step.Value<step.Maximum) step.Value++; });
            OthelloPanel.Button(analyze,"AI 分析对局",delegate { OpenAnalysis(enginePath); },true);
            playback.Controls.Add(previous,0,0);
            playback.Controls.Add(next,1,0);
            details.Controls.Add(playback,0,5);
            details.Controls.Add(analyze,0,7);
            replay.Controls.Add(details,1,0);
            foreach(GameRecord game in records) games.Items.Add(string.Format("{0:g} · {1} · {2} · {3:0.#} 分 · {4}{5}",
                game.EndedUtc.ToLocalTime(),GameArchive.ModeName(game.Mode)+(game.Stage>0?" 第 "+game.Stage+" 关":"")+
                (game.Mode==GameMode.Challenge||game.Mode==GameMode.ExternalAi?" · 玩家执"+(game.PlayerSide==2?"白":"黑"):""),
                game.Simulated?"模拟":"实体",game.Score,GameArchive.Outcome(game),game.Complete?"":" · 部分记录"));
            games.SelectedIndexChanged+=delegate {
                if(games.SelectedIndex<0) return;
                step.Value=0;
                step.Maximum=records[games.SelectedIndex].Frames.Count-1;
                step.Enabled=step.Maximum>0;
                RenderFrame();
            };
            step.ValueChanged+=delegate { RenderFrame(); };
            if(games.Items.Count==0) { frame.Text="还没有已保存的棋局"; games.Enabled=step.Enabled=previous.Enabled=next.Enabled=false; }
            else games.SelectedIndex=0;
            return replay;
        }

        Control BuildRanking() {
            var rankingLayout=OthelloPanel.Card(OthelloPanel.Grid(1,61,0,34));
            rankingLayout.Name="archiveRankingPage";
            rankingLayout.Padding=new Padding(12,7,12,5);
            var filters=OthelloPanel.Grid(4,24,0);
            filters.Margin=new Padding(0,0,0,6);
            filters.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,196);
            filters.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,156);
            filters.ColumnStyles[3]=new ColumnStyle(SizeType.Absolute,126);
            filters.Controls.Add(OthelloPanel.Label("对弈模式"),0,0);
            filters.Controls.Add(OthelloPanel.Label("对局来源"),1,0);
            mode.Margin=source.Margin=new Padding(3,0,9,0);
            mode.Items.AddRange(rankModes.Select(GameArchive.ModeName).ToArray());
            source.Items.AddRange(new object[]{"实体棋盘","离线模拟"});
            filters.Controls.Add(mode,0,1);
            filters.Controls.Add(source,1,1);
            filters.Controls.Add(export,3,0);
            filters.SetRowSpan(export,2);
            standings.Columns.Add("排名",50); standings.Columns.Add("结束时间",185); standings.Columns.Add("本局得分 (分)",106);
            standings.Columns.Add("总分 (分)",88); standings.Columns.Add("用时 (s)",74); standings.Columns.Add("结果",90);
            standings.SizeChanged+=delegate { standings.Columns[1].Width=Math.Max(150,standings.ClientSize.Width-428); };
            rankingLayout.Controls.Add(filters,0,0);rankingLayout.Controls.Add(standings,0,1);
            rankingLayout.Controls.Add(rankSummary,0,2);
            mode.SelectedIndexChanged+=delegate { RenderRank(); }; source.SelectedIndexChanged+=delegate { RenderRank(); };
            OthelloPanel.Button(export,"导出 CSV",delegate {
                using(var dialog=new SaveFileDialog { Filter="CSV 文件 (*.csv)|*.csv", FileName="黑白棋排行榜.csv" }) {
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                    try { GameArchive.Export(dialog.FileName,CurrentRank()); }
                    catch(Exception error) { MessageBox.Show(this,error.Message,"导出失败"); }
                }
            },true);
            source.SelectedIndex=0; mode.SelectedIndex=0;
            return rankingLayout;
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
