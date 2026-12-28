function showError(err){
 const message=err?.message||'未能完成此操作，请稍后重试。';
 info('操作未完成','<div class="diskText">'+esc(message)+'</div>','知道了',{w:465})
}
async function perform(title,action,params={},options={}){
 if(appBusy)return null;
 let handle;
 const running=title&&dialog(title,`<div class="card runBar"><div class="between"><strong class="workText">${esc(options.line||'正在处理…')}</strong><b class="workPc"></b></div>
 <div class="meter waiting mt"><i></i></div><div class="note workAside mt8">${esc(options.hint||'完成前请保持启动器打开。')}</div></div>`,options.pause?B('暂停并保留进度','pauseTransfer','secondary','pause'):options.cancel?B('取消下载','cancelUpdate','secondary'):'',{w:444,locked:true});
 if(running)handle={
   update({percent,line,bytes,total}){
    if(line)pick('.workText',running.el).textContent=line;
    if(Number.isFinite(percent)){
     const bar=pick('.meter',running.el);
     bar.classList.remove('waiting');pick('i',bar).style.setProperty('--p',Math.min(percent,100)+'%');
     pick('.workPc',running.el).textContent=Math.floor(percent)+'%'
    }
    if(total)pick('.workAside',running.el).textContent=(bytes/1e9).toFixed(2)+' / '+(total/1e9).toFixed(2)+' GB　·　下载中断可继续'
   }
 };
 appBusy=true;nativeJob=handle;
 try{
   const result=await invoke(action,params);
   if(running&&topDialog()===running)closeDialog(true,true);
   if(result===null&&options.pause){S.left.download=1;l4Footer();toast('已暂停，下次可以继续下载。')}
   return result
 }catch(err){
   if(running&&topDialog()===running)closeDialog(true,true);
   showError(err);return null
 }finally{appBusy=false;nativeJob=null}
}
actions.pauseTransfer=(_,el)=>{notify('cancel');el.disabled=true;el.textContent='正在暂停…'};
