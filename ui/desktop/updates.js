// Desktop-only. A version check never downloads or starts an installer.
environment.updates=(()=>{
 let checking=null,offer=null,notified='';
 const chip=document.createElement('button');
 chip.type='button';chip.id='updateChip';chip.dataset.a='reviewUpdate';chip.hidden=true;
 chip.setAttribute('aria-live','polite');
 pick('#heading').after(chip);
 function updateLabel(){
   const label=checking?'正在检查…':offer?.ready?'查看更新':'检查更新';
   for(const button of many('.checkNow',overlay)){
     button.disabled=!!checking;button.textContent=label
   }
   return label
 }
 function button(){return B(updateLabel(),'checkNow','bare checkNow','',dis(!!checking))}
 function remember(result){
   if(!result?.version||!/^\d{1,5}(?:\.\d{1,5}){1,3}$/.test(result.version))return;
   offer=result;
   chip.textContent='新版 '+offer.version;
   chip.hidden=false;
   if(notified!==offer.version){
     if(!topDialog()&&!appBusy)pop(chip);
     notified=offer.version
   }
   updateLabel()
 }
 async function check(manual){
   const host=topDialog();
   if(!checking)checking=invoke('checkRelease').catch(()=>({online:false}));
   updateLabel();
   const query=checking,result=await query;
   if(checking===query)checking=null;
   remember(result);updateLabel();
   if(!manual||!host||topDialog()!==host)return;
   if(offer?.version){review();return}
   if(result?.online)info('已是最新版本','<p>Mimi-mods　4.11.2.10</p>','完成',{w:342});
   else confirmBox('暂时无法检查更新','<p>请检查网络后重试。可以继续使用当前版本。</p>','重试',()=>check(true),{w:370})
 }
 function versions(v){
   return `<div class="updatePair"><div class="fromVersion"><span class="note">当前版本</span><b>4.11.2.10</b></div><div class="nextVersion"><span class="note">最新版本</span><b>${esc(v)}</b></div></div>`
 }
 function review(){
   if(!offer?.version||appBusy||tutorial||checking)return;
   const v=offer.version;
   if(!offer.ready){
     info('发现新版本',versions(v)+'<p>安装器还没发布。稍后可以在 MM 设置里重新检查。</p>','知道了',{w:375});return
   }
   if(offer.saved){downloaded(v);return}
   confirmBox('发现新版本',versions(v)+'<p>只下载新版安装器，完成后由你决定何时安装。已有的模组包会保留。</p>',
     '下载更新',()=>download(v),{no:'稍后再说',w:394})
 }
 async function download(v){
   if(appBusy||!offer?.ready||offer.version!==v)return;
   const result=await perform('下载新版安装器','downloadRelease',{value:v},{
     line:'正在下载并校验安装器…',hint:'下载完成前不会关闭启动器。',cancel:true
   });
   if(!result||result.version!==v)return;
   offer.saved=true;downloaded(v)
 }
 function downloaded(v){
   const detail=versions(v)+'<p>安装器已保存在启动器所在文件夹。打开后，选择原来的安装位置。</p>'+
       '<p class="updateFile" translate="no">Mimi-mods-Setup-'+esc(v)+'.exe</p>';
   if(S.keys.dirty.length||S.pad.dirty||S.macro.dirty){
     info('下载完成',detail+'<p class="mt">还有未保存的更改。请先保存，再点顶部的新版提示。</p>','知道了',{w:405});return
   }
   const note=S.pad.enabled||S.macro.active?'<p class="mt">退出会停止手柄映射和按键宏。</p>':'';
   confirmBox('下载完成',detail+note,'退出并打开安装器',async()=>{
     if(appBusy||!offer?.saved||offer.version!==v)return;
     try{await invoke('openRelease',{value:v})}
     catch(err){offer.saved=false;showError(err)}
   },{no:'稍后安装',w:412})
 }
 Object.assign(actions,{
   checkNow:()=>offer?.ready?review():check(true),
   reviewUpdate:review,
   cancelUpdate:(_,b)=>{b.disabled=true;notify('cancel');b.textContent='正在取消…'}
 });
 return {check,button}
})();
