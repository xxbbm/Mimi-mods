function keysDefaults(){
 const data=DATA.kb.map(x=>x[3].slice());
 return {data,saved:copy(data),backup:null,query:'',group:0,idx:0,device:0,key:0,mods:[],dirty:[],scroll:0}
}
const kRows=[
 [['Esc',1.16],...'1234567890'.split(''),'-','=',['退格',1.68]],
 [['Tab',1.48],...'QWERTYUIOP'.split(''),'[',']',['\\',1.36]],
 [['大写锁定',1.87],...'ASDFGHJKL'.split(''),';',"'",['回车',1.97]],
 [['左 Shift',2.33],...'ZXCVBNM'.split(''),',','.','/',['右 Shift',2.51]],
 [['左 Ctrl',1.52],['左 Alt',1.45],['空格',6.25],['右 Alt',1.24],['←',1],['↑',1],['↓',1],['→',1]]
];
const keySet=kRows.flatMap(r=>r.map(k=>Array.isArray(k)?k[0]:k));
const shortKey=x=>({'大写锁定':'Caps','退格':'Back','回车':'Enter','空格':'Space','左 Shift':'Shift','右 Shift':'Shift','左 Ctrl':'Ctrl','左 Alt':'Alt','右 Alt':'Alt'}[x]||x);
function keyboard(keys){
 const down=name=>keys.some(x=>x===name||x.endsWith(' + '+name)||(name.startsWith('左 ')&&x.startsWith(name.slice(2)+' + ')));
 const mouse=(name,cl)=>B('','mouseHit/'+mouseKeys.indexOf(name),'mzone '+cl+(down(name)?' hit':''),'',`aria-label="${name}"`);
 return `<div class="keyBoard"><div class="keyGrid">${kRows.map(row=>'<div>'+row.map(item=>{
 const [x,w]=Array.isArray(item)?item:[item,1];return B(esc(shortKey(x)),'keyHit/'+keySet.indexOf(x),'keycap'+(down(x)?' hit':''),'',`style="flex:${w}" aria-label="添加${esc(x)}"`)
 }).join('')+'</div>').join('')}</div><div class="mouseBody">${mouse('鼠标左键','mLeft')}${mouse('鼠标右键','mRight')}${mouse('滚轮按下','mMid')}${mouse('鼠标侧键 1','mSide1')}${mouse('鼠标侧键 2','mSide2')}</div></div>`
}
function keysGroup(){return ['全部操作',...new Set(DATA.kb.map(x=>x[2]))]}
function filteredKeys(){
 const k=S.keys,q=k.query.trim().toLowerCase(),kind=keysGroup()[k.group];
 return DATA.kb.flatMap(([code,name,g],i)=>(!k.group||kind===g)&&(!q||[code,name,...k.data[i]].join(' ').toLowerCase().includes(q))?[i]:[])
}
function renderKeys(){
 const k=S.keys;
 sub.innerHTML=`<div class="keysLayout"><div class="kAside stack">${search('搜索动作或按键','kSearch',k.query)}${select('动作分类','kGroup',keysGroup(),k.group)}<div id="kList" class="grow scroll"></div></div><div class="kDetails scroll"></div></div><div id="keyFoot"></div>`;
 renderKList(true);showBinding()
}
function renderKList(reset=false){
 const k=S.keys,ids=filteredKeys(),el=pick('#kList');
 if(!ids.includes(k.idx)&&ids.length)k.idx=ids[0];
 const top=reset?0:el.scrollTop;
 el.innerHTML=ids.map(i=>B(`<span class="between"><b>${esc(DATA.kb[i][1])}</b><small>${k.dirty.includes(i)?'已改':DATA.kb[i][2]}</small></span><span class="trim">${esc(k.data[i].join('、')||'未绑定')}</span>`,'kSel/'+i,'kRow','',`aria-pressed="${i===k.idx}"`)).join('')||'<div class="empty">没找到匹配的动作</div>';
 el.scrollTop=top;
 if(reset&&ids.includes(k.idx)){const r=pick('button[aria-pressed=true]',el);if(r)el.scrollTop=Math.max(0,r.offsetTop-180)}
}
function showBinding(anim=false){
 const k=S.keys,i=k.idx,keys=k.data[i],el=pick('.kDetails'),[id,name,group]=DATA.kb[i],axis=group==='移动';
 k.dirty=k.data.flatMap((list,j)=>JSON.stringify(list)!==JSON.stringify(k.saved[j])?[j]:[]);
 const ids=filteredKeys();
 pick('#keyFoot').innerHTML=foot(k.dirty.length?'已改 '+k.dirty.length+' 项，退出游戏后保存':'共 '+ids.length+' 项操作',B('恢复备份','keyBackup','quiet','undo',dis(!k.backup))+B('全部恢复默认','keyReset','quiet')+B('保存按键','keySave','primary','save',dis(!k.dirty.length)));
 if(ids.length===0){el.innerHTML='<div class="empty card" style="height:100%"><b>没有匹配的动作</b>换个关键词或清除筛选。'+B('清除筛选','clearFilter','secondary')+'</div>';return}
 const conflicts=DATA.kb.flatMap(([,label,cat],j)=>i!==j&&keys.some(key=>k.data[j].includes(key))?[label]:[]);
 const hint=conflicts.length?`<div class="note warn">与「${conflicts.slice(0,3).join('、')}」共用按键，可能同时触发。</div>`:`<div class="note">${keys.length?'每个键都能独立触发，手柄与 VR 键位不变。':'当前还没有键鼠绑定。'}</div>`;
 const groups=Object.keys(keyGroups),entries=keyGroups[groups[k.device]];
 const heading=`<div class="between"><h2>${name}</h2>${B('恢复此项','keyRevert','bare','undo')}</div><p class="note mt4">${i===0?'滚轮轻蹲，按住右键持续下蹲。添加后保留已有按键。':axis?'按住单个按键持续移动，竖直移动仅在对应场景生效。':'点键盘或鼠标添加按键，也可以使用下方的直接录入。'}</p>`;
 el.innerHTML=heading+`<div class="card bindings"><div class="between"><h4>当前按键</h4><span class="captionText">${esc(group)}</span></div><div class="boundChips row wrap tight">${keys.map((x,n)=>B(esc(x)+I('x',12),'keyDel/'+n,'key','','aria-label="移除 '+esc(x)+'"')).join('')||'<span class="note">未绑定</span>'}</div>${hint}${keyboard(keys)}</div>
 <div class="between mt"><h4>快捷添加</h4>${i===0?B('滚轮双向 + 右键','crouch','linkBtn','plus'):''}</div>
 <div class="row tight mt8">${[0,4,6,7].map((n,j)=>B(['滚轮双向','鼠标右键','侧键 1','侧键 2'][j],'mouseHit/'+n,'pill')).join('')}</div>
 <div class="row mt">${select('设备或按键分类','kDevice',groups,k.device,'grow')}${select('选择一个按键','kKey',entries,k.key,'grow')}${B('添加','addPick','btn','plus')}</div>
 <div class="row tight mt8">${['Ctrl','Shift','Alt'].map((t,n)=>B(t,'modKey/'+n,'key '+(k.mods.includes(t)?'picked':''),'',dis(axis)+' aria-pressed="'+k.mods.includes(t)+'"')).join('')}<span class="note">　${axis?'移动仅支持单键':'选中后再添加组合键'}</span></div>${B('直接录入','recordKey','btn block mt','keyboard')}`;
 if(anim)animate(el,[{opacity:.42,translate:'7px 0'},{opacity:1,translate:'0 0'}],230)
}
function refreshKeys(animateChips=false){
 showBinding();renderKList();showBinding();
 if(animateChips)pop(pick('.boundChips button:last-child'))
}
function addBinding(x,manual=false){
 const k=S.keys,axis=DATA.kb[k.idx][2]==='移动',key=manual||axis?x:chord(x,k.mods),list=k.data[k.idx];
 if(list.includes(key)){toast('已经绑定，无需重复添加。');return}
 if(key==='滚轮双向'){k.data[k.idx]=list.filter(v=>!['滚轮向上','滚轮向下'].includes(v))}
 k.data[k.idx].push(key);refreshKeys(true)
}
