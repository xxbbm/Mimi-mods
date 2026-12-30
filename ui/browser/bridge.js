// The website runs in a sandbox. No desktop host, external downloads or filesystem writes.
let paintPass=()=>{},onStage=null;
const createPassRenderer=()=>()=>{},corridor={sync(){},pause(){},stop(){}};
const embedded=parent!==window;
const notifySite=data=>{if(embedded)parent.postMessage({mimi:1,...data},'*')};
// The same settings dialog as the launcher, backed by a single in-memory example.
const sampleMenu={
 ready:true,shortcuts:true,number:0,
 keys:['M','O','P',',','.','B','鼠标左键','R','Y','F1'],sizes:[100,100,100],
 allowed:[...keyGroups['字母'],...keyGroups['数字'],...keyGroups['功能键'].filter(k=>k!=='F3'),
  ...keyGroups['符号'].filter(k=>k!=='~'),'Home','End','Page Up','Page Down','Delete'],
 stock:[...'WASDQEFIVC123']
};
async function perform(_caption,command,data){
 if(command==='menuRead'){sampleMenu.number++;return copy(sampleMenu)}
 if(command!=='menuSave'||data.number!==sampleMenu.number)return false;
 [9,0,5].forEach((id,i)=>{sampleMenu.keys[id]=data.names[i]});
 sampleMenu.sizes=data.selected.slice();return true
}
actions.exportCrashes=()=>info('导出崩溃记录','<p>网页不会读取电脑上的记录。请在启动器里点左上角 MM，选择「导出崩溃记录」。</p>','知道了',{w:385});
actions.removeApp=()=>info('卸载 Mimi-mods','<p>网页只供体验。请在电脑上打开 Mimi-mods，点左上角 MM，然后选择「卸载 Mimi-mods」。</p>','知道了',{w:365});
const environment={
 menuPreview:true,
 macroNote:'每次只演示一条。',
 padNote:'仅演示设备切换。',
 audioInfo:'用模拟节奏演示明暗变化，不读取扬声器或麦克风。',
 autoGuide:!embedded,
 start(){
   restorePreferences();
   if(!embedded){
     S.pad.driver=false;S.pad.bundled=true;S.pad.driverState='Missing';
     actions.driverInstall=actions.driverDemo;
     try{
       const data=JSON.parse(localStorage.getItem('mimi-preview-look')||'{}');
       if(typeof data.night==='boolean')S.look.night=data.night;
       if(typeof data.motion==='boolean')S.look.motion=data.motion;
       if(Number.isInteger(data.palette)&&data.palette>=0&&data.palette<4)S.look.palette=data.palette
     }catch{}
   }
   if(!embedded)try{
     const seen={};for(const entry of Object.values(lessonInfo))seen[entry.key]=localStorage.getItem('mimi-preview-'+entry.key);
     loadLessons(seen)
   }catch{}
 },
 guide(state,key){
   if(!embedded)try{localStorage.setItem('mimi-preview-'+key,state)}catch{}
 },
 macros(game){S.macro=macroDefaults(game)},
 look(l){
   notifySite({night:l.night});
   if(!embedded)try{localStorage.setItem('mimi-preview-look',JSON.stringify({night:l.night,motion:l.motion,palette:l.palette}))}catch{}
 },
 page(page){notifySite({page})},
 ready(){
   const notifyWhenVisible=()=>{
     if(innerWidth<32||innerHeight<32){requestAnimationFrame(notifyWhenVisible);return}
     sizeApp();notifySite({ready:true,page:S.page})
   }
   requestAnimationFrame(notifyWhenVisible);
   if(embedded)new MutationObserver(()=>{
     const layer=topDialog()?.el;
     notifySite({settingsView:layer?.querySelector('.mmSettings')?'menu':layer?'busy':'free'})
   }).observe(overlay,{childList:true});
   let frame=0,x=0,y=0;
   document.addEventListener('pointermove',e=>{
     if(e.pointerType!=='mouse'||reduced.matches)return;
     x=e.clientX/innerWidth;y=e.clientY/innerHeight;
     if(!frame)frame=requestAnimationFrame(()=>{frame=0;notifySite({point:[x,y]})})
   },{passive:true});
   document.documentElement.addEventListener('pointerleave',()=>notifySite({rest:true}));
   if(!embedded){
     actions.maximize=()=>toast('网页体验不会修改电脑上的游戏。');
     if(!['skipped','complete'].includes(lessonState.back))startGuide(true)
   }
 }
};
addEventListener('message',e=>{
 if(!embedded||e.source!==parent||e.data?.mimi!==1)return;
 const {page,night,expanded}=e.data;
 if(typeof night==='boolean'&&night!==S.look.night)theme(night);
 if(typeof expanded==='boolean'){
  const el=pick('[data-a="maximize"]');
  el.innerHTML=I(expanded?'restore':'square',15);el.setAttribute('aria-label',expanded?'还原窗口':'放大体验');
 }
 if(!appBusy&&!tutorial&&['back','left','keys','pad','macro','look'].includes(page)){
   if(topDialog())cleanDialogs();
   if(page!==S.page)go(page);
   notifySite({page:S.page})
 }
 if(e.data.settings===true&&!appBusy&&!tutorial&&!topDialog())actions.menuOpen();
});
addEventListener('keydown',e=>{
 if(e.key==='Escape'&&!topDialog()&&S.page==='back')notifySite({close:true})
},true);
