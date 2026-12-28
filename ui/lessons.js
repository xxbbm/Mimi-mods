// Use the actual controls in their current state, without changing a binding,
// running a macro or sending simulated input to a game.
const lessonInfo={
 back:{key:'guide',title:'模组安装',summary:'选择模组、应用更改和恢复'},
 pad:{key:'padGuide',title:'手柄映射',summary:'选择方向、绑定按键和启用'},
 macro:{key:'macroGuide',title:'按键宏',summary:'录制动作、预览和紧急停用'}
};
const lessonState={back:'',pad:'',macro:''};
function loadLessons(data){
 for(const [id,lesson] of Object.entries(lessonInfo))lessonState[id]=data?.[lesson.key]||'';
}
function recordLesson(id,value){
 lessonState[id]=value;environment.guide?.(value,lessonInfo[id].key)
}
function guidedEntry(id){
 return !!environment.autoGuide&&(id==='pad'||id==='macro')&&!['skipped','complete'].includes(lessonState[id])
}
function controllerSteps(){
 const p=S.pad,physical=p.dir===1;
 let device=physical?'插好手柄，通常选「自动选择」就行。连接了多个手柄时，可以手动选编号。':
   p.driver?'驱动已经就绪，可以直接绑定按键。以后连不上虚拟手柄时，点「重新检测」。':
   p.bundled&&p.driverState==='Missing'?'点「一键安装驱动」，按 Windows 提示完成安装。装好后点「重新检测」，看到「就绪」就可以了。':
   '键鼠模拟手柄需要 ViGEmBus。打开「驱动详情」查看状态，装好后点「重新检测」。';
 return [
  {target:'.padDirection .direction',r:17,side:'below',title:'先选映射方向',
   text:'用键盘和鼠标模拟手柄，选「键鼠 → 手柄」。用实体手柄操作键盘和鼠标，就选另一个方向。'},
  {target:'.deviceInfo',r:21,side:'right',title:physical?'选择实体手柄':'检查虚拟手柄驱动',text:device},
  {target:'.bindgrid',r:17,side:'left',title:'点一项，绑定按键',
   text:p.enabled?'先在右下角停止映射，再点要改的那一项。按下新的键，或点旁边的 × 清除绑定。':
     p.tab?'点要调整的摇杆方向，再按一个键。点旁边的 × 可以清除这项绑定。':
     physical?'点手柄上的一个按键，再按想让它输出的键鼠按键。点旁边的 × 可以清除绑定。':
     '例如点 A 再按空格，游戏就会把空格当成手柄的 A 键。点旁边的 × 可以清除绑定。'},
  {target:'.padTab',r:17,side:'below',title:'单独设置摇杆',
   text:'切到「摇杆方向」，给上下左右分别绑键。点「设为 WASD」可以一次设好左摇杆的四个方向。'},
  {target:'.footbar',r:18,side:'above',title:'保存，或者立即启用',
   text:'「保存配置」只保存。点「保存并启用」后，回到游戏窗口试一下。要改键，先点「停止映射」。'}
 ]
}
function macroSteps(){
 return [
  {target:'.macroSide>.between,#presetList',r:19,side:'right',title:'选择或新建一个宏',
   text:'点名字查看已有的宏，或点「新建」自己做一个。左边的小方框决定哪些宏会一起启用。'},
  {target:'.mPair',r:15,side:'below',title:'设置触发键和生效窗口',
   text:'点「触发键」，按下想用的快捷键。再选对应的游戏窗口，避免切到别的窗口时误触。'},
  {target:'.macroConfig .modes,.timings,#macroExplain',r:16,side:'below',title:'选一种执行方式',
   text:'按次执行会跑完指定次数。按住连发，松开就停。开关循环按一次开始，再按一次停止。'},
  {target:'.sequenceCard',r:21,side:'left',title:'录制一段操作',
   text:'点「录制」，在录制区按键或点鼠标。按 F11 完成，Esc 取消。也可以自己添加按键和等待。'},
  {target:'.sequenceCard>.between:last-child',r:14,side:'above',title:'先预览一轮',
   text:'在动作列表里调整顺序和时长，单位是毫秒。点「预览一轮」只会高亮步骤，不会真的发送按键。'},
  {target:'.footbar',r:18,side:'above',title:'勾好要用的宏',
   text:'只想存起来，点「保存配置」。要在游戏里用，先在左侧勾选，再点「保存并启用」。'},
  {target:'#tools [data-a="panic"]',r:20,side:'below',title:'记住 F12',
   text:'如果连发或循环停不下来，按 F12 可以紧急停用全部宏。也可以点这里的「紧急停用」。'}
 ]
}
