const stack=[];
const topDialog=()=>stack[stack.length-1];
function dialog(title,body,actionsHTML='',options={}){
 deckCtrl?.clearFloat();corridor.pause();
 const last=topDialog(),prev=document.activeElement;
 (last?.el||workspace).inert=true;
 const el=document.createElement('div'),uid='dlg'+(++currentModal);
 el.className='layer '+(options.layer||'');
 el.innerHTML=`<section role="dialog" aria-modal="true" aria-labelledby="${uid}" class="dialog ${options.cls||''}" tabindex="-1" style="--dw:${options.w||448}px"><div class="dialog-top"><h2 id="${uid}">${title}</h2>${options.locked?'':alwaysX()}</div><div class="dialog-body">${body}</div>${actionsHTML?'<div class="actions">'+actionsHTML+'</div>':''}</section>`;
 const handle={el,options,prev,uid};stack.push(handle);overlay.append(el);
 el.addEventListener('pointerdown',e=>{if(e.target===el&&topDialog()===handle&&!options.locked)closeDialog()});
 pick('.dialog',el).focus({preventScroll:true});options.ready?.(el,handle);return handle
}
function closeDialog(force=false,immediate=false){
 const cur=topDialog();if(!cur||(!force&&cur.options.locked))return false;
 stack.pop();cur.options.cleanup?.(force);
 const underlying=topDialog()?.el||workspace;underlying.inert=false;
 cur.el.inert=true;cur.el.style.pointerEvents='none';
 if(immediate||reduced.matches||force)cur.el.remove();
 else{cur.el.classList.add('closing');cur.el.style.animation='none';cur.el.getBoundingClientRect();animate(cur.el,[{opacity:1},{opacity:0}],154);pick('.dialog',cur.el)?.classList.add('out');setTimeout(()=>cur.el.remove(),149)}
 if(cur.prev?.isConnected&&!cur.prev.closest('[inert]')&&!cur.prev.matches('.tile,.device'))cur.prev.focus({preventScroll:true});
 if(!force)cur.options.cancel?.();corridor.sync();return true
}
function cleanDialogs(){
 while(stack.length)closeDialog(true,true);
 overlay.replaceChildren();workspace.inert=false;toast('');
}
function confirmBox(title,body,ok,callback,opts={}){
 let buttons=opts.extra||'';
 if(opts.no!==false)buttons+=B(opts.no||'取消','dismiss','btn');
 buttons+=B(ok,'accept',opts.danger?'redBtn':'primary');
 return dialog(title,body,buttons,{...opts,ok:callback});
}
function info(title,html,label='知道了',opts={}){return dialog(title,html,B(label,'dismiss','primary'),opts)}
const ring={handle:0,dir:0,pos:0,last:0};
function applyLook(){
 const l=S.look;root.dataset.palette=l.palette;root.dataset.night=+l.night;root.dataset.icon=l.icon;
 root.classList.toggle('withPaper',l.wall);root.classList.toggle('dynamic',l.pan);root.classList.toggle('audio',l.audio);
 root.style.setProperty('--wx',l.x+'%');root.style.setProperty('--wy',l.y+'%');root.style.setProperty('--wd',1-l.dark/120);
 if(l.custom&&l.useCustom)root.style.setProperty('--wall','url("'+l.custom+'")');else root.style.removeProperty('--wall');
 document.body.classList.toggle('dim',l.night);
 pick('#moon').setAttribute('aria-label',l.night?'切换日间模式':'切换夜间模式');
 const mode=pick('.appearance [data-a="night"]',root);
 if(mode)mode.innerHTML=I(l.night?'sun':'moon',15)+(l.night?'切换到日间':'切换到夜间');
 syncMotion();environment.look(l)
}
function settleTheme(){
 if(ring.handle)cancelAnimationFrame(ring.handle);
 ring.handle=0;ring.dir=0;ring.pos=S.look.night?1:0;ring.last=0;
 pick('#envelope').replaceChildren();applyLook();
}
function theme(next=!S.look.night,origin){
 if(!!next===S.look.night&&!ring.dir)return;
 const target=!!next;
 S.look.night=target;
 if(reduced.matches||document.hidden){settleTheme();return}
 document.body.classList.toggle('dim',target);
 if(ring.dir){ring.dir=target?1:-1;return}
 deckCtrl?.settle();
 const moon=origin||pick('#moon'),m=moon.getBoundingClientRect(),o=app.getBoundingClientRect();
 const mx=(m.left+m.width/2-o.left)/scale,my=(m.top+m.height/2-o.top)/scale;
 const extent=Math.hypot(Math.max(mx,925-mx),Math.max(my,684-my))+12;
 const shell=pick('#envelope'),clone=root.cloneNode(true);
 clone.inert=true;clone.setAttribute('aria-hidden','true');clone.dataset.night='1';const iconForNight=pick('.appearance [data-a="night"]',clone),iconForDay=pick('.appearance [data-a="night"]',root);
 if(iconForNight){iconForNight.innerHTML=I('sun',15)+'切换到日间';iconForDay.innerHTML=I('moon',15)+'切换到夜间'}
 clone.classList.add('theme-copy');
 clone.style.clipPath='circle('+(target?0:extent)+'px at '+mx+'px '+my+'px)';
 const sources=many('canvas',root);
 many('canvas',clone).forEach((canvas,i)=>{if(sources[i].width)canvas.getContext('2d').drawImage(sources[i],0,0)});
 const original=many('input,select,textarea',root);
 many('input,select,textarea',clone).forEach((node,i)=>{if(node.type!=='file')node.value=original[i].value});
 const scrolls=many('*',root).map((el,i)=>el.scrollTop>0?[i,el.scrollTop]:null).filter(Boolean);
 clone.querySelectorAll('.closing,.sparkle').forEach(el=>{el.style.visibility='hidden'});
 shell.replaceChildren(clone);
 if(scrolls.length){let ns=many('*',clone);for(const [i,scroll] of scrolls)if(ns[i])ns[i].scrollTop=scroll}
 root.dataset.night='0';
 const rings=document.createElementNS('http://www.w3.org/2000/svg','svg');
 rings.setAttribute('width',925);rings.setAttribute('height',684);rings.style.cssText='position:absolute;inset:0;overflow:hidden;pointer-events:none';
 rings.innerHTML=[0,1,2,3].map((_,i)=>`<circle cx="${mx}" cy="${my}" fill="none" stroke="${i===1?'white':i===3?'#c1e3ff':'var(--accent)'}" stroke-width="${[10,1.8,1.4,.9][i]}"/>`).join('');
 rings.style.setProperty('--accent',getComputedStyle(clone).getPropertyValue('--accent'));
 shell.append(rings);ring.pos=target?0:1;ring.dir=target?1:-1;ring.last=0;
 function draw(now){
  const dt=Math.min(54,Math.max(1,now-(ring.last||now-12)));ring.last=now;
  ring.pos=sat(ring.pos+ring.dir*dt/(ring.dir>0?865:748));
  const e=.34*ring.pos+.66*smooth(ring.pos),r=extent*e;
  clone.style.clipPath='circle('+r.toFixed(2)+'px at '+mx+'px '+my+'px)';
  const power=smooth(ring.pos*22)*smooth((1-ring.pos)*11);
  [...rings.children].forEach((c,i)=>{
   const dr=[-1,0,-12-10*e,12+18*e][i]*ring.dir;
   c.setAttribute('r',Math.max(.01,r+dr));c.setAttribute('opacity',power*[.16,.52,.46,.73][i])
  });
  if((ring.dir>0&&ring.pos>=1)||(ring.dir<0&&ring.pos<=0)||reduced.matches){settleTheme();return}
  ring.handle=requestAnimationFrame(draw);
 }
 ring.handle=requestAnimationFrame(draw);
}
function refreshChrome(){
 const p=S.page,isGame=p==='back'||p==='left',railPage=(p==='macro'||p==='pad')?S.from:p;
 const selected=['back','keys','left','look'].indexOf(railPage);
 many('nav button',root).forEach((n,i)=>{if(i===selected)n.setAttribute('aria-current','page');else n.removeAttribute('aria-current')});
 pick('.inkplate').style.transform='translateY('+Math.max(0,selected)*80+'px)';
 pick('#heading').innerHTML=isGame?'模组库':p==='look'?'外观设置':p==='keys'?'后室按键':B(p==='pad'?'手柄映射':'按键宏','goBack','','back','aria-label="'+(S.from==='keys'?'返回后室按键':'返回模组库')+'"');
 pick('#tools').innerHTML=isGame?pathbar(p):p==='look'?B('恢复默认外观','resetLook','btn','undo'):p==='macro'?B('F12　紧急停用','panic','quiet red'):p==='pad'?status(S.pad.enabled?'映射已启用':'映射未启用',S.pad.enabled?'success':''):B('手柄映射','nav/pad','quiet')+B('按键宏','nav/macro','btn');
 home.hidden=!isGame;sub.hidden=isGame;
 if(isGame)sub.replaceChildren()
}
function sharedModel(from,to){
 if(reduced.matches)return;
 const kit=to==='pad'||from==='pad'?'pad':to==='macro'||from==='macro'?'macro':'';
 if(!kit||from===to||!['back','left'].includes(from)&&!['back','left'].includes(to))return;
 const find=route=>{
  if(route==='pad')return pick('.modelPad .padPic');
  if(route==='macro')return pick('.presetTip .macroPic');
  if(route==='back')return pick('#'+kit+' i');
  if(route==='left'&&kit==='macro')return pick('.heroMacro i');
 };
 const start=find(from);if(!start)return;
 const frame=app.getBoundingClientRect();
 const pos=n=>{const t=n.getBoundingClientRect();return {x:(t.x-frame.x)/scale,y:(t.y-frame.y)/scale,w:t.width/scale,h:t.height/scale}};
 const a=pos(start);if(!a.w||!Number.isFinite(a.x))return;
 return ()=>{
   const target=find(to);if(!target?.animate)return;
   const b=pos(target);if(!b.w)return;
   const ghost=document.createElement('i');ghost.className='flyArt '+kit+'Pic';ghost.setAttribute('aria-hidden','true');
   Object.assign(ghost.style,{left:b.x+'px',top:b.y+'px',width:b.w+'px',height:b.h+'px'});
   root.append(ghost);
   const dx=a.x-b.x+(a.w-b.w)/2,dy=a.y-b.y+(a.h-b.h)/2;
   const travel=ghost.animate([{transform:`translate(${dx}px,${dy}px) scale(${a.w/b.w})`},
    {transform:`translate(${dx*.35}px,${dy*.35-16}px) rotate(${kit==='pad'?-5:6}deg) scale(${1.07+.35*(a.w/b.w-1)})`,offset:.54},
    {transform:'translate(0px,0px) rotate(0deg) scale(1)'}],{duration:485,easing:'cubic-bezier(.18,.75,.22,1)'});
   target.animate([{opacity:0},{opacity:0,offset:.93},{opacity:1}],{duration:490});
   travel.finished?.then(()=>ghost.remove(),()=>ghost.remove());setTimeout(()=>ghost.remove(),565)
 };
}
function go(p,how={}){
 if(!['back','left','keys','pad','macro','look'].includes(p))return;
 if(!how.force&&S.page!==p&&canLeave(S.page,p,how)===false)return;
 const firstGuide=!how.instant&&p!==S.page&&guidedEntry(p);
 if(firstGuide)how={...how,instant:true};
 if(!how.keep)cleanDialogs();
 many('.flyArt',root).forEach(n=>n.remove());
 if(ring.dir)settleTheme();
 stopMacroPreview();
 if(deckCtrl){deckCtrl.destroy();deckCtrl=null}
 const before=S.page,fly=how.instant?null:sharedModel(before,p);
 if((p==='pad'||p==='macro')&&p!==before){
  if(before!=='pad'&&before!=='macro')S.from=before;
  if(p==='macro'&&!S.macro.edited&&!S.macro.active&&S.macro.forGame!==(S.from==='left'?'left':'back'))environment.macros(S.from==='left'?'left':'back');
 }
 S.page=p;environment.page(p);refreshChrome();
 if(p==='back'||p==='left')renderGame(p);
 else if(p==='keys')renderKeys();
 else if(p==='look')renderLook();
 else if(p==='pad')renderPad();
 else if(p==='macro')renderMacro();
 const view=home.hidden?sub:home;fly?.();corridor.sync();
 if(firstGuide)startGuide(true,p);
 if(!how.instant&&before!==p){
  animate(view,[{opacity:.4,transform:'translateY(9px)'},{opacity:1,transform:'translateY(0px)'}],285);
  animate(pick('#heading'),[{opacity:0,transform:'translateX(-6px)'},{opacity:1,transform:'translateX(0px)'}],260);
 }
}
function canLeave(p,target,how){
 const state=p==='pad'?S.pad:p==='macro'?S.macro:null;
 if(!state?.dirty)return true;
 const next=()=>go(target,{...how,force:true});
 confirmBox(p==='pad'?'保存这次的映射更改吗？':'保存这次修改的宏吗？','<p>离开编辑器后，未保存的修改会丢失。</p>','保存',()=>{Promise.resolve(p==='pad'?savePad(false):saveMacro(false)).then(ok=>{if(ok)next()})},{extra:B('不保存','discard','quiet'),discard:()=>{if(p==='pad')discardPad();else discardMacro();next()}});
 return false
}
function appExit(){
 if(appBusy){toast('正在处理，请稍候');return}
 const pending=S.keys.dirty.length||S.pad.dirty||S.macro.dirty;
 dialog('关闭 Mimi-mods？',`<p>${pending?'还有未保存的修改，直接关闭会放弃这些修改。':'最小化后，可以在托盘里重新打开。'}</p>
 <div class="stack mt"><button class="choice" data-a="min"><strong>最小化到托盘</strong><span>手柄映射与按键宏可以继续运行</span></button><button class="choice" data-a="exitNow"><strong>直接关闭</strong><span>停止映射与按键宏，保留已保存的配置</span></button></div>`,B('取消','dismiss'),{w:420})
}
Object.assign(actions,{
 dismiss:()=>closeDialog(),
 accept:()=>{const modal=topDialog();if(!modal)return;const ok=modal.options.ok;closeDialog(true,true);ok?.()},
 discard:()=>{const fn=topDialog()?.options.discard;closeDialog(true,true);fn?.()},
 night:()=>theme(),nav:p=>go(p),goBack:()=>go(S.from),
 exit:appExit, credits:()=>credits()
});
