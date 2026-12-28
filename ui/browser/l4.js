function l4Download(then){
 const d=S.left;if(d.pack){then?.();return}
 const act=()=>job('下载求生之路 2 模组包',['连接 GitHub Releases','下载资源分卷','校验资源分卷','合并模组包'],()=>{
   d.pack=true;d.download=0;renderLGrid();toast('资源包已就绪，可以继续选模组。');then?.()
 },{label:'GitHub',right:'2.77 GB',from:d.download,duration:4950,
 pause:t=>{d.download=t;l4Footer();toast('进度已保留，点击「继续下载」可接着体验。')},
 progress:(p,paused)=>(paused?'已暂停':'演示下载')+'　'+(2.77*p).toFixed(2)+' / 2.77 GB'});
 if(d.download>0){act();return}
 confirmBox('下载求生之路 2 模组包？',`<div class="card row"><i class="leftPic gameMini"></i><div><b>求生之路 2　·　2.77 GB</b><p class="note">包含 93 项可选内容，支持暂停和继续。</p></div></div><p class="mt">这里只演示下载和校验过程，不会实际联网或占用磁盘。</p>`,'开始下载',act)
}
function doPatch(remove=false){
 const d=S.left;
 requireL(()=>confirmBox(remove?'还原稳定性补丁？':'安装 DXVK 和 L4N？',`<p>${remove?'撤销最近一次补丁安装，恢复先前的游戏程序。':'适配 2.2.4.3。L4N 会替换游戏主程序，使用前请确认版本与来源。'}</p><div class="card mt">请先退出游戏。此处只演示备份与校验。</div>`,remove?'确认还原':'确认安装',()=>{
 job(remove?'还原补丁':'安装稳定性补丁',['检查游戏版本','核对本地备份',remove?'还原程序文件':'检查补丁文件','校验完成'],()=>{d.patch=!remove;renderLGrid();toast(remove?'补丁已还原':'补丁已安装')})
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
