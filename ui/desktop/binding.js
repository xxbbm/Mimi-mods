function setKeys(state){
 const rows=new Map(state.rows.map(x=>[x.id,x]));
 const data=DATA.kb.map(row=>{
  const record=rows.get(row[0]);if(!record)throw Error('按键清单与游戏不一致，请核对当前版本。');
  return record.values
 });
 Object.assign(S.keys,{data,saved:copy(data),backup:state.undo,dirty:[]});
 gameErrors.keys=null;
 if(S.page==='keys')renderKeys()
}
async function writeKeys(action,params={}){
 if(gameErrors.keys){showError(new Error(gameErrors.keys));return}
 const save=action==='keySave';
 const state=await perform(save?'保存按键':'恢复按键备份',action,params,{line:'正在核对 Input.ini 和本地备份…'});
 if(state){
  setKeys(state);toast(save?'按键已保存，已备份上次配置。':'已恢复按键备份。')
 }else{
  // If the game edited Input.ini since launch, show its latest bindings
  // after the error is dismissed. Never retry the write automatically.
  try{setKeys(await invoke('keyReload'))}catch(err){gameErrors.keys=err.message}
 }
}
function saveKeys(i,keys){return writeKeys('keySave',{value:DATA.kb[i][0],names:keys.slice()})}
function restoreKeys(){return writeKeys('keyRestore')}
