function setPad(state,onlyStatus=false){
 const p=S.pad;
 if(!onlyStatus&&state.fresh)state.maps=padDefaults().maps;
 if(!onlyStatus)Object.assign(p,state,{saved:copy(state.maps),savedDir:state.dir,savedUnit:state.unit,dirty:false});
 else for(const key of ['driver','bundled','driverState','repair'])p[key]=state[key];
}
function driverPanel(){
 const p=S.pad;
 const title={Ready:'已就绪',Unavailable:'暂不可用',Missing:'未安装',Restart:'需要重启'}[p.driverState]||'请重新检测';
 const help=p.bundled?'已内置官方离线安装包，安装前会核验文件。Windows 将请求管理员授权，完成后自动检测。':'当前是精简构建，完整发行版内置离线安装包。';
 const h=dialog('虚拟手柄驱动',`<div class="card"><div class="between"><b>ViGEmBus 1.22.0</b>${status(title,p.driver?'success':'warn')}</div>
 <p class="note mt8">键鼠转手柄需要这个驱动。手柄转键鼠可以直接使用。</p></div><p class="mt">${help}</p><p class="mt8 note">原作者　Nefarius Software Solutions e.U.　·　BSD-3-Clause</p>`,B('关闭','dismiss')+B('重新检测','driverCheck','btn','refresh')+(p.bundled&&p.driverState==='Missing'?B('一键安装驱动','driverInstall','primary'):''),{w:456});h.driver=true
}
async function savePad(enable){
 const p=S.pad;
 if(enable&&p.enabled){
  if(!await perform('','padStop'))return false;
  p.enabled=false;renderPad(false);toast('映射已停止。');return true
 }
 if(enable&&!p.maps[p.dir].some(Boolean)){toast('请先绑定至少一个按键。',true);return false}
 if(enable&&!p.dir&&!p.driver){driverPanel();return false}
 const result=await perform('','padSave',{number:p.dir,unit:p.unit,rows:p.maps,flag:enable});
 if(!result)return false;
 p.saved=copy(p.maps);p.savedDir=p.dir;p.savedUnit=p.unit;p.dirty=false;p.enabled=result.enabled;
 if(S.page==='pad')renderPad(false);toast(enable?'映射已启用，切出游戏会自动暂停。':'两个方向的绑定均已保存。');return true
}
Object.assign(actions,{
 padDir:i=>{const p=S.pad;p.dir=+i;p.tab=0;p.focus=0;renderPad();pop(pick('.previewPad'))},
 padTab:i=>{S.pad.tab=+i;S.pad.focus=+i?16:0;renderPad()},
 padBind:i=>{
  const p=S.pad;if(p.enabled)return;p.focus=+i;highlightPad(p.focus,true);
  keyCapture(p.dir?'按下 '+DATA.names[i]+' 时输出哪个键？':'哪个键触发 '+DATA.names[i]+'？',key=>{
   const m=p.maps[p.dir];m[i]=key;renderPad(false);pop(pick('.bindcell[data-id="'+i+'"]'));if(!p.dir&&m.filter(v=>v===key).length>1)toast(key+' 将同时触发多个手柄键。')
  },{single:true,choices:['空格','E','F','左 Ctrl','鼠标左键','鼠标右键','鼠标侧键 1','滚轮向上']})
 },
 padClearOne:i=>{const p=S.pad;p.maps[p.dir][i]='';p.focus=+i;renderPad(false)},
 padClear:()=>confirmBox('清空当前方向的绑定？','<p>另一方向的配置会保留。保存前仍然可以放弃修改。</p>','确认清空',()=>{S.pad.maps[S.pad.dir].fill('');renderPad()},{danger:true}),
 padWasd:()=>{S.pad.maps[S.pad.dir].splice(16,4,'W','S','A','D');renderPad();toast('已设为 WASD')},
 padSave:()=>savePad(false),padEnable:()=>savePad(true),driver:driverPanel,
 driverCheck:async()=>{
   const wasOpen=topDialog()?.driver;if(wasOpen)closeDialog(true);
   const state=await perform('检查驱动','padState');
   if(state){setPad(state,true);renderPad(false);if(wasOpen)driverPanel();else toast(state.driver?'驱动已就绪。':'虚拟手柄驱动暂不可用。',!state.driver)}
 },
 driverInstall:async()=>{
   if(topDialog()?.driver)closeDialog(true);
   const result=await perform('安装虚拟手柄驱动','driver',{},{line:'正在核对官方安装包并等待 Windows 授权…',hint:'ViGEmBus 1.22.0　·　Nefarius Software Solutions e.U.'});
   if(result===null)return;
   if(result==='Restart'){info('需要重启','<p>安装完成，请重启电脑再启用虚拟手柄。</p>');return}
   const state=await perform('重新检测驱动','padState');
   if(state){setPad(state,true);renderPad(false);toast(state.driver?'驱动已就绪，可以启用映射。':'驱动暂时不可用，请重启电脑后重新检测。',!state.driver,4000)}
 },
 repair:()=>{
   const undo=S.pad.repair;
   confirmBox(undo?'撤销 Game Bar 修复？':'修复 Game Bar 弹窗？',
    '<p>'+(undo?'移除本工具添加的处理项。':'仅当当前账户缺少 ms-gamebar 处理程序时才补充，已有设置会保留。')+'</p>','确认',async()=>{
      const active=await perform('正在检查 Game Bar','repair',{flag:undo});
      if(active!==null){S.pad.repair=active;renderPad(false);toast(active?'已应用修复。':'已撤销修复。')}
    })
 }
});
onChange.padUnit=(_,b)=>{S.pad.unit=+b.value;renderPad(false);pop(pick('.deviceInfo'))};
