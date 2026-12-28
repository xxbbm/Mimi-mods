function job(title,phases,done,opts={}){
 let elapsed=opts.from||0,clock=0,pause=false;const length=opts.duration||1750;
 const stop=()=>{clearInterval(clock);appBusy=false};
 const box=dialog(title,`<div class="card"><div class="between"><strong class="workText">${phases[0]}</strong><b class="workPc">0%</b></div><div class="meter mt"><i></i></div><div class="mt8 between note"><span class="workAside">${opts.label||'演示进度'}</span><span>${opts.right||'Mimi-mods'}</span></div></div>`,opts.pause?B('暂停','jobPause','btn','pause')+B('稍后继续','jobLeave','primary'):'',{locked:true,w:454,cleanup:stop});
 appBusy=true;
 const line=pick('.workText',box.el),bar=pick('.meter i',box.el),pc=pick('.workPc',box.el),extra=pick('.workAside',box.el);
 const draw=()=>{const pct=Math.min(elapsed/length,1);line.textContent=phases[Math.min(phases.length-1,Math.floor(pct*phases.length))];bar.style.setProperty('--p',pct*100+'%');pc.textContent=Math.floor(pct*100)+'%';if(opts.progress)extra.textContent=opts.progress(pct,pause)};
 draw();clock=setInterval(()=>{
   if(pause||document.hidden)return;
   elapsed+=55;draw();if(elapsed>=length){stop();if(topDialog()===box){closeDialog(true,true);done?.()}}
 },55);
 box.pause=b=>{pause=!pause;b.innerHTML=I(pause?'play':'pause')+(pause?'继续':'暂停');draw()};
 box.leave=()=>{closeDialog(true);opts.pause?.(elapsed)};
 return box
}
function restScreen(quit){
 cleanDialogs();stopMacroPreview();deckCtrl?.settle();
 if(quit){S.pad.enabled=false;S.macro.active=false;discardPad();discardMacro();S.keys.data=copy(S.keys.saved);S.keys.dirty=[]}
 const choices=quit?B('重新打开 Mimi-mods','wake','primary'):B('打开 Mimi-mods','wake','primary')+B('托盘菜单','tray','btn');
 dialog(quit?'已退出 Mimi-mods':'已最小化到托盘',`<div class="standby"><i class="brand-pic"></i><p>${quit?'点下方按钮重新体验，保留当前配色。':'双击图标恢复窗口，右键点开托盘菜单。'}</p></div>`,choices,{w:386,cls:'restDialog',layer:'restScreen',locked:true,ready:n=>{
  const mark=pick('.brand-pic',n);mark.ondblclick=()=>run('wake');if(!quit)mark.oncontextmenu=e=>{e.preventDefault();run('tray')}
 }})
}
Object.assign(actions,{
 jobPause:(_,b)=>topDialog()?.pause?.(b),jobLeave:()=>topDialog()?.leave?.(),
 min:()=>restScreen(false),exit:appExit,exitNow:()=>restScreen(true),
 wake:()=>{cleanDialogs();go(S.page,{force:true})},
 tray:()=>dialog('托盘菜单',`<div class="stack tight">${B('打开 Mimi-mods','wake','choice')}${B('停用全部宏　F12','panic','choice','',dis(!S.macro.active))}${B('退出 Mimi-mods','exitNow','choice red')}</div>`,'',{w:294}),
 maximize:()=>notifySite({expand:true}),
});
