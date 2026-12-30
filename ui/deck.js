const clamp=x=>Math.min(1,Math.max(-1,x));
for(const [i,b] of [...document.querySelectorAll('.device')].entries()){
 const pic=b.querySelector('i'), sign=i===0?1:-1;
 let over=0,tx=0,ty=0,x=0,y=0,s=0,pressed=0,p=0,r=0,lastTime=0;
 function render(time){
   const dt=Math.max(3,Math.min(40,time-(lastTime||time-16.7)));lastTime=time;
   const steady=reduced.matches;
   const follow=steady?1:1-Math.exp(-dt/58),ease=steady?1:1-Math.exp(-dt/(over?80:97));
   x+=(tx-x)*follow;y+=(ty-y)*follow;s+=(over-s)*ease;p+=(pressed-p)*(steady?1:1-Math.exp(-dt/33));
   if(steady)pic.style.transform='none';
   else{
     const scale=1+.132*s-.045*p;
     pic.style.transform='translate3d('+(x*12)+'px,'+(y*5-s*.85)+'px,0) rotateX('+(-y*10)+'deg) rotateY('+(x*13)+'deg) rotateZ('+(sign*s*6.8+x*4.7)+'deg) scale('+scale+')';
   }
   r=0;
   if(Math.abs(over-s)+Math.abs(tx-x)+Math.abs(ty-y)+Math.abs(pressed-p)>.00055)start();
   else if(!over)pic.style.transform='none';
 }
 function start(){if(!r)r=requestAnimationFrame(render)}
 function aim(e){
   const q=b.getBoundingClientRect();over=1;
   tx=clamp(2*(e.clientX-q.left)/q.width-1);ty=clamp(2*(e.clientY-q.top)/q.height-1);start();
 }
 function reset(){tx=ty=over=pressed=0;start()}
 b.addEventListener('pointerenter',aim);b.addEventListener('pointermove',aim);
 b.addEventListener('pointerdown',e=>{pressed=1;aim(e)});
 b.addEventListener('pointerup',e=>{pressed=0;if(e.pointerType==='touch')reset();else start()});
 b.addEventListener('pointerleave',reset); b.addEventListener('pointercancel',reset);
 b.addEventListener('focus',()=>{if(b.matches(':focus-visible')){over=1;start()}});
 b.addEventListener('blur',reset);addEventListener('blur',reset);
 reduced.addEventListener('change',start);
}
const BASEMODS=[["自动寻路","显示队友路线和解谜提示","地面路线会跟随跑跳。靠近支持的门锁、面板或电脑时，会显示解谜线索。","默认 M 打开导航和设置"],["盖亚枪械","默认 B 选择狂徒或幻影","商店里可以选盖亚狂徒或侦察幻影。房主可开启队友伤害，换关后自动关闭。","默认 B 选枪 · 左键射击 · 右键开镜 · R 换弹"],["更好的聊天","收到新消息时自动显示","收到消息时聊天框会自动显示，打字时保持可见，历史消息位置不变。","Enter 输入 · Esc 取消"],["去雾除草","移除雾气和草丛","移除雾气和草丛，同时调整提示位置，减少文字重叠。","进入游戏后自动生效"],["可爱字体","更换字体，兼容汉化","替换游戏字体，可与中文翻译同时启用。","进入游戏后查看效果"],["建模替换","替换游戏模型和贴图","替换模型和贴图。配合中文翻译使用时，第 7 张便条会切换为中文版。","重新启动游戏后生效"],["中文翻译","补全聊天和解谜提示译文","补全聊天、自动存档和解谜提示等处的中文文本。","在游戏设置中选择简体中文"],["视野上限 150","视野可调至 50–150","将视野的可调范围扩展到 50 至 150，仍可使用手柄调整。","游戏设置 · 视野"],["16 人房间","私人房间支持 16 人","提高私人房间的人数上限。创建房间时可按需要调节人数。","最多 16 人"],["B通压了","仅你存活时播放音乐","多人游戏只剩你存活时会播放音乐。队友复活或更换地图后停止。","满足条件时自动播放"],["三连 ESC 重启","1 秒内连按 3 次重开","仅适用于故事模式的简单或普通难度。单人玩家或房主可重开当前关卡。","1 秒内连按 3 次 Esc"],["房间管理","房主默认按 F1 管理成员","房主可查看邀请码、管理最多 16 名成员并设置房间保护。","默认 F1 打开面板 · 仅限房主"]];
const menuGroup=[0,1,11];
function withMenuGroup(ids){
 const out=new Set(ids);
 if(menuGroup.some(i=>out.has(i)))for(const i of menuGroup)out.add(i);
 return [...out].sort((a,b)=>a-b)
}
let revealAfter=680;
function springValue(){return {value:0,velocity:0}}
function springStep(state,goal,k,d,dt){
 state.velocity+=(k*(goal-state.value)-d*state.velocity)*dt;
 state.value+=state.velocity*dt;
 if(Math.abs(state.value-goal)<.00018&&Math.abs(state.velocity)<.004){state.value=goal;state.velocity=0}
}
const sat=n=>Math.min(1,Math.max(0,n));
class FloatTile{
 constructor(i){
   this.left=[0,194,389][i%3];this.top=Math.floor(i/3)*83;
   this.growX=[-6,-60,-114][i%3];this.growY=[-5,-36,-41,-72][Math.floor(i/3)];
   this.roll=this.targetX=this.targetY=0;this.active=false;this.expanded=false;this.down=false;
   this.list=Array.from({length:8},springValue);
   [this.lift,this.open,this.x,this.y,this.kickX,this.kickY,this.stretch,this.press]=this.list;
 }
 enter(){this.active=true}
 point(x,y){this.targetX=clamp(x);this.targetY=clamp(y)}
 exit(bounce=true){
   if(!this.active)return;
   const dx=this.targetX,dy=this.targetY,len=Math.max(.1,Math.hypot(dx,dy));
   this.active=false;this.down=false;this.expanded=false;
   if(bounce&&len>.28){
     this.kickX.velocity=300*dx/len;this.kickY.velocity=216*dy/len;
     this.stretch.velocity=1.48;this.roll=(dx*dx-dy*dy)/(len*len);
   }
   this.point(0,0);
 }
 advance(ms,quiet=false){
   const goals=[+this.active,+this.expanded,this.targetX,this.targetY,0,0,0,+this.down];
   if(quiet){
     this.list.forEach((s,i)=>{s.value=goals[i];s.velocity=0});
   }else{
     const steps=Math.max(1,Math.ceil(ms/6)),dt=ms*.001/steps;
     for(let i=0;i<steps;i++){
       springStep(this.lift,goals[0],this.active?520:415,this.active?33:27,dt);
       springStep(this.open,goals[1],this.expanded?380:475,this.expanded?33:34,dt);
       springStep(this.x,goals[2],670,43,dt);springStep(this.y,goals[3],670,43,dt);
       springStep(this.kickX,0,425,19,dt);springStep(this.kickY,0,425,19,dt);
       springStep(this.stretch,0,505,19,dt);springStep(this.press,goals[7],740,37,dt);
     }
   }
   return this.list.some((s,i)=>s.value!==goals[i]||s.velocity!==0);
 }
 view(quiet=false){
   const e=this.open.value,l=this.lift.value;
   const x=quiet?0:this.x.value,y=quiet?0:this.y.value;
   const kickX=this.kickX.value,kickY=this.kickY.value,t=this.stretch.value;
   const fold=1-.48*e,follow=1-.26*e;
   const s=quiet?1:1+l*.056-e*.049-this.press.value*.038;
   return {
     left:this.growX*e+x*5.6*follow+kickX,
     top:this.growY*e+y*3.6*fold-(quiet?0:3.2*l)+kickY,
     w:184+120*e,h:75+78*e,rx:-y*5.6*fold-kickY*.16,ry:x*7.5*fold+kickX*.16,
     rz:x*1.23*fold+kickX*.107,
     sx:s+t*(.4+.68*this.roll),sy:s+t*(.4-.68*this.roll),
     titleY:14+e*.5,pad:14+e*4,sub:sat(1-e*3.1),body:sat((e-.36)/.57),foot:sat((e-.64)/.34),
     l:sat(l),e:sat(e),edge:14+e*4
   };
 }
}
// One local impact. Distances are CSS pixels and time is in milliseconds.
const waterDuration=822;
const smooth=x=>{x=Math.min(1,Math.max(0,x));return x*x*(3-2*x)};
const mix=(a,b,f)=>a+(b-a)*f;
function waterFrame(t,w=184,h=75,corner=14){
 const shapes=[],blue='#3565E5',edgeBlue='#3878F2',sky='#74BFFF',ice='#BBE6FF';
 const u=w/2,v=h/2,pi=Math.PI, sin=Math.sin, cos=Math.cos;
 const end=Math.hypot(u,v)+8;
 const n=x=>Math.round(x*100)/100;
 const add=(out,d,fill,stroke,width,op)=>{
   if(op>.003&&d)shapes.push([out,d,fill||'none',stroke||'none',n(width),n(Math.min(1,op))])
 };
 const circle=(x,y,r)=>{
   if(r<.035)return '';
   const a=n(x-r),b=n(x+r),c=n(y),s=n(r);
   return 'M'+a+' '+c+' A'+s+' '+s+' 0 1 0 '+b+' '+c+' A'+s+' '+s+' 0 1 0 '+a+' '+c+' Z';
 };
 const dot=(o,x,y,r,col,alpha)=>add(o,circle(x,y,r),col,'',0,alpha);
 const arc=(r,col,sw,opacity)=>add(0,circle(u,v,r),'',col,sw,opacity);
 const beat=-.049*Math.exp(-Math.pow((t-49)/30,2))+.028*Math.exp(-Math.pow((t-138)/47,2))-.007*Math.exp(-Math.pow((t-237)/41,2));
 // The visible liquid starts as a single disk, then opens a hole from its centre.
 const r=t<214?(v-1)*Math.pow(Math.max(0,t)/214,1.21):mix(v-1,end,Math.min(1,(t-214)/232));
 const opacity=1-smooth((t-330)/115), punch=smooth(t/50),hole=smooth((t-55)/113);
 const band=Math.max(.2,Math.min(r,mix(11.9,3.2,hole)));
 if(t<450){
   dot(0,u,v,r,'#528CFF',.084*opacity*punch);
   arc(r-band*.5,edgeBlue,band,(.94-.27*hole)*opacity*punch);
   arc(r-.8,sky,1.55,.93*opacity*punch);
   arc(r-band-.3,ice,1.2,.78*opacity*hole);
   if(r>12)arc(r*.68,'#679DFF',1.22,.44*opacity*hole);
   if(t<132)dot(0,u-r*.25,v-r*.33,Math.min(1.55,.27*r),'#E6F7FF',punch*.83*(1-smooth((t-61)/65)));
 }
 // At the two impact points the wave splits into four fronts that travel along
 // straight sides and rounded corners at continuous speed.
 const ix=u-1,iy=v-1,cr=corner-1,run=ix-cr,tail=iy-cr,bend=cr*pi/2,total=run+bend+tail;
 const start=210,duration=260;
 const dist=total*Math.max(0,Math.min(1,(t-start)/duration));
 const settle=smooth((t-436)/132);
 function point(len,a,b){
   let x,y,nx,ny;
   if(len<=run){x=len;y=iy;nx=0;ny=1}
   else if(len<=run+bend){const ang=(len-run)/cr;nx=sin(ang);ny=cos(ang);x=run+cr*nx;y=tail+cr*ny}
   else{x=ix;y=total-len;nx=1;ny=0}
   return [u+a*x,v+b*y,a*nx,b*ny];
 }
 const segment=(a,b,from,to)=>{
   if(to<=from+.01)return '';
   const coords=len=>{const p=point(len,a,b);return n(p[0])+' '+n(p[1])};
   let path='M'+coords(from);
   if(from<run&&to>run)path+=' L'+coords(run);
   for(let j=Math.max(run,from)+1.55;j<Math.min(to,run+bend);j+=1.55)path+=' L'+coords(j);
   if(from<run+bend&&to>run+bend)path+=' L'+coords(run+bend);
   return path+' L'+coords(to);
 };
 if(dist>0){
   for(const a of [-1,1])for(const b of [-1,1]){
     const p=point(dist,a,b);
     const track=segment(a,b,0,dist);
     add(0,track,'',blue,2.12+.72*(1-settle),1);
     add(0,segment(a,b,Math.max(0,dist-18),dist),'','#67ADFF',3.35,.84*(1-settle));
     dot(0,p[0],p[1],2.65*(1-settle),sky,.96);
   }
 }
 // Small capillary crests. Each droplet leaves the crest along its local normal,
 // stretches, rounds off and falls back as the residual wave flattens.
 function splash(a,b,f,reach,side,size,secondary){
   const age=t-(start+duration*f),life=236+reach*5;
   if(age<0||age>life)return;
   const k=age/life,base=point(total*f,a,b),nx=base[2],ny=base[3],tx=-ny,ty=nx;
   const at=(x,y,fall=0)=>[base[0]+tx*x+nx*y,base[1]+ty*x+ny*y+fall];
   const xy=(x,y)=>{const p=at(x,y);return n(p[0])+' '+n(p[1])};
   const crest=Math.pow(Math.sin(Math.PI*Math.min(1,age/170)),1.25),lift=reach*.49*crest;
   if(crest>.004){
     const width=10+3*crest,lean=side*crest*.23;
     let d='M'+xy(-width,-.4)+' Q'+xy(-4,.25)+' '+xy(lean-1.7,lift*.78)+
     ' Q'+xy(lean,lift+2.05*crest)+' '+xy(lean+1.5,lift*.74)+' Q'+xy(4,0)+' '+xy(width,-.4)+' Z';
     add(1,d,'#397AF0','',0,.97*crest);
     add(1,'M'+xy(-5.8,.15)+' Q'+xy(lean-1.9,.9)+' '+xy(lean,lift*.9),'',sky,1.07,crest);
   }
   function drop(delay,offset,speed,R,high){
     const q=(age-delay)/(life-delay);if(q<=0||q>=1)return;
     const fade=(1-smooth((q-.51)/.49))*smooth(q/.13),power=1-Math.pow(1-q,2.5);
     const dr=R*(1-.52*smooth((q-.32)/.68))*Math.min(1,q*7);
     const x=side*power*speed+offset,y=high*(Math.sin(Math.min(.85,q*1.13)*pi*.77))+.9;
     const gravity=q*q*8.1;
     const loc=at(x,y,gravity);
     const vx=tx*side*speed*.35+nx*(1.05-q)*high,vy=ty*side*speed*.35+ny*(1.05-q)*high+gravity;
     const mag=Math.max(.01,Math.hypot(vx,vy)),dx=vx/mag,dy=vy/mag;
     const stretch=dr*(.6+1.7*(1-smooth(q/.61)));
     const s=(a,b)=>n(loc[0]-dy*a+dx*b)+' '+n(loc[1]+dx*a+dy*b);
     const d='M'+s(0,-stretch-dr*.55)+' C'+s(dr*.51,-dr*.74)+' '+s(dr*1.02,-dr*.3)+' '+s(dr,0)+' C'+s(dr,dr*1.38)+' '+s(-dr,dr*1.38)+' '+s(-dr,0)+' C'+s(-dr,-dr*.34)+' '+s(-dr*.5,-dr*.84)+' '+s(0,-stretch-dr*.55)+' Z';
     add(1,d,R>1.4?edgeBlue:'#56A2FF','',0,fade);
     if(R>1.45)dot(1,loc[0]-dr*.2,loc[1]-dr*.23,dr*.37,ice,fade*.93);
   }
   drop(30,0,1,size,reach);
   if(secondary)drop(59,side<0?3:-3,-.64,size*.6,reach*.72);
 }
 splash(-1,-1,.235,15,-6,2.24,true);
 splash( 1,-1,.498,11,6.8,1.8,false);
 splash( 1, 1,.260,12,-6.6,2.1,true);
 splash(-1, 1,.548,10.7,6.4,1.75,false);
 splash( 1,-1,.82,14.2,-6,2.12,true);
 splash(-1, 1,.891,13,-4.9,1.84,true);
 splash(-1,-1,.681,8,-2.7,1.35,false);
 return {shapes,beat,ink:smooth((t-124)/138),wash:smooth((t-212)/220)};
}
// The selected rim is the water source on release. Offset its rounded path along
// the local normal, pinch the moving film into crests and shed a few small drops.
const releaseDuration=568;
function releaseFrame(ms,w=184,h=75,c=14,initial=1,whole=false){
 const shapes=[],blue='#3565E5',deep='#3473ED',gloss='#83CCFF';
 const pi=Math.PI,cos=Math.cos,sin=Math.sin,abs=Math.abs,exp=Math.exp;
 const f=n=>Math.round(n*100)/100, vec=(x,y)=>f(x)+' '+f(y);
 const path=(d,fill,stroke,sw,alpha)=>{
    if(d&&alpha>.003)shapes.push([1,d,fill||'none',stroke||'none',f(sw),Math.min(1,Math.round(alpha*1000)/1000)]);
 };
 const beat=-.041*exp(-(((ms-39)/25)**2))+.033*exp(-(((ms-104)/39)**2))-.009*exp(-(((ms-191)/35)**2));
 const ink=initial*(1-smooth((ms-47)/101)),wash=initial*(1-smooth((ms-36)/117));
 const released=ms-46,energy=whole ? .67 : .76+.24*initial;
 const a=w-2*c,b=h-2*c,r=c-1,corner=pi*r/2,half=a+b+2*corner,L=half*2;
 // Clockwise, from the top left tangent. Return [point, normal, tangent].
 function section(d){
   d=((d%L)+L)%L;const back=d>=half;if(back)d-=half;
   let x,y,nx,ny;
   if(d<a){x=c+d;y=1;nx=0;ny=-1}
   else if(d<a+corner){const q=(d-a)/r;nx=sin(q);ny=-cos(q);x=w-c+r*nx;y=c+r*ny}
   else if(d<a+corner+b){x=w-1;y=c+d-a-corner;nx=1;ny=0}
   else{const q=(d-a-corner-b)/r;nx=cos(q);ny=sin(q);x=w-c+r*nx;y=h-c+r*ny}
   if(back){x=w-x;y=h-y;nx=-nx;ny=-ny}
   return [x,y,nx,ny,-ny,nx]
 }
 const jets=whole?[
   [a*.062,19,-5,2.14,12],[a*.205,16,5.6,2.02,24],[a*.36,21,-6,2.18,1],
   [a*.532,16,4.2,2.0,20],[a*.71,20,-4.6,2.3,14],[a*.94,19,4,2.2,4],
   [a+corner*.57,20,-2,2.1,4],[a+corner+.17*b,19,-6,2.25,12],
   [a+corner+.46*b,21,6.6,2.48,3],[a+corner+.82*b,17,-5.4,2.25,22],
   [half-.5*corner,21,-4.6,2.2,11],[half+a*.109,19,-5.2,2.24,4],
   [half+a*.30,18,5.1,2.12,9],[half+a*.49,20,-4,2.26,6],
   [half+a*.64,18,4.2,1.95,17],[half+a*.82,21,-4.7,2.38,1],
   [half+a*.976,17,4.6,2.05,19],[half+a+corner+.23*b,18.3,-4.6,2.25,12],
   [half+a+corner+.57*b,21,4.8,2.24,8],[half+a+corner+.88*b,18,-3.5,2.18,19],
   [L-.43*corner,20,3.2,2.14,0]
 ]:[
   [a*.19,22,-5.3,2.3,8],[a*.56,16,3.2,1.95,21],[a*.874,23,6,2.42,0],
   [a+corner+.36*b,17,-3.6,1.91,19],[a+corner+b+.58*corner,22,-2,2.24,-6],
   [half+a*.34,17.8,4,2.22,16],[half+a*.75,21.3,6.2,2.04,-1],
   [half+a+corner+.39*b,19.6,-3,2.22,10],[L-.69*corner,21,2.85,2.26,3]
 ];
 const u=sat(released/260),charge=smooth(ms/45),push=1-Math.pow(1-u,2.06);
 const wave=smooth((ms-10)/69)*(1-smooth((released-107)/163));
 const smoothLine=(pts,close)=>{
   if(pts.length<2)return '';
   let s='M'+vec(pts[0][0],pts[0][1]);
   for(let i=1;i<pts.length-1;i++){
     const a=pts[i],b=pts[i+1];s+=' Q'+vec(a[0],a[1])+' '+vec((a[0]+b[0])/2,(a[1]+b[1])/2);
   }
   const last=pts[pts.length-1];return s+' L'+vec(last[0],last[1])+(close?' Z':'');
 };
 const lift=smooth((released-9)/117),stretch=1-smooth((released-120)/173);
 // Two continuous ribbons share the same centreline. Vary edge speed with
 // arc length so the corners land a little later than the middle of each side.
 function fluid(d){
   const p=section(d),m=2*pi*d/L;
   const modulation=.91+.13*sin(6*m+.39)+.095*sin(11*m-2.85*u+.61)+.055*cos(19*m+2.6*u);
   const agitation=sin(9*m+u*3)+.44*sin(23*m-u*5);
   let peak=0;
   for(const [s,height,skew,,delay] of jets){
     const age=released-delay;
     if(age< -28||age>176)continue;
     const offset=(s+skew*u*.88+L)%L;
     let delta=abs(offset-d);delta=Math.min(delta,L-delta);
     const phase=sin(pi*sat((age+28)/204));
     const radius=3.8+3.6*(1-phase);
     if(delta<radius*3.4)peak+=height*.29*phase**1.9*exp(-((delta/radius)**2));
   }
   const alt=sin(7*m+1.18)+.72*cos(17*m+.87+u*2.5)+.46*sin(27*m-1.22);
   const tear=smooth((released-84)/134);
   const intact=1-smooth((tear*1.33-.2-alt*.197)*1.22);
   const width=(whole ? .64 : 1)*(2+1.68*charge*(1-u)+wave*.64*(1+agitation*.26)+.47*peak)*(1-.46*push)*intact;
   const travel=energy*(push*13.3*modulation+wave*agitation*.74+peak)-.48*charge*(1-lift);
   const at=radius=>[p[0]+p[2]*radius,p[1]+p[3]*radius];
   return [at(travel+width*.52),at(travel-width*.51),at(travel+width*.27),width];
 }
 if(released<=274){
   const count=Math.ceil(L/(whole?4.4:2.55));
   let front=[],rear=[],bright=[];
   const mainAlpha=(.82+.18*initial)*(1-.18*lift)*(1-smooth((released-118)/137));
   const flush=()=>{
     if(front.length>1){
       const complete=front.length===count+1;
       const band=complete?smoothLine(front,true)+' '+smoothLine(rear.reverse(),true):smoothLine(front.concat(rear.reverse(),[front[0]]),true);
       path(band,ms<57?blue:deep,'',0,mainAlpha);
       path(smoothLine(bright,false),'',gloss,.55+wave*.65,.78*wave*mainAlpha);
     }
     front=[];rear=[];bright=[];
   };
   for(let i=0;i<=count;i++){
     const [o,k,s,width]=fluid(i/count*L);
     if(width<.14)flush();
     else{front.push(o);rear.push(k);bright.push(s)}
   }
   flush();
 }
 // Inertia carries the drops further than the film. Each gets its own
 // launch angle and gravity, and shrinks to a point instead of vanishing at once.
 jets.forEach(([distance,height,skew,size,delay],idx)=>{
   const age=released-delay,local=section(distance);
   if(age<24||age>500)return;
   const [ox,oy,nx,ny,tx,ty]=local;
   const location=(along,normal,fall=0)=>[ox+tx*along+nx*normal,oy+ty*along+ny*normal+fall];
   function droplet(lag,scale,aside,span){
     const q=sat((age-lag)/span);if(q<=0||q>=1)return;
     const pop=1-(1-q)**3,fall=8*q*q;
     const amp=energy*height*scale,dist=amp*(.32+.68*pop);
     const side=skew*(pop+.42*q)+aside*(.35+pop);
     const [x,y]=location(side,dist,fall);
     const a=nx*amp*(1.2-q)+tx*(skew+aside),b=ny*amp*(1.2-q)+ty*(skew+aside)+fall*1.75;
     const m=Math.max(.01,Math.hypot(a,b)),dx=a/m,dy=b/m;
     const rad=size*(scale===1?1:.53)*(.68+.32*smooth(q/.21))*(1-.77*smooth((q-.34)/.63));
     const opacity=smooth(q/.12)*(1-smooth((q-.44)/.56));
     const tip=rad*(1.16+1.98*(1-smooth(q/.45)));
     const pt=(s,l)=>vec(x-dy*s+dx*l,y+dx*s+dy*l);
     const stream='M'+pt(0,-tip)+' C'+pt(rad*.25,-tip*.44)+' '+pt(rad,-rad*.68)+' '+pt(rad,0)+' C'+pt(rad,1.33*rad)+' '+pt(-rad,1.33*rad)+' '+pt(-rad,0)+' C'+pt(-rad,-rad*.61)+' '+pt(-rad*.3,-tip*.44)+' '+pt(0,-tip)+' Z';
     path(stream,scale===1?'#387FF2':'#52A1FF','',0,opacity);
     if(scale===1)path('M'+pt(-rad*.36,-rad*.33)+' Q'+pt(-rad*.52,0)+' '+pt(-rad*.29,rad*.29),'','#CAEBFF',.52*rad,opacity*.94);
   }
   droplet(50,1,0,335+(idx*17)%75);
   if(idx%3!==1)droplet(77,.79,(skew>0?-1:1)*6.8,258+(idx*21)%75);
 });
 return {shapes,beat,ink,wash};
}
function waveLayer(host,outside){
 const el=document.createElementNS('http://www.w3.org/2000/svg','svg');
 el.setAttribute('aria-hidden','true');
 el.setAttribute('focusable','false');
 el.setAttribute('class',outside?'spray':'wave');
 el.setAttribute('stroke-linejoin','round');el.setAttribute('stroke-linecap','round');
 host.append(el);return el
}
function fillWave(svg,all,side){
 let k=0;
 for(const shape of all){
   if(shape[0]!==side)continue;
   let path=svg.children[k++];
   if(!path){path=document.createElementNS('http://www.w3.org/2000/svg','path');svg.append(path)}
   path.setAttribute('d',shape[1]);path.setAttribute('fill',waveColor(shape[2]));path.setAttribute('stroke',waveColor(shape[3]));
   path.setAttribute('stroke-width',shape[4]);path.setAttribute('opacity',shape[5]);
 }
 while(svg.children.length>k)svg.lastElementChild.remove();
}

