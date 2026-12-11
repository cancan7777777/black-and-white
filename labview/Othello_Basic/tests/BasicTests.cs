using System;
using System.Diagnostics;
using System.IO.Ports;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Othello.Basic;

class FakeTransport : ITransport {
    public string Last;
    public event Action<string> Received;
    public event Action<string> Failed;
    public void Open() { }
    public void Send(string frame) { Last=frame; }
    public void Inject(string frame) { if(Received!=null) Received(frame); }
    public void Fail(string error) { if(Failed!=null) Failed(error); }
    public void Dispose() { }
}
public class EngineConfigProbe : MarshalByRefObject {
    public string AssemblyLocation() { return typeof(OthelloPanel).Assembly.Location; }
    public string ConfigLocation() { return EgaroucidEngine.ConfigPath; }
}
class BasicTests {
    static int checks;
    static void Check(bool value,string description) { checks++;if(!value) throw new Exception("FAIL "+description); }
    static void Reject(Action action,string description) { bool threw=false;try{action();}catch(ArgumentException){threw=true;}catch(FormatException){threw=true;}Check(threw,description); }
    static string InitialBoard() { char[] b=new string('0',64).ToCharArray();b[27]='2';b[28]='1';b[35]='1';b[36]='2';return new string(b); }
    static string State(uint seq,uint rev,string cells,int turn,int status,int black,int white) { return Protocol.Frame("@STATE,"+seq+","+rev+","+turn+","+status+","+black+","+white+","+cells); }
    static string ExternalState(uint seq,BoardState board) {
        return Protocol.Frame("@GAME5,"+seq+","+board.Revision+","+board.Turn+",0,"+board.Black+","+board.White+","+
            board.Cells+","+(int)board.Match.Mode+",0,"+board.Match.Round+",0,0,0,0,0,0,180,0,"+board.Black*2+",0");
    }
    static T FindControl<T>(Control parent, Predicate<T> match) where T : Control {
        foreach (Control child in parent.Controls) {
            T typed = child as T;
            if (typed != null && match(typed)) return typed;
            T nested = FindControl(child, match);
            if (nested != null) return nested;
        }
        return null;
    }
    static void WaitForPanel(Func<bool> predicate, string description, int timeoutMs=3000) {
        var elapsed = Stopwatch.StartNew();
        while (!predicate() && elapsed.ElapsedMilliseconds < timeoutMs) {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        Check(predicate(), description);
    }

    static void WaitForUi(int milliseconds) {
        var elapsed=Stopwatch.StartNew();
        while(elapsed.ElapsedMilliseconds<milliseconds) {
            Application.DoEvents();
            Thread.Sleep(5);
        }
    }
    sealed class AudioLease : IDisposable {
        int disposed;
        public bool IsDisposed { get { return Interlocked.CompareExchange(ref disposed,0,0)!=0; } }
        public void Dispose() { Interlocked.Exchange(ref disposed,1); }
    }

    static void CheckMusic() {
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Music-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var outputs=new System.Collections.Concurrent.ConcurrentQueue<AudioLease>();
        Func<short[],IDisposable> play=delegate(short[] samples) {
            if(samples.Length==0) throw new Exception("Music backend received zero samples");
            var output=new AudioLease();
            outputs.Enqueue(output);
            return output;
        };
        try {
            Check(BackgroundMusic.TrackNames.Length>=3,"music settings offer at least three tracks");
            var arrangements=new System.Collections.Generic.HashSet<string>();
            using(var sha=System.Security.Cryptography.SHA256.Create()) {
                for(int track=0;track<BackgroundMusic.TrackNames.Length;track++) {
                    short[] samples=MusicScore.Render(track);
                    byte[] bytes=new byte[samples.Length*2];
                    Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);
                    string hash=Convert.ToBase64String(sha.ComputeHash(bytes));
                    Check(samples.Length>80000 && Array.Exists(samples,s=>Math.Abs((int)s)>64) &&
                        samples[0]==0 && samples[samples.Length-1]==0 && arrangements.Add(hash),
                        "built-in track has a distinct audible arrangement and zero-valued loop seams "+track);
                }
            }
            using(var music=new BackgroundMusic(folder,play))
            using(var panel=new OthelloPanel(new GameArchive(Path.Combine(folder,"games")),null,music)) {
                panel.CreateControl();
                panel.Start();
                FindControl<Button>(panel,b=>b.Name=="navSettings").PerformClick();
                var toggle=FindControl<CheckBox>(panel,b=>b.Name=="musicToggle");
                var tracks=FindControl<ComboBox>(panel,c=>c.Name=="musicTrack");
                var next=FindControl<Button>(panel,b=>b.Name=="musicNext");
                Check(toggle!=null && tracks!=null && next!=null && !toggle.Checked && outputs.IsEmpty &&
                    tracks.Items.Count==BackgroundMusic.TrackNames.Length,
                    "settings show the playlist and start silent on a fresh install");
                toggle.Checked=true;
                WaitForPanel(()=>outputs.Count==1 && music.Status.StartsWith("正在播放"),"enabling music starts playback",7000);
                var first=outputs.ToArray()[0];
                next.PerformClick();
                WaitForPanel(()=>first.IsDisposed && outputs.Count==2 && tracks.SelectedIndex==1,
                    "next releases the first track and plays the next selection",7000);
                var second=outputs.ToArray()[1];
                toggle.Checked=false;
                WaitForPanel(()=>second.IsDisposed && !music.Enabled,"muting releases the active output");
                tracks.SelectedIndex=tracks.Items.Count-1;
                Check(music.TrackIndex==tracks.SelectedIndex && outputs.Count==2,
                    "selecting a track while muted changes preference without opening output");
                next.PerformClick();
                Check(tracks.SelectedIndex==0 && !music.Enabled,"next wraps from the final track while muted");
                tracks.SelectedIndex=1;
                toggle.Checked=true;
                WaitForPanel(()=>outputs.Count==3,"unmuting starts selected track",7000);
                var third=outputs.ToArray()[2];
                FindControl<Button>(panel,b=>b.Name=="navHome").PerformClick();
                FindControl<Button>(panel,b=>b.Name=="enterMode0").PerformClick();
                WaitForPanel(()=>FindControl<BoardView>(panel,b=>b.Visible && b.Board!=null)!=null,
                    "game starts normally while background music is running");
                Check(outputs.Count==3 && !third.IsDisposed,"navigation to a match keeps the current track playing");
                panel.Shutdown();
                WaitForPanel(()=>third.IsDisposed,"VI shutdown releases the player's output");
                panel.Start();
                WaitForPanel(()=>outputs.Count==4,"restarting the same VI resumes the selected soundtrack",7000);
            }
            WaitForPanel(()=>outputs.ToArray()[3].IsDisposed,"disposing a running panel releases playback");
            using(var reopened=new BackgroundMusic(folder,play)) {
                Check(reopened.Enabled && reopened.TrackIndex==1 && outputs.Count==4,
                    "a new VI instance restores its preference before allocating audio");
                reopened.Activate();
                WaitForPanel(()=>outputs.Count==5,"previously enabled music resumes on activation",7000);
                reopened.SetEnabled(false);
            }
            using(var unavailable=new BackgroundMusic(folder,delegate(short[] samples) {
                throw new InvalidOperationException("test audio device unavailable");
            })) {
                Check(!unavailable.Enabled && unavailable.TrackIndex==1,"mute and track survive reopening settings");
                unavailable.Activate();
                unavailable.SetEnabled(true);
                WaitForPanel(()=>!unavailable.Enabled && unavailable.Status.Contains("无法播放"),
                    "an unavailable audio output is reported without terminating the game",7000);
            }
            using(var opening=new ManualResetEvent(false))
            using(var release=new ManualResetEvent(false))
            using(var completed=new ManualResetEvent(false)) {
                var delayed=new AudioLease();
                using(var cancelled=new BackgroundMusic(folder,delegate(short[] samples) {
                    opening.Set();
                    if(!release.WaitOne(7000)) throw new TimeoutException("Test audio output remained blocked");
                    completed.Set();
                    return delayed;
                })) {
                    cancelled.Activate();
                    cancelled.SetEnabled(true);
                    Check(opening.WaitOne(7000),"delayed audio output begins opening");
                    cancelled.SetEnabled(false);
                    release.Set();
                    Check(completed.WaitOne(7000),"cancelled output finishes its delayed open");
                    WaitForPanel(()=>delayed.IsDisposed && !cancelled.Enabled,
                        "muting during a slow open disposes the late output and stays silent");
                }
            }
        } finally {
            Directory.Delete(folder,true);
        }
    }

