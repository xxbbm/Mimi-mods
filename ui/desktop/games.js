// A rescan of an unchanged installation must keep unsaved choices, including
// removed items. Changing directories or applying a plan resets the selection.
function sameInstalled(d,state){
 return !!d.dir && !!state.dir && d.dir.toLowerCase()===state.dir.toLowerCase()
  && d.installed.length===state.installed.length && d.installed.every(id=>state.installed.includes(id));
}
function setBack(state,keep=false){
 const d=S.back;
 if(keep&&!state.pending&&!d.pending&&sameInstalled(d,state)){
  Object.assign(d,state);
  return
 }
 const custom=keep&&!d.dir&&String(d.chosen)!==String(d.restore);
 Object.assign(d,state);
 d.restore=withMenuGroup(d.installed);
 if(keep&&!d.restore.length)d.restore=[0,1,2,11];
 d.chosen=custom?withMenuGroup([...d.chosen,...d.installed]):d.restore.slice()
}
async function locate(p,manual,then){
 if(S.page===p)deckCtrl?.settle();
 const data=await perform(manual?'选择游戏目录':'重新检测游戏',p+(manual?'Folder':'Scan'),{},{
    line:manual?'请在系统窗口中选择游戏文件夹。':'正在核对游戏目录与模组文件…',
    hint:'只会读取安装状态，不会改动游戏。'
 });
 if(!data)return;
 if(p==='back')setBack(data,true);else setLeft(data,true);
 renderHere(p);
 if(data.pending){toast('上次安装未完成，请先恢复上一步。',true,4600);return}
 if(then)then();else toast('已找到《'+gameNames[p]+'》')
}
function pickFolder(p=S.page,then){return locate(p,true,then)}
async function backPlan(remove=false){
 const d=S.back;
 if(!d.dir){pickFolder('back',()=>backPlan(remove));return}
 if(d.pending){rollback();return}
 const target=remove?[]:withMenuGroup(d.chosen);
 const plan=await perform('检查模组变更','backPlan',{selected:target},{line:'正在对比现有文件…',hint:'确认后才会写入游戏目录。'});
 if(!plan)return;
 if(!plan.work.length){info('无需更改','<p>'+esc(plan.summary)+'</p>');return}
 const add=target.filter(i=>!d.installed.includes(i)),del=d.installed.filter(i=>!target.includes(i)),keep=target.filter(i=>d.installed.includes(i));
 const list=(arr,name,cls)=>arr.length?`<div class="card mt8"><h4 class="${cls}">${name} ${arr.length} 项</h4><div class="row wrap tight mt8">${arr.map(i=>'<span class="chip">'+BASEMODS[i][0]+'</span>').join('')}</div></div>`:'';
 const html=`<p>请先退出游戏。应用前会保留一份备份，稍后可恢复。</p>${list(add,'安装','accent')}${list(del,'移出','red')}${list(keep,'保留并检查更新','muted')}<p class="mt8 diskText">${esc(plan.summary)}</p>
 <details class="mt8"><summary>查看文件明细</summary><div class="planItems mt8">${plan.work.map(x=>'<div><small>'+x.op+'</small><span class="diskText">'+esc(x.file)+'</span></div>').join('')}</div></details><p class="note mt8 diskText">${esc(d.dir)}</p>`;
 confirmBox(remove?'卸载后室模组？':'确认模组变更',html,remove?'确认卸载':'确认应用',async()=>{
   const result=await perform(remove?'卸载模组':'应用模组','backApply',{number:plan.number},{line:'正在备份、写入并校验文件…'});
   if(result){setBack(result);renderHere('back');toast(remove?'已卸载，可恢复上一步。':plan.summary)}
   else refreshBack()
 },{w:504,danger:remove})
}
async function refreshBack(){
 try{const state=await invoke('backScan');S.back.undo=state.undo;S.back.pending=state.pending;S.back.scriptUpdate=state.scriptUpdate;
  if(topDialog()){const dlg=topDialog();const clean=dlg.options.cleanup;dlg.options.cleanup=()=>{clean?.();setTimeout(()=>renderHere('back'),0)}}else renderHere('back')
 }catch{}
}
function rollback(){
 const d=S.back;if(!d.undo)return;
 confirmBox(d.pending?'恢复上次中断的安装？':'恢复上次操作前的文件？',
 `<p>会使用游戏文件夹中的备份。你后来手动改过的文件不会被强行覆盖。</p><div class="card mt diskText">${esc(d.dir)}</div>`,'恢复文件',async()=>{
  const result=await perform('恢复上一步','backRestore',{},{line:'正在核对备份并恢复文件…'});
  if(result){setBack(result);renderHere('back');toast('已恢复上一步。')}
 })
}
Object.assign(actions,{
 folder:()=>pickFolder(),scan:()=>locate(S.page,false),
 backApply:()=>{deckCtrl?.settle();backPlan()},backRemove:()=>{deckCtrl?.settle();backPlan(true)},rollback
});
