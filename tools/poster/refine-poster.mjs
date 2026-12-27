// Reflow a local A3 poster. The source files and personal details stay local.
// Run with POSTER_INPUT, POSTER_WORK, POSTER_MODULES, POSTER_SKILL and POSTER_PYTHON.
// POSTER_WORK holds the source media and a separate export directory per iteration.
// Use poster-assets.py extract with the silver poster and matching presentation first.
// POSTER_MODULES is the runtime node_modules folder, POSTER_SKILL the presentations
// skill directory, and POSTER_PYTHON the bundled Python executable with openpyxl.
// Run node refine-poster.mjs <new-run-name>. Output is <run>/release/poster.pptx.
import fs from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL, fileURLToPath} from 'node:url';
import {execFileSync} from 'node:child_process';

const {POSTER_INPUT: input, POSTER_WORK: work, POSTER_MODULES: modules,
  POSTER_SKILL: skill, POSTER_PYTHON: python} = process.env;
process.env.RUNTIME_NODE_MODULES = modules;
const lib = path.join(skill, 'container_tools');
const require = createRequire(path.resolve(modules, '..', 'entry.cjs'));
const {PresentationFile, FileBlob} = await import(pathToFileURL(require.resolve('@oai/artifact-tool')).href);
const {makeSpeakerNotesParagraphs, finalizePresentation} =
  await import(pathToFileURL(path.join(lib, 'artifact_tool_utils.mjs')).href);
const presentation = await PresentationFile.importPptx(await FileBlob.load(input));
const page = presentation.slides.getItem(0);
const source = (await presentation.inspect({
  select:'$.slides[0].elements[*]', include:['id','name','text','position']
})).records;
const credits = source.find(({text})=>text?.includes('指导教师'))?.text || '';
const [team,teacher] = credits.split(/指导教师[：:]/).map(s=>s.trim());
const group = source.find(({text})=>text?.includes('班'))?.text.match(/\d{8}\s*班/)?.[0];
const name = source.find(({text})=>text==='智能黑白棋对弈系统')?.text;
if (presentation.slides.items.length!==1 || !name || !team || !teacher || !group)
  throw new Error('Check poster version / byline before layout');
for (const entry of source) presentation.delete(entry.id);
const W=10692000/9525, L=48, R=W-L;
const ink='#131F32', muted='#36485E', red='#B83123', paper='#FFFFFF';
const font='Microsoft YaHei';
const none={style:'solid',width:0,fill:'none'};
const box=(left,top,width,height)=>({left,top,width,height});
page.background.fill=paper;
function type(id,copy,x,y,w,h,pt,color=ink,bold=false,align='left',face=font) {
  const label=page.shapes.add({name:id,geometry:'textbox',position:box(x,y,w,h),fill:'none',line:none});
  label.text=copy;
  label.text.style={typeface:face,fontSize:pt+'pt',bold,color,alignment:align,
    verticalAlignment:'middle',autoFit:'none',wrap:'none',
    insets:{top:0,right:0,bottom:0,left:0}};
  return label;
}
function line(id,x,y,w,color='#C3CAD2',width=1) {
  page.shapes.add({name:id,geometry:'line',position:box(x,y,w,0),
    line:{style:'solid',width,fill:color}});
}
async function picture(file,alt,x,y,w,h,fit='contain') {
  page.images.add({blob:await fs.readFile(path.join(work,file+'.png')),contentType:'image/png',
    alt,fit,position:box(x,y,w,h)});
}
function paragraph(id,lines,x,y,w,pt=14.5,pitch=31) {
  lines.forEach((t,i)=>type(id+' '+(i+1),t,x,y+i*pitch,w,pitch,pt,muted));
}

