// Add the actual application menu to the silver A3 source without replacing its layout.
// Supply the original PPTX via POSTER_INPUT, a 1280 x 720 screenshot via MENU_IMAGE,
// a fresh POSTER_WORK, and the bundled runtime paths. Run node add-menu.mjs <edition>.
// The original and its personal credits are read locally and never saved in this script.
import fs from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {createHash} from 'node:crypto';

const {POSTER_INPUT:input,POSTER_WORK:work,POSTER_PYTHON:python,POSTER_SKILL:skill,
  RUNTIME_NODE_MODULES:modules,MENU_IMAGE:menu}=process.env;
const lib=path.join(skill,'container_tools');
const require=createRequire(path.resolve(modules,'..','entry.cjs'));
const {PresentationFile,FileBlob}=await import(pathToFileURL(require.resolve('@oai/artifact-tool')).href);
const {finalizePresentation,makeSpeakerNotesParagraphs}=await import(pathToFileURL(path.join(lib,'artifact_tool_utils.mjs')).href);
const doc=await PresentationFile.importPptx(await FileBlob.load(input));
const page=doc.slides.getItem(0);
const original=(await doc.inspect({select:'$.slides[0].elements[*]',include:['id','name','text','position']})).records;

const sha=async file=>createHash('sha256').update(await fs.readFile(file)).digest('hex');
const hash=await sha(input);
if (!hash.startsWith('8dc9c34fb4e0d53b') || doc.slides.items.length!==1 ||
    original.length!==92 || !original[48].text.startsWith('图 3') ||
    !(await sha(menu)).startsWith('ebd4db9f0169e138'))
  throw new Error('Check the source poster version and main menu screenshot.');
const el=i=>doc.resolve(original[i].id);
const edits=new Map([
  [4,'基于 STM32 与 LabVIEW 的双端同步对弈'],
  [10,'    系统以 STM32F103C8T6 为主控，用 4×4 矩阵键盘选格，在 8×8 全彩点阵上显示棋局。单板可独立对弈，连接电脑后可在 LabVIEW 中同步落子、回放棋谱，并用 AI 分析每一步。'],
  [12,'双端同步落子'],
  [13,'四关挑战与 AI 复盘'],
  [17,'● 单线驱动 64 颗全彩 LED'],
  [18,'PA8 用一根信号线驱动 64 颗 WS2812B。TIM1 输出 800 kHz 的 PWM 波形，DMA 负责更新脉宽。点阵采用 5 V、2 A 独立供电，亮度分三档可调。'],
  [21,'● 落子判定与丢包恢复'],
  [22,'STM32 统一判定落子，依据棋局版本号拒绝过期指令。串口检查帧长与 CRC-16 校验码。若 1.5 秒内未收到确认，电脑只查询棋局，避免重复落子。'],
  [25,'● 独立计时与四关挑战'],
  [26,'双方分别计时，超时判负。闯关得分按己方终局棋子数乘以本关系数计算。总分达到 188 分即通关（WIN），连输两局则闯关结束（OVER）。'],
  [30,'图 2  四关选点策略、单片机程序分层与硬件组成'],
  [34,'STM32 统一判定'],
  [37,'图 1  STM32 与 LabVIEW 的系统架构及棋局同步流程'],
  [38,'联机时，STM32 负责判定落子和更新棋局。LabVIEW 收到确认后刷新棋盘并保存棋谱。离线时，电脑调用同一套 C 语言棋规，保证两种方式的判定一致。'],
  [39,'棋局版本校验'],
  [40,'超时查询棋局'],
  [41,'共用棋规库'],
  [44,'成果展示与实物照片'],
  [45,'主菜单 · 对弈 · 复盘 · 排行'],
  [48,'图 4  AI 对弈与实时胜率'],
  [51,'图 5  棋谱回放（第 31 步，共 33 步）'],
  [54,'图 6  AI 复盘与推荐落点'],
  [57,'图 7  分模式排行榜与 CSV 导出（闯关实测 31 条，得分高者优先，同分时用时短者优先）'],
  [60,'实物连接（主控、键盘与点阵）'],
  [66,'胜方棋色的爱心动画'],
  [68,'0 错误'],
  [72,'四关累计得分'],
  [75,'自动化测试通过'],
  [78,'Flash 占用量'],
  [83,'整机物料约 26.7 元。程序占用 19.8 KB Flash 和 13.3 KB RAM。DMA 刷新点阵时，主控仍能响应按键和串口指令。'],
  [86,'四关难度递增。第四关采用 Alpha-Beta 剪枝，最多搜索三层、256 个节点。赛后可逐手对比实战落点与 Egaroucid 的建议。'],
  [88,'一方无合法落点时，对局结束。系统支持编辑棋局、悔棋、回放与成绩导出，编辑过的对局不计入排名。']
]);
for(const [i,copy] of edits) el(i).text.replace(original[i].text,copy);
for (const [i,item] of original.entries()) {
  if (!item.text) continue;
  const obj=el(i);
  if(edits.has(i) && obj.text.toString()!==edits.get(i)) throw new Error('Text mismatch at '+i);
  const size=obj.text.fontSize*0.75;
  if (Number.isFinite(size) && Math.abs(Math.round(size*2)/2-size)>0.001)
    obj.text.fontSize=(Math.round(size*2)/2)+'pt';
}
// Keep punctuation inside the column when WPS applies East Asian line breaking.
for (const i of [18,22,26]) el(i).text.alignment='left';
// Only the original full-width AI area changes. The two images and their captions
// share its existing white backing, leaving all subsequent pictures in place.
const pos=(left,top,width,height)=>({left,top,width,height});
page.images.add({blob:await fs.readFile(menu),contentType:'image/png',fit:'contain',
  alt:'LabVIEW 主菜单，普通对弈、闯关模式、计时模式和 AI 对弈',
  position:pos(570,684,222,222*9/16)});
