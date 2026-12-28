// Asynchronous, typed messages to the local host. No arbitrary path or shell access.
const native=window.chrome.webview,waiting=new Map();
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
 if(S.page===page&&!topDialog())go(page,{instant:true,force:true})
}
function hostData(m){
 const {kind}=m;
 if(kind==='progress'){nativeJob?.update(m);return}
 if(kind==='level'){root.style.setProperty('--level',String(Math.max(.01,Math.min(.24,m.value*.45))));return}
 if(kind==='noAudio'){S.look.audio=false;applyLook();renderHere('look');toast('无法获取播放音量，已关闭音量联动。',true);return}
 if(kind==='close'){if(topDialog()){if(!topDialog().options.locked)closeDialog();return}appExit();return}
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
   initialized=true;appearance(S.look);
   if(response.keys)setKeys(response.keys);
   else gameErrors.keys=response.keyError;
   savedPresets={back:response.presets,left:response.leftPresets};
   usePresets('back');setPad(response.mapping);S.left.pack=response.optional;
   workspace.inert=false;renderHere(S.page)
  }catch(err){showError(err)}
 }
};
Object.assign(actions,{
 min:()=>{cleanDialogs();deckCtrl?.settle();notify('minimize')},
 maximize:()=>notify('maximize'),exitNow:()=>notify('quit')
});
