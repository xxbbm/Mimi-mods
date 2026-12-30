function handleButton(e){
 const btn=e.target.closest('[data-a]');if(!btn||btn.disabled||btn.closest('[inert]'))return;
 const key=btn.dataset.a;
 if(ring.dir&&key!=='night')settleTheme();
 if(btn.matches('.primary,.secondary,.btn,.redBtn,.quiet,.linkBtn,.bare,.pill'))glow(btn,e);
 const segmented=btn.closest('.seg'),prior=segmented?.style.getPropertyValue('--i');
 const previousTarget=btn.closest('.kRow,.preset,.catTab,.bindcell,.key,.choice,.fanBtn,.pathOption,.chip');
 const src=previousTarget?previousTarget.getBoundingClientRect():null;
 const tag=previousTarget?.classList[0];
 cmd(key,btn,e);
 if(segmented&&!segmented.isConnected&&!reduced.matches){
  const cur=many('.seg button',root).find(b=>b.dataset.a===key)?.parentElement;
  if(cur&&prior!==undefined&&prior!==cur.style.getPropertyValue('--i')){
    const next=cur.style.getPropertyValue('--i');cur.style.setProperty('--i',prior);void cur.offsetWidth;cur.style.setProperty('--i',next)
  }
 }
 if(previousTarget&&!reduced.matches&&!key.startsWith('padBind')){
   const node=previousTarget.isConnected?previousTarget:many('[data-a]',root).find(b=>b.dataset.a===key)?.closest('.'+tag);
   if(node){
    const r=node.getBoundingClientRect(),q=src.width>0&&e.clientX>0?(e.clientX-src.left)/src.width:.5,v=src.height>0&&e.clientY>0?(e.clientY-src.top)/src.height:.5,w=Math.max(node.offsetWidth,node.offsetHeight)*1.95;
    const fx=document.createElement('span');fx.className='inkdrop';fx.setAttribute('aria-hidden','true');
    fx.innerHTML=`<i style="left:${q*100}%;top:${v*100}%;width:${w}px;height:${w}px"></i>`;
    node.append(fx);setTimeout(()=>fx.remove(),530)
   }
 }
}
function down(e){
 if(tutorial&&topDialog()?.el===tutorial.el&&(e.key==='Escape'||(e.repeat&&['Enter',' '].includes(e.key)))){e.preventDefault();return}
 const key=e.key,top=topDialog(),field=e.target.matches?.('input,select,textarea');
 if(key==='F12'&&(S.macro.active||S.page==='macro')){e.preventDefault();panic();return}
 if(top?.gameKey){
  e.preventDefault();if(!e.repeat)top.gameKey(e);return
 }
 if(key==='Escape'){
  e.preventDefault();
  if(e.repeat&&(S.page==='keys'||top?.mmKey))return;
  if(ring.dir)settleTheme();
  if(top){if(top.options.layer==='restScreen')run('wake');else closeDialog()}
  else if(S.page==='macro'&&stepTimer)stopMacroPreview();
  else if(S.page==='macro'||S.page==='pad')go(S.from);
  else if(S.page!=='back'&&!field)go('back');
  return
 }
 if(top?.keyboard){
  if(key==='Tab'&&!top.recording&&e.target.closest('button'))return;
  e.preventDefault();if(!e.isComposing)top.keyboard(e);return
 }
 if(top&&key==='Tab'){
   const focus=many('button:not(:disabled),input:not(:disabled),select:not(:disabled),[tabindex="0"]',top.el).filter(x=>x.getClientRects().length);
   if(!focus.length){e.preventDefault();return}
   if(e.shiftKey&&(!focus.includes(document.activeElement)||document.activeElement===focus[0])){focus.at(-1).focus();e.preventDefault()}
   else if(!e.shiftKey&&(!focus.includes(document.activeElement)||document.activeElement===focus.at(-1))){focus[0].focus();e.preventDefault()}
 }
 if(!field&&key==='F1'&&!top&&!e.target.matches?.('.tile')){e.preventDefault();credits()}
 if(key==='Enter'&&top?.options.ok&&!field&&e.target.matches?.('.dialog')){e.preventDefault();run('accept')}
}
// Also guard delegated clicks and queued commands fired while a modal is opening.
document.addEventListener('click',e=>{
 if(e.target.closest?.('[inert]')){e.preventDefault();e.stopImmediatePropagation()}
},true);
document.addEventListener('click',handleButton);
document.addEventListener('input',e=>{const el=e.target;if(el.dataset?.i)cmd(el.dataset.i,el,e,onInput)});
document.addEventListener('change',e=>{const el=e.target;if(el.dataset?.c)cmd(el.dataset.c,el,e,onChange)});
document.addEventListener('keydown',down);
document.addEventListener('keyup',e=>topDialog()?.keyup?.(e));
addEventListener('resize',sizeApp);
if(window.ResizeObserver)new ResizeObserver(sizeApp).observe(document.documentElement);
addEventListener('blur',()=>{if(topDialog()?.recording){closeDialog(true);toast('切出窗口，已取消录制。')}});
document.addEventListener('visibilitychange',()=>{if(document.hidden&&ring.dir)settleTheme()});
osMotion.addEventListener('change',e=>{S.look.motion=!e.matches;syncMotion();if(S.page==='look')renderLook(false)});
document.addEventListener('dragover',e=>{if(e.dataTransfer?.types?.includes('Files'))e.preventDefault()});
document.addEventListener('drop',e=>{if(e.dataTransfer?.types?.includes('Files'))e.preventDefault()});
S=defaults();decorate(root);sizeApp();environment.start();
applyLook();attachRoom();initSkyline();go('back',{instant:true});
environment.ready();