const ai=el(47);
ai.position=pos(801,690.5,265,265*509/1216);
el(48).position=pos(798,812,270,19);
function label(name,text,left,top,width,bold) {
  const o=page.shapes.add({name,geometry:'textbox',position:pos(left,top,width,19),
    fill:'none',line:{style:'solid',width:0,fill:'none'}});
  o.text=text;
  o.text.style={typeface:'Microsoft YaHei',fontSize:bold?'7.5pt':'8pt',
    bold,color:bold?'#41536A':'#29394E',alignment:'center',verticalAlignment:'top',
    autoFit:'none',wrap:'none',insets:{top:1.13,left:1.89,right:1.89,bottom:1.13}};
}
label('主菜单图注','图 3  主菜单与模式选择',568,814,226,true);
label('四种模式','普通对弈、闯关、计时、AI 对弈',568,834,226,false);
label('局面估算','从当前局面模拟 256 局，估算双方胜率',798,834,270,false);
// The source PPTX leaves CJK fonts implicit. Match the actual type used in its print PDF.
for (const obj of page.shapes.items) {
  const str=obj.text.toString();
  for (const hit of [...str.matchAll(/[\p{Script=Han}，。、“”（）《》：]+/gu)].reverse()) {
    obj.text.getRange(hit.index,hit[0].length).typeface='SimSun';
  }
}
page.speakerNotes.text=makeSpeakerNotesParagraphs({sources:[
  '本地银瓷朱砂版终版海报及配图。原图、实测数据与团队署名沿用原件。',
  '本地项目素材 ui-menu.png，LabVIEW 主菜单原始截图。'
]});
const dir=path.resolve(work,process.argv[2]||'preview');
const stage=path.join(dir,'.codex-finalizer');
await fs.mkdir(stage,{recursive:true});
await fs.mkdir(path.join(dir,'release'),{recursive:true});
const candidatePath=path.join(stage,'candidate.pptx');
await (await PresentationFile.exportPptx(doc)).save(candidatePath);
await finalizePresentation({
  workspaceDir:dir,candidatePath,finalPath:path.join(dir,'release','poster.pptx'),
  pythonExecutable:python,requestedSlideCount:1,sourceTemplatePath:input,
  integrityValidatorPath:path.join(lib,'inspect_presentation_package_integrity.py'),
  layoutValidatorPath:path.join(lib,'inspect_presentation_layout_geometry.py'),
  layoutArgs:['--expected-slide-size-emu','10692000,15120000','--validate-bullet-geometry'],
  fontPolicy:{basis:'design',families:['Microsoft YaHei'],scriptFonts:{ea:'SimSun'}},
  verifyArtifactToolImport:true,receiptPath:path.join(stage,'poster.validation.json')
});
console.log('Finalized');
