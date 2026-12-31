const paletteNames=['晨曦','深海','青竹','初雪'];
const swatchColors=['c9350b ff560a ff9056 ffd3ab','234293 3d80f1 76b4ff b5e3ff','0e554c 149078 52c99b b7efca','6477a6 a1b1d8 d7e3f4 ffffff'];
function fan(i){
 let colors=swatchColors[i].split(' ');
 return `<i class="fan">${colors.map((c,j)=>`<i style="--turn:${j*20-34}deg;--next:${j*29-48}deg;--delay:${j*26}ms;background:linear-gradient(145deg,#${c},#${colors[Math.max(j-1,0)]})"></i>`).join('')}<b></b></i>`
}
function showFans(){
 if(reduced.matches)return;
 many('.fan',sub).forEach((el,i)=>many('i',el).forEach((leaf,j)=>animate(leaf,[{transform:'rotate(-35deg) scale(.84)'},{transform:'rotate('+(j*20-34)+'deg)'}],540,'cubic-bezier(.19,1.41,.3,1)',i*64+j*35)))
}
function renderLook(initial=true){
 const l=S.look,use=l.custom&&l.useCustom,
 row=(title,notes,extra)=>`<div class="settingRow"><div class="grow"><h4>${title}</h4><div class="note">${notes}</div></div>${extra}</div>`;
 const icons=seg(['<i class="brand-pic"></i>跟随系统','<i class="brand-pic whitelogo"></i>浅色','<i class="brand-pic blacklogo"></i>深色'],['auto','light','night'].indexOf(l.icon),'iconStyle','icons');
 const range=(title,k)=>`<label class="settingRange">${title}<input type="range" min="0" max="100" value="${l[k]}" data-i="wallRange/${k}" style="--pos:${l[k]}%"><output>${l[k]}%</output></label>`;
 sub.innerHTML=`<div class="appearance">
 <div class="between"><h2>主题颜色</h2>${B(l.night?'切换到日间':'切换到夜间','night','quiet',l.night?'sun':'moon')}</div>
 <div class="fans">${paletteNames.map((v,i)=>B(fan(i)+'<b>'+v+'</b><span>'+I('check',16)+'</span>','palette/'+i,'fanBtn','',`aria-pressed="${l.palette===i}"`)).join('')}</div>
 <div class="sheet iconStyle">${row('程序图标','窗口、任务栏和托盘使用同一图标。',icons)}</div>
 <div class="between bgHeading"><h2>背景图片</h2><div class="row tight">${B(l.wall?'隐藏壁纸':'显示壁纸','lookToggle/wall','btn')}${B('查看原图','fullWall','quiet','expand')}</div></div>
 <div class="sheet paperEdit"><div class="wallEditor">
 <button class="wallSample" data-a="fullWall" aria-label="预览背景原图"><i></i></button>
 <div class="wallMeta"><b class="trim" ${use?'translate="no"':''}>${esc(use?l.wallTitle:'零层 · 迷廊')}</b><p class="note">${use?'自选背景':'内置背景　·　1600 × 1000'}</p>
 <div class="row tight mt8">${B(l.custom?'更换图片':'选择图片','uploadWall','secondary')}${l.custom?B(use?'使用默认':'使用自选','useCustom','bare')+icon('trash','removeWall','移除自选背景'):''}</div></div></div>
 <div class="ranges">${range('水平位置','x')}${range('垂直位置','y')}${range('背景压暗','dark')}</div></div>
 <input id="fileIn" type="file" accept="image/jpeg,image/png,image/bmp,.jpg,.jpeg,.png,.bmp" hidden>
 <p class="note uploadNote">可拖入 JPG、PNG 或 BMP 图片，最大 40 MB。图片留在当前页面，关闭后清除。</p>
 <div class="sheet toggles">
 ${row('动态壁纸','背景缓慢移动，最小化时暂停。',toggle(l.pan,'lookToggle/pan','动态壁纸'))}
 ${row('音量联动',environment.audioInfo,toggle(l.audio,'lookToggle/audio','音量联动'))}
 ${row('界面动画','切页、卡片、水波与日夜切换。',B('预览动效','sampleMotion','linkBtn','play',dis(!l.motion))+toggle(l.motion,'lookToggle/motion','界面动画'))}
 </div>
 <div class="between lookbottom"><span class="note">Mimi-mods　4.11.2.10</span>${B('仅供非商业使用　/　许可与署名','credits','bare')}</div>
 </div>`;
 const file=pick('#fileIn'),drop=pick('.paperEdit');
 file.onchange=()=>loadWall(file.files?.[0]);
 drop.ondragover=e=>{e.preventDefault();drop.classList.add('dragging')};drop.ondragleave=()=>drop.classList.remove('dragging');
 drop.ondrop=e=>{e.preventDefault();drop.classList.remove('dragging');loadWall(e.dataTransfer.files[0])};
 if(initial)showFans()
}
function loadWall(f){
 if(!f)return;
 if(!/\.(jpe?g|bmp|png)$/i.test(f.name)||f.size>40*1024*1024||!['image/jpeg','image/png','image/bmp','image/x-ms-bmp'].includes(f.type)){toast('请选择不超过 40 MB 的 JPG、PNG 或 BMP 图片。',true);return}
 const src=URL.createObjectURL(f),img=new Image(),current=S.look;
 const fail=()=>{URL.revokeObjectURL(src);toast('无法显示图片，请换一张试试。',true)};
 img.onerror=fail;img.onload=()=>{
  if(img.naturalWidth*img.naturalHeight>8e7){fail();return}
  if(S.look!==current||S.page!=='look'){URL.revokeObjectURL(src);return}
  if(current.custom)URL.revokeObjectURL(current.custom);
  environment.wall?.(f);Object.assign(current,{custom:src,wallTitle:f.name,useCustom:true,wall:true});applyLook();renderLook(false);pop(pick('.wallSample'))
 };img.src=src
}
function fullWall(){
 const view=dialog('查看背景图片','<div class="originalPic"></div>',B('返回管理器　Esc','dismiss','btn'),{w:878,cls:'wallView'});
 animate(pick('.originalPic',view.el),[{transform:'scale(.9)'},{transform:'none'}],430)
}
function credits(){
 const items=['DawnUI','ViGEm.NET','Mimi-mods','早期 MIT 版本','Uiverse Galaxy','WebView2 SDK','WebView2 组件声明','ViGEmBus · Nefarius'];
 const body=`<div class="card"><div class="row"><div class="logoTiny"><i class="brand-pic"></i></div><div class="grow"><h3>Mimi-mods　4.11.2.10</h3><div class="note">米米世界大玉　·　xxbbm</div></div><span class="badgeOn">仅供非商业使用</span></div>
 <div class="divider"></div><p>界面与交互设计　米米世界大玉<br>项目沿用清晨方白晓的 DawnUI 与 Uiverse Galaxy 的部分组件。游戏和工坊内容归各自权利人所有。</p></div>
 <div class="stack mt">${items.map((t,i)=>B(`<span>${t}</span><span>${i===7?'BSD-3-Clause':i>4?(i===5?'Microsoft':'Notices'):[0,2].includes(i)?'PolyForm Noncommercial 1.0.0':'MIT'}</span>`,'license/'+i,'licRow')).join('')}</div>`;
 dialog('许可与署名',body,B('关闭','dismiss','primary'),{w:526})
}
function choosePalette(i,b){
 const l=S.look;l.palette=+i;applyLook();
 many('.fanBtn',sub).forEach((v,j)=>v.setAttribute('aria-pressed',j===+i));
 pop(b);if(!reduced.matches)many('.fan i',b||pick('.fanBtn[aria-pressed=true]')).forEach((leaf,j)=>{
  animate(leaf,[{transform:'rotate(0)'},{transform:'rotate('+(j*27-46)+'deg)',offset:.74},{transform:'rotate('+(j*20-34)+'deg)'}],445,'cubic-bezier(.22,1,.41,1)',j*34)
 })
}
function lookFlag(k,btn){
 const l=S.look;l[k]=!l[k];if((k==='pan'||k==='audio')&&l[k])l.wall=true;
 applyLook();btn?.setAttribute('aria-checked',l[k]);
 if(k==='wall'||k==='pan'||k==='audio')pick('[data-a="lookToggle/wall"]').textContent=l.wall?'隐藏壁纸':'显示壁纸';
 if(k==='motion'){pick('[data-a="sampleMotion"]').disabled=!l.motion;environment.preference?.('motion',l.motion?'on':'off')}
}
Object.assign(actions,{
 palette:choosePalette,lookToggle:lookFlag,
 iconStyle:(i,b)=>{S.look.icon=['auto','light','night'][i];applyLook();const el=b.closest('.seg');el.style.setProperty('--i',i);many('button',el).forEach((n,j)=>n.setAttribute('aria-pressed',+i===j));pop(pick('.brand'))},
 uploadWall:()=>pick('#fileIn')?.click(),fullWall,
 useCustom:()=>{S.look.useCustom=!S.look.useCustom;S.look.wall=true;applyLook();renderLook(false)},
 removeWall:()=>confirmBox('移除自选图片？','<p>恢复内置背景，原图片会保留。</p>','移除',()=>{environment.wall?.(null);URL.revokeObjectURL(S.look.custom);Object.assign(S.look,{custom:'',wallTitle:'',useCustom:false});applyLook();renderLook(false)},{danger:true}),
 resetLook:()=>confirmBox('恢复默认外观？','<p>恢复初雪配色、图标和背景位置。保留已经选择的本地图片。</p>','恢复默认',()=>{
 const old=S.look;S.look={...buildLook(),custom:old.custom,wallTitle:old.wallTitle,night:old.night};applyLook();environment.preference?.('motion',S.look.motion?'on':'off');renderLook();toast('已恢复默认外观。')}),
 license:i=>info('许可原文','<pre class="noticeText">'+esc(DATA.licenses[+i])+'</pre>','返回',{w:644}),
 sampleMotion:()=>{showFans();stagger(many('.toggles .settingRow'),9,86);pop(pick('.wallSample'));animate(pick('.brand-pic'),[{transform:'rotate(0)'},{transform:'rotate(-10deg) scale(1.12)'},{transform:'none'}],640)}
});
onInput.wallRange=(k,el)=>{S.look[k]=+el.value;el.style.setProperty('--pos',el.value+'%');el.nextElementSibling.textContent=el.value+'%';applyLook()};
