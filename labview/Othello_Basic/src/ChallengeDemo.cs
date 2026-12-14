using System;
using System.Windows.Forms;

namespace Othello.Basic {
    public sealed partial class OthelloPanel {
        enum ChallengeDemoKind { None, Win, Over }

        // 针对现行四关算法（最差 / 1/3 / 单步贪心 / 3 层剪枝）验证的纯合法零编辑序列：
        // 4 关共 69 手：13.5 + 15.0 + 67.5 + 92.0 = 188.0（WIN）。
        static readonly byte[][] WinDemoStages={
            new byte[]{ 44,22,26,50,49,46,56,33,32,58,16,14 },
            new byte[]{ 26,44,42,13,46,60 },
            new byte[]{ 44,37,22,20,18,46,30,13,23,17,47,41,12,63,7,54,3,6,1,24,32 },
            new byte[]{ 44,18,37,10,51,46,25,30,53,31,34,42,24,22,59,50,16,40,61,56,0,63,11,49,21,4,20,47,15,7 }
        };

        // 2 关共 43 手两连败：第 1 关 B=11 W=18，第 2 关 B=27 W=37（OVER）。
        static readonly byte[][] OverDemoStages={
            new byte[]{ 44,20,12,37,30,4,2,6,26,21,7,5,3 },
            new byte[]{ 44,42,19,51,37,33,17,59,29,22,61,24,49,47,40,0,9,53,12,3,54,14,20,15,6,2,31,41,57,63 }
        };

        readonly UiButton demoWin=new UiButton { Name="demoChallengeWin" };
        readonly UiButton demoOver=new UiButton { Name="demoChallengeOver" };
        readonly RowStyle switchSideRow=new RowStyle(SizeType.Absolute,44);
        readonly RowStyle liveOddsRow=new RowStyle(SizeType.Absolute,0);
        readonly RowStyle demoWinRow=new RowStyle(SizeType.Absolute,44);
        readonly RowStyle demoOverRow=new RowStyle(SizeType.Absolute,44);

        ChallengeDemoKind activeDemo;
        HostSession demoSession;
        int demoStageIndex,demoMoveIndex,demoRetries;
        bool demoNeedsReset,demoTickScheduled;
        uint? demoLastRevision;

        bool ChallengeDemoActive { get { return activeDemo!=ChallengeDemoKind.None; } }

        void ToggleChallengeDemo(ChallengeDemoKind kind) {
            if(activeDemo==kind) {
                CancelChallengeDemo("已停止自动演示");
                return;
            }
            CancelChallengeDemo(null);
            if(!active) return;
            if(offlineMode>=0 && offlineMode!=1) Safe(delegate { ActivateOfflineMode(1,false); });
            if(!session.Synchronized || session.Waiting || session.State==null ||
               session.State.Match==null || session.State.Standby || session.State.Match.LegacyTimedMode) return;
            StopEgaroucid();
            activeDemo=kind;
            demoSession=session;
            demoStageIndex=0;
            demoMoveIndex=0;
            demoRetries=0;
            demoNeedsReset=true;
            demoTickScheduled=false;
            demoLastRevision=null;
            TickChallengeDemo();
            Render();
        }

        void CancelChallengeDemo(string notice) {
            if(activeDemo==ChallengeDemoKind.None) return;
            activeDemo=ChallengeDemoKind.None;
            demoSession=null;
            demoStageIndex=demoMoveIndex=demoRetries=0;
            demoNeedsReset=false;
            demoTickScheduled=false;
            demoLastRevision=null;
            if(notice!=null && session!=null) session.Report(notice);
            else Render();
        }

        void ScheduleChallengeDemoTick() {
            if(activeDemo==ChallengeDemoKind.None || demoTickScheduled || IsDisposed || !IsHandleCreated) return;
            demoTickScheduled=true;
            try {
                BeginInvoke(new Action(delegate {
                    demoTickScheduled=false;
                    TickChallengeDemo();
                }));
            } catch(InvalidOperationException) { demoTickScheduled=false; }
        }

        string ChallengeDemoStatus() {
            if(activeDemo==ChallengeDemoKind.None) return null;
            byte[][] stages=activeDemo==ChallengeDemoKind.Win?WinDemoStages:OverDemoStages;
            string tag=activeDemo==ChallengeDemoKind.Win?"WIN (188 分)":"OVER (两连败)";
            if(demoNeedsReset) return "自动演示 "+tag+" · 正在切入闯关第 1 关…";
            int stageNum=Math.Min(stages.Length,demoStageIndex+1);
            int totalMoves=stages[stageNum-1].Length;
            int doneMoves=Math.Min(totalMoves,demoMoveIndex);
            return "自动演示 "+tag+" · 第 "+stageNum+"/"+stages.Length+" 关 ("+doneMoves+"/"+totalMoves+" 手)";
        }

        static bool IsFreshChallengeStageOne(BoardState state) {
            return state!=null && !state.Standby && state.Status==0 && state.Turn==1 &&
                state.Black==2 && state.White==2 && state.PlayerSide==1 && state.ComputerOpponent &&
                state.Match!=null && state.Match.Mode==GameMode.Challenge &&
                state.Match.ActiveMode==GameMode.Challenge && state.Match.Phase==GamePhase.Running &&
                state.Match.Stage==1 && state.Match.TotalScore==0m && state.Match.Losses==0 && !state.Match.Edited;
        }

