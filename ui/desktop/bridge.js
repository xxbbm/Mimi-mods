// Asynchronous, typed messages to the local host. No arbitrary path or shell access.
const native=window.chrome.webview,waiting=new Map();
let priorProfile=false,needsRedraw=false;
let messageNr=0,nativeJob=null,initialized=false,lastStyle='',savedPresets={},gameErrors={},profileStore;
function notify(action,data={}){native.postMessage({action,...data})}
function invoke(action,data={}){
 const id=++messageNr;
 return new Promise((resolve,reject)=>{
  waiting.set(id,{resolve,reject});
  try{notify(action,{id,...data})}catch(e){waiting.delete(id);reject(e)}
 })
}
function renderHere(page){
 if(S.page!==page)return;
 if(!topDialog()){go(page,{instant:true,force:true});return}
 if(!needsRedraw){
   needsRedraw=true;
   const first=stack[0],after=first.options.cleanup;
   first.options.cleanup=(...args)=>{after?.(...args);needsRedraw=false;setTimeout(()=>{if(S.page===page&&!topDialog()&&!appBusy)renderHere(page)},0)}
 }
}
function hostData(m){
 const {kind}=m;
 if(kind==='preferenceError'){toast('无法保存偏好设置，本次打开仍然有效。',true);return}
 if(kind==='progress'){nativeJob?.update(m);return}
 if(kind==='level'){root.style.setProperty('--level',String(Math.max(.01,Math.min(.24,m.value*.45))));return}
 if(kind==='noAudio'){S.look.audio=false;applyLook();renderHere('look');toast('无法获取播放音量，已关闭音量联动。',true);return}
 if(kind==='close'){if(tutorial&&topDialog()?.el===tutorial.el){appExit();return}if(topDialog()){if(!topDialog().options.locked)closeDialog();return}appExit();return}
 if(kind==='wait'){toast('正在处理，请稍候。');return}
 if(kind==='size'){
  zoomed=m.maximized;
  const el=pick('[data-a="maximize"]',root);
  el.innerHTML=I(zoomed?'restore':'square',15);el.setAttribute('aria-label',zoomed?'还原窗口':'最大化');
  sizeApp();return
 }
 if(kind==='located'){
  deckCtrl?.settle();
  if(m.page==='back')setBack(m.data,true);else setLeft(m.data,true);
  // A background scan can finish after the first spotlight has appeared.
  // Refresh the controls underneath it without dismissing or advancing it.
  if(m.page==='back'&&S.page==='back'&&tutorial?.id==='back'){
   go('back',{instant:true,force:true,keep:true});
   tutorial.steps=guideSteps('back');renderGuide(false,0);return
  }
  renderHere(m.page);return
 }
 if(kind==='inputs'){
  const changed=m.padOn!==S.pad.enabled||m.macroOn!==S.macro.active;
  S.pad.enabled=m.padOn;S.macro.active=m.macroOn;
  if(changed&&!topDialog()){
   if(S.page==='pad')renderPad(false);
   if(S.page==='macro')renderMacro(false);
   if(S.page==='back')renderHere('back')
  }
  if(m.note)toast(m.note,true,3500);return
 }
 const rec=waiting.get(m.id);if(!rec)return;
 waiting.delete(m.id);
 if(m.error)rec.reject(new Error(m.error));
 else rec.resolve(m.cancelled?null:m.data)
}
native.addEventListener('message',e=>hostData(e.data));
function appearance(l){
 const flag=l.icon==='auto'?l.night:l.icon==='night',number=+(l.wall&&l.audio),mode=flag+':'+number;
 if(initialized&&mode!==lastStyle){lastStyle=mode;notify('style',{flag,number})}
 const {custom,...options}=l;
 try{localStorage.setItem('mimi-look',JSON.stringify(options))}catch{}
}
function wallStorage(){
 if(!profileStore)profileStore=new Promise((resolve,reject)=>{
  const req=indexedDB.open('mimi-background',1);
  req.onupgradeneeded=()=>req.result.createObjectStore('art');
  req.onsuccess=()=>resolve(req.result);req.onerror=()=>reject(req.error)
 });
 return profileStore
}
function usePresets(game){
 const presets=savedPresets[game];
 if(!presets?.length)return;
 S.macro={...macroDefaults(game),macros:copy(presets),saved:copy(presets)}
}
const environment={
 preference(key,value){notify('preference',{value:key,names:[value]})},
 autoGuide:true,
 guide(state,key){this.preference(key,state)},
 audioInfo:'背景随扬声器的播放音量变化，不使用麦克风。',
 page(id){
  if(id==='keys'&&gameErrors.keys)setTimeout(()=>{
   if(S.page==='keys'&&!topDialog())confirmBox('无法读入按键文件','<p>'+esc(gameErrors.keys)+'</p>','重新读取',async()=>{
    const state=await perform('读取按键','keyReload');if(state)setKeys(state)
   })
  },0)
 },look:appearance,macros:usePresets,
 async wall(file){
  try{
   const db=await wallStorage(),art=db.transaction('art','readwrite').objectStore('art');
   if(file)art.put(file,'chosen');else art.delete('chosen')
  }catch{toast('背景图片仅在本次打开时有效。',true)}
 },
 start(){
  document.body.classList.add('desktop');workspace.inert=true;
  try{
   priorProfile=localStorage.getItem('mimi-look')!==null;
   const l=JSON.parse(localStorage.getItem('mimi-look')||'{}');
   for(const k of Object.keys(S.look)){
    if(k==='custom'||typeof l[k]!==typeof S.look[k])continue;
    if(k==='icon'&&!['auto','light','night'].includes(l[k]))continue;
    if(typeof l[k]==='number'&&(!Number.isFinite(l[k])||l[k]<0||l[k]>100))continue;
    S.look[k]=l[k]
   }
  }catch{}
  S.pad.driver=false;
  if(S.look.wallTitle)wallStorage().then(db=>{
    const req=db.transaction('art').objectStore('art').get('chosen');
    req.onsuccess=()=>{if(req.result&&!S.look.custom&&S.look.wallTitle){S.look.custom=URL.createObjectURL(req.result);applyLook();renderHere('look')}}
  }).catch(()=>{})
 },
 async ready(){
  try{
   const response=await invoke('hello');
   restorePreferences(response.preferences);loadLessons(response.preferences);
   initialized=true;applyLook();
   if(response.keys)setKeys(response.keys);
   else gameErrors.keys=response.keyError;
   savedPresets={back:response.presets,left:response.leftPresets};
   usePresets('back');setPad(response.mapping);S.left.pack=response.optional;S.left.packIssue=response.packIssue;
   workspace.inert=false;renderHere(S.page);
   const guide=response.preferences?.guide;
   if(guide==='started'||guide?.startsWith('step')||(!guide&&!priorProfile))startGuide(true);
   environment.updates.check(false);
  }catch(err){showError(err)}
 }
};
Object.assign(actions,{
 exportCrashes:async()=>{
   const host=topDialog();
   if(!host||appBusy)return;
   const report=await perform('导出崩溃记录','scanCrashes',{},{
     line:'正在检查最近 30 天的记录…',hint:'仅在本机读取两款游戏的记录，不会上传。'
   });
   if(!report||topDialog()!==host)return;
   const none=!report.back&&!report.left;
   let line=none?'最近 30 天没找到可用记录。仍可导出当前模组状态。':'最近 30 天，每款游戏最多 5 条。';
   const help='<div class="crashHelp"><strong>'+line+'</strong>'+
    (report.limited?'部分记录无法读取，已跳过。':'')+'只生成文本，不含账号、完整路径或转储文件。检查后可发给作者。</div>';
   const totals='<div class="crashTotals"><div><span>逃离后室</span><b>'+report.back+'</b></div><div><span>求生之路 2</span><b>'+report.left+'</b></div></div>';
   const body=totals+help+'<div role="status" class="savedName" hidden translate="no"></div><pre translate="no" tabindex="0" class="crashSummary">'+esc(report.text)+'</pre>';
   dialog('导出崩溃记录',body,B('复制摘要','copyCrashes','secondary')+B('保存到桌面','saveCrashes','primary'),{w:485,cls:'crashPanel'})
 },
 saveCrashes:async()=>{
   const cur=topDialog();
   if(appBusy||!cur?.el.querySelector('.crashSummary'))return;
   const name=await perform(null,'saveCrashes');
   if(!name||topDialog()!==cur)return;
   const label=pick('.savedName',cur.el),button=pick('[data-a=saveCrashes]',cur.el);
   label.hidden=false;label.textContent=name;
   pick('.dialog-top h2',cur.el).textContent='已保存到桌面';
   pick('.crashHelp',cur.el).textContent='打开文件夹，选中这份文本发给作者即可。';
   button.dataset.a='showCrashes';button.textContent='打开文件夹'
 },
 copyCrashes:async()=>{if(await perform(null,'copyCrashes'))toast('已复制崩溃摘要')},
 showCrashes:()=>perform(null,'showCrashes'),
 removeApp:()=>{if(!appBusy)notify('askRemove')},
 min:()=>{cleanDialogs();deckCtrl?.settle();notify('minimize')},
 maximize:()=>notify('maximize'),exitNow:()=>notify('quit')
});
