function setKeys(state){
 const rows=new Map(state.rows.map(x=>[x.id,x]));
 const data=DATA.kb.map(row=>{
  const record=rows.get(row[0]);if(!record)throw Error('按键清单与游戏不一致，请核对当前版本。');
  row[3]=record.defaults;return record.values
 });
 Object.assign(S.keys,{data,saved:copy(data),backup:state.undo,dirty:[]});
 gameErrors.keys=null;
 if(S.page==='keys')renderKeys(false)
}
async function writeKeys(action){
 const k=S.keys;
 const state=await perform(action==='keySave'?'保存按键':'恢复按键备份',action,
  {rows:k.data,names:DATA.kb.map(x=>x[0])},{line:'正在核对 Input.ini 和本地备份…'});
 if(state){setKeys(state);toast(action==='keySave'?'按键已保存，已备份上次配置。':'已恢复按键备份。')}
}
function saveKeys(){
 if(gameErrors.keys){showError(new Error(gameErrors.keys));return}
 const k=S.keys,missing=DATA.kb.flatMap(([,n],i)=>!k.data[i].length&&k.saved[i].length?[n]:[]);
 const ok=()=>writeKeys('keySave');
 const extra=missing.length?'<div class="card mt">以下操作将失去键鼠绑定<br>'+esc(missing.join('、'))+'</div>':'';
 confirmBox('保存到游戏？','<p>将更新 '+k.dirty.length+' 项按键并备份现有的 Input.ini。请先退出游戏。</p>'+extra,'确认保存',ok)
}
Object.assign(actions,{
 kSel:(i,b)=>{S.keys.idx=+i;S.keys.mods=[];many('#kList button').forEach(el=>el.setAttribute('aria-pressed',el===b));showBinding(true)},
 clearFilter:()=>{S.keys.group=0;S.keys.query='';renderKeys()},
 modKey:(n,b)=>{const m=S.keys.mods,t=['Ctrl','Shift','Alt'][n];if(m.includes(t))m.splice(m.indexOf(t),1);else m.push(t);showBinding()},
 keyHit:n=>addBinding(keySet[n]),mouseHit:n=>addBinding(mouseKeys[n]),addPick:()=>{const k=S.keys;addBinding(Object.values(keyGroups)[k.device][k.key])},
 keyDel:i=>{S.keys.data[S.keys.idx].splice(+i,1);refreshKeys()},
 crouch:()=>{const k=S.keys;k.mods=[];k.data[0]=[...new Set([...k.data[0].filter(v=>!['滚轮向上','滚轮向下'].includes(v)),'滚轮双向','鼠标右键'])];refreshKeys(true)},
 keyRevert:()=>{const k=S.keys;k.data[k.idx]=DATA.kb[k.idx][3].slice();refreshKeys(true);toast('已恢复此项的默认绑定')},
 recordKey:()=>keyCapture('录入「'+DATA.kb[S.keys.idx][1]+'」的按键',x=>addBinding(x,true),{single:DATA.kb[S.keys.idx][2]==='移动'}),
 keyReset:()=>confirmBox('恢复默认按键？','<p>全部 32 项操作将恢复到游戏默认绑定，点击保存后生效。</p>','恢复默认',()=>{S.keys.data=keysDefaults().data;refreshKeys();toast('已恢复默认键位')}),
 keySave:saveKeys,
 keyBackup:()=>confirmBox('恢复按键备份？','<p>载入上次保存前的键位，当前未保存的修改会被放弃。</p>','恢复',()=>writeKeys('keyRestore'))
});
onInput.kSearch=(_,el)=>{S.keys.query=el.value;renderKList(true);showBinding()};
onChange.kGroup=(_,el)=>{S.keys.group=+el.value;renderKList(true);showBinding(true)};
onChange.kDevice=(_,el)=>{S.keys.device=+el.value;S.keys.key=0;showBinding()};
onChange.kKey=(_,el)=>{S.keys.key=+el.value};
