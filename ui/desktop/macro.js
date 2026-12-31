function saveData(){
 return S.macro.macros.map(m=>({...m,hold:m.mode===1?m.hold:0,steps:m.steps.map(([kind,key,ms])=>({kind,key,ms}))}))
}
async function saveMacro(enable){
 const c=S.macro;if(enable&&c.active){panic();return true}
 const selected=c.macros.filter(m=>m.on);
 if(enable&&!selected.length){toast('请先勾选要启用的宏。',true);return false}
 for(const [i,m] of c.macros.entries()){
  let issue=checkMacro(m,m.on&&enable,selected);
  if(enable&&m.on&&!issue&&macroTriggerConflict(m,selected))issue='同一窗口中的触发键冲突，请调整或取消勾选。';
  if(enable&&m.on&&!issue&&S.pad.enabled&&macroPadConflict(m,S.pad))issue='按键宏与手柄映射共用按键，请改键或先停用其中一项。';
  if(issue){c.idx=i;renderMacro();toast(issue,true,3600);return false}
 }
 const result=await perform('','macroSave',{flag:enable,macros:saveData()});
 if(!result)return false;
 c.saved=copy(c.macros);c.dirty=false;c.active=result.active;c.edited=true;
 savedPresets={back:c.saved,left:c.saved};
 if(S.page==='macro')renderMacro(false);toast(enable?'已启用 '+selected.length+' 条宏。F12 可紧急停用。':'已保存到本机。');return true
}
function panic(){
 stopMacroPreview();
 if(topDialog()?.recording)closeDialog(true);
 notify('panic')
}
Object.assign(actions,{
 macroToggle:i=>{const c=S.macro;c.macros[i].on=!c.macros[i].on;macroAside();macroUpdate()},
 macroSelect:i=>{S.macro.idx=+i;renderMacro()},
 macroNew:()=>macroNew(),macroCopy:()=>macroNew(true),
 macroDel:()=>confirmBox('删除这条宏？',`<p>将从当前列表移除「${esc(currentM().name)}」。</p>`,'删除',()=>{const c=S.macro;c.macros.splice(c.idx,1);c.idx=Math.max(0,c.idx-1);renderMacro()},{danger:true}),
 addWait:()=>appendSteps([[3,'',100]]),
 stepRemove:i=>{currentM().steps.splice(+i,1);renderMacro(false)},
 stepUp:i=>reorder(+i,+i-1),stepDown:i=>reorder(+i,+i+1),
 clearSteps:()=>confirmBox('清空全部动作？','<p>当前宏的触发键和执行方式会保留。</p>','清空',()=>{currentM().steps=[];renderMacro(false)},{danger:true}),
 previewSteps:playSteps,macroSave:()=>saveMacro(false),macroEnable:()=>saveMacro(true),panic,
 macroRecord:()=>recordPanel(),
 macroExport:async()=>{if(await perform('','macroExport',{macros:saveData()}))toast('按键宏已导出。')},
 macroImport:async()=>{
   const c=S.macro,source=await perform('','macroImport');
   if(!source?.length)return;
   confirmBox('导入按键宏',`<p>用文件中的 ${source.length} 条宏替换编辑列表？导入后所有宏默认停用。</p>
    <div class="card mt diskText" translate="no">${source.map(m=>esc(m.name)).join('、')}</div>`,'确认导入',()=>{
      c.macros=source;c.idx=0;renderMacro();toast('请检查每项动作和生效窗口，确认后再勾选。')
   })
 }
});
onChange.macroTarget=(_,el)=>{
 const m=currentM(),v=+el.value;
 if(v<3||v===3&&m.exe){m.target=v;macroUpdate();if(v===2)toast('这条宏将匹配所有前台窗口，请谨慎选择。',true);return}
 const box=dialog('选择其他程序',`<p>按进程名匹配。只填程序名，例如 Game.exe，无需填写路径。</p><input class="block mt" aria-label="程序名" type="text" value="Game.exe" maxlength="64">`,B('取消','dismiss')+B('使用此程序','targetDone','primary'),{cancel:()=>renderMacro(false)});
 box.target=()=>{const name=pick('input',box.el).value.trim().replace(/\.exe$/i,'');if(!name||/[\\/:*?"<>|]/.test(name)){toast('请填写程序名称，不能含有路径。',true);return}
 m.exe=name+'.exe';m.target=3;closeDialog(true);renderMacro(false)}
};
actions.targetDone=()=>topDialog()?.target();
