using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Ports;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: InternalsVisibleTo("BasicTests")]

namespace Othello.Basic {
    public sealed class BoardView : Control {
        public BoardState Board;
        public int Row=2, Column=3;
        public event Action<int,int> Selected;
        public BoardView() {
            DoubleBuffered=true;
            BackColor=Color.FromArgb(17,55,47);
            MinimumSize=new Size(320,320);
            SetStyle(ControlStyles.Selectable,true);
            TabStop=true;
            AccessibleName="黑白棋棋盘";
        }
        RectangleF BoardBounds() {
            float side=Math.Max(0,Math.Min(ClientSize.Width,ClientSize.Height)-58);
            return new RectangleF((ClientSize.Width-side)/2,(ClientSize.Height-side)/2,side,side);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e); e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            RectangleF area=BoardBounds(); float cell=area.Width/8;
            if(cell<=6) return;
            using(Brush light=new SolidBrush(Color.FromArgb(46,117,95)))
            using(Brush dark=new SolidBrush(Color.FromArgb(36,101,83)))
            using(Pen grid=new Pen(Color.FromArgb(111,159,140)))
            using(Brush label=new SolidBrush(Color.FromArgb(214,234,226)))
            using(Brush black=new SolidBrush(Color.FromArgb(26,31,31)))
            using(Brush white=new SolidBrush(Color.FromArgb(246,249,246)))
            using(Pen blackRim=new Pen(Color.FromArgb(235,148,73),2))
            using(Pen whiteRim=new Pen(Color.FromArgb(108,225,228),2))
            using(Font font=new Font("Segoe UI",10,FontStyle.Bold))
            using(StringFormat centered=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center }) {
                for(int r=0;r<8;r++) {
                    for(int c=0;c<8;c++)
                        e.Graphics.FillRectangle((r+c)%2==0?light:dark,area.Left+c*cell,area.Top+r*cell,cell,cell);
                }
                for(int i=0;i<=8;i++) {
                    e.Graphics.DrawLine(grid,area.Left+i*cell,area.Top,area.Left+i*cell,area.Bottom);
                    e.Graphics.DrawLine(grid,area.Left,area.Top+i*cell,area.Right,area.Top+i*cell);
                }
                for(int i=0;i<8;i++) {
                    e.Graphics.DrawString(((char)('A'+i)).ToString(),font,label,
                        new PointF(area.Left+(i+.5f)*cell,area.Top-14),centered);
                    e.Graphics.DrawString((i+1).ToString(),font,label,
                        new PointF(area.Left-14,area.Top+(i+.5f)*cell),centered);
                }
                if(Board!=null) for(int i=0;i<64;i++) {
                    char piece=Board.Cells[i];
                    if(piece=='0') continue;
                    float x=area.Left+(i%8+.13f)*cell,y=area.Top+(i/8+.13f)*cell,diameter=cell*.74f;
                    e.Graphics.FillEllipse(piece=='1'?black:white,x,y,diameter,diameter);
                    e.Graphics.DrawEllipse(piece=='1'?blackRim:whiteRim,x,y,diameter,diameter);
                }
            }
            if(Row>=0 && Row<8 && Column>=0 && Column<8)
                using(Pen selected=new Pen(Color.FromArgb(245,192,74),3))
                    e.Graphics.DrawRectangle(selected,area.Left+Column*cell+3,area.Top+Row*cell+3,cell-6,cell-6);
            if(Focused) ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),
                Color.White,BackColor);
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e); RectangleF area=BoardBounds();
            if(!area.Contains(e.Location)) return;
            int row=(int)((e.Y-area.Top)/(area.Height/8)),col=(int)((e.X-area.Left)/(area.Width/8));
            if(row<0||row>7||col<0||col>7) return;
            Focus();
            SelectSquare(row,col);
        }
        protected override bool IsInputKey(Keys keyData) {
            switch(keyData) {
                case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right: case Keys.Enter:
                    return true;
                default: return base.IsInputKey(keyData);
            }
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            base.OnKeyDown(e);
            if(e.Handled || e.Modifiers!=Keys.None) return;
            int row=Row,col=Column;
            switch(e.KeyCode) {
                case Keys.Up: row=Math.Max(0,row-1);break;
                case Keys.Down: row=Math.Min(7,row+1);break;
                case Keys.Left: col=Math.Max(0,col-1);break;
                case Keys.Right: col=Math.Min(7,col+1);break;
                default: return;
            }
            SelectSquare(row,col);
            e.SuppressKeyPress=true;
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        void SelectSquare(int row,int col) {
            Row=row;Column=col;Invalidate();
            if(Selected!=null) Selected(row,col);
        }
    }
    public sealed class OthelloPanel : UserControl {
        sealed class ClockLabel : Label {
            public ClockLabel() {
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
                    ControlStyles.Opaque|ControlStyles.ResizeRedraw,true);
            }
            protected override void OnPaint(PaintEventArgs e) {
                e.Graphics.Clear(BackColor);
                var content=new Rectangle(Padding.Left,Padding.Top,
                    Math.Max(0,ClientSize.Width-Padding.Horizontal),Math.Max(0,ClientSize.Height-Padding.Vertical));
                TextRenderer.DrawText(e.Graphics,Text,Font,content,ForeColor,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
            }
        }
        const int EgaroucidModeIndex=3;
        static readonly string[] ModeTitles={"普通对弈","闯关模式","双钟计时","AI 对弈"};
        static readonly string[] ModeDetails={"本地双人，黑白轮流下棋","玩家执黑，累计得分通过四关",
            "每方独立计时，超时判负","玩家执黑，对弈 Egaroucid"};
        static readonly Color Ink=Color.FromArgb(26,52,46),Muted=Color.FromArgb(72,98,89);
        static readonly Color Canvas=Color.FromArgb(233,241,237),Tint=Color.FromArgb(240,247,243);
        static readonly Color Warm=Color.FromArgb(251,239,225),Cool=Color.FromArgb(227,246,244);
        readonly HostSession session=new HostSession();
        readonly GameArchive archive;
        readonly Func<SerialSettings,ITransport> serialFactory;
        readonly BoardView board=new BoardView();
        readonly ComboBox mode=new ComboBox(),ports=new ComboBox(),baud=new ComboBox(),bits=new ComboBox(),parity=new ComboBox(),stops=new ComboBox();
        readonly Button connect=new Button(),disconnect=new Button(),refresh=new Button(),move=new Button(),finish=new Button();
        readonly Button startGame=new Button(),pauseGame=new Button(),resumeGame=new Button(),endGame=new Button();
        readonly Button restartGame=new Button(),applyMode=new Button(),toggleEdit=new Button(),editCell=new Button();
        readonly Button navHome=new Button { Name="navHome" },navMatch=new Button { Name="navMatch" };
        readonly Button navReplay=new Button { Name="navReplay" },navSettings=new Button { Name="navSettings" };
        readonly Button[] modeEntries=new Button[4];
        readonly Button undo=new Button();
        readonly ComboBox gameMode=new ComboBox(),piece=new ComboBox();
        readonly NumericUpDown limit=new NumericUpDown { Minimum=1,Maximum=3600,Value=180 };
        readonly NumericUpDown row=new NumericUpDown(),col=new NumericUpDown();
        readonly Label status=new Label(),turn=new Label(),connection=new Label();
        readonly Label blackCount=new Label(),whiteCount=new Label(),logTitle=Label("通信日志");
        readonly Label scoring=new Label();
        readonly Label clock=new ClockLabel();
        readonly RowStyle clockRow=new RowStyle(SizeType.Absolute,0);
        readonly Label aiOutlook=new Label(),aiRates=new Label();
        readonly CheckBox liveOdds=new CheckBox { Name="liveOdds",Text="关闭实时胜率",Checked=true,Appearance=Appearance.Button,
            FlatStyle=FlatStyle.Flat,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Margin=new Padding(3,2,3,2) };
        readonly RowStyle scoreRow=new RowStyle(SizeType.Absolute,49);
        readonly RowStyle aiOutlookRow=new RowStyle(SizeType.Absolute,0),aiRatesRow=new RowStyle(SizeType.Absolute,0);
        readonly Label limitLabel=Label("时长 (s)");
        readonly TableLayoutPanel modeFields=Grid(3,19,0);
        readonly TextBox log=new TextBox();
        readonly TextBox projectMembers=new TextBox { Name="projectMembers",AccessibleName="项目成员",MaxLength=120 };
        readonly Label pageTitle=Label("普通对弈"),pageDetail=Label(""),engineFile=Label("");
        readonly NumericUpDown preferredLevel=new NumericUpDown { Name="preferredLevel",Minimum=0,Maximum=60,Value=5 };
        readonly NumericUpDown preferredSeconds=new NumericUpDown { Name="preferredSeconds",Minimum=1,Maximum=3600,Value=180 };
        readonly CheckBox preferredOdds=new CheckBox { Text="在 AI 对弈中显示实时胜率",Dock=DockStyle.Fill };
        Control menuPage,matchPage,settingsPage,settingsReturn,currentPage;
        readonly Panel archivePage=new Panel { Name="archivePage",Dock=DockStyle.Fill,Margin=Padding.Empty };
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        volatile bool stopped=true;
        bool connecting,active;
        int connectionAttempt;
        bool selectingAiLevel;
        bool selectingFromBoard,modeSelectionPending;
        int savedSeconds=180,savedLevel=5;
        EgaroucidEngine legacyEngine,requestedLegacyEngine;
        BoardState modeBeforeRequest,searchPosition,submittedPosition,failedAiPosition,analyzedPosition;
        string aiFailure;
        int? blackDiscDifference;
        CancellationTokenSource searchCancellation;
        Task<PositionAnalysis> search;
        Task<WinRates> oddsSearch;
        BoardState oddsPending,oddsPosition;
        WinRates odds;
        public bool Stopped { get { return stopped; } }
        public OthelloPanel() : this(new GameArchive(Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData),"Othello.Basic","Games"))) { }
        internal OthelloPanel(GameArchive archive,Func<SerialSettings,ITransport> serialFactory=null) {
            this.archive=archive;
            this.serialFactory=serialFactory??(settings=>new SerialTransport(settings));
            Size=new Size(1060,720);MinimumSize=new Size(1000,660);
            BackColor=Canvas;ForeColor=Ink;Font=new Font("Microsoft YaHei UI",10);
            Build();
            session.Dispatch=delegate(Action action) { if(!IsDisposed && IsHandleCreated) BeginInvoke(action); };
            session.Changed+=Render;
            timer.Interval=100;timer.Tick+=delegate { session.Tick(); TickEgaroucid(); TickLiveOdds(); };
            Render();
        }
        internal static Label Label(string text) {
            return new Label { Text=text,Dock=DockStyle.Fill,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft };
        }
        static void Combo(ComboBox box,string[] values,int selected) {
            box.DropDownStyle=ComboBoxStyle.DropDownList;
            box.Items.AddRange(values);
            box.SelectedIndex=selected;
        }
        internal static void StyleButton(Button button,bool primary=false) {
            button.FlatStyle=FlatStyle.Flat;
            button.UseVisualStyleBackColor=false;
            button.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(18,86,63):Color.FromArgb(222,237,229);
            Action applyColors=delegate {
                bool accent=primary&&button.Enabled;
                button.BackColor=accent?Color.FromArgb(23,108,78):button.Enabled?Tint:Color.FromArgb(239,242,240);
                button.ForeColor=accent?Color.White:button.Enabled?Ink:Muted;
                button.FlatAppearance.BorderColor=accent?button.BackColor:Color.FromArgb(193,209,202);
            };
            applyColors();
            button.EnabledChanged+=delegate { applyColors(); };
        }
        internal static void HighlightNavigation(Button button,bool selected) {
            bool accent=selected&&button.Enabled;
            button.BackColor=accent?Color.FromArgb(196,226,213):button.Enabled?Tint:Color.FromArgb(239,242,240);
            button.ForeColor=button.Enabled?Ink:Muted;
            button.FlatAppearance.BorderColor=accent?Color.FromArgb(51,119,93):Color.FromArgb(193,209,202);
            button.AccessibleDescription=selected?"当前页面":"";
        }
        internal static void Button(Button button,string text,EventHandler handler,bool primary=false) {
            button.Text=text;
            button.Dock=DockStyle.Fill;
            button.Margin=new Padding(3,2,3,2);
            StyleButton(button,primary);
            button.Click+=handler;
        }
        internal static TableLayoutPanel Grid(int columns,params int[] heights) {
            var grid=new TableLayoutPanel { Dock=DockStyle.Fill,Margin=Padding.Empty,
                ColumnCount=columns,RowCount=heights.Length };
            for(int c=0;c<columns;c++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/columns));
            foreach(int height in heights)
                grid.RowStyles.Add(height>0?new RowStyle(SizeType.Absolute,height):new RowStyle(SizeType.Percent,100));
            return grid;
        }
        static void AddField(TableLayoutPanel grid,int column,string caption,Control input) {
            AddField(grid,column,Label(caption),input);
        }
        static void AddField(TableLayoutPanel grid,int column,Label label,Control input) {
            label.Margin=new Padding(4,0,4,0);
            grid.Controls.Add(label,column,0);
            input.Dock=DockStyle.Fill;
            input.Margin=new Padding(4,1,4,1);
            grid.Controls.Add(input,column,1);
        }
        void Build() {
            var layout=Grid(1,68,76,45,0);
            layout.Padding=new Padding(12);
            Controls.Add(layout);

            var title=Grid(2,0);
            title.BackColor=Color.FromArgb(17,55,47);
            title.Padding=new Padding(17,0,17,0);
            title.Margin=new Padding(0,0,0,8);
            title.ColumnStyles[0].Width=63;title.ColumnStyles[1].Width=37;
            title.Controls.Add(new Label { Text="智能黑白棋对弈系统",Dock=DockStyle.Fill,
                TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font.FontFamily,17,FontStyle.Bold),
                ForeColor=Color.White },0,0);
            var headerDetails=Grid(1,24,0);
            headerDetails.Padding=new Padding(8,3,0,4);
            connection.Dock=DockStyle.Fill;
            connection.Font=new Font(Font,FontStyle.Bold);
            connection.TextAlign=ContentAlignment.MiddleRight;
            connection.Margin=Padding.Empty;
            headerDetails.Controls.Add(connection,0,0);
            var members=Grid(2,0);
            members.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,80);
            var membersLabel=Label("项目成员");
            membersLabel.ForeColor=Color.FromArgb(214,234,226);
            membersLabel.Margin=new Padding(0,0,4,0);
            projectMembers.Dock=DockStyle.Fill;
            projectMembers.Margin=new Padding(0,3,0,0);
            projectMembers.BorderStyle=BorderStyle.FixedSingle;
            projectMembers.BackColor=Tint;
            projectMembers.ForeColor=Ink;
            members.Controls.Add(membersLabel,0,0);members.Controls.Add(projectMembers,1,0);
            headerDetails.Controls.Add(members,0,1);
            title.Controls.Add(headerDetails,1,0);
            layout.Controls.Add(title,0,0);

            layout.Controls.Add(BuildConnectionControls(),0,1);
            layout.Controls.Add(BuildNavigation(),0,2);
            var workspace=new Panel { Dock=DockStyle.Fill,Margin=Padding.Empty };
            layout.Controls.Add(workspace,0,3);
            menuPage=BuildMenu();
            matchPage=BuildMatchPage();
            settingsPage=BuildSettingsPage();
            workspace.Controls.Add(menuPage);
            workspace.Controls.Add(matchPage);
            workspace.Controls.Add(settingsPage);
            workspace.Controls.Add(archivePage);
            ShowPage(menuPage);
        }
        Control BuildNavigation() {
            var navigation=Grid(4,0);
            navigation.Margin=new Padding(0,0,0,6);
            Button(navHome,"主菜单",delegate { ShowPage(menuPage); });
            Button(navMatch,"当前对局",delegate {
                if(currentPage==matchPage) return;
                modeSelectionPending=false;
                ShowPage(matchPage);
                Render();
            });
            Button(navReplay,"回放与排行",delegate { Safe(OpenArchive); });
            Button(navSettings,"设置",delegate { Safe(OpenSettings); });
            navigation.Controls.AddRange(new Control[]{navHome,navMatch,navReplay,navSettings});
            return navigation;
        }
        Control BuildMatchPage() {
            var page=Grid(1,48,0);
            page.Name="matchPage";
            page.Controls.Add(BuildGameControls(),0,0);
            var body=Grid(2,0);
            body.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,338);
            var boardArea=Grid(1,37,0,24);
            boardArea.Margin=new Padding(0,0,10,0);
            boardArea.BackColor=board.BackColor;
            board.Dock=DockStyle.Fill;board.Margin=Padding.Empty;
            var caption=Grid(2,0);
            caption.Padding=new Padding(13,3,13,0);
            caption.ColumnStyles[0].Width=40;caption.ColumnStyles[1].Width=60;
            pageTitle.Name="pageTitle";
            pageTitle.Font=new Font(Font.FontFamily,14,FontStyle.Bold);
            pageTitle.ForeColor=Color.White;
            pageDetail.ForeColor=Color.FromArgb(214,234,226);
            pageDetail.AutoEllipsis=true;
            pageDetail.TextAlign=ContentAlignment.MiddleRight;
            caption.Controls.Add(pageTitle,0,0);caption.Controls.Add(pageDetail,1,0);
            boardArea.Controls.Add(caption,0,0);
            boardArea.Controls.Add(board,0,1);
            boardArea.Controls.Add(new Label {
                Dock=DockStyle.Fill,Margin=Padding.Empty,TextAlign=ContentAlignment.MiddleCenter,
                ForeColor=Color.FromArgb(214,234,226),Text="棋盘快捷键  ·  方向键选格    Enter 确认    Ctrl+Z 悔棋"
            },0,2);
            body.Controls.Add(boardArea,0,0);
            body.Controls.Add(BuildSidebar(),1,0);
            page.Controls.Add(body,0,1);
            return page;
        }
        Control BuildMenu() {
            var page=Grid(1,54,0);
            page.Name="menuPage";
            page.Padding=new Padding(12,0,12,8);
            var heading=Label("选择对弈模式");
            heading.Font=new Font(Font.FontFamily,20,FontStyle.Bold);
            heading.ForeColor=Ink;
            page.Controls.Add(heading,0,0);
            var modes=Grid(2,0,0);
            for(int i=0;i<modeEntries.Length;i++) {
                int choice=i;
                var card=Grid(1,0,48);
                card.Margin=new Padding(0,0,10,10);
                card.Padding=new Padding(10);
                card.BackColor=Color.White;
                var entry=new Button { Name="enterMode"+i,Font=new Font(Font.FontFamily,16,FontStyle.Bold) };
                modeEntries[i]=entry;
                Button(entry,ModeTitles[i],delegate { EnterMode(choice); });
                var description=Label(ModeDetails[i]);
                description.Padding=new Padding(6,0,0,0);
                description.Cursor=Cursors.Hand;
                description.Click+=delegate { if(entry.Enabled) EnterMode(choice); };
                card.Controls.Add(entry,0,0);
                card.Controls.Add(description,0,1);
                modes.Controls.Add(card,i%2,i/2);
            }
            page.Controls.Add(modes,0,1);
            return page;
        }
        Control BuildSettingsPage() {
            var page=Grid(1,60,0,52);
            page.Name="settingsPage";
            page.Padding=new Padding(12,0,12,8);
            var heading=Label("设置");
            heading.Font=new Font(Font.FontFamily,20,FontStyle.Bold);
            heading.ForeColor=Ink;
            page.Controls.Add(heading,0,0);
            var settings=Grid(2,0);
            settings.ColumnStyles[0].Width=60;settings.ColumnStyles[1].Width=40;
            var ai=Grid(1,42,30,34,46,34,30,44,0);
            ai.BackColor=Color.White;
            ai.Margin=new Padding(0,0,10,8);
            ai.Padding=new Padding(15,8,15,8);
            var aiHeading=Label("AI 对弈");
            aiHeading.Font=new Font(Font.FontFamily,14,FontStyle.Bold);
            var pickEngine=new Button();
            Button(pickEngine,"选择 Egaroucid 程序",delegate { Safe(SelectEgaroucid); });
            engineFile.AutoEllipsis=true;
            ai.Controls.Add(aiHeading,0,0);
            ai.Controls.Add(Label("本机棋力引擎"),0,1);
            ai.Controls.Add(engineFile,0,2);
            ai.Controls.Add(pickEngine,0,3);
            ai.Controls.Add(Label("默认 AI 等级"),0,4);
            preferredLevel.Dock=DockStyle.Fill;
            ai.Controls.Add(preferredLevel,0,5);
            ai.Controls.Add(preferredOdds,0,6);
            settings.Controls.Add(ai,0,0);
            var clocks=Grid(1,42,36,32,0);
            clocks.BackColor=Color.White;
            clocks.Margin=new Padding(0,0,0,8);
            clocks.Padding=new Padding(15,8,15,8);
            var timeHeading=Label("双钟计时");
            timeHeading.Font=new Font(Font.FontFamily,14,FontStyle.Bold);
            clocks.Controls.Add(timeHeading,0,0);
            clocks.Controls.Add(Label("新局每方默认时长（秒）"),0,1);
            preferredSeconds.Dock=DockStyle.Fill;
            clocks.Controls.Add(preferredSeconds,0,2);
            settings.Controls.Add(clocks,1,0);
            page.Controls.Add(settings,0,1);
            var actions=Grid(4,0);
            var apply=new Button();
            Button(apply,"应用设置",delegate { Safe(ApplySettings); },true);
            actions.Controls.Add(apply,3,0);
            page.Controls.Add(actions,0,2);
            return page;
        }
        void ShowPage(Control page) {
            currentPage=page;
            menuPage.Visible=page==menuPage;
            matchPage.Visible=page==matchPage;
            settingsPage.Visible=page==settingsPage;
            archivePage.Visible=page==archivePage;
            page.BringToFront();
            UpdateNavigation();
        }
        void UpdateNavigation() {
            navMatch.Enabled=navReplay.Enabled=navSettings.Enabled=active;
            HighlightNavigation(navHome,currentPage==menuPage);
            HighlightNavigation(navMatch,currentPage==matchPage);
            HighlightNavigation(navReplay,currentPage==archivePage);
            HighlightNavigation(navSettings,currentPage==settingsPage);
        }
        void EnterMode(int choice) {
            modeSelectionPending=true;
            gameMode.SelectedIndex=choice;
            ShowPage(matchPage);
            if(!session.Connected && !connecting && mode.SelectedIndex==0) OnConnect(this,EventArgs.Empty);
            else Render();
        }
        void OpenArchive() {
            if(currentPage==archivePage) return;
            var view=new ArchiveView(archive,ReadEgaroucidPath) { Dock=DockStyle.Fill };
            if(archivePage.Controls.Count>0) archivePage.Controls[0].Dispose();
            archivePage.Controls.Add(view);
            ShowPage(archivePage);
        }
        void OpenSettings() {
            if(currentPage==settingsPage) return;
            preferredLevel.Value=selectingAiLevel?limit.Value:savedLevel;
            preferredSeconds.Value=selectingAiLevel?savedSeconds:limit.Value;
            preferredOdds.Checked=liveOdds.Checked;
            RefreshEngineName();
            settingsReturn=currentPage;
            ShowPage(settingsPage);
        }
        void RefreshEngineName() {
            string path=ReadEgaroucidPath();
            engineFile.Text=File.Exists(path)?Path.GetFileName(path):"尚未选择 Egaroucid 程序";
        }
        void ApplySettings() {
            savedLevel=(int)preferredLevel.Value;
            savedSeconds=(int)preferredSeconds.Value;
            limit.Value=selectingAiLevel?savedLevel:savedSeconds;
            liveOdds.Checked=preferredOdds.Checked;
            if(legacyEngine!=null) legacyEngine=new EgaroucidEngine(ReadEgaroucidPath(),savedLevel);
            CancelSearch();
            analyzedPosition=failedAiPosition=null;
            ShowPage(settingsReturn);
            Render();
        }
        Control BuildConnectionControls() {
            var serial=Grid(2,0);
            serial.BackColor=Color.White;
            serial.Padding=new Padding(9,9,9,8);
            serial.Margin=new Padding(0,0,0,8);
            serial.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,306);
            var fields=Grid(6,20,0);
            fields.ColumnStyles[0].Width=22;fields.ColumnStyles[1].Width=18;fields.ColumnStyles[2].Width=21;
            fields.ColumnStyles[3].Width=12;fields.ColumnStyles[4].Width=15;fields.ColumnStyles[5].Width=12;
            Combo(mode,new[]{"离线模拟","真实串口"},0);
            mode.SelectedIndexChanged+=delegate { if(mode.SelectedIndex==1) Safe(RefreshPorts); else Render(); };
            Combo(baud,new[]{"9600","19200","38400","57600","115200","230400"},4);
            Combo(bits,new[]{"5","6","7","8"},3);Combo(parity,new[]{"None","Odd","Even","Mark","Space"},0);
            Combo(stops,new[]{"1","1.5","2"},0);
            ports.DropDownStyle=ComboBoxStyle.DropDown;ports.DropDown+=delegate { Safe(RefreshPorts); };
            AddField(fields,0,"连接方式",mode);AddField(fields,1,"COM 端口",ports);AddField(fields,2,"波特率 (Bd)",baud);
            AddField(fields,3,"数据位",bits);AddField(fields,4,"校验",parity);AddField(fields,5,"停止位",stops);
            serial.Controls.Add(fields,0,0);
            var actions=Grid(3,0);
            Button(connect,"连接",OnConnect,true);
            Button(disconnect,"断开",delegate { Disconnect(); });
            Button(refresh,"刷新棋盘",delegate { Safe(delegate {
                failedAiPosition=submittedPosition=null;
                analyzedPosition=null;
                session.Refresh();
            }); });
            actions.Controls.Add(connect,0,0);actions.Controls.Add(disconnect,1,0);actions.Controls.Add(refresh,2,0);
            serial.Controls.Add(actions,1,0);
            return serial;
        }
        Control BuildSidebar() {
            var sidebar=Grid(1,26,32,49,46,31,49,39,19,0,44);
            sidebar.RowStyles[2]=scoreRow;
            sidebar.Padding=new Padding(12,5,12,4);
            sidebar.BackColor=Color.White;
            turn.Dock=DockStyle.Fill;
            turn.TextAlign=ContentAlignment.MiddleLeft;
            turn.Font=new Font(Font.FontFamily,12,FontStyle.Bold);
            sidebar.Controls.Add(turn,0,0);
            var pieces=Grid(2,0);
            blackCount.BackColor=Warm;whiteCount.BackColor=Cool;
            blackCount.Dock=whiteCount.Dock=DockStyle.Fill;
            blackCount.TextAlign=whiteCount.TextAlign=ContentAlignment.MiddleCenter;
            blackCount.Font=whiteCount.Font=new Font(Font,FontStyle.Bold);
            pieces.Controls.Add(blackCount,0,0);pieces.Controls.Add(whiteCount,1,0);
            sidebar.Controls.Add(pieces,0,1);
            scoring.Dock=DockStyle.Fill;
            scoring.Margin=Padding.Empty;
            scoring.BackColor=Tint;scoring.Padding=new Padding(7,2,6,2);
            scoring.TextAlign=ContentAlignment.MiddleLeft;
            clock.Dock=DockStyle.Fill;clock.BackColor=Tint;clock.ForeColor=Ink;
            clock.Padding=new Padding(7,0,6,0);clock.TextAlign=ContentAlignment.MiddleLeft;
            aiOutlook.Dock=aiRates.Dock=DockStyle.Fill;
            aiOutlook.Padding=aiRates.Padding=new Padding(7,0,6,0);
            aiOutlook.Margin=aiRates.Margin=Padding.Empty;
            aiOutlook.TextAlign=aiRates.TextAlign=ContentAlignment.MiddleLeft;
            aiOutlook.BackColor=Tint;aiRates.BackColor=Cool;
            aiOutlook.AutoEllipsis=aiRates.AutoEllipsis=true;
            aiOutlook.Visible=aiRates.Visible=false;
            var scores=Grid(1,0,0,0,0);
            scores.BackColor=Tint;scores.RowStyles[0]=clockRow;
            scores.RowStyles[2]=aiOutlookRow;scores.RowStyles[3]=aiRatesRow;
            scores.Controls.Add(clock,0,0);scores.Controls.Add(scoring,0,1);
            scores.Controls.Add(aiOutlook,0,2);scores.Controls.Add(aiRates,0,3);
            sidebar.Controls.Add(scores,0,2);
            var settings=modeFields;
            settings.ColumnStyles[0].Width=50;
            settings.ColumnStyles[1].Width=21;
            settings.ColumnStyles[2].Width=29;
            Combo(gameMode,new[]{"普通","闯关","计时",GameArchive.ModeName(GameMode.ExternalAi)},0);
            gameMode.SelectedIndexChanged+=delegate {
                if(!selectingFromBoard) modeSelectionPending=true;
                UpdateModeInput();
                if(!selectingFromBoard) Render();
            };
            AddField(settings,0,"新局模式",gameMode);
            AddField(settings,1,limitLabel,limit);
            Button(applyMode,"设定模式",delegate { Safe(ApplyMode); });
            settings.Controls.Add(applyMode,2,0);
            settings.SetRowSpan(applyMode,2);
            UpdateModeInput();
            sidebar.Controls.Add(settings,0,3);
            status.Dock=DockStyle.Fill;
            status.Padding=new Padding(7,1,5,1);status.AutoEllipsis=true;
            status.TextAlign=ContentAlignment.MiddleLeft;
            sidebar.Controls.Add(status,0,4);

            var coordinates=Grid(4,19,0);
            coordinates.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,50);
            coordinates.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,50);
            coordinates.ColumnStyles[3]=new ColumnStyle(SizeType.Absolute,74);
            row.Minimum=col.Minimum=1;row.Maximum=col.Maximum=8;row.Value=3;col.Value=4;
            AddField(coordinates,0,"行",row);AddField(coordinates,1,"列",col);
            row.ValueChanged+=delegate { board.Row=(int)row.Value-1;board.Invalidate(); };col.ValueChanged+=delegate { board.Column=(int)col.Value-1;board.Invalidate(); };
            board.Selected+=delegate(int r,int c) { row.Value=r+1;col.Value=c+1; };
            Button(move,"确认落子",delegate { Safe(delegate { session.Move((int)row.Value-1,(int)col.Value-1); }); },true);
            Button(undo,"悔棋",delegate { Command(GameControl.Undo); });
            coordinates.Controls.Add(move,2,0);coordinates.SetRowSpan(move,2);
            coordinates.Controls.Add(undo,3,0);coordinates.SetRowSpan(undo,2);
            sidebar.Controls.Add(coordinates,0,5);

            var editTools=Grid(3,0);
            editTools.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,100);
            editTools.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,74);
            Button(toggleEdit,"开启编辑",delegate { Command(GameControl.Edit); });
            Combo(piece,new[]{"空格","黑棋","白棋"},1);
            piece.Dock=DockStyle.Fill;piece.Margin=new Padding(4,7,4,0);
            Button(editCell,"编辑选中格",delegate { Safe(delegate { session.Edit((int)row.Value-1,(int)col.Value-1,piece.SelectedIndex); }); });
            editTools.Controls.Add(toggleEdit,0,0);editTools.Controls.Add(piece,1,0);
            editTools.Controls.Add(editCell,2,0);sidebar.Controls.Add(editTools,0,6);
            board.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyData==Keys.Enter) (editCell.Enabled?editCell:move).PerformClick();
                else if(e.KeyData==(Keys.Control|Keys.Z)) undo.PerformClick();
                else return;
                e.SuppressKeyPress=true;
            };
            log.Multiline=true;log.ReadOnly=true;log.ScrollBars=ScrollBars.Vertical;log.Dock=DockStyle.Fill;
            log.Font=new Font("Consolas",9);log.BackColor=Tint;log.BorderStyle=BorderStyle.FixedSingle;
            sidebar.Controls.Add(logTitle,0,7);sidebar.Controls.Add(log,0,8);
            Button(finish,"结束上位机",delegate { Shutdown(); });sidebar.Controls.Add(finish,0,9);
            return sidebar;
        }
        Control BuildGameControls() {
            var actions=Grid(6,0);
            actions.BackColor=Color.White;
            actions.Margin=new Padding(0,0,0,6);
            actions.Padding=new Padding(3,0,3,0);
            Button(startGame,"开始",delegate { Command(GameControl.Start); });
            Button(pauseGame,"暂停",delegate { Command(GameControl.Pause); });
            Button(resumeGame,"继续",delegate { Command(GameControl.Resume); });
            Button(endGame,"结束对局",delegate { Command(GameControl.End); });
            Button(restartGame,"重开本局",delegate { Command(GameControl.Restart); });
            liveOdds.FlatAppearance.BorderColor=Color.FromArgb(193,209,202);
            liveOdds.FlatAppearance.CheckedBackColor=Color.FromArgb(196,226,213);
            liveOdds.BackColor=Tint;
            liveOdds.CheckedChanged+=delegate {
                liveOdds.Text=liveOdds.Checked?"关闭实时胜率":"开启实时胜率";
                Render(); TickLiveOdds();
            };
            actions.Controls.AddRange(new Control[]{startGame,pauseGame,resumeGame,restartGame,endGame,liveOdds});
            return actions;
        }
        void UpdateModeInput() {
            bool useLevel=gameMode.SelectedIndex==EgaroucidModeIndex;
            bool showLimit=useLevel||gameMode.SelectedIndex==2;
            limit.Visible=limitLabel.Visible=showLimit;
            modeFields.ColumnStyles[0].Width=showLimit?50:71;
            modeFields.ColumnStyles[1].Width=showLimit?21:0;
            limitLabel.Text=useLevel?"AI 等级":gameMode.SelectedIndex==2?"每方 (s)":"时长 (s)";
            if(useLevel==selectingAiLevel) return;
            selectingAiLevel=useLevel;
            if(useLevel) {
                savedSeconds=(int)limit.Value;
                limit.Minimum=0;limit.Maximum=60;limit.Value=savedLevel;
            } else {
                savedLevel=(int)limit.Value;
                limit.Maximum=3600;limit.Minimum=1;limit.Value=savedSeconds;
            }
        }
        static string ReadEgaroucidPath() {
            return File.Exists(EgaroucidEngine.ConfigPath)?File.ReadAllText(EgaroucidEngine.ConfigPath).Trim():"";
        }
        void SelectEgaroucid() {
            using(var picker=new OpenFileDialog { Title="选择 Egaroucid 控制台程序",Filter="控制台程序 (*.exe)|*.exe",
                CheckFileExists=true,FileName=ReadEgaroucidPath() }) {
                if(picker.ShowDialog(this)!=DialogResult.OK) return;
                File.WriteAllText(EgaroucidEngine.ConfigPath,picker.FileName);
                if(legacyEngine!=null) legacyEngine=new EgaroucidEngine(picker.FileName,savedLevel);
                CancelSearch();
                failedAiPosition=analyzedPosition=null;
                RefreshEngineName();
                session.Report("已选择 "+Path.GetFileName(picker.FileName));
            }
        }
        void ApplyMode() {
            if(gameMode.SelectedIndex!=EgaroucidModeIndex) {
                StopEgaroucid();
                session.Control(GameControl.Mode,(GameMode)gameMode.SelectedIndex,(int)limit.Value);
                return;
            }
            var engine=new EgaroucidEngine(ReadEgaroucidPath(),(int)limit.Value);
            var before=session.State;
            StopEgaroucid();
            if(session.SupportsExternalAi) {
                session.Control(GameControl.Mode,GameMode.ExternalAi,savedSeconds);
            } else {
                session.Control(GameControl.Mode,GameMode.Casual,savedSeconds);
                requestedLegacyEngine=engine;
                modeBeforeRequest=before;
            }
        }
        static bool Casual(BoardState state) {
            return state!=null && state.Match!=null && state.Match.Mode==GameMode.Casual;
        }
        bool InEgaroucidMode(BoardState state) {
            return state!=null && !state.Standby && state.Match!=null &&
                (state.Match.Mode==GameMode.ExternalAi || (legacyEngine!=null && Casual(state)));
        }
        bool EgaroucidTurn(BoardState state) {
            return session.Synchronized && (state.ExternalAiTurn || (legacyEngine!=null && Casual(state) &&
                state.Match.Phase==GamePhase.Running && state.Status==0 && state.Turn==2));
        }
        static bool SamePosition(BoardState first,BoardState next) {
            return first!=null && next!=null && next.Match!=null && first.Match.Mode==next.Match.Mode &&
                first.Match.Round==next.Match.Round &&
                first.Revision==next.Revision && first.Cells==next.Cells && first.Turn==next.Turn;
        }
        void CancelSearch() {
            if(search==null) return;
            var cancellation=searchCancellation;
            cancellation.Cancel();
            search.ContinueWith(finished => {
                if(finished.IsFaulted) finished.Exception.Handle(error => true);
                cancellation.Dispose();
            },TaskScheduler.Default);
            search=null;searchPosition=null;searchCancellation=null;
        }
        void StopEgaroucid() {
            CancelSearch();
            legacyEngine=requestedLegacyEngine=null;
            submittedPosition=modeBeforeRequest=failedAiPosition=analyzedPosition=null;
            aiFailure=null;
        }
        void EgaroucidFailed(BoardState state,string reason) {
            submittedPosition=null;
            failedAiPosition=state;
            aiFailure="EN 未落子。"+reason+" 可刷新棋盘重试。";
            session.Report(aiFailure);
        }
        void TickEgaroucid() {
            var state=session.State;
            if(requestedLegacyEngine!=null && !session.Waiting) {
                if(session.Synchronized && Casual(state) && state.Match.Phase==GamePhase.Running && state.Match.Round!=modeBeforeRequest.Match.Round)
                    legacyEngine=requestedLegacyEngine;
                requestedLegacyEngine=null;modeBeforeRequest=null;
                Render();
            }
            if(!session.Synchronized) { CancelSearch(); return; }
            if(!Casual(state)) legacyEngine=null;
            bool whiteTurn=EgaroucidTurn(state);
            bool canAnalyze=InEgaroucidMode(state) && state.Status==0 && state.Match.Phase==GamePhase.Running;
            if(search!=null && (!canAnalyze || !SamePosition(searchPosition,state))) CancelSearch();
            if(submittedPosition!=null) {
                if(session.Waiting) return;
                bool unconfirmed=whiteTurn && SamePosition(submittedPosition,state);
                submittedPosition=null;
                if(unconfirmed) {
                    EgaroucidFailed(state,"棋局未确认 AI 落子。");
                    return;
                }
            }
            if(!canAnalyze || session.Waiting || (whiteTurn?SamePosition(failedAiPosition,state):SamePosition(analyzedPosition,state))) return;
            if(search==null) {
                try {
                    var engine=state.Match.Mode==GameMode.ExternalAi?
                        new EgaroucidEngine(ReadEgaroucidPath(),selectingAiLevel?(int)limit.Value:savedLevel):legacyEngine;
                    searchPosition=state;
                    searchCancellation=new CancellationTokenSource();
                    var cancellation=searchCancellation.Token;
                    search=Task.Factory.StartNew(()=>engine.Analyze(state,cancellation),cancellation,
                        TaskCreationOptions.None,TaskScheduler.Default);
                    Render();
                } catch(Exception error) {
                    AnalysisFailed(state,whiteTurn,error.Message);
                }
                return;
            }
            if(!search.IsCompleted) return;
            var completed=search;
            searchCancellation.Dispose();
            search=null;searchPosition=null;searchCancellation=null;
            try {
                var result=completed.GetAwaiter().GetResult();
                analyzedPosition=state;
                blackDiscDifference=result.BlackDiscDifference;
                if(whiteTurn) {
                    if(result.UsedFallback) session.Report("EN 原等级搜索超时，本手改用限时搜索。");
                    submittedPosition=state;
                    if(state.ExternalAiTurn) session.EngineMove(result.Cell/8,result.Cell%8);
                    else session.Move(result.Cell/8,result.Cell%8);
                } else Render();
            } catch(Exception error) {
                AnalysisFailed(state,whiteTurn,error.Message);
            }
        }
        void AnalysisFailed(BoardState state,bool whiteTurn,string reason) {
            if(whiteTurn) EgaroucidFailed(state,reason);
            else {
                analyzedPosition=state;
                blackDiscDifference=null;
                Render();
            }
        }
        void Command(GameControl command) {
            Safe(delegate { session.Control(command); });
        }
        public void Start() {
            stopped=false;
            if(InvokeRequired) { BeginInvoke(new Action(Start)); return; }
            active=true;timer.Start();Render();
        }
        public void Shutdown() {
            stopped=true;
            if(InvokeRequired) { if(IsHandleCreated) BeginInvoke(new Action(Shutdown));return; }
            active=false;connectionAttempt++;connecting=false;timer.Stop();StopEgaroucid();session.Disconnect();ShowPage(menuPage);Render();
        }
        void Disconnect() { connectionAttempt++;connecting=false;StopEgaroucid();Safe(session.Disconnect); }
        void RefreshPorts() {
            string current=ports.Text;
            string[] available=SerialPort.GetPortNames();
            Array.Sort(available,StringComparer.OrdinalIgnoreCase);
            ports.Items.Clear();
            ports.Items.AddRange(available);
            ports.Text=current.Length==0&&available.Length==1?available[0]:current;
        }
        void OnConnect(object sender,EventArgs args) {
            if(connecting || !active) return;
            if(menuPage.Visible) ShowPage(matchPage);
            try {
                ITransport device;
                if(mode.SelectedIndex==0) device=new SimulatedTransport();
                else {
                    SerialSettings settings=new SerialSettings { Port=ports.Text.Trim(),Baud=int.Parse(baud.Text),DataBits=int.Parse(bits.Text),Parity=(Parity)Enum.Parse(typeof(Parity),parity.Text),StopBits=stops.Text=="1"?StopBits.One:stops.Text=="2"?StopBits.Two:StopBits.OnePointFive };
                    settings.Validate();device=serialFactory(settings);
                }
                int attempt=++connectionAttempt;connecting=true;Render();
                ThreadPool.QueueUserWorkItem(delegate {
                    Exception failure=null;
                    try { device.Open(); } catch(Exception ex) { failure=ex; }
                    if(IsDisposed || !IsHandleCreated) { device.Dispose();return; }
                    try { BeginInvoke(new Action(delegate {
                        if(attempt!=connectionAttempt || stopped) { device.Dispose();return; }
                        connecting=false;
                        if(failure!=null) { device.Dispose();session.Report("连接失败："+failure.Message); }
                        else Safe(delegate { session.AttachOpened(device); });
                        Render();
                    })); } catch(InvalidOperationException) { device.Dispose(); }
                });
            } catch(Exception ex) { connecting=false;session.Report(ex.Message);Render(); }
        }
        void Safe(Action action) { try { action(); } catch(Exception ex) { session.Report(ex.Message); } Render(); }
        void TickLiveOdds() {
            if(oddsSearch!=null && oddsSearch.IsCompleted) {
                oddsPosition=oddsPending;
                var completed=oddsSearch;
                oddsSearch=null;oddsPending=null;
                odds=completed.Status==TaskStatus.RanToCompletion?completed.Result:null;
                if(completed.IsFaulted) completed.Exception.Handle(error=>true);
                if(liveOdds.Checked && InEgaroucidMode(session.State)) Render();
            }
            var state=session.State;
            if(oddsSearch!=null || !active || !liveOdds.Checked || !session.Synchronized ||
                !InEgaroucidMode(state) || state.Status!=0 || SamePosition(oddsPosition,state)) return;
            oddsPending=state;
            oddsSearch=Task.Run(delegate {
                // The worker may finish after a mode change or panel close.
                try { return SimulatedTransport.Estimate(state); }
                catch(InvalidOperationException) { return null; }
                catch(EntryPointNotFoundException) { return null; }
            });
        }
        string LiveOddsText(BoardState state) {
            if(!session.Synchronized) return "实时胜率 · 等待棋盘同步";
            if(state.Status==1) return "终局 · "+GameArchive.Outcome(state);
            if(!SamePosition(oddsPosition,state)) return "实时胜率 · 计算中…";
            if(odds==null) return "实时胜率 · 暂不可用";
            return "实时胜率 · "+odds.Total+" 局模拟"+Environment.NewLine+
                "玩家（黑） "+odds.Percent(odds.Black)+"   AI（白） "+odds.Percent(odds.White)+"   平局 "+odds.Percent(odds.Draw);
        }
        void RenderAiSummary(BoardState state,bool aiMode) {
            int height=aiMode?77:49;
            if(scoreRow.Height!=height) {
                scoreRow.Height=height;
                aiOutlookRow.Height=aiMode?21:0;
                aiRatesRow.Height=aiMode?36:0;
                aiOutlook.Visible=aiRates.Visible=aiMode;
            }
            if(!aiMode) return;
            aiRates.Text=liveOdds.Checked?LiveOddsText(state):"实时胜率已关闭";
            string outlook;
            if(!session.Synchronized) outlook="局势 · 等待棋盘同步";
            else if(state.Status==1) {
                int difference=state.Black-state.White;
                outlook=state.Match.Result==GameResult.Exit?"终局 · 未完成":
                    difference==0?"终局 · 平局":
                    "终局 · "+(difference>0?"黑棋多 ":"白棋多 ")+Math.Abs(difference)+" 子";
            } else if(SamePosition(analyzedPosition,state)&&blackDiscDifference.HasValue) {
                int difference=blackDiscDifference.Value;
                outlook=difference==0?"局势估计 · 均势":"局势估计 · "+(difference>0?"黑方领先 ":"白方领先 ")+Math.Abs(difference)+" 子";
            } else if(state.Match.Phase!=GamePhase.Running) outlook="局势估计 · 等待继续对局";
            else if(SamePosition(analyzedPosition,state)||SamePosition(failedAiPosition,state)) outlook="局势估计 · 暂不可用";
            else outlook="局势估计 · 分析中…";
            aiOutlook.Text=outlook;
        }
        static string ClockText(uint milliseconds) {
            uint seconds=(milliseconds+999u)/1000u;
            return (seconds/60).ToString("D2")+":"+(seconds%60).ToString("D2");
        }
        void Render() {
            if(IsDisposed) return;
            if(InvokeRequired) { if(IsHandleCreated) BeginInvoke(new Action(Render));return; }
            bool connected=session.Connected,synced=session.Synchronized;
            bool realSerial=mode.SelectedIndex==1;
            BoardState state=session.State;
            MatchState match=state==null?null:state.Match;
            bool legacyTimed=match!=null && match.LegacyTimedMode;
            bool aiMode=InEgaroucidMode(state);
            if(synced && match!=null && !state.Standby) {
                int actualMode=aiMode?EgaroucidModeIndex:Math.Min(EgaroucidModeIndex,(int)match.Mode);
                if(!modeSelectionPending && gameMode.SelectedIndex!=actualMode) {
                    selectingFromBoard=true;
                    try { gameMode.SelectedIndex=actualMode; }
                    finally { selectingFromBoard=false; }
                }
                if(gameMode.SelectedIndex==actualMode) modeSelectionPending=false;
            }
            int pageMode=Math.Max(0,gameMode.SelectedIndex);
            string title=ModeTitles[pageMode];
            string detail=!connected?"连接后可开局":state!=null&&state.Standby?"按实体 S4 开局":
                modeSelectionPending?"点击右侧「设定模式」开新局":ModeDetails[pageMode];
            if(pageTitle.Text!=title) pageTitle.Text=title;
            if(pageDetail.Text!=detail) pageDetail.Text=detail;
            if(state==null) archive.ResetConnection();
            string archiveError=null;
            try { archive.Observe(state,mode.SelectedIndex==0,aiMode&&Casual(state)); }
            catch(IOException error) { archiveError=error.Message; }
            catch(UnauthorizedAccessException error) { archiveError=error.Message; }
            mode.Enabled=!connected&&!connecting&&active;
            ports.Enabled=baud.Enabled=bits.Enabled=parity.Enabled=stops.Enabled=mode.Enabled&&realSerial;
            connect.Enabled=active&&!connected&&!connecting;disconnect.Enabled=active&&(connected||connecting);refresh.Enabled=active&&connected&&!session.Waiting;
            bool egaroucidTurn=EgaroucidTurn(state);
            move.Enabled=active&&synced&&!session.Waiting&&!legacyTimed&&state.Status==0&&!state.ComputerTurn&&!egaroucidTurn&&
                (match==null||match.Phase==GamePhase.Running);
            finish.Enabled=active;
            foreach(var entry in modeEntries) entry.Enabled=active;
            if(navReplay.Enabled!=active) UpdateNavigation();
            liveOdds.Enabled=active&&aiMode;
            liveOdds.Visible=pageMode==EgaroucidModeIndex||aiMode;
            bool ready=active&&synced&&!session.Waiting&&match!=null&&!state.Standby;
            startGame.Enabled=ready&&!legacyTimed&&match.Phase==GamePhase.Finished;
            pauseGame.Enabled=ready&&match.Phase==GamePhase.Running;
            resumeGame.Enabled=ready&&!legacyTimed&&match.Phase==GamePhase.Paused;
            endGame.Enabled=ready&&match.Phase!=GamePhase.Finished;
            toggleEdit.Enabled=endGame.Enabled&&!legacyTimed;
            restartGame.Enabled=ready&&!legacyTimed;
            undo.Enabled=ready&&!legacyTimed&&match.CanUndo;
            applyMode.Enabled=gameMode.Enabled=limit.Enabled=ready;
            editCell.Enabled=piece.Enabled=ready&&!legacyTimed&&match.Phase==GamePhase.Editing;
            toggleEdit.Text=match!=null&&match.Phase==GamePhase.Editing?"退出编辑":"开启编辑";
            string source=realSerial?ports.Text:"离线模拟";
            connection.Text=!active?"请运行 Main.vi":connecting?"正在打开 "+source+"…":
                !connected?"未连接":source+(synced?" · 棋盘已同步":session.Waiting?" · 正在同步":" · 棋盘待同步");
            connection.ForeColor=synced?Color.FromArgb(151,239,194):connected||connecting?
                Color.FromArgb(255,222,170):Color.FromArgb(219,233,226);
            BoardState previousBoard=board.Board;
            board.Board=state;
            if(previousBoard==null?state!=null:state==null||previousBoard.Cells!=state.Cells) board.Invalidate();
            string message=egaroucidTurn?(SamePosition(failedAiPosition,state)?aiFailure:"Egaroucid 正在思考…"):session.Message;
            status.Text=archiveError==null?message:message+Environment.NewLine+"棋局保存失败："+archiveError;
            status.BackColor=connected&&!synced?Warm:Tint;
            status.ForeColor=connected&&!synced?Color.FromArgb(103,54,16):Muted;
            turn.Text=state==null?"当前回合：—":!synced?"等待棋盘同步":
                state.Standby?"待机 · 按实体 S4 开局":
                state.Status==1?GameArchive.Outcome(state):
                match!=null&&match.Phase==GamePhase.Paused?"对局已暂停":
                match!=null&&match.Phase==GamePhase.Editing?"棋盘编辑":
                egaroucidTurn?"当前回合：Egaroucid（白方）":
                state.ComputerTurn?"当前回合：电脑（白方）":"当前回合："+(state.Turn==1?"黑方":"白方");
            blackCount.Text=state==null?"黑棋  —":"黑棋  "+state.Black+" 枚";
            whiteCount.Text=state==null?"白棋  —":"白棋  "+state.White+" 枚";
            logTitle.Text=state==null?"通信日志":"通信日志  ·  棋盘版本 "+state.Revision;
            string stage=match!=null&&match.Stage!=0 ? " · 第 "+match.Stage+"/4 关 ×"+(match.Stage/2m).ToString("0.#") : "";
            string scoreLabel=stage.Length!=0 ? "本关" : "本局";
            string modeTitle=match==null?"":GameArchive.ModeName(match.Mode);
            if(aiMode) modeTitle=GameArchive.ModeName(GameMode.ExternalAi)+" · 玩家执黑";
            else if(match!=null&&match.Mode==GameMode.Challenge)
                modeTitle=match.ActiveMode==GameMode.Casual?"闯关结算":state.ComputerOpponent?"闯关（人机）":"闯关";
            bool timed=match!=null&&match.Mode==GameMode.Timed;
            int clockHeight=timed?24:0;
            if(clockRow.Height!=clockHeight) clockRow.Height=clockHeight;
            string timeText=!timed?"":match.HasDualClocks?
                "黑棋 "+ClockText(match.BlackRemainingMs.Value)+"    白棋 "+ClockText(match.WhiteRemainingMs.Value):
                HostSession.DualClocksRequired;
            if(clock.Text!=timeText) clock.Text=timeText;
            scoring.Text=match==null?"本局 — 分  总分 — 分":modeTitle+
                stage+(timed||aiMode?" · ":Environment.NewLine)+scoreLabel+" "+match.Score.ToString("0.#")+" 分  总分 "+match.TotalScore.ToString("0.#")+" 分"+
                (match.Mode==GameMode.Challenge?"  连败 "+match.Losses+" 局":"")+
                (match.Edited?"  已编辑":"");
            RenderAiSummary(state,aiMode);
            string text=session.LogText;if(log.Text!=text) { log.Text=text;log.SelectionStart=log.TextLength;log.ScrollToCaret(); }
        }
        protected override void Dispose(bool disposing) { if(disposing) { connectionAttempt++;stopped=true;timer.Dispose();StopEgaroucid();session.Dispose(); }base.Dispose(disposing); }
    }
}
