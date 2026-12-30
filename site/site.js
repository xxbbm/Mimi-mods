// DawnUI elastic-tabs, accordion and download-ring, adapted for a native file link.
// Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
// https://github.com/csuyincs-creator/dawnui  ·  /notices.txt
'use strict'
const one = selector => document.querySelector(selector)
const all = selector => Array.from(document.querySelectorAll(selector))
const motion = () => !matchMedia('(prefers-reduced-motion: reduce)').matches
const svg = one('#waves')
for (let i = 0; i < 31; i++) {
  const f = i / 30
  const path = document.createElementNS('http://www.w3.org/2000/svg', 'path')
  path.setAttribute('d', 'M -5 ' + (310 - 152 * f)
    + ' C 318 ' + (186 + 190 * f) + ' 556 ' + (62 + 267 * f) + ' 898 ' + (160 + 65 * f)
    + ' S 1440 ' + (434 - 580 * f) + ' 1610 ' + (92 + 215 * f))
  path.setAttribute('fill', 'none')
  path.setAttribute('stroke-width', '0.68')
  path.setAttribute('stroke', 'url(#thread)')
  svg.append(path)
}

const previews = all('.tabs button')
const pill = one('.tabs .pill')
const screenImage = one('#screenImage')
const frame = one('#live iframe')
const pages = ['back','keys','pad','macro','look','left']
const send = data => frame.contentWindow?.postMessage({mimi:1,...data},'*')
let ready = false, expanded = false
let active = 0
// The front edge moves first. The rear catches up using DawnUI's two spring settings.
function spring(t,k,d) {
  const w = Math.sqrt(k - d*d/4)
  return 1 - Math.exp(-d*t/2) * (Math.cos(w*t) + d/(2*w) * Math.sin(w*t))
}
function slide(from,to) {
  const width = previews[0].offsetWidth
  const target = width*to
  const current = pill.getBoundingClientRect()
  const start = current.left - previews[0].getBoundingClientRect().left
  const end = start + current.width
  pill.getAnimations().forEach(a => a.cancel())
  pill.style.width = width+'px'
  pill.style.transform = 'translateX('+target+'px)'
  if (!motion() || from === to) return
  const right = to > from
  const frames = Array.from({length:36}, (_,i) => {
    const soft = spring(i/60,150,21)
    const stiff = spring(i/60,520,38)
    const a = start + (target-start)*(right ? soft : stiff)
    const b = end + (target+width-end)*(right ? stiff : soft)
    return { transform:'translateX('+a+'px)', width:Math.max(34,b-a)+'px' }
  })
  pill.animate(frames,{duration:583})
}
function swap(img, name, alt, direction) {
  img.src = '/assets/'+name+'.png'
  img.alt = alt
  if (!motion()) return
  img.getAnimations().forEach(a => a.cancel())
  img.animate([{opacity:.48,transform:'translateX('+(direction*14)+'px)'},{opacity:1,transform:'none'}],
    {duration:320,easing:'cubic-bezier(.17,.75,.22,1)'})
}
function pick(index,fromApp=false) {
  index = Math.max(0, Math.min(index, previews.length-1))
  if (index === active) return
  const tab = previews[index]
  slide(active,index)
  previews.forEach(button => button.setAttribute('aria-pressed',String(tab === button)))
  if (!ready) swap(screenImage,tab.dataset.pic,tab.dataset.caption,Math.sign(index-active))
  active = index
  if (ready && !fromApp) send({page:pages[index]})
}
previews.forEach((tab,index) => {
  tab.addEventListener('click', () => pick(index))
  tab.addEventListener('keydown', e => {
    if (!['ArrowLeft','ArrowRight'].includes(e.key)) return
    e.preventDefault()
    pick(index+(e.key==='ArrowRight'?1:-1))
    previews[active].focus()
  })
})
addEventListener('resize',() => slide(active,active))
const screenBox = one('#live')
const stage = one('.stage')
const toggleSize = one('.expand')
const demo = one('.menu-demo')
const theme = one('.theme')
const doc = document.documentElement
let dark = false, inFlight, resting, last, desired
try { dark = localStorage.getItem('mimi-site-theme')==='dark' } catch {}
function applyMode() {
  doc.classList.toggle('night',dark)
  theme.setAttribute('aria-label',dark?'切换至日间模式':'切换至夜间模式')
  theme.setAttribute('aria-pressed',String(dark))
  one('.theme use').setAttribute('href',dark?'#sun':'#moon')
  one('meta[name=theme-color]').content=dark?'#191b23':'#f9fafc'
}
applyMode()
async function changeMode(next,fromFrame=false) {
  if (next===dark) return
  dark=next
  try { localStorage.setItem('mimi-site-theme',dark?'dark':'light') } catch {}
  if (!fromFrame && ready) send({night:dark})
  if (!motion() || !document.startViewTransition) { applyMode(); return }
  if (inFlight) inFlight.skipTransition()
  const t=(fromFrame?frame:theme).getBoundingClientRect()
  const x=t.x+t.width*(fromFrame ? .045 : .5), y=t.y+t.height*(fromFrame ? .95 : .5)
  const r=Math.ceil(Math.hypot(Math.max(x,innerWidth-x),Math.max(y,innerHeight-y)))
  const circles=[0,r].map(n=>'circle('+n+'px at '+x+'px '+y+'px)')
  const transition=inFlight=document.startViewTransition(applyMode)
  try {
    await transition.ready
    if (transition!==inFlight) return
    doc.animate({clipPath:next?circles:circles.reverse()},{
      duration:590,easing:'cubic-bezier(.19,.76,.21,1)',pseudoElement:next?'::view-transition-new(root)':'::view-transition-old(root)'
    })
    await transition.finished
  } catch { applyMode() }
  if(transition===inFlight)inFlight=null
}
theme.addEventListener('click',()=>changeMode(!dark))
function rest() {
  clearTimeout(resting)
  stage.classList.remove('aim')
  stage.style.removeProperty('--rx')
  stage.style.removeProperty('--ry')
  stage.style.removeProperty('--tx')
  stage.style.removeProperty('--ty')
}
function aim([x,y]) {
  if(expanded || !motion())return
  const u=2*x-1,v=2*y-1
  stage.classList.add('aim')
  stage.style.setProperty('--rx',(-v*1.1)+'deg')
  stage.style.setProperty('--ry',(u*1.8-1)+'deg')
  stage.style.setProperty('--tx',u*10+'px')
  stage.style.setProperty('--ty',v*7+'px')
}
stage.addEventListener('pointerleave',()=>{resting=setTimeout(rest,95)})
function enlarge(on) {
  if (expanded===on) return
  expanded=on;rest()
  const showcase=one('.showcase'), pos=showcase.getBoundingClientRect()
  if(on) {
    last=document.activeElement
    one('.hero').style.minHeight=one('.hero').offsetHeight+'px'
  }
  doc.classList.toggle('enlarged',on)
  if(!on)one('.hero').style.removeProperty('min-height')
  all('header,.copy,.guide,.faq,footer').forEach(el=>el.inert=on)
  toggleSize.setAttribute('aria-expanded',String(on))
  one('.expand span').textContent=on?'退出放大':'放大操作'
  if(ready)send({expanded:on})
  if(on)toggleSize.focus({preventScroll:true})
  else last?.focus({preventScroll:true})
  slide(active,active)
  if(motion()) {
    const r=showcase.getBoundingClientRect()
    stage.animate([{opacity:.75,transform:'scale('+Math.max(.8,Math.min(1.1,pos.width/r.width))+')'},{opacity:1,transform:'none'}],{duration:330,easing:'cubic-bezier(.2,.7,.25,1)'})
  }
}
toggleSize.addEventListener('click',()=>enlarge(!expanded))
demo.addEventListener('click',()=>{
  if(!ready)return
  enlarge(true)
  send({settings:true})
  frame.focus({preventScroll:true})
})
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&expanded)enlarge(false)})
one('.showcase').addEventListener('click',e=>{if(expanded&&e.target===e.currentTarget)enlarge(false)})
addEventListener('message',e=>{
  const d=e.data
  if(e.source!==frame.contentWindow || d?.mimi!==1) return
  if(d.ready){
    ready=true
    screenBox.classList.add('live')
    one('.live-note>span').textContent='在线体验 · 不改动电脑文件'
    demo.hidden=false
    send({night:dark,page:pages[active],expanded})
    return
  }
  if(!ready)return
  if(['menu','busy','free'].includes(d.settingsView)){
    stage.classList.toggle('menu-open',d.settingsView==='menu')
    demo.disabled=d.settingsView==='busy'
  }
  if(d.close && expanded)enlarge(false)
  if(d.expand)enlarge(!expanded)
  if(typeof d.night==='boolean')changeMode(d.night,true)
  if(pages.includes(d.page))pick(pages.indexOf(d.page),true)
  if(d.rest)rest()
  if(Array.isArray(d.point)&&d.point.length===2&&d.point.every(n=>Number.isFinite(n)&&n>=0&&n<=1)) {
    clearTimeout(resting)
    aim(d.point)
  }
})
setTimeout(()=>{if(!ready)one('.live-note>span').textContent='界面截图 · 体验版加载中'},9500)

