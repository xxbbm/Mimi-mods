function l4Install(plan,opts={}){
 const d=S.left;
 if(!d.dir){pickFolder('left',()=>l4Install([...new Set([...d.installed,...plan])],opts));return}
 if(!d.supported){info('需要核对游戏版本','<p>当前模组包适配 2.2.4.3 版，已停止写入。</p>');return}
 const set=new Set(plan),conflicts=[];
 const pairs=[['3860967510','3394272978'],['star','3259412196'],['2425626138','3731703876'],['3373677931','3777878059'],['3850032508','342871992'],['3011835566','2530625461'],['3673055436','3576501343'],['3576501343','3566800973']];
 let allHQ=set.has('2624992654')&&[...DATA.cover,'star'].some(id=>set.has(id));
 if(allHQ)conflicts.push(['2624992654','guns']);
 for(const [a,b] of pairs)if(set.has(a)&&set.has(b))conflicts.push([a,b]);
 if(conflicts.length){
  const included=conflicts.map(row=>row.includes(opts.solo)?row.indexOf(opts.solo):row.findIndex(i=>!d.installed.includes(i))).map(v=>v<0?0:v);
  const label=id=>id==='guns'?'保留单件枪皮':l4name(id);
  const html=conflicts.map(([a,b],i)=>`<div class="choiceLine"><h4>${esc(byId(a)?.part||'版本')}</h4>${select('保留的版本 '+(i+1),'conflict/'+i,[label(a),label(b)],included[i],'grow')}</div>`).join('');
  const modal=confirmBox('选择要保留的版本',`<p>下面的选项不能同时启用。每组保留一个，其余项目维持原选择。</p><div class="card mt conflictChoices">${html}</div>`,'预览更改',()=>{
    conflicts.forEach(([a,b],i)=>{const drop=included[i]?a:b;if(drop==='guns'){[...DATA.cover,'star'].forEach(id=>set.delete(id))}else set.delete(drop)});
    l4Install([...set],opts)
  },{w:525});modal.chooseConflict=(i,v)=>included[i]=v;return
 }
 let extra='';
 if(set.has('3407095274')&&!set.has('3404846348')){set.add('3404846348');extra='自动补上「肾上腺素快速救援」依赖。'}
 const wanted=[...set],requires=wanted.some(id=>['star','3860967510'].includes(id))&&!d.patch,versions=opts.versions||d.versions;
 const add=wanted.filter(id=>!d.installed.includes(id)),remove=d.installed.filter(id=>!set.has(id)),replace=wanted.filter(id=>d.installed.includes(id)&&(d.damaged?.includes(id)||variants[id]&&versions[id]!==d.live[id]));
 const missingPack=add.length+replace.length>0||requires;
 if(!add.length&&!remove.length&&!replace.length&&!requires){info('无需更改','<p>所选模组与当前安装状态一致。</p>');return}
 requireL(()=>{
  const group=(label,ids,color)=>ids.length?`<div class="sheet strip mt8"><h4 class="${color}">${label} ${ids.length} 项</h4><div class="planItems mt8">${ids.map(id=>`<div><span>${esc(l4name(id))}</span><small>${esc(variants[id]?.[versions[id]]||byId(id).part)}</small></div>`).join('')}</div></div>`:'';
  const html=`<p>安装前请退出游戏，核对下列更改。</p>${requires?'<p class="warn mt8">所选模组需要 DXVK 和 L4N。将先备份并替换游戏主程序。请确认信任插件来源。</p>':''}
   ${extra?'<p class="mt8">'+extra+'</p>':''}${group('新增',add,'accent')}${group('切换或修复',replace,'accent')}${group('移出',remove,'red')}
   <div class="note mt">保留 ${d.installed.length-remove.length-replace.length} 项　·　加载顺序自动整理</div>`;
  confirmBox(opts.recommend?'推荐方案 · 确认变更':'求生之路 2 · 确认变更',html,add.length+replace.length?'确认安装':'确认卸载',async()=>{
    const result=await perform('应用求生之路 2 模组','leftApply',{names:wanted,star:versions.star,menu:versions.menu,flag:requires},{line:'核对当前安装状态和文件…'});
    if(!result)return;
    const old={installed:d.installed.slice(),versions:{...d.live}},staged=d.chosen.filter(id=>!remove.includes(id));
    setLeft(result.state);
    if(opts.solo)d.chosen=[...new Set([...d.installed,...staged])];
    if(!requires&&!opts.undo)d.before=old;
    renderHere('left');
    dialog('操作完成',`<p class="diskText">${esc(result.note)}</p>${set.has('3673055436')?B('查看通用开镜设置','ads','linkBtn mt8'):''}`,B('查看已安装','installedPage')+B('完成','dismiss','primary'))
  },{w:498,danger:!add.length&&!replace.length})
 },missingPack)
}
function recommendation(modes){
 const wanted=new Set(L4.filter(m=>!variants[m.id]).map(m=>m.id)),d=S.left,ver={...d.versions};
 DATA.groups.forEach(([labels,values],i)=>{
  const pool=[...new Set(values.flatMap(s=>s.split(',')).map(baseID))].filter(v=>v!=='0'&&v!=='-');pool.forEach(id=>wanted.delete(id));
  let choice=values[modes[i]];
  if(choice==='-'){pool.forEach(k=>{if(d.installed.includes(k))wanted.add(k)});return}
  if(choice==='0')return;
  for(const id of choice.split(',')){
    const norm=baseID(id);if(variants[norm])ver[norm]=Number(id.slice(-1))-1;
    if(byId(norm))wanted.add(norm)
  }
 });
 if(modes[13]!==0){
   const only=[...DATA.cover,'star'];for(const key of only)wanted.delete(key);
   if(modes[13]===2){for(const k of [...only,'2624992654','342871992']){wanted.delete(k);if(d.installed.includes(k))wanted.add(k)}}
 }
 return {wanted:[...wanted],ver}
}
function recommend(){
 const d=S.left,defaults=d.defaults||DATA.groups.map(([names,vals],i)=>{
   if([10,11].includes(i))return names.length-2;
   const ix=vals.findIndex(v=>v.split(',').every(id=>{const b=baseID(id);return d.installed.includes(b)&&(!variants[b]||id===b+(d.live[b]+1))}));return Math.max(0,ix)
 });
 const modes=defaults.slice();
 const body=`<p>每组选择一个版本，选「不改」会保留已有设置。成人内容默认不添加。</p>
 <div class="recGrid mt">${DATA.groups.map(([arr],i)=>`<label><b>${arr[0]}</b>${select(arr[0],'recOption/'+i,arr.slice(1),modes[i])}</label>`).join('')}</div>`;
 const modal=dialog('一键安装推荐模组',body,'<span class="note grow" id="recTotal"></span>'+B('恢复推荐','recReset','quiet')+B('取消','dismiss')+B('下一步','recNext','primary'),{w:688});
 function refresh(){
  if(modes[13]===1&&modes[4]===0)modes[4]=1;
  many('select',modal.el).forEach((s,i)=>{s.value=modes[i];s.disabled=modes[13]!==0&&i<=2});
  pick('#recTotal',modal.el).textContent='选中 '+recommendation(modes).wanted.length+' 项　·　自动排列加载顺序'
 }
 modal.reset=()=>{modes.splice(0,modes.length,...defaults);refresh();pop(pick('.recGrid',modal.el))};
 modal.revise=(i,v)=>{modes[i]=v;refresh()};
 modal.run=()=>{const {wanted,ver}=recommendation(modes);closeDialog(true);l4Install(wanted,{recommend:true,versions:ver})};
 refresh()
}

