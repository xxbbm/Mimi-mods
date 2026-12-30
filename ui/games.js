const gameNames={back:'逃离后室',left:'求生之路 2'};
function initSkyline(){
 const skyline=pick('#skyline');
 const layers=['sky','distant','city','bridge','foreground','grass','birds'];
 skyline.innerHTML=layers.map(k=>`<i style="background-image:var(--img-${k})"></i>`).join('');
 let x=0,y=0,v=0,goalX=0,goalY=0,hover=0,frame=0,last=0;
 const planes=[...skyline.children],depth=[1,4,6.6,10.5,16,21,7.8];
 function draw(t){
  const alpha=1-Math.exp(-Math.min(58,t-(last||t-16))/(hover?102:133));last=t;frame=0;
  x+=(goalX-x)*alpha;y+=(goalY-y)*alpha;v+=(hover-v)*alpha;
  const more=Math.abs(goalX-x)+Math.abs(goalY-y)+Math.abs(hover-v)>.0005;
  if(!more){x=goalX;y=goalY;v=hover}
  if(reduced.matches){x=y=v=0}
  planes.forEach((el,i)=>{const z=depth[i];el.style.transform=`translate3d(${-x*z+(i===6?18*v:0)}px,${-y*z*.32-(i===6?5*v:0)}px,0) scale(${1+v*(.005+z*.00085)})`});
  if(!reduced.matches&&more)start()
 }
 function start(){if(!frame)frame=requestAnimationFrame(draw)}
 function move(e){const r=skyline.getBoundingClientRect();goalX=clamp((e.clientX-r.left)*2/r.width-1);goalY=clamp((e.clientY-r.top)*2/r.height-1);hover=1;start()}
 function rest(){goalX=goalY=hover=0;start()}
 skyline.addEventListener('pointerenter',move);skyline.addEventListener('pointermove',move);skyline.addEventListener('pointerleave',rest);
 skyline.addEventListener('pointercancel',rest);skyline.addEventListener('pointerup',e=>{if(e.pointerType==='touch')rest()});
 reduced.addEventListener('change',rest);window.addEventListener('blur',rest)
}
function pathbar(p){
 const dir=S[p].dir,parts=dir.split('\\');
 let txt=dir||'还没找到游戏，请选择游戏目录';
 if(parts.length>=4&&dir.length>32)txt=parts[0]+'\\…\\'+(parts.at(-1).length<16?parts.at(-2)+'\\':'')+parts.at(-1);
 return `<div class="pathbar">${I('folder',15)}${B('<bdi>'+esc(txt)+'</bdi>','folder','path','','aria-label="选择游戏目录"')}${icon('refresh','scan','重新检测游戏目录与已装模组')}${B('选择目录','folder')}</div>`
}
function renderGame(p){
 const left=p==='left';
 home.classList.toggle('gameLeft',left);pick('#room').hidden=left;pick('#skyline').hidden=!left;
 pick('#eyebrow').textContent=left?'LEFT 4 DEAD 2':'ESCAPE THE BACKROOMS';
 pick('#gameTitle').textContent=gameNames[p];pick('#hero-action').innerHTML=left?B('<i class="macroPic"></i>按键宏','nav/macro','heroMacro'):'';
 pick('#homeTools').hidden=left;pick('#library').hidden=!left;pick('#pageNav').innerHTML='';
 for(const [id,enabled] of [['pad',S.pad.enabled],['macro',S.macro.active]]){
   const node=pick('#'+id);pick('small',node)?.remove();if(enabled)node.insertAdjacentHTML('beforeend','<small>运行中</small>')
 }
 if(left){renderLeft();return}
 pick('#deckTitle').textContent='全部模组';
 const d=S.back;
 deckCtrl=makeDeck({items:BASEMODS,initial:d.chosen,getPreset:()=>d.restore,installed:i=>d.installed.includes(i),tagFor:(i,on)=>d.installed.includes(i)?(on?'已安装':'待移出'):(on?'已选':'未选'),
 changed:(shown,chosen)=>{
  d.chosen=[...chosen];const add=[...shown].filter(i=>!d.installed.includes(i)),del=d.installed.filter(i=>!shown.has(i));
  pick('#count').textContent='已选 '+shown.size+' / 12';
  pick('#summary').textContent='已安装 '+d.installed.length+' 项'+(add.length?'　·　待安装 '+add.length+' 项':'')+(del.length?'　·　待移出 '+del.length+' 项':'');
  const unchanged=d.scriptUpdate?'有模组文件需要检查，请点「应用并更新」。':'勾选未变。可点「应用并更新」核对文件。';
  const text=d.pending?'上次安装中断，请先恢复上一步。':!d.dir?'请选择《逃离后室》的安装文件夹或 Steam 游戏库。':(add.length||del.length)?`待安装 ${add.length} 项　·　待移出 ${del.length} 项${shown.has(5)&&shown.has(6)?'　·　包含第 7 张便条兼容补丁':''}`:unchanged;
  pick('#gamefoot').innerHTML=`<div class="hint">${text}</div><div class="buttons">${B('恢复上一步','rollback','quiet','undo',dis(!d.undo))}${B('卸载模组','backRemove','quiet','trash',dis(!d.installed.length))}</div>${B(d.pending?'恢复文件':d.dir?'应用并更新':'选择游戏目录',d.pending?'rollback':d.dir?'backApply':'folder','primary big primaryAction',d.dir?'check':'folder')}`;
 }});
 stagger(many('#deck .tile',root),8,19)
}