// The full-width concept photo is intentional bleed under the masthead alone.
// Its unoccupied left half holds the title, the project purpose and the byline.
await picture('timage2','封面概念图，银白棋盘边缘的控制电路与翻动的黑白棋子',0,0,W,395,'cover');
type('Course','北京理工大学自动化学院     2026 单片机课程设计',L,23,554,33,14,muted,true);
type('Title',name.slice(0,5),L-3,60,522,110,64,ink,true,'left',font);
type('Title continuation',name.slice(5),L-3,161,459,110,64,red,true,'left',font);
type('Subtitle','单板独立对弈，联机同步与 AI 复盘',L,274,535,40,19,ink,true);
type('Authors',team.replace(/\s*·\s*/g,'   '),L,324,514,30,15,ink,true);
type('Instructor and class',group+'      指导教师  '+teacher,L,355,512,28,13,muted);

// Each arrow denotes the data direction at one interface.
const flow=[
  [L,182,'4×4 矩阵键盘','选格与落子'],
  [294,228,'STM32F103C8T6','判断棋局，驱动点阵'],
  [599,188,'LabVIEW','同步棋盘，记录棋谱'],
  [872,R-872,'Egaroucid','搜索落点，分析棋局']
];
flow.forEach(([x,w,title,caption],i)=>{
  type('Panel heading '+i,title,x,419,w,37,17.5,ink,true,'center');
  type('Device role '+i,caption,x,459,w,30,13,muted,false,'center');
});
for(const [i,x,arrow] of [[0,231,'→'],[1,526,'⇄'],[2,793,'⇄']])
  type('Signal '+i,arrow,x,422,62,55,27,red,true,'center');
line('Section rule',L,511,R-L,ink,1.6);

// Left and right image edges align to the same column grid.
await picture('timage7','实物照片，8×8 点阵、矩阵键盘和面包板上的 STM32 控制电路',L,541,608,306,'cover');
const A=693, B=R-A;
type('Heading 1','单板对弈与计时',A,534,B,49,26,ink,true);
paragraph('Board',[
  '按 S11 落子，单片机沿八个方向查找',
  '被夹住的对方棋子，8×8 点阵随即换色。',
  '计时模式下，双方独立计时，超时判负。'
],A,592,B,14,29);
const thumb=(B-14)/2;
await picture('pimage12','点阵实拍，开机时的蓝色图案',A,696,thumb,125,'cover');
await picture('pimage13','点阵实拍，胜方棋色的爱心动画',A+thumb+14,696,thumb,125,'cover');
type('Boot caption','开机动画',A,822,thumb,28,12.5,muted,false,'center');
type('Result caption','终局爱心动画',A+thumb+14,822,thumb,28,12.5,muted,false,'center');

