// Moving characters use the same view, eye height and wall intersections as the room.
// This path passes behind the centre column, bends around the corner, then crosses the near hall.
const hallPath=(()=>{
 const nodes=[[-2.40,5.91],[-1.28,5.78],[-.02,5.69],[.91,5.51],[1.49,4.94],[1.87,4.07],[2.17,3.24],[2.80,2.81],[3.67,2.73],[4.86,2.67],[5.85,2.6]];
 const c=Math.cos(.156),s=Math.sin(.156),list=[];
 let length=0,last;
 for(let j=0;j<nodes.length-1;j++)for(let k=0;k<40;k++){
  const t=k/40,a=nodes[Math.max(j-1,0)],b=nodes[j],d=nodes[j+1],e=nodes[Math.min(j+2,nodes.length-1)];
  const sample=i=>b[i]+.5*t*((d[i]-a[i])+t*((2*a[i]-5*b[i]+4*d[i]-e[i])+t*(-a[i]+3*b[i]-3*d[i]+e[i])));
  const x=sample(0),z=sample(1),D=c*z+s*x,H=(c*x-s*z)/D;
  let yaw=0;
  if(last){
   const across=(H-last.H)*(D+last.D)*.5*4.16/2.35;
   length+=Math.hypot(across,D-last.D);yaw=Math.atan2(last.D-D,across)
  }
  list.push(last={x,z,D,H,yaw,length})
 }
 list[0].yaw=list[1].yaw;
 return {length,at(progress){
  const target=length*Math.max(0,Math.min(1,progress));
  let l=0,r=list.length-1;while(l+1<r){const m=(l+r)>>1;if(list[m].length<target)l=m;else r=m}
  const a=list[l],b=list[r],mix=(target-a.length)/(b.length-a.length);
  return {x:a.x+mix*(b.x-a.x),z:a.z+mix*(b.z-a.z),yaw:a.yaw+mix*(b.yaw-a.yaw),distance:target}
 }}
})();
const passTime={runner:3600,pursuer:2670};
function passage(kind,time){
 const p=time/passTime[kind],who=kind==='runner'?0:1,trail=hallPath.at(p);
 const ease=v=>{v=Math.min(1,Math.max(0,v));return v*v*(3-2*v)};
 const focus=ease((p-.16)/.52)*ease((1.005-p)/.17);
 // A slow dip to follow the footfalls. No flashing or full screen effects.
 return {...trail,p,time,who,lower:focus*.362,pitch:focus*.071,shade:who?(.064*ease((p-.05)/.23)*ease((.99-p)/.35)):0}
}
