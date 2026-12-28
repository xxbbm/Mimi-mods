function saveMacro(enable){
 const c=S.macro;if(enable&&c.active){panic();return true}
 const selected=c.macros.filter(m=>m.on);
 if(enable&&!selected.length){toast('请先勾选要启用的宏。',true);return false}
 for(const [i,m] of c.macros.entries()){
  let issue=checkMacro(m,m.on&&enable);
  if(enable&&m.on&&!issue&&selected.some(n=>m!==n&&(m.target===n.target||m.target===2||n.target===2)&&(m.trigger===n.trigger||[m.trigger,n.trigger].includes('E + 鼠标左键')&&[m.trigger,n.trigger].some(t=>['E','鼠标左键'].includes(t)))))issue='同一窗口中的触发键冲突，请调整或取消勾选。';
  if(enable&&m.on&&S.pad.enabled&&S.pad.maps[S.pad.dir].includes(m.trigger))issue='触发键正用于手柄映射，请换键或先停止映射。';
  if(issue){c.idx=i;renderMacro();toast(issue,true,3600);return false}
 }
 c.saved=copy(c.macros);c.dirty=false;c.active=enable;renderMacro(false);toast(enable?'已演示启用 '+selected.length+' 条宏，不向游戏发送按键。':'已保存到本次预览。');return true
}
function panic(){
 const c=S.macro;stopMacroPreview();c.active=false;
 if(topDialog()?.recording)closeDialog(true);
 if(S.page==='macro')renderMacro(false);
 if(S.page==='back')pick('#macro small')?.remove();
 const btn=pick('#popups [data-a="panic"]');if(btn)btn.disabled=true;toast('全部宏已停用。')
}
Object.assign(actions,{
 macroToggle:i=>{const c=S.macro;c.macros[i].on=!c.macros[i].on;macroAside();macroUpdate()},
 macroSelect:i=>{S.macro.idx=+i;renderMacro()},
 macroNew:()=>macroNew(),macroCopy:()=>macroNew(true),
 macroDel:()=>confirmBox('删除这条宏？',`<p>将从当前列表移除「${esc(currentM().name)}」。</p>`,'删除',()=>{const c=S.macro;c.macros.splice(c.idx,1);c.idx=Math.max(0,c.idx-1);renderMacro()},{danger:true}),
 macroTrigger:()=>keyCapture('绑定触发键',k=>{currentM().trigger=k;renderMacro(false);pop(pick('[data-a="macroTrigger"]'))},{trigger:true,choices:['E','F8','F9','F10','鼠标左键','鼠标侧键 1']}),
 macroMode:i=>{currentM().mode=+i;renderMacro(false);animate(pick('.timings'),[{translate:'0 -6px',opacity:0},{translate:'0 0',opacity:1}],230)},
 addStep:()=>keyCapture('添加按键动作',key=>appendSteps([[0,key,50]]),{macro:true}),
 addWait:()=>appendSteps([[3,'',100]]),
 stepEdit:i=>{const s=currentM().steps[i];keyCapture('修改第 '+(+i+1)+' 步',key=>{s[1]=key;macroUpdate();renderSequence()},{single:s[0]!==0,macro:true})},
 stepRemove:i=>{currentM().steps.splice(+i,1);renderMacro(false)},
 stepUp:i=>reorder(+i,+i-1),stepDown:i=>reorder(+i,+i+1),
 clearSteps:()=>confirmBox('清空全部动作？','<p>当前宏的触发键和执行方式会保留。</p>','清空',()=>{currentM().steps=[];renderMacro(false)},{danger:true}),
 previewSteps:playSteps,macroSave:()=>saveMacro(false),macroEnable:()=>saveMacro(true),panic,
 macroRecord:()=>recordPanel(),
 macroExport:()=>confirmBox('导出全部按键宏',`<div class="card"><b>我的按键宏.mmkeys</b><p class="note mt8">共 ${S.macro.macros.length} 条宏。预览将保留一份临时副本，可在「导入」中重新载入。</p></div>`,'保存副本',()=>{S.macro.exported=copy(S.macro.macros);toast('已生成本次预览的临时副本。')}),
 macroImport:()=>{const c=S.macro;const source=c.exported||macroDefaults(c.forGame).macros;
  confirmBox('导入按键宏',`<p>用文件中的 ${source.length} 条宏替换当前列表？导入后需要重新勾选。</p><div class="card mt"><b>${c.exported?'我的按键宏':'演示配置'}.mmkeys</b><p class="note mt8">${source.map(m=>esc(m.name)).join('、')}</p></div>`,'确认导入',()=>{c.macros=copy(source).map(m=>({...m,on:false}));c.idx=0;renderMacro();toast('请检查动作和生效窗口。')})}
});
onInput.mName=(_,e)=>{currentM().name=e.value;macroAside();macroUpdate()};
for(let key of ['repeat','hold','gap'])onInput[key]=(_,el)=>{currentM()[key]=Math.round(+el.value);macroUpdate();pick('#macroExplain').textContent=macroHint()};
onInput.stepTime=(i,el)=>{currentM().steps[i][2]=Math.round(+el.value);macroUpdate();pick('#stepTime').textContent=stepSummary()};
onChange.stepType=(i,el)=>{const s=currentM().steps[i],type=+el.value;s[0]=type;
 if(type===3)s[1]='';else if(!s[1]||type!==0&&(s[1].includes(' + ')||s[1].startsWith('滚轮')))s[1]='E';
 s[2]=[1,2].includes(type)?0:Math.max(1,s[2]||50);stopMacroPreview();macroUpdate();renderSequence();pop(pick('.stepRow[data-index="'+i+'"]'))
};
onChange.macroTarget=(_,el)=>{
 const m=currentM(),v=+el.value;
 if(v<3||v===3&&m.exe){m.target=v;macroUpdate();if(v===2)toast('预览所有前台程序的生效范围。');return}
 const box=dialog('选择其他程序',`<p>按进程名匹配。输入一个示例名称即可预览。</p><input class="block mt" aria-label="程序名" type="text" value="Game.exe" maxlength="64">`,B('取消','dismiss')+B('使用此程序','targetDone','primary'),{cancel:()=>renderMacro(false)});
 box.target=()=>{const name=pick('input',box.el).value.trim().replace(/\.exe$/i,'');if(!name||/[\\/:*?"<>|]/.test(name)){toast('请填写程序名称，不能含有路径。',true);return}
 m.exe=name+'.exe';m.target=3;closeDialog(true);renderMacro(false)}
};
actions.targetDone=()=>topDialog()?.target();
