// Guide and preferences share the host's modal stack. The guide never calls an
// installation, save, driver or macro command, even when a control is highlighted.
const preferences={language:'zh-CN',delay:1},languages=['zh-CN','zh-TW','en'];
const prefsKey='mimi-interface-v1';
let tutorial=null;
function restorePreferences(defaults={}){
 let saved={};
 try{saved=JSON.parse(localStorage.getItem(prefsKey)||'{}')||{}}catch{}
 const code=defaults.language||saved.language;
 preferences.language=languages.includes(code)?code:'zh-CN';
 preferences.delay=[0,1,2].includes(saved.delay)?saved.delay:1;
 revealAfter=[360,680,1250][preferences.delay];
 if(typeof defaults.motion==='boolean')S.look.motion=defaults.motion&&!osMotion.matches;
 languageUI.use(preferences.language);
}
function savePreferences(){
 try{localStorage.setItem(prefsKey,JSON.stringify(preferences))}catch{}
}
function showPreferences(){
 if(appBusy||topDialog())return;
 deckCtrl?.settle();
 const body=`<div class="prefBox">
    <div class="prefLang"><h3>界面语言</h3><div translate="no">${seg(['简体中文','繁體中文','English'],languages.indexOf(preferences.language),'language')}</div></div>
    <div class="prefLine"><h3>夜间模式</h3>${toggle(S.look.night,'prefNight','夜间模式')}</div>
    <div class="prefLine"><h3>界面动画</h3>${toggle(S.look.motion,'prefMotion','界面动画')}</div>
    <div class="prefLine"><h3>悬停展开详情</h3>${seg(['快','标准','慢'],preferences.delay,'prefDelay')}</div>
    ${actions.menuOpen?B('<span>游戏内设置</span><span class="row tight">快捷键与缩放'+I('right',15)+'</span>','menuOpen','prefLine mmEntry','','aria-haspopup="dialog"'):''}
 </div>
 <h3 class="prefSection">新手教程</h3>
 <div class="prefBox">${Object.entries(lessonInfo).map(([id,lesson])=>`<div class="prefGuide"><div><h3>${lesson.title}</h3><p>${lesson.summary}</p></div>${B(lessonState[id]?'重看教程':'查看教程',id==='back'?'reviewGuide':'reviewGuide/'+id,S.page===id?'primary':'secondary')}</div>`).join('')}</div>
 <div class="prefRemoval">${B('导出崩溃记录','exportCrashes','bare exportCrashes')}${B('卸载 Mimi-mods','removeApp','bare removeApp')}</div>
 <div class="prefFoot"><span>Mimi-mods　4.11.2.10</span>${environment.updates?.button()||''}${B('许可与署名','credits','bare')}</div>`;
 dialog('设置',body,'',{w:372,layer:'prefsLayer',cls:'preferences'});
}
function slidePreference(button,i){
 const seg=button.closest('.seg');
 seg.style.setProperty('--i',i);
 many('button',seg).forEach((b,n)=>b.setAttribute('aria-pressed',n===i))
}
function switchLanguage(i,b){
 preferences.language=languages[i];slidePreference(b,+i);
 languageUI.use(preferences.language);savePreferences();
 environment.preference?.('language',preferences.language);
}
function switchMotion(i,b){
 S.look.motion=!S.look.motion;
 b.setAttribute('aria-checked',S.look.motion);
 applyLook();environment.preference?.('motion',S.look.motion?'on':'off');
 const check=pick('[data-a="lookToggle/motion"]',sub),play=pick('[data-a="sampleMotion"]',sub);
 check?.setAttribute('aria-checked',S.look.motion);if(play)play.disabled=!S.look.motion
}
function guideSteps(id){
 if(id==='pad')return controllerSteps();
 if(id==='macro')return macroSteps();
 const dir=S.back.dir;
 return [
  {target:'.pathbar',r:24,side:'below',title:dir?'确认游戏目录':'先找到游戏',
   text:dir?'上方是检测到的游戏目录。如果路径不对，点「选择目录」换成游戏所在的文件夹。':'点「选择目录」，选《逃离后室》的安装文件夹。也可以直接选 Steam 游戏库。'},
  {target:'#deck',r:21,side:'left',title:'点卡片，选模组',
   text:'亮起边框的模组已选中，再点一次取消。鼠标停一会儿，就能看到详细说明。'},
  {target:'#gamefoot',r:18,side:'above',title:'确认后再应用',
   text:S.back.pending?'上次安装没有完成。先点「恢复文件」，再重新选择要安装的模组。':
   '选好目录后，先退出游戏，再点「应用并更新」。确认前看清要安装和移出的模组，装错了可以点「恢复上一步」。'},
  {target:'#pad,#macro',r:22,side:'right',title:'手柄映射和按键宏',
   text:'用键鼠模拟手柄时，可以在「手柄映射」里安装驱动。要录制一串按键，打开「按键宏」。'},
  {target:'nav',r:23,side:'right',title:'从左侧切换',
   text:'在这里改后室按键、管理求生之路 2 模组，或换一套配色。左下角可以切换日夜模式。'},
  {target:'.brand',r:18,side:'right',title:'点 MM 打开设置',
   text:'点左上角的 MM，就能调整语言、动画和卡片展开速度。想再看一遍，选「重看教程」。'}
 ]
}
function guideBounds(selector){
 const a=app.getBoundingClientRect(),items=many(selector,workspace).map(n=>n.getBoundingClientRect());
 const coord=(f,k,origin)=>Math.round((f(...items.map(r=>r[k]))-origin)/scale);
 const x=coord(Math.min,'left',a.left)-5,y=coord(Math.min,'top',a.top)-5;
 return {x,y,w:coord(Math.max,'right',a.left)-x+5,h:coord(Math.max,'bottom',a.top)-y+5};
}
function placeGuide(first=false){
 if(!tutorial)return;
 const {el,steps,index}=tutorial,step=steps[index],spot=pick('.guideFocus',el),panel=pick('.guideCard',el);
 const {x,y,w,h}=guideBounds(step.target);
 Object.assign(spot.style,{left:x+'px',top:y+'px',width:w+'px',height:h+'px',borderRadius:step.r+'px'});
 const left=step.side==='left',right=step.side==='right',bottom=step.side==='below';
 panel.style.width=(left?292:334)+'px';
 const width=panel.offsetWidth,height=panel.offsetHeight;
 const leftPx=right?x+w+16:left?x-width-16:x+w-width;
 const topPx=bottom?y+h+16:step.side==='above'?y-height-16:y+(h-height)/2;
 panel.style.left=Math.max(15,Math.min(910-width,leftPx))+'px';
 panel.style.top=Math.max(15,Math.min(669-height,topPx))+'px';
 if(!first)return;
 animate(panel,[{opacity:0,transform:'translateY(7px) scale(.96)'},{opacity:1,transform:'translateY(-1px) scale(1.008)',offset:.78},{opacity:1,transform:'none'}],310);
}
function renderGuide(first=false,direction=1){
 const {el,steps,index,uid}=tutorial,step=steps[index],last=index===steps.length-1;
 const panel=pick('.guideCard',el),role=pick('.guideProgress',panel);
 role.textContent=(index+1)+' / '+steps.length;
 role.ariaLabel='第 '+(index+1)+' 步，共 '+steps.length+' 步';
 const copy=pick('.guideCopy',panel);
 copy.innerHTML=`<h2 id="${uid}">${step.title}</h2><p id="${uid}-body">${step.text}</p>`;
 panel.setAttribute('aria-describedby',uid+'-body');
 many('.guideDots i',panel).forEach((n,i)=>{n.classList.toggle('now',i===index);n.classList.toggle('past',i<index)});
 pick('[data-a="guideBack"]',panel).hidden=index===0;
 const next=pick('[data-a="guideNext"]',panel);next.textContent=last?(tutorial.source.page!==tutorial.id?'返回原页':'开始使用'):'下一步';
 languageUI.refresh(panel);
 placeGuide(first||direction!==0);
 if(direction)animate(copy,[{opacity:0,transform:'translateX('+7*direction+'px)'},{opacity:1,transform:'translateX(0)'}],265);
 if(!first&&document.activeElement.hidden)panel.focus({preventScroll:true});
}
function startGuide(automatic=false,id='back'){
 if(topDialog()||appBusy||tutorial)return;
 const source={page:S.page,from:S.from,focus:document.activeElement};
 if(!Object.hasOwn(lessonInfo,id))return;
 if(S.page!==id){
   // Render the selected lesson without reloading macros or discarding dirty edits.
   S.page=id;go(id,{instant:true,force:true})
 }
 stopMacroPreview();deckCtrl?.settle();toast('');
 const steps=guideSteps(id);
 const resume=automatic&&/^step[1-6]$/.test(lessonState[id])?Number(lessonState[id].slice(4)):0;
 const handle=dialog('新手教程','','',{layer:'guideLayer',cls:'guideCard',locked:true,cleanup:()=>{tutorial=null}});
 tutorial={...handle,source,steps,id,index:Math.min(resume,steps.length-1),automatic,lastMove:-1000};
 const card=pick('.guideCard',handle.el);
 handle.el.insertAdjacentHTML('afterbegin','<div class="guideFocus" aria-hidden="true"></div>');
 card.innerHTML=`<div class="guideHeading"><span class="guideKicker">${id==='back'?'新手教程':lessonInfo[id].title}</span><span class="guideProgress"></span>${B('跳过教程','guideSkip','bare')}</div>
   <div class="guideCopy" aria-live="polite" aria-atomic="true"></div>
   <div class="guideActions"><span class="guideDots" aria-hidden="true">${steps.map(()=>'<i></i>').join('')}</span>${B('上一步','guideBack','quiet')}${B('下一步','guideNext','primary')}</div>`;
 renderGuide(true);card.focus({preventScroll:true});
 if(automatic&&!resume)recordLesson(id,'started');
 const current=tutorial;
 setTimeout(()=>{if(tutorial===current)placeGuide()},400);
}
function moveGuide(n,e){
 const state=tutorial;if(!state||topDialog()?.el!==state.el||e?.detail>1||e?.repeat)return;
 if(n<0&&!state.index)return;
 if(e?.isTrusted&&performance.now()-state.lastMove<240)return;
 state.lastMove=performance.now();
 if(n>0&&state.index===state.steps.length-1){finishGuide(false);return}
 state.index+=n;renderGuide(false,n);
 if(state.automatic)recordLesson(state.id,state.index?'step'+state.index:'started');
}
function finishGuide(skip){
 if(!tutorial||topDialog()?.el!==tutorial.el)return;
 const {source,automatic,id}=tutorial;
 closeDialog(true,true);
 recordLesson(id,skip?'skipped':'complete');
 // Returning from a replay must preserve the current macro, mapping and keys.
 S.page=source.page;S.from=source.from;
 go(source.page,{instant:true,force:true});
 if(source.focus?.isConnected&&source.focus!==document.body)source.focus.focus({preventScroll:true});
 if(skip&&automatic)toast('点左上角 MM，可以随时重看教程。',false,2700);
}
Object.assign(actions,{
 settings:showPreferences,language:switchLanguage,
 prefNight:(i,b)=>{b.setAttribute('aria-checked',!S.look.night);theme(!S.look.night,b)},
 prefMotion:switchMotion,
 prefDelay:(i,b)=>{slidePreference(b,+i);preferences.delay=+i;revealAfter=[360,680,1250][+i];savePreferences()},
 reviewGuide:id=>{closeDialog(true,true);startGuide(false,id||'back')},
 guideNext:(_,b,e)=>moveGuide(1,e),guideBack:(_,b,e)=>moveGuide(-1,e),guideSkip:()=>finishGuide(true)
});
