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
const zoom = one('#zoom')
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
function pick(index) {
  index = Math.max(0, Math.min(index, previews.length-1))
  if (index === active) return
  const tab = previews[index]
  slide(active,index)
  previews.forEach(button => button.setAttribute('aria-pressed',String(tab === button)))
  swap(screenImage,tab.dataset.pic,tab.dataset.caption,Math.sign(index-active))
  active = index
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
let origin
let swiped = false
one('.screen').addEventListener('pointerdown',e => {
  swiped = false
  origin = e.clientX
})
one('.screen').addEventListener('pointerup',e => {
  const shift = origin - e.clientX
  if (Math.abs(shift) < 42) return
  swiped = true
  pick(active + Math.sign(shift))
})
screenImage.draggable = false
one('.screen').style.touchAction = 'pan-y pinch-zoom'
one('.screen').addEventListener('click', e => {
  if (swiped && e.detail) return
  one('#zoom img').src = screenImage.src
  one('#zoom img').alt = screenImage.alt
  zoom.showModal()
})
zoom.addEventListener('click', e => { if (e.target===zoom) zoom.close() })

const steps = all('.steps button')
const hints = ['安装器默认只选中逃离后室','打开求生之路 2 开关后，下载量变为 3.11 GB','安装完成后点击打开 Mimi-mods']
steps.forEach((step,index) => step.addEventListener('click', () => {
  steps.forEach(s => s.setAttribute('aria-pressed',String(s===step)))
  swap(one('#stepImage'),step.dataset.step,hints[index],1)
}))
const questions = all('.acc details')
questions.forEach(row=>row.addEventListener('toggle',()=>{
  if (row.open) questions.forEach(other=>{if (other!==row)other.open=false})
}))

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
