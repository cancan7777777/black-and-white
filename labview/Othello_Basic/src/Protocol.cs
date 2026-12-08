using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Othello.Basic {
    public enum GameMode { Casual, Challenge, Timed, Ai, ExternalAi }
    public enum GamePhase { Running, Paused, Editing, Finished }
    public enum GameResult { None, Board, Time, Exit, Win, Over }
    public enum GameControl { Start, Pause, Resume, End, Restart, Mode, Edit, Undo }
    public enum BoardAction { None, Edit, Undo }
    public sealed class MatchState {
        public GameMode Mode { get; internal set; }
        public GameMode ActiveMode { get; internal set; }
        public GamePhase Phase { get; internal set; }
        public GameResult Result { get; internal set; }
        public uint Round { get; internal set; }
        public uint Total { get; internal set; }
        public uint Stage { get; internal set; }
        public decimal Score { get; internal set; }
        public decimal TotalScore { get; internal set; }
        public uint Losses { get; internal set; }
        public uint RemainingMs { get; internal set; }
        public uint? BlackRemainingMs { get; internal set; }
        public uint? WhiteRemainingMs { get; internal set; }
        internal bool HasDualClocks { get { return BlackRemainingMs.HasValue && WhiteRemainingMs.HasValue; } }
        internal bool LegacyTimedMode { get { return Mode==GameMode.Timed && !HasDualClocks; } }
        internal int TimeoutSide { get; set; }
        public uint ElapsedMs { get; internal set; }
        public uint LimitSeconds { get; internal set; }
        public bool Edited { get; internal set; }
        internal bool CanUndo { get; set; }
        internal BoardAction Action { get; set; }
        internal int EditSquare { get; set; }
        internal int EditBefore { get; set; }
        internal int EditAfter { get; set; }
        internal int PlayerSide { get; set; }
        internal bool HasPlayerSide { get; set; }
    }
    public sealed class BoardState {
        public uint Sequence { get; private set; }
        public uint Revision { get; private set; }
        public int Turn { get; private set; }
        public int Status { get; private set; }
        public int Black { get; private set; }
        public int White { get; private set; }
        public string Cells { get; private set; }
        public MatchState Match { get; internal set; }
        public bool Standby { get; internal set; }
        public bool ComputerOpponent { get; internal set; }
        public int PlayerSide { get { return Match!=null && Match.PlayerSide==2?2:1; } }
        public bool ComputerTurn { get { return ComputerOpponent && Turn==3-PlayerSide && Match.Phase==GamePhase.Running; } }
        public bool ExternalAiTurn { get { return Match!=null && Match.Mode==GameMode.ExternalAi &&
            Match.Phase==GamePhase.Running && Status==0 && Turn==3-PlayerSide; } }
        public BoardState(uint seq, uint revision, int turn, int status, int black, int white, string cells) {
            Sequence=seq; Revision=revision; Turn=turn; Status=status; Black=black; White=white; Cells=cells;
        }
        internal int TurnBeforeTimeout(BoardState previous) {
            if(previous==null || previous.Status!=0 || (previous.Turn!=1 && previous.Turn!=2) || previous.Revision==0 ||
                (previous.Revision==uint.MaxValue?1u:previous.Revision+1u)!=Revision || previous.Cells!=Cells) return 0;
            return previous.Turn;
        }
    }
    public static class Protocol {
        public const int MaxLine = 224;
        public static ushort Crc(string text) {
            ushort crc=0xffff;
            foreach (char ch in text) {
                if (ch>127) throw new FormatException("协议只接受 ASCII");
                crc ^= (ushort)(ch<<8);
                for(int i=0;i<8;i++) crc=(ushort)((crc&0x8000)!=0 ? (crc<<1)^0x1021 : crc<<1);
            }
            return crc;
        }
        public static string Frame(string payload) {
            return payload+","+Crc(payload).ToString("X4",CultureInfo.InvariantCulture)+"\n";
        }
        internal static string Envelope(string payload) {
            string data=payload.Substring(1);
            return Frame("!"+data.Length.ToString("D3",CultureInfo.InvariantCulture)+":"+data);
        }
        public static string[] Fields(string line) {
            if(line==null || line.Length>=MaxLine) throw new FormatException("帧长度错误");
            string text=line.TrimEnd('\r','\n');
            foreach(char ch in text) if(ch<32 || ch>126) throw new FormatException("帧包含非法字符");
            int comma=text.LastIndexOf(',');
            ushort expected;
            if(comma<1 || text.Length-comma-1!=4 || !ushort.TryParse(text.Substring(comma+1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out expected))
                throw new FormatException("CRC 格式错误");
            string payload=text.Substring(0,comma);
            if(payload[0]=='!') {
                int length;
                if(payload.Length<6 || payload[4]!=':' ||
                    !int.TryParse(payload.Substring(1,3),NumberStyles.None,CultureInfo.InvariantCulture,out length) ||
                    length!=payload.Length-5) throw new FormatException("帧长度错误，棋盘未更新");
            } else if(payload[0]!='@') throw new FormatException("帧头错误，棋盘未更新");
            if(Crc(payload)!=expected) throw new FormatException("CRC 校验失败，棋盘未更新");
            if(payload[0]=='!') payload="@"+payload.Substring(5);
            return payload.Split(',');
        }
        public static uint Number(string text) {
            uint value;
            if(text.Length==0) throw new FormatException("缺少数字");
            foreach(char ch in text) if(ch<'0'||ch>'9') throw new FormatException("数字格式错误");
            if(!uint.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value)) throw new FormatException("数字超出 U32");
            return value;
        }
        public static BoardState ParseState(string[] f) {
            bool keyboardAi=f.Length==21 && f[0]=="@GAME4";
            bool hasPlayerSide=f.Length==30 && f[0]=="@GAME9";
            bool actions=hasPlayerSide || (f.Length==29 && f[0]=="@GAME8");
            bool standbyFormat=actions || (f.Length==24 && f[0]=="@GAME7");
            bool clocks=standbyFormat || (f.Length==23 && f[0]=="@GAME6");
            bool externalAi=clocks || (f.Length==21 && f[0]=="@GAME5");
            bool staged=keyboardAi || externalAi || (f.Length==21 && f[0]=="@GAME3");
            bool advanced=staged || (f.Length==18 && (f[0]=="@GAME" || f[0]=="@GAME2"));
            if(!advanced && (f.Length!=8 || f[0]!="@STATE")) throw new FormatException("棋盘帧字段错误");
            uint seq=Number(f[1]), rev=Number(f[2]), turn=Number(f[3]), status=Number(f[4]), black=Number(f[5]), white=Number(f[6]);
            string cells=f[7]; int actualBlack=0, actualWhite=0;
            if(cells.Length!=64 || rev==0 || status>1 || (status==0 && turn!=1 && turn!=2) || (status==1 && turn!=0))
                throw new FormatException("棋盘状态不合法");
            foreach(char ch in cells) { if(ch=='1') actualBlack++; else if(ch=='2') actualWhite++; else if(ch!='0') throw new FormatException("棋盘编码错误"); }
            if(black!=(uint)actualBlack || white!=(uint)actualWhite) throw new FormatException("棋子计数与棋盘不一致");
            var state=new BoardState(seq,rev,(int)turn,(int)status,(int)black,(int)white,cells);
            if(advanced) {
                uint mode=Number(f[8]), phase=Number(f[9]), round=Number(f[10]), total=Number(f[11]), losses=Number(f[12]);
                uint remaining=Number(f[13]), elapsed=Number(f[14]), edited=Number(f[15]), result=Number(f[16]), limit=Number(f[17]);
                bool validMode=mode<=2 || (keyboardAi&&mode==3) || (externalAi&&mode==4);
                if(!validMode || phase>3 || round==0 || losses>2 || edited>1 || result>5 || limit<1 || limit>3600 ||
                    remaining>limit*1000 || (mode!=2 && (remaining!=0 || result==2)) ||
                    (mode!=1 && (losses!=0 || result>3)) || (phase==3)!=(status==1) || (phase==3)!=(result!=0))
                    throw new FormatException("进阶状态不合法");
                uint playerSide=hasPlayerSide?Number(f[29]):1;
                if(playerSide!=1 && (playerSide!=2 || (mode!=1 && mode!=4)))
                    throw new FormatException("玩家执棋颜色不合法");
                uint playerDiscs=playerSide==2?white:black;
                uint stage=0, scoreHalf=black*2, totalHalf=0;
                if(staged) {
                    stage=Number(f[18]); scoreHalf=Number(f[19]); totalHalf=Number(f[20]);
                    uint expectedScore=phase==3 && (result==3 || (!actions && edited==1)) ? 0 : playerDiscs*(mode==1?stage:2);
                    if((mode==1 ? stage<1 || stage>4 : stage!=0 || totalHalf!=0) || totalHalf>1 || scoreHalf!=expectedScore)
                        throw new FormatException("关卡得分不合法");
                }
                uint? blackRemaining=null,whiteRemaining=null;
                if(clocks) {
                    blackRemaining=Number(f[21]); whiteRemaining=Number(f[22]);
                    uint ceiling=mode==2?limit*1000:0;
                    if(blackRemaining>ceiling || whiteRemaining>ceiling ||
                        (mode==2 && (result==2)!=(blackRemaining==0 || whiteRemaining==0)) ||
                        (mode==2 && status==0 && remaining!=(turn==1?blackRemaining:whiteRemaining)))
                        throw new FormatException("黑白双方计时状态不合法");
                }
                if(standbyFormat) {
                    uint standby=Number(f[23]);
                    if(standby>1 || (standby!=0 && phase!=3)) throw new FormatException("待机状态不合法");
                    state.Standby=standby!=0;
                }
                GameMode roundMode=(GameMode)mode;
                GameMode activeMode=(keyboardAi||externalAi) && (result==4 || result==5) ? GameMode.Casual : roundMode;
                state.Match=new MatchState { Mode=roundMode, ActiveMode=activeMode, Phase=(GamePhase)phase, Round=round, Total=total,
                    Stage=stage, Score=scoreHalf/2m, TotalScore=total+totalHalf/2m,
                    Losses=losses, RemainingMs=remaining, BlackRemainingMs=blackRemaining,WhiteRemainingMs=whiteRemaining,
                    ElapsedMs=elapsed, Edited=edited==1, Result=(GameResult)result, LimitSeconds=limit,
                    PlayerSide=(int)playerSide, HasPlayerSide=hasPlayerSide };
                if(actions) {
                    uint undo=Number(f[24]), action=Number(f[25]), square=Number(f[26]);
                    uint before=Number(f[27]), after=Number(f[28]);
                    if(undo>1 || (undo!=0 && (state.Standby || status==1)) || action>2 ||
                        (action==1 ? edited==0 || phase!=2 || square<1 || square>64 || before>2 ||
                            after>2 || before==after || cells[(int)square-1]!='0'+after :
                            square!=0 || before!=0 || after!=0))
                        throw new FormatException("棋盘操作字段不合法");
                    state.Match.CanUndo=undo!=0;
                    state.Match.Action=(BoardAction)action;
                    state.Match.EditSquare=(int)square;
                    state.Match.EditBefore=(int)before;
                    state.Match.EditAfter=(int)after;
                }
            }
            return state;
        }
    }
    public sealed class LineBuffer {
        readonly StringBuilder pending=new StringBuilder();
        bool dropping;
        public event Action<string> Line;
        public event Action<string> Error;
        public void Clear(){ pending.Length=0; dropping=false; }
        public void Feed(string chunk) {
            foreach(char ch in chunk) {
                if(ch=='@' || ch=='!') {
                    if(pending.Length>0 && Error!=null) Error("丢弃截断帧，从新帧头恢复");
                    Clear();
                }
                if(ch=='\n') {
                    string completed=!dropping && pending.Length>0 ? pending.ToString()+"\n" : null;
                    pending.Length=0; dropping=false;
                    if(completed!=null && Line!=null) Line(completed);
                } else if(!dropping) {
                    if(pending.Length>=Protocol.MaxLine-2) { pending.Length=0; dropping=true; if(Error!=null) Error("接收帧过长，等待下一帧头或帧尾"); }
                    else pending.Append(ch);
                }
            }
        }
    }
}
