function recordPanel(){
 stopMacroPreview();
 const seq=[],held=new Map();
 let t0=performance.now(),last=0,clock,used=0;
 const modal=dialog('录制动作',`<div class="between"><span class="recording row"><i class="pip"></i>正在录制</span><b id="elapsed">0.0 / 60 秒</b></div>
 <div class="capture recordArea mt" tabindex="0"><i class="macroPic"></i><h3>在这里按键或点击鼠标</h3><div class="note">F11 完成　·　Esc 取消</div></div>
 <div class="row wrap mt" id="recorded"></div><p class="note mt8">只接收当前面板中的输入。切出窗口会取消，录制完成后追加到动作序列。</p>`,B('插入示例','recordExample','quiet')+B('取消','dismiss')+B('完成录制','recordDone','primary'),{w:492,cleanup:()=>{clearInterval(clock);held.clear()}});
 modal.recording=true;
 const target=pick('.recordArea',modal.el),tray=pick('#recorded',modal.el),elapsed=pick('#elapsed',modal.el);
 function update(){
  tray.innerHTML=seq.slice(-5).map(x=>'<span class="chip">'+esc(x[0]===3?x[2]+' ms':x[1])+'</span>').join('')+`<span class="note">共 ${seq.length} 步</span>`;
  pop(pick('.chip:last-of-type',tray));if(seq.length>=256)finish()
 }
 function tap(key,duration=55,wait=0){
  if(!key||/^(Esc|F11|F12)$/.test(key)||seq.length>=256)return;
  if(wait>=35&&seq.length<255)seq.push([3,'',Math.min(60000,Math.round(wait))]);
  seq.push(macroTap(key,Math.min(60000,Math.max(1,Math.round(duration)))));
  last=performance.now();pick('h3',target).textContent=key;pop(pick('i',target));update()
 }
 function begin(event,key,id){
  if(!key||event.repeat||held.has(id)||['Control','Shift','Alt','Meta'].includes(event.key))return;
  const start=performance.now();held.set(id,{key:chord(key,modifiers(event)),start,wait:last?start-last:0});
  pick('h3',target).textContent=held.get(id).key;
 }
 function end(id){
  if(!held.has(id))return;const entry=held.get(id);held.delete(id);tap(entry.key,performance.now()-entry.start,entry.wait)
 }
 function finish(){
  if(topDialog()!==modal)return;
  if(!seq.length){if(used>=60){closeDialog(true);toast('没有记录到按键。');return}toast('还没有动作，可以按一个键或插入示例。',true);return}
  closeDialog(true);if(currentM().steps.length+seq.length>256){
   confirmBox('已达到 256 步上限','<p>使用本次录制替换原来的步骤？</p>','替换步骤',()=>{currentM().steps=[];appendSteps(seq)})
  }else{appendSteps(seq);toast('已追加 '+seq.length+' 步。')}
 }
 modal.keyboard=e=>{if(e.key==='F11'){finish();return}begin(e,codeName(e),e.code)};modal.keyup=e=>end(e.code);
 modal.example=()=>{tap('E',55);tap('鼠标左键',65,120);tap('F',62,160)};
 modal.finish=finish;target.oncontextmenu=e=>e.preventDefault();
 target.onpointerdown=e=>{e.preventDefault();target.setPointerCapture?.(e.pointerId);begin(e,['鼠标左键','滚轮按下','鼠标右键','鼠标侧键 1','鼠标侧键 2'][e.button],e.pointerId)};
 target.onpointerup=e=>end(e.pointerId);
 target.addEventListener('wheel',e=>{
  e.preventDefault();
  if(e.deltaY)tap(chord(e.deltaY>0?'滚轮向下':'滚轮向上',modifiers(e)),0,last?performance.now()-last:0)
 },{passive:false});
 clock=setInterval(()=>{used=(performance.now()-t0)/1000;elapsed.textContent=used.toFixed(1)+' / 60 秒';if(used>=60)finish()},100);update()
}
actions.recordExample=()=>topDialog()?.example?.();actions.recordDone=()=>topDialog()?.finish?.();
