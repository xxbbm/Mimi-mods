function saveKeys(){
 const k=S.keys;
 const missing=DATA.kb.flatMap(([,n],i)=>!k.data[i].length&&k.saved[i].length?[n]:[]);
 const ok=()=>{k.backup=copy(k.saved);k.saved=copy(k.data);refreshKeys();toast('键位已保存到本次预览，已保留上一份备份。')};
 if(missing.length)confirmBox('部分操作将没有按键',`<p>以下操作将失去键鼠绑定，仍然保存吗？</p><div class="card mt">${missing.join('、')}</div>`,'仍然保存',ok);else ok()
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
 keyBackup:()=>confirmBox('恢复按键备份？','<p>载入上次保存前的键位，当前未保存的修改会被放弃。</p>','恢复',()=>{const k=S.keys;k.data=copy(k.backup);k.saved=copy(k.backup);k.backup=null;refreshKeys();toast('已恢复上一次按键备份')})
});
onInput.kSearch=(_,el)=>{S.keys.query=el.value;renderKList(true);showBinding()};
onChange.kGroup=(_,el)=>{S.keys.group=+el.value;renderKList(true);showBinding(true)};
onChange.kDevice=(_,el)=>{S.keys.device=+el.value;S.keys.key=0;showBinding()};
onChange.kKey=(_,el)=>{S.keys.key=+el.value};
