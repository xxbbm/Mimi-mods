// One visit, one pair of passes. No animation frames run for the two-minute wait.
// This clock measures time actually spent on this page, not time since loading the file.
const hallSound=(()=>{
 let ctx=null,decoded=null,source=null,volume=null,generation=0,media=null;
 const encoded='__HALL_AUDIO__';
 function prime(){
  if(!ctx){
   const AudioEngine=window.AudioContext||window.webkitAudioContext;
   if(!AudioEngine)return;
   try{
    ctx=new AudioEngine();
    const bytes=Uint8Array.from(atob(encoded),c=>c.charCodeAt(0));
    decoded=ctx.decodeAudioData(bytes.buffer).catch(()=>null);
    volume=ctx.createGain();volume.gain.value=.53;volume.connect(ctx.destination)
   }catch{ctx=null;decoded=null}
  }
  if(ctx?.state==='suspended')ctx.resume().catch(()=>{})
 }
 function stop(){
   generation++;
   if(source){source.onended=null;try{source.stop()}catch{}source.disconnect();source=null}
   if(media){media.pause();media=null}
 }
 function play(ms){
   stop();if(ms>4230||document.hidden)return;
   const id=generation,startTime=performance.now();
   const when=()=>(ms+performance.now()-startTime)*.001;
   const blocked=()=>{if(id===generation)media=null};
   const fallback=()=>{
     if(id!==generation||!window.Audio||when()>=4.25)return;
     media=new Audio('data:audio/mpeg;base64,'+encoded);media.volume=.53;
     media.currentTime=when();media.play()?.catch(blocked)
   };
   if(!ctx)prime();
   if(!ctx||!decoded){fallback();return}
   const go=async()=>{
    const clip=await decoded;
    if(id!==generation||document.hidden)return;
    if(!clip||ctx.state!=='running'){fallback();return}
    const offset=when();if(offset>=clip.duration)return;
    source=ctx.createBufferSource();source.buffer=clip;source.connect(volume);
    source.onended=()=>{if(id===generation&&source){source.disconnect();source=null}};
    source.start(0,offset)
   };
   go().catch(fallback)
 }
 return {prime,stop,play}
})();
let paintPass=()=>{},onStage=null;
const corridor=(()=>{
 let q=null,raf=0,alarm=0,blurred=false;
 const now=()=>performance.now();
 const elapsed=()=>q?q.elapsed+(q.running?now()-q.since:0):0;
 function place(a){if(!a&&!onStage)return;onStage=a;paintPass(a)}
 function clearHandles(){
   if(raf)cancelAnimationFrame(raf);if(alarm)clearTimeout(alarm);raf=alarm=0
 }
 function pause(){
   if(!q||!q.running)return;
   q.elapsed=elapsed();q.running=false;q.played=false;clearHandles();hallSound.stop()
 }
 function stop(){pause();clearHandles();q=null;place(null)}
 function tick(){
   if(!q||!q.running)return;
   raf=alarm=0;
   if(document.hidden||topDialog()||S.page!=='back'||(blurred)){pause();return}
   const n=elapsed(),dt=n-q.first,dt2=n-q.second;
   let next=0,a=null;
   if(dt<0)next=-dt;
   else if(dt<passTime.runner)a=passage('runner',dt);
   else if(dt2<0)next=-dt2;
   else if(dt2<4450){
     if(!q.played){q.played=true;hallSound.play(dt2)}
     if(dt2<passTime.pursuer)a=passage('pursuer',dt2);
     else next=4450-dt2
   }else{
     q.elapsed=n;q.done=true;q.running=false;place(null);hallSound.stop();return
   }
   place(a);
   if(next>0)alarm=setTimeout(tick,Math.max(1,Math.ceil(next)));
   else raf=requestAnimationFrame(tick)
 }
 function sync(){
   if(S.page!=='back'){stop();return}
   if(!q||q.model!==S){
     stop();
     q={model:S,first:120000,second:150000,elapsed:0,running:false,done:false,played:false,since:0};
   }
   if(q.done)return;
   if(document.hidden||topDialog()||blurred){pause();return}
   if(!q.running){q.since=now();q.running=true;tick()}
 }
 function activate(e){
   if(e.isTrusted&&q&&!document.hidden&&!q.done&&elapsed()>119000)hallSound.prime()
 }
 addEventListener('focus',()=>{blurred=false;sync()});
 addEventListener('blur',()=>{blurred=true;sync()});
 document.addEventListener('visibilitychange',sync);
 document.addEventListener('pointerdown',activate,{capture:true,passive:true});
 document.addEventListener('keydown',activate,{capture:true});
 return {sync,pause,stop,elapsed}
})();
