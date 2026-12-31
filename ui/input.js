const mouseKeys=['滚轮双向','滚轮向上','滚轮向下','鼠标左键','鼠标右键','滚轮按下','鼠标侧键 1','鼠标侧键 2'];
const keyGroups={
 '鼠标':mouseKeys,'常用键':['空格','回车','退格','Tab','Esc','大写锁定','左 Shift','右 Shift','左 Ctrl','右 Ctrl','左 Alt','右 Alt'],
 '字母':'ABCDEFGHIJKLMNOPQRSTUVWXYZ'.split(''),'数字':'1234567890'.split(''),
 '方向和导航':['↑','↓','←','→','Home','End','Page Up','Page Down','Insert','Delete'],
 '功能键':Array.from({length:12},(_,i)=>'F'+(i+1)),'符号':['~','-','=','[',']','\\',';',"'",',','.','/'],
 '小键盘':Array.from('0123456789+-*/.',s=>'小键盘 '+s)
};
// Use the physical key for shortcuts too. With Shift or Num Lock off, e.key
// may be a symbol or navigation label the native VK parser cannot read.
function codeName(e){
 const map={Space:'空格',Enter:'回车',Backspace:'退格',Escape:'Esc',ShiftLeft:'左 Shift',ShiftRight:'右 Shift',ControlLeft:'左 Ctrl',ControlRight:'右 Ctrl',AltLeft:'左 Alt',AltRight:'右 Alt',CapsLock:'大写锁定',ArrowLeft:'←',ArrowRight:'→',ArrowUp:'↑',ArrowDown:'↓',PageDown:'Page Down',PageUp:'Page Up',Backquote:'~'};
 const extra={NumLock:'Num Lock',ScrollLock:'Scroll Lock',Pause:'Pause',NumpadEnter:'回车',
  NumpadAdd:'小键盘 +',NumpadSubtract:'小键盘 -',NumpadMultiply:'小键盘 *',NumpadDivide:'小键盘 /',NumpadDecimal:'小键盘 .',
  Minus:'-',Equal:'=',BracketLeft:'[',BracketRight:']',Backslash:'\\',Semicolon:';',Quote:"'",Comma:',',Period:'.',Slash:'/'};
 if(e.metaKey||e.key==='Meta')return '';
 if(Object.hasOwn(extra,e.code))return extra[e.code];
 if(/^Numpad[0-9]$/.test(e.code))return '小键盘 '+e.code.slice(-1);
 if(/^(Key[A-Z]|Digit[0-9])$/.test(e.code))return e.code.slice(-1);
 if(e.key==='Unidentified'||e.key==='Process')return '';
 const key=map[e.code]||(e.key?.length===1?e.key.toUpperCase():e.key||'');
 return Object.values(keyGroups).some(list=>list.includes(key))?key:''
}
function modifiers(ev){return [ev.ctrlKey?'Ctrl':'',ev.shiftKey?'Shift':'',ev.altKey?'Alt':''].filter(Boolean)}
function chord(main,mods=[]){return [...mods,main].join(' + ')}
function keyCapture(title,callback,opts={}){
 const choices=opts.choices||['空格','E','F','鼠标左键','鼠标右键','滚轮向上'];
 const accept=(v,ev={})=>{
  if(!v){toast('不支持这个键，请换一个。',true);return}
  if((opts.trigger||opts.macro)&&(v==='F12'||v==='Esc')){toast('F12 为紧急停用键，Esc 用于取消。',true);return}
  if(opts.trigger&&['滚轮向上','滚轮向下','滚轮双向'].includes(v)){toast('请选择键盘或鼠标按键作为触发键。',true);return}
  if(opts.macro&&opts.single&&isWheelStep(v)){toast('滚轮只能用于点击动作。',true);return}
  if(opts.trigger&&/ (Alt|Shift|Ctrl)$/.test(v)){toast('请按下主键。',true);return}
  const mods=opts.single||/ (Alt|Shift|Ctrl)$/.test(v)?[]:modifiers(ev);
  closeDialog(true);callback(chord(v,mods))
 };
 const modal=dialog(esc(title),`<div class="capture" tabindex="0" role="button" aria-label="在这里录入鼠标按键"><div class="pulseKey">${I('keyboard',30)}</div><h3>按下按键，或在这里点鼠标</h3><div class="note mt8">${opts.single?'本项只接受单键':opts.trigger?'支持 Ctrl、Shift、Alt 组合':'也能录入组合键和鼠标滚轮'}　·　Esc 取消</div></div>
 <div class="between mt"><span class="note">也可以直接选择</span>${opts.trigger?B('E + 鼠标左键','comboE','linkBtn'):''}</div>
 <div class="row wrap tight mt8">${choices.map((x,i)=>B(esc(x),'capturePick/'+i,'key')).join('')}</div>`,B('取消','dismiss','btn'),{w:470});
 modal.choose=i=>accept(choices[i]);
 modal.keyboard=e=>{
  if(e.repeat)return;
  if(['Control','Alt','Shift'].includes(e.key)&&!opts.single){modal.mod=e.code;pick('.capture h3',modal.el).textContent=modifiers(e).join(' + ')+' + …';return}
  modal.mod=null;accept(codeName(e),e)
 };
 modal.keyup=e=>{if(modal.mod===e.code){modal.mod=null;if(!opts.trigger)accept(codeName(e),e);else pick('.capture h3',modal.el).textContent='请按下主键或组合键'}};
 const area=pick('.capture',modal.el);
 area.oncontextmenu=e=>e.preventDefault();
 area.onpointerdown=e=>{
  e.preventDefault();const key=['鼠标左键','滚轮按下','鼠标右键','鼠标侧键 1','鼠标侧键 2'][e.button];if(!key)return;
  area.setPointerCapture?.(e.pointerId);area.onpointerup=end=>{end.preventDefault();area.onpointerup=null;accept(key,e)}
 };
 area.addEventListener('wheel',e=>{e.preventDefault();if(e.deltaY)accept(e.deltaY<0?'滚轮向上':'滚轮向下',e)},{passive:false});
 modal.combo=()=>accept('E + 鼠标左键');return modal
}
actions.capturePick=i=>topDialog()?.choose?.(i);actions.comboE=()=>topDialog()?.combo?.();
