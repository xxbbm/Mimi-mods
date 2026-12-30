function keysDefaults(){
 const data=DATA.kb.map(x=>x[3].slice());
 return {data,saved:copy(data),backup:null,dirty:[]}
}
// The catalogue also includes controller and VR actions. Only show game actions
// editable with a keyboard or mouse. Their IDs stay stable across translations.
const bindingColumns=[
 ['移动','move',['Crouch','Jump','Sprint','MoveForward+','MoveForward-','MoveRight-','MoveRight+','MoveUp+','MoveUp-']],
 ['动作与物品','bag',['Interact','LeanLeft','LeanRight','Use','Secondary','Inventory','ItemSlot1','ItemSlot2','ItemSlot3']],
 ['联机与菜单','people',['Talk','Chat','ChatInteract','PlayerList','ShowIDCard','Settings','Back','Confirm','SkipVideo']]
].map(([title,icon,ids])=>[title,icon,ids.map(id=>DATA.kb.findIndex(row=>row[0]===id))]);
const bindingIds=bindingColumns.flatMap(col=>col[2]);
Object.assign(glyphs,{
 move:'<path d="M12 3v18M3 12h18M9 6l3-3 3 3M9 18l3 3 3-3M6 9l-3 3 3 3M18 9l3 3-3 3"/>',
 bag:'<path d="M9 6V4a1.5 1.5 0 0 1 1.5-1.5h3A1.5 1.5 0 0 1 15 4v2M4 12a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v7a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2Zm4 9v-5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v5M10 10h4"/>',
 people:'<circle cx="9" cy="8" r="4"/><path d="M2 20v-1a5 5 0 0 1 5-5h4a5 5 0 0 1 5 5v1M16 4a4 4 0 0 1 0 8m2 2a5 5 0 0 1 4 5v1"/>',
 wheel:'<rect x="2" y="2" width="13" height="20" rx="6.5"/><path d="M8.5 6v4M20 5v14M17.5 7.5 20 5l2.5 2.5m-5 9L20 19l2.5-2.5"/>'
});
const wheelPair=['滚轮向上','滚轮向下'];
const bindingValues=key=>key==='滚轮双向'?wheelPair.slice():[key];
function bindingLabels(values){
 if(!wheelPair.every(x=>values.includes(x)))return values;
 return [...new Set(values.map(x=>wheelPair.includes(x)?'滚轮双向':x))]
}
function bindingText(values){
 const labels=bindingLabels(values);
 if(!labels.length)return '<span class="kEmpty">未绑定</span>';
 return labels.map(x=>'<span>'+esc(x)+'</span>').join(' / ')
}
function renderKeys(){
 const k=S.keys;
 const row=i=>B('<span>'+esc(DATA.kb[i][1])+'</span><span class="kValue trim">'+bindingText(k.data[i])+'</span>',
   'kSel/'+i,'kRow','','aria-haspopup="dialog"');
 const column=([title,icon,ids])=>`<section class="sheet kColumn"><h3>${I(icon,19)}${title}</h3>${ids.map(row).join('')}</section>`;
 sub.innerHTML=`<div class="keysLayout"><div class="kGuide row">${I('keyboard',19)}点击动作，按下键盘或鼠标按键，再点「确认保存」。</div>
  <div class="kColumns">${bindingColumns.map(column).join('')}</div>
  <div class="between kBottom"><span class="note">请先退出游戏。保存时会自动备份原键位。</span>
  ${B('恢复备份','keyBackup','quiet','undo',dis(!k.backup))}</div></div>`
}
function bindingKeyboard(e){
 // Keep numpad digits identifiable even when Num Lock is off. Never pass
 // a browser-specific key name to the native input parser.
 const extra={NumLock:'Num Lock',ScrollLock:'Scroll Lock',Pause:'Pause',NumpadEnter:'回车',
  NumpadAdd:'小键盘 +',NumpadSubtract:'小键盘 -',NumpadMultiply:'小键盘 *',NumpadDivide:'小键盘 /',NumpadDecimal:'小键盘 .',
  Minus:'-',Equal:'=',BracketLeft:'[',BracketRight:']',Backslash:'\\',Semicolon:';',Quote:"'",Comma:',',Period:'.',Slash:'/'};
 if(e.metaKey||e.key==='Meta')return '';
 if(Object.hasOwn(extra,e.code))return extra[e.code];
 if(/^Numpad[0-9]$/.test(e.code))return '小键盘 '+e.code.slice(-1);
 if(/^(Key[A-Z]|Digit[0-9])$/.test(e.code))return e.code.slice(-1);
 const key=codeName(e);
 return Object.values(keyGroups).some(list=>list.includes(key))?key:''
}
function editBinding(i){
 if(appBusy||topDialog()||!bindingIds.includes(i))return;
 const k=S.keys,current=k.data[i],hint='短按 Esc 取消，长按 Esc 绑定';
 const body=`<div class="kBefore row"><span>当前按键</span><strong>${bindingText(current)}</strong></div>
  <div class="kCapture" role="status" aria-live="polite" aria-atomic="true">
   <div class="kPreview">${I('keyboard',30)}</div><strong>按下新键，或点击鼠标、滚动滚轮</strong>
  </div>
  <div class="kFeedback note" role="status">${hint}</div>`;
 const controls=B('滚轮双向','keyWheel','btn kWheel','wheel','aria-pressed="false"')+
  B('取消','dismiss','quiet')+B('确认保存','keySave','primary','check','disabled');
 let choice='',hold=0;
 function clearHold(){clearTimeout(hold);hold=0}
 const modal=dialog(esc(DATA.kb[i][1]),body,controls,{cls:'kDialog',w:454,cleanup:()=>{
  clearHold();removeEventListener('blur',clearHold);k.dirty=[]
 }});
 addEventListener('blur',clearHold);
 const el=modal.el,area=pick('.kCapture',el),feedback=pick('.kFeedback',el),save=pick('[data-a=keySave]',el);
 function choose(key){
  if(topDialog()!==modal)return;
  clearHold();
  choice=key;
  pick('.kWheel',el).setAttribute('aria-pressed',String(key==='滚轮双向'));
  area.classList.toggle('hasKey',!!key);
  if(!key){
   save.disabled=true;k.dirty=[];
   pick('.kPreview',area).innerHTML=I('keyboard',30);
   pick('strong',area).textContent='不支持这个键，请换一个。';
   feedback.textContent=hint;feedback.classList.remove('warn');return
  }
  const next=bindingValues(key);
  const same=current.length===next.length&&next.every(x=>current.includes(x));
  const conflicts=bindingIds.filter(j=>j!==i&&k.data[j].some(x=>bindingValues(x).some(v=>next.includes(v))));
  k.dirty=same?[]:[i];save.disabled=same;
  pick('.kPreview',area).innerHTML='<b>'+esc(key)+'</b>';
  pick('strong',area).textContent='按错了？直接按另一个键即可。';
  feedback.classList.toggle('warn',!same&&!!conflicts.length);
  feedback.textContent=same?'已是当前按键。':conflicts.length?'与「'+conflicts.map(j=>DATA.kb[j][1]).join('、')+'」共用按键，可能同时触发。':hint;
  pop(pick('.kPreview',area))
 }
 // A tap cancels, but Escape is also a game key (Back and Settings).
 // Disarm the timer on release, another input, blur, or any dialog exit.
 modal.gameKey=e=>{
  if(e.key==='Escape'){
   if(!hold)hold=setTimeout(()=>choose('Esc'),600);
  }else if(e.altKey&&e.key==='F4')closeDialog();
  else choose(bindingKeyboard(e))
 };
 modal.keyup=e=>{if(e.key==='Escape'&&hold)closeDialog()};
 modal.chooseWheel=()=>choose('滚轮双向');
 modal.saveKey=()=>{
  if(!choice||save.disabled||appBusy||topDialog()!==modal)return;
  closeDialog(true,true);saveKeys(i,choice)
 };
 // Capture immediately, even when the pointer is still over the action that
 // opened the dialog. A left click on a dialog control must keep its normal role.
 el.addEventListener('pointerdown',e=>{
  if(topDialog()!==modal||e.button===0&&e.target.closest('button'))return;
  e.stopPropagation();e.preventDefault();
  choose(['鼠标左键','滚轮按下','鼠标右键','鼠标侧键 1','鼠标侧键 2'][e.button])
 },true);
 el.oncontextmenu=el.onauxclick=e=>e.preventDefault();
 el.addEventListener('wheel',e=>{
  e.preventDefault();
  if(e.deltaY)choose(e.deltaY<0?'滚轮向上':'滚轮向下')
 },{passive:false})
}
Object.assign(actions,{
 kSel:i=>editBinding(+i),
 keyWheel:()=>topDialog()?.chooseWheel?.(),
 keySave:()=>topDialog()?.saveKey?.(),
 keyBackup:()=>{if(S.keys.backup&&!topDialog()&&!appBusy)
   confirmBox('恢复按键备份？','<p>将恢复上一次保存前的按键设置。</p>','恢复',restoreKeys)}
});
