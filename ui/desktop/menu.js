// MM shortcuts come from ETBControls.ini and never touch the game's Input.ini.
async function openMenuSettings(){
 if(appBusy)return;
 if(!S.back.dir&&!environment.menuPreview){
  confirmBox('游戏内设置','<p>选择《逃离后室》的安装目录，读取已安装的 MM 菜单。</p>','选择游戏目录',()=>pickFolder('back',openMenuSettings));
  return
 }
 const prev=topDialog(),state=await perform(null,'menuRead');
 if(!state||prev!==topDialog())return;
 if(!state.ready){
  const why=state.found?'当前 MM 菜单版本过旧。':'尚未安装 MM 菜单。';
  info('游戏内设置','<p>'+why+'</p><p>请先在后室模组库安装新版菜单组合。</p>');return
 }
 const labels=['后室导航','上移','下移','向左','向右','武器商店','射击','换弹','检视','房间管理'];
 const ids=state.shortcuts?[9,0,5]:[],keys=state.keys.slice(),sizes=state.sizes.slice();
 const shortcuts=state.shortcuts?`<div class="mmKeys">${ids.map(i=>B('<span>'+labels[i]+'</span><kbd></kbd>','mmKey/'+i,'mmKey')).join('')}</div>
  <div class="mmHint note" role="status"></div>`:'<div class="card note">安装新版自动寻路后，即可设置菜单快捷键。</div>';
 const sliders=['菜单大小','聊天框宽度','聊天框高度'].map((label,i)=>
  `<label class="mmRange"><span>${label}</span><input type="range" data-i="mmScale/${i}" min="${i?60:75}" max="${i?150:135}" step="1"><output></output></label>`).join('');
 const body=`<h3 class="mmHeading">菜单快捷键</h3>${shortcuts}
  <div class="between mmSize"><h3 class="mmHeading">界面大小</h3>${B('还原大小','mmReset','bare','undo')}</div>
  <div class="prefBox">${sliders}</div>`;
 const note=environment.menuPreview?'网页体验只保留本次修改。':'退出游戏后保存，重启游戏生效。';
 const footer='<span class="grow note">'+note+'</span>'+B('取消','dismiss','quiet')+B('确认保存','mmSave','primary','check','disabled');
 const dlg=dialog('游戏内设置',body,footer,{w:478,cls:'mmSettings'});
 const rows=many('.mmKey',dlg.el),ranges=many('.mmRange input',dlg.el),hint=pick('.mmHint',dlg.el),save=pick('[data-a="mmSave"]',dlg.el);
 let editing=-1;
 function refresh(error=''){
  dlg.gameKey=editing<0?null:receive;
  rows.forEach((btn,n)=>{
   const i=ids[n],active=editing===i;
   btn.setAttribute('aria-pressed',active);btn.classList.toggle('edited',keys[i]!==state.keys[i]);
   pick('kbd',btn).textContent=active?'请按键':keys[i]
  });
  if(hint){
   const stock=ids.filter(i=>state.stock.includes(keys[i]));
   hint.textContent=error||(editing!==-1?'按下新键，按 Esc 取消录入。':stock.length?
    stock.map(i=>keys[i]).join(' / ')+(state.mapped?' 已绑定游戏操作，可能同时触发。':' 也是游戏默认键，可能同时触发。'):'点击要修改的动作，再按一个键盘按键。');
   hint.classList.toggle('warn',!!error||(editing===-1&&stock.length>0))
  }
  ranges.forEach((input,i)=>{
   input.value=sizes[i];input.style.setProperty('--pos',100*(sizes[i]-input.min)/(input.max-input.min)+'%');
   input.nextElementSibling.textContent=sizes[i]+'%'
  });
  pick('[data-a="mmReset"]',dlg.el).disabled=sizes.every(n=>n===100);
  save.disabled=editing!==-1||(!ids.some(i=>keys[i]!==state.keys[i])&&sizes.every((n,i)=>n===state.sizes[i]))
 }
 function receive(e){
  if(e.key==='Escape'){editing=-1;refresh();return}
  const key=codeName(e);
  if(key==='F1'&&editing!==9){refresh('F1 只用于房间管理。');return}
  if(key==='M'&&editing!==0){refresh('M 只用于后室导航。');return}
  if(!state.allowed.includes(key)){refresh('不支持这个键，请换一个。');return}
  const other=keys.indexOf(key);
  if(other>=0&&other!==editing){refresh('这个键已用于「'+labels[other]+'」，请换一个。');return}
  keys[editing]=key;editing=-1;refresh()
 }
 dlg.mmKey=i=>{editing=editing===i?-1:i;refresh()};
 dlg.mmScale=(i,v)=>{editing=-1;sizes[i]=v;refresh()};
 dlg.mmReset=()=>{editing=-1;sizes.fill(100);refresh()};
 dlg.mmSave=async()=>{
  if(appBusy||save.disabled)return;
  const ok=await perform('保存游戏内设置','menuSave',{number:state.number,names:ids.map(i=>keys[i]),selected:sizes});
  if(ok&&topDialog()===dlg){closeDialog(true);toast(environment.menuPreview?'已保存到本次预览。':'游戏内设置已保存。')}
 };
 refresh()
}
Object.assign(actions,{
 menuOpen:openMenuSettings,mmKey:i=>topDialog()?.mmKey?.(+i),mmReset:()=>topDialog()?.mmReset?.(),mmSave:()=>topDialog()?.mmSave?.()
});
onInput.mmScale=(i,el)=>topDialog()?.mmScale?.(+i,el.valueAsNumber);