    static void CheckPanel() {
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Navigation-"+Guid.NewGuid().ToString("N"));
        using (var panel = new OthelloPanel(new GameArchive(folder))) {
            panel.CreateControl();
            var connect = FindControl<Button>(panel, button => button.Text == "连接");
            var move = FindControl<Button>(panel, button => button.Text == "确认落子");
            var finish = FindControl<Button>(panel, button => button.Text == "结束上位机");
            var board = FindControl<BoardView>(panel, control => true);
            Check(panel.IsHandleCreated && board != null && connect != null && move != null && finish != null,
                "embedded control instantiates the board and actions");
            panel.Size=panel.MinimumSize;
            var undo=FindControl<Button>(panel,b=>b.Text=="悔棋");
            var members=FindControl<TextBox>(panel,input=>input.Name=="projectMembers");
            Check(FindControl<TextBoxBase>(panel,t=>t.Multiline)==null,
                "communication log panel is removed from the sidebar");
            Check(move.Font.Size>=13f && undo.Font.Size>=12f && finish.Font.Size>=11.5f,
                "sidebar primary action buttons use enlarged typography");
            Check(members!=null && !members.ReadOnly && members.Text=="" && members.Width>=160 &&
                members.Height>=26 && members.Font.Size>=14 && members.Font.Bold &&
                FindControl<Label>(panel,l=>l.Text=="智能黑白棋对弈系统")!=null,
                "header shows the project name and leaves a usable blank member field");
            members.Text="演示成员";
            Check(panel.Stopped && !connect.Enabled && !move.Enabled, "controls are disabled until VI calls Start");
            panel.Start();
            Check(FindControl<Control>(panel,c=>c.Name=="menuPage").Visible && !board.Visible,"the VI opens the mode menu");
            var home=FindControl<Button>(panel,b=>b.Name=="navHome");
            var current=FindControl<Button>(panel,b=>b.Name=="navMatch");
            var replayTab=FindControl<Button>(panel,b=>b.Name=="navReplay");
            var guideTab=FindControl<Button>(panel,b=>b.Name=="navButtonGuide");
            guideTab.PerformClick();
            var guide=FindControl<Control>(panel,c=>c.Name=="buttonGuidePage");
            var guideBack=FindControl<Button>(guide,b=>b.Name=="buttonGuideBack");
            var keypad=FindControl<TableLayoutPanel>(guide,c=>c.Name=="physicalKeypadGuide");
            Check(guide.Visible && !board.Visible && keypad.ColumnCount==4 && keypad.RowCount==4 &&
                keypad.Controls.Count==16 && keypad.GetControlFromPosition(3,3).Name=="keyGuideS16",
                "the 4 by 4 hardware guide is separate and accessible before connecting");
            Check(keypad.GetControlFromPosition(2,2).AccessibleName=="S11 确认落子" &&
                keypad.GetControlFromPosition(2,1).AccessibleName=="S7 向上 ↑" &&
                keypad.GetControlFromPosition(1,2).AccessibleName=="S10 向左 ←" &&
                keypad.GetControlFromPosition(3,2).AccessibleName=="S12 向右 →" &&
                keypad.GetControlFromPosition(2,3).AccessibleName=="S15 向下 ↓",
                "the numbered keycaps show the mapped hardware actions");
            guideBack.PerformClick();
            Check(panel.BackColor==System.Drawing.Color.FromArgb(238,242,247) &&
                board.BackColor==System.Drawing.Color.FromArgb(26,36,54) &&
                ((OthelloPanel.UiButton)home).ButtonTone==OthelloPanel.Tone.Selected,
                "menu, navigation and board use the slate theme");
            FindControl<Button>(panel,b=>b.Name=="openReplay").PerformClick();
            var archivePage=FindControl<Control>(panel,c=>c.Name=="archivePage");
            Check(archivePage.Visible && !board.Visible &&
                FindControl<Label>(archivePage,l=>l.Text=="还没有已保存的棋局")!=null,
                "the main menu opens the replay page even without an active session or records");
            FindControl<Button>(archivePage,b=>b.Name=="archiveRanking").PerformClick();
            Check(FindControl<Control>(archivePage,c=>c.Name=="archiveRankingPage").Visible && replayTab.Visible,
                "ranking opens in the same view with global navigation available");
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="navSettings").PerformClick();
            Check(FindControl<Control>(panel,c=>c.Name=="settingsPage").Visible && !board.Visible,
                "settings has its own page");
            FindControl<NumericUpDown>(panel,n=>n.Name=="preferredLevel").Value=14;
            FindControl<NumericUpDown>(panel,n=>n.Name=="preferredSeconds").Value=45;
            FindControl<Button>(panel,b=>b.Text=="应用设置").PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode0").PerformClick();
            WaitForPanel(() => board.Board != null && move.Enabled, "panel connect displays a confirmed simulated board");
            Check(connect.Height >= 40 && move.Height >= 40 && finish.Height >= 40,
                "primary actions retain large hit areas at the minimum panel size");
            Check(undo.Parent==move.Parent && undo.Left>move.Left && undo.Height>=40,
                "undo is a large button beside the move action");
            Check(panel.ClientRectangle.Contains(panel.RectangleToClient(finish.Parent.RectangleToScreen(finish.Bounds))),
                "exit remains fully visible at the minimum panel size");
            Check(board.Board.Cells == InitialBoard(), "panel renders the initial game state");
            uint guidedRevision=board.Board.Revision;
            guideTab.PerformClick();
            guideBack.PerformClick();
            Check(board.Visible && board.Board.Revision==guidedRevision && move.Enabled,
                "returning from the guide restores the current match without sending a command");
            Check(board.ShowHints && BoardView.CountLegalMoves(board.Board)==4 &&
                BoardView.CanPlace(board.Board.Cells,19,1) && !BoardView.CanPlace(board.Board.Cells,0,1),
                "the restored board shows hints for the four legal opening moves");
            var keyDown=typeof(BoardView).GetMethod("OnKeyDown",System.Reflection.BindingFlags.Instance|
                System.Reflection.BindingFlags.NonPublic);
            keyDown.Invoke(board,new object[]{new KeyEventArgs(Keys.Left)});
            Check(board.Column==2 && FindControl<NumericUpDown>(panel,n=>n.Maximum==8&&n.Value==3)!=null,
                "left arrow selects the neighboring square");
            keyDown.Invoke(board,new object[]{new KeyEventArgs(Keys.Right)});
            Check(board.Column==3 && members.Text=="演示成员","right arrow restores D3 and the header input stays intact");
            keyDown.Invoke(board,new object[]{new KeyEventArgs(Keys.Enter)});
            WaitForPanel(() => board.Board.Revision == 2, "panel move displays a confirmed change");
            Check(board.Board.Black == 4 && board.Board.White == 1, "panel refresh shows the flipped counts");
            var pause = FindControl<Button>(panel, button => button.Text == "暂停");
            var resume = FindControl<Button>(panel, button => button.Text == "继续");
            pause.PerformClick();
            WaitForPanel(() => board.Board.Match.Phase == GamePhase.Paused && !move.Enabled && resume.Enabled,
                "embedded pause disables moves and offers resume");
            resume.PerformClick();
            WaitForPanel(() => board.Board.Match.Phase == GamePhase.Running && move.Enabled,"embedded resume restores moves");
            uint lastRevision=board.Board.Revision;
            replayTab.PerformClick();
            Check(archivePage.Visible && !board.Visible && board.Board.Revision==lastRevision,
                "the match opens the replay page without disconnecting or changing the live board");
            current.PerformClick();
            Check(board.Visible && board.Board.Revision==lastRevision,"returning from replay restores the live match view");
            var pageTitle=FindControl<Label>(panel,l=>l.Name=="pageTitle");
            string casualCells=board.Board.Cells;
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode2").PerformClick();
            Check(pageTitle.Text=="计时模式" && board.Board.Match.Mode==GameMode.Timed &&
                board.Board.Match.BlackRemainingMs==45000 && board.Board.Cells==InitialBoard(),
                "timed card immediately starts an independent game using the chosen double clock");
            move.PerformClick();
            var timed=board.Board;
            Check(timed.Black==4 && timed.White==1 && timed.Turn==2,"timed game accepts a move immediately");
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode3").PerformClick();
            Check(pageTitle.Text=="AI 对弈" && board.Board.Match.Mode==GameMode.ExternalAi &&
                board.Board.Cells==InitialBoard() && FindControl<NumericUpDown>(panel,n=>n.Visible&&n.Maximum==60).Value==14,
                "AI card starts a fresh AI board using the chosen engine level");
            WaitForUi(1200);
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode2").PerformClick();
            WaitForUi(280);
            Check(board.Board.Cells==timed.Cells && board.Board.Revision==timed.Revision &&
                board.Board.Match.WhiteRemainingMs.Value>timed.Match.WhiteRemainingMs.Value-1000,
                "time spent in another mode does not run down the saved clock");
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode0").PerformClick();
            Check(pageTitle.Text=="普通对弈" && board.Board.Revision==lastRevision && board.Board.Cells==casualCells,
                "returning to the casual card restores the previous game instead of resetting it");
            var modes=FindControl<ComboBox>(panel, control=>control.Items.Contains("闯关"));
            Check(modes.Items.Count==4 && modes.Items.Contains("AI 对弈"),
                "there is one AI entry alongside casual, challenge and timed modes");
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode1").PerformClick();
            WaitForPanel(()=>board.Board.ComputerOpponent && board.Board.Match.Stage==1 && board.Board.Match.Score==1m && move.Enabled,
                "challenge panel starts at stage one with the half-point coefficient");
            move.PerformClick();
            WaitForPanel(()=>board.Board.ComputerTurn && !move.Enabled,"panel waits for the computer after the black move");
            WaitForPanel(()=>board.Board.Turn==1 && board.Board.Black==3 && board.Board.White==3 && move.Enabled,
                "panel receives the automatic white move without another click");
            var challenge=board.Board;
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode0").PerformClick();
            home.PerformClick();
            FindControl<Button>(panel,b=>b.Name=="enterMode1").PerformClick();
            Check(board.Board.Cells==challenge.Cells && board.Board.Match.Stage==challenge.Match.Stage &&
                board.Board.Match.TotalScore==challenge.Match.TotalScore,
                "returning to challenge preserves its board, stage and total");
            Check(undo.Enabled,"the firmware enables the undo button after a confirmed move");
            keyDown.Invoke(board,new object[]{new KeyEventArgs(Keys.Control|Keys.Z)});
            WaitForPanel(()=>board.Board.Cells==InitialBoard() && board.Board.Turn==1 && !undo.Enabled,
                "challenge undo restores the player turn and removes the computer reply");
            FindControl<Button>(panel,b=>b.Text=="结束对局").PerformClick();
            WaitForPanel(()=>board.Board.Status==1 && board.Board.Match.Result==GameResult.Exit,
                "ending the match confirms the terminal board");
            home.PerformClick();
            replayTab.PerformClick();
            var recordedGame=FindControl<ComboBox>(archivePage,c=>c.AccessibleName=="已保存棋局");
            var timeline=FindControl<TrackBar>(archivePage,c=>true);
            Check(recordedGame.Items.Count>0 && timeline.Maximum>0,
                "re-entering the archive loads the newly saved game");
            FindControl<Button>(archivePage,b=>b.Text=="下一步").PerformClick();
            Check(timeline.Value==1,"the embedded playback button advances the selected game");
            current.PerformClick();
            finish.PerformClick();
            Check(panel.Stopped && board.Board == null && !move.Enabled, "panel finish stops and clears the session");
        }
        if(Directory.Exists(folder)) Directory.Delete(folder,true);
    }

    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hWnd,uint msg,IntPtr wParam,IntPtr lParam);
    [DllImport("user32.dll")]
    static extern bool GetKeyboardState(byte[] lpKeyState);
    [DllImport("user32.dll")]
    static extern bool SetKeyboardState(byte[] lpKeyState);

    static void CheckKeyboardShortcuts() {
        int hostStoleEnter=0,hostStoleCtrlZ=0;
        using(var form=new Form { Width=1020,Height=700,ShowInTaskbar=false })
        using(var panel=new OthelloPanel { Dock=DockStyle.Fill }) {
            var hostEnter=new Button { TabStop=false,Left=-200,Top=-200 };
            hostEnter.Click+=delegate { hostStoleEnter++; };
            form.AcceptButton=hostEnter;
            var hostUndo=new MenuItem("Undo",delegate { hostStoleCtrlZ++; },Shortcut.CtrlZ);
            form.Menu=new MainMenu(new[]{ new MenuItem("Edit",new[]{ hostUndo }) });
            form.Controls.Add(hostEnter);
            form.Controls.Add(panel);
            form.Show();
            form.Activate();
            Application.DoEvents();
            panel.Start();
            var connect=FindControl<Button>(panel,b=>b.Text=="连接");
            var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
            var undo=FindControl<Button>(panel,b=>b.Text=="悔棋");
            var board=FindControl<BoardView>(panel,c=>true);
            var members=FindControl<TextBox>(panel,t=>t.Name=="projectMembers");
            var rowBox=FindControl<NumericUpDown>(panel,n=>n.Maximum==8 && n.Value==3);
            connect.PerformClick();
            WaitForPanel(()=>board.Board!=null && move.Enabled,"hosted panel connects before keyboard hook test");

            // Enter from a non-board focus target (coordinate box) confirms the selected move without host interception.
            rowBox.Focus();
            Application.DoEvents();
            PostMessage(rowBox.Handle,0x0100,(IntPtr)0x0D,IntPtr.Zero);
            WaitForPanel(()=>board.Board.Revision==2 && board.Board.Black==4 && board.Board.White==1,
                "WH_GETMESSAGE routes Enter to confirm a move even when focus is on coordinate input");
            Check(hostStoleEnter==0,"host AcceptButton does not steal Enter from the active Othello panel");

            // Ctrl+Z through the real Win32 message queue triggers game undo instead of host menu Undo.
            byte[] savedKeys=new byte[256],ctrlKeys=new byte[256];
            GetKeyboardState(savedKeys);
            Array.Copy(savedKeys,ctrlKeys,256);
            ctrlKeys[0x11]=0x80; // VK_CONTROL
            ctrlKeys[0xA2]=0x80; // VK_LCONTROL
            try {
                SetKeyboardState(ctrlKeys);
                PostMessage(form.Handle,0x0100,(IntPtr)0x5A,IntPtr.Zero);
                WaitForPanel(()=>board.Board.Cells==InitialBoard() && board.Board.Black==2 && !undo.Enabled,
                    "WH_GETMESSAGE routes Ctrl+Z to undo before host accelerators can consume it");
            } finally { SetKeyboardState(savedKeys); }
            Check(hostStoleCtrlZ==0,"host Ctrl+Z accelerator does not steal undo from the active Othello panel");

            // While editing projectMembers, Enter and Ctrl+Z do not trigger board actions.
            members.Focus();
            Application.DoEvents();
            uint revBefore=board.Board.Revision;
            PostMessage(members.Handle,0x0100,(IntPtr)0x0D,IntPtr.Zero);
            for(int i=0;i<15;i++) { Application.DoEvents();Thread.Sleep(10); }
            Check(board.Board.Revision==revBefore,"Enter inside the member text box does not submit a board move");

            panel.Shutdown();
            form.Close();
        }
    }

    static void CheckSerialPanel() {
        var serial=new FakeTransport();
        SerialSettings actual=null;
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Serial-"+Guid.NewGuid().ToString("N"));
        using(var panel=new OthelloPanel(new GameArchive(folder),settings=>{ actual=settings;return serial; })) {
            panel.CreateControl();
            panel.Start();
            var method=FindControl<ComboBox>(panel,c=>c.Items.Contains("真实串口"));
            var port=FindControl<ComboBox>(panel,c=>c.DropDownStyle==ComboBoxStyle.DropDown);
            var baud=FindControl<ComboBox>(panel,c=>c.Items.Contains("57600"));
            var bits=FindControl<ComboBox>(panel,c=>c.Items.Contains("7"));
            var parity=FindControl<ComboBox>(panel,c=>c.Items.Contains("Even"));
            var stops=FindControl<ComboBox>(panel,c=>c.Items.Contains("1.5"));
            Check(!port.Enabled && !baud.Enabled,"offline panel does not suggest applying COM settings");
            method.SelectedItem="真实串口";
            Check(port.Enabled && baud.Enabled && bits.Enabled && parity.Enabled && stops.Enabled,
                "choosing real serial exposes all five serial settings");
            port.Text="COM37";baud.SelectedItem="57600";bits.SelectedItem="7";parity.SelectedItem="Even";stops.SelectedItem="2";
            var connect=FindControl<Button>(panel,b=>b.Text=="连接");
            var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
            var refresh=FindControl<Button>(panel,b=>b.Text=="刷新棋盘");
            var disconnect=FindControl<Button>(panel,b=>b.Text=="断开");
            var board=FindControl<BoardView>(panel,b=>true);
            connect.PerformClick();
            WaitForPanel(()=>serial.Last!=null,"serial panel starts handshake");
            Check(actual!=null && actual.Port=="COM37" && actual.Baud==57600 && actual.DataBits==7 &&
                actual.Parity==Parity.Even && actual.StopBits==StopBits.Two,"serial panel passes the selected parameters to its transport");
            Check(!move.Enabled && board.Board==null &&
                FindControl<Label>(panel,l=>l.Text=="COM37 · 正在同步")!=null,"opening COM does not confirm a board");
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC10,2,") && !move.Enabled &&
                FindControl<Label>(panel,l=>l.Text=="COM37 · 正在同步")!=null,
                "an open port retries the missing handshake without enabling moves");
            serial.Inject(State(2,1,InitialBoard(),1,0,2,2));
            WaitForPanel(()=>move.Enabled && board.Board!=null,"the first valid refresh unlocks moves");
            Check(FindControl<Label>(panel,l=>l.Text=="COM37 · 棋盘已同步")!=null,"link badge identifies the synchronized COM port");
            move.PerformClick();
            Check(serial.Last.StartsWith("@MOVE,3,1,2,3,") && board.Board.Cells==InitialBoard(),
                "the move waits for confirmation");
            WaitForPanel(()=>serial.Last.StartsWith("@GET,4,") && !move.Enabled,"move timeout reads a fresh board and keeps moves disabled");
            serial.Inject(State(3,1,InitialBoard(),1,0,2,2));
            WaitForUi(50);
            Check(!move.Enabled,"late reply to an expired sequence cannot unlock the board");
            serial.Inject(State(4,1,InitialBoard(),1,0,2,2));
            WaitForPanel(()=>move.Enabled,"automatic refresh restores the previous position safely");
            serial.Fail("串口异常");
            WaitForPanel(()=>!move.Enabled && refresh.Enabled,"transport failure requires resynchronization");
            serial.Inject(State(0,1,InitialBoard(),1,0,2,2));
            WaitForPanel(()=>move.Enabled,"valid spontaneous board transmission restores synchronization");
            serial.Inject(State(0,9,InitialBoard(),1,0,2,2));
            WaitForPanel(()=>board.Board.Revision==9,"serial panel receives a board broadcast");
            serial.Inject(State(0,1,InitialBoard(),1,0,2,2));
            WaitForUi(50);
            Check(board.Board.Revision==9,"old unsolicited state cannot roll back the board");
            refresh.PerformClick();
            serial.Inject(State(5,1,InitialBoard(),1,0,2,2));
            WaitForPanel(()=>board.Board.Revision==1 && move.Enabled,"an explicit fresh snapshot recovers after board reboot");
            serial.Inject(Protocol.Frame("@GAME4,0,2,1,0,2,2,"+InitialBoard()+",3,0,2,0,0,0,0,0,0,180,0,4,0"));
            WaitForPanel(()=>board.Board.Match!=null && board.Board.Match.Mode==GameMode.Ai && board.Board.ComputerOpponent,
                "the panel recognizes an unsolicited AI mode change from the device");
            disconnect.PerformClick();
            Check(board.Board==null && port.Enabled && port.Text=="COM37","disconnect clears the board and preserves serial settings");
        }
    }

    static void CheckShadowCopy() {
        string bin=Path.GetDirectoryName(typeof(BasicTests).Assembly.Location);
        string cache=Path.Combine(bin,"shadow-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(cache);
        AppDomain domain=null;
        try {
            domain=AppDomain.CreateDomain("OthelloShadowCopy",null,new AppDomainSetup {
                ApplicationBase=bin,ShadowCopyFiles="true",CachePath=cache,ApplicationName="OthelloTest" });
            var probe=(EngineConfigProbe)domain.CreateInstanceAndUnwrap(typeof(EngineConfigProbe).Assembly.FullName,
                typeof(EngineConfigProbe).FullName);
            Check(!string.Equals(Path.GetDirectoryName(probe.AssemblyLocation()),bin,StringComparison.OrdinalIgnoreCase),
                "the separate AppDomain loads the component from a shadow-copy cache");
            Check(string.Equals(probe.ConfigLocation(),Path.Combine(bin,"EgaroucidPath.txt"),StringComparison.OrdinalIgnoreCase),
                "shadow-copied component reads the original project engine configuration");
        } finally {
            if(domain!=null) AppDomain.Unload(domain);
            Directory.Delete(cache,true);
        }
    }

    static void CheckPhysicalEgaroucid(string enginePath,GameArchive archive) {
        var serial=new FakeTransport();
        using(var model=new HostSession())
        using(var panel=new OthelloPanel(archive,settings=>serial)) {
            model.Connect(new SimulatedTransport());
            panel.CreateControl();
            panel.Start();
            FindControl<ComboBox>(panel,c=>c.Items.Contains("真实串口")).SelectedItem="真实串口";
            FindControl<ComboBox>(panel,c=>c.DropDownStyle==ComboBoxStyle.DropDown).Text="COM37";
            FindControl<Button>(panel,b=>b.Text=="连接").PerformClick();
            var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
            var refresh=FindControl<Button>(panel,b=>b.Text=="刷新棋盘");
            var board=FindControl<BoardView>(panel,b=>true);
            WaitForPanel(()=>serial.Last!=null && serial.Last.StartsWith("@SYNC10,1,"),"serial panel requests the current firmware protocol");
            serial.Inject(Protocol.Frame("@ERROR,1,COMMAND"));
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC9,2,"),"serial panel falls back to the player side protocol");
            serial.Inject(Protocol.Frame("@ERROR,2,COMMAND"));
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC8,3,"),"serial panel falls back to the board action protocol");
            serial.Inject(Protocol.Frame("@ERROR,3,COMMAND"));
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC7,4,"),"serial panel falls back to the standby protocol");
            serial.Inject(Protocol.Frame("@ERROR,4,COMMAND"));
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC6,5,"),"serial panel falls back to the clock protocol");
            serial.Inject(Protocol.Frame("@ERROR,5,COMMAND"));
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC5,6,"),"serial panel can fall back to the previous AI protocol");
            serial.Inject(ExternalState(6,model.State));
            WaitForPanel(()=>board.Board!=null && move.Enabled,"serial panel confirms the ordinary boot board");

            File.WriteAllText(EgaroucidEngine.ConfigPath,Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".exe"));
            model.Control(GameControl.Mode,GameMode.ExternalAi,180);
            serial.Inject(ExternalState(0,model.State));
            WaitForPanel(()=>board.Board.Match.Mode==GameMode.ExternalAi,"S1 mode broadcast enters the same AI mode");
            string openingOdds=WaitForLiveOdds(panel,board.Board,"hardware mode broadcast starts live odds");
            model.Move(2,3);
            serial.Inject(ExternalState(0,model.State));
            WaitForPanel(()=>board.Board.ExternalAiTurn && !move.Enabled &&
                FindControl<Label>(panel,l=>l.Text.Contains("EN 未落子"))!=null,"without EN the physical white turn stays reserved");
            Check(serial.Last.StartsWith("@SYNC5,6,") && board.Board.Revision==3,"missing engine sends no fallback move");
            string blackMoveOdds=WaitForLiveOdds(panel,board.Board,"hardware black move updates live odds without EN");
            Check(openingOdds!=blackMoveOdds,"hardware opening and D3 have distinct displayed probabilities");
            var retry=FindControl<Button>(panel,b=>b.Name=="retryAi");
            Check(retry!=null && retry.Visible && retry.Enabled,"AI failure exposes a retry for the same synchronized position");

            File.WriteAllText(EgaroucidEngine.ConfigPath,enginePath);
            FindControl<ComboBox>(panel,c=>c.Items.Contains("AI 对弈")).SelectedItem="AI 对弈";
            FindControl<NumericUpDown>(panel,n=>n.Maximum==60).Value=60;
            retry.PerformClick();
            Check(!retry.Visible && serial.Last.StartsWith("@SYNC5,6,"),"retry starts computation without another serial request");
            WaitForPanel(()=>serial.Last.StartsWith("@AI,7,3,"),"real EN returns a versioned white move after the level-60 search times out",12000);
            Check(FindControl<Label>(panel,l=>l.Text.Contains("等待确认"))!=null && !move.Enabled,
                "a chosen AI move waits for the device to confirm before the player can move");
            Check(panel.SessionLog.Contains("本手改用限时搜索"),
                "the timed retry is automatic and recorded in the session log");
            string[] command=Protocol.Fields(serial.Last);
            uint before=model.State.Revision;
            model.EngineMove((int)Protocol.Number(command[3]),(int)Protocol.Number(command[4]));
            Check(model.State.Revision!=before && model.State.Turn==1,"the real device state machine accepts the EN move");
            serial.Inject(ExternalState(7,model.State));
            WaitForPanel(()=>board.Board.Turn==1 && board.Board.Black==3 && board.Board.White==3 && move.Enabled,
                "the verified reply returns control to black");
            string whiteMoveOdds=WaitForLiveOdds(panel,board.Board,"hardware-confirmed EN reply updates live odds");
            Check(blackMoveOdds!=whiteMoveOdds,"the white reply replaces the old board probabilities");
            Console.WriteLine("Serial live odds: "+openingOdds+" -> "+blackMoveOdds+" -> "+whiteMoveOdds);
            model.Control(GameControl.Mode,GameMode.Casual,180);
            serial.Inject(ExternalState(0,model.State));
            WaitForPanel(()=>board.Board.Match.Mode==GameMode.Casual && move.Enabled,"S1 exit restores ordinary play");
        }
    }

    static string WaitForLiveOdds(OthelloPanel panel,BoardState state,string message) {
        var odds=SimulatedTransport.Estimate(state);
        string rates="玩家（黑） "+odds.Percent(odds.Black)+"   AI（白） "+odds.Percent(odds.White)+"   平局 "+odds.Percent(odds.Draw);
        WaitForPanel(()=>FindControl<Label>(panel,l=>l.Text.StartsWith("实时胜率 · 256 局模拟") && l.Text.EndsWith(rates))!=null,message);
        return rates;
    }

    static void CheckEngineInputEncodings(string enginePath) {
        char[] cells=InitialBoard().ToCharArray();
        cells[19]=cells[27]='1';
        var board=new BoardState(0,8,2,0,4,1,new string(cells));
        var original=Console.InputEncoding;
        try {
            foreach(var encoding in new Encoding[]{Encoding.GetEncoding(936),new UTF8Encoding(true)}) {
                Console.InputEncoding=encoding;
                var engine=new EgaroucidEngine(enginePath,5);
                var analysis=engine.Analyze(board,CancellationToken.None);
                int cell=analysis.Cell;
                Check(cell==18||cell==20||cell==34,"real EN returns a legal white move with input code page "+encoding.CodePage);
                Check(analysis.BlackDiscDifference.HasValue,"real EN returns a disc-difference score with the legal white move");
            }
        } finally {
            Console.InputEncoding=original;
        }
    }

    static void CheckEgaroucid(string enginePath) {
        string config=EgaroucidEngine.ConfigPath;
        byte[] previousConfig=File.Exists(config)?File.ReadAllBytes(config):null;
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Egaroucid-"+Guid.NewGuid().ToString("N"));
        try {
            var archive=new GameArchive(folder);
            using(var panel=new OthelloPanel(archive)) {
                panel.CreateControl();
                panel.Start();
                var connect=FindControl<Button>(panel,b=>b.Text=="连接");
                var disconnect=FindControl<Button>(panel,b=>b.Text=="断开");
                var apply=FindControl<Button>(panel,b=>b.Name=="applyNewGame");
                var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
                var pause=FindControl<Button>(panel,b=>b.Text=="暂停");
                var resume=FindControl<Button>(panel,b=>b.Text=="继续");
                var start=FindControl<Button>(panel,b=>b.Text=="开始");
                var board=FindControl<BoardView>(panel,b=>true);
                var modes=FindControl<ComboBox>(panel,c=>c.Items.Contains("AI 对弈"));
                var live=FindControl<CheckBox>(panel,c=>c.Name=="liveOdds");
                var row=FindControl<NumericUpDown>(panel,n=>n.Maximum==8);
                var col=FindControl<NumericUpDown>(panel,n=>n.Maximum==8&&n!=row);
                connect.PerformClick();
                WaitForPanel(()=>board.Board!=null && apply.Enabled,"offline board connects before Egaroucid");
                Check(live!=null && !live.Enabled,"the live win-rate switch is reserved for AI mode");
                modes.SelectedItem="AI 对弈";
                File.WriteAllText(config,Path.Combine(folder,"missing.exe"));
                uint openingRevision=board.Board.Revision;
                apply.PerformClick();
                Check(board.Board.Revision==openingRevision && move.Enabled &&
                    FindControl<Label>(panel,l=>l.Text.Contains("选择 Egaroucid 控制台程序"))!=null,
                    "missing engine leaves the existing manual game usable");

                File.WriteAllText(config,enginePath);
                apply.PerformClick();
                WaitForPanel(()=>board.Board.Match.Mode==GameMode.ExternalAi &&
                    FindControl<Label>(panel,l=>l.Text.Contains("AI 对弈 · 玩家执黑"))!=null,
                    "the single menu entry starts EN on the authoritative game");
                WaitForPanel(()=>FindControl<Label>(panel,l=>l.Text.StartsWith("局势估计 · ")&&
                    (l.Text.EndsWith("子")||l.Text.EndsWith("均势")))!=null && move.Enabled,
                    "live black-turn evaluation is displayed without taking the player's turn",12000);
                Check(board.Board.Cells==InitialBoard() && live.Enabled && live.Checked,
                    "analysis leaves the opening untouched and live odds default on");
                var opening=board.Board;
                var odds=SimulatedTransport.Estimate(opening);
                Check(odds.Total==256 && odds.Black+odds.White+odds.Draw==odds.Total,"simulated outcomes account for every trial");
                WaitForLiveOdds(panel,opening,"AI panel displays three simulated outcome probabilities");
                var oddsMeter=FindControl<Control>(panel,c=>c.Name=="liveOddsMeter");
                Check(oddsMeter!=null && oddsMeter.Visible && oddsMeter.Height>0,"the current position also has a visible odds bar");
                move.PerformClick();
                WaitForPanel(()=>board.Board.ExternalAiTurn && !move.Enabled,"white belongs to Egaroucid");
                WaitForUi(160);
                pause.PerformClick();
                WaitForPanel(()=>board.Board.Match.Phase==GamePhase.Paused && resume.Enabled,"pause reaches the match while AI mode is enabled");
                string pausedCells=board.Board.Cells;
                WaitForUi(850);
                Check(board.Board.Cells==pausedCells && !move.Enabled,"no AI move is applied during pause");
                resume.PerformClick();
                try {
                    WaitForPanel(()=>board.Board.Turn==1 && board.Board.White==3 && board.Board.Black==3 && move.Enabled,
                        "actual Egaroucid engine responds with one confirmed white move",12000);
                } catch(Exception error) {
                    throw new InvalidOperationException("Egaroucid opening diagnostic:"+Environment.NewLine+panel.SessionLog,error);
                }
                Check(board.Board.Cells[18]=='2'||board.Board.Cells[20]=='2'||board.Board.Cells[34]=='2',
                    "opening answer uses a valid white coordinate in host orientation");
                Check(SimulatedTransport.RecordedMove(opening,board.Board)==-1,"a gap of two moves has no single recorded landing");
                WaitForLiveOdds(panel,board.Board,"the odds refresh for the new confirmed position");
                live.Checked=false;
                Check(live.Text=="显示胜率"&&!oddsMeter.Visible&&FindControl<Label>(panel,l=>l.Text=="实时胜率已关闭")!=null &&
                    FindControl<Label>(panel,l=>l.Text.StartsWith("历史胜率"))==null,
                    "switching off live odds never substitutes historical rates");

                int fullGameMoves=2;
                while(board.Board.Status==0 && fullGameMoves<60) {
                    uint revision=board.Board.Revision;
                    for(int cell=0;cell<64;cell++) {
                        if(board.Board.Cells[cell]!='0') continue;
                        row.Value=cell/8+1;col.Value=cell%8+1;
                        move.PerformClick();
                        WaitForPanel(()=>board.Board.Revision!=revision || move.Enabled,"black attempt settles");
                        if(board.Board.Revision!=revision) break;
                    }
                    Check(board.Board.Revision!=revision,"a valid black move is accepted before terminal state");
                    fullGameMoves++;
                    if(board.Board.Turn==2) {
                        uint whiteRevision=board.Board.Revision;
                        WaitForPanel(()=>board.Board.Revision!=whiteRevision && (board.Board.Status==1 || move.Enabled),
                            "real engine reply is confirmed before the next black turn",12000);
                        fullGameMoves++;
                    }
                }
                Check(board.Board.Status==1 && board.Board.Turn==0 && board.Board.Match.Result==GameResult.Board,
                    "Egaroucid match terminates using course rules");
                WaitForUi(600);
                Check(board.Board.Black+board.Board.White==4+fullGameMoves && !move.Enabled,
                    "terminal board has one new piece per confirmed move and stays locked");
                string outcome=GameArchive.Outcome(board.Board.Black,board.Board.White,true);
                Check(FindControl<Label>(panel,l=>l.Text==outcome)!=null,"live terminal panel displays the board outcome");
                using(var history=new ArchiveView(archive)) {
                    FindControl<ComboBox>(history,c=>c.Items.Contains("AI 对弈")&&c.DropDownStyle==ComboBoxStyle.DropDownList).SelectedItem="AI 对弈";
                    FindControl<ComboBox>(history,c=>c.Items.Contains("离线模拟")).SelectedItem="离线模拟";
                    Check(FindControl<Label>(history,l=>l.Text.StartsWith("历史胜率 · 1 局") && l.Text.Contains("100%"))!=null,
                        "the ranking page still reports the completed game's historic rates");
                }
                live.Checked=true;
                Check(FindControl<Label>(panel,l=>l.Text=="终局 · "+outcome)!=null,
                    "live odds at game end show the confirmed result");
                live.Checked=false;
                Console.WriteLine("Egaroucid offline match: "+fullGameMoves+" moves, black "+board.Board.Black+", white "+board.Board.White);

                start.PerformClick();
                WaitForPanel(()=>board.Board.Cells==InitialBoard()&&move.Enabled,"a new AI round can start");
                row.Value=3;col.Value=4;move.PerformClick();
                WaitForPanel(()=>board.Board.Turn==2&&disconnect.Enabled,"disconnect can interrupt the AI turn");
                disconnect.PerformClick();
                connect.PerformClick();
                WaitForPanel(()=>board.Board!=null && board.Board.Cells==InitialBoard() && move.Enabled,
                    "reconnect has an independent fresh manual game");
                WaitForUi(850);
                Check(board.Board.Cells==InitialBoard() && board.Board.Turn==1 &&
                    FindControl<Label>(panel,l=>l.Visible && l.Text.StartsWith("实时胜率"))==null,
                    "no stale AI result or statistics reach the new manual connection");
            }
            int unreadable;
            var completed=archive.Load(out unreadable).Find(record=>record.Mode==GameMode.ExternalAi&&record.Result==GameResult.Board);
            Check(completed!=null && unreadable==0,"a completed AI game is available for review");
            using(var review=new Form { ClientSize=new System.Drawing.Size(1050,540) })
            using(var analysis=new GameAnalysisView(completed,()=>enginePath)) {
                review.Controls.Add(analysis);
                review.Show();
                analysis.StartAnalysis();
                var list=FindControl<ListView>(review,l=>true);
                WaitForPanel(()=>list.Items.Count>1 && list.Items[0].SubItems[2].Text!="—",
                    "a saved opening is evaluated by the real engine",12000);
                var cells=list.Items[0].SubItems;
                Check(cells[1].Text=="D3" && cells[3].Text!="—" && cells[4].Text.EndsWith("%") &&
                    cells[5].Text.EndsWith("%") && cells[6].Text.EndsWith("%"),"review shows real move, scored engine advice and simulated probabilities");
                list.Items[list.Items.Count-1].Selected=true;
                Check(FindControl<BoardView>(review,b=>true).Board.Status==1,"selecting the final row shows the recorded final board");
                review.Close();
            }
            using(var review=new Form { ClientSize=new System.Drawing.Size(1050,540) })
            using(var analysis=new GameAnalysisView(completed,null)) {
                review.Controls.Add(analysis);
                review.Show();
                analysis.StartAnalysis();
                WaitForPanel(()=>FindControl<Label>(review,l=>l.Text.StartsWith("分析完成"))!=null,
                    "review completes without an engine by evaluating every recorded turn",15000);
                var list=FindControl<ListView>(review,l=>true);
                Check(list.Items[list.Items.Count-2].SubItems[4].Text.EndsWith("%") &&
                    list.Items[0].SubItems[2].Text=="—","engine-free review retains odds while leaving suggestions blank");
                review.Close();
            }
            CheckWhiteEgaroucid(archive);
            CheckPhysicalEgaroucid(enginePath,archive);
        } finally {
            if(previousConfig!=null) File.WriteAllBytes(config,previousConfig);
            else if(File.Exists(config)) File.Delete(config);
            if(Directory.Exists(folder)) {
                foreach(string file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }
    }

    static void CheckStandbyPanel() {
        var serial=new FakeTransport();
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Standby-"+Guid.NewGuid().ToString("N"));
        try {
            using(var panel=new OthelloPanel(new GameArchive(folder),settings=>serial)) {
                panel.CreateControl();panel.Start();
                FindControl<ComboBox>(panel,c=>c.Items.Contains("真实串口")).SelectedItem="真实串口";
                FindControl<ComboBox>(panel,c=>c.DropDownStyle==ComboBoxStyle.DropDown).Text="COM37";
                FindControl<Button>(panel,b=>b.Name=="enterMode1").PerformClick();
                var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
                var start=FindControl<Button>(panel,b=>b.Text=="开始");
                var apply=FindControl<Button>(panel,b=>b.Name=="applyNewGame");
                var board=FindControl<BoardView>(panel,b=>true);
                WaitForPanel(()=>serial.Last!=null && serial.Last.StartsWith("@SYNC10,1,"),"the panel requests standby-aware synchronization");
                serial.Inject(Protocol.Frame("@GAME7,1,2,0,1,0,0,"+new string('0',64)+",0,3,1,0,0,0,0,0,3,180,0,0,0,0,0,1"));
                WaitForPanel(()=>board.Board!=null && board.Board.Standby && !move.Enabled && !start.Enabled && !apply.Enabled,
                    "the host confirms standby and disables game controls");
                Check(FindControl<Label>(panel,l=>l.Text=="待机 · 按实体 S4 开局")!=null,"the host displays the hardware switch instruction");
                Check(serial.Last.StartsWith("@SYNC10,"),"queued mode does not send a command while the board is in standby");
                serial.Inject(Protocol.Frame("@GAME7,0,3,1,0,2,2,"+InitialBoard()+",0,0,2,0,0,0,0,0,0,180,0,4,0,0,0,0"));
                WaitForPanel(()=>serial.Last.StartsWith("@CTL,2,3,MODE,1,180,"),
                    "opening the standby board sends the queued challenge command without another click");
                serial.Inject(Protocol.Frame("@GAME7,2,3,1,0,2,2,"+InitialBoard()+",0,0,2,0,0,0,0,0,0,180,0,4,0,0,0,0"));
                WaitForPanel(()=>apply.Enabled && FindControl<Label>(panel,l=>l.Text.Contains("模式未生效")&&l.Text.Contains("普通"))!=null,
                    "an ordinary-mode acknowledgement is reported as a failed challenge request");
                FindControl<Button>(panel,b=>b.Name=="navHome").PerformClick();
                FindControl<Button>(panel,b=>b.Name=="enterMode1").PerformClick();
                Check(serial.Last.StartsWith("@CTL,3,3,MODE,1,180,"),"the challenge card can retry the rejected mode");
                serial.Inject(Protocol.Frame("@GAME7,3,4,1,0,2,2,"+InitialBoard()+",1,0,3,0,0,0,0,0,0,180,1,2,0,0,0,0"));
                WaitForPanel(()=>board.Board.ComputerOpponent && board.Board.Match.Stage==1 &&
                    FindControl<Label>(panel,l=>l.Text=="已切换 · 闯关（人机）")!=null,
                    "the host confirms the actual board mode and reports computer challenge");
                move.PerformClick();
                char[] blackMove=InitialBoard().ToCharArray();
                blackMove[19]=blackMove[27]='1';
                serial.Inject(Protocol.Frame("@GAME7,4,5,2,0,4,1,"+new string(blackMove)+",1,0,3,0,0,0,0,0,0,180,1,4,0,0,0,0"));
                WaitForPanel(()=>board.Board.ComputerTurn && !move.Enabled,"the host reserves white for the board computer");
                char[] whiteMove=(char[])blackMove.Clone();
                whiteMove[18]=whiteMove[27]='2';
                serial.Inject(Protocol.Frame("@GAME7,0,6,1,0,3,3,"+new string(whiteMove)+",1,0,3,0,0,0,250,0,0,180,1,3,0,0,0,0"));
                WaitForPanel(()=>board.Board.Turn==1 && board.Board.White==3 && move.Enabled,
                    "the board computer's reply returns control to black");
                serial.Inject(Protocol.Frame("@GAME7,0,7,0,1,3,3,"+new string(whiteMove)+",1,3,3,0,0,0,250,0,3,180,1,0,0,0,0,1"));
                WaitForPanel(()=>board.Board.Standby && !move.Enabled && !start.Enabled,"an S4 shutdown returns the host to standby");
            }
        } finally {
            if(Directory.Exists(folder)) {
                foreach(string file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }
    }

    static void CheckWhiteEgaroucid(GameArchive archive) {
        using(var panel=new OthelloPanel(archive.NewRecorder())) {
            panel.CreateControl();
            panel.Start();
            FindControl<Button>(panel,b=>b.Name=="enterMode3").PerformClick();
            var side=FindControl<Button>(panel,b=>b.Name=="switchPlayerSide");
            var board=FindControl<BoardView>(panel,b=>true);
            var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
            Check(side.Visible && side.Enabled && side.Text=="执白开局","Egaroucid offers a color switch");
            side.PerformClick();
            Check(board.Board.ExternalAiTurn && !move.Enabled,"manual input is disabled during the black AI opening");
            WaitForPanel(()=>board.Board.PlayerSide==2 && board.Board.Black==4 && board.Board.White==1 && move.Enabled,
                "real Egaroucid makes a legal black opening",16000);
            WaitForPanel(()=>FindControl<Label>(panel,l=>l.Visible&&l.Text.Contains("玩家（白）")&&l.Text.Contains("AI（黑）"))!=null,
                "live probabilities label the white player and black engine",12000);
            FindControl<Button>(panel,b=>b.Text=="结束对局").PerformClick();
            int unreadable;
            Check(archive.Load(out unreadable).Exists(record=>record.Mode==GameMode.ExternalAi && record.PlayerSide==2 &&
                record.Result==GameResult.Exit),"the replay stores the white player's role");
            side.PerformClick();
            Check(board.Board.PlayerSide==1 && board.Board.Cells==InitialBoard() && move.Enabled,
                "the reverse button starts another round with the player opening as black");
        }
    }

    static void CheckChallengeDemo() {
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Demo-"+Guid.NewGuid().ToString("N"));
        var store=new GameArchive(folder);
        try {
            using(var panel=new OthelloPanel(store)) {
                panel.CreateControl();
                panel.Size=panel.MinimumSize;
                panel.Start();
                FindControl<Button>(panel,b=>b.Name=="enterMode1").PerformClick();
                var board=FindControl<BoardView>(panel,c=>true);
                var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
                var demoWin=FindControl<Button>(panel,b=>b.Name=="demoChallengeWin");
                var demoOver=FindControl<Button>(panel,b=>b.Name=="demoChallengeOver");
                WaitForPanel(()=>board.Board!=null && move.Enabled && demoWin.Enabled && demoOver.Enabled,
                    "challenge mode exposes enabled WIN and OVER demo actions");
                Check(panel.ClientRectangle.Contains(panel.RectangleToClient(demoOver.Parent.RectangleToScreen(demoOver.Bounds))) &&
                    demoWin.Height>=40 && demoOver.Height>=40,
                    "demo buttons remain large and fully visible at the minimum panel size");

                // 1. Auto-play pure-legal 2-stage OVER (21 moves).
                demoOver.PerformClick();
                WaitForPanel(()=>demoOver.Text=="停止演示","OVER demo updates its button into a stop toggle");
                WaitForPanel(()=>board.Board.Match!=null && board.Board.Match.Phase==GamePhase.Finished &&
                    board.Board.Match.Result==GameResult.Over,
                    "OVER demo completes two pure-legal losses and reaches OVER",25000);
                Check(board.Board.Match.Losses==2 && !board.Board.Match.Edited && demoOver.Text=="演示 OVER" &&
                    FindControl<Label>(panel,l=>l.Text=="OVER · 两连败，闯关已退出")!=null,
                    "OVER demo finishes unedited with two losses and restores button labels");

                // 2. Immediately click WIN demo from the finished OVER state -> exact 188.0 across 4 legal stages.
                demoWin.PerformClick();
                WaitForPanel(()=>demoWin.Text=="停止演示","WIN demo starts directly from a settled challenge result");
                WaitForPanel(()=>board.Board.Match!=null && board.Board.Match.Phase==GamePhase.Finished &&
                    board.Board.Match.Result==GameResult.Win,
                    "WIN demo completes four pure-legal stages and reaches WIN",45000);
                Check(board.Board.Match.Stage==4 && board.Board.Match.TotalScore==188m && !board.Board.Match.Edited &&
                    demoWin.Text=="演示 WIN" && FindControl<Label>(panel,l=>l.Text=="WIN · 已达 188 分，闯关已退出")!=null,
                    "WIN demo finishes unedited at exactly 188 points");

                // 3. Cancel mid-run restores manual control cleanly.
                demoOver.PerformClick();
                WaitForPanel(()=>demoOver.Text=="停止演示" && board.Board.Match.Phase==GamePhase.Running &&
                    board.Board.Black+board.Board.White>4,"restarted OVER demo begins playing moves",5000);
                demoOver.PerformClick();
                WaitForPanel(()=>demoOver.Text=="演示 OVER","clicking the active demo button cancels the run");
                uint stoppedRev=board.Board.Revision;
                WaitForUi(450);
                Check(board.Board.Revision<=stoppedRev+1,"cancelled demo stops submitting further player moves");

                int unreadable;
                var saved=store.Load(out unreadable);
                Check(unreadable==0 && saved.Count>=6 && saved.TrueForAll(g=>!g.Edited),
                    "completed demo stages archive cleanly as unedited legal records");
                panel.Shutdown();
            }
        } finally { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
    }

    static void CheckWhiteChallengePanel() {
        string folder=Path.Combine(Path.GetTempPath(),"Othello-White-Challenge-"+Guid.NewGuid().ToString("N"));
        using(var panel=new OthelloPanel(new GameArchive(folder))) {
            panel.CreateControl();
            panel.Start();
            FindControl<Button>(panel,b=>b.Name=="enterMode1").PerformClick();
            var side=FindControl<Button>(panel,b=>b.Name=="switchPlayerSide");
            var board=FindControl<BoardView>(panel,b=>true);
            var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
            Check(side.Visible && side.Enabled && side.Text=="执白开局","challenge offers a color switch");
            side.PerformClick();
            Check(side.Text=="执黑开局" && board.Board.PlayerSide==2 && board.Board.ComputerTurn && !move.Enabled,
                "the panel reserves the first black move for the board computer");
            WaitForPanel(()=>board.Board.Turn==2 && move.Enabled,"the computer opening unlocks white for the player");
            Check(board.Board.Black==4 && board.Board.White==1 && board.Board.Match.Score==0.5m,
                "the challenge display scores the player's white piece");
            var before=board.Board;
            int square=0;
            while(square<64 && !BoardView.CanPlace(before.Cells,square,2)) square++;
            Check(square<64,"a legal white reply is available");
            var row=FindControl<NumericUpDown>(panel,n=>n.Maximum==8);
            var col=FindControl<NumericUpDown>(panel,n=>n.Maximum==8&&n!=row);
            row.Value=square/8+1;
            col.Value=square%8+1;
            move.PerformClick();
            WaitForPanel(()=>board.Board.Turn==2 && board.Board.Revision>before.Revision+1,
                "the computer replies as black in challenge");
            FindControl<Button>(panel,b=>b.Text=="悔棋").PerformClick();
            Check(board.Board.Turn==2 && board.Board.Cells==before.Cells,
                "undo returns to the previous white decision");
        }
        if(Directory.Exists(folder)) Directory.Delete(folder,true);
    }

    static void CheckSerialPlayerSide() {
        using(var host=new HostSession()) {
            var serial=new FakeTransport();
            string opening=InitialBoard();
            host.Connect(serial);
            serial.Inject(Protocol.Frame("@GAME9,1,1,1,0,2,2,"+opening+",1,0,2,0,0,0,0,0,0,180,1,2,0,0,0,0,0,0,0,0,0,1"));
            Check(host.Synchronized && host.State.PlayerSide==1 && host.State.Match.HasPlayerSide,
                "the new serial frame advertises the selectable side");
            host.StartWithSide(2);
            Check(serial.Last.StartsWith("@CTL,2,1,SIDE,2,0,") && host.State.PlayerSide==1,
                "color changes are requested with the current revision and wait for acknowledgement");
            serial.Inject(Protocol.Frame("@GAME9,2,2,1,0,2,2,"+opening+",1,0,3,0,0,0,0,0,0,180,1,2,0,0,0,0,0,0,0,0,0,2"));
            Check(host.State.PlayerSide==2 && host.State.ComputerTurn && host.Message.Contains("玩家执白"),
                "a confirmed white selection makes the board computer play black");
        }
    }

    static void CheckLinkRecovery() {
        const string openingFields=",0,0,1,0,0,0,0,0,0,180,0,4,0,0,0,0,0,0,0,0,0,1";
        const string moveFields=",0,0,1,0,0,0,0,0,0,180,0,8,0,0,0,0,1,0,0,0,0,1";
        string opening=Protocol.Envelope("@GAME9,1,1,1,0,2,2,"+InitialBoard()+openingFields);
        char[] changed=InitialBoard().ToCharArray();changed[19]=changed[27]='1';
        string landed=new string(changed)+moveFields;
        long clock=0;
        using(var host=new HostSession(()=>clock)) {
            var serial=new FakeTransport();
            host.Connect(serial);
            Check(serial.Last.StartsWith("@SYNC10,1,"),"connect sends the legacy-readable envelope probe");
            serial.Inject(opening.Substring(0,20)+opening);
            Check(host.Synchronized && host.State.Revision==1,"a new header recovers from a truncated frame without a newline");
            host.Move(2,3);
            Check(serial.Last[0]=='!' && Protocol.Fields(serial.Last)[0]=="@PLAY","negotiated mutations include an explicit length");
            serial.Inject(Protocol.Frame("@GAME9,2,2,2,0,4,1,"+landed));
            serial.Inject(Protocol.Frame("!001:GAME9,2,2,2,0,4,1,"+landed));
            Check(host.Waiting && host.State.Revision==1,"a downgrade or a wrong length with valid CRC cannot acknowledge a move");
            clock=1500;host.Tick();
            Check(host.Waiting && !host.Synchronized && Protocol.Fields(serial.Last)[0]=="@SYNC10" &&
                Protocol.Fields(serial.Last)[1]=="3","lost move acknowledgement sends a new read rather than playing again");
            serial.Inject(Protocol.Envelope("@GAME9,2,2,2,0,4,1,"+landed));
            Check(host.Waiting && host.State.Revision==1,"the late acknowledgement cannot replace the recovery request");
            serial.Inject(Protocol.Envelope("@GAME9,3,2,2,0,4,1,"+landed));
            Check(host.Synchronized && host.State.Revision==2 && !host.Waiting,"recovery confirms the move exactly once");
            clock=3500;host.Tick();
            Check(Protocol.Fields(serial.Last)[1]=="4","idle polling can recover a lost keypad broadcast");
            serial.Inject(Protocol.Envelope("@GAME9,4,3,1,0,2,2,"+InitialBoard()+openingFields));
            Check(host.State.Revision==3,"idle poll reconciles the missing update");
        }
        clock=0;
        using(var host=new HostSession(()=>clock)) {
            var serial=new FakeTransport();
            host.Connect(serial);
            clock=1500;host.Tick();
            Check(serial.Last.StartsWith("@SYNC10,2,"),"a lost initial probe is retried once");
            clock=3000;host.Tick();
            Check(serial.Last.StartsWith("@SYNC9,3,"),"an older device that ignores the probe is still reachable");
        }
    }

    static void CheckTeamPersistence() {
        string directory=Path.Combine(Path.GetTempPath(),"Othello-Team-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(directory,"Team.txt");
        try {
            using(var panel=new OthelloPanel(new GameArchive(directory),null,new BackgroundMusic(directory),path)) {
                var input=FindControl<TextBox>(panel,text=>text.Name=="projectMembers");
                Check(input.Text=="","the new setup leaves team names for the user");
                input.Text="棋室测试成员";
                panel.Shutdown();
                input.Text="棋室测试成员、演示成员";
                panel.Shutdown();
            }
            using(var panel=new OthelloPanel(new GameArchive(directory),null,new BackgroundMusic(directory),path)) {
                Check(FindControl<TextBox>(panel,text=>text.Name=="projectMembers").Text=="棋室测试成员、演示成员",
                    "the last saved team names appear again after recreating the VI panel");
            }
        } finally {
            if(Directory.Exists(directory)) Directory.Delete(directory,true);
        }
    }

    static void CheckAdvanced() {
        using(var host=new HostSession()) {
            var legacy=new FakeTransport();
            host.Connect(legacy);
            var probes=new[]{"@SYNC10","@SYNC9","@SYNC8","@SYNC7","@SYNC6","@SYNC5","@SYNC4","@SYNC3","@SYNC2","@SYNC","@GET"};
            for(int i=0;i<probes.Length;i++) {
                int sequence=i+1;
                Check(legacy.Last.StartsWith(probes[i]+","+sequence+","),"negotiation tries "+probes[i]);
                if(i<probes.Length-1) legacy.Inject(Protocol.Frame("@ERROR,"+sequence+",COMMAND"));
            }
            legacy.Inject(State(11,1,InitialBoard(),1,0,2,2));
            host.Move(2,3);
            Check(legacy.Last.StartsWith("@MOVE,12,"),"legacy host move format preserved");
        }
        using(var host=new HostSession()) {
            var oldAdvanced=new FakeTransport();
            host.Connect(oldAdvanced);
            oldAdvanced.Inject(Protocol.Frame("@GAME,1,1,1,0,2,2,"+InitialBoard()+",0,0,1,0,0,0,0,0,0,180"));
            string sent=oldAdvanced.Last;
            bool unsupported=false;
            try { host.Control(GameControl.Mode,GameMode.Challenge,180); }
            catch(InvalidOperationException error) { unsupported=error.Message.Contains("未提供人机闯关"); }
            Check(unsupported && oldAdvanced.Last==sent,"an old two-player firmware cannot silently accept computer challenge");
            bool missingClocks=false;
            try { host.Control(GameControl.Mode,GameMode.Timed,180); }
            catch(InvalidOperationException error) { missingClocks=error.Message==HostSession.DualClocksRequired; }
            Check(missingClocks && oldAdvanced.Last==sent,"an old one-clock firmware cannot silently start a timed game");
            host.Control(GameControl.Mode,GameMode.Casual,180);
            Check(oldAdvanced.Last.StartsWith("@CTL,2,1,MODE,0,180,"),"preserve older firmware's ordinary mode");
        }
        using(var host=new HostSession()) {
            var restarted=new FakeTransport();
            host.Connect(restarted);
            restarted.Inject(Protocol.Frame("@GAME7,1,290,1,0,2,2,"+InitialBoard()+",0,0,22,0,0,0,0,0,0,180,0,4,0,0,0,0"));
            host.Control(GameControl.Mode,GameMode.Challenge,180);
            restarted.Inject(State(0,2,new string('0',64),0,1,0,0));
            Check(!host.Synchronized && restarted.Last.StartsWith("@SYNC10,3,"),
                "a reset while connected discards the old command and renegotiates the board");
            restarted.Inject(Protocol.Frame("@ERROR,2,STALE"));
            Check(host.Waiting,"a stale reply from before reset cannot cancel the new synchronization");
            restarted.Inject(Protocol.Frame("@GAME7,3,2,0,1,0,0,"+new string('0',64)+",0,3,1,0,0,0,0,0,3,180,0,0,0,0,0,1"));
            Check(host.Synchronized && host.State.Standby,"a lower board revision is accepted after renegotiation");
            restarted.Inject(Protocol.Frame("@GAME7,0,3,1,0,2,2,"+InitialBoard()+",0,0,2,0,0,0,0,0,0,180,0,4,0,0,0,0"));
            host.Control(GameControl.Mode,GameMode.Challenge,180);
            Check(restarted.Last.StartsWith("@CTL,4,3,MODE,1,180,"),"the first mode request after S4 uses the new revision");
            restarted.Inject(Protocol.Frame("@GAME7,4,4,1,0,2,2,"+InitialBoard()+",1,0,3,0,0,0,0,0,0,180,1,2,0,0,0,0"));
            Check(host.State.ComputerOpponent && host.State.Match.ActiveMode==GameMode.Challenge,
                "serial challenge works on the first attempt after reset synchronization");
        }
        using(var host=new HostSession()) {
            host.Connect(new SimulatedTransport());
            Check(host.State.Match.Mode==GameMode.Casual && host.SupportsExternalAi,"advanced default boot game with current capabilities");
            host.Control(GameControl.Mode,GameMode.Challenge,180);
            Check(host.State.ComputerOpponent && host.State.Match.Stage==1 && host.State.Match.TotalScore==0m,
                "human-versus-computer challenge confirmed");
            host.Control(GameControl.Edit);
            host.Edit(2,3,1);
            Check(host.State.Match.Edited && host.State.Black==3 && host.State.Cells[19]=='1',"edit changes confirmed cell and counts");
            host.Control(GameControl.Edit);
            host.Control(GameControl.End);
            Check(host.State.Match.Result==GameResult.Exit && host.State.Match.Score==0m && host.State.Match.TotalScore==0m,
                "early exit does not score");
            host.Control(GameControl.Start);
            Check(host.State.Cells==InitialBoard() && !host.State.Match.Edited,"start initializes a fresh round");
            host.Move(2,3);
            uint stageRound=host.State.Match.Round;
            host.Control(GameControl.Restart);
            Check(host.State.Cells==InitialBoard() && host.State.Match.Round!=stageRound && host.State.Match.Stage==1,
                "restart restores the initial setup and keeps the current challenge stage");
            host.Control(GameControl.Mode,GameMode.Timed,1);
            Check(host.State.Match.BlackRemainingMs==1000 && host.State.Match.WhiteRemainingMs==1000,"new host receives two full clocks");
            host.Control(GameControl.Pause);
            uint paused=host.State.Match.RemainingMs;
            Thread.Sleep(1100);
            host.Refresh();
            Check(host.State.Match.RemainingMs==paused,"paused timer remains frozen past the limit");
            host.Control(GameControl.Resume);
            Thread.Sleep(1100);
            host.Tick();
            Check(host.State.Match.Result==GameResult.Time && host.State.Match.Total==2 && host.State.Match.ElapsedMs==1000 &&
                host.State.Match.BlackRemainingMs==0 && host.State.Match.WhiteRemainingMs==1000,
                "timer settles exactly at limit and credits the current round");
            Check(host.Message.Contains("黑方超时判负"),"a timed settlement names the side that ran out of time");
            Check(GameArchive.Outcome(host.State)=="白棋胜",
                "the host reports the timeout loser as the loser regardless of the disc count");
        }
    }

    static void CheckClockPanel() {
        var serial=new FakeTransport();
        string archiveFolder=Path.Combine(Path.GetDirectoryName(typeof(BasicTests).Assembly.Location),
            "clock-archive-"+Guid.NewGuid().ToString("N"));
        try {
        using(var panel=new OthelloPanel(new GameArchive(archiveFolder),settings=>serial)) {
            panel.CreateControl();panel.Start();
            FindControl<ComboBox>(panel,c=>c.Items.Contains("真实串口")).SelectedItem="真实串口";
            FindControl<ComboBox>(panel,c=>c.DropDownStyle==ComboBoxStyle.DropDown).Text="COM37";
            FindControl<Button>(panel,b=>b.Text=="连接").PerformClick();
            WaitForPanel(()=>serial.Last!=null&&serial.Last.StartsWith("@SYNC10,1,"),"clock panel requests the newest split-clock format");
            string fields=",2,1,0,2,2,"+InitialBoard()+",2,0,2,0,0,";
            const string scores=",0,0,0,180,0,4,0,";
            serial.Inject(Protocol.Frame("@GAME6,1"+fields+"178800"+scores+"178800,180000"));
            WaitForPanel(()=>FindControl<Label>(panel,l=>l.Text=="黑棋 02:59    白棋 03:00")!=null,"separate clocks are visible");
            var clock=FindControl<Label>(panel,l=>l.Text.StartsWith("黑棋 02:59"));
            var scoring=FindControl<Label>(panel,l=>l.Text.Contains("本局 2 分"));
            var board=FindControl<BoardView>(panel,view=>true);
            var pause=FindControl<Button>(panel,b=>b.Text=="暂停");
            var move=FindControl<Button>(panel,b=>b.Text=="确认落子");
            var refresh=FindControl<Button>(panel,b=>b.Text=="刷新棋盘");
            var resume=FindControl<Button>(panel,b=>b.Text=="继续");
            Check(FindControl<TextBoxBase>(panel,t=>t.Multiline)==null,"communication log box is absent from the timed sidebar");
            Check(clock.Height>0,"clock is allotted space in the sidebar");
            Check(pause!=null && move!=null && refresh!=null,"timed play actions are present");
            int clockChanges=0,scoreChanges=0,enabledChanges=0;
            string initialLog=panel.SessionLog;
            clock.TextChanged+=delegate { clockChanges++; };
            scoring.TextChanged+=delegate { scoreChanges++; };
            pause.EnabledChanged+=delegate { enabledChanges++; };
            move.EnabledChanged+=delegate { enabledChanges++; };
            refresh.EnabledChanged+=delegate { enabledChanges++; };
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC6,2,"),"the first automatic timed poll was sent");
            Check(pause.Enabled && move.Enabled && refresh.Enabled && enabledChanges==0,
                "background timed polling does not disable the player controls while the reply is pending");
            serial.Inject(Protocol.Frame("@GAME6,2"+fields+"178100"+scores+"178100,180000"));
            WaitForPanel(()=>board.Board.Match.BlackRemainingMs==178100,"panel processes a second sample in the same displayed second");
            Check(clockChanges==0 && scoreChanges==0 && enabledChanges==0 && panel.SessionLog==initialLog,
                "the same displayed second leaves timer, score, controls and session log unchanged");
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC6,3,"),"the next automatic timed poll was sent");
            serial.Inject(Protocol.Frame("@GAME6,3"+fields+"177900"+scores+"177900,180000"));
            WaitForPanel(()=>clock.Text=="黑棋 02:58    白棋 03:00","new second reaches the clock asynchronously");
            Check(clockChanges==1 && scoreChanges==0 && enabledChanges==0 && panel.SessionLog==initialLog,
                "only the active clock text updates across a second boundary");
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC6,4,"),"a poll is pending when the player clicks pause");
            pause.PerformClick();
            Check(serial.Last.StartsWith("@CTL,5,2,PAUSE,") && !move.Enabled,"the player command takes precedence and waits for its own reply");
            serial.Inject(Protocol.Frame("@GAME6,5,3,1,0,2,2,"+InitialBoard()+",2,1,2,0,0,177850,2150,0,0,180,0,4,0,177850,180000"));
            WaitForPanel(()=>resume.Enabled && board.Board.Match.Phase==GamePhase.Paused,"confirmed pause replaces the running state");
            serial.Inject(Protocol.Frame("@GAME6,4"+fields+"177900"+scores+"177900,180000"));
            WaitForUi(100);
            Check(resume.Enabled && board.Board.Match.Phase==GamePhase.Paused && !panel.SessionLog.Contains("忽略不属于当前请求"),
                "a superseded automatic reply is silently dropped after the player command succeeds");
            resume.PerformClick();
            string running=",4,1,0,2,2,"+InitialBoard()+",2,0,2,0,0,";
            serial.Inject(Protocol.Frame("@GAME6,6"+running+"177850"+scores+"177850,180000"));
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC6,7,"),"resuming starts the background clock poll again");
            WaitForPanel(()=>!move.Enabled && refresh.Enabled && serial.Last.StartsWith("@SYNC6,8,"),
                "an actual missed poll still marks the connection unsynchronized and sends a recovery poll");
            serial.Inject(Protocol.Frame("@GAME6,8"+running+"176350"+scores+"176350,180000"));
            WaitForPanel(()=>move.Enabled && pause.Enabled,"the next confirmed poll recovers the connection");
            WaitForPanel(()=>serial.Last.StartsWith("@SYNC6,9,"),"the recovered panel polls once more");
            string expiredCells=new string('1',40)+new string('2',20)+new string('0',4);
            serial.Inject(Protocol.Frame("@GAME6,9,5,0,1,40,20,"+expiredCells+",2,3,2,2,0,0,3000,0,2,180,0,80,0,0,1000"));
            WaitForPanel(()=>FindControl<Label>(panel,l=>l.Text=="白棋胜")!=null,
                "a black timeout shows white as the winner on the panel even with more black discs");
            WaitForPanel(()=>clock.Text=="黑棋 00:00    白棋 00:01","the expired clock stays at zero next to the surviving clock");
            int unreadable;
            GameRecord timed=new GameArchive(archiveFolder).Load(out unreadable).Find(r=>r.Result==GameResult.Time);
            Check(unreadable==0 && timed!=null && timed.BlackRemainingMs==0 && timed.WhiteRemainingMs==1000,
                "a timed settlement archives both clocks");
            Check(timed!=null && GameArchive.Outcome(timed)=="白棋胜",
                "the archived timed round keeps the timeout loser even though black holds more discs");
            var modes=FindControl<ComboBox>(panel,c=>c.Items.Contains("计时模式"));
            var apply=FindControl<Button>(panel,b=>b.Name=="applyNewGame");
            var restart=FindControl<Button>(panel,b=>b.Text=="重开本局");
            modes.SelectedItem="计时模式";
            apply.PerformClick();
            Check(serial.Last.StartsWith("@CTL,10,5,MODE,2,180,"),"serial board with confirmed dual clocks accepts timed mode");
            serial.Inject(Protocol.Frame("@GAME5,10,6,1,0,2,2,"+InitialBoard()+",2,0,3,0,0,180000,0,0,0,180,0,4,0"));
            WaitForPanel(()=>clock.Text==HostSession.DualClocksRequired && !move.Enabled && !restart.Enabled,
                "a one-clock reply is incompatible even if the mode field says timed");
            Check(apply.Enabled && FindControl<Label>(panel,l=>l.Text.StartsWith("旧固件共用计时"))==null &&
                !panel.SessionLog.Contains("已切换 · 计时模式"),"legacy reply explains the upgrade without presenting a shared clock");
        }
        } finally {
            if(Directory.Exists(archiveFolder)) {
                foreach(string file in Directory.GetFiles(archiveFolder)) File.Delete(file);
                Directory.Delete(archiveFolder);
            }
        }
    }

    static void CheckOutcomes() {
        var frame=new ReplayFrame { Status=1, Cells=new string('1',30)+new string('2',16)+new string('0',18) };
        var record=new GameRecord { Result=GameResult.Over };
        record.Frames.Add(frame);
        Check(GameArchive.Outcome(record)=="黑棋胜","terminal cells determine black victory even for a partial replay and challenge OVER");
        frame.Cells=new string('2',30)+new string('1',16)+new string('0',18);
        record.Result=GameResult.Win;
        Check(GameArchive.Outcome(record)=="白棋胜","terminal cells determine white victory independently of challenge WIN");
        frame.Cells=InitialBoard();
        record.Result=GameResult.Time;
        record.BlackRemainingMs=0; record.WhiteRemainingMs=1000;
        Check(GameArchive.Outcome(record)=="白棋胜","the side that runs out of time loses even when the discs are equal");
        frame.Cells=new string('1',40)+new string('2',20)+new string('0',4);
        Check(GameArchive.Outcome(record)=="白棋胜","a black timeout loses despite black holding more discs");
        record.BlackRemainingMs=1000; record.WhiteRemainingMs=0;
        Check(GameArchive.Outcome(record)=="黑棋胜","a white timeout loses despite white holding fewer discs");
        record.BlackRemainingMs=0; record.WhiteRemainingMs=0;
        Check(GameArchive.Outcome(record)=="超时（胜方未知）","two expired clocks cannot determine a winner from the disc count");
        record.BlackRemainingMs=null; record.WhiteRemainingMs=null;
        Check(GameArchive.Outcome(record)=="超时（胜方未知）","a legacy record with no clocks or previous turn has no inferred winner");
        frame.Revision=8;
        record.Frames.Insert(0,new ReplayFrame { Status=0, Cells=frame.Cells, Turn=1, Revision=7 });
        Check(GameArchive.Outcome(record)=="白棋胜","a legacy replay infers the timeout from a consecutive unchanged board");
        record.Frames[0].Revision=6;
        Check(GameArchive.Outcome(record)=="超时（胜方未知）","a missing legacy frame prevents inferring the timeout loser");
        frame.Cells=new string('1',30)+new string('2',16)+new string('0',18);
        record.Result=GameResult.Exit;
        Check(GameArchive.Outcome(record)=="未完成","exiting with more pieces does not award a win");
        record.Result=GameResult.Board;
        frame.Status=0;
        Check(GameArchive.Outcome(record)=="未完成","a replay without a terminal frame has no outcome");
    }

    static void CheckLegacyTimeout() {
        var serial=new FakeTransport();
        string cells=new string('1',20)+new string('2',40)+new string('0',4);
        string terminal=",21,0,1,20,40,"+cells+",2,3,3,20,0,0,1000,0,2,1,0,40,0";
        using(var host=new HostSession()) {
            host.Connect(serial);
            serial.Inject(Protocol.Frame("@GAME5,1,20,2,0,20,40,"+cells+",2,0,3,0,0,700,300,0,0,1,0,40,0"));
            serial.Inject(Protocol.Frame("@GAME5,0"+terminal));
            Check(GameArchive.Outcome(host.State)=="黑棋胜" && host.Message.Contains("白方超时判负"),
                "a legacy live timeout uses the preceding turn even when white holds more discs");
            serial.Inject(Protocol.Frame("@GAME5,0"+terminal));
            Check(GameArchive.Outcome(host.State)=="黑棋胜","a repeated terminal frame retains the inferred outcome");
        }
        using(var host=new HostSession()) {
            host.Connect(serial);
            serial.Inject(Protocol.Frame("@GAME5,1"+terminal));
            Check(GameArchive.Outcome(host.State)=="超时（胜方未知）","joining a finished legacy game does not guess the winner");
        }
    }

    static void CheckEditedReplay() {
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Edited-"+Guid.NewGuid().ToString("N"));
        try {
            var archive=new GameArchive(folder);
            using(var host=new HostSession()) {
                host.Changed+=delegate { archive.Observe(host.State,true); };
                host.Connect(new SimulatedTransport());
                host.Control(GameControl.Edit);
                host.Edit(2,3,2);
                Check(host.State.Match.Action==BoardAction.Edit && host.State.Match.EditSquare==20 &&
                    host.State.Match.EditBefore==0 && host.State.Match.EditAfter==2,"edit frame identifies the square and pieces");
                host.Control(GameControl.Undo);
                Check(host.State.Cells==InitialBoard() && host.State.Match.Action==BoardAction.Undo,"undo confirms the restored snapshot");
                host.Control(GameControl.End);
            }
            using(var replay=new ArchiveView(archive)) {
                replay.CreateControl();
                var step=FindControl<TrackBar>(replay,t=>true);
                var board=FindControl<BoardView>(replay,b=>true);
                step.Value=2;
                Check(board.Row==2&&board.Column==3 && FindControl<Label>(replay,l=>l.Text.Contains("编辑 D3  空 → 白棋"))!=null,
                    "saved replay highlights the edited point and shows the old and new pieces");
                step.Value=3;
                Check(board.Board.Cells==InitialBoard() && FindControl<Label>(replay,l=>l.Text.EndsWith("悔棋"))!=null,
                    "saved replay shows the undo step with its restored board");
            }
        } finally {
            if(Directory.Exists(folder)) {
                foreach(string file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }
    }

    static GameRecord AiRecord(int black,int white,GameResult result=GameResult.Board) {
        return new GameRecord { Mode=GameMode.ExternalAi,Result=result,Frames={new ReplayFrame {
            Status=1,Cells=new string('1',black)+new string('2',white)+new string('0',64-black-white)
        }}};
    }

    static void CheckAiHistory() {
        Check(GameArchive.CountAiMatches(new GameRecord[0]).Total==0,"empty AI history has no denominator");
        var edited=AiRecord(39,25);edited.Edited=true;
        var casual=AiRecord(41,23);casual.Mode=GameMode.Casual;
        var unfinished=AiRecord(39,25);unfinished.Frames[0].Status=0;
        var records=new[]{AiRecord(39,25),AiRecord(37,27),AiRecord(20,44),AiRecord(30,30),
            edited,casual,unfinished,AiRecord(39,25,GameResult.Exit)};
        var stats=GameArchive.CountAiMatches(records);
        Check(stats.BlackWins==2 && stats.WhiteWins==1 && stats.Draws==1 && stats.Total==4,
            "AI history uses the same sample for black wins, white wins and draws and excludes edited and unfinished games");
    }

    static void CheckInterruptedSerialArchive() {
        string folder=Path.Combine(Path.GetTempPath(),"Othello-Serial-Switch-"+Guid.NewGuid().ToString("N"));
        var archive=new GameArchive(folder);
        try {
            using(var host=new HostSession()) {
                host.Changed+=delegate { archive.Observe(host.State,false,false,true); };
                host.Connect(new SimulatedTransport());
                host.Move(2,3);
                var before=host.State;
                host.Control(GameControl.Mode,GameMode.Timed,60);
                Check(host.State.Match.Mode==GameMode.Timed && host.State.Cells==InitialBoard(),
                    "switching a single board starts the confirmed new mode");
                int unreadable;
                var records=archive.Load(out unreadable);
                Check(unreadable==0 && records.Count==1 && records[0].Mode==GameMode.Casual &&
                    !records[0].Simulated && records[0].Result==GameResult.Exit && records[0].Frames.Count==2 &&
                    records[0].Frames[1].Cells==before.Cells &&
                    GameArchive.Rank(records,GameMode.Casual).Count==0,
                    "the displaced serial game keeps its mode and last position without adding a ranked score");
            }
        } finally {
            if(Directory.Exists(folder)) Directory.Delete(folder,true);
        }
    }

    static void CheckArchive() {
        string folder=Path.Combine(Path.GetDirectoryName(typeof(BasicTests).Assembly.Location),"archive-test-"+Guid.NewGuid().ToString("N"));
        var archive=new GameArchive(folder);
        var modes=new[]{GameMode.Casual,GameMode.Challenge,GameMode.Timed,GameMode.ExternalAi};
        try {
            using(var host=new HostSession()) {
                host.Changed+=delegate { archive.Observe(host.State,true); };
                host.Connect(new SimulatedTransport());
                host.Move(2,3);
                host.Control(GameControl.End);
                host.Refresh();
                foreach(GameMode mode in modes) {
                    for(int trial=0;trial<5;trial++) {
                        host.Control(GameControl.Mode,mode,1);
                        if(mode==GameMode.Timed) {
                            if(trial%2==1) host.Move(2,3);
                            Thread.Sleep(1050);
                            host.Refresh();
                        } else {
                            for(int moves=0;host.State.Status==0 && moves<60;moves++) {
                                uint revision=host.State.Revision;
                                if(host.State.ComputerTurn) {
                                    Thread.Sleep(275);
                                    host.Refresh();
                                    if(host.State.Revision==revision) throw new Exception("Computer did not answer the black move");
                                    continue;
                                }
                                for(int i=0;i<64 && host.State.Revision==revision;i++) {
                                    int square=(i+trial*7)%64;
                                    if(host.State.ExternalAiTurn) host.EngineMove(square/8,square%8);
                                    else host.Move(square/8,square%8);
                                }
                                if(host.State.Revision==revision) throw new Exception("Archive test could not find a legal move");
                            }
                        }
                        if(host.State.Status!=1) throw new Exception("Archive test round did not finish");
                    }
                }
            }
            int unreadable;
            var reopened=new GameArchive(folder).Load(out unreadable);
            int savedCount=1+5*modes.Length;
            Check(unreadable==0 && reopened.Count==savedCount,"all real simulated rounds reopen with no duplicate on refresh");
            GameRecord exited=reopened.Find(record=>record.Result==GameResult.Exit);
            Check(exited!=null && exited.Complete && exited.Frames.Count==3 && exited.Frames[0].Cells==InitialBoard() &&
                exited.Frames[1].ToBoard().White==1,"replay preserves opening, move and finish");
            using(var replay=new ArchiveView(archive)) {
                replay.CreateControl();
                var board=FindControl<BoardView>(replay,b=>true);
                var step=FindControl<TrackBar>(replay,t=>true);
                var previous=FindControl<Button>(replay,b=>b.Text=="上一步");
                var next=FindControl<Button>(replay,b=>b.Text=="下一步");
                var analyze=FindControl<Button>(replay,b=>b.Name=="analyzeGame");
                var game=FindControl<ComboBox>(replay,c=>c.Items.Count==savedCount);
                var source=FindControl<ComboBox>(replay,c=>c.Items.Contains("离线模拟"));
                var rank=FindControl<ListView>(replay,t=>true);
                Check(board.Board.Cells==InitialBoard() && !previous.Enabled && next.Enabled,"replay opens at the first confirmed frame");
                Check(analyze!=null && analyze.Enabled,"a normally completed recording can be analyzed");
                analyze.PerformClick();
                var inPlace=FindControl<GameAnalysisView>(replay,v=>true);
                Check(inPlace!=null && inPlace.Visible,"the archive analyzes the selected record in the same window");
                FindControl<Button>(replay,b=>b.Name=="returnToReplay").PerformClick();
                Check(inPlace.IsDisposed && FindControl<Control>(replay,c=>c.Name=="archiveReplayPage").Visible,
                    "returning to replay cancels review and restores the timeline");
                step.Value=step.Maximum;
                Check(board.Board.Status==1 && previous.Enabled && !next.Enabled,"replay ends at the confirmed terminal frame");
                game.SelectedIndex=game.Items.Count-1;
                Check(step.Value==0 && board.Board.Cells==InitialBoard(),"changing record resets the replay cursor");
                Check(Convert.ToString(game.SelectedItem).Contains("未完成"),"the replay list labels an exited round as unfinished");
                Check(!analyze.Enabled,"analysis is disabled for an unfinished recording");
                step.Value=step.Maximum;
                Check(FindControl<Label>(replay,l=>l.Text.EndsWith(" · 未完成"))!=null,
                    "the last frame of an exited round shows unfinished");
                Check(rank.Items.Count==0,"real and simulated results are filtered independently");
                source.SelectedItem="离线模拟";
                Check(rank.Items.Count==5 && rank.Items[0].SubItems.Count==6,"ranking window shows simulated scores and timing columns");
                Check(rank.Items[0].SubItems[5].Text==GameArchive.Outcome(GameArchive.Rank(reopened,GameMode.Casual)[0]),
                    "the ranking result column shows the final board outcome");
            }
            foreach(GameMode mode in modes) {
                var edited=new GameRecord { Mode=mode, Result=GameResult.Board, Score=64, Edited=true };
                reopened.Add(edited);
                var rank=GameArchive.Rank(reopened,mode);
                Check(rank.Count==5 && !rank.Contains(edited) && rank[0].Score>=rank[4].Score && rank.TrueForAll(game=>game.Complete),
                    "per-mode leaderboard uses five complete simulated rounds and excludes edits and exits");
                reopened.Remove(edited);
                string export=Path.Combine(folder,"rank-"+mode+".csv");
                GameArchive.Export(export,rank);
                Check(File.ReadAllLines(export).Length==6,"rank export contains header and five records");
                File.Delete(export);
            }
            var stagedArchive=new GameArchive(folder);
            var opening=Protocol.ParseState(Protocol.Fields(Protocol.Frame("@GAME3,1,1,1,0,2,2,"+InitialBoard()+",1,0,91,142,0,0,0,0,0,180,3,6,0")));
            string finishPayload="@GAME3,0,2,0,1,31,0,"+new string('1',31)+new string('0',33)+",1,3,91,188,0,0,430,0,4,180,3,93,1";
            var settled=Protocol.ParseState(Protocol.Fields(Protocol.Frame(finishPayload)));
            Check(settled.Match.Stage==3 && settled.Match.Score==46.5m && settled.Match.TotalScore==188.5m,
                "staged wire protocol preserves fractional scores exactly");
            var autoExit=Protocol.ParseState(Protocol.Fields(Protocol.Frame(finishPayload.Replace("@GAME3","@GAME4"))));
            Check(settled.Match.ActiveMode==GameMode.Challenge && autoExit.Match.ActiveMode==GameMode.Casual &&
                autoExit.Match.Mode==GameMode.Challenge && autoExit.Match.TotalScore==188.5m,
                "new firmware exits active challenge without losing the archived challenge result");
            Reject(()=>Protocol.ParseState(Protocol.Fields(Protocol.Frame(finishPayload.Replace(",3,93,1",",3,94,1")))),
                "staged wire protocol rejects wrong coefficient scores");
            stagedArchive.Observe(opening,true); stagedArchive.Observe(settled,true);
            string legacyPath=Path.Combine(folder,"legacy.xml");
            File.WriteAllText(legacyPath,"<GameRecord><Id>legacy</Id><Mode>Challenge</Mode><Score>25</Score><Total>100</Total>"+
                "<Frames><ReplayFrame><Cells>"+InitialBoard()+"</Cells></ReplayFrame></Frames></GameRecord>");
            File.WriteAllText(Path.Combine(folder,"broken.xml"),"<GameRecord><Frames><ReplayFrame><Cells>"+
                new string('X',64)+"</Cells></ReplayFrame></Frames></GameRecord>");
            var loaded=stagedArchive.Load(out unreadable);
            var fractional=loaded.Find(record=>record.Stage==3);
            var legacyRecord=loaded.Find(record=>record.Id=="legacy");
            Check(unreadable==1 && fractional!=null && fractional.Score==46.5m && fractional.Total==188.5m &&
                legacyRecord!=null && legacyRecord.Score==25m && legacyRecord.Total==100m,"archive preserves new fractions and reads old integer records");
            Check(!GameArchive.Rank(loaded,GameMode.Challenge).Contains(legacyRecord),"unfinished legacy data is excluded from the standings");
            string fractionalCsv=Path.Combine(folder,"fractional.csv");
            GameArchive.Export(fractionalCsv,new[]{fractional});
            Check(File.ReadAllLines(fractionalCsv)[1].Contains(",46.5,188.5,"),"CSV preserves both half-point values");
            Check(File.ReadAllLines(fractionalCsv)[1].EndsWith(",黑棋胜"),"CSV exports the final board outcome");
        } finally {
            if(Directory.Exists(folder)) {
                foreach(string file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            Check(Protocol.Crc("123456789")==0x29B1,"independent CCITT-FALSE vector");
            Check(Protocol.Fields("@GET,1,2792\n")[0]=="@GET","independent Python binascii GET frame vector");
            Reject(delegate { Protocol.Fields("@GET,1,0000\n"); },"bad CRC");
            Reject(delegate { Protocol.Number("4294967296"); },"U32 overflow");
            Reject(delegate { Protocol.ParseState(Protocol.Fields(State(1,1,new string('0',64),1,0,2,2))); },"inconsistent counts");
            LineBuffer buffer=new LineBuffer();int complete=0,overflows=0;buffer.Line+=delegate {complete++;};buffer.Error+=delegate{overflows++;};
            string valid=State(1,1,InitialBoard(),1,0,2,2);
            buffer.Feed(valid.Substring(0,10));Check(complete==0,"partial frame");buffer.Feed(valid.Substring(10)+valid);Check(complete==2,"fragmented and coalesced frames");
            buffer.Feed(new string('x',300)+"\n"+valid);Check(overflows==1 && complete==3,"bounded receiver recovers after overflow");
            using(HostSession realProtocol=new HostSession()) {
                FakeTransport fake=new FakeTransport();realProtocol.Connect(fake);
                fake.Inject(valid);Check(realProtocol.State.Black==2 && !realProtocol.Waiting,"confirmed initial state");
                string original=realProtocol.State.Cells;
                fake.Inject(State(0,2,InitialBoard(),2,0,2,2).Replace(",2,2,",",3,2,"));Check(realProtocol.State.Cells==original,"corrupt response does not change board");
                realProtocol.Move(2,3);Check(realProtocol.State.Revision==1 && realProtocol.Waiting,"no optimistic move");
                fake.Inject(Protocol.Frame("@ERROR,2,STALE"));Check(fake.Last.StartsWith("@GET,3,"),"STALE sends one GET, never retries MOVE");
                fake.Inject(State(3,2,InitialBoard(),1,0,2,2));Check(realProtocol.State.Revision==2 && !realProtocol.Waiting,"refresh after stale handles reentrant receiver");
                fake.Inject(State(0,1,InitialBoard(),1,0,2,2));Check(realProtocol.State.Revision==2,"older revision ignored");
                realProtocol.Disconnect();Check(realProtocol.State==null && !realProtocol.Connected,"disconnect clears pending state");
            }
            using(HostSession simulation=new HostSession()) {
                simulation.Connect(new SimulatedTransport());
                Check(simulation.State.Cells==InitialBoard() && simulation.State.Revision==1,"native C simulator initial board");
                simulation.Move(2,3);Check(simulation.State.Black==4 && simulation.State.White==1 && simulation.State.Revision==2,"native C legal flip");
                string before=simulation.State.Cells;simulation.Move(0,0);Check(simulation.State.Cells==before && simulation.State.Revision==2,"illegal move unchanged");
                int moves=0;
                while(simulation.State.Status==0 && moves<60) {
                    uint revision=simulation.State.Revision;bool advanced=false;
                    for(int i=0;i<64;i++) { simulation.Move(i/8,i%8);if(simulation.State.Revision!=revision) {advanced=true;break;} }
                    Check(advanced,"one legal move available before terminal state");moves++;
                }
                Check(simulation.State.Status==1 && simulation.State.Turn==0,"full offline game reaches course terminal rule");
                simulation.Disconnect();simulation.Connect(new SimulatedTransport());Check(simulation.State.Revision==1 && simulation.State.Black==2,"reconnect clears old revision");
            }
            Reject(delegate { new SerialSettings { DataBits=9 }.Validate(); },"invalid data bits");
            Reject(delegate { new SerialSettings { DataBits=8,StopBits=StopBits.OnePointFive }.Validate(); },"invalid 1.5 stop bits combination");
            if(args.Length!=0) {
                CheckEngineInputEncodings(args[0]);
                CheckEgaroucid(args[0]);
            }
            CheckMusic();
            CheckPanel();
            CheckChallengeDemo();
            CheckWhiteChallengePanel();
            CheckSerialPlayerSide();
            CheckKeyboardShortcuts();
            CheckSerialPanel();
            CheckStandbyPanel();
            CheckShadowCopy();
            CheckAdvanced();
            CheckLinkRecovery();
            CheckTeamPersistence();
            CheckClockPanel();
            CheckOutcomes();
            CheckLegacyTimeout();
            CheckEditedReplay();
            CheckAiHistory();
            CheckInterruptedSerialArchive();
            CheckArchive();
            Console.WriteLine("PASS "+checks+" checks: framing, modes, editor, timers, replay, ranking, reconnect, panel actions");
            return 0;
        } catch(Exception error) { Console.Error.WriteLine(error);return 1; }
    }
}
