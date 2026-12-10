using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Ports;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: InternalsVisibleTo("BasicTests")]

namespace Othello.Basic {
    public sealed class BoardView : Control {
        static readonly int[] Directions={-9,-8,-7,-1,1,7,8,9};
        public BoardState Board;
        public int Row=2, Column=3;
        public event Action<int,int> Selected;
        public event Action<int,int> Activated;
        bool showHints;
        string placeholder;
        int hoverRow=-1,hoverColumn=-1,lastMove=-1;
        /// <summary>Marks the squares where the side to move may place a disc.</summary>
        public bool ShowHints { get { return showHints; } set { if(showHints!=value) { showHints=value;Invalidate(); } } }
        /// <summary>Board index (0..63) of the most recently placed disc, or -1 if none.</summary>
        public int LastMove { get { return lastMove; } set { if(lastMove!=value) { lastMove=value;Invalidate(); } } }
        /// <summary>Text drawn over an empty board, such as a connection prompt.</summary>
        public string Placeholder { get { return placeholder; } set { if(placeholder!=value) { placeholder=value;Invalidate(); } } }
        public BoardView() {
            DoubleBuffered=true;
            SetStyle(ControlStyles.ResizeRedraw,true);
            BackColor=Color.FromArgb(26,36,54);
            MinimumSize=new Size(320,320);
            SetStyle(ControlStyles.Selectable,true);
            TabStop=true;
            ImeMode=ImeMode.Disable;
            AccessibleName="黑白棋棋盘";
            Cursor=Cursors.Hand;
        }
        RectangleF BoardBounds() {
            float side=Math.Max(0,Math.Min(ClientSize.Width-62,ClientSize.Height-58));
            return new RectangleF((ClientSize.Width-side)/2+6,(ClientSize.Height-side)/2+5,side,side);
        }
        internal static int CountLegalMoves(BoardState state) {
            if(state==null || state.Status!=0 || state.Standby) return 0;
            int count=0;
            for(int i=0;i<64;i++) if(CanPlace(state.Cells,i,state.Turn)) count++;
            return count;
        }
        internal static bool CanPlace(string cells,int index,int turn) {
            if(cells==null || cells.Length!=64 || cells[index]!='0' || (turn!=1 && turn!=2)) return false;
            char own=turn==1?'1':'2',other=turn==1?'2':'1';
            foreach(int step in Directions) {
                int at=index,seen=0;
                while(true) {
                    int column=at%8;
                    at+=step;
                    if(at<0 || at>=64 || Math.Abs(at%8-column)>1) break;
                    if(cells[at]==other) { seen++;continue; }
                    if(cells[at]==own && seen>0) return true;
                    break;
                }
            }
            return false;
        }
        internal static GraphicsPath Rounded(RectangleF bounds,float radius) {
            var path=new GraphicsPath();
            float d=Math.Min(radius*2,Math.Min(bounds.Width,bounds.Height));
            if(d<=0) { path.AddRectangle(bounds);return path; }
            path.AddArc(bounds.Left,bounds.Top,d,d,180,90);
            path.AddArc(bounds.Right-d,bounds.Top,d,d,270,90);
            path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
            path.AddArc(bounds.Left,bounds.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        static void DrawDisc(Graphics graphics,RectangleF disc,bool black) {
            float lift=Math.Max(1.8f,disc.Width*.065f);
            using(Brush shadow=new SolidBrush(Color.FromArgb(95,28,18,10)))
                graphics.FillEllipse(shadow,disc.Left+lift*.65f,disc.Top+lift,disc.Width,disc.Height);
            using(var path=new GraphicsPath()) {
                path.AddEllipse(disc);
                using(var shade=new PathGradientBrush(path)) {
                    shade.CenterPoint=new PointF(disc.Left+disc.Width*.34f,disc.Top+disc.Height*.30f);
                    shade.CenterColor=black?Color.FromArgb(92,98,112):Color.White;
                    shade.SurroundColors=new[]{ black?Color.FromArgb(16,20,28):Color.FromArgb(208,214,224) };
                    graphics.FillEllipse(shade,disc);
                }
            }
            using(Pen rim=new Pen(black?Color.FromArgb(190,8,10,16):Color.FromArgb(170,148,158,172),1.1f))
                graphics.DrawEllipse(rim,disc);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            RectangleF area=BoardBounds(); float cell=area.Width/8;
            if(cell<=6) return;
            RectangleF frame=RectangleF.Inflate(area,9,9);
            using(GraphicsPath shadowPath=Rounded(new RectangleF(frame.Left+3,frame.Top+5,frame.Width,frame.Height),10))
            using(Brush stageShadow=new SolidBrush(Color.FromArgb(90,6,10,18)))
                g.FillPath(stageShadow,shadowPath);
            using(GraphicsPath framePath=Rounded(frame,9))
            using(Brush frameBrush=new LinearGradientBrush(frame,Color.FromArgb(96,65,44),Color.FromArgb(62,40,26),LinearGradientMode.ForwardDiagonal))
            using(Pen frameEdge=new Pen(Color.FromArgb(156,116,84),1.2f))
            using(Pen innerEdge=new Pen(Color.FromArgb(46,28,18),1.4f))
            using(Brush lightWood=new SolidBrush(Color.FromArgb(222,188,138)))
            using(Brush darkWood=new SolidBrush(Color.FromArgb(208,170,118)))
            using(Pen grid=new Pen(Color.FromArgb(132,94,58),1.15f))
            using(Brush star=new SolidBrush(Color.FromArgb(88,58,34)))
            using(Brush label=new SolidBrush(Color.FromArgb(198,210,228)))
            using(Brush activeLabel=new SolidBrush(Color.FromArgb(251,196,68)))
            using(Font font=new Font("Segoe UI",10,FontStyle.Bold))
            using(StringFormat centered=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center }) {
                g.FillPath(frameBrush,framePath);
                g.DrawPath(frameEdge,framePath);
                for(int r=0;r<8;r++)
                    for(int c=0;c<8;c++)
                        g.FillRectangle((r+c)%2==0?lightWood:darkWood,area.Left+c*cell,area.Top+r*cell,cell,cell);
                if(hoverRow>=0 && Board!=null) {
                    int hoverIdx=hoverRow*8+hoverColumn;
                    bool legalHover=showHints && CanPlace(Board.Cells,hoverIdx,Board.Turn);
                    using(Brush hover=new SolidBrush(legalHover?Color.FromArgb(52,37,99,235):Color.FromArgb(46,255,250,240)))
                        g.FillRectangle(hover,area.Left+hoverColumn*cell,area.Top+hoverRow*cell,cell,cell);
                    if(legalHover) {
                        float inset=cell*.15f;
                        bool blackTurn=Board.Turn==1;
                        using(Brush ghost=new SolidBrush(blackTurn?Color.FromArgb(72,20,26,38):Color.FromArgb(118,255,255,255)))
                        using(Pen ghostRim=new Pen(blackTurn?Color.FromArgb(110,20,26,38):Color.FromArgb(120,100,116,139),1.2f)) {
                            var disc=new RectangleF(area.Left+hoverColumn*cell+inset,area.Top+hoverRow*cell+inset,cell-inset*2,cell-inset*2);
                            g.FillEllipse(ghost,disc);g.DrawEllipse(ghostRim,disc);
                        }
                    }
                }
                for(int i=0;i<=8;i++) {
                    g.DrawLine(grid,area.Left+i*cell,area.Top,area.Left+i*cell,area.Bottom);
                    g.DrawLine(grid,area.Left,area.Top+i*cell,area.Right,area.Top+i*cell);
                }
                g.DrawRectangle(innerEdge,area.Left,area.Top,area.Width,area.Height);
                float dot=Math.Max(4.5f,cell*.10f);
                foreach(int r in new[]{2,6}) foreach(int c in new[]{2,6})
                    g.FillEllipse(star,area.Left+c*cell-dot/2,area.Top+r*cell-dot/2,dot,dot);
                bool markCoord=Board!=null;
                for(int i=0;i<8;i++) {
                    g.DrawString(((char)('A'+i)).ToString(),font,markCoord&&i==Column?activeLabel:label,
                        new PointF(area.Left+(i+.5f)*cell,area.Top-20),centered);
                    g.DrawString((i+1).ToString(),font,markCoord&&i==Row?activeLabel:label,
                        new PointF(area.Left-20,area.Top+(i+.5f)*cell),centered);
                }
                if(Board!=null) {
                    for(int i=0;i<64;i++) {
                        char piece=Board.Cells[i];
                        if(piece=='0') continue;
                        float inset=cell*.11f;
                        DrawDisc(g,new RectangleF(area.Left+(i%8)*cell+inset,area.Top+(i/8)*cell+inset,cell-inset*2,cell-inset*2),piece=='1');
                    }
                    if(lastMove>=0 && lastMove<64 && Board.Cells[lastMove]!='0') {
                        float pip=Math.Max(6f,cell*.18f);
                        RectangleF pipRect=new RectangleF(area.Left+(lastMove%8+.5f)*cell-pip/2,area.Top+(lastMove/8+.5f)*cell-pip/2,pip,pip);
                        using(Brush pipFill=new SolidBrush(Color.FromArgb(249,115,22)))
                        using(Pen pipRim=new Pen(Board.Cells[lastMove]=='1'?Color.FromArgb(235,255,247,237):Color.FromArgb(200,124,45,18),1.3f)) {
                            g.FillEllipse(pipFill,pipRect);g.DrawEllipse(pipRim,pipRect);
                        }
                    }
                    if(showHints) {
                        bool black=Board.Turn==1;
                        using(Brush hint=new SolidBrush(black?Color.FromArgb(128,22,28,42):Color.FromArgb(200,255,255,255)))
                        using(Pen hintRim=new Pen(black?Color.FromArgb(185,255,250,240):Color.FromArgb(150,51,65,85),1.4f))
                            for(int i=0;i<64;i++) {
                                if(!CanPlace(Board.Cells,i,Board.Turn)) continue;
                                float size=cell*.28f;
                                RectangleF mark=new RectangleF(area.Left+(i%8+.5f)*cell-size/2,area.Top+(i/8+.5f)*cell-size/2,size,size);
                                g.FillEllipse(hint,mark);g.DrawEllipse(hintRim,mark);
                            }
                    }
                } else if(!string.IsNullOrEmpty(placeholder)) {
                    using(Font prompt=new Font("Microsoft YaHei UI",11.5f,FontStyle.Bold))
                    using(Brush veil=new SolidBrush(Color.FromArgb(205,22,33,52)))
                    using(Pen veilEdge=new Pen(Color.FromArgb(145,148,180,224),1.2f))
                    using(Brush text=new SolidBrush(Color.White)) {
                        SizeF measured=g.MeasureString(placeholder,prompt);
                        RectangleF box=new RectangleF(area.Left+(area.Width-measured.Width)/2-20,area.Top+(area.Height-measured.Height)/2-13,
                            measured.Width+40,measured.Height+26);
                        using(GraphicsPath boxPath=Rounded(box,10)) { g.FillPath(veil,boxPath);g.DrawPath(veilEdge,boxPath); }
                        g.DrawString(placeholder,prompt,text,box,centered);
                    }
                }
            }
            if(Row>=0 && Row<8 && Column>=0 && Column<8 && Board!=null) {
                RectangleF sel=new RectangleF(area.Left+Column*cell+2.5f,area.Top+Row*cell+2.5f,cell-5,cell-5);
                using(Pen halo=new Pen(Color.FromArgb(180,255,255,255),4.6f))
                using(Pen selected=new Pen(Color.FromArgb(37,99,235),2.6f))
                using(GraphicsPath mark=Rounded(sel,5)) {
                    g.DrawPath(halo,mark);
                    g.DrawPath(selected,mark);
                }
            }
            if(Focused)
                using(Pen focusGlow=new Pen(Color.FromArgb(110,96,165,250),1.5f))
                    g.DrawRectangle(focusGlow,2,2,ClientSize.Width-5,ClientSize.Height-5);
        }
        bool HitTest(Point location,out int row,out int col) {
            RectangleF area=BoardBounds();
            row=col=-1;
            if(!area.Contains(location) || area.Width<=0) return false;
            row=(int)((location.Y-area.Top)/(area.Height/8));col=(int)((location.X-area.Left)/(area.Width/8));
            return row>=0 && row<=7 && col>=0 && col<=7;
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            int row,col;
            if(!HitTest(e.Location,out row,out col)) return;
            Focus();
            SelectSquare(row,col);
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) {
            base.OnMouseDoubleClick(e);
            int row,col;
            if(e.Button==MouseButtons.Left && HitTest(e.Location,out row,out col) && Activated!=null) Activated(row,col);
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            int row,col;
            if(!HitTest(e.Location,out row,out col)) row=col=-1;
            if(row==hoverRow && col==hoverColumn) return;
            hoverRow=row;hoverColumn=col;Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);
            if(hoverRow<0) return;
            hoverRow=hoverColumn=-1;Invalidate();
        }
        protected override bool IsInputKey(Keys keyData) {
            switch(keyData) {
                case Keys.Up: case Keys.Down: case Keys.Left: case Keys.Right:
                case Keys.Enter: case Keys.Control|Keys.Z:
                    return true;
                default: return base.IsInputKey(keyData);
            }
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x0087) { // WM_GETDLGCODE: ask host containers (including LabVIEW) to forward arrows & Enter
                m.Result=(IntPtr)0x0005; // DLGC_WANTARROWS | DLGC_WANTALLKEYS
                return;
            }
            base.WndProc(ref m);
        }
        internal bool MoveSelection(Keys key) {
            int row=Row,col=Column;
            switch(key) {
                case Keys.Up: row=Math.Max(0,row-1);break;
                case Keys.Down: row=Math.Min(7,row+1);break;
                case Keys.Left: col=Math.Max(0,col-1);break;
                case Keys.Right: col=Math.Min(7,col+1);break;
                default: return false;
            }
            SelectSquare(row,col);
            return true;
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            base.OnKeyDown(e);
            if(e.Handled || e.Modifiers!=Keys.None) return;
            if(MoveSelection(e.KeyCode)) e.SuppressKeyPress=true;
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        void SelectSquare(int row,int col) {
            Row=row;Column=col;Invalidate();
            if(Selected!=null) Selected(row,col);
        }
    }
    public sealed partial class OthelloPanel : UserControl {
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
        static readonly string[] ModeTitles={"普通对弈","闯关模式",GameArchive.ModeName(GameMode.Timed),"AI 对弈"};
        static readonly string[] ModeDetails={"本地双人，黑白轮流下棋","累计得分通过四关，可选执棋颜色",
            "每方独立计时，超时判负","对弈 Egaroucid，可选执棋颜色"};
        const int WH_GETMESSAGE=3,PM_REMOVE=1,WM_NULL=0,WM_KEYDOWN=0x0100,WM_GETDLGCODE=0x0087,GA_ROOT=2;
        const int VK_RETURN=0x0D,VK_SHIFT=0x10,VK_CONTROL=0x11,VK_MENU=0x12,VK_LEFT=0x25,VK_DOWN=0x28,VK_Z=0x5A;
        delegate IntPtr HookProc(int code,IntPtr wParam,IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)]
        struct NativeMsg { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int x; public int y; }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,string lParam);
        [DllImport("user32.dll",SetLastError=true)]
        static extern IntPtr SetWindowsHookEx(int idHook,HookProc lpfn,IntPtr hMod,uint dwThreadId);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk,int nCode,IntPtr wParam,IntPtr lParam);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd,IntPtr lpdwProcessId);
        [DllImport("user32.dll")]
        static extern IntPtr GetFocus();
        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern IntPtr GetAncestor(IntPtr hWnd,uint gaFlags);
        [DllImport("user32.dll")]
        static extern bool IsChild(IntPtr hWndParent,IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern short GetKeyState(int nVirtKey);
        internal enum Tone { Normal,Primary,Warm,WarmOutline,Danger,Selected }
        internal enum NavigationIcon { None,Home,Board,Replay,Settings,Guide }
        sealed class ModeCard : Button {
            static readonly Lazy<Bitmap> Art=new Lazy<Bitmap>(delegate {
                using(var stream=typeof(ModeCard).Assembly.GetManifestResourceStream("Othello.ModeIllustrations")) {
                    if(stream==null) return null;
                    using(var source=new Bitmap(stream)) return new Bitmap(source);
                }
            });
            readonly int choice;
            readonly string description;
            bool hovered;
            internal ModeCard(int choice,string title,string description) {
                this.choice=choice;this.description=description;
                Name="enterMode"+choice;Text=title;AccessibleDescription=description;
                FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;
                Dock=DockStyle.Fill;Margin=choice==0?new Padding(0,0,9,0):new Padding(5,choice==1?0:8,0,0);
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e);hovered=true;Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e);hovered=false;Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e);Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e);Invalidate(); }
            void DrawArt(Graphics g,Rectangle target) {
                var atlas=Art.Value;
                if(atlas==null || target.Width<1 || target.Height<1) return;
                int w=atlas.Width/2,h=atlas.Height/2;
                float scale=Math.Max((float)target.Width/w,(float)target.Height/h);
                int sourceWidth=Math.Min(w,(int)Math.Ceiling(target.Width/scale));
                int sourceHeight=Math.Min(h,(int)Math.Ceiling(target.Height/scale));
                var crop=new Rectangle(choice%2*w+(w-sourceWidth)/2,choice/2*h+(h-sourceHeight)/2,sourceWidth,sourceHeight);
                g.DrawImage(atlas,target,crop,GraphicsUnit.Pixel);
            }
            protected override void OnPaint(PaintEventArgs e) {
                if(Width<32 || Height<32) return;
                var g=e.Graphics;
                g.Clear(Canvas);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                bool featured=choice==0,highlight=Enabled&&(hovered||Focused);
                var bounds=new Rectangle(1,1,Width-3,Height-3);
                using(var outline=BoardView.Rounded(bounds,12))
                using(var fill=new SolidBrush(highlight?Color.FromArgb(246,249,255):Color.White))
                using(var border=new Pen(highlight?Accent:CardEdge,highlight?2f:1f)) {
                    g.FillPath(fill,outline);
                    var state=g.Save();
                    g.SetClip(outline);
                    int band=featured?Math.Max(84,Math.Min(132,Height/3)):Height;
                    int imageWidth=Math.Min(bounds.Width/3,Math.Max(80,Math.Min(174,Height+8)));
                    var image=featured?new Rectangle(1,1,bounds.Width,Math.Max(1,bounds.Height-band)):
                        new Rectangle(1,1,imageWidth,bounds.Height);
                    DrawArt(g,image);
                    int textLeft=featured?22:image.Right+15;
                    int middle=featured?image.Bottom+band/2:Height/2;
                    int arrowSize=featured?42:32;
                    int arrowLeft=bounds.Right-arrowSize-(featured?19:14);
                    int textWidth=Math.Max(1,arrowLeft-textLeft-6);
                    var ink=Enabled?Color.Black:DisabledInk;
                    const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
                        TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
                    using(var title=new Font("STZhongsong",featured?25:18,FontStyle.Bold)) {
                        TextRenderer.DrawText(g,Text,title,new Rectangle(textLeft,middle-(featured?36:31),textWidth,featured?46:37),ink,flags);
                        TextRenderer.DrawText(g,description,Font,new Rectangle(textLeft,middle+8,textWidth,26),ink,flags);
                    }
                    var arrow=new Rectangle(arrowLeft,middle-arrowSize/2,arrowSize,arrowSize);
                    using(var button=new SolidBrush(featured||highlight?Ink:Tint))
                    using(var stroke=new Pen(featured||highlight?Color.White:Ink,1.8f)) {
                        g.FillEllipse(button,arrow);
                        float x=arrow.Left+arrow.Width/2f,y=arrow.Top+arrow.Height/2f;
                        g.DrawLine(stroke,x-6,y,x+5,y);
                        g.DrawLines(stroke,new[]{new PointF(x,y-5),new PointF(x+5,y),new PointF(x,y+5)});
                    }
                    g.Restore(state);
                    g.DrawPath(border,outline);
                }
            }
        }
        /// <summary>Rounded button whose disabled state stays visually quiet instead of WinForms' dark disabled flat text.</summary>
        internal sealed class UiButton : Button {
            Tone tone;
            Color textColor;
            bool hovered,pressed;
            internal NavigationIcon Navigation { get; set; }
            public UiButton() {
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
                FlatStyle=FlatStyle.Flat;
                UseVisualStyleBackColor=false;
                ImeMode=ImeMode.Disable;
                Cursor=Cursors.Hand;
            }
            public Tone ButtonTone { get { return tone; } set { if(tone!=value) { tone=value;Invalidate(); } } }
            internal Color TextColor {
                get { return textColor; }
                set { if(textColor!=value) { textColor=value;Invalidate(); } }
            }
            protected override void OnEnabledChanged(EventArgs e) {
                base.OnEnabledChanged(e);
                Cursor=Enabled?Cursors.Hand:Cursors.Default;
                if(!Enabled) { hovered=false;pressed=false; }
                Invalidate();
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered=true;Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered=false;pressed=false;Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if(e.Button==MouseButtons.Left) { pressed=true;Invalidate(); } }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed=false;Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(Parent!=null?Parent.BackColor:Color.White);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(Navigation!=NavigationIcon.None) { PaintTab(g);return; }
                Color fill,border,ink;
                bool bold=false;
                if(!Enabled) {
                    fill=DisabledFill;border=DisabledEdge;ink=DisabledInk;
                } else switch(tone) {
                    case Tone.Primary:
                        fill=pressed?Color.FromArgb(25,62,158):hovered?Color.FromArgb(29,78,216):Accent;
                        border=fill;ink=Color.White;bold=true;break;
                    case Tone.Selected:
                        fill=pressed||hovered?Color.FromArgb(219,234,254):Cool;
                        border=Color.FromArgb(96,148,235);ink=Color.FromArgb(29,78,216);bold=true;break;
                    case Tone.Warm:
                        fill=pressed?Color.FromArgb(146,64,14):hovered?Color.FromArgb(180,83,9):Color.FromArgb(217,119,6);
                        border=fill;ink=Color.White;bold=true;break;
                    case Tone.WarmOutline:
                        fill=pressed?Color.FromArgb(254,230,200):hovered?Color.FromArgb(255,242,224):Color.FromArgb(255,247,237);
                        border=Color.FromArgb(234,140,46);ink=Color.FromArgb(154,52,18);bold=true;break;
                    case Tone.Danger:
                        fill=pressed?Color.FromArgb(254,226,226):hovered?Color.FromArgb(254,242,242):Color.White;
                        border=hovered||pressed?Color.FromArgb(220,96,96):Color.FromArgb(241,181,181);
                        ink=Danger;break;
                    default:
                        fill=pressed?Color.FromArgb(219,234,254):hovered?Color.FromArgb(239,246,255):Color.White;
                        border=hovered||pressed?Color.FromArgb(147,197,253):Edge;
                        ink=Ink;break;
                }
                if(Enabled && !textColor.IsEmpty) ink=textColor;
                var rect=new RectangleF(.5f,.5f,Math.Max(1,Width-1.5f),Math.Max(1,Height-1.5f));
                using(GraphicsPath path=BoardView.Rounded(rect,6))
                using(Brush back=new SolidBrush(fill))
                using(Pen edge=new Pen(border,1)) {
                    g.FillPath(back,path);
                    g.DrawPath(edge,path);
                }
                if(Focused && Enabled && ShowFocusCues) {
                    var inner=RectangleF.Inflate(rect,-2.5f,-2.5f);
                    using(GraphicsPath focusPath=BoardView.Rounded(inner,4))
                    using(Pen focusPen=new Pen(bold?Color.FromArgb(160,255,255,255):Color.FromArgb(130,Accent),1))
                        g.DrawPath(focusPen,focusPath);
                }
                var textRect=new Rectangle(4,pressed&&Enabled?1:0,Math.Max(0,Width-8),Math.Max(0,Height));
                const TextFormatFlags flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|
                    TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
                if(bold) using(var boldFont=new Font(Font,FontStyle.Bold)) TextRenderer.DrawText(g,Text,boldFont,textRect,ink,flags);
                else TextRenderer.DrawText(g,Text,Font,textRect,ink,flags);
            }
            void PaintTab(Graphics g) {
                bool selected=tone==Tone.Selected;
                var ink=!Enabled?DisabledInk:!textColor.IsEmpty?textColor:selected?Ink:Muted;
                if(Enabled&&(selected||hovered)) {
                    using(var back=new SolidBrush(selected?Color.White:Tint))
                    using(var shape=BoardView.Rounded(new RectangleF(1,1,Width-2,Height-2),7)) g.FillPath(back,shape);
                }
                const TextFormatFlags flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
                using(var tabFont=new Font(Font,selected?FontStyle.Bold:FontStyle.Regular))
                using(var pen=new Pen(ink,1.5f)) {
                    int textWidth=TextRenderer.MeasureText(g,Text,tabFont,Size.Empty,flags).Width;
                    int left=Math.Max(4,(Width-textWidth-25)/2),top=(Height-17)/2;
                    var state=g.Save();
                    g.TranslateTransform(left,top);
                    pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
                    switch(Navigation) {
                        case NavigationIcon.Home:
                            g.DrawLines(pen,new[]{new Point(1,8),new Point(8,2),new Point(15,8)});
                            g.DrawLines(pen,new[]{new Point(3,8),new Point(3,15),new Point(13,15),new Point(13,8)});
                            break;
                        case NavigationIcon.Board:
                            g.DrawRectangle(pen,1,2,14,13);
                            g.DrawLine(pen,8,2,8,15);g.DrawLine(pen,1,8.5f,15,8.5f);
                            break;
                        case NavigationIcon.Replay:
                            g.DrawArc(pen,2,2,13,13,202,300);
                            g.DrawLines(pen,new[]{new Point(1,2),new Point(1,6),new Point(5,6)});
                            g.DrawLines(pen,new[]{new Point(8,5),new Point(8,9),new Point(11,10)});
                            break;
                        case NavigationIcon.Settings:
                            g.DrawLine(pen,1,5,15,5);g.DrawLine(pen,1,12,15,12);
                            using(var fill=new SolidBrush(selected?Color.White:Canvas)) {
                                g.FillEllipse(fill,3,3,4,4);g.DrawEllipse(pen,3,3,4,4);
                                g.FillEllipse(fill,10,10,4,4);g.DrawEllipse(pen,10,10,4,4);
                            }
                            break;
                        case NavigationIcon.Guide:
                            g.DrawRectangle(pen,3,2,11,13);
                            g.DrawLine(pen,6,6,11,6);
                            g.DrawLine(pen,6,10,11,10);
                            break;
                    }
                    g.Restore(state);
                    TextRenderer.DrawText(g,Text,tabFont,new Rectangle(left+25,0,textWidth+2,Height),ink,flags);
                    if(selected) using(var line=new SolidBrush(Color.FromArgb(179,122,55)))
                        g.FillRectangle(line,left,Height-3,textWidth+25,2);
                }
                if(Focused&&ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g,new Rectangle(2,2,Width-4,Height-5));
            }
        }
        /// <summary>Rounded toggle button with an indicator dot that turns fully muted when disabled.</summary>
        sealed class ToggleButton : CheckBox {
            bool hovered,pressed;
            public ToggleButton() {
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
                Appearance=Appearance.Button;
                FlatStyle=FlatStyle.Flat;
                ImeMode=ImeMode.Disable;
                Cursor=Cursors.Hand;
            }
            protected override void OnEnabledChanged(EventArgs e) {
                base.OnEnabledChanged(e);
                Cursor=Enabled?Cursors.Hand:Cursors.Default;
                if(!Enabled) { hovered=false;pressed=false; }
                Invalidate();
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered=true;Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered=false;pressed=false;Invalidate(); }
            protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if(e.Button==MouseButtons.Left) { pressed=true;Invalidate(); } }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed=false;Invalidate(); }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(Parent!=null?Parent.BackColor:Color.White);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                Color fill,border,ink;
                if(!Enabled) {
                    fill=DisabledFill;border=DisabledEdge;ink=DisabledInk;
                } else if(Checked) {
                    fill=pressed?Color.FromArgb(204,224,252):hovered?Color.FromArgb(219,234,254):Color.FromArgb(232,240,254);
                    border=Color.FromArgb(96,148,235);ink=Color.FromArgb(29,78,216);
                } else {
                    fill=pressed?Color.FromArgb(219,234,254):hovered?Color.FromArgb(239,246,255):Color.White;
                    border=hovered?Color.FromArgb(147,197,253):Edge;ink=Ink;
                }
                var rect=new RectangleF(.5f,.5f,Math.Max(1,Width-1.5f),Math.Max(1,Height-1.5f));
                using(GraphicsPath path=BoardView.Rounded(rect,6))
                using(Brush back=new SolidBrush(fill))
                using(Pen edge=new Pen(border,1)) {
                    g.FillPath(back,path);
                    g.DrawPath(edge,path);
                }
                const TextFormatFlags measureFlags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
                Size measured=TextRenderer.MeasureText(g,Text,Font,new Size(int.MaxValue,int.MaxValue),measureFlags);
                const float dot=6.5f,gap=5f;
                float startX=Math.Max(6,(Width-(dot+gap+measured.Width))/2f);
                float dotY=(Height-dot)/2f+(pressed&&Enabled?1:0);
                var dotRect=new RectangleF(startX,dotY,dot,dot);
                if(!Enabled) {
                    using(Brush b=new SolidBrush(Color.FromArgb(196,204,216))) g.FillEllipse(b,dotRect);
                } else if(Checked) {
                    using(Brush b=new SolidBrush(Accent)) g.FillEllipse(b,dotRect);
                } else {
                    using(Pen p=new Pen(Muted,1.4f)) g.DrawEllipse(p,dotRect);
                }
                var textRect=new Rectangle((int)(startX+dot+gap-1),pressed&&Enabled?1:0,
                    Math.Max(0,Width-(int)(startX+dot+gap)-2),Height);
                TextRenderer.DrawText(g,Text,Font,textRect,ink,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            }
        }
        /// <summary>Right-aligned header connection badge with a translucent pill and status dot.</summary>
        sealed class StatusBadge : Label {
            public StatusBadge() {
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor|ControlStyles.ResizeRedraw,true);
                BackColor=Color.Transparent;
            }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                const TextFormatFlags measureFlags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
                Size measured=TextRenderer.MeasureText(g,Text,Font,new Size(int.MaxValue,int.MaxValue),measureFlags);
                const float dot=7f,gap=6f,padLeft=10f,padRight=8f;
                float pillW=Math.Min(ClientSize.Width-2,padLeft+dot+gap+measured.Width+padRight);
                float pillH=Math.Min(ClientSize.Height-2,22f);
                var pill=new RectangleF(ClientSize.Width-pillW-1,(ClientSize.Height-pillH)/2f,pillW,pillH);
                using(GraphicsPath path=BoardView.Rounded(pill,pillH/2f))
                using(Brush back=new SolidBrush(Color.FromArgb(56,0,0,0)))
                using(Pen rim=new Pen(Color.FromArgb(48,255,255,255),1)) {
                    g.FillPath(back,path);g.DrawPath(rim,path);
                }
                using(Brush dotBrush=new SolidBrush(ForeColor))
                    g.FillEllipse(dotBrush,pill.Left+padLeft,pill.Top+(pillH-dot)/2f,dot,dot);
                int textLeft=(int)(pill.Left+padLeft+dot+gap-2);
                var textRect=new Rectangle(textLeft,(int)pill.Top,Math.Max(0,(int)pill.Right-textLeft-2),(int)pillH);
                TextRenderer.DrawText(g,Text,Font,textRect,ForeColor,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            }
        }
        /// <summary>Sidebar status bar with a colored left accent stripe.</summary>
        sealed class StatusBanner : Label {
            bool warning;
            public StatusBanner() {
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            }
            public bool Warning { get { return warning; } set { if(warning!=value) { warning=value;Invalidate(); } } }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(Parent!=null?Parent.BackColor:Color.White);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var rect=new RectangleF(.5f,.5f,Math.Max(1,Width-1.5f),Math.Max(1,Height-1.5f));
                using(GraphicsPath path=BoardView.Rounded(rect,5))
                using(Brush fill=new SolidBrush(BackColor))
                using(Pen edge=new Pen(warning?Color.FromArgb(242,198,142):Color.FromArgb(212,222,235),1)) {
                    g.FillPath(fill,path);g.DrawPath(edge,path);
                }
                using(Brush stripe=new SolidBrush(warning?Color.FromArgb(217,119,6):Accent))
                    g.FillRectangle(stripe,1,4,3,Math.Max(0,Height-8));
                var textRect=new Rectangle(10,2,Math.Max(0,Width-16),Math.Max(0,Height-4));
                TextRenderer.DrawText(g,Text,Font,textRect,ForeColor,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak);
            }
        }
        sealed class OddsMeter : Control {
            WinRates rates;
            bool playerWhite;
            public OddsMeter() {
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
                Name="liveOddsMeter";
                AccessibleName="当前盘面胜率比例";
                Dock=DockStyle.Fill;
                Margin=new Padding(7,1,7,4);
                BackColor=Cool;
            }
            public void UpdateRates(WinRates value,bool white) {
                if(rates==value && playerWhite==white) return;
                rates=value;
                playerWhite=white;
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e) {
                e.Graphics.Clear(BackColor);
                if(rates==null || rates.Total==0) return;
                int player=(int)(Width*(playerWhite?rates.White:rates.Black)/rates.Total);
                int split=(int)(Width*(rates.Total-rates.Draw)/rates.Total);
                using(var playerFill=new SolidBrush(Accent))
                using(var aiFill=new SolidBrush(Color.FromArgb(144,87,44)))
                using(var drawFill=new SolidBrush(Color.FromArgb(105,122,143))) {
                    e.Graphics.FillRectangle(playerFill,0,0,player,Height);
                    e.Graphics.FillRectangle(aiFill,player,0,split-player,Height);
                    e.Graphics.FillRectangle(drawFill,split,0,Width-split,Height);
                }
            }
        }
        sealed class AiSearchProgress {
            internal volatile bool Retrying;
        }
        /// <summary>Disc count card with a piece icon; the side to move gets a highlighted border and accent bar.</summary>
        sealed class CountLabel : Label {
            readonly bool black;
            bool active;
            public CountLabel(bool black) {
                this.black=black;
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            }
            public bool Active { get { return active; } set { if(active!=value) { active=value;Invalidate(); } } }
            protected override void OnPaint(PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(Parent!=null?Parent.BackColor:Color.White);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var rect=new RectangleF(.5f,.5f,Math.Max(1,ClientSize.Width-1.5f),Math.Max(1,ClientSize.Height-1.5f));
                Color border=active?Accent:black?Color.FromArgb(223,211,192):Color.FromArgb(199,218,242);
                using(GraphicsPath path=BoardView.Rounded(rect,7))
                using(Brush back=new SolidBrush(BackColor))
                using(Pen edge=new Pen(border,active?1.5f:1f)) {
                    g.FillPath(back,path);g.DrawPath(edge,path);
                }
                Size text=TextRenderer.MeasureText(g,Text,Font,Size.Empty,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
                float disc=Math.Min(18,ClientSize.Height-14);
                float left=(ClientSize.Width-(disc+8+text.Width))/2f;
                int shift=active?1:0;
                var circle=new RectangleF(left,(ClientSize.Height-disc)/2f-shift,disc,disc);
                using(Brush fill=new SolidBrush(black?Color.FromArgb(22,26,34):Color.White))
                using(Pen rim=new Pen(black?Color.FromArgb(22,26,34):Color.FromArgb(148,163,184),1.2f)) {
                    g.FillEllipse(fill,circle);g.DrawEllipse(rim,circle);
                }
                var textRect=new Rectangle((int)(left+disc+8),0,Math.Max(0,ClientSize.Width-(int)(left+disc+8)-4),ClientSize.Height-shift*2);
                TextRenderer.DrawText(g,Text,Font,textRect,ForeColor,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
                if(active) using(Brush bar=new SolidBrush(Accent)) g.FillRectangle(bar,6,ClientSize.Height-4,Math.Max(0,ClientSize.Width-12),3);
            }
        }
        sealed class SectionBox : TableLayoutPanel {
            readonly Color fill,border;
            public SectionBox(Color fill,Color border,int columns,params int[] heights) {
                this.fill=fill;this.border=border;
                DoubleBuffered=true;
                Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=fill;
                ColumnCount=columns;RowCount=heights.Length;
                for(int c=0;c<columns;c++) ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/columns));
                foreach(int height in heights)
                    RowStyles.Add(height>0?new RowStyle(SizeType.Absolute,height):new RowStyle(SizeType.Percent,100));
            }
            protected override void OnPaintBackground(PaintEventArgs e) {
                var g=e.Graphics;
                g.Clear(Parent!=null?Parent.BackColor:Color.White);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var rect=new RectangleF(.5f,.5f,Math.Max(1,Width-1.5f),Math.Max(1,Height-1.5f));
                using(GraphicsPath path=BoardView.Rounded(rect,8))
                using(Brush back=new SolidBrush(fill))
                using(Pen edge=new Pen(border,1)) {
                    g.FillPath(back,path);
                    g.DrawPath(edge,path);
                }
            }
        }
        sealed class Hairline : Control {
            readonly bool bottomAligned;
            public Hairline(bool bottomAligned=false) {
                this.bottomAligned=bottomAligned;
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
                Dock=DockStyle.Fill;Margin=Padding.Empty;TabStop=false;
            }
            protected override void OnPaint(PaintEventArgs e) {
                e.Graphics.Clear(Parent!=null?Parent.BackColor:Color.White);
                if(Height<8) return;
                int y=bottomAligned?Math.Max(3,Height-10):Height/2;
                using(Pen line=new Pen(Color.FromArgb(226,232,240),1))
                    e.Graphics.DrawLine(line,2,y,Math.Max(2,Width-3),y);
            }
        }
        static readonly Color Ink=Color.FromArgb(15,23,42),Muted=Color.FromArgb(71,85,105);
        internal static readonly Color Canvas=Color.FromArgb(238,242,247),Tint=Color.FromArgb(243,246,250);
        static readonly Color Warm=Color.FromArgb(247,242,234),Cool=Color.FromArgb(238,244,252),AlertFill=Color.FromArgb(254,244,232);
        static readonly Color Accent=Color.FromArgb(37,99,235),Danger=Color.FromArgb(220,38,38);
        static readonly Color Edge=Color.FromArgb(203,213,225),CardEdge=Color.FromArgb(212,222,233);
        static readonly Color DisabledFill=Color.FromArgb(241,245,249),DisabledInk=Color.FromArgb(148,163,184),DisabledEdge=Color.FromArgb(226,232,240);
        readonly ToolTip tips=new ToolTip { AutoPopDelay=8000,InitialDelay=450,ReshowDelay=150 };
        readonly Label boardHint=new Label(),colLabel=Label("列 (D)");
        readonly Label[] serialLabels=new[]{ Label("COM 端口"),Label("波特率 (Bd)"),Label("数据位"),Label("校验"),Label("停止位") };
        sealed class OfflineGame : IDisposable {
            internal readonly HostSession Session=new HostSession();
            internal readonly SimulatedTransport Device=new SimulatedTransport();
            internal int Row=3,Column=4;
            internal void Open() { Session.Connect(Device); }
            public void Dispose() { Session.Dispose(); }
        }
        readonly HostSession serialSession=new HostSession();
        readonly OfflineGame[] offlineGames=new OfflineGame[4];
        readonly GameArchive[] offlineRecorders=new GameArchive[4];
        HostSession session;
        GameArchive recorder;
        int offlineMode=-1;
        int? queuedSerialMode;
        bool serialModeInFlight;
        readonly GameArchive archive;
        readonly Func<SerialSettings,ITransport> serialFactory;
        readonly BoardView board=new BoardView();
        readonly ComboBox mode=new ComboBox(),ports=new ComboBox(),baud=new ComboBox(),bits=new ComboBox(),parity=new ComboBox(),stops=new ComboBox();
        readonly UiButton connect=new UiButton(),disconnect=new UiButton(),refresh=new UiButton(),move=new UiButton(),finish=new UiButton();
        readonly UiButton startGame=new UiButton(),pauseGame=new UiButton(),resumeGame=new UiButton(),endGame=new UiButton();
        readonly UiButton restartGame=new UiButton(),applyMode=new UiButton { Name="applyNewGame" };
        readonly UiButton toggleEdit=new UiButton(),editCell=new UiButton();
        readonly UiButton navHome=new UiButton { Name="navHome" },navMatch=new UiButton { Name="navMatch" };
        readonly UiButton navReplay=new UiButton { Name="navReplay" },navSettings=new UiButton { Name="navSettings" };
        readonly ModeCard[] modeEntries=new ModeCard[4];
        readonly UiButton undo=new UiButton();
        readonly UiButton switchSide=new UiButton { Name="switchPlayerSide" };
        readonly ComboBox gameMode=new ComboBox(),piece=new ComboBox();
        readonly NumericUpDown limit=new NumericUpDown { Minimum=1,Maximum=3600,Value=180 };
        readonly NumericUpDown row=new NumericUpDown(),col=new NumericUpDown();
        readonly StatusBanner status=new StatusBanner();
        readonly Label turn=new Label();
        readonly StatusBadge connection=new StatusBadge();
        readonly CountLabel blackCount=new CountLabel(true),whiteCount=new CountLabel(false);
        readonly Label scoring=new Label();
        readonly Label clock=new ClockLabel();
        readonly RowStyle clockRow=new RowStyle(SizeType.Absolute,0);
        readonly Label aiOutlook=new Label(),aiRates=new Label();
        readonly OddsMeter oddsMeter=new OddsMeter();
        readonly UiButton retryAi=new UiButton { Name="retryAi" };
        readonly ColumnStyle retryAiColumn=new ColumnStyle(SizeType.Absolute,0);
        readonly ToggleButton liveOdds=new ToggleButton { Name="liveOdds",Text="隐藏胜率",Checked=true,
            Dock=DockStyle.Fill,Margin=new Padding(3,2,3,2) };
        readonly RowStyle scoreRow=new RowStyle(SizeType.Absolute,56);
        readonly RowStyle aiOutlookRow=new RowStyle(SizeType.Absolute,0),aiRatesRow=new RowStyle(SizeType.Absolute,0);
        readonly RowStyle oddsMeterRow=new RowStyle(SizeType.Absolute,0);
        readonly Label limitLabel=Label("时长 (s)");
        readonly TableLayoutPanel modeFields=Grid(3,18,30);
        readonly TextBox projectMembers=new TextBox { Name="projectMembers",AccessibleName="团队姓名",MaxLength=120,ImeMode=ImeMode.NoControl };
        static readonly string UserFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Othello.Basic");
        readonly string teamFile;
        string savedTeam;
        readonly Label pageTitle=Label("普通对弈"),pageDetail=Label(""),engineFile=Label("");
        readonly NumericUpDown preferredLevel=new NumericUpDown { Name="preferredLevel",Minimum=0,Maximum=60,Value=5 };
        readonly NumericUpDown preferredSeconds=new NumericUpDown { Name="preferredSeconds",Minimum=1,Maximum=3600,Value=180 };
        readonly CheckBox preferredOdds=new CheckBox { Text="在 AI 对弈中显示实时胜率",Dock=DockStyle.Fill };
        readonly BackgroundMusic music;
        readonly ToggleButton musicToggle=new ToggleButton { Name="musicToggle",AccessibleName="背景音乐开关",Dock=DockStyle.Fill };
        readonly ComboBox musicTrack=new ComboBox { Name="musicTrack",AccessibleName="背景音乐曲目",Dock=DockStyle.Fill };
        readonly Label musicStatus=Label("");
        bool updatingMusicControls;
        Control menuPage,matchPage,settingsPage,settingsReturn,currentPage;
        readonly Panel archivePage=new Panel { Name="archivePage",Dock=DockStyle.Fill,Margin=Padding.Empty };
        readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
        readonly HookProc keyHookProc;
        IntPtr keyHook;
        volatile bool stopped=true;
        bool connecting,active;
        int connectionAttempt;
        bool selectingAiLevel,selectingFromBoard,modeSelectionPending;
        int savedSeconds=180,savedLevel=5;
        EgaroucidEngine legacyEngine,requestedLegacyEngine;
        BoardState modeBeforeRequest,searchPosition,submittedPosition,failedAiPosition,analyzedPosition;
        string aiFailure;
        int submittedCell;
        AiSearchProgress searchProgress;
        bool timedRetryShown;
        int? blackDiscDifference;
        CancellationTokenSource searchCancellation;
        Task<PositionAnalysis> search;
        Task<WinRates> oddsSearch;
        BoardState oddsPending,oddsPosition;
        WinRates odds;
        public bool Stopped { get { return stopped; } }
        internal string SessionLog { get { return session.LogText; } }
        public OthelloPanel() : this(new GameArchive(Path.Combine(UserFolder,"Games")),null,
            new BackgroundMusic(UserFolder),Path.Combine(UserFolder,"Team.txt")) { }
        internal OthelloPanel(GameArchive archive,Func<SerialSettings,ITransport> serialFactory=null) :
            this(archive,serialFactory,new BackgroundMusic(UserFolder),null) { }
        internal OthelloPanel(GameArchive archive,Func<SerialSettings,ITransport> serialFactory,BackgroundMusic music) :
            this(archive,serialFactory,music,null) { }
        internal OthelloPanel(GameArchive archive,Func<SerialSettings,ITransport> serialFactory,BackgroundMusic music,string teamFile) {
            this.archive=archive;
            this.music=music;
            this.teamFile=teamFile;
            session=serialSession;
            recorder=archive;
            this.serialFactory=serialFactory??(settings=>new SerialTransport(settings));
            keyHookProc=OnGetMessageHook;
            Size=new Size(1060,720);MinimumSize=new Size(1000,660);
            BackColor=Canvas;ForeColor=Ink;Font=new Font("Microsoft YaHei UI",10);
            Build();
            LoadTeam();
            music.StateChanged+=MusicStateChanged;
            serialSession.Dispatch=delegate(Action action) { if(!IsDisposed && IsHandleCreated) BeginInvoke(action); };
            serialSession.Changed+=RenderSerial;
            timer.Interval=100;timer.Tick+=delegate { session.Tick(); StartQueuedSerialMode(); TickEgaroucid(); TickLiveOdds(); TickChallengeDemo(); };
            Render();
        }
        void LoadTeam() {
            if(teamFile==null) return;
            try {
                if(!File.Exists(teamFile)) return;
                string text=File.ReadAllText(teamFile).Trim().Replace('\r',' ').Replace('\n',' ');
                savedTeam=projectMembers.Text=text.Substring(0,Math.Min(text.Length,projectMembers.MaxLength));
            } catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
        void SaveTeam() {
            if(teamFile==null) return;
            string text=projectMembers.Text.Trim();
            if(text==(savedTeam??"")) return;
            string pendingFile=teamFile+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(teamFile));
                File.WriteAllText(pendingFile,text);
                if(File.Exists(teamFile)) File.Replace(pendingFile,teamFile,null);
                else File.Move(pendingFile,teamFile);
                savedTeam=text;
            } catch(IOException) { session.Report("团队姓名保存失败"); }
            catch(UnauthorizedAccessException) { session.Report("团队姓名保存失败"); }
            finally {
                try { File.Delete(pendingFile); }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
            }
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
            StyleButton(button,primary?Tone.Primary:Tone.Normal);
        }
        internal static void StyleButton(Button button,Tone tone) {
            var ui=button as UiButton;
            if(ui!=null) { ui.ButtonTone=tone;return; }
            button.FlatStyle=FlatStyle.Flat;
            button.UseVisualStyleBackColor=false;
            button.FlatAppearance.BorderSize=1;
            Action applyColors=delegate {
                bool on=button.Enabled;
                if(!on) {
                    button.BackColor=DisabledFill;button.ForeColor=DisabledInk;
                    button.FlatAppearance.BorderColor=DisabledEdge;
                    button.FlatAppearance.MouseOverBackColor=button.FlatAppearance.MouseDownBackColor=DisabledFill;
                    button.Cursor=Cursors.Default;
                    return;
                }
                button.Cursor=Cursors.Hand;
                bool accent=tone==Tone.Primary;
                button.BackColor=accent?Accent:Color.White;
                button.ForeColor=accent?Color.White:tone==Tone.Danger?Danger:Ink;
                button.FlatAppearance.BorderColor=accent?Accent:tone==Tone.Danger?Color.FromArgb(241,181,181):Edge;
                button.FlatAppearance.MouseOverBackColor=accent?Color.FromArgb(29,78,216):tone==Tone.Danger?Color.FromArgb(254,242,242):Color.FromArgb(239,246,255);
            };
            applyColors();
            button.EnabledChanged+=delegate { applyColors(); };
        }
        internal static void HighlightNavigation(UiButton button,bool selected) {
            button.ButtonTone=selected?Tone.Selected:Tone.Normal;
            button.AccessibleDescription=selected?"当前页面":"";
        }
        internal static void Button(Button button,string text,EventHandler handler,bool primary=false) {
            button.Text=text;
            button.Dock=DockStyle.Fill;
            button.Margin=new Padding(3,2,3,2);
            StyleButton(button,primary);
            button.Click+=handler;
        }
        void Button(UiButton button,string text,EventHandler handler,string tip,Tone tone=Tone.Normal) {
            button.Text=text;
            button.Dock=DockStyle.Fill;
            button.Margin=new Padding(3,2,3,2);
            button.ButtonTone=tone;
            button.Click+=handler;
            tips.SetToolTip(button,tip);
        }
        internal static TableLayoutPanel Card(TableLayoutPanel grid) {
            grid.BackColor=Color.White;
            grid.Paint+=delegate(object sender,PaintEventArgs e) {
                using(Pen edge=new Pen(CardEdge))
                using(Pen drop=new Pen(Color.FromArgb(196,209,224))) {
                    e.Graphics.DrawRectangle(edge,0,0,grid.Width-1,grid.Height-1);
                    e.Graphics.DrawLine(drop,1,grid.Height-1,grid.Width-2,grid.Height-1);
                }
            };
            return grid;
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
            var layout=Grid(1,83,60,44,0);
            layout.Padding=new Padding(12);
            Controls.Add(layout);

            var title=Grid(2,0);
            title.BackColor=Color.FromArgb(22,33,54);
            title.Padding=new Padding(54,0,16,2);
            title.Margin=new Padding(0,0,0,8);
            title.Resize+=delegate { title.Invalidate(); };
            title.Paint+=delegate(object sender,PaintEventArgs e) {
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var rect=title.ClientRectangle;
                if(rect.Width<=0 || rect.Height<=0) return;
                using(var grad=new LinearGradientBrush(rect,Color.FromArgb(20,30,48),Color.FromArgb(36,54,86),LinearGradientMode.Horizontal))
                    g.FillRectangle(grad,rect);
                using(Brush accentBar=new SolidBrush(Color.FromArgb(224,159,62)))
                    g.FillRectangle(accentBar,0,rect.Height-2,rect.Width,2);
                // Subtle two-disc Othello emblem in the left padding area.
                float cy=rect.Height/2f-1f;
                using(Brush bFill=new SolidBrush(Color.FromArgb(16,22,32)))
                using(Pen bRim=new Pen(Color.FromArgb(224,168,84),1.4f))
                using(Brush wFill=new SolidBrush(Color.FromArgb(248,250,252)))
                using(Pen wRim=new Pen(Color.FromArgb(20,30,48),1.4f)) {
                    g.FillEllipse(bFill,14,cy-12,20,20);g.DrawEllipse(bRim,14,cy-12,20,20);
                    g.FillEllipse(wFill,25,cy-6,20,20);g.DrawEllipse(wRim,25,cy-6,20,20);
                }
            };
            title.Controls.Add(new Label { Text="智能黑白棋对弈系统",Dock=DockStyle.Fill,BackColor=Color.Transparent,
                TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font.FontFamily,19,FontStyle.Bold),
                ForeColor=Color.White },0,0);
            var headerDetails=Grid(1,28,0);
            headerDetails.BackColor=Color.Transparent;
            headerDetails.Padding=new Padding(8,4,0,4);
            connection.Dock=DockStyle.Fill;
            connection.Font=new Font(Font.FontFamily,9.5f,FontStyle.Bold);
            connection.TextAlign=ContentAlignment.MiddleRight;
            connection.Margin=Padding.Empty;
            headerDetails.Controls.Add(connection,0,0);
            var members=Grid(2,0);
            members.BackColor=Color.Transparent;
            members.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,96);
            var membersLabel=Label("团队姓名");
            membersLabel.BackColor=Color.Transparent;
            membersLabel.ForeColor=Color.White;
            membersLabel.Font=new Font(Font.FontFamily,12.5f,FontStyle.Bold);
            membersLabel.Margin=new Padding(0,0,6,0);
            projectMembers.Dock=DockStyle.Fill;
            projectMembers.Margin=new Padding(0,3,0,3);
            projectMembers.BorderStyle=BorderStyle.FixedSingle;
            projectMembers.BackColor=Color.FromArgb(255,250,242);
            projectMembers.ForeColor=Ink;
            projectMembers.Font=new Font(Font.FontFamily,14.5f,FontStyle.Bold);
            projectMembers.HandleCreated+=delegate { SendMessage(projectMembers.Handle,0x1501,IntPtr.Zero,"输入成员姓名…"); };
            projectMembers.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true;SaveTeam();board.Focus(); }
            };
            projectMembers.Validated+=delegate { SaveTeam(); };
            tips.SetToolTip(projectMembers,"填写小组成员姓名，按 Enter 或离开输入框保存到本机");
            members.Controls.Add(membersLabel,0,0);members.Controls.Add(projectMembers,1,0);
            headerDetails.Controls.Add(members,0,1);
            title.Controls.Add(headerDetails,1,0);
            layout.Controls.Add(title,0,0);

            layout.Controls.Add(BuildConnectionControls(layout.RowStyles[1]),0,1);
            layout.Controls.Add(BuildNavigation(),0,2);
            var workspace=new Panel { Dock=DockStyle.Fill,Margin=Padding.Empty };
            layout.Controls.Add(workspace,0,3);
            menuPage=BuildMenu();
            matchPage=BuildMatchPage();
            settingsPage=BuildSettingsPage();
            guidePage=BuildButtonGuide();
            workspace.Controls.Add(menuPage);
            workspace.Controls.Add(matchPage);
            workspace.Controls.Add(settingsPage);
            workspace.Controls.Add(archivePage);
            workspace.Controls.Add(guidePage);
            ShowPage(menuPage);
        }
        Control BuildNavigation() {
            var navigation=Grid(5,0);
            navigation.Margin=new Padding(0,0,0,6);
            navHome.Navigation=NavigationIcon.Home;navMatch.Navigation=NavigationIcon.Board;
            navReplay.Navigation=NavigationIcon.Replay;navSettings.Navigation=NavigationIcon.Settings;
            Button(navHome,"主菜单",delegate { ShowPage(menuPage); });
            Button(navMatch,"当前对局",delegate {
                if(currentPage==matchPage) return;
                modeSelectionPending=false;
                ShowPage(matchPage);
                Render();
            });
            Button(navReplay,"回放与排行",delegate { Safe(OpenArchive); });
            Button(navSettings,"设置",delegate { Safe(OpenSettings); });
            navGuide.Navigation=NavigationIcon.Guide;
            Button(navGuide,"按钮说明",delegate { OpenButtonGuide(); });
            navigation.Font=new Font(Font.FontFamily,11.5f);
            navigation.Controls.AddRange(new Control[]{navHome,navMatch,navReplay,navSettings,navGuide});
            return navigation;
        }
        Control BuildMatchPage() {
            var page=Grid(3,0);
            page.Name="matchPage";
            page.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,128);
            page.ColumnStyles[2]=new ColumnStyle(SizeType.Absolute,356);
            page.Controls.Add(BuildGameControls(),0,0);
            var boardArea=Grid(1,38,0,30);
            boardArea.Margin=new Padding(0,0,8,0);
            boardArea.BackColor=board.BackColor;
            board.Dock=DockStyle.Fill;board.Margin=Padding.Empty;
            var caption=Grid(2,0);
            caption.Padding=new Padding(13,3,13,0);
            caption.ColumnStyles[0].Width=40;caption.ColumnStyles[1].Width=60;
            pageTitle.Name="pageTitle";
            pageTitle.Font=new Font("STZhongsong",16,FontStyle.Bold);
            pageTitle.ForeColor=Color.White;
            pageDetail.ForeColor=Color.FromArgb(203,213,225);
            pageDetail.AutoEllipsis=true;
            pageDetail.TextAlign=ContentAlignment.MiddleRight;
            caption.Controls.Add(pageTitle,0,0);caption.Controls.Add(pageDetail,1,0);
            boardArea.Controls.Add(caption,0,0);
            boardArea.Controls.Add(board,0,1);
            boardHint.Dock=DockStyle.Fill;boardHint.Margin=new Padding(1,0,1,1);boardHint.TextAlign=ContentAlignment.MiddleCenter;
            boardHint.BackColor=Color.FromArgb(20,28,44);
            boardHint.ForeColor=Color.FromArgb(203,213,225);
            boardArea.Controls.Add(boardHint,0,2);
            tips.SetToolTip(boardHint,"单击选格，双击或 Enter 落子，方向键移动，Ctrl+Z 悔棋");
            page.Controls.Add(boardArea,1,0);
            page.Controls.Add(BuildSidebar(),2,0);
            return page;
        }
        Control BuildMenu() {
            var page=Grid(1,61,0);
            page.Name="menuPage";
            page.Padding=new Padding(4,0,4,3);
            var menuHeader=Grid(2,0);
            menuHeader.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,224);
            var heading=Label("选择对弈模式");
            heading.Font=new Font("STZhongsong",24,FontStyle.Bold);
            heading.ForeColor=Color.Black;
            heading.Padding=new Padding(4,0,0,0);
            var records=new UiButton { Name="openReplay",TextColor=Color.Black };
            Button(records,"棋谱回放与 AI 分析",delegate { Safe(OpenArchive); });
            records.Margin=new Padding(4,9,0,9);
            menuHeader.Controls.Add(heading,0,0);
            menuHeader.Controls.Add(records,1,0);
            page.Controls.Add(menuHeader,0,0);
            var modes=Grid(2,0,0,0);
            modes.ColumnStyles[0].Width=44;
            modes.ColumnStyles[1].Width=56;
            for(int i=0;i<modeEntries.Length;i++) {
                int choice=i;
                var entry=new ModeCard(i,ModeTitles[i],ModeDetails[i]);
                modeEntries[i]=entry;
                entry.Click+=delegate { EnterMode(choice); };
                modes.Controls.Add(entry,i==0?0:1,i==0?0:i-1);
                if(i==0) modes.SetRowSpan(entry,3);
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
            settings.ColumnStyles[0].Width=51;settings.ColumnStyles[1].Width=49;
            var ai=Card(Grid(1,42,30,34,46,34,30,44,0));
            ai.Margin=new Padding(0,0,10,8);
            ai.Padding=new Padding(15,8,15,8);
            var aiHeading=Label("AI 对弈");
            aiHeading.Font=new Font(Font.FontFamily,14,FontStyle.Bold);
            var pickEngine=new UiButton();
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
            var right=Grid(1,0,96);
            right.Margin=new Padding(0,0,0,8);
            right.Controls.Add(BuildMusicSettings(),0,0);
            var clocks=Card(Grid(2,34,0));
            clocks.Padding=new Padding(15,4,15,4);
            clocks.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,88);
            var timeHeading=Label(GameArchive.ModeName(GameMode.Timed));
            timeHeading.Font=new Font(Font.FontFamily,14,FontStyle.Bold);
            clocks.Controls.Add(timeHeading,0,0);
            clocks.SetColumnSpan(timeHeading,2);
            clocks.Controls.Add(Label("新局每方默认时长（秒）"),0,1);
            preferredSeconds.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            clocks.Controls.Add(preferredSeconds,1,1);
            right.Controls.Add(clocks,0,1);
            settings.Controls.Add(right,1,0);
            page.Controls.Add(settings,0,1);
            var actions=Grid(4,0);
            var apply=new UiButton();
            Button(apply,"应用设置",delegate { Safe(ApplySettings); },true);
            actions.Controls.Add(apply,3,0);
            page.Controls.Add(actions,0,2);
            return page;
        }
        Control BuildMusicSettings() {
            var card=Card(Grid(1,52,36,49,0));
            card.Padding=new Padding(16,6,16,6);
            card.Margin=new Padding(0,0,0,8);
            var header=Grid(2,0);
            header.BackColor=Color.FromArgb(29,43,65);
            header.Padding=new Padding(58,0,9,0);
            header.Paint+=delegate(object sender,PaintEventArgs e) {
                var graphics=e.Graphics;
                graphics.SmoothingMode=SmoothingMode.AntiAlias;
                int y=(header.ClientSize.Height-36)/2;
                using(var disc=new SolidBrush(Color.FromArgb(12,21,36)))
                using(var groove=new Pen(Color.FromArgb(86,104,126)))
                using(var center=new SolidBrush(Color.FromArgb(231,182,117))) {
                    graphics.FillEllipse(disc,12,y,36,36);
                    for(int inset=0;inset<=8;inset+=4)
                        graphics.DrawEllipse(groove,12+inset,y+inset,36-2*inset,36-2*inset);
                    graphics.FillEllipse(center,25,y+13,10,10);
                    graphics.FillEllipse(disc,29,y+17,2,2);
                }
            };
            header.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,116);
            var title=Label("背景音乐");
            title.ForeColor=Color.White;
            title.Font=new Font(Font.FontFamily,15,FontStyle.Bold);
            header.Controls.Add(title,0,0);
            musicToggle.Margin=new Padding(4,8,0,8);
            header.Controls.Add(musicToggle,1,0);
            card.Controls.Add(header,0,0);
            musicStatus.Name="musicStatus";
            musicStatus.AutoEllipsis=true;
            musicStatus.BackColor=Tint;
            musicStatus.Padding=new Padding(9,0,6,0);
            musicStatus.Margin=new Padding(0,1,0,2);
            card.Controls.Add(musicStatus,0,1);
            var picker=Grid(3,0);
            picker.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,46);
            picker.ColumnStyles[2]=new ColumnStyle(SizeType.Absolute,88);
            picker.Controls.Add(Label("曲目"),0,0);
            Combo(musicTrack,BackgroundMusic.TrackNames,music.TrackIndex);
            musicTrack.Dock=DockStyle.None;
            musicTrack.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            picker.Controls.Add(musicTrack,1,0);
            var next=new UiButton { Name="musicNext",AccessibleName="下一首背景音乐" };
            Button(next,"下一首",delegate { music.SelectTrack((music.TrackIndex+1)%musicTrack.Items.Count); RefreshMusicControls(); });
            next.Margin=new Padding(6,7,0,6);
            picker.Controls.Add(next,2,0);
            card.Controls.Add(picker,0,2);
            RefreshMusicControls();
            musicToggle.CheckedChanged+=delegate {
                if(updatingMusicControls) return;
                music.SetEnabled(musicToggle.Checked);
                RefreshMusicControls();
            };
            musicTrack.SelectedIndexChanged+=delegate {
                if(updatingMusicControls || musicTrack.SelectedIndex<0) return;
                music.SelectTrack(musicTrack.SelectedIndex);
                RefreshMusicControls();
            };
            return card;
        }
        void RefreshMusicControls() {
            updatingMusicControls=true;
            try {
                musicToggle.Checked=music.Enabled;
                musicToggle.Text=music.Enabled?"关闭音乐":"开启音乐";
                musicTrack.SelectedIndex=music.TrackIndex;
                musicStatus.Text=music.Status;
            } finally { updatingMusicControls=false; }
        }
        void MusicStateChanged(object sender,EventArgs e) {
            if(!IsHandleCreated || Disposing || IsDisposed) return;
            if(InvokeRequired) {
                try { BeginInvoke(new MethodInvoker(RefreshMusicControls)); }
                catch(InvalidOperationException) { /* The LabVIEW host released the front panel. */ }
                return;
            }
            RefreshMusicControls();
        }
        void ShowPage(Control page) {
            currentPage=page;
            menuPage.Visible=page==menuPage;
            matchPage.Visible=page==matchPage;
            settingsPage.Visible=page==settingsPage;
            archivePage.Visible=page==archivePage;
            guidePage.Visible=page==guidePage;
            page.BringToFront();
            UpdateNavigation();
        }
        void UpdateNavigation() {
            navMatch.Enabled=navReplay.Enabled=navSettings.Enabled=navGuide.Enabled=active;
            bool inMenu=currentPage==menuPage;
            navHome.TextColor=navMatch.TextColor=navReplay.TextColor=navSettings.TextColor=navGuide.TextColor=inMenu?Color.Black:Color.Empty;
            HighlightNavigation(navHome,inMenu);
            HighlightNavigation(navMatch,currentPage==matchPage);
            HighlightNavigation(navReplay,currentPage==archivePage);
            HighlightNavigation(navSettings,currentPage==settingsPage);
            HighlightNavigation(navGuide,currentPage==guidePage);
        }
        void EnterMode(int choice) {
            if(!active) return;
            if(mode.SelectedIndex==0) {
                Safe(delegate { ActivateOfflineMode(choice,false); });
                if(offlineMode==choice) {
                    ShowPage(matchPage);
                    FocusBoard();
                }
                return;
            }
            queuedSerialMode=choice;
            modeSelectionPending=true;
            gameMode.SelectedIndex=choice;
            ShowPage(matchPage);
            if(!session.Connected && !connecting) OnConnect(this,EventArgs.Empty);
            else StartQueuedSerialMode();
            Render();
        }
        void ActivateOfflineMode(int choice,bool resetCurrent) {
            int seconds=selectingAiLevel?savedSeconds:(int)limit.Value;
            if(offlineMode==choice) {
                if(resetCurrent) {
                    StopEgaroucid();
                    session.Control(GameControl.Mode,BoardMode(choice),seconds);
                }
                modeSelectionPending=false;
                return;
            }
            var next=offlineGames[choice];
            if(next==null) {
                next=new OfflineGame();
                try {
                    next.Open();
                    if(choice!=0) next.Session.Control(GameControl.Mode,BoardMode(choice),seconds);
                } catch {
                    next.Dispose();
                    throw;
                }
                var observed=next.Session;
                observed.Changed+=delegate { if(session==observed) { Render();ScheduleChallengeDemoTick(); } };
                offlineGames[choice]=next;
                offlineRecorders[choice]=archive.NewRecorder();
            }
            if(offlineMode>=0) {
                var previous=offlineGames[offlineMode];
                previous.Row=(int)row.Value;
                previous.Column=(int)col.Value;
                previous.Device.SetActive(false);
            }
            next.Device.SetActive(true);
            CancelChallengeDemo(null);
            StopEgaroucid();
            oddsPosition=oddsPending=null;
            board.LastMove=-1;
            board.Board=null;
            offlineMode=choice;
            session=next.Session;
            recorder=offlineRecorders[choice];
            row.Value=next.Row;
            col.Value=next.Column;
            modeSelectionPending=false;
            Render();
        }
        static GameMode BoardMode(int choice) {
            return choice==EgaroucidModeIndex?GameMode.ExternalAi:(GameMode)choice;
        }
        void StartQueuedSerialMode() {
            if(serialModeInFlight && !serialSession.Waiting) {
                serialModeInFlight=false;
                if(!queuedSerialMode.HasValue) modeSelectionPending=false;
                Render();
            }
            if(!queuedSerialMode.HasValue || session!=serialSession || !session.Synchronized ||
                session.Waiting || session.State.Standby) return;
            int choice=queuedSerialMode.Value;
            queuedSerialMode=null;
            var state=session.State;
            bool alreadyActive=InEgaroucidMode(state)?choice==EgaroucidModeIndex:
                state.Match!=null && state.Match.ActiveMode==BoardMode(choice);
            if(alreadyActive) {
                modeSelectionPending=false;
                Render();
                return;
            }
            serialModeInFlight=true;
            Safe(delegate { ApplySerialMode(choice); });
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
            RefreshMusicControls();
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
        Control BuildConnectionControls(RowStyle connectionRow) {
            var serial=Card(Grid(1,0,1));
            serial.Padding=new Padding(9,4,9,4);
            serial.Margin=new Padding(0,0,0,6);
            var bar=Grid(2,0);
            bar.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,382);
            var fields=Grid(4,0);
            fields.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,74);
            fields.ColumnStyles[2]=new ColumnStyle(SizeType.Absolute,83);
            var parameters=Grid(8,0);
            var showParameters=new UiButton { Name="serialParameters" };
            bool expanded=false;
            Action<bool> expand=delegate(bool show) {
                expanded=show;
                parameters.Visible=show;
                serial.RowStyles[1].Height=show?36:0;
                connectionRow.Height=show?96:60;
                showParameters.Text=show?"收起参数":"串口参数";
                showParameters.ButtonTone=show?Tone.Selected:Tone.Normal;
            };
            Combo(mode,new[]{"离线模拟","真实串口"},0);
            mode.SelectedIndexChanged+=delegate {
                if(mode.SelectedIndex==1) Safe(RefreshPorts);
                else { expand(false);Render(); }
            };
            Combo(baud,new[]{"9600","19200","38400","57600","115200","230400"},4);
            Combo(bits,new[]{"5","6","7","8"},3);Combo(parity,new[]{"None","Odd","Even","Mark","Space"},0);
            Combo(stops,new[]{"1","1.5","2"},0);
            ports.DropDownStyle=ComboBoxStyle.DropDown;ports.DropDown+=delegate { Safe(RefreshPorts); };
            SourceField(fields,0,Label("连接方式"),mode);
            SourceField(fields,2,serialLabels[0],ports);
            var inputs=new[]{baud,bits,parity,stops};
            for(int i=0;i<inputs.Length;i++) {
                parameters.ColumnStyles[i*2]=new ColumnStyle(SizeType.Absolute,i==0?92:68);
                SourceField(parameters,i*2,serialLabels[i+1],inputs[i]);
            }
            var actions=Grid(4,0);
            Button(showParameters,"串口参数",delegate { expand(!expanded); },"查看或收起波特率、数据位、校验和停止位");
            Button(connect,"连接",OnConnect,"按所选连接方式建立会话（离线模拟或真实串口）",Tone.Primary);
            Button(disconnect,"断开",delegate { Disconnect(); },"断开当前会话，棋盘随之清空",Tone.Danger);
            Button(refresh,"刷新棋盘",delegate { Safe(delegate {
                failedAiPosition=submittedPosition=null;
                analyzedPosition=null;
                session.Refresh();
            }); },"重新读取下位机棋盘；棋盘待同步或板卡重启后使用");
            actions.Controls.AddRange(new Control[]{showParameters,connect,disconnect,refresh});
            bar.Controls.Add(fields,0,0);bar.Controls.Add(actions,1,0);
            serial.Controls.Add(bar,0,0);serial.Controls.Add(parameters,0,1);
            expand(false);
            return serial;
        }
        static void SourceField(TableLayoutPanel grid,int column,Label caption,Control input) {
            caption.Margin=new Padding(5,0,2,0);
            grid.Controls.Add(caption,column,0);
            input.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            input.Margin=new Padding(3,0,8,0);
            grid.Controls.Add(input,column+1,0);
        }
        Control BuildSidebar() {
            var sidebar=Card(Grid(1,30,36,56,28,0,48,0,80,0,42,0,42));
            sidebar.RowStyles[2]=scoreRow;
            sidebar.RowStyles[4]=new RowStyle(SizeType.Percent,18);
            sidebar.RowStyles[6]=new RowStyle(SizeType.Percent,16);
            sidebar.RowStyles[8]=new RowStyle(SizeType.Percent,16);
            sidebar.RowStyles[10]=new RowStyle(SizeType.Percent,50);
            sidebar.Padding=new Padding(14,5,14,5);

            turn.Dock=DockStyle.Fill;
            turn.TextAlign=ContentAlignment.MiddleLeft;
            turn.Font=new Font(Font.FontFamily,16.5f,FontStyle.Bold);
            sidebar.Controls.Add(turn,0,0);

            var pieces=Grid(2,0);
            blackCount.BackColor=Warm;whiteCount.BackColor=Cool;
            blackCount.Dock=whiteCount.Dock=DockStyle.Fill;
            blackCount.Margin=new Padding(0,0,4,0);whiteCount.Margin=new Padding(4,0,0,0);
            blackCount.TextAlign=whiteCount.TextAlign=ContentAlignment.MiddleCenter;
            blackCount.Font=whiteCount.Font=new Font(Font.FontFamily,12.5f,FontStyle.Bold);
            pieces.Controls.Add(blackCount,0,0);pieces.Controls.Add(whiteCount,1,0);
            sidebar.Controls.Add(pieces,0,1);

            scoring.Dock=DockStyle.Fill;
            scoring.Margin=Padding.Empty;
            scoring.BackColor=Tint;scoring.ForeColor=Ink;
            scoring.Font=new Font(Font.FontFamily,10.5f);
            scoring.Padding=new Padding(6,1,6,1);
            scoring.TextAlign=ContentAlignment.MiddleLeft;
            clock.Dock=DockStyle.Fill;clock.BackColor=Tint;clock.ForeColor=Ink;
            clock.Font=new Font(Font.FontFamily,11.5f,FontStyle.Bold);
            clock.Padding=new Padding(6,0,6,0);clock.TextAlign=ContentAlignment.MiddleLeft;
            aiOutlook.Dock=aiRates.Dock=DockStyle.Fill;
            aiOutlook.Padding=aiRates.Padding=new Padding(6,0,6,0);
            aiOutlook.Margin=aiRates.Margin=Padding.Empty;
            aiOutlook.TextAlign=aiRates.TextAlign=ContentAlignment.MiddleLeft;
            aiOutlook.BackColor=Tint;aiOutlook.ForeColor=Ink;aiOutlook.Font=new Font(Font.FontFamily,10f);
            aiRates.BackColor=Cool;aiRates.ForeColor=Ink;aiRates.Font=new Font(Font.FontFamily,9.75f);
            aiOutlook.AutoEllipsis=aiRates.AutoEllipsis=true;
            aiOutlook.Visible=aiRates.Visible=false;
            var scores=new SectionBox(Tint,CardEdge,1,0,0,0,0);
            scores.Padding=new Padding(4,3,4,3);scores.Margin=new Padding(0,2,0,2);
            scores.RowStyles[0]=clockRow;
            scores.RowStyles[2]=aiOutlookRow;scores.RowStyles[3]=aiRatesRow;
            scores.Controls.Add(clock,0,0);scores.Controls.Add(scoring,0,1);
            var ratesBox=Grid(1,0,0);
            ratesBox.BackColor=Cool;
            ratesBox.RowStyles[1]=oddsMeterRow;
            oddsMeter.Visible=false;
            ratesBox.Controls.Add(aiRates,0,0);
            ratesBox.Controls.Add(oddsMeter,0,1);
            scores.Controls.Add(aiOutlook,0,2);scores.Controls.Add(ratesBox,0,3);
            sidebar.Controls.Add(scores,0,2);

            status.Dock=DockStyle.Fill;
            status.Font=new Font(Font.FontFamily,10.5f);
            status.Margin=new Padding(0,1,0,1);
            var statusArea=Grid(2,0);
            statusArea.ColumnStyles[1]=retryAiColumn;
            statusArea.Controls.Add(status,0,0);
            Button(retryAi,"重试 AI",delegate { RetryAiMove(); },"让 AI 重新计算当前已同步的棋盘",Tone.Primary);
            retryAi.Font=new Font(Font.FontFamily,10.5f,FontStyle.Bold);
            retryAi.Visible=false;
            statusArea.Controls.Add(retryAi,1,0);
            sidebar.Controls.Add(statusArea,0,3);

            sidebar.Controls.Add(new Hairline(),0,4);

            var settings=modeFields;
            settings.ColumnStyles[0].Width=48;
            settings.ColumnStyles[1].Width=21;
            settings.ColumnStyles[2].Width=31;
            Combo(gameMode,new[]{"普通","闯关",GameArchive.ModeName(GameMode.Timed),GameArchive.ModeName(GameMode.ExternalAi)},0);
            gameMode.Font=new Font(Font.FontFamily,11f);
            limit.Font=new Font(Font.FontFamily,11f);
            gameMode.SelectedIndexChanged+=delegate {
                if(!selectingFromBoard) modeSelectionPending=true;
                UpdateModeInput();
                if(!selectingFromBoard) Render();
            };
            var modeCaption=Label("新局模式");
            modeCaption.Font=limitLabel.Font=new Font(Font.FontFamily,10f,FontStyle.Bold);
            AddField(settings,0,modeCaption,gameMode);
            modeCaption.Margin=new Padding(0,0,4,0);
            gameMode.Margin=new Padding(0,1,4,1);
            AddField(settings,1,limitLabel,limit);
            Button(applyMode,"开新局",delegate { Safe(ApplyMode);FocusBoard(); },"按选定模式和参数开始或进入该模式");
            applyMode.Font=new Font(Font.FontFamily,12f,FontStyle.Bold);
            applyMode.Margin=new Padding(4,2,0,1);
            settings.Controls.Add(applyMode,2,0);
            settings.SetRowSpan(applyMode,2);
            UpdateModeInput();
            sidebar.Controls.Add(settings,0,5);

            var moveCard=new SectionBox(Color.FromArgb(245,249,255),Color.FromArgb(207,222,242),1,28,45);
            moveCard.Padding=new Padding(8,3,8,4);
            var coords=Grid(5,0);
            coords.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,30);
            coords.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,50);
            coords.ColumnStyles[2]=new ColumnStyle(SizeType.Absolute,14);
            coords.ColumnStyles[3]=new ColumnStyle(SizeType.Absolute,58);
            coords.ColumnStyles[4]=new ColumnStyle(SizeType.Percent,50);
            var rowCaption=Label("行");
            rowCaption.Font=colLabel.Font=new Font(Font.FontFamily,11f,FontStyle.Bold);
            rowCaption.Margin=colLabel.Margin=new Padding(2,0,2,0);
            row.Minimum=col.Minimum=1;row.Maximum=col.Maximum=8;row.Value=3;col.Value=4;
            row.Font=col.Font=new Font(Font.FontFamily,11.5f,FontStyle.Bold);
            row.TextAlign=col.TextAlign=HorizontalAlignment.Center;
            row.Anchor=col.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            row.Margin=col.Margin=new Padding(2,0,2,0);
            row.ValueChanged+=delegate { board.Row=(int)row.Value-1;board.Invalidate();UpdateBoardHint(); };
            col.ValueChanged+=delegate { board.Column=(int)col.Value-1;board.Invalidate();UpdateBoardHint(); };
            board.Selected+=delegate(int r,int c) { row.Value=r+1;col.Value=c+1; };
            coords.Controls.Add(rowCaption,0,0);coords.Controls.Add(row,1,0);
            coords.Controls.Add(colLabel,3,0);coords.Controls.Add(col,4,0);
            var moveButtons=Grid(2,0);
            moveButtons.ColumnStyles[0]=new ColumnStyle(SizeType.Percent,63);
            moveButtons.ColumnStyles[1]=new ColumnStyle(SizeType.Percent,37);
            Button(move,"确认落子",delegate { CancelChallengeDemo(null);Safe(delegate { session.Move((int)row.Value-1,(int)col.Value-1); });FocusBoard(); },
                "在选中格落子（Enter，或直接双击棋盘格）",Tone.Primary);
            Button(undo,"悔棋",delegate { Command(GameControl.Undo);FocusBoard(); },"撤销上一步；人机对局撤销一组应手（Ctrl+Z）");
            move.Font=new Font(Font.FontFamily,13.5f,FontStyle.Bold);
            move.Margin=new Padding(0,3,5,0);
            undo.Font=new Font(Font.FontFamily,12.5f,FontStyle.Bold);
            undo.Margin=new Padding(5,3,0,0);
            moveButtons.Controls.Add(move,0,0);moveButtons.Controls.Add(undo,1,0);
            moveCard.Controls.Add(coords,0,0);moveCard.Controls.Add(moveButtons,0,1);
            sidebar.Controls.Add(moveCard,0,7);

            var editTools=new SectionBox(Tint,CardEdge,3,0);
            editTools.Padding=new Padding(6,3,6,3);
            editTools.ColumnStyles[0]=new ColumnStyle(SizeType.Absolute,104);
            editTools.ColumnStyles[1]=new ColumnStyle(SizeType.Absolute,80);
            Button(toggleEdit,"开启编辑",delegate { Command(GameControl.Edit);FocusBoard(); },"进入或退出棋盘编辑；编辑期间双方计时冻结");
            toggleEdit.Font=new Font(Font.FontFamily,11f,FontStyle.Bold);
            toggleEdit.Margin=new Padding(0,0,4,0);
            Combo(piece,new[]{"空格","黑棋","白棋"},1);
            piece.Font=new Font(Font.FontFamily,11f);
            piece.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            piece.Margin=new Padding(2,0,4,0);
            tips.SetToolTip(piece,"编辑时写入选中格的内容");
            Button(editCell,"编辑选中格",delegate { Safe(delegate { session.Edit((int)row.Value-1,(int)col.Value-1,piece.SelectedIndex); });FocusBoard(); },
                "把选中格改为左侧所选内容（编辑时 Enter 或双击同样生效）",Tone.Warm);
            editCell.Font=new Font(Font.FontFamily,11f,FontStyle.Bold);
            editCell.Margin=new Padding(2,0,0,0);
            editTools.Controls.Add(toggleEdit,0,0);editTools.Controls.Add(piece,1,0);
            editTools.Controls.Add(editCell,2,0);
            sidebar.Controls.Add(editTools,0,9);

            board.KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.KeyData==Keys.Enter) (editCell.Enabled?editCell:move).PerformClick();
                else if(e.KeyData==(Keys.Control|Keys.Z)) undo.PerformClick();
                else return;
                e.SuppressKeyPress=true;
            };
            board.Activated+=delegate { (editCell.Enabled?editCell:move).PerformClick(); };

            sidebar.Controls.Add(new Hairline(true),0,10);

            Button(finish,"结束上位机",delegate { Shutdown(); },"断开会话并让 Main.vi 退出循环",Tone.Danger);
            finish.Font=new Font(Font.FontFamily,12f,FontStyle.Bold);
            finish.Margin=new Padding(0,1,0,0);
            sidebar.Controls.Add(finish,0,11);
            UpdateBoardHint();
            return sidebar;
        }
        void UpdateBoardHint() {
            char colChar=(char)('A'+(int)col.Value-1);
            colLabel.Text="列 ("+colChar+")";
            string square=colChar.ToString()+(int)row.Value;
            if(board.Board==null)
                boardHint.Text="连接后即可落子   ·   双击棋格或按 Enter 确认";
            else if(editCell.Enabled)
                boardHint.Text="编辑 "+square+"   ·   双击或按 Enter 写入所选棋子";
            else if(move.Enabled) {
                int legal=BoardView.CountLegalMoves(board.Board);
                boardHint.Text="已选 "+square+"   ·   "+legal+" 个可落点   ·   双击或按 Enter 落子";
            } else
                boardHint.Text="已选 "+square+"   ·   方向键移动   Enter 确认   Ctrl+Z 悔棋";
        }
        Control BuildGameControls() {
            var actions=Card(Grid(1,44,44,44,44,44,44,0,44,44,0));
            actions.RowStyles[5]=switchSideRow;
            actions.RowStyles[6]=liveOddsRow;
            actions.RowStyles[7]=demoWinRow;
            actions.RowStyles[8]=demoOverRow;
            actions.Margin=new Padding(0,0,7,0);
            actions.Padding=new Padding(3,5,3,4);
            Button(startGame,"开始",delegate { Command(GameControl.Start);FocusBoard(); },"上一局结束后开始新一局",Tone.Primary);
            Button(pauseGame,"暂停",delegate { Command(GameControl.Pause); },"暂停对局并冻结计时");
            Button(resumeGame,"继续",delegate { Command(GameControl.Resume);FocusBoard(); },"从暂停处继续对局",Tone.Primary);
            Button(endGame,"结束对局",delegate { Command(GameControl.End); },"立即结束当前对局",Tone.Danger);
            Button(restartGame,"重开本局",delegate { Command(GameControl.Restart);FocusBoard(); },"按当前模式从开局重新开始");
            Button(switchSide,"执白开局",delegate { Safe(SwitchPlayerSide);FocusBoard(); },"选择执棋颜色并开局，黑棋先走");
            tips.SetToolTip(liveOdds,"AI 对弈时显示或隐藏实时胜率估计");
            liveOdds.CheckedChanged+=delegate {
                liveOdds.Text=liveOdds.Checked?"隐藏胜率":"显示胜率";
                Render(); TickLiveOdds();
            };
            Button(demoWin,"演示 WIN",delegate { ToggleChallengeDemo(ChallengeDemoKind.Win); },
                "自动进行 4 关纯合法闯关对局，累计恰好 188 分以驱动下位机显示 WIN");
            Button(demoOver,"演示 OVER",delegate { ToggleChallengeDemo(ChallengeDemoKind.Over); },
                "自动进行 2 关纯合法连败对局，以驱动下位机显示 OVER");
            actions.Controls.Add(startGame,0,0);
            actions.Controls.Add(pauseGame,0,1);
            actions.Controls.Add(resumeGame,0,2);
            actions.Controls.Add(restartGame,0,3);
            actions.Controls.Add(endGame,0,4);
            actions.Controls.Add(switchSide,0,5);
            actions.Controls.Add(liveOdds,0,6);
            actions.Controls.Add(demoWin,0,7);
            actions.Controls.Add(demoOver,0,8);
            actions.Font=new Font(Font.FontFamily,11.5f);
            return actions;
        }
        void UpdateModeInput() {
            bool useLevel=gameMode.SelectedIndex==EgaroucidModeIndex;
            bool showLimit=useLevel||gameMode.SelectedIndex==2;
            limit.Visible=limitLabel.Visible=showLimit;
            modeFields.ColumnStyles[0].Width=showLimit?48:69;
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
            CancelChallengeDemo(null);
            int choice=gameMode.SelectedIndex;
            if(mode.SelectedIndex==0) {
                if(choice==EgaroucidModeIndex) new EgaroucidEngine(ReadEgaroucidPath(),(int)limit.Value);
                ActivateOfflineMode(choice,true);
            }
            else ApplySerialMode(choice);
        }
        void SwitchPlayerSide() {
            CancelChallengeDemo(null);
            var state=session.State;
            if(!switchSide.Enabled || state==null) return;
            int side=3-state.PlayerSide;
            if(state.Match.Phase!=GamePhase.Finished &&
                (state.Match.CanUndo || state.Match.Edited || state.Match.TotalScore>0)) {
                string prompt="切换为执"+(side==2?"白":"黑")+"会开新局，正在进行的棋局会存为未完成。";
                if(state.Match.Mode==GameMode.Challenge) prompt+="闯关从第 1 关重新开始。";
                if(MessageBox.Show(this,prompt,"确认切换执棋颜色",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            }
            StopEgaroucid();
            oddsPosition=oddsPending=null;
            session.StartWithSide(side);
        }
        void ApplySerialMode(int choice) {
            if(choice!=EgaroucidModeIndex) {
                StopEgaroucid();
                session.Control(GameControl.Mode,BoardMode(choice),selectingAiLevel?savedSeconds:(int)limit.Value);
                return;
            }
            var engine=new EgaroucidEngine(ReadEgaroucidPath(),(int)limit.Value);
            var before=session.State;
            StopEgaroucid();
            if(session.SupportsExternalAi) {
                session.Control(GameControl.Mode,GameMode.ExternalAi,savedSeconds);
            } else {
                requestedLegacyEngine=engine;
                modeBeforeRequest=before;
                try { session.Control(GameControl.Mode,GameMode.Casual,savedSeconds); }
                catch { requestedLegacyEngine=null;modeBeforeRequest=null;throw; }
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
            searchProgress=null;timedRetryShown=false;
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
            aiFailure="EN 未落子。"+reason+" 可点击「重试 AI」。";
            session.Report(aiFailure);
        }
        void RetryAiMove() {
            var state=session.State;
            if(!session.Synchronized || session.Waiting || !EgaroucidTurn(state) ||
                !SamePosition(failedAiPosition,state)) return;
            failedAiPosition=null;
            aiFailure=null;
            TickEgaroucid();
        }
        void ResolveLegacyEngine(BoardState state) {
            if(requestedLegacyEngine==null || session.Waiting) return;
            if(session.Synchronized && Casual(state) && state.Match.Phase==GamePhase.Running &&
                modeBeforeRequest!=null && modeBeforeRequest.Match!=null && state.Match.Round!=modeBeforeRequest.Match.Round)
                legacyEngine=requestedLegacyEngine;
            requestedLegacyEngine=null;
            modeBeforeRequest=null;
        }
        void TickEgaroucid() {
            var state=session.State;
            if(!session.Synchronized) { CancelSearch(); return; }
            if(!Casual(state)) legacyEngine=null;
            bool engineTurn=EgaroucidTurn(state);
            bool canAnalyze=InEgaroucidMode(state) && state.Status==0 && state.Match.Phase==GamePhase.Running;
            if(search!=null && (!canAnalyze || !SamePosition(searchPosition,state))) CancelSearch();
            if(submittedPosition!=null) {
                if(session.Waiting) return;
                bool unconfirmed=engineTurn && SamePosition(submittedPosition,state);
                submittedPosition=null;
                if(unconfirmed) {
                    EgaroucidFailed(state,"棋局未确认 AI 落子。");
                    return;
                }
            }
            if(!canAnalyze || session.Waiting || (engineTurn?SamePosition(failedAiPosition,state):SamePosition(analyzedPosition,state))) return;
            if(search==null) {
                try {
                    var engine=state.Match.Mode==GameMode.ExternalAi?
                        new EgaroucidEngine(ReadEgaroucidPath(),selectingAiLevel?(int)limit.Value:savedLevel):legacyEngine;
                    searchPosition=state;
                    searchCancellation=new CancellationTokenSource();
                    var cancellation=searchCancellation.Token;
                    var progress=new AiSearchProgress();
                    searchProgress=progress;
                    search=Task.Factory.StartNew(()=>engine.Analyze(state,cancellation,engineTurn,()=>progress.Retrying=true),cancellation,
                        TaskCreationOptions.None,TaskScheduler.Default);
                    Render();
                } catch(Exception error) {
                    AnalysisFailed(state,engineTurn,error.Message);
                }
                return;
            }
            if(!search.IsCompleted) {
                if(engineTurn && searchProgress.Retrying && !timedRetryShown) {
                    timedRetryShown=true;
                    Render();
                }
                return;
            }
            var completed=search;
            searchCancellation.Dispose();
            search=null;searchPosition=null;searchCancellation=null;
            searchProgress=null;timedRetryShown=false;
            try {
                var result=completed.GetAwaiter().GetResult();
                analyzedPosition=state;
                blackDiscDifference=result.BlackDiscDifference;
                if(engineTurn) {
                    if(result.UsedFallback) session.Report("EN 原等级搜索超时，本手改用限时搜索。");
                    submittedCell=result.Cell;
                    submittedPosition=state;
                    if(state.ExternalAiTurn) session.EngineMove(result.Cell/8,result.Cell%8);
                    else session.Move(result.Cell/8,result.Cell%8);
                } else Render();
            } catch(Exception error) {
                AnalysisFailed(state,engineTurn,error.Message);
            }
        }
        void AnalysisFailed(BoardState state,bool engineTurn,string reason) {
            if(engineTurn) EgaroucidFailed(state,reason);
            else {
                analyzedPosition=state;
                blackDiscDifference=null;
                Render();
            }
        }
        void Command(GameControl command) {
            CancelChallengeDemo(null);
            Safe(delegate {
                if(offlineMode>=0 && (command==GameControl.Start || command==GameControl.Restart) &&
                    session.State.Match.ActiveMode!=BoardMode(offlineMode)) {
                    session.Control(GameControl.Mode,BoardMode(offlineMode),savedSeconds);
                } else session.Control(command);
            });
        }
        static bool IsInside(Control control,IntPtr hwnd) {
            return hwnd!=IntPtr.Zero && control.IsHandleCreated && (hwnd==control.Handle || IsChild(control.Handle,hwnd));
        }
        bool IsTextInput(IntPtr focus) {
            if(IsInside(projectMembers,focus) || IsInside(ports,focus) || IsInside(limit,focus)) return true;
            return mode.DroppedDown || ports.DroppedDown || baud.DroppedDown || bits.DroppedDown ||
                parity.DroppedDown || stops.DroppedDown || gameMode.DroppedDown || piece.DroppedDown;
        }
        bool CanRouteArrow(IntPtr focus) {
            return !IsInside(row,focus) && !IsInside(col,focus) && !IsInside(mode,focus) && !IsInside(baud,focus) &&
                !IsInside(bits,focus) && !IsInside(parity,focus) && !IsInside(stops,focus) &&
                !IsInside(gameMode,focus) && !IsInside(piece,focus);
        }
        Button FocusedOtherButton(IntPtr focus) {
            if(focus==IntPtr.Zero) return null;
            var button=Control.FromHandle(focus) as Button;
            if(button==null || !button.Enabled || button==move || button==editCell || button==undo) return null;
            return button;
        }
        void FocusBoard() {
            if(!IsDisposed && active && board.CanFocus && !IsTextInput(GetFocus())) board.Focus();
        }
        void TriggerConfirm() {
            if(IsDisposed || !active) return;
            IntPtr focus=GetFocus();
            if(IsInside(row,focus) || IsInside(col,focus)) board.Focus();
            var action=editCell.Enabled?editCell:move;
            if(action.Enabled) action.PerformClick();
        }
        void TriggerUndo() {
            if(IsDisposed || !active || !undo.Enabled) return;
            undo.PerformClick();
        }
        void InstallKeyHook() {
            if(keyHook!=IntPtr.Zero || !IsHandleCreated || IsDisposed) return;
            uint thread=GetWindowThreadProcessId(Handle,IntPtr.Zero);
            if(thread!=0) keyHook=SetWindowsHookEx(WH_GETMESSAGE,keyHookProc,IntPtr.Zero,thread);
        }
        void RemoveKeyHook() {
            if(keyHook==IntPtr.Zero) return;
            UnhookWindowsHookEx(keyHook);
            keyHook=IntPtr.Zero;
        }
        // Intercepts Ctrl+Z, Enter, and board arrows inside GetMessage before LabVIEW's own front-panel shortcuts consume them.
        IntPtr OnGetMessageHook(int code,IntPtr wParam,IntPtr lParam) {
            if(code==0 && wParam.ToInt32()==PM_REMOVE && active && currentPage==matchPage && !IsDisposed && IsHandleCreated && Visible) {
                var msg=(NativeMsg)Marshal.PtrToStructure(lParam,typeof(NativeMsg));
                if(msg.message==WM_KEYDOWN) {
                    IntPtr root=GetAncestor(Handle,GA_ROOT);
                    IntPtr activeWindow=GetActiveWindow();
                    if(activeWindow==IntPtr.Zero) activeWindow=GetForegroundWindow();
                    if(root!=IntPtr.Zero && activeWindow==root && (msg.hwnd==root || IsChild(root,msg.hwnd))) {
                        IntPtr focus=GetFocus();
                        if(!IsTextInput(focus)) {
                            int vk=msg.wParam.ToInt32() & 0xFFFF;
                            bool ctrl=(GetKeyState(VK_CONTROL) & 0x8000)!=0;
                            bool alt=(GetKeyState(VK_MENU) & 0x8000)!=0;
                            bool shift=(GetKeyState(VK_SHIFT) & 0x8000)!=0;
                            bool repeat=(msg.lParam.ToInt64() & 0x40000000L)!=0;
                            if(vk==VK_Z && ctrl && !alt && !shift) {
                                Marshal.WriteInt32(lParam,IntPtr.Size,WM_NULL);
                                if(!repeat) BeginInvoke(new Action(TriggerUndo));
                            } else if(vk==VK_RETURN && !ctrl && !alt && !shift) {
                                var button=FocusedOtherButton(focus);
                                Marshal.WriteInt32(lParam,IntPtr.Size,WM_NULL);
                                if(!repeat) {
                                    if(button!=null) BeginInvoke(new Action(delegate { if(!IsDisposed && button.Enabled) button.PerformClick(); }));
                                    else BeginInvoke(new Action(TriggerConfirm));
                                }
                            } else if(vk>=VK_LEFT && vk<=VK_DOWN && !ctrl && !alt && !shift && CanRouteArrow(focus)) {
                                Marshal.WriteInt32(lParam,IntPtr.Size,WM_NULL);
                                Keys arrow=(Keys)vk;
                                BeginInvoke(new Action(delegate { if(!IsDisposed && active) board.MoveSelection(arrow); }));
                            }
                        }
                    }
                }
            }
            return CallNextHookEx(keyHook,code,wParam,lParam);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
            if(active && currentPage==matchPage && !IsTextInput(GetFocus())) {
                if(keyData==(Keys.Control|Keys.Z)) { TriggerUndo();return true; }
                if(keyData==Keys.Enter) {
                    var button=FocusedOtherButton(GetFocus());
                    if(button!=null) { button.PerformClick();return true; }
                    TriggerConfirm();
                    return true;
                }
                if((keyData==Keys.Up||keyData==Keys.Down||keyData==Keys.Left||keyData==Keys.Right) && CanRouteArrow(GetFocus())) {
                    board.MoveSelection(keyData);
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==WM_GETDLGCODE) { m.Result=(IntPtr)0x0005;return; }
            base.WndProc(ref m);
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            if(active) InstallKeyHook();
        }
        protected override void OnHandleDestroyed(EventArgs e) {
            RemoveKeyHook();
            base.OnHandleDestroyed(e);
        }
        public void Start() {
            stopped=false;
            if(InvokeRequired) { BeginInvoke(new Action(Start)); return; }
            active=true;InstallKeyHook();timer.Start();music.Activate();Render();
        }
        public void Shutdown() {
            stopped=true;
            if(InvokeRequired) { if(IsHandleCreated) BeginInvoke(new Action(Shutdown));return; }
            SaveTeam();
            active=false;RemoveKeyHook();timer.Stop();music.Deactivate();CloseConnections();ShowPage(menuPage);Render();
        }
        void Disconnect() { Safe(CloseConnections); }
        void CloseConnections() {
            CancelChallengeDemo(null);
            connectionAttempt++;
            connecting=false;
            queuedSerialMode=null;
            serialModeInFlight=false;
            modeSelectionPending=false;
            StopEgaroucid();
            session=serialSession;
            recorder=archive;
            offlineMode=-1;
            for(int i=0;i<offlineGames.Length;i++) {
                if(offlineGames[i]!=null) offlineGames[i].Dispose();
                offlineGames[i]=null;
                offlineRecorders[i]=null;
            }
            serialSession.Disconnect();
        }
        void RenderSerial() { if(session==serialSession) { Render();ScheduleChallengeDemoTick(); } }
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
            if(currentPage==menuPage) ShowPage(matchPage);
            if(mode.SelectedIndex==0) {
                Safe(delegate { ActivateOfflineMode(0,false); });
                return;
            }
            try {
                SerialSettings settings=new SerialSettings { Port=ports.Text.Trim(),Baud=int.Parse(baud.Text),DataBits=int.Parse(bits.Text),Parity=(Parity)Enum.Parse(typeof(Parity),parity.Text),StopBits=stops.Text=="1"?StopBits.One:stops.Text=="2"?StopBits.Two:StopBits.OnePointFive };
                settings.Validate();
                var device=serialFactory(settings);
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
            bool white=state.PlayerSide==2;
            return "实时胜率 · "+odds.Total+" 局模拟"+Environment.NewLine+
                "玩家（"+(white?"白":"黑")+"） "+odds.Percent(white?odds.White:odds.Black)+
                "   AI（"+(white?"黑":"白")+"） "+odds.Percent(white?odds.Black:odds.White)+"   平局 "+odds.Percent(odds.Draw);
        }
        void RenderAiSummary(BoardState state,bool aiMode,bool timed) {
            bool showRates=aiMode && liveOdds.Checked;
            bool showMeter=showRates && session.Synchronized && state.Status==0 &&
                SamePosition(oddsPosition,state) && odds!=null;
            int meterHeight=showRates?10:0;
            int height=aiMode?86+meterHeight:timed?62:56;
            if(scoreRow.Height!=height) {
                scoreRow.Height=height;
                aiOutlookRow.Height=aiMode?20:0;
                aiRatesRow.Height=aiMode?34+meterHeight:0;
                aiOutlook.Visible=aiRates.Visible=aiMode;
                oddsMeterRow.Height=meterHeight;
            }
            oddsMeter.UpdateRates(showMeter?odds:null,showMeter&&state.PlayerSide==2);
            oddsMeter.Visible=showMeter;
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
        static int DetectLastMove(BoardState previous,BoardState current) {
            if(previous==null || current==null || current.Standby || current.Revision<=previous.Revision) return -1;
            if(previous.Match!=null && current.Match!=null &&
                (previous.Match.Mode!=current.Match.Mode || previous.Match.Round!=current.Match.Round ||
                 current.Match.Phase==GamePhase.Editing)) return -1;
            int placed=-1;
            for(int i=0;i<64;i++) {
                char before=previous.Cells[i],after=current.Cells[i];
                if(before!='0' && after=='0') return -1;
                if(before=='0' && after!='0') {
                    if(placed>=0) return -1;
                    placed=i;
                }
            }
            return placed;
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
            ResolveLegacyEngine(state);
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
            string detail=!connected?"连接后可开局":state!=null&&state.Standby?"按实体 S4 后自动进入所选模式":
                queuedSerialMode.HasValue||session.Waiting&&modeSelectionPending?"等待板端确认模式":ModeDetails[pageMode];
            if(pageTitle.Text!=title) pageTitle.Text=title;
            if(pageDetail.Text!=detail) pageDetail.Text=detail;
            if(state==null) recorder.ResetConnection();
            string archiveError=null;
            try { recorder.Observe(state,offlineMode>=0,aiMode&&Casual(state),offlineMode<0); }
            catch(IOException error) { archiveError=error.Message; }
            catch(UnauthorizedAccessException error) { archiveError=error.Message; }
            mode.Enabled=!connected&&!connecting&&active;
            ports.Enabled=baud.Enabled=bits.Enabled=parity.Enabled=stops.Enabled=mode.Enabled&&realSerial;
            Color serialCaptionColor=ports.Enabled?Muted:DisabledInk;
            foreach(Label caption in serialLabels) caption.ForeColor=serialCaptionColor;
            connect.Enabled=active&&!connected&&!connecting;disconnect.Enabled=active&&(connected||connecting);refresh.Enabled=active&&connected&&!session.Waiting;
            bool egaroucidTurn=EgaroucidTurn(state);
            move.Enabled=active&&synced&&!session.Waiting&&!legacyTimed&&!ChallengeDemoActive&&state.Status==0&&!state.ComputerTurn&&!egaroucidTurn&&
                (match==null||match.Phase==GamePhase.Running);
            finish.Enabled=active;
            foreach(var entry in modeEntries) entry.Enabled=active;
            if(navReplay.Enabled!=active) UpdateNavigation();
            liveOdds.Enabled=active&&aiMode;
            liveOdds.Visible=pageMode==EgaroucidModeIndex||aiMode;
            int oddsHeight=liveOdds.Visible?46:0;
            if(liveOddsRow.Height!=oddsHeight) liveOddsRow.Height=oddsHeight;
            bool ready=active&&synced&&!session.Waiting&&match!=null&&!state.Standby;
            bool sideMode=match!=null&&(match.Mode==GameMode.Challenge||match.Mode==GameMode.ExternalAi);
            bool playerWhite=state!=null&&state.PlayerSide==2;
            switchSide.Visible=sideMode||pageMode==1||pageMode==EgaroucidModeIndex;
            int sideHeight=switchSide.Visible?44:0;
            if(switchSideRow.Height!=sideHeight) switchSideRow.Height=sideHeight;
            switchSide.Enabled=ready&&sideMode&&match.HasPlayerSide&&!ChallengeDemoActive;
            UpdateChallengeDemoControls(ready,legacyTimed,pageMode!=EgaroucidModeIndex&&!aiMode);
            string sideText=sideMode&&!match.HasPlayerSide?"执白需更新固件":playerWhite?"执黑开局":"执白开局";
            if(switchSide.Text!=sideText) switchSide.Text=sideText;
            startGame.Enabled=ready&&!legacyTimed&&match.Phase==GamePhase.Finished;
            pauseGame.Enabled=ready&&match.Phase==GamePhase.Running;
            resumeGame.Enabled=ready&&!legacyTimed&&match.Phase==GamePhase.Paused;
            endGame.Enabled=ready&&match.Phase!=GamePhase.Finished;
            toggleEdit.Enabled=endGame.Enabled&&!legacyTimed;
            restartGame.Enabled=ready&&!legacyTimed;
            undo.Enabled=ready&&!legacyTimed&&match.CanUndo;
            applyMode.Enabled=gameMode.Enabled=limit.Enabled=ready;
            int activeModeIndex=aiMode?EgaroucidModeIndex:match==null?-1:(int)match.Mode;
            applyMode.ButtonTone=ready&&activeModeIndex>=0&&gameMode.SelectedIndex!=activeModeIndex?Tone.Primary:Tone.Normal;
            bool editing=match!=null&&match.Phase==GamePhase.Editing;
            editCell.Enabled=piece.Enabled=ready&&!legacyTimed&&editing;
            toggleEdit.Text=editing?"退出编辑":"开启编辑";
            toggleEdit.ButtonTone=editing?Tone.WarmOutline:Tone.Normal;
            string source=realSerial?ports.Text:"离线模拟";
            connection.Text=!active?"请运行 Main.vi":connecting?"正在打开 "+source+"…":
                !connected?"未连接":source+(synced?" · 棋盘已同步":session.Waiting?" · 正在同步":" · 棋盘待同步");
            connection.ForeColor=synced?Color.FromArgb(125,211,252):connected||connecting?
                Color.FromArgb(252,211,77):Color.FromArgb(203,213,225);
            BoardState previousBoard=board.Board;
            board.Board=state;
            if(previousBoard==null?state!=null:state==null||previousBoard.Cells!=state.Cells) {
                board.LastMove=DetectLastMove(previousBoard,state);
                board.Invalidate();
                if(previousBoard==null && state!=null && !state.Standby) FocusBoard();
            }
            board.ShowHints=move.Enabled;
            board.Cursor=state!=null?Cursors.Hand:Cursors.Default;
            board.Placeholder=!active?"请运行 Main.vi":connecting?"正在连接…":!connected?"选择连接方式，点击「连接」开始":"等待棋盘同步…";
            UpdateBoardHint();
            bool playing=synced&&state.Status==0&&!state.Standby&&(match==null||match.Phase==GamePhase.Running);
            blackCount.Active=playing&&state.Turn==1;
            whiteCount.Active=playing&&state.Turn==2;
            bool aiFailed=synced&&egaroucidTurn&&SamePosition(failedAiPosition,state);
            retryAi.Enabled=active&&aiFailed&&!session.Waiting;
            retryAi.Visible=retryAi.Enabled;
            int retryWidth=retryAi.Enabled?92:0;
            if(retryAiColumn.Width!=retryWidth) retryAiColumn.Width=retryWidth;
            string message=ChallengeDemoActive?ChallengeDemoStatus():session.Message;
            if(egaroucidTurn) {
                if(aiFailed) message="EN 未落子 · 请重试";
                else if(SamePosition(submittedPosition,state))
                    message="AI 已选 "+(char)('A'+submittedCell%8)+(submittedCell/8+1)+" · 等待确认";
                else message=timedRetryShown?"AI 正在限时重试…":"Egaroucid 正在思考…";
            }
            string statusTip=aiFailed?aiFailure:"";
            if(tips.GetToolTip(status)!=statusTip) tips.SetToolTip(status,statusTip);
            status.Text=archiveError==null?message:message+Environment.NewLine+"棋局保存失败："+archiveError;
            bool warn=connected&&!synced;
            status.Warning=warn;
            status.BackColor=warn?AlertFill:Tint;
            status.ForeColor=warn?Color.FromArgb(154,52,18):Muted;
            turn.Text=state==null?"当前回合：—":!synced?"等待棋盘同步":
                state.Standby?"待机 · 按实体 S4 开局":
                state.Status==1?GameArchive.Outcome(state):
                match!=null&&match.Phase==GamePhase.Paused?"对局已暂停":
                match!=null&&match.Phase==GamePhase.Editing?"棋盘编辑":
                egaroucidTurn?"当前回合：Egaroucid（"+(playerWhite?"黑方":"白方")+"）":
                state.ComputerTurn?"当前回合：电脑（"+(playerWhite?"黑方":"白方")+"）":"当前回合："+(state.Turn==1?"黑方":"白方");
            turn.ForeColor=state==null||!synced?Muted:
                state.Status==1?Accent:
                editing?Color.FromArgb(194,65,12):
                state.Standby||(match!=null&&match.Phase==GamePhase.Paused)?Color.FromArgb(180,83,9):Ink;
            blackCount.Text=state==null?"黑棋  —":"黑棋  "+state.Black+" 枚";
            whiteCount.Text=state==null?"白棋  —":"白棋  "+state.White+" 枚";
            string stage=match!=null&&match.Stage!=0 ? " · 第 "+match.Stage+"/4 关 ×"+(match.Stage/2m).ToString("0.#") : "";
            string scoreLabel=stage.Length!=0 ? "本关" : "本局";
            string modeTitle=match==null?"":GameArchive.ModeName(match.Mode);
            string playerSide=" · 玩家执"+(playerWhite?"白":"黑");
            if(aiMode) modeTitle=GameArchive.ModeName(GameMode.ExternalAi)+playerSide;
            else if(match!=null&&match.Mode==GameMode.Challenge)
                modeTitle=(match.ActiveMode==GameMode.Casual?"闯关结算":state.ComputerOpponent?"闯关（人机）":"闯关")+playerSide;
            bool timed=match!=null&&match.Mode==GameMode.Timed;
            int clockHeight=timed?26:0;
            if(clockRow.Height!=clockHeight) clockRow.Height=clockHeight;
            string timeText=!timed?"":match.HasDualClocks?
                "黑棋 "+ClockText(match.BlackRemainingMs.Value)+"    白棋 "+ClockText(match.WhiteRemainingMs.Value):
                HostSession.DualClocksRequired;
            bool lowTime=timed&&match.HasDualClocks&&
                (match.BlackRemainingMs.Value<=30000u || match.WhiteRemainingMs.Value<=30000u);
            clock.ForeColor=lowTime||(timed&&!match.HasDualClocks)?Danger:Ink;
            if(clock.Text!=timeText) clock.Text=timeText;
            scoring.Text=match==null?"本局 — 分  总分 — 分":modeTitle+
                stage+(timed||aiMode?" · ":Environment.NewLine)+scoreLabel+" "+match.Score.ToString("0.#")+" 分  总分 "+match.TotalScore.ToString("0.#")+" 分"+
                (match.Mode==GameMode.Challenge?"  连败 "+match.Losses+" 局":"")+
                (match.Edited?"  已编辑":"");
            RenderAiSummary(state,aiMode,timed);
        }
        protected override void Dispose(bool disposing) {
            if(disposing && !IsDisposed) {
                active=false;stopped=true;
                SaveTeam();
                music.StateChanged-=MusicStateChanged;
                music.Dispose();
                RemoveKeyHook();timer.Dispose();tips.Dispose();
                serialSession.Changed-=RenderSerial;
                CloseConnections();
            }
            base.Dispose(disposing);
        }
    }
}