const steps = all('.steps button')
const hints = ['安装器首次启动时的游戏选择引导','同时选择两个游戏，下载量约 3.40 GB','安装完成后点击打开 Mimi-mods']
steps.forEach((step,index) => step.addEventListener('click', () => {
  steps.forEach(s => s.setAttribute('aria-pressed',String(s===step)))
  swap(one('#stepImage'),step.dataset.step,hints[index],1)
}))
const questions = all('.acc details')
questions.forEach(row=>row.addEventListener('toggle',()=>{
  if (row.open) questions.forEach(other=>{if (other!==row)other.open=false})
}))

const files = one('#downloads')
const moreFiles = one('#moreFiles')
if (typeof files.showModal === 'function') {
  moreFiles.setAttribute('aria-haspopup','dialog')
  moreFiles.addEventListener('click',event=>{
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return
    event.preventDefault()
    if (!files.open) files.showModal()
  })
  files.addEventListener('click',event=>{if (event.target===files) files.close()})
  files.addEventListener('close',()=>moreFiles.focus({preventScroll:true}))
}
const download = one('.dr')
// Leave saving to the browser. This animation acknowledges the click only.
download.addEventListener('click', () => {
  if (download.classList.contains('load')) return
  one('#receipt').textContent = '请在下载记录里打开 Mimi-mods-Setup.exe。'
  if (!motion()) return
  download.classList.add('load')
  setTimeout(()=>download.classList.add('done'),850)
  setTimeout(()=>download.classList.remove('load','done'),1850)
})
if (/Android|iPhone|iPad|Mobile/i.test(navigator.userAgent)) {
  one('#receipt').textContent = '请在 Windows 电脑上打开本页安装。'
}
fetch('/SHA256SUMS.txt').then(r=>r.ok?r.text():'').then(text=>{
  const hash=text.match(/^([a-fA-F0-9]{64}) +Mimi-mods-Setup\.exe\s*$/m)
  if (hash) one('#hash').textContent=hash[1]
}).catch(()=>{})
