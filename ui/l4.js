const categories=[['all','全部模组'],['0','枪械'],['1','近战'],['6','感染者'],['7','幸存者'],['8','音效'],['11','画质'],['10','物品'],['9','玩法'],['2','优化'],['5','界面与开镜'],['patch','稳定性补丁']];
const L4=DATA.meta.map(([id,cat,part,title,text,caution,size,parts,kind])=>({id,cat,part,title,text,caution,size,parts,kind}));
L4.unshift({id:'star',cat:'0',part:'M16',title:'星月夜 · M16',text:'普通版使用原版检视背景。奶龙版附带额外的检视背景和音效。',caution:'需要 L4N，含第三方插件。与 C.A.R 灭世者二选一。',size:'可选版本',kind:'精选',parts:'3678945376'});
L4.splice(L4.findIndex(x=>x.cat==='5'),0,{id:'menu',cat:'5',part:'主界面',title:'魔女审判 · 艾玛与希罗',text:'更换主菜单的 5 个背景视频。可选有声版或静音版。',caution:'有声版音轨可能与游戏原音乐同时播放。',size:'可选版本',kind:'主界面',parts:''});
const byId=id=>L4.find(m=>m.id===id);
const adultIds=['3043695921','3153660936'];
const variants={star:['普通版','奶龙版'],menu:['有声版','静音版']};
const baseID=id=>id.startsWith('star')?'star':id.startsWith('menu')?'menu':id;
const l4name=id=>byId(id)?.title||'';
function leftDefaults(){return {dir:'',cat:'all',num:0,query:'',pack:false,download:0,installed:[],chosen:[],patch:false,versions:{star:0,menu:1},live:{star:0,menu:1},backups:[],before:null}}
function l4Set(cat){
 const d=S.left;return cat==='saved'?L4.filter(v=>d.installed.includes(v.id)):cat==='wanted'?L4.filter(v=>d.chosen.includes(v.id)):L4.filter(x=>cat==='all'||x.cat===cat)
}
function l4Results(){
 const d=S.left,q=d.query.trim().toLowerCase();
 return l4Set(d.cat).filter(m=>!q||[m.title,m.part,m.id,m.text].join(' ').toLowerCase().includes(q))
}
function l4List(){
 const d=S.left;
 pick('#library').innerHTML=`<div class="between libTitle"><h2>分类</h2>${B('已安装 '+d.installed.length,'lcat/saved','bare '+(d.cat==='saved'?'picked':''))}</div>
 <div class="sheet libBody">${search('搜索模组或工坊编号','modSearch',d.query)}
 <div class="libraryTabs">${categories.map(([id,t])=>B(`<span>${t}</span><small>${id==='patch'?(d.patch?'已安装':''):l4Set(id).length}</small>`,'lcat/'+id,'catTab','',`aria-pressed="${d.cat===id}"`)).join('')}</div></div>`
}
function packHint(d){
 return d.packIssue==='unreadable'?'资源包无法读取':d.packIssue?'资源包损坏':d.pack?'已找到资源包':'可选资源包 2.77 GB'
}
function packAdvice(d){
 if(d.packIssue==='unreadable')return '<p>资源包暂时无法读取。请检查文件权限，关闭占用该文件的程序，再重新检查。</p>';
 return '<p>请将以下资源包移出启动器所在文件夹，再回到本程序点击「下载模组包」。</p><p class="diskText mt8">'+esc(d.packIssue)+'</p>'
}
function l4Footer(pickCount=S.left.chosen.length){
 const d=S.left,changes=d.chosen.filter(id=>!d.installed.includes(id)||variants[id]&&d.versions[id]!==d.live[id]).length+d.installed.filter(id=>!d.chosen.includes(id)).length;
 const needsRepair=d.damaged?.some(id=>d.chosen.includes(id));
 const removeOnly=changes&&!needsRepair&&d.chosen.every(id=>d.installed.includes(id)&&(!variants[id]||d.versions[id]===d.live[id]));
 const main=!d.pack&&!removeOnly?[(d.packIssue?'检查资源包':d.download?'继续下载':'下载模组包'),'l4download','download']:(changes||needsRepair)?['应用选择','l4Apply','check']:['一键安装推荐模组','recommend',''];
 const hnt=d.cat==='patch'?'补丁适配游戏版本 2.2.4.3。':d.cat==='saved'?'点已安装的模组取消选择，应用后移出。':'悬停看说明，右键打开详情和版本选项。';
 pick('#gamefoot').innerHTML=`<div class="hint">${packHint(d)}　·　${hnt}</div>
 <div class="buttons">${B('校验文件','lcheck','bare','refresh')}${B('还原纯净游戏','clean','bare','undo')}${B('推荐方案','recommend','bare')}${B('已选 '+pickCount+' 项','lcat/wanted','bare '+(d.cat==='wanted'?'picked':''))}${d.before?B('撤销上次','lundo','bare'):''}</div>
 ${B(main[0],main[1],'primary big primaryAction',main[2])}`;
}
function renderLeft(){
 l4List();renderLGrid()
}
function l4Header(n=S.left.chosen.length){
 const d=S.left;pick('#summary').textContent='共 93 项　·　已安装 '+d.installed.length+' 项　·　已选 '+n+' 项'
}
function renderLGrid(){
 if(deckCtrl)deckCtrl.destroy();deckCtrl=null;
 const d=S.left,patch=d.cat==='patch',results=l4Results(),pages=Math.max(1,Math.ceil(results.length/12));
 d.num=Math.min(d.num,pages-1);const list=results.slice(d.num*12,d.num*12+12);
 pick('#deckTitle').textContent=patch?'稳定性补丁':d.cat==='saved'?'已安装':d.cat==='wanted'?'已选模组':d.query?'搜索结果':categories.find(c=>c[0]===d.cat)?.[1]||'全部模组';
 pick('#pageNav').innerHTML=!patch&&pages>1?icon('left','lPrev','上一页',dis(d.num===0))+`<small>${d.num+1} / ${pages}</small>`+icon('right','lNext','下一页',dis(d.num>=pages-1)):'';
 pick('#bulk').hidden=patch||!list.length;
 if(patch||!list.length){
   pick('#count').textContent=patch?'适配 2.2.4.3':'0 项';const el=pick('#deck');
   el.innerHTML=patch?patchCards():`<div class="card empty noMods"><b>${d.cat==='saved'?'还没有已安装的模组':d.cat==='wanted'?'还没有选择模组':'没有匹配的模组'}</b><p>${d.query?'可以检查关键词，或试试武器名称。':'先从分类里选择想用的模组。'}</p>${B('查看全部','lcat/all','secondary mt8')}</div>`;
   l4Header();l4Footer();stagger(el.children);return
 }
 const model=list.map(m=>{
  const version=variants[m.id]?.[d.versions[m.id]],spec=version||m.size;
  let text=m.text;
  if(text.length>57)text=text.slice(0,55)+'…';
  return [m.title,m.part+' · '+spec,text,m.caution?'右键查看注意事项与版本':'右键查看详情　·　'+spec]
 });
 const per=arr=>list.flatMap((m,i)=>arr.includes(m.id)?[i]:[]);
 const except=d.chosen.filter(id=>!list.some(x=>x.id===id));
 deckCtrl=makeDeck({items:model,initial:per(d.chosen),getPreset:()=>per(d.installed),
 installed:i=>d.installed.includes(list[i].id),tagFor:(i,on)=>d.installed.includes(list[i].id)?(on?'已装':'移出'):(on?'已选':'未选'),
 changed:(shown,chosen)=>{
  d.chosen=[...except,...[...chosen].map(i=>list[i]?.id).filter(Boolean)];
  pick('#count').textContent='本页 '+shown.size+' / '+list.length;l4Header(except.length+shown.size);l4Footer(except.length+shown.size)
 },details:i=>{deckCtrl?.settle();l4Details(list[i].id)}});
 many('#deck .tile').forEach((n,i)=>{
  n.dataset.item=list[i].id;
  const tag=pick('.label',n);
  if(tag.scrollWidth>151){
    n.classList.add('wideTitle');
    const label=list[i].title;
    const breaks={'3860967510':'APEX 平行步枪|「最高段位」','3394272978':'CODM Krig 6|冰霜巨龙·钻石','3850032508':'APEX R-99S|椎叶䌷特效版','2908694694':'女神异闻录 5|摩尔加纳 S890','2822464525':'崩坏 3 德尔塔|P.S.S.10','3257727778':'APEX G7 Scout|超音速','3474220495':'MW23 奇迹武器|焚烧器','2950904119':'Mega Skyboxes +|Color Correction 2023','3497751804':'Sparks / Tracers|Remastered','2624992654':'L4D2 HQ Models|Reshaded','943916089':'Furniture / Wood|LEGACY'};
    const title=breaks[list[i].id]||label.replace(' · ','|');
    if(title.includes('|')){const [a,b]=title.split('|');tag.innerHTML=`<span>${esc(a)}</span><br>${esc(b)}`;tag.classList.add('intentional')}
  }
  const detail=pick('.long',n);if(detail.textContent.length>58)detail.style.fontSize='12px';
  n.addEventListener('keydown',e=>{if(e.key==='F1'||e.key==='Enter'&&e.altKey){e.preventDefault();l4Details(list[i].id)}})
 });
 stagger(many('#deck .tile'),8,18)
}
function lcat(cat){
 const d=S.left;deckCtrl?.settle();d.cat=cat;d.query='';d.num=0;
 l4List();renderLGrid()
}
function l4Details(id){
 const d=S.left,m=byId(id),has=d.installed.includes(id),sel=d.chosen.includes(id);
 if(!m)return;
 const v=variants[id];let ver=d.versions[id];
 const variant=v?`<h4 class="mt">选择版本</h4>${seg(v,ver,'lver','block mt8')}`:'';
 const html=`<div class="card"><div class="between"><span class="badgeOn">${esc(m.part)}</span>${status(has?'已安装':sel?'已选择':'未安装',has?'success':'')}</div><p class="mt">${esc(m.text)}</p>
 ${m.caution?'<p class="note warn mt8">'+esc(m.caution)+'</p>':''}
 <div class="between note mt"><span class="copyable">${m.parts?'工坊编号　'+esc(m.id==='star'?m.parts:m.id):'主菜单背景视频'}</span><span>${esc(m.size)}</span></div></div>${variant}
 ${id==='3673055436'||id==='3576501343'?B('查看开镜设置','ads','linkBtn mt'):''}${id==='3860967510'||id==='star'?B('查看稳定性补丁','patchPage','linkBtn mt'):''}`;
 const op=dialog(esc(m.title),html,B('关闭','dismiss','quiet')+B(sel?'取消选择':'加入选择','ldSelect','btn')+
 (has?B('卸载','ldRemove','redBtn'):'')+(!has||v?B(has?'应用版本':'单独安装','ldInstall','primary'):''),{w:492});
 op.setVer=i=>{ver=+i;const segm=pick('.seg',op.el);segm.style.setProperty('--i',i);many('button',segm).forEach((n,j)=>n.setAttribute('aria-pressed',j===+i))};
 op.choose=kind=>{
  closeDialog(true);deckCtrl?.settle();const removing=kind==='remove'||(kind==='stage'&&sel);
  if(removing)d.chosen=d.chosen.filter(x=>x!==id);
  else {if(v)d.versions[id]=ver;d.chosen=[...new Set([...d.chosen,id])]}
  renderLGrid();
  if(kind==='stage'){toast(removing?'已移出选择':'已加入选择');return}
  const plan=removing?d.installed.filter(x=>x!==id):[...new Set([...d.installed,id])];
  l4Install(plan,{solo:id})
 }
}
function patchCards(){
 const d=S.left;return `<div class="patchGrid"><div class="row"><div class="card grow"><div class="between"><h3>DXVK</h3>${status(d.patch?'已安装':'待安装',d.patch?'success':'')}</div><p class="note mt8">将 Direct3D 9 转换为 Vulkan，需要显卡驱动支持。</p></div><div class="card grow"><div class="between"><h3>L4N</h3>${status(d.patch?'已安装':'待安装',d.patch?'success':'')}</div><p class="note mt8">包含客户端补丁和着色器，会替换游戏主程序。</p></div></div>
 <div class="card"><h4>Steam 启动选项</h4><div class="between"><code class="copyable">-insecure</code>${B('复制参数','copyLaunch','secondary','copy')}</div><div class="note mt8">请核实插件来源和游戏版本，在允许使用插件的环境里游玩。原有文件会先备份。</div></div>
 <div class="end">${B('开镜设置','ads','quiet')}${B('还原补丁','unpatch','btn','undo',dis(!(d.restorePatch??d.patch)))}${B('安装 DXVK + L4N','patchGo','primary','',dis(d.patch))}</div></div>`
}
function requireL(then,pack=true){
 const d=S.left;if(!d.dir){pickFolder('left',()=>requireL(then,pack));return}
 if(pack&&!d.pack){l4Download(then);return}then()
}
