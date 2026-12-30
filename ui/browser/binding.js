// The web preview keeps its own in-memory copy. No native or file access.
function previewKeys(data){
 const k=S.keys;
 k.backup=copy(k.saved);k.data=data;k.saved=copy(data);renderKeys()
}
function saveKeys(i,key){
 const next=copy(S.keys.data);
 next[i]=bindingValues(key);previewKeys(next);
 toast('键位已保存到本次预览，已保留上一份备份。')
}
function restoreKeys(){
 previewKeys(copy(S.keys.backup));toast('已恢复上一次按键备份')
}