// Orthographic texture data on world-space walls. A pinhole camera casts one ray per column.
// The nearest visible wall and its top/bottom determine both perspective and disocclusion.
function roomRenderer(planes, texture, stride, width, height, rgba, strict=false) {
 const sn=Math.sin(.156), cs=Math.cos(.156), left=2.35/width, tilt=4.16/width;
 const sx=new Float64Array(width),sz=new Float64Array(width);
 const xTex=new Float64Array(width), baseY=new Float64Array(width), gainY=new Float64Array(width),depth=new Float64Array(width);
 const t=planes.map(([axis,plane,normal,u0,u1,v0,v1,x,y,w,h])=>({axis,plane,normal,u0,u1,v0,v1,x,y,w,h,us:(w-1)/(u1-u0),vs:(h-1)/(v1-v0)}));
 for(let x=0;x<width;x++){const u=(x+.5-width*.5)*left;sx[x]=cs*u+sn;sz[x]=cs-sn*u}
 function tex(u,v) {
   const x=u|0,y=v|0,offset=y*stride+x,fx=((u-x)*256)|0,fy=((v-y)*256)|0;
   const a=texture[offset],b=texture[offset+1],c=texture[offset+stride],d=texture[offset+stride+1];
   const rb=0xff00ff,g=0xff00;
   const top=(((a&rb)*(256-fx)+(b&rb)*fx)>>>8)&rb;
   const bot=(((c&rb)*(256-fx)+(d&rb)*fx)>>>8)&rb;
   const gt=(((a&g)*(256-fx)+(b&g)*fx)>>>8)&g;
   const gb=(((c&g)*(256-fx)+(d&g)*fx)>>>8)&g;
   return 0xff000000|((((256-fy)*top+fy*bot)>>>8)&rb)|((((256-fy)*gt+fy*gb)>>>8)&g);
 }
 const cast=createPassRenderer(width,height,rgba,depth);
 return function draw(px,py,z,actor=null){
   const eye=1.42+.142*py-(actor?.lower||0),ox=-.335*px,oz=.105*z,horizon=.067-(actor?.pitch||0);
   for(let i=0;i<width;i++){
     const dx=sx[i],dz=sz[i];
     let D=1e6,at=-1,U=0;
     for(let j=2;j<t.length;j++){
       const f=t[j],side=f.axis===0,dir=side?dx:dz;
       if(dir*f.normal>=0)continue;
       const d=(f.plane-(side?ox:oz))/dir;
       if(d<=0||d>=D)continue;
       const u=side?oz+dz*d:ox+dx*d;
       if(u<f.u0||u>f.u1)continue;
       D=d;U=u;at=j;
     }
     if(at===-1){if(strict)throw Error('Uncovered column '+i+'/'+width);at=2;D=20;U=t[at].u0}
     const hit=t[at];
     depth[i]=D;xTex[i]=hit.x+(U-hit.u0)*hit.us;baseY[i]=hit.y+eye*hit.vs;gainY[i]=D*hit.vs;
   }
   for(let j=0;j<height;j++){
     const sy=(height*.5-j-.5)*tilt+horizon,ceil=sy>0,deck=t[ceil?1:0],d=(deck.plane-eye)/sy;
     const u0=deck.x+(ox-deck.u0)*deck.us,v0=deck.y+(oz-deck.v0)*deck.vs,du=d*deck.us,dv=d*deck.vs;
     let k=j*width;
     for(let i=0;i<width;i++){
       let u,v;
       if(depth[i]<=d){
         u=xTex[i];v=baseY[i]+sy*gainY[i];
       }else{
         u=u0+du*sx[i];v=v0+dv*sz[i];
         if(strict&&(u<deck.x||v<deck.y||u>deck.x+deck.w-1||v>deck.y+deck.h-1))
           throw Error('Outside floor/ceiling at '+[i,j,u,v,px,py]);
       }
       rgba[k++]=tex(u,v);
     }
   }
   if(actor)cast(actor,ox,oz,eye,horizon,sn,cs)
 }
}
// All images here are bundled. Rendering does not require a network connection.
function attachRoom(){
 const room=pick('#room'),canvas=pick('#scene'),atlas=new Image();
 const sceneMotion={x:0,y:0,z:0,tx:0,ty:0,tz:0};let animation=0,last=0,frame=null,draw=null,context=null;
 const d=sceneMotion;
 function paint(){
   if(!draw)return;
   draw(d.x,d.y,d.z,onStage);context.putImageData(frame,0,0);
   canvas.style.filter=onStage?.shade?'brightness('+(1-onStage.shade).toFixed(3)+')':'';
   room.classList.toggle('ready',!reduced.matches||!!onStage);
   if(ring.dir&&onStage){
    const copy=pick('#envelope #room canvas');if(copy){copy.getContext('2d').putImageData(frame,0,0);copy.style.filter=canvas.style.filter}
   }
 }
 paintPass=paint;
 const ask=()=>{if(!animation&&draw&&!document.hidden&&!reduced.matches)animation=requestAnimationFrame(step)};
 function step(now){
   animation=0;
   if(reduced.matches||document.hidden)return;
   const dt=Math.min(50,Math.max(2,now-(last||now-16)));last=now;
   const k=1-Math.exp(-dt/(d.tz?93:129));
   d.x+=(d.tx-d.x)*k;d.y+=(d.ty-d.y)*k;d.z+=(d.tz-d.z)*k;
   const more=Math.abs(d.tx-d.x)+Math.abs(d.ty-d.y)+Math.abs(d.tz-d.z)>.0006;
   if(!more){d.x=d.tx;d.y=d.ty;d.z=d.tz}
   paint();
   if(more)ask();
 }
 const aim=e=>{
   if(e.pointerType==='touch'&&e.buttons===0)return;
   const rect=room.getBoundingClientRect();d.tx=clamp((e.clientX-rect.left)*2/rect.width-1);
   d.ty=clamp((e.clientY-rect.top)*2/rect.height-1);d.tz=1;ask()
 };
 function settle(){d.tx=d.ty=d.tz=0;ask()}
 function mode(){
   if(reduced.matches){room.classList.remove('ready');d.x=d.y=d.z=d.tx=d.ty=d.tz=0;return}
   if(draw){room.classList.add('ready');ask()}
 }
 room.addEventListener('pointerenter',aim);room.addEventListener('pointermove',aim);room.addEventListener('pointerdown',aim);
 room.addEventListener('pointerleave',settle);room.addEventListener('pointerup',e=>{if(e.pointerType==='touch')settle()});
 room.addEventListener('pointercancel',settle);addEventListener('blur',settle);
 document.addEventListener('visibilitychange',()=>{if(document.hidden){settle();cancelAnimationFrame(animation);animation=0}else ask()});
 reduced.addEventListener('change',mode);
 atlas.onload=()=>{
   const scratch=document.createElement('canvas'),w=scratch.width=atlas.naturalWidth,h=scratch.height=atlas.naturalHeight;
   const cx=scratch.getContext('2d',{willReadFrequently:true});if(!cx)return;
   cx.drawImage(atlas,0,0);
   const rgb=new Uint32Array(cx.getImageData(0,0,w,h).data.buffer);
   scratch.width=scratch.height=1;
   context=canvas.getContext('2d',{alpha:false});if(!context)return;
   frame=context.createImageData(canvas.width,canvas.height);
   draw=roomRenderer(__PLANES__,rgb,w,canvas.width,canvas.height,new Uint32Array(frame.data.buffer));
   paint();mode();
 };
 atlas.src='data:image/jpeg;base64,__ATLAS__';
}


