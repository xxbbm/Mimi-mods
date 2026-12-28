// A tiny software renderer for a jointed model. Coordinates are metres along
// the path, height, and the side facing the lens. Near surfaces are shaded
// from normals at the ray hit, with a 2x2 resolve for the thin moving parts.
function createPassRenderer(width,height,rgba,wall){
 const SS=2,TAU=2*Math.PI;
 const {sin,cos,sqrt,abs,max,min,round,floor,ceil}=Math;
 const interp=(a,b,t)=>a+(b-a)*t,plus=(a,x,y,z)=>[a[0]+x,a[1]+y,a[2]+z],
 between=(a,b,t)=>[interp(a[0],b[0],t),interp(a[1],b[1],t),interp(a[2],b[2],t)];
 const yellow=[248,186,12,.16],hood=[255,204,25,.21],ochre=[169,98,5,.12],lime=[255,232,92,.33],
 rubber=[28,26,22,.07],seal=[57,54,41,.17],black=[14,14,14,.13],steel=[110,109,86,.42],
 lens=[16,24,25,.75],white=[228,237,216,.46],tape=[201,195,142,.26],tank=[92,87,59,.27];
 const ash=[21,19,18,.09],soot=[12,12,12,.038],pore=[48,43,33,.12],
 tendril=[29,26,23,.17],shell=[41,34,29,.23],amber=[230,117,36,.36],crease=[89,59,31,.16];
 let zBuffer=new Float32Array(0),rgb=new Uint32Array(0),x0,y0,rw,rh,
 center,floorY,S,depth,light,cyaw,syaw;
 const proj=p=>[center+S*(p[0]*cyaw-p[2]*syaw),floorY-S*p[1],S*(p[0]*syaw+p[2]*cyaw)];
 function ball(p,r,m){link(p,p,r,r,m)}
 // Maximize z over the cone swept by a sphere with linearly changing radius.
 function link(P,Q,r,R,m){
  const a=proj(P),b=proj(Q);
  const x=a[0],y=a[1],z=a[2],dx=b[0]-x,dy=b[1]-y,dz=b[2]-z;
  r*=S;R*=S;
  const u=max(0,floor(min(x-r,b[0]-R))),v=max(0,floor(min(y-r,b[1]-R))),
  U=min(rw,ceil(max(x+r,b[0]+R))),V=min(rh,ceil(max(y+r,b[1]+R)));
  if(v>=V||u>=U)return;
  const dr=R-r,A=dx*dx+dy*dy-dr*dr,F=A>.001?dz/sqrt(A*(A+dz*dz)):0;
  const mr=m[0],mg=m[1],mb=m[2],spec=m[3],part=light*(1+Math.max(-.12,Math.min(.04,(P[2]+Q[2])*.22)));
  for(let j=v;j<V;j++){
   const oy=j+.5-y,oyy=oy*oy,off=j*rw;
   for(let i=u;i<U;i++){
    const ox=i+.5-x;
    let t=0;
    if(A>.001){
     const B=ox*dx+oy*dy+r*dr,K=B/A,h=r*r-ox*ox-oyy+B*K;
     if(h<=0)continue;
     t=max(0,min(1,K+F*sqrt(h)))
    }else if(R+dz>r)t=1;
    const radius=r+dr*t,nx=ox-t*dx,ny=oy-t*dy,disc=radius*radius-nx*nx-ny*ny;
    if(disc<=0)continue;
    const nz=sqrt(disc),q=z+dz*t+nz,idx=off+i;
    if(q<=zBuffer[idx])continue;
    zBuffer[idx]=q;
    let diff=(.32*nx-.864*ny+.389*nz)/radius;
    const h=max(0,(.215*nx-.542*ny+.813*nz)/radius);
    const h2=h*h,h4=h2*h2,h8=h4*h4;
    const gloss=spec*(162*h8*h8*h4+28*h4);
    const bounce=max(0,(.62*ny-.54*nx+.16*nz)/radius);
    const rim=1-nz/radius;
    const l=part*(.505+.57*max(diff,0)+.128*bounce+.13*rim*rim);
    const highlight=gloss*light+max(0,-ny/radius)*rim*rim*15;
    const red=min(255,mr*l+highlight+3.5)|0,green=min(255,mg*l+highlight*.987+2.6)|0,blue=min(255,mb*l+highlight*.84+1.6)|0;
    rgb[idx]=(red|(green<<8)|(blue<<16))>>>0
   }
  }
 }
 function chain(points,radii,material){
  for(let i=1;i<points.length;i++)link(points[i-1],points[i],radii[i-1],radii[i],material)
 }
 function cloth(a,b,base,end){
  const p=between(a,b,.19),q=between(a,b,.56),l=between(a,b,.78),m=between(a,b,.84);
  chain([a,p,q,l,m,b],[base*.88,base,interp(base,end,.57),end*1.07,end*1.14,end*.9],yellow);
  const edge=plus(l,-.014,.012,.001);link(l,edge,end*1.045,end*1.055,ochre);
  const fold=between(a,b,.64),rr=interp(base,end,.57);
  link(plus(fold,.005,-.01,.006),plus(fold,.002,0,-.004),rr*1.04,rr*.99,yellow);
 }
 function shadow(f,side,r,depthRadius,alpha){
  const point=proj([f,0,side]),cx=point[0],cy=point[1]+1,w=r*S,h=depthRadius*S;
  const left=max(0,floor(cx-w)),right=min(rw,ceil(cx+w)),top=max(0,floor(cy-h)),bottom=min(rh,ceil(cy+h));
  for(let j=top;j<bottom;j++)for(let i=left;i<right;i++){
   const idx=j*rw+i;
   if(zBuffer[idx]>-1000)continue;
   const d=1-((i-cx)/w)**2-((j-cy)/h)**2;
   if(d<=0)continue;
   const c=rgb[idx],k=1-alpha*d*d;
   rgb[idx]=((c&255)*k|0)|(((c>>>8&255)*k|0)<<8)|(((c>>>16&255)*k|0)<<16)
  }
 }
 function solveLeg(h,a,L,L2,bend){
  const dx=a[0]-h[0],dy=a[1]-h[1],d=max(.01,Math.hypot(dx,dy));
  const q=(L*L-L2*L2+d*d)/(2*d),n=bend*sqrt(max(0,L*L-q*q));
  return [h[0]+(dx*q-dy*n)/d,h[1]+(dy*q+dx*n)/d,(h[2]+a[2])*.5]
 }
 function runner(v){
  const phase=(v.distance/2.69+.16)%1,k=phase*TAU,cycle=cos(k+.24);
  const rise=-.057*cos(2*k-1.92),hipY=.913+rise,lean=.17+.018*cos(2*k-.65);
  const hip=[0,hipY,0],neck=[lean,hipY+.522,0],bob=.012*sin(k*2);
  const step=f=>{
   if(f<.308)return [.381-2.69*f,.108,0];
   const pts=[[.308,-.447,.108,0],[.367,-.562,.212,-.84],[.436,-.627,.445,-1.37],[.504,-.558,.62,-1.31],[.592,-.304,.661,-1.19],[.683,.044,.535,-.97],[.763,.298,.376,-.43],[.87,.487,.205,-.04],[.943,.461,.135,.065],[1,.381,.108,0]];
   let j=1;while(f>pts[j][0]&&j<pts.length-1)j++;
   const a=pts[j-1],b=pts[j],t=(f-a[0])/(b[0]-a[0]);
   return [1,2,3].map(n=>interp(a[n],b[n],t))
  };
  const legs=[];
  shadow(-.11,.08,.74,.114,.35);
  for(let which of [-1,1]){
   const f=(phase+(which>0?0:.5))%1;
   const [x,y,roll]=step(f),z=.102*which;
   const h=[.041*cycle*which,hipY+.017*which*sin(k),z],a=[x,y,z*1.2],knee=solveLeg(h,a,.452,.446,1);
   const foot=(d,h)=>plus(a,d*cos(roll)-h*sin(roll),d*sin(roll)+h*cos(roll),0);
   const toe=foot(.138,-.041),heel=foot(-.055,-.04);
   shadow(x+.036,z,.255+.13*y,.038+.07*y,.69*max(0,1-(y-.108)*2.4));
   legs.push({h,knee,a,toe,heel,foot})
  }
  for(const {h,knee,a,toe,heel,foot} of legs){
   cloth(h,knee,.121,.091);ball(knee,.101,yellow);
   cloth(knee,between(knee,a,.72),.099,.082);
   const top=between(knee,a,.57);
   link(top,a,.085,.068,rubber);
   link(top,between(knee,a,.612),.091,.091,black);
   link(heel,toe,.062,.068,black);
   link(foot(.096,-.061),foot(.181,-.056),.04,.044,seal);
   link(a,foot(.092,-.028),.077,.063,rubber);
   link(foot(-.06,-.075),foot(.154,-.078),.029,.03,black)
  }
  link(hip,between(hip,neck,.42),.154,.151,yellow);
  link(between(hip,neck,.25),between(hip,neck,.82),.159,.177,yellow);
  link(between(hip,neck,.69),neck,.179,.14,hood);
  const chest=between(hip,neck,.62);
  for(let dir of [-1,1]){
   chain([plus(neck,-.064,.014,dir*.117),plus(chest,.113,.135,dir*.144),plus(chest,.155,.032,dir*.104),plus(hip,.18,.121,dir*.089)],[.028,.027,.022,.018],rubber);
   link(plus(hip,.011,.129,dir*.16),plus(hip,.037,.088,dir*.164),.043,.039,rubber)
  }
  link(plus(chest,.162,-.05,0),plus(chest,.182,.115,0),.009,.007,ochre);
  link(plus(hip,.019,.097,0),plus(hip,.024,.133,0),.176,.17,rubber);
  link(plus(hip,.176,.10,.034),plus(hip,.181,.124,.007),.032,.032,steel);
  // Breathing cylinder, webbing, valve, side buckles and hood gasket.
  const topPack=plus(neck,-.189,-.01,.004),basePack=plus(hip,-.164,.161,.01);
  link(basePack,topPack,.095,.10,seal);
  link(plus(basePack,-.051,.006,0),plus(topPack,-.064,-.018,0),.072,.081,tank);
  for(let q of [.19,.77]){
    const p=plus(between(basePack,topPack,q),-.036,0,0);
    link(p,plus(p,.004,.008,0),.105,.105,rubber)
  }
  link(topPack,plus(topPack,.02,.09,0),.028,.023,steel);
  for(let d of [-1,1]){
    const side=plus(neck,-.066,-.013,d*.139);
    chain([plus(topPack,0,0,.077*d),side,plus(neck,.095,-.057,d*.141),plus(hip,.116,.144,d*.115)],[.031,.031,.021,.02],rubber)
  }
  link(plus(neck,-.017,-.035,0),plus(neck,.02,.069,0),.131,.115,ochre);
  const head=plus(neck,.059,.156+bob,0);
  link(plus(head,-.02,-.077,0),plus(head,.002,.024,0),.146,.148,hood);
  ball(plus(head,.001,.054,0),.132,hood);
  // Short glance towards the camera just before reaching the bend.
  const turn=.23+1.35*Math.exp(-((v.p-.465)**2)/.0035)+.047*sin(k);
  const point=(x,y,z)=>plus(head,x*cos(turn)-z*sin(turn),y,x*sin(turn)+z*cos(turn));
  link(point(.083,-.053,0),point(.088,.042,0),.122,.119,rubber);
  link(point(.114,-.059,0),point(.123,.026,0),.108,.10,black);
  for(let s of [-1,1]){
   const lensC=point(.185,.021,s*.051);
   ball(lensC,.054,seal);ball(point(.194,.02,s*.051),.052,lens);
   ball(point(.218,.045,s*.072),.013,white);
   link(point(.133,-.075,.077*s),point(.145,-.079,.134*s),.054,.045,rubber);
   ball(point(.148,-.08,.143*s),.036,seal)
  }
  link(point(.18,-.063,0),point(.226,-.084,0),.063,.054,black);
  ball(point(.236,-.085,0),.043,seal);
  const mask=point(.15,-.068,.138);
  chain([mask,plus(mask,.013,-.097,.014),plus(neck,.075,-.175,.175),plus(topPack,0,-.12,.084)],[.019,.02,.022,.018],black);
  for(let s of [-1,1]){
   const f=k+(s>0?0:Math.PI),swing=cos(f+.4);
   const A=-.37-.96*swing,B=A+1.74-.11*swing+.155*sin(f);
   const shoulder=plus(neck,-.029-.059*cycle*s,-.057,.184*s);
   const elbow=plus(shoulder,.30*sin(A),-.30*cos(A),.068*s);
   const wrist=plus(elbow,.258*sin(B),-.258*cos(B),-.052*s);
   cloth(shoulder,elbow,.096,.076);
   link(between(shoulder,elbow,.35),between(shoulder,elbow,.41),.094,.091,tape);
   cloth(elbow,wrist,.081,.057);
   link(between(elbow,wrist,.81),wrist,.065,.054,rubber);
   const knuckle=plus(wrist,.068*sin(B),-.068*cos(B),0);
   link(wrist,knuckle,.052,.062,black);
   ball(plus(knuckle,.031,.005,.03*s),.027,seal)
  }
 }
 function pursuer(v){
  const t=v.time/1000,cycle=v.distance/3.37,g=TAU*cycle,jolt=.027*sin(t*43)+.018*sin(t*67);
  const cry=Math.exp(-(((v.p-.72)/.15)**2)),rise=.115*sin(g*2-.45)+.042*cos(g);
  const sway=.08*sin(g-.7);
  const hip=[-.36,.94+rise+.065*cos(g),sway],ridge=[-.085,1.29+rise-.047*cos(g+.52)+cry*.24,.62*sway];
  const fore=[.297,1.11+rise-.105*cos(g+.44)+cry*.201,-.61*sway];
  const maw=plus(fore,.408+jolt,.083+.065*sin(g+.35)+cry*.29+jolt,-.74*sway);
  shadow(-.08,0,1.28,.157,.51);
  shadow(.39,.08,.89,.12,.28);
  // Alternating tripods plant on the carpet. Each tarsus hooks down before
  // the main mass reaches it, then folds under the lifted joint as it recovers.
  const legs=[];
  for(let dir of [-1,1])for(let i=0;i<3;i++){
    const f=(cycle+(dir<0?.5:0)+[0,.48,.93][i])%1;
    const anchor=plus(i===0?hip:i===1?between(hip,fore,.51):fore,.038*dir,.057*i-.09,dir*.126);
    const base=[-.797,.015,.769][i],reach=3.37*.345;
    let x,y;
    if(f<=.345){x=base+reach*(.5-f/.345);y=0}
    else{
      const s=(f-.345)/.655;
      x=base-reach*.5*cos(s*Math.PI)-.225*sin(TAU*s);
      y=(.36+.074*i)*Math.pow(sin(Math.PI*s),1.45)
    }
    const foot=[x,.028+y,dir*(.24+.093*i+.105*sin(f*TAU))];
    shadow(x,foot[2],.28,.058,.62*max(0,1-y*2.4));
    legs.push({i,dir,f,anchor,foot,y})
  }
  for(const {i,dir,f,anchor,foot,y} of legs){
    const elbow=solveLeg(anchor,foot,.692+i*.028,.973+i*.109,i===0?-1:1);
    elbow[2]+=dir*(.193+i*.028);
    if(i===1){elbow[0]-=.729;elbow[1]+=.246}
    const wrist=plus(between(elbow,foot,.74),i===0?.051:-.08,.015,dir*.083);
    const split=between(anchor,elbow,.38);
    chain([anchor,split,elbow,wrist,foot],[.085,.058,.044,.026,.014],ash);
    chain([plus(anchor,.039,-.07,.032*dir),plus(split,.023,-.059,.021*dir),elbow],[.052,.021,.013],shell);
    const knuckle=plus(elbow,i===0?-.024:.024,.026,.012*dir);
    link(elbow,knuckle,.065,.047,soot);
    link(knuckle,plus(knuckle,.027,-.026,dir*.029),.021,.013,pore);
    link(plus(elbow,-.038,-.003,-.021*dir),plus(wrist,-.037,.03,0),.015,.009,tendril);
    for(let k=0;k<3;k++){
     const q=between(elbow,wrist,.14+k*.105);
     link(q,plus(q,-.089-.041*k,-.093,.037*dir),.016,.002,soot)
    }
    for(let k=0;k<3;k++){
      const toe=plus(foot,.055+.026*k,.016+y*.083,.054*dir*(k-1));
      chain([foot,toe,plus(toe,.035,-.035,.013*dir)],[.026,.016,.004],soot)
    }
  }
  // Charred, overlapping seed husks above a flexible segmented abdomen.
  chain([hip,ridge,fore,maw],[.138,.183,.228,.117],soot);
  for(let k=0;k<=10;k++){
   const q=k/10,a=between(hip,fore,q),s=sin(Math.PI*q);
   const high=plus(a,-.108*s,.243*s+.102+.16*cry*s,.017*cos(g+q*5));
   const low=plus(a,.084,-.08-.159*s,0);
   link(low,high,.043+.064*s,.096+.116*s,k%2?soot:ash);
   const root=plus(high,-.04,.068,0);
   link(root,plus(root,-.168*s-.061,.107*s,.024*cos(k)),.078+.054*s,.026,shell);
   for(let side of [-1,1]){
     const r=plus(high,-.036,.025,side*(.078+.079*s));
     const l=plus(a,.058,-.035,side*(.11+.123*s));
     const edge=plus(low,.065,-.049+.028*sin(g+k),side*(.091+.057*s));
     chain([r,l,edge],[.049,.036,.009],k%2?ash:pore);
     if(k%3===1){const glow=plus(l,.007,.01,.037*side);link(glow,plus(glow,.009,-.061,.004*side),.011,.006,crease)}
   }
  }
  // Fine flexible filaments lag behind each turn and curl over the spine.
  for(let k=0;k<15;k++){
   const f=k/14,side=k%2?1:-1,a=plus(between(hip,ridge,f),.046*sin(k*12),.044+f*.109,.13*side);
   const len=.86+.36*cos(k*27)+.41*f;
   let last=a;
   for(let j=1;j<=12;j++){
    const u=j/12,lag=t*9.2-8*u+k*2.31;
    const point=plus(a,-u*len,.32*f*sin(u*Math.PI)+(.73*f-.42)*u+.155*sin(lag)*u-.161*u*u,.262*u*cos(lag*.8));
    const r0=.006+.022*(1-u);
    link(last,point,r0+.002,r0,j>9?ash:tendril);
    if(j===7&&k%3===0)link(last,plus(last,-.137,.143,.012),.012,.003,soot);
    last=point
   }
  }
  // A split, eyeless bloom with a dark throat and an amber membrane.
  const neck=between(fore,maw,.41);
  link(neck,plus(maw,-.08,.021,0),.157,.201,ash);
  ball(maw,.16,soot);
  const gape=.12+.102*cry+.064*sin(2*g+.12)+jolt;
  const throat=plus(maw,.088,.004,.012);
  link(plus(throat,0,-.085,0),plus(throat,.015,.085,0),.046,.05,crease);
  for(let k=0;k<9;k++){
   const a=k*TAU/9+.184*sin(g),u=sin(a),w=cos(a),open=.095+gape+.021*sin(k*41+g);
   const base=plus(maw,-.012,.098*u,.092*w),lobe=plus(maw,.14,u*open,w*open*.88);
   const tip=plus(maw,.255+.053*cos(k*24),u*open*.77,w*open*.65);
   chain([base,lobe,tip],[.092,.051,.008],k%2?ash:shell);
   const spur=plus(lobe,.036,-.092*u,-.094*w);
   link(lobe,spur,.016,.006,k%2?crease:pore);
   const gill=plus(between(base,lobe,.7),.046,.008*u,.052*w);
   if(k%2===1){
    const ember=[62+160*cry,34+54*cry,19,.23];
    link(gill,plus(gill,.056,u*.043,w*.029),.012+.007*cry,.005,ember)
   }
   link(base,plus(base,-.158,u*.173,w*.176),.035,.005,tendril)
  }
  for(let s of [-1,1]){
   const a=plus(maw,-.038,.101,s*.082),b=plus(a,-.139,.23,s*.086);
   chain([a,b,plus(b,-.237,.119+.106*sin(t*13+s),.04*s)],[.046,.019,.002],soot)
  }
 }
 return function render(actor,ox,oz,eye,horizon,sn,cs){
   const dx=actor.x-ox,dz=actor.z-oz;
   depth=dx*sn+dz*cs;
   const fx=width/2.35,fy=width/4.16,unit=fy/depth;
   const u=width*.5+fx*(dx*cs-dz*sn)/depth,base=height*.5+fy*horizon+unit*eye;
   const left=actor.who?2.37:1.05,right=actor.who?1.75:1.03;
   x0=max(0,floor(u-left*unit)-3);y0=max(0,floor(base-(actor.who?2.66:2.12)*unit)-3);
   rw=(min(width,ceil(u+right*unit)+4)-x0)*SS;rh=(min(height,ceil(base+.28*unit)+3)-y0)*SS;
   if(rw<=0||rh<=0)return;
   const area=rw*rh;if(zBuffer.length<area){zBuffer=new Float32Array(area+18000);rgb=new Uint32Array(zBuffer.length)}
   center=(u-x0)*SS;floorY=(base-y0)*SS;S=unit*SS;
   syaw=sin(actor.yaw);cyaw=cos(actor.yaw);
   // World-space lamp pools, and a darker patch behind the pillar.
   light=1.035-.106*cos(actor.p*13)-.14*Math.exp(-(((actor.p-.355)/.11)**2));
   const tw=rw/SS,th=rh/SS;
   for(let y=0;y<th;y++)for(let x=0;x<tw;x++){
     const off=(y*rw+x)*SS,orig=rgba[(y+y0)*width+x+x0],d=wall[x+x0];
     const lim=d>=depth+.01?-10000:d<depth-.32?10000:(depth-d)*S*3.5;
     zBuffer[off]=zBuffer[off+1]=zBuffer[off+rw]=zBuffer[off+rw+1]=lim;
     rgb[off]=rgb[off+1]=rgb[off+rw]=rgb[off+rw+1]=orig
   }
   if(actor.who)pursuer(actor);else runner(actor);
   for(let y=0;y<th;y++)for(let x=0;x<tw;x++){
     const off=2*(y*rw+x),a=rgb[off],b=rgb[off+1],c=rgb[off+rw],d=rgb[off+rw+1];
     const redblue=(((a&0xff00ff)+(b&0xff00ff)+(c&0xff00ff)+(d&0xff00ff))>>>2)&0xff00ff;
     const green=(((a&0xff00)+(b&0xff00)+(c&0xff00)+(d&0xff00))>>>2)&0xff00;
     rgba[(y+y0)*width+x+x0]=0xff000000|redblue|green
   }
 }
}
