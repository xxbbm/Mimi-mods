// The website runs in a sandbox. No desktop host, external downloads or filesystem writes.
let paintPass=()=>{},onStage=null;
const createPassRenderer=()=>()=>{},corridor={sync(){},pause(){},stop(){}};
const embedded=parent!==window;
const notifySite=data=>{if(embedded)parent.postMessage({mimi:1,...data},'*')};
const environment={
 macroNote:'每次只演示一条。',
 padNote:'仅演示设备切换。',
 audioInfo:'用模拟节奏演示明暗变化，不读取扬声器或麦克风。',
 start(){},
 macros(game){S.macro=macroDefaults(game)},
 look(l){notifySite({night:l.night})},
 page(page){notifySite({page})},
 ready(){
   const notifyWhenVisible=()=>{
     if(innerWidth<32||innerHeight<32){requestAnimationFrame(notifyWhenVisible);return}
     sizeApp();notifySite({ready:true,page:S.page})
   }
   requestAnimationFrame(notifyWhenVisible);
   let frame=0,x=0,y=0;
   document.addEventListener('pointermove',e=>{
     if(e.pointerType!=='mouse'||reduced.matches)return;
     x=e.clientX/innerWidth;y=e.clientY/innerHeight;
     if(!frame)frame=requestAnimationFrame(()=>{frame=0;notifySite({point:[x,y]})})
   },{passive:true});
   document.documentElement.addEventListener('pointerleave',()=>notifySite({rest:true}));
   if(!embedded)actions.maximize=()=>toast('网页体验不会修改电脑上的游戏。');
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
 if(!appBusy&&['back','left','keys','pad','macro','look'].includes(page)){
   if(topDialog())cleanDialogs();
   if(page!==S.page)go(page);
   notifySite({page:S.page})
 }
});
addEventListener('keydown',e=>{
 if(e.key==='Escape'&&!topDialog()&&S.page==='back')notifySite({close:true})
},true);