function makeDeck({items,initial,getPreset,changed,tagFor,installed,details}){
 const deck=pick('#deck'),app=pick('#home'),abort=new AbortController(),signal=abort.signal;
 deck.replaceChildren();
// One continuous arc-length coordinate for all twelve cells. Endpoints of
// successive cross sections coincide in the gutters between adjacent cards.

const rows=Math.max(1,Math.ceil(items.length/3)), H=83*rows-8,W=items.length===1?184:items.length===2?378:573;
const spiral=[[],[0],[0,1],[0,1,2],[0,1,2,5,4,3],[0,1,2,5,4,3],[0,1,2,5,4,3],[0,1,2,5,8,7,6,3,4],[0,1,2,5,8,7,6,3,4],[0,1,2,5,8,7,6,3,4],[0,1,2,5,8,11,10,9,6,3,4,7],[0,1,2,5,8,11,10,9,6,3,4,7],[0,1,2,5,8,11,10,9,6,3,4,7]][items.length];
const tideGrid={x:[0,189,383.5,573],y:[0,79,162,245,324],w:573,h:324};
tideGrid.y[rows]=H;if(items.length<3)tideGrid.x[items.length]=W;
const tidePath=[];
let trackLength=0;
function motionDir(a,b){return b-a===1?0:b-a===3?1:b-a===-1?2:3}
for(let i=0;i<spiral.length;i++){
 const id=spiral[i],col=id%3,row=(id/3)|0;
 const x=tideGrid.x[col],y=tideGrid.y[row],right=tideGrid.x[col+1],bottom=tideGrid.y[row+1];
 const width=right-x,height=bottom-y,xt=[0,194,389][col],yt=row*83;
 const a=i?motionDir(spiral[i-1],id):0,b=i===spiral.length-1?a:motionDir(id,spiral[i+1]);
 const corners=[[x,y],[right,y],[right,bottom],[x,bottom]];
 // For a right turn the outer endpoint rounds the corner while the inner
 // endpoint pivots. Store distances along the outside of the bend.
 const turn=a!==b,len=turn?(width+height)/2:a%2?height:width;
 const p={id,x:xt,y:yt,start:trackLength,end:trackLength+len,len,turn,a,b,width,height,corners};
 tidePath.push(p);trackLength+=len;
}
const tideTime=420+spiral.length*(1000/12), crestEnd=532;
function onSection(part,d,f){
 const {start,len,turn,a,b,width,height,corners:c}=part;
 const u=sat((d-start)/len);
 // Front extends across the width of its current channel. Flow enters
 // from the left on the first card and leaves downwards on the last.
 const p0=c[a],p1=c[(a+3)%4],q0=c[(b+1)%4],q1=c[(b+2)%4];
 let x1,y1,x2,y2;
 if(turn){
   const edge=a%2?height:width,dist=u*len*2,bend=c[(a+1)%4];
   const lead=dist<=edge,source=lead?p0:bend,dest=lead?bend:q0;
   const portion=lead?dist/edge:(dist-edge)/(len*2-edge);
   x1=mix(source[0],dest[0],portion);y1=mix(source[1],dest[1],portion);
   x2=p1[0];y2=p1[1];
 }else{
   x1=mix(p0[0],q0[0],u);y1=mix(p0[1],q0[1],u);
   x2=mix(p1[0],q1[0],u);y2=mix(p1[1],q1[1],u);
 }
 return [mix(x1,x2,f),mix(y1,y2,f)];
}
function alongTide(d,f){
 let l=0,h=spiral.length-1;
 while(l<h){const k=(l+h)>>1;if(tidePath[k].end<d)l=k+1;else h=k;}
 return onSection(tidePath[l],d,f)
}
function flowOffset(f,position){
 const u=position/76,pi=Math.PI;
 return 9*Math.sin(f*pi)+3.4*Math.sin(f*2*pi+u*1.7)+1.9*Math.sin(f*5*pi-u*2.2)+.9*Math.cos(f*10*pi+u*2.6)
}
function tideView(time,back,begin=back?trackLength:0){
 const dir=back?-1:1;
 const travelTime=Math.max(90,Math.abs((back?0:trackLength)-begin)/trackLength*tideTime);
 const position=begin+dir*sat(time/travelTime)*Math.abs((back?0:trackLength)-begin);
 const coverage=[],fronts=[];
 const sample=(p,f)=>onSection(p,position+dir*flowOffset(f,position),f);
 for(const p of tidePath){
   const mid=(p.start+p.end)*.5;
   coverage[p.id]=dir*(position-mid)>=0;
   if(position<p.start-17||position>p.end+17||time>=travelTime)continue;
   const poly=[];
   const push=v=>poly.push([v[0]-p.x,v[1]-p.y]);
   for(let k=0;k<=24;k++)push(sample(p,k/24));
   push(onSection(p,p.start,1));push(onSection(p,p.start,0));
   if(p.turn&&position+dir*flowOffset(0,position)>p.start+(p.a%2?p.height:p.width)*.5)
     push(p.corners[(p.a+1)%4]);
   fronts.push({id:p.id,poly});
 }
 const shapes=[];
 const ink=(d,fill,stroke,sw,alpha)=>{
   if(alpha>.005&&d)shapes.push([1,d,fill||'none',stroke||'none',sw,Math.min(1,Math.round(alpha*1000)/1000)])
 };
 const fmt=n=>Math.round(n*100)/100;
 const v=p=>fmt(p[0])+' '+fmt(p[1]);
 const curve=pts=>{
   let path='M'+v(pts[0]);
   for(let i=1;i<pts.length-1;i++){
     const a=pts[i],b=pts[i+1];path+=' Q'+v(a)+' '+v([(a[0]+b[0])*.5,(a[1]+b[1])*.5]);
   }
   return path+' L'+v(pts.at(-1));
 };
 if(time<travelTime+58){
   const strength=smooth((time+20)/73)*(1-smooth((time-travelTime+42)/99));
   const u=position/83;
   const line=(lag,s0=0,s1=1,n=34)=>{
     const list=[];
     for(let j=0;j<=n;j++){
       const y=mix(s0,s1,j/n);
       const trail=lag*(.81+.15*Math.sin(y*5.7+u)+.04*Math.cos(y*21-u*4));
       const x=position+dir*(flowOffset(y,position)-trail);
       list.push(alongTide(x,y));
     }
     return list;
   };
   // Nested translucent wakes, not a set of isolated tap animations.
   for(const [a,b,alpha] of [[2,95,.045],[1,65,.061],[0,39,.087],[0,17,.135],[0,6,.19]]){
     const pts=line(a).concat(line(b).reverse());ink(curve(pts)+' Z','#3781FE','',0,alpha*strength);
   }
   ink(curve(line(0)),'','#3686F5',2.55,.79*strength);
   ink(curve(line(2.2)),'','#C4E9FF',1.12,.91*strength);
   ink(curve(line(10,.035,.41,18)),'','#78C4FF',1.27,.8*strength);
   ink(curve(line(20,.54,.955,19)),'','#7DBFFF',1.16,.6*strength);
   ink(curve(line(38,.14,.66,22)),'','#65A8F5',.91,.47*strength);
   for(let k=0;k<9;k++){
     const q=(time/215+k*.378)%1;
     const cross=sat(.063+k*.109+.031*Math.sin(time*.021+k*3.2));
     const at=position+dir*(flowOffset(cross,position)+2+16*q);
     if(at<0||at>trackLength)continue;
     const p=alongTide(at,cross),p0=alongTide(at-dir*2,cross);
     const dx=p[0]-p0[0],dy=p[1]-p0[1],speed=Math.hypot(dx,dy);
     if(speed<.07)continue;
     const ax=dx/speed,ay=dy/speed,size=(k%3===0?2.2:1.42)*(1-.40*q);
     const loc=(a,b)=>v([p[0]+ax*a-ay*b,p[1]+ay*a+ax*b]);
     const d='M'+loc(-size*2.05,0)+' Q'+loc(.16*size,-size*1.69)+' '+loc(.86*size,-size*.55)+' Q'+loc(size*1.57,0)+' '+loc(.86*size,size*.55)+' Q'+loc(.14*size,1.69*size)+' '+loc(-size*2.05,0)+' Z';
     ink(d,k%3===0?'#388AF6':'#65B8FC','',0,.92*strength*Math.sin(Math.PI*q)**.72);
   }
 }
 const finalAge=time-travelTime;
 if(finalAge>=0&&finalAge<crestEnd){
   const splash=releaseFrame(finalAge,W,H,14,1,true),alpha=smooth(finalAge/41);
   for(const q of splash.shapes){
     q[5]*=alpha*.91;
     if(q[5]>.004)shapes.push(q);
   }
 }
 return {position,coverage,fronts,shapes,complete:time>=travelTime+crestEnd,finalAge,travelTime}
}
// SVG is present only while a selection is animating. Neither the circle nor
// the outside droplets takes pointer capture away from the card.

let chosen=new Set(initial),activeTile=null;
const tiles=[];
function update(next=chosen){
 shown=new Set(next);
 changed(shown,chosen);
 tiles.forEach((t,i)=>{
   t.btn.setAttribute('aria-pressed',String(shown.has(i)));
   t.tag.textContent=tagFor(i,shown.has(i));t.btn.classList.toggle('saved',installed(i));
 });
}
function span(kind,txt,element='span'){
 const node=document.createElement(element);node.className=kind;node.textContent=txt;return node
}
items.forEach(([name,note,description,shortcut],i)=>{
 const btn=document.createElement('button');btn.type='button';btn.className='tile';
 const face=span('face',''),title=span('label',name,'b'),brief=span('brief',note),body=span('long',description),keys=span('keysLine',shortcut),tag=span('tag','');
 face.append(title,brief,body,keys,tag);btn.append(face);deck.append(btn);
 btn.setAttribute('aria-label',name+'，'+note);btn.setAttribute('aria-expanded','false');
 const model=new FloatTile(i);
 let timer=0,request=0,last=0,touch=false,blockTap=false;
 const tile={btn,face,index:i,tag,model,leave,stopWater,plates:null,dispose(){clearTimeout(timer);cancelAnimationFrame(request)}};tiles.push(tile);
 let wet=null;
 function stopWater(){
   if(!wet)return;
   wet.inside.remove();wet.outside.remove();wet=null;
   btn.classList.remove('wetting');
   btn.style.removeProperty('--wash');btn.style.removeProperty('--letter');
   wake();
 }
 function selectWater(selecting){
   const before=wet;
   const initial=!selecting&&before&&before.selecting?smooth((before.time-70)/212):1;
   stopWater();
   if(reduced.matches)return;
   if(!model.expanded&&model.active){clearTimeout(timer);timer=setTimeout(expand,selecting?revealAfter+100:revealAfter)}
   wet={time:0,selecting,initial,duration:selecting?waterDuration:releaseDuration,inside:waveLayer(face,false),outside:waveLayer(btn,true)};
   btn.classList.add('wetting');
   if(!model.active)btn.style.zIndex=27;
   paint();wake();
 }
 function paintWater(v){
   if(!wet)return;
   const pulse=wet.selecting ? waterFrame(wet.time,v.w,v.h,v.edge) : releaseFrame(wet.time,v.w,v.h,v.edge,wet.initial);
   v.sx+=pulse.beat;v.sy+=pulse.beat*1.13;
   const rgb=(start,end,p)=>'rgb('+start.map((v,i)=>Math.round(mix(v,end[i],p))).join(',')+')';
   btn.style.setProperty('--wash','color-mix(in srgb,var(--selected) '+pulse.wash*100+'%,var(--card))');
   btn.style.setProperty('--letter','color-mix(in srgb,var(--active) '+pulse.ink*100+'%,var(--ink))');
   fillWave(wet.inside,pulse.shapes,0);fillWave(wet.outside,pulse.shapes,1);
 }

 function paint(){
   const v=model.view(reduced.matches);
   paintWater(v);
   const style=face.style;
   style.width=v.w+'px';style.height=v.h+'px';style.borderRadius=v.edge+'px';
   style.transform='perspective(740px) translate3d('+v.left+'px,'+v.top+'px,0) rotateX('+v.rx+'deg) rotateY('+v.ry+'deg) rotateZ('+v.rz+'deg) scale('+v.sx+','+v.sy+')';
   if(wet){const out=wet.outside.style;out.width=style.width;out.height=style.height;out.transform=style.transform;}
   style.boxShadow=v.l<.001?'none':'0 '+(5*v.l+6*v.e)+'px '+(16+14*v.e)+'px rgba(24,38,65,'+(v.l*.139)+'),0 1px 4px rgba(30,43,68,'+(.062*v.l)+')';
   btn.classList.toggle('stretch',v.e>.53);title.style.left=v.pad+'px';title.style.top=(v.titleY+.8*v.e)+'px';
   brief.style.opacity=v.sub;body.style.opacity=v.body;keys.style.opacity=v.foot;tag.style.opacity=v.foot;
   body.style.transform='translateY('+(1-v.body)*6+'px)';
 }
 function tick(now){
   const dt=last?Math.min(46,Math.max(1,now-last)):16.67;last=now;request=0;
   if(wet){wet.time+=dt;if(wet.time>=wet.duration||reduced.matches||wet.selecting!==chosen.has(i))stopWater()}
   const run=model.advance(dt,reduced.matches);paint();
   if(run||wet)wake();
   else{
    last=0;
    if(!model.active){btn.style.zIndex='';face.style.transform='none';face.style.willChange='auto';}
   }
 }
 function wake(){if(!signal.aborted&&!request)request=requestAnimationFrame(tick)}
 function expand(){
   if(activeTile!==tile||!model.active)return;
   model.expanded=true;btn.setAttribute('aria-expanded','true');
   btn.setAttribute('aria-label',name+'，'+description+'。'+shortcut);
   if(touch){blockTap=true;if(details){leave(false);details(i);return}}
   wake();
 }
 function enter(){
   if(signal.aborted)return;
   if(bulkFlight&&!bulkFlight.manual.has(i))return;
   if(model.active)return;
   if(activeTile)activeTile.leave(true);
   activeTile=tile;model.enter();btn.classList.add('over');btn.style.zIndex=50;
   face.style.willChange='transform';clearTimeout(timer);timer=setTimeout(expand,revealAfter);
   wake();
 }
 function aim(e){
   if(e.pointerType==='touch'||(bulkFlight&&!bulkFlight.manual.has(i)))return;
   if(!model.active)enter();if(!model.active)return;
   const q=btn.getBoundingClientRect(),scale=q.width/184;
   const x=(e.clientX-q.left)/scale,y=(e.clientY-q.top)/scale;
   const v=model.open.value;
   model.point((x-92-v*(model.growX+60))/(92+60*v),(y-37.5-v*(model.growY+39))/(37.5+39*v));wake();
 }
 function leave(elastic=true){
   if(!model.active)return;
   clearTimeout(timer);if(activeTile===tile)activeTile=null;
   model.exit(elastic&&!reduced.matches);btn.classList.remove('over');btn.style.zIndex=24;
   btn.setAttribute('aria-expanded','false');btn.setAttribute('aria-label',name+'，'+note);wake();
 }
 btn.addEventListener('pointerenter',e=>{if(e.pointerType!=='touch'){touch=false;blockTap=false;enter();aim(e)}});
 btn.addEventListener('pointermove',aim);
 btn.addEventListener('pointerleave',e=>{if(e.pointerType!=='touch')leave(true)});
 btn.addEventListener('pointerdown',e=>{
   touch=e.pointerType==='touch';blockTap=false;
   if(touch&&model.expanded){blockTap=true;leave(false);return}
   enter();if(!touch)aim(e);
   if(e.button===0){model.down=true;wake()}
 });
 btn.addEventListener('pointerup',e=>{model.down=false;wake();if(e.pointerType==='touch'&&!model.expanded)leave(false)});
 btn.addEventListener('pointercancel',()=>leave(false));
 btn.addEventListener('click',()=>{
   if(blockTap){blockTap=false;return}
   const on=!shown.has(i);
   const linked=items===BASEMODS&&menuGroup.includes(i);
   for(const id of linked?menuGroup:[i]){
    if(bulkFlight){bulkFlight.manual.add(id);wipeClipping(tiles[id])}
    if(on){chosen.add(id);shown.add(id)}else{chosen.delete(id);shown.delete(id)}
   }
   if(linked)toast('导航、盖亚枪械和房间管理会一起安装或移出。');
   selectWater(on);
   update(shown);
 });
 btn.addEventListener('focus',()=>{if(btn.matches(':focus-visible')){touch=false;enter()}});
 btn.addEventListener('blur',()=>{if(!btn.matches(':hover')&&!touch)leave(false)});
 btn.addEventListener('contextmenu',e=>{e.preventDefault();if(details){leave(false);details(i)}else{enter();clearTimeout(timer);expand()}});
});
function clearFloat(){if(activeTile)activeTile.leave(false)}
// Keep the requested result separate from the visible pass. Rapid successive
// commands start where the previous frame ended; manual clicks take precedence.
let bulkFlight=null,shown=new Set(initial);
const bulkButtons=[...document.querySelectorAll('#bulk button')];
function wipeClipping(t){
 if(!t.plates)return;
 for(const node of t.plates)node.remove();
 t.btn.classList.remove('washing');t.plates=null;
}
function maskSweep(t,p,base,arrive){
 if(base===arrive){wipeClipping(t);return}
 if(!t.plates){
   const a=span('washBase',''),b=span('washFront','');
   a.setAttribute('aria-hidden','true');b.setAttribute('aria-hidden','true');
   t.face.append(a,b);t.plates=[a,b];t.btn.classList.add('washing');
 }
 const [a,b]=t.plates;
 a.setAttribute('data-on',String(base));b.setAttribute('data-on',String(arrive));
 b.style.clipPath='polygon('+p.poly.map(q=>q[0].toFixed(2)+'px '+q[1].toFixed(2)+'px').join(',')+')';
}
function stopBulk(settle){
 const f=bulkFlight;if(!f)return;
 bulkFlight=null;cancelAnimationFrame(f.id);f.svg.remove();
 for(const t of tiles)wipeClipping(t);
 f.btn.classList.remove('running');deck.setAttribute('aria-busy','false');
 if(settle)update(chosen)
}
function renderBulk(f,dt){
 if(f!==bulkFlight)return;
 f.elapsed+=dt;
 const state=tideView(f.elapsed,f.back,f.start);
 f.position=state.position;
 const visible=new Set(),active=new Set();
 for(const t of tiles){
   const i=t.index,arrived=state.coverage[i]||f.manual.has(i);
   if((arrived?chosen:f.before).has(i))visible.add(i);
 }
 // Across each tile the advancing water uncovers a continuous slice of the
 // incoming state. No other tile changes outline until the crest reaches it.
 for(const p of state.fronts){
   const i=p.id;if(!tiles[i]||f.manual.has(i))continue;
   active.add(i);
   maskSweep(tiles[i],p,(f.back?chosen:f.before).has(i),(f.back?f.before:chosen).has(i));
 }
 for(const t of tiles)if(!active.has(t.index))wipeClipping(t);
 if(visible.size!==shown.size||[...visible].some(i=>!shown.has(i)))update(visible);
 fillWave(f.svg,state.shapes,1);
 f.svg.style.zIndex=state.finalAge>=0?'21':'19';
 if(state.complete){stopBulk(true);return}
 f.id=requestAnimationFrame(now=>{
   const delta=f.lastTime?Math.max(1,now-f.lastTime):16.67;
   f.lastTime=now;
   renderBulk(f,Math.min(delta,56));
 });
}
function startBulk(op){
 const all=items.map((_,i)=>i),before=new Set(shown),old=bulkFlight;
 if(!items.length)return;const target=new Set(op===0?all:op===1?all.filter(i=>!chosen.has(i)):op===2?[]:getPreset());
 const back=op!==0;
 clearFloat();stopBulk(false);
 tiles.forEach(t=>t.stopWater());chosen=target;
 if(reduced.matches||document.hidden){update(chosen);return}
 let start=back?trackLength:0;
 if(old&&old.back!==back){
   const beyond=tidePath.filter(p=>back?p.end>old.position:p.start<old.position);
   if(beyond.every(p=>before.has(p.id)===target.has(p.id)))start=old.position;
 }
 const svg=waveLayer(app,true);svg.setAttribute('class','tide');
 svg.style.width=W+'px';svg.style.height=H+'px';svg.setAttribute('viewBox','0 0 '+W+' '+H);
 const f={before,back,start,position:start,elapsed:0,id:0,lastTime:0,svg,manual:new Set(),btn:bulkButtons[op]};
 bulkFlight=f;f.btn.classList.add('running');deck.setAttribute('aria-busy','true');
 renderBulk(f,0);
}
bulkButtons.forEach((b,i)=>{b.disabled=!items.length;b.addEventListener('click',()=>startBulk(i),{signal})});
document.addEventListener('visibilitychange',()=>{if(document.hidden)stopBulk(true)},{signal});
reduced.addEventListener('change',()=>{if(reduced.matches)stopBulk(true)},{signal});
document.addEventListener('pointerdown',e=>{if(activeTile&&!activeTile.btn.contains(e.target))clearFloat()},{capture:true,signal});
addEventListener('keydown',e=>{if(e.key==='Escape')clearFloat()},{signal});addEventListener('blur',clearFloat,{signal});reduced.addEventListener('change',clearFloat,{signal});update();

return {clearFloat,stopBulk,update,select:startBulk,chosen:()=>chosen,settle(){stopBulk(true);clearFloat()},destroy(){clearFloat();stopBulk(true);abort.abort();tiles.forEach(t=>t.dispose());deck.replaceChildren()}};
}