line('Spread divider',L,874,R-L);
type('Heading 2','联机对弈与 AI 复盘',L,893,342,49,24,ink,true);
type('Panel heading sync','双端落子，统一判定',L,957,354,34,15.5,red,true);
paragraph('Linked',['键盘和鼠标均可落子。电脑收到','STM32 的确认后更新棋盘。'],L,997,333,14.5,30);
type('Panel heading engine','黑白各 3 子，白方略占优',L,1072,355,34,15.5,red,true);
paragraph('AI',['右图局面的 256 局模拟结果中，','白胜 56.3%，黑胜 41%，平 2.7%。','赛后可逐手对照 AI 推荐的落点。'],L,1110,339,14.5,29);
const ux=392,uw=R-ux;
await picture('pimage7','LabVIEW 对弈界面，白棋落在 C3 后，黑棋可选的位置以圆点标出',ux,902,uw,uw*509/1216);
line('Experiment rule',L,1227,R-L,ink,1.6);
type('Heading 3','四关累计得分',L,1248,460,44,23,ink,true);
type('Heading 4','串口丢包测试',585,1248,483,44,23,ink,true);
type('Scoring','每关得分 = 终局己方棋子数 × 本关系数',L,1302,508,34,14,muted);
page.charts.add('bar',{
  position:box(L-3,1347,491,177),categories:['第1关 ×0.5','第2关 ×1','第3关 ×1.5','第4关 ×2'],
  series:[{name:'累计得分（分）',values:[21,67,130,210],fill:ink,line:none,
    dataLabelOverrides:[0,1,2,3].map(idx=>({idx,position:'outEnd',showValue:true,
      showCategoryName:false,showSeriesName:false,showLegendKey:false,showPercent:false,
      textStyle:{typeface:font,fontSize:'14pt',bold:true,fill:idx===3?red:ink}})),
    points:[{idx:0,fill:'#8695AA'},{idx:1,fill:'#506580'},{idx:2,fill:ink},{idx:3,fill:red}]}],
  hasLegend:false,barOptions:{direction:'column',grouping:'clustered',gapWidth:65},
  chartFill:'none',plotAreaFill:'none',chartLine:none,plotAreaLine:none,
  xAxis:{visible:true,line:{style:'solid',fill:'#B2BBC4',width:1},majorGridlines:null,
    textStyle:{typeface:font,fontSize:'12pt',fill:muted}},
  yAxis:{visible:false,min:0,max:260,line:none,majorGridlines:null,minorGridlines:null},
  dataLabels:{position:'outEnd',showValue:true,textStyle:{typeface:font,fontSize:'16pt',bold:true,fill:ink}}
});
type('Total','本次累计 210 分，超过 188 分通关线。',L,1528,499,36,14.5,red,true);
paragraph('Test method',['离线模拟 30 局，正常接收 10 局，','整条回复丢失和首段丢失各 10 局。'],585,1302,501,14,31);
type('Recovered','20 局',585,1373,251,71,40,red,true);
type('Resent','0 次',852,1373,220,71,40,ink,true);
type('Recovered label','丢包后全部恢复同步',585,1446,261,35,14,ink,true);
type('Resent label','重复发送落子指令',852,1446,222,35,14,ink,true);
paragraph('Recovery',['等待 1.5 秒仍未收到确认时，电脑只查询棋局，','再用单片机返回的棋盘更新画面。'],585,1496,501,14,31);

page.speakerNotes.text=makeSpeakerNotesParagraphs({sources:[
  '项目 A3 海报银瓷朱砂终版。署名、点阵照片、对弈界面和四关实测累计得分。',
  '项目答辩稿。封面概念配图及无手遮挡的整机实拍。',
  'ppt制作.md。STM32 判定流程、串口同步、Egaroucid 复盘和本机局面模拟。',
  'build/defense-software-20261216/audit.md。离线串口正常接收和两种丢包场景，每组 10 局。'
]});
const dir=path.resolve(work,process.argv[2]||'proof');
const stage=path.join(dir,'.codex-finalizer');
await fs.mkdir(stage,{recursive:true});
await fs.mkdir(path.join(dir,'release'),{recursive:true});
const candidatePath=path.join(stage,'candidate.pptx');
const layout=path.join(stage,'layout.pptx');
await (await PresentationFile.exportPptx(presentation)).save(layout);
execFileSync(python,[fileURLToPath(new URL('./poster-assets.py',import.meta.url)),
  'workbook',layout,candidatePath,font],{stdio:'inherit'});
console.log('Candidate exported');
await finalizePresentation({
  workspaceDir:dir,candidatePath,finalPath:path.join(dir,'release','poster.pptx'),
  pythonExecutable:python,requestedSlideCount:1,
  integrityValidatorPath:path.join(lib,'inspect_presentation_package_integrity.py'),
  layoutValidatorPath:path.join(lib,'inspect_presentation_layout_geometry.py'),
  layoutArgs:['--expected-slide-size-emu','10692000,15120000','--validate-bullet-geometry'],
  fontPolicy:{basis:'design',families:[font]},requiredNativeChartOwnerSlides:[1],
  verifyArtifactToolImport:true,receiptPath:path.join(stage,'poster.validation.json')
});
console.log('Finalized');