async function cleanReview(){
 const scan=await perform('扫描游戏目录','leftCleanPlan',{},{line:'正在检查本地模组、工坊目录和补丁…',hint:'核对清单前不会改动文件。'});
 if(!scan)return;
 if(!scan.count){info('未发现需要清理的文件','<p>游戏主程序已校验。</p>');return}
 let backup=true;
 const body=`<p>下列文件将移出游戏目录，可能包含你手动安装或从工坊订阅的内容。请先核对。</p><div class="card mt"><h4>共 ${scan.count} 个文件　·　${esc(scan.size)}</h4>
 <div class="planItems mt8 cleanList">${scan.items.map(name=>'<p class="diskText">'+esc(name)+'</p>').join('')}</div></div>
 <div class="mt">${tick(true,'cleanBackup','额外备份所有移出的文件')}</div><p class="note mt8" id="backupInfo">保留备份，完成后会显示存放位置。</p>`;
 const dlg=confirmBox('还原纯净游戏',body,'确认清理并还原',async()=>{
    const result=await perform('正在还原游戏','leftClean',{number:scan.number,flag:backup},{line:'正在重新核对清单…'});
    if(!result)return;
    setLeft(result.state);lcat('all');info('已完成还原','<p class="diskText">'+esc(result.note)+'</p>')
 },{w:562,danger:true});
 dlg.backup=()=>{
   backup=!backup;const b=pick('.checkline',dlg.el);
   b.setAttribute('aria-pressed',backup);pick('.dotbox',b).setAttribute('aria-pressed',backup);
   pick('#backupInfo',dlg.el).textContent=backup?'保留备份，完成后会显示存放位置。':'只保留原有备份及受保护的文件。其他文件移出后无法撤销。'
 }
}
Object.assign(actions,{
 recommend,recNext:()=>topDialog().run(),recReset:()=>topDialog().reset(),
 installedPage:()=>{cleanDialogs();lcat('saved')},
 lundo:()=>{const b=S.left.before;if(b)l4Install(b.installed,{versions:b.versions,undo:true})},
 clean:()=>requireL(cleanReview,false),cleanBackup:()=>topDialog().backup(),
 lcheck:()=>requireL(async()=>{
   const scan=await perform('校验求生之路 2 文件','leftScan',{},{line:'正在检查游戏版本、模组和补丁…'});
   if(!scan)return;
   const d=S.left,chosen=d.chosen,versions=d.versions;setLeft(scan);d.chosen=chosen;d.versions=versions;renderHere('left');
   const issues=(d.packIssue?packAdvice(d):'')+Object.entries(d.warnings).map(([id,text])=>'<p class="diskText mt8">'+esc(l4name(id))+'　'+esc(text)+'</p>').join('');
   info('校验完成',`<div class="card"><div class="between">游戏版本<b>${scan.supported?'2.2.4.3':'版本不匹配'}</b></div><div class="divider"></div><div class="between">已安装模组<b>${d.installed.length} 项</b></div><div class="divider"></div><div class="between">稳定性补丁<b>${d.patch?'已安装':d.restorePatch?'可恢复备份':'未安装'}</b></div></div>${issues||'<p class="mt">未发现缺失或被其他工具改动的模组文件。</p>'}`,'完成',{w:480})
 },false)
});
onChange.recOption=(i,el)=>topDialog().revise(+i,+el.value);
onChange.conflict=(i,el)=>topDialog().chooseConflict(+i,+el.value);
