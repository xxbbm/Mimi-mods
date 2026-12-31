// Localize rendered controls, never the game model, input values or saved files.
// Native errors / mod titles that have no translation retain the original wording.
const languageUI=(()=>{
 const en=__ENGLISH__,pairs=__TRADITIONAL__;
 const hant={};
 for(let i=0;i<pairs.length;i+=2)hant[pairs[i]]=pairs[i+1];
 const terms={
   '鼠标':'滑鼠','文件夹':'資料夾','文件':'檔案','设置':'設定','图标':'圖示','程序':'程式','默认':'預設','保存':'儲存','驱动':'驅動程式',
   '后室':'後室','后台':'背景','游戏库':'遊戲庫','游戏':'遊戲','打开':'開啟','自动':'自動','安装到':'安裝到','后':'後','里':'裡','恢复':'還原','软件':'軟體','硬件':'硬體','键盘':'鍵盤',
   '快捷方式':'捷徑','屏幕':'螢幕','显示器':'顯示器','网络':'網路','视频':'影片','录制':'錄製','界面':'介面','激活':'啟用','宏':'巨集',
   '手柄':'控制器','目录':'目錄','点击':'點選','快捷键':'快速鍵','内存':'記憶體','重启':'重啟','视野':'視野','映射':'對應','用户':'使用者',
   '崩溃':'當機','导出':'匯出','记录':'記錄','复制':'複製','转储':'傾印','账号':'帳號','日志':'日誌','网页':'網頁','文本':'文字檔','发给':'傳給',
   '卸载':'解除安裝','加载':'載入','信息':'資訊','搜索':'搜尋','刷新':'重新整理','按钮':'按鈕','壁纸':'桌布','当前':'目前','回车':'Enter',
   '按键':'按鍵','启动器':'啟動器','左键':'左鍵','右键':'右鍵','关闭':'關閉','许可':'授權','选项':'選項','托盘':'系統匣'
 };
 const termsRE=new RegExp(Object.keys(terms).sort((a,b)=>b.length-a.length).join('|')+'|[一-龥]','g');
 const translated=new WeakMap(),labels=new WeakMap();
 let locale='zh-CN';
 function english(s){
   if(Object.hasOwn(en,s))return en[s];
   if(/^[^，]+，/.test(s)){
     const k=s.indexOf('，'),a=s.slice(0,k),b=s.slice(k+1);
     if(Object.hasOwn(en,a)&&Object.hasOwn(en,b))return en[a]+', '+en[b];
   }
   return dynamicEnglish(s)
 }
 function dynamicEnglish(s){
   const term=t=>Object.hasOwn(en,t)?en[t]:t;
   if(s.includes('　·　'))return s.split('　·　').map(english).join(' · ');
   if(s.includes('  →  '))return s.split('  →  ').map(term).join('  →  ');
   if(s.includes(' + ')&&!/[。！？，]/.test(s))return s.split(' + ').map(term).join(' + ');
   return s.replace(/^新版 ([\d.]+)$/,'Update $1')
     .replace(/^第 (\d+) 步，共 (\d+) 步$/,'Step $1 of $2')
     .replace(/^第 (\d+) 步类型$/,'Action for step $1')
     .replace(/^修改第 (\d+) 步$/,'Edit step $1')
     .replace(/^第 (\d+) 步$/,'Step $1')
     .replace(/^已选 (\d+) \/ (\d+)$/,'$1 / $2 selected')
     .replace(/^本页 (\d+) \/ (\d+)$/,'Page selection $1 / $2')
     .replace(/^已安装 (\d+)(?: 项)?$/,'$1 installed').replace(/^待安装 (\d+) 项$/,'$1 to install')
     .replace(/^待移出 (\d+) 项$/,'$1 to remove').replace(/^已选 (\d+) 项$/,'$1 selected')
     .replace(/^共 (\d+) 项$/,'$1 total').replace(/^(\d+) 项$/,'$1 items')
     .replace(/^小键盘 (.+)$/,'Numpad $1')
     .replace(/^这个键已用于「(.+)」，请换一个。$/,(_,t)=>'Already used for '+term(t)+'. Choose another key.')
     .replace(/^(.+) 也是游戏默认键，可能同时触发。$/,'$1 may also trigger the default game action.')
     .replace(/^(.+) 已绑定游戏操作，可能同时触发。$/,'$1 may also trigger a game action.')
     .replace(/^(.+) 已按下，请先松开。$/,(_,k)=>term(k)+' is already held. Release it first.')
     .replace(/^(.+) 没有对应的按下动作。$/,(_,k)=>'No matching press for '+term(k)+'.')
     .replace(/^请补上 (.+) 的松开动作。$/,(_,keys)=>'Add a release for '+keys.split('、').map(term).join(', ')+'.')
     .replace(/^与「(.+)」共用按键，可能同时触发。$/,(_,t)=>'May also trigger '+t.split('、').map(term).join(', ')+'.')
     .replace(/^当前方向已绑定 (\d+) \/ 24 项$/,'$1 / 24 controls assigned')
     .replace(/^(\d+) 个绑定$/,'$1 assigned')
     .replace(/^使用 (\d+) 号手柄。$/,'Using controller $1.')
     .replace(/^哪个键触发 (.+)？$/,(_,t)=>'Which key triggers '+term(t)+'?')
     .replace(/^按下 (.+) 时输出哪个键？$/,(_,t)=>'Which key should '+term(t)+' send?')
     .replace(/^(.+) 将同时触发多个手柄键。$/,(_,t)=>term(t)+' will activate multiple buttons.')
     .replace(/^(添加|清除|移除) ?(.+)$/,(_,x,t)=>term(x)+' '+term(t))
     .replace(/^已勾选 (\d+) 条宏$/,'$1 selected').replace(/^已启用 (\d+) 条宏$/,'$1 running')
     .replace(/^已启用 (\d+) 条宏。F12 可紧急停用。$/,'$1 running. Press F12 to stop all.')
     .replace(/^F12 停用$/,'F12 to stop').replace(/^随配置启用(.+)$/,'Enable $1 with profile')
     .replace(/^长按 (\d+) 毫秒后开始，松开即停。$/,'Hold for $1 ms to start. Release to stop.')
     .replace(/^(\d+) \/ 256 步$/,'$1 / 256 steps').replace(/^每轮 ([\d.,]+) 毫秒$/,'$1 ms per cycle')
     .replace(/^([\d.]+) \/ 60 秒$/,'$1 / 60 s')
     .replace(/^共 (\d+) 步$/,'$1 steps').replace(/^已追加 (\d+) 步。$/,'Added $1 steps.')
     .replace(/^用文件中的 (\d+) 条宏替换编辑列表？导入后所有宏默认停用。$/,'Replace this list with $1 macros from the file? Imported macros start disabled.')
     .replace(/^将从当前列表移除「(.+)」。$/,'Remove “$1” from this list.')
     .replace(/^工坊编号\s+(.+)$/,'Workshop ID $1').replace(/^选中 (\d+) 项$/,'$1 selected')
     .replace(/^选择《(.+)》的目录$/,(_,t)=>'Choose folder for '+term(t))
     .replace(/^已识别《(.+)》的示例目录$/,(_,t)=>'Sample folder for '+term(t))
     .replace(/^已找到《(.+)》$/,(_,t)=>'Found '+term(t))
     .replace(/^本地磁盘 /,'Local disk ')
 }
 function translate(raw){
   if(!raw||locale==='zh-CN'||!/[一-龥]/.test(raw))return raw;
   const s=raw.trim();
   if(!s||/[A-Za-z]:[\\/]|^\\\\/.test(s)||s==='米米世界大玉')return raw;
   const value=locale==='zh-TW'?s.replace(termsRE,t=>terms[t]||hant[t]||t):english(s);
   return raw.slice(0,raw.indexOf(s))+value+raw.slice(raw.indexOf(s)+s.length)
 }
 const attrs=['aria-label','placeholder','title'];
 function textNode(t){
   const state=translated.get(t),src=state?.dst===t.nodeValue?state.src:t.nodeValue;
   const dst=translate(src);
   if(src!==dst)translated.set(t,{src,dst});else translated.delete(t);
   if(dst!==t.nodeValue)t.nodeValue=dst
 }
 function attrNode(n,a){
   const cur=n.getAttribute(a);if(cur==null)return;
   const known=labels.get(n)||{},state=known[a],src=state?.dst===cur?state.src:cur;
   const dst=a==='title'&&n.matches('.kRow')?src.split(' / ').map(translate).join(' / '):translate(src);
   if(src!==dst){known[a]={src,dst};labels.set(n,known)}else delete known[a];
   if(dst!==cur)n.setAttribute(a,dst)
 }
 const exempt='pre,code,svg,textarea,script,style,canvas,[translate=no],.noticeText';
 function walk(n){
   if(n.nodeType===3){textNode(n);return}
   if(n.nodeType!==1||n.matches(exempt))return;
   for(const a of attrs)if(n.hasAttribute(a))attrNode(n,a);
   for(let t=n.firstChild;t;t=t.nextSibling)walk(t)
 }
 const observer=new MutationObserver(changes=>{
   for(const m of changes){
     const el=m.target.nodeType===3?m.target.parentElement:m.target;
     if(!el?.isConnected||el.closest(exempt))continue;
     if(m.type==='attributes')attrNode(el,m.attributeName);
     else if(m.type==='characterData')textNode(m.target);
     else for(const node of m.addedNodes)if(node.isConnected)walk(node)
   }
 });
 return {
   use(code){
     observer.disconnect();locale=code;document.documentElement.lang=code;
     walk(box);
     if(code!=='zh-CN')observer.observe(root,{subtree:true,childList:true,characterData:true,attributes:true,attributeFilter:attrs})
   },
   refresh(el){if(locale!=='zh-CN')walk(el)},
   translate
 }
})();
