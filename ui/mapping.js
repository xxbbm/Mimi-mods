const axisSpots=[[67,42],[72.4,32.2],[60.1,34.8],[65.2,25],[29,23],[62,17],[26,18],[65,12],[40.5,39],[53.8,36.5],[42,57.4],[56.4,53.4],[31.8,32.7],[32,49.5],[25.4,41],[37,40.4],[40,50],[43.5,65.5],[36.7,58],[48,57],[55,46],[58,61],[51,53],[62.5,53]];
const padMap=['空格','左 Ctrl','F','I','Q','E','鼠标右键','鼠标左键','Tab','Esc','左 Shift','C','↑','↓','←','→','W','S','A','D','','','',''];
function padDefaults(){
 const maps=[padMap.slice(),padMap.map((x,i)=>i<16?x:'')];
 return {maps,saved:copy(maps),dir:0,tab:0,unit:0,dirty:false,enabled:false,driver:true,repair:false,focus:0}
}
function discardPad(){const p=S.pad;p.maps=copy(p.saved);p.dir=p.savedDir??p.dir;p.unit=p.savedUnit??p.unit;p.dirty=false}
function padStatus(){
 const p=S.pad,map=p.maps[p.dir];return p.enabled?'映射只在游戏位于前台时生效。':(p.dirty?'有未保存的更改　·　':'')+'当前方向已绑定 '+map.filter(Boolean).length+' / 24 项'
}
function highlightPad(i,active=true){
 const p=S.pad;if(S.page!=='pad')return;
 const mark=pick('.padMark'),model=pick('.modelPad'),desc=pick('#padWhich');
 if(!mark||!model)return;
 const [x,y]=axisSpots[i]||[50,50];mark.style.left=x+'%';mark.style.top=y+'%';
 const name=DATA.names[i],key=p.maps[p.dir][i]||'未绑定';
 desc.textContent=p.dir?name+'  →  '+key:key+'  →  '+name;
 if(!reduced.matches)model.style.transform=active?`perspective(620px) rotateX(${(50-y)*.21}deg) rotateY(${(x-50)*.25}deg) scale(1.045)`:'none'
}
function renderPad(anim=true){
 const p=S.pad,map=p.maps[p.dir],r=p.tab?[16,24]:[0,16],dd=['键鼠 → 手柄','手柄 → 键鼠'];
 p.dirty=JSON.stringify(p.maps)!==JSON.stringify(p.saved)||(p.savedDir!=null&&(p.savedDir!==p.dir||p.savedUnit!==p.unit));
 const rows=map.map((value,i)=>{
  if(i<r[0]||i>=r[1])return '';
  const text=DATA.names[i],a=p.enabled?'disabled':'';
  return `<div class="bindcell" data-id="${i}"><button class="bindMain" data-a="padBind/${i}" ${a} aria-label="${text}，${esc(value||'未绑定')}"><b>${text}</b><span class="trim ${value?'hotkey':''}">${esc(value||'点击绑定')}</span></button>${icon('x','padClearOne/'+i,'清除 '+text,dis(!value||p.enabled))}</div>`
 }).join('');
 const devices=p.dir?`<h3>实体手柄</h3><div class="note mt8">${p.unit===0?'自动选择已连接的手柄。':'使用 '+p.unit+' 号手柄。'}${environment.padNote||''}</div>${select('手柄编号','padUnit',['自动选择','手柄 1','手柄 2','手柄 3','手柄 4'],p.unit,'block mt',p.enabled)}`:
 `<div class="between"><h4>虚拟手柄驱动</h4>${status(p.driver?'就绪':'未安装',p.driver?'success':'warn')}</div><div class="note mt8">ViGEmBus 1.22.0　·　Nefarius</div><div class="row mt8 tight">${!p.driver&&p.bundled&&p.driverState==='Missing'?B('一键安装驱动','driverInstall','secondary'):B('驱动详情','driver','secondary')}${B('重新检测','driverCheck','bare','refresh')}</div>`;
 sub.innerHTML=`<div class="mapping">
 <div class="between padDirection">${seg(dd,p.dir,'padDir','direction',p.enabled)}<span class="note">${p.enabled?'先停止映射，再修改绑定或切换方向。':'两个方向分别保存，每次启用一个。'}</span></div>
 <div class="mapBody"><div class="stack mapSide">
 <div class="card previewPad"><div class="between"><b>${p.dir?'手柄输入':'手柄输出'}</b><span class="captionText">${map.filter(Boolean).length} 个绑定</span></div>
 <div class="modelPad"><i class="padPic"></i><i class="padMark"></i></div><div id="padWhich"></div></div>
 <div class="card deviceInfo">${devices}</div>
 <div class="card mapHelp"><h4>Game Bar 弹窗</h4><div class="note mt4">${p.repair?'已应用，可随时撤销。':'连接虚拟手柄时出现提示？'}</div>${B(p.repair?'撤销修复':'修复弹窗','repair','linkBtn')}</div>
 </div>
 <div class="mapRight"><div class="between">${seg(['常用按键','摇杆方向'],p.tab,'padTab','padTab')}${B('清空当前方向','padClear','bare','trash',dis(p.enabled||!map.some(Boolean)))}</div>
 <div class="bindgrid">${rows}</div>${p.tab?`<div class="card axisNotice"><h3>摇杆方向</h3><p class="note mt8">${p.dir?'推动手柄摇杆时触发所选键，松开摇杆即停止。':'把 W、A、S、D 分配到左摇杆的四个方向。点击右侧键位即可更改。'}</p>${B('设为 WASD','padWasd','secondary mt','',dis(p.enabled))}</div>`:''}</div>
 </div></div>${foot(padStatus(),B('关闭','goBack','quiet')+B('保存配置','padSave','btn','',dis(p.enabled))+B(p.enabled?'停止映射':'保存并启用','padEnable','primary',p.enabled?'stop':'play'))}`;
 highlightPad(p.focus,false);
 const g=pick('.bindgrid');
 g.onpointerover=e=>{const v=e.target.closest('.bindcell');if(v){p.focus=+v.dataset.id;highlightPad(p.focus)}};
 g.onpointerleave=()=>highlightPad(p.focus,false);
 pick('.modelPad').onpointermove=e=>{const r=e.currentTarget.getBoundingClientRect(),x=(e.clientX-r.left)/r.width*100,y=(e.clientY-r.top)/r.height*100;
  let best=Infinity;axisSpots.forEach(([a,b],i)=>{if(i<r0||i>=r1)return;const d=(x-a)**2+(y-b)**2;if(d<best){best=d;p.focus=i}});highlightPad(p.focus);many('.bindcell').forEach(el=>el.classList.toggle('identify',+el.dataset.id===p.focus))};
 const r0=p.tab?16:0,r1=p.tab?24:16;
 pick('.modelPad').onpointerleave=()=>{highlightPad(p.focus,false);many('.bindcell').forEach(el=>el.classList.remove('identify'))};
 pick('.modelPad').onclick=()=>{if(!p.enabled)run('padBind/'+p.focus)};
 if(anim)stagger(many('.bindcell',sub),7,15);
 refreshChrome()
}
