function setLeft(state,keep=false){
 if(keep && sameInstalled(S.left,state) && S.left.live?.star===state.star && S.left.live?.menu===state.menu){
  Object.assign(S.left,state);
  return
 }
 const d=S.left,chosen=keep&&!d.dir&&d.chosen.length?d.chosen:[],current=keep&&!d.dir?d.versions:{};
 Object.assign(d,state,{chosen:[...new Set([...state.installed,...chosen])],live:{star:state.star,menu:state.menu},before:null});
 d.versions={...d.live};
 for(const key of ['star','menu'])if(chosen.includes(key))d.versions[key]=current[key];
}
function l4Download(then){
 const d=S.left;if(d.pack){then?.();return}
 if(d.packIssue){
  confirmBox(packHint(d),packAdvice(d),'重新检查',async()=>{
   const state=await perform(null,'leftPackStatus');
   if(!state)return;
   Object.assign(d,state);renderHere('left');
   if(d.packIssue){info(packHint(d),packAdvice(d));return}
   if(d.pack){then?.();return}
   d.download=0;l4Download(then)
  });
  return
 }
 const act=async()=>{
  const ready=await perform('下载求生之路 2 模组包','leftDownload',{},{pause:true,line:'正在检查已有文件…',hint:'自动换线路，已校验的文件会保留。'});
  if(ready===true){d.pack=true;d.packIssue=null;d.download=0;renderHere('left');toast('资源包已验证，可以选择模组。');then?.()}
  else if(ready===false)toast('请在本程序重新检查资源包。',true)
 };
 if(d.download>0){act();return}
 confirmBox('下载求生之路 2 模组包？',`<div class="card row"><i class="leftPic gameMini"></i><div><b>求生之路 2　·　2.77 GB</b><p class="note">含 93 项可选内容，支持暂停和继续。</p></div></div><p class="mt">保存在启动器所在文件夹。自动选择较快的下载线路，断线后可续传。下载完成后会校验文件。下载不会改动游戏。</p>`,'开始下载',act)
}
function doPatch(remove=false){
 requireL(()=>confirmBox(remove?'还原稳定性补丁？':'安装 DXVK 和 L4N？',
 `<p>${remove?'将从本地备份恢复先前的游戏程序。':'只适配 2.2.4.3。L4N 会替换游戏主程序并安装第三方插件，请确认信任文件来源。'}</p><div class="card mt diskText">请先退出游戏。<br>${esc(S.left.dir)}</div>`,
 remove?'确认还原':'确认安装',async()=>{
  const result=await perform(remove?'还原补丁':'安装稳定性补丁',remove?'leftRestore':'leftPatch',{},{line:'正在核对游戏版本和备份…'});
  if(result){setLeft(result.state);renderHere('left');toast(result.note)}
 }),!remove)
}
function adsPanel(){
 info('界面与开镜',`<h3>通用开镜</h3><p class="mt8">使用前请确认服务器允许相应插件。以下内容可复制到对应设置。</p>
 <div class="card mt"><h4>Steam 启动选项</h4><div class="between"><code class="copyable">-insecure</code>${B('复制启动参数','copyLaunch','secondary','copy')}</div>
 <div class="divider"></div><h4>游戏控制台</h4><div class="between"><code class="copyable">bind j +alt1</code>${B('复制 J 键命令','copyJ','secondary','copy')}</div></div>
 <p class="note mt">动画开镜不需要上面的按键命令。两种开镜只选一种。</p>`,'知道了',{w:458})
}
Object.assign(actions,{
 lcat,lPrev:()=>{S.left.num--;renderLGrid()},lNext:()=>{S.left.num++;renderLGrid()},
 lver:i=>topDialog().setVer(+i),ldSelect:()=>topDialog().choose('stage'),ldInstall:()=>topDialog().choose('install'),ldRemove:()=>topDialog().choose('remove'),
 l4Apply:()=>{deckCtrl?.settle();l4Install(S.left.chosen.slice())},l4download:()=>l4Download(),patchPage:()=>{cleanDialogs();lcat('patch')},patchGo:()=>doPatch(),unpatch:()=>doPatch(true),ads:adsPanel,copyLaunch:()=>copyText('-insecure'),copyJ:()=>copyText('bind j +alt1')
});
onInput.modSearch=(_,el)=>{S.left.query=el.value;S.left.num=0;renderLGrid()};
