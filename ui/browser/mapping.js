function driverPanel(){
 const p=S.pad;
 const h=dialog('虚拟手柄驱动',`<div class="card"><div class="between"><b>ViGEmBus 1.22.0</b>${status(p.driver?'已就绪':'未安装',p.driver?'success':'warn')}</div><p class="note mt8">键鼠转手柄需要此驱动。手柄转键鼠可以直接使用。</p></div>
 <p class="mt">启动器内置官方离线安装包，作者为 Nefarius Software Solutions e.U.。网页仅演示，不会安装驱动。</p>`,B('关闭','dismiss')+B('重新检测','driverCheck','btn','refresh')+B(p.driver?'演示重新安装':'一键安装驱动','driverDemo','primary'),{w:448});h.driver=true
}
function savePad(enable){
 const p=S.pad;if(enable&&p.enabled){p.enabled=false;renderPad(false);toast('映射已停止，可以继续编辑。');return true}
 if(enable&&!p.maps[p.dir].some(Boolean)){toast('请先绑定至少一个按键。',true);return false}
 if(enable&&!p.dir&&!p.driver){driverPanel();return false}
 if(enable&&S.macro.active&&p.maps[p.dir].some(k=>k==='F12'||S.macro.saved.some(m=>m.on&&m.trigger===k&&k))){
   info('触发键冲突','<p>手柄映射和已启用的宏使用了同一个按键，请修改绑定或先停用宏。</p>');return false}
 p.saved=copy(p.maps);p.dirty=false;if(enable)p.enabled=true;
 renderPad(false);toast(enable?'已演示启用映射，不发送真实输入。':'两个方向的绑定已在本次预览中保存。');return true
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
 driverCheck:()=>{if(topDialog()?.driver)closeDialog(true);job('重新检测驱动',['查找 ViGEmBus 服务','检查虚拟手柄连接'],()=>{toast(S.pad.driver?'ViGEmBus 已就绪。':'未安装驱动。');renderPad(false)},{duration:980})},
 driverDemo:()=>{closeDialog(true);job('演示驱动安装',['准备离线安装包','安装 ViGEmBus','重新检测驱动'],()=>{S.pad.driver=true;S.pad.driverState='Ready';renderPad(false);info('驱动已就绪','<p>演示完成，可以试用键鼠转手柄了。电脑上的驱动没有变化。</p>')})},
 repair:()=>{const p=S.pad;confirmBox(p.repair?'撤销 Game Bar 修复？':'修复 Game Bar 弹窗？',`<p>${p.repair?'撤销后，连接手柄时可能再次出现提示。':'如果看到「获取打开此 ms-gamebar 链接的应用」，可以在这里修复或撤销。'}</p><div class="card mt note">本次仅演示界面，不修改系统设置。</div>`,p.repair?'撤销修复':'修复弹窗',()=>{p.repair=!p.repair;renderPad(false);toast(p.repair?'已演示修复，可随时撤销。':'已撤销演示修复。')})}
});
onChange.padUnit=(_,b)=>{S.pad.unit=+b.value;renderPad(false);pop(pick('.deviceInfo'))};
