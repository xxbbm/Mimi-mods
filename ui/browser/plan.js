function l4SaveUndo(d){
 d.before={installed:d.installed.slice(),patch:d.patch,versions:{...d.live}}
}
function l4Restore(){
 const d=S.left,b=d.before;if(!b)return;
 confirmBox('撤销上一次操作？',`<p>恢复这次修改前的 ${b.installed.length} 个已安装模组和对应补丁状态。</p>`,'恢复',()=>{
   d.installed=b.installed.slice();d.chosen=b.installed.slice();d.versions={...b.versions};d.live={...b.versions};d.patch=b.patch;d.before=null;lcat('saved');toast('已恢复上次操作前的状态。')
 })
}
function l4Install(plan,opts={}){
 const d=S.left;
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
 const add=wanted.filter(id=>!d.installed.includes(id)),remove=d.installed.filter(id=>!set.has(id)),replace=wanted.filter(id=>d.installed.includes(id)&&variants[id]&&versions[id]!==d.live[id]);
 const missingPack=add.length+replace.length>0||requires;
 if(!add.length&&!remove.length&&!replace.length&&!requires){info('无需更改','<p>所选模组与当前安装状态一致。</p>');return}
 requireL(()=>{
  const group=(label,ids,color)=>ids.length?`<div class="sheet strip mt8"><h4 class="${color}">${label} ${ids.length} 项</h4><div class="planItems mt8">${ids.map(id=>`<div><span>${esc(l4name(id))}</span><small>${esc(variants[id]?.[versions[id]]||byId(id).part)}</small></div>`).join('')}</div></div>`:'';
  const html=`<p>安装前请退出游戏，核对下列更改。</p>${requires?'<p class="warn mt8">所选模组需要 DXVK 和 L4N。将先备份并替换游戏主程序。请确认信任插件来源。</p>':''}
   ${extra?'<p class="mt8">'+extra+'</p>':''}${group('新增',add,'accent')}${group('替换版本',replace,'accent')}${group('移出',remove,'red')}
   <div class="note mt">保留 ${d.installed.length-remove.length-replace.length} 项　·　加载顺序自动整理</div>`;
  confirmBox(opts.recommend?'推荐方案 · 确认变更':'求生之路 2 · 确认变更',html,add.length+replace.length?'确认安装':'确认卸载',()=>{
    job('应用求生之路 2 模组',['检查游戏与备份',...(requires?['准备稳定性补丁']:[]),'应用选择','整理加载顺序','核对文件'],()=>{
      l4SaveUndo(d);d.installed=wanted.slice();if(requires)d.patch=true;
      if(opts.solo){let keep=d.chosen.filter(id=>!remove.includes(id)&&!d.installed.includes(id));d.chosen=[...new Set([...wanted,...keep])]}else d.chosen=wanted.slice();
      d.versions={...versions};d.live={...versions};renderLeft();
      dialog('操作完成',`<div class="reportNumbers">${[['新增',add.length],['替换',replace.length],['移出',remove.length]].map(([s,n])=>'<div><b>'+n+'</b>'+s+'</div>').join('')}</div><p class="mt">本次预览已更新，加载顺序已整理。</p>${set.has('3673055436')?B('查看通用开镜设置','ads','linkBtn mt8'):''}`,B('查看已安装','installedPage')+B('完成','dismiss','primary'))
    },{duration:2220})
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
 const d=S.left,defaults=DATA.groups.map(([names,vals],i)=>{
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
function cleanReview(){
 const d=S.left;let backup=true;const entries=d.installed.map(k=>[k==='menu'?'还原':'移出',l4name(k),byId(k)?.part]);
 if(d.patch)entries.push(['还原','DXVK 和 L4N','稳定性补丁']);
 if(!entries.length){info('当前为纯净游戏','<p>未发现需要清理的模组或补丁。当前游戏版本为 2.2.4.3。</p>');return}
 const body=`<p>核对将移出游戏目录的内容。确认前不会更改已安装列表。</p><div class="card mt"><h4>文件明细　·　${entries.length} 项</h4><div class="planItems mt8 cleanList">${entries.map(([a,b,c])=>`<div><span>${a}　${esc(b)}</span><small>${esc(c)}</small></div>`).join('')}</div></div>
 <div class="mt">${tick(true,'cleanBackup','额外备份将移出的所有模组和补丁')}</div>
 <p class="note mt8" id="backupInfo">会保留已移出的文件和原有备份。预览只更新临时列表。</p>`;
 const dlg=confirmBox('一键还原纯净游戏',body,'确认清理并还原',()=>{
  job('还原纯净游戏',['核对清单',...(backup?['备份选定项目']:[]),'还原原版程序与主菜单','校验游戏文件'],()=>{
   if(backup)l4SaveUndo(d);else d.before=null;
   d.installed=[];d.chosen=[];d.patch=false;lcat('all');toast('还原演示完成，游戏文件没有变化。')
  })
 },{w:536,danger:true});
 dlg.backup=()=>{backup=!backup;const opt=pick('.checkline',dlg.el);opt.setAttribute('aria-pressed',backup);pick('.dotbox',opt).setAttribute('aria-pressed',backup);
 pick('#backupInfo',dlg.el).textContent=backup?'会保留已移出的文件和原有备份。预览只更新临时列表。':'此次不额外备份，预览中也无法撤销本次清理。'}
}
Object.assign(actions,{
 recommend,recNext:()=>topDialog().run(),recReset:()=>topDialog().reset(),
 installedPage:()=>{cleanDialogs();lcat('saved')},lundo:l4Restore,
 clean:()=>requireL(()=>job('扫描游戏目录',['扫描本地模组','核对工坊目录','查找补丁与备份'],cleanReview,{duration:1170}),false),
 cleanBackup:()=>topDialog().backup(),
 lcheck:()=>requireL(()=>job('校验文件',['核对游戏版本','检查工坊内容','核对主菜单与补丁'],()=>{
   info('校验完成',`<div class="card"><div class="between">游戏版本<b>2.2.4.3</b></div><div class="divider"></div><div class="between">已安装模组<b>${S.left.installed.length} 项</b></div><div class="divider"></div><div class="between">稳定性补丁<b>${S.left.patch?'已安装':'未安装'}</b></div></div><p class="mt">演示清单中没有缺失或冲突的文件。</p>`)
 }),false)
});
onChange.recOption=(i,el)=>topDialog().revise(+i,+el.value);onChange.conflict=(i,el)=>topDialog().chooseConflict(+i,+el.value);
