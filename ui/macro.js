const windows9=['逃离后室','求生之路 2','所有前台程序'];
const types9=['点击','按下','松开','等待'];
function macroDefaults(game='back'){
 const target=game==='left'?1:0;
 const macros=[
  {name:target?'E 极速连点':'E 长按连点',on:true,trigger:target?'E + 鼠标左键':'E',mode:1,hold:target?0:300,gap:1,steps:[[0,'E',1]]},
  {name:'鼠标连点',on:false,trigger:'F8',mode:1,hold:0,gap:70,steps:[[0,'鼠标左键',30]]},
  {name:'组合键示例',on:false,trigger:'F9',mode:0,gap:100,steps:[[0,'Ctrl + 空格',80],[3,'',110],[0,'F',60]]},
  {name:'循环按 E',on:false,trigger:'F10',mode:2,gap:500,steps:[[0,'E',45]]}
 ].map(x=>({target,repeat:1,hold:0,exe:'',...x}));
 return {macros,saved:copy(macros),idx:0,dirty:false,active:false,edited:false,forGame:game,exported:null}
}
function discardMacro(){const c=S.macro;c.macros=copy(c.saved);c.idx=0;c.dirty=false}
const currentM=()=>S.macro.macros[S.macro.idx];
let stepTimer=0,previewStep=-1;
function stopMacroPreview(){
 clearTimeout(stepTimer);stepTimer=0;previewStep=-1;
 if(!S||S.page!=='macro')return;
 many('.stepRow.playing').forEach(el=>el.classList.remove('playing'));const b=pick('[data-a="previewSteps"]',sub);if(b)b.innerHTML=I('play',13)+'预览一轮';
 const info=pick('#stepTime');if(info)info.textContent=stepSummary()
}
function stepSummary(){
 const m=currentM(),t=m.steps.reduce((v,s)=>v+(s[0]===0||s[0]===3?s[2]:0),0);
 return m.steps.length+' / 256 步　·　每轮 '+t+' 毫秒'
}
function macroList(){
 const c=S.macro;
 return c.macros.map((m,i)=>`<div class="preset ${i===c.idx?'chosenPreset':''}"><button class="dotbox" data-a="macroToggle/${i}" aria-pressed="${m.on}" aria-label="随配置启用${esc(m.name)}" ${dis(c.active)}>${I('check',13)}</button><button class="presetTitle" data-a="macroSelect/${i}"><b class="trim" ${m.name?'translate="no"':''}>${esc(m.name||'未命名')}</b><span class="trim">${esc(m.trigger||'未绑定')}　·　${['按次','按住连发','开关循环'][m.mode]}</span></button></div>`).join('')
}
function macroAside(){
 const el=pick('#presetList'),c=S.macro,scroll=el.scrollTop;el.innerHTML=macroList();el.scrollTop=scroll;const n=pick('.chosenPreset',el);
 if(n&&(n.offsetTop<scroll||n.offsetTop+n.offsetHeight>el.clientHeight+scroll))el.scrollTop=Math.max(0,n.offsetTop-115)
}
function stepLabel(s){return s[0]===3?'等待':s[1]||'选择按键'}
function num(name,action,value,min,max,cls='',off=false){return `<input type="number" aria-label="${esc(name)}" data-i="${action}" min="${min}" max="${max}" value="${value}" class="${cls}" ${dis(off)}>`}
function renderSequence(animateList=false){
 const c=S.macro,m=currentM(),el=pick('#sequence'),top=el.scrollTop;
 el.innerHTML=m.steps.map((s,i)=>`<div class="stepRow" data-index="${i}" draggable="${!c.active}"><span>${(i+1).toString().padStart(2,'0')}</span>
 ${select('第 '+(i+1)+' 步类型','stepType/'+i,types9,s[0],'',c.active)}
 ${s[0]===3?'<span class="note grow">等待后继续</span>':B(esc(stepLabel(s)),'stepEdit/'+i,'key grow trim','',dis(c.active))}
 ${[0,3].includes(s[0])?num('时长，毫秒','stepTime/'+i,s[2],1,60000,'ms',c.active)+'<small>ms</small>':'<span class="note fixedMs">'+(s[0]===1?'持续按住':'立即松开')+'</span>'}
 <div class="row tight">${icon('up','stepUp/'+i,'上移',dis(c.active||!i))}${icon('down','stepDown/'+i,'下移',dis(c.active||i===m.steps.length-1))}${icon('trash','stepRemove/'+i,'删除步骤',dis(c.active),'mini delete')}</div></div>`).join('')||
 `<div class="empty"><b>从一个按键开始</b>录制一段动作，或逐步添加按键和等待。${B('添加按键','addStep','secondary mt8','plus',dis(c.active))}</div>`;
 el.scrollTop=top;
 if(animateList)stagger(many('.stepRow',el),6,35);
 pick('#stepTime').textContent=stepSummary();
 let from=-1;
 el.ondragstart=e=>{const row=e.target.closest('.stepRow');if(!row||c.active){e.preventDefault();return}from=+row.dataset.index;row.classList.add('drag');e.dataTransfer.effectAllowed='move';e.dataTransfer.setData('text/plain',String(from))};
 el.ondragover=e=>{if(from>=0)e.preventDefault()};
 el.ondrop=e=>{e.preventDefault();const t=e.target.closest('.stepRow');if(t&&from>=0)reorder(from,+t.dataset.index);from=-1};
 el.ondragend=()=>{from=-1;many('.drag',el).forEach(x=>x.classList.remove('drag'))}
}
function macroUpdate(){
 const c=S.macro;c.dirty=JSON.stringify(c.saved)!==JSON.stringify(c.macros);if(c.dirty)c.edited=true;
 const text=pick('#macroState');if(text)text.textContent=c.active?'已启用 '+c.macros.filter(x=>x.on).length+' 条宏　·　F12 停用':c.dirty?'有未保存的更改。':'已勾选 '+c.macros.filter(x=>x.on).length+' 条宏　·　未启用';
}
function macroHint(){
 const m=currentM();return m.mode===0?'按一次触发键，执行设定的次数。':m.mode===1?(m.hold?'长按 '+m.hold+' 毫秒后开始，松开即停。':'按住触发键重复执行，松开即停。'):'按一次开始循环，再按一次停止。'
}
function renderMacro(anim=true){
 stopMacroPreview();
 const c=S.macro,m=currentM(),lock=dis(c.active),wins=[...windows9,...(m.exe?[m.exe]:[]),'选择其他程序…'];
 const first=m.mode===0?`<label>执行次数 ${num('执行次数','repeat',m.repeat,1,999,'ms',c.active)} 次</label>`:m.mode===1?`<label>长按 ${num('长按时长','hold',m.hold,0,5000,'ms',c.active)} ms</label>`:'';
 sub.innerHTML=`<div class="macroLayout"><div class="macroSide"><div class="between"><h2>我的宏</h2>${B('新建','macroNew','btn','plus',lock)}</div>
 <div id="presetList" class="scroll"></div>
 <div class="presetTip"><i class="macroPic"></i><div class="note">勾选要一起启用的宏。<br>${environment.macroNote||'F12 可紧急停用。'}</div></div>
 <div class="row">${B('导入','macroImport','btn grow','',lock)}${B('导出','macroExport','btn grow')}</div></div>
 <div class="macroDetail stack">
 <div class="card macroConfig">
 <div class="row"><label class="grow"><input type="text" class="macroName" aria-label="宏名称" data-i="mName" maxlength="24" value="${esc(m.name)}" ${lock}></label>${B('复制','macroCopy','bare','copy',lock)}${B('删除','macroDel','bare','trash',dis(c.active||c.macros.length===1))}</div>
 <div class="row mPair"><label>触发键${B(esc(m.trigger||'点击绑定'),'macroTrigger','key block','',lock)}</label>
 <label>生效窗口${select('生效窗口','macroTarget',wins,m.target,'block',c.active)}</label></div>
 ${seg(['按次执行','按住连发','开关循环'],m.mode,'macroMode','modes',c.active)}
 <div class="timings row">${first}<label>轮间隔 ${num('轮间隔','gap',m.gap,1,60000,'ms',c.active)} ms</label></div>
 <div id="macroExplain" class="note">${macroHint()}</div></div>
 <div class="card sequenceCard grow"><div class="between"><h3>动作序列</h3><div class="row tight">${B('<i class="pip"></i>录制','macroRecord','bare red','',lock)}${B('按键','addStep','bare','plus',lock)}${B('等待','addWait','bare','plus',lock)}${B('清空','clearSteps','bare','',dis(c.active||!m.steps.length))}</div></div>
 <div id="sequence" class="scroll grow"></div>
 <div class="between"><span class="note" id="stepTime"></span>${B('预览一轮','previewSteps','linkBtn','play',dis(!m.steps.length))}</div></div>
 </div></div>${foot('<span id="macroState"></span>',B('关闭','goBack','quiet')+B('保存配置','macroSave','btn','',lock)+B(c.active?'停用全部宏':'保存并启用','macroEnable','primary',c.active?'stop':'play'))}`;
 macroAside();renderSequence(anim);macroUpdate();if(anim)animate(pick('.macroConfig'),[{translate:'8px 0',opacity:.45},{translate:'0 0',opacity:1}],245)
}
function appendSteps(steps){
 const m=currentM();if(m.steps.length+steps.length>256){toast('每条宏最多 256 步。',true);return}
 m.steps.push(...steps);renderMacro(false);const list=pick('#sequence');list.scrollTop=list.scrollHeight;pop(pick('.stepRow:last-child',list))
}
function reorder(i,j){
 if(i===j||j<0||j>=currentM().steps.length)return;
 const m=currentM(),arr=m.steps;arr.splice(j,0,arr.splice(i,1)[0]);stopMacroPreview();macroUpdate();renderSequence();
 const target=pick('.stepRow[data-index="'+j+'"]');animate(target,[{translate:'0 '+(i-j)*45+'px',backgroundColor:'var(--tint)'},{translate:'0 0',backgroundColor:'transparent'}],285)
}
function playSteps(){
 if(stepTimer){stopMacroPreview();return}
 const m=currentM(),list=pick('#sequence'),b=pick('[data-a="previewSteps"]',sub);
 if(!m.steps.length)return;
 b.innerHTML=I('stop',14)+'停止预览';
 const tick=()=>{

  previewStep++;
  if(previewStep>=m.steps.length){stopMacroPreview();toast('预览完成，没有发送实际按键。');return}
  const r=pick('.stepRow[data-index="'+previewStep+'"]',list);if(!r){stopMacroPreview();return}
  many('.stepRow',list).forEach(el=>el.classList.toggle('playing',r===el));
  if(r.offsetTop<list.scrollTop||r.offsetTop+r.clientHeight>list.scrollTop+list.clientHeight)list.scrollTop=r.offsetTop;
  pop(pick('.key',r)||r);
  pick('#stepTime').textContent='第 '+(previewStep+1)+' 步　·　'+types9[m.steps[previewStep][0]]+' '+(m.steps[previewStep][1]||'');
  const duration=Math.min(3200,Math.max(420,m.steps[previewStep][2]));
  r.style.setProperty('--step-ms',duration+'ms');stepTimer=setTimeout(tick,duration)
 };tick()
}
function macroNew(duplicate=false){
 const c=S.macro;if(c.macros.length>=24){toast('最多创建 24 条宏。',true);return}
 const example=currentM(),fresh=duplicate?copy(example):{name:'新建宏 '+(c.macros.length+1),target:example.target,exe:example.exe,trigger:'',mode:0,hold:0,repeat:1,gap:100,steps:[]};
 if(duplicate)fresh.name=fresh.name.slice(0,20)+' 副本';fresh.on=false;c.macros.push(fresh);c.idx=c.macros.length-1;renderMacro();
 const input=pick('.macroName');input.focus();input.select()
}
function checkMacro(m,enabled){
 if(!m.name.trim())return '请填写宏名称。';
 if(enabled&&!m.trigger)return '请先绑定触发键。';
 if(enabled&&!m.steps.length)return '请至少添加一个按键。';
 if(m.mode===0&&(m.repeat<1||m.repeat>999))return '执行次数应为 1 到 999 次。';
 if(m.mode===1&&m.hold!==0&&(m.hold<50||m.hold>5000))return '长按时间可填 0，或 50 到 5000 毫秒。';
 if(m.gap<1||m.gap>60000)return '轮间隔应为 1 到 60000 毫秒。';
 let down=new Set();
 for(const [t,k,d] of m.steps){
  if((t===0||t===3)&&(d<1||d>60000))return '请填写 1 到 60000 毫秒的时长。';
  if(t===1){if(down.has(k))return k+' 已按下，请先松开。';down.add(k)}
  if(t===2){if(!down.has(k))return k+' 没有对应的按下动作。';down.delete(k)}
 }
 if(down.size)return '请补上 '+[...down].join('、')+' 的松开动作。';
 if(enabled&&m.steps.every(s=>s[0]===3))return '动作序列不能只有等待。';
 if(enabled&&m.steps.some(s=>s[1]===m.trigger)&&!(m.trigger==='E'&&m.mode===1&&m.hold>=50))return '动作和触发键相同。请更换触发键，或设置长按 E 连点。';
 return ''
}
