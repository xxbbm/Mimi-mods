function pickFolder(p=S.page,then){
 let setup=p==='setup',folder=p==='left'?'Left 4 Dead 2':'EscapeTheBackrooms',suffix=setup?'Mimi-mods':'SteamLibrary\\steamapps\\common\\'+folder;
 const list=['D','E','C'].map(k=>k+':\\'+suffix);
 let selected=setup?S.setup.folder:(S[p].dir||list[0]);
 const remember={value:selected};
 const content=`<p>${setup?'会在选定的磁盘上新建 Mimi-mods 文件夹。':'选中游戏所在的文件夹，或选择 Steam 游戏库。'}</p>
 <div class="stack mt">${list.map((path,i)=>`<button class="pathOption ${path===selected?'picked':''}" data-a="dirPick/${i}">${I('folder',21)}<span class="grow trim"><b>本地磁盘 (${path[0]}:)</b><small>${esc(path)}</small></span>${i===0?'<em class="badgeOn">推荐</em>':i===2?'<em class="badge">系统盘</em>':''}</button>`).join('')}</div>
 <input type="text" aria-label="文件夹路径" data-i="dirEdit" class="mt block" value="${esc(selected)}">
 <div class="note mt8" id="dirHint">此处使用示例目录，不读取电脑上的文件。</div>`;
 const modal=dialog(setup?'选择安装位置':'选择《'+gameNames[p]+'》的目录',content,B('取消','dismiss')+B('使用此目录','dirDone','primary'),{w:525});
 function change(path,write){remember.value=path;many('.pathOption',modal.el).forEach((b,i)=>b.classList.toggle('picked',list[i]===path));if(write)pick('input',modal.el).value=path}
 modal.pick=i=>change(list[i],true);modal.input=v=>change(v,false);
 modal.submit=()=>{
  let v=remember.value.trim().replaceAll('/','\\').replace(/\\+$/,'');if(!/^[A-Za-z]:(\\[^:*?"<>|]*)?$/.test(v)||/[<>*?"|]/.test(v)){pick('#dirHint',modal.el).textContent='请填写盘符开头的完整路径，例如 D:\\'+suffix;pick('#dirHint',modal.el).classList.add('red');return}
  if(setup&&!/\\Mimi-mods$/i.test(v))v+='\\Mimi-mods';else if(!setup&&!v.includes('\\'))v+='\\'+suffix;
  closeDialog(true);
  if(setup){S.setup.folder=v;then?.();return}
  detect(p,v,then)
 }
}
function detect(p,path,then){
 job('检查游戏目录',['正在定位 '+gameNames[p],'正在核对模组清单','正在读取已安装项目'],()=>{
   S[p].dir=path;refreshChrome();go(p,{force:true,instant:true});toast('已识别《'+gameNames[p]+'》的示例目录');then?.()
 },{duration:1080,right:gameNames[p]})
}
function backPlan(remove=false){
 const d=S.back;if(!d.dir){pickFolder('back',()=>backPlan(remove));return}
 const target=remove?[]:withMenuGroup(d.chosen),add=target.filter(i=>!d.installed.includes(i)),del=d.installed.filter(i=>!target.includes(i)),
 keep=target.filter(i=>d.installed.includes(i));
 if(!add.length&&!del.length){info('无需更改','<p>所有已选模组都已安装，当前文件版本一致。</p>');return}
 const list=(arr,name,cls)=>arr.length?`<div class="card mt8"><h4 class="${cls}">${name} ${arr.length} 项</h4><div class="row wrap tight mt8">${arr.map(i=>'<span class="chip">'+BASEMODS[i][0]+'</span>').join('')}</div></div>`:'';
 const html=`<p>请先退出游戏。应用前会保留一份备份，稍后可恢复。</p>${list(add,'安装','accent')}${list(del,'移出','red')}${list(keep,'保留并检查更新','muted')}${target.includes(5)&&target.includes(6)?'<p class="mt8">自动附带第 7 张便条的中文兼容补丁。</p>':''}<div class="note mt trim">${esc(d.dir)}</div>`;
 confirmBox(remove?'卸载后室模组？':'确认模组变更',html,remove?'确认卸载':'确认应用',()=>{
  job(remove?'卸载模组':'应用模组',['备份上一次安装','处理模组文件','核对文件版本','检查依赖关系'],()=>{
   d.undo=d.installed.slice();d.installed=target.slice();d.restore=target.slice();d.chosen=target.slice();go('back',{force:true,instant:true});toast(remove?'已卸载，可恢复上一步':'已应用 '+target.length+' 项模组，可恢复上一步')
  })
 },{w:474,danger:remove})
}
function rollback(){
 let d=S.back;if(!d.undo)return;
 confirmBox('恢复上次操作前的文件？',`<p>恢复后将保留 ${d.undo.length} 项模组。期间手动修改过的文件会保留。</p><div class="card mt">${d.undo.map(i=>BASEMODS[i][0]).join('、')||'恢复到未安装后室模组的状态。'}</div>`,'恢复文件',()=>{
  job('恢复上一步',['核对备份','恢复文件','复核模组清单'],()=>{
    d.installed=d.undo.slice();d.undo=null;d.restore=d.installed.slice();d.chosen=d.installed.slice();go('back',{force:true,instant:true});toast('已恢复上一步')
  },{duration:1380})
 })
}
Object.assign(actions,{
 folder:()=>pickFolder(),dirPick:i=>topDialog().pick(i),dirDone:()=>topDialog().submit(),
 scan:()=>{const g=S.page;detect(g,S[g].dir||'D:\\SteamLibrary\\steamapps\\common\\'+(g==='back'?'EscapeTheBackrooms':'Left 4 Dead 2'))},
 backApply:()=>{deckCtrl?.settle();backPlan()},backRemove:()=>{deckCtrl?.settle();backPlan(true)},rollback
});
onInput.dirEdit=(_,el)=>topDialog().input(el.value);