        void TickChallengeDemo() {
            if(activeDemo==ChallengeDemoKind.None) return;
            if(!active || IsDisposed || session!=demoSession || !session.Connected) {
                CancelChallengeDemo(null);
                return;
            }
            if(!session.Synchronized || session.Waiting) return;
            BoardState state=session.State;
            MatchState match=state==null?null:state.Match;
            if(state==null || match==null || state.Standby) {
                CancelChallengeDemo("自动演示已停止：棋盘未就绪");
                return;
            }

            if(demoLastRevision.HasValue && state.Revision==demoLastRevision.Value) {
                if(++demoRetries>2) {
                    CancelChallengeDemo("自动演示已停止：下位机未确认上一步");
                    return;
                }
                demoLastRevision=null;
                if(!demoNeedsReset && demoMoveIndex>0 && match.Phase==GamePhase.Running && !state.ComputerTurn)
                    demoMoveIndex--;
            } else if(demoLastRevision.HasValue) {
                demoLastRevision=null;
                demoRetries=0;
            }

            if(demoNeedsReset) {
                if(IsFreshChallengeStageOne(state)) {
                    demoNeedsReset=false;
                    demoStageIndex=0;
                    demoMoveIndex=0;
                } else if(match.Mode==GameMode.Challenge && match.ActiveMode==GameMode.Challenge && state.PlayerSide==2 && match.HasPlayerSide) {
                    demoLastRevision=state.Revision;
                    try { session.StartWithSide(1); }
                    catch(Exception error) { CancelChallengeDemo("自动演示失败："+error.Message); }
                    return;
                } else {
                    demoLastRevision=state.Revision;
                    int seconds=selectingAiLevel?savedSeconds:(int)limit.Value;
                    try { session.Control(GameControl.Mode,GameMode.Challenge,seconds); }
                    catch(Exception error) { CancelChallengeDemo("自动演示失败："+error.Message); }
                    return;
                }
            }

            if(match.Mode!=GameMode.Challenge) {
                CancelChallengeDemo("已切换模式，自动演示已停止");
                return;
            }
            if(match.Phase==GamePhase.Paused || match.Phase==GamePhase.Editing) {
                CancelChallengeDemo("对局暂停或进入编辑，自动演示已停止");
                return;
            }

            byte[][] stages=activeDemo==ChallengeDemoKind.Win?WinDemoStages:OverDemoStages;
            if(match.Phase==GamePhase.Finished) {
                bool reachedTarget=(activeDemo==ChallengeDemoKind.Win && match.Result==GameResult.Win) ||
                    (activeDemo==ChallengeDemoKind.Over && match.Result==GameResult.Over);
                if(reachedTarget) {
                    CancelChallengeDemo(null);
                    return;
                }
                if(match.Result!=GameResult.Board || match.Stage==0 || match.Stage>=stages.Length) {
                    CancelChallengeDemo("闯关结果与预期不符，自动演示已停止");
                    return;
                }
                demoStageIndex=(int)match.Stage;
                demoMoveIndex=0;
                demoLastRevision=state.Revision;
                try { session.Control(GameControl.Start); }
                catch(Exception error) { CancelChallengeDemo("自动演示切换下一关失败："+error.Message); }
                return;
            }

            if(state.ComputerTurn) return;
            if(state.Status!=0 || state.Turn!=1 || match.Stage!=demoStageIndex+1 || demoMoveIndex>=stages[demoStageIndex].Length) {
                CancelChallengeDemo("盘面状态与预设演示不一致，已停止");
                return;
            }

            int square=stages[demoStageIndex][demoMoveIndex];
            if(!BoardView.CanPlace(state.Cells,square,state.Turn)) {
                CancelChallengeDemo("当前盘面已变化，自动演示已停止");
                return;
            }

            row.Value=square/8+1;
            col.Value=square%8+1;
            demoMoveIndex++;
            demoLastRevision=state.Revision;
            try { session.Move(square/8,square%8); }
            catch(Exception error) { CancelChallengeDemo("自动演示落子失败："+error.Message); }
        }

        void UpdateChallengeDemoControls(bool ready,bool legacyTimed,bool showChallengeDemo) {
            bool runningWin=activeDemo==ChallengeDemoKind.Win;
            bool runningOver=activeDemo==ChallengeDemoKind.Over;
            bool visible=showChallengeDemo || ChallengeDemoActive;
            demoWin.Visible=demoOver.Visible=visible;
            int rowHeight=visible?44:0;
            if(demoWinRow.Height!=rowHeight) demoWinRow.Height=rowHeight;
            if(demoOverRow.Height!=rowHeight) demoOverRow.Height=rowHeight;
            bool canStart=ready&&!legacyTimed;
            demoWin.Enabled=runningWin||(canStart&&!runningOver);
            demoOver.Enabled=runningOver||(canStart&&!runningWin);
            demoWin.Text=runningWin?"停止演示":"演示 WIN";
            demoOver.Text=runningOver?"停止演示":"演示 OVER";
            demoWin.ButtonTone=runningWin?Tone.WarmOutline:Tone.Normal;
            demoOver.ButtonTone=runningOver?Tone.WarmOutline:Tone.Normal;
        }
    }
}
