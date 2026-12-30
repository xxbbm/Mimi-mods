const pick=(s,n=document)=>n.querySelector(s), many=(s,n=document)=>Array.from(n.querySelectorAll(s));
const root=pick('#base'),app=pick('#app'),workspace=pick('#workspace'),box=pick('#frame'),sub=pick('#sub'),home=pick('#home'),overlay=pick('#popups');
const osMotion=matchMedia('(prefers-reduced-motion: reduce)'),reduced=new EventTarget();
reduced.matches=osMotion.matches;
const esc=v=>String(v??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'",'&#39;');
const copy=x=>JSON.parse(JSON.stringify(x));
let S,deckCtrl=null,zoomed=false,scale=1,appBusy=false,toastClock=0,currentModal=0;
const glyphs={
 keyboard:'<rect x="2" y="5" width="20" height="14" rx="2.6"/><path d="M6 9h.4M10 9h.4M14 9h.4M18 9h.4M6 12.3h.4M10 12.3h.4M14 12.3h.4M18 12.3h.4M8.4 15.6h7.2"/>',
 palette:'<path d="M12 2a10 10 0 0 0-1 19.95c2 .18 3.7-1.05 2.7-3.26-1.03-2.23.16-3.7 2.08-3.7h2.04C20.6 15 22 13.35 22 10.98 22 5.51 17.03 2 12 2Z"/><g stroke="none" fill="currentColor"><circle cx="6.37" cy="12.25" r="1.4"/><circle cx="9.05" cy="7.9" r="1.4"/><circle cx="14" cy="6.8" r="1.4"/><circle cx="17.69" cy="10.04" r="1.4"/></g>',
 moon:'<path fill="currentColor" stroke="none" d="M13.2 2.1a10 10 0 1 0 8.72 12.47A8.32 8.32 0 0 1 13.2 2.1ZM18.25 1.6l1 3.2 3.2 1-3.2 1-1 3.1-1-3.1-3.1-1 3.1-1Z"/>',
 sun:'<circle cx="12" cy="12" r="4.5" fill="currentColor"/><path d="M12 1.5V4M12 20v2.5M1.5 12H4M20 12h2.5M4.5 4.5l1.7 1.7m11.6 11.6 1.7 1.7m0-15-1.7 1.7M6.2 17.8l-1.7 1.7"/>',
 x:'<path d="m5 5 14 14M5 19 19 5"/>',minus:'<path d="M4 12h16"/>',plus:'<path d="M4 12h16M12 4v16"/>',
 square:'<rect x="4.5" y="4.5" width="15" height="15" rx=".7"/>',restore:'<path d="M8 7V3h13v13h-4"/><rect x="3" y="7" width="14" height="14" rx="1"/>',
 undo:'<path d="M9 4 3 10l6 6M3.5 10H13q7.5 0 8 9"/>',back:'<path d="M20 12H4m7-7-7 7 7 7"/>',
 folder:'<path d="M2.5 6a2 2 0 0 1 2-2h5l2.5 2.7h7.5a2 2 0 0 1 2 2V18a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2ZM3 10h18"/>',
 refresh:'<path d="M3 4v5h5M21 20v-5h-5M20.5 10A9 9 0 0 0 3.2 8M3.5 14A9 9 0 0 0 20.8 16"/>',
 trash:'<path d="M3 6h18M9 6V3h6v3m-10 0 1 14a1.4 1.4 0 0 0 1.5 1h9a1.4 1.4 0 0 0 1.5-1l1-14M10 10v7m4-7v7"/>',
 check:'<path stroke-width="2.35" d="m4 12 5.3 5.3L20 6.7"/>',left:'<path d="m15 5-7 7 7 7"/>',right:'<path d="m9 5 7 7-7 7"/>',
 play:'<path fill="currentColor" stroke="none" d="M6 4a1.5 1.5 0 0 1 2-1.2l13 8a1.45 1.45 0 0 1 0 2.4l-13 8A1.5 1.5 0 0 1 6 20Z"/>',
 stop:'<rect x="5" y="5" width="14" height="14" rx="3" fill="currentColor" />',
 pause:'<path stroke-width="3" d="M7.7 5v14m8.6-14v14"/>',search:'<circle cx="10.4" cy="10.4" r="6.9"/><path d="m15.4 15.4 5.1 5.1"/>',
 save:'<path d="M5 3h11l5 5v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2ZM7 3v6h9V3m-9 18v-7h10v7"/>',
 expand:'<path d="M3 9V3h6m6 0h6v6m0 6v6h-6M9 21H3v-6"/>',down:'<path d="m5 9 7 7 7-7"/>',up:'<path d="m5 15 7-7 7 7"/>',
 download:'<path d="M12 3v12M7 10l5 5 5-5M3 15v4a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-4"/>',
 grid:'<rect x="3" y="3" width="7" height="7" rx="1.8"/><rect x="14" y="3" width="7" height="7" rx="1.8"/><rect x="3" y="14" width="7" height="7" rx="1.8"/><rect x="14" y="14" width="7" height="7" rx="1.8"/>',
 mouse:'<rect x="5" y="2" width="14" height="20" rx="7"/><path d="M12 6v4"/>',
 copy:'<rect x="8" y="8" width="13" height="13" rx="3"/><path d="M15 5a2 2 0 0 0-2-2H5a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2"/>'
};
function I(name,size=16){return name?`<svg aria-hidden="true" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${glyphs[name]||''}</svg>`:''}
function decorate(n){many('[data-ico]',n).forEach(el=>{const k=el.dataset.ico;el.innerHTML=I(k,['keyboard','palette','moon','sun'].includes(k)?22:15)})}
function B(txt,a,kind='btn',icon='',more=''){return `<button type="button" class="${kind}" data-a="${esc(a)}" ${more}>${I(icon,kind.includes('big')?18:15)}${txt}</button>`}
const dis=v=>v?'disabled':'';
function icon(name,act,label,more='',klass='mini'){return B('',act,'iconbtn '+klass,name,`aria-label="${esc(label)}" ${more}`)}
function toggle(on,act,name,off=false){return B('',act,'switch','',`role="switch" aria-label="${esc(name)}" aria-checked="${!!on}" ${dis(off)}`)}
function tick(on,a,text,off=false){return B(`<i class="dotbox" aria-pressed="${!!on}">${I('check',14)}</i>${text}`,a,'checkline','',`aria-pressed="${!!on}" ${dis(off)}`)}
function seg(labels,active,act,cls='',off=false){return `<div class="seg ${cls}" style="--n:${labels.length};--i:${active}">${labels.map((s,i)=>B(s,act+'/'+i,'','',`aria-pressed="${i===active}" ${dis(off)}`)).join('')}</div>`}
function select(label,name,arr,value,cls='',disabled=false){return `<select aria-label="${esc(label)}" data-c="${esc(name)}" class="${cls}" ${dis(disabled)}>${arr.map((raw,i)=>{const [v,t]=Array.isArray(raw)?raw:[i,raw];return `<option value="${esc(v)}" ${String(v)===String(value)?'selected':''}>${esc(t)}</option>`}).join('')}</select>`}
function search(label,name,val){return `<label class="search">${I('search',16)}<input type="search" autocomplete="off" aria-label="${esc(label)}" placeholder="${esc(label)}" data-i="${name}" value="${esc(val)}"></label>`}
function status(text,cls=''){return `<span class="row tight note ${cls}"><i class="pip"></i>${esc(text)}</span>`}
const note=t=>`<p class="note">${t}</p>`;
const foot=(text,buttons)=>`<div class="footbar"><div class="status">${text}</div>${buttons}</div>`;
const alwaysX=()=>icon('x','dismiss','关闭','','');
const actions=Object.create(null),onInput=Object.create(null),onChange=Object.create(null);
function cmd(a,button,e,table=actions){if(!a)return;const [k,...args]=a.split('/');if(!table[k]){console.warn("Unbound:",a);return}return table[k](args[0],button,e,args)}
function run(a){cmd(a,null,null)}
function sizeApp(){
 const w=innerWidth,h=innerHeight;
 scale=Math.max(.01,Math.min(w/925,h/684));
 box.style.width=925*scale+'px';box.style.height=684*scale+'px';
 app.style.transform='scale('+scale+')';
}
function glow(el,e){
 if(reduced.matches||!el||!el.isConnected)return;
 let m=document.createElement('span');m.className='sparkle';m.setAttribute('aria-hidden','true');
 const r=el.getBoundingClientRect(),s=el.offsetWidth/Math.max(r.width,1),w=Math.max(el.offsetWidth,el.offsetHeight)*1.95;
 m.innerHTML=`<i style="width:${w}px;height:${w}px;left:${e?.clientX?(e.clientX-r.left)*s:el.offsetWidth/2}px;top:${e?.clientY?(e.clientY-r.top)*s:el.offsetHeight/2}px"></i>`;
 el.append(m);setTimeout(()=>m.remove(),485)
}
function animate(el,keyframes,ms=300,ease='cubic-bezier(.18,.85,.24,1)',delay=0){
 if(!el||reduced.matches||!el.animate)return;
 return el.animate(keyframes,{duration:ms,delay,easing:ease,fill:delay?'backwards':'none'})
}
function pop(el){return animate(el,[{transform:'scale(.944)'},{transform:'scale(1.018)',offset:.63},{transform:'none'}],300)}
function stagger(nodes,distance=9,d=26){
 for(const [i,n] of Array.from(nodes).entries())animate(n,[{translate:'0 '+distance+'px',opacity:0},{translate:'0 0',opacity:1}],330,undefined,Math.min(i,10)*d);
}
function toast(t,bad=false,delay=2300){
 const m=pick('#messages');clearTimeout(toastClock);m.replaceChildren();
 if(!t)return;m.innerHTML=`<div class="toast ${bad?'fail':''}">${bad?'':I('check',16)}${esc(t)}</div>`;
 toastClock=setTimeout(()=>{const old=m.firstChild;animate(old,[{opacity:1},{opacity:0,translate:'0 -6px'}],160);setTimeout(()=>old?.remove(),155)},delay)
}
function waveColor(k){
 if(!k||k==='none'||(S.look.palette===3&&!S.look.night))return k;
 const part=parseInt(k.slice(1,3),16);
 return part>170?'color-mix(in srgb, var(--spark) 32%, white)':part>100?'var(--spark)':part>63?'color-mix(in srgb,var(--accent) 72%,var(--spark))':'var(--accent)';
}
function syncMotion(){
 const old=reduced.matches;reduced.matches=!S.look.motion;
 root.classList.toggle('still',reduced.matches);
 if(old!==reduced.matches)reduced.dispatchEvent(new Event('change'))
}
function copyText(value){
 const fallback=()=>dialog('复制文本',`<p>选中下面的内容，按 Ctrl + C 复制。</p><input class="block mt" type="text" value="${esc(value)}" readonly aria-label="待复制内容">`,B('完成','dismiss','primary'),{ready:n=>pick('input',n).select()});
 try{if(navigator.clipboard?.writeText)navigator.clipboard.writeText(value).then(()=>toast('已复制 '+value),fallback);else fallback()}catch{fallback()}
}
function buildLook(){return {night:false,palette:3,icon:'auto',wall:false,custom:'',useCustom:false,wallTitle:'',x:60,y:50,dark:0,pan:false,audio:false,motion:!osMotion.matches}}
function defaults(){
 return {page:'back',from:'back',look:buildLook(),
 back:{dir:'',chosen:[0,1,2,11],installed:[],undo:null,restore:[0,1,2,11]},
 left:leftDefaults(),keys:keysDefaults(),pad:padDefaults(),macro:macroDefaults(),
 lastPage:'back'};
}
