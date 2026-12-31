// Optional desktop-browser download. The ordinary link always stays usable.
// The signed-in session, cookies and referring page are never sent to a mirror.
export const version = '4.11.2.10'
export const file = 'Mimi-mods-' + version + '-Backrooms-Offline.zip'
const source = 'https://github.com/xxbbm/Mimi-mods/releases/download/v' + version + '/' + file
// Only hosts that serve cross-origin byte ranges AND expose Content-Range.
const mirrors = [
  'https://gh-proxy.org/', 'https://gh-proxy.com/', 'https://fastgit.cc/',
  'https://gh.monlor.com/', 'https://ghm.078465.xyz/'
]
const chunkSize = 4 * 1024 * 1024
const r2 = 'https://dl.pwpxx.top/releases/download/v' + version + '/' + file
const options = {credentials:'omit', referrerPolicy:'no-referrer', redirect:'error'}
const links = mirrors.map(prefix => prefix + source)

// Only use pinned hosts. Never follow a location or trust a filename from a probe.
export async function routeOrder(index, stop, enabled, request=fetch, random=Math.random) {
  const start=Math.floor(random()*links.length)
  const urls=links.slice(start).concat(links.slice(0,start))
  if (enabled===true) urls.unshift(r2)
  const sample=65536, deadline=AbortSignal.timeout(3500)
  const costs=urls.map(()=>Infinity)
  let position=0
  async function probe() {
    while(position<urls.length && !deadline.aborted && !stop.aborted){
      const i=position++, ctrl=new AbortController()
      const cancel=()=>ctrl.abort()
      stop.addEventListener('abort',cancel,{once:true})
      deadline.addEventListener('abort',cancel,{once:true})
      const started=performance.now()
      let reader
      try {
        const res=await request(urls[i],{...options,signal:ctrl.signal,headers:{Range:'bytes=0-65535'}})
        if(res.status!==206 || !res.body || res.headers.get('Content-Range')!=='bytes 0-65535/'+index.size)continue
        reader=res.body.getReader()
        let n=0
        while(n<sample) {
          const {done,value}=await reader.read()
          if(done)break
          n+=value.length
        }
        if(n===sample)costs[i]=performance.now()-started
      } catch { /* The remaining routes can still serve this file. */ }
      finally {
        stop.removeEventListener('abort',cancel)
        deadline.removeEventListener('abort',cancel)
        cancel()
        if(reader)await reader.cancel().catch(()=>{})
      }
    }
  }
  await Promise.all(Array.from({length:4},probe))
  stop.throwIfAborted()
  // A failed optional R2 probe should never delay a working mirror.
  return urls.map((url,i)=>({url,cost:costs[i]})).filter(v=>v.url!==r2||isFinite(v.cost))
    .sort((a,b)=>a.cost-b.cost).map(v=>v.url)
}

async function availableR2(stop) {
  const ctrl=new AbortController(), cancel=()=>ctrl.abort()
  const timer=setTimeout(cancel,1800)
  stop.addEventListener('abort',cancel,{once:true})
  try {
    stop.throwIfAborted()
    const response=await fetch('/api/delivery?mode=routes&file='+file,{...options,signal:ctrl.signal,cache:'no-store'})
    return response.ok && (await response.json()).r2===true
  } catch { return false }
  finally {clearTimeout(timer);stop.removeEventListener('abort',cancel)}
}

export function checkIndex(index) {
  if (index?.file !== file || index.block !== chunkSize || !Number.isSafeInteger(index.size) ||
      index.size < 300000000 || index.size > 1024 ** 3 || !Array.isArray(index.hashes) ||
      index.hashes.length !== Math.ceil(index.size / chunkSize) ||
      !index.hashes.every(hash => typeof hash === 'string' && /^[0-9a-f]{64}$/.test(hash)))
    throw Error('Invalid release index')
  return index
}

async function verify(block, expected) {
  const bytes = new Uint8Array(await crypto.subtle.digest('SHA-256', block))
  if (Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('') !== expected)
    throw Error('Corrupt block')
}

// One active body per user. Retry only from the last verified block. A source
// cannot pick a new name, a new digest, or any extra destination for the file.
export async function transfer(index, writer, stop, progress, request = fetch, random = Math.random, ordered=null) {
  const start = Math.floor(random() * links.length)
  const routes = ordered===null ? links.slice(start).concat(links.slice(0,start)) : ordered
  if (!routes.length || routes.some(url=>url!==r2 && !links.includes(url))) throw Error('Invalid route')
  const block = new Uint8Array(index.block)
  let saved = 0
  for (let attempt = 0; attempt < routes.length; attempt++) {
    stop.throwIfAborted()
    const control = new AbortController()
    const cancel = () => control.abort()
    stop.addEventListener('abort', cancel, {once:true})
    let pending = 0, since = performance.now(), last = since, sampled = 0, diskError = false
    let reader
    const timer = setInterval(() => {
      const now = performance.now()
      if (now - last >= 10000) return cancel()
      if (now - since >= 6500) {
        if (sampled * 1000 < (now - since) * 128 * 1024 &&
            attempt < routes.length - 1 && index.size - saved - pending > sampled) cancel()
        since = now
        sampled = 0
      }
    }, 500)
    try {
      progress(saved, attempt > 0)
      const end = index.size - 1
      const response = await request(routes[attempt], {
        ...options, signal:control.signal,
        headers:{Range:'bytes=' + saved + '-' + end}
      })
      if (response.status !== 206 || !response.body ||
          response.headers.get('Content-Range') !== 'bytes ' + saved + '-' + end + '/' + index.size)
        throw Error('Wrong download range')
      reader = response.body.getReader()
      since = last = performance.now()
      while (saved < index.size) {
        const {done, value} = await reader.read()
        stop.throwIfAborted()
        if (done || value.length + saved + pending > index.size) throw Error('Incomplete range')
        last = performance.now()
        sampled += value.length
        let offset = 0
        while (offset < value.length) {
          const length = Math.min(block.length, index.size - saved)
          const n = Math.min(length - pending, value.length - offset)
          block.set(value.subarray(offset, offset + n), pending)
          offset += n
          pending += n
          if (pending === length) {
            const data = block.subarray(0, length)
            await verify(data, index.hashes[saved / index.block])
            stop.throwIfAborted()
            diskError = true
            await writer.write(data)
            diskError = false
            saved += length
            pending = 0
            progress(saved, false)
          }
        }
      }
      stop.throwIfAborted()
      return
    } catch (e) {
      stop.throwIfAborted()
      if (diskError || attempt === routes.length - 1) throw e
    } finally {
      clearInterval(timer)
      stop.removeEventListener('abort', cancel)
      cancel()
      if (reader) await reader.cancel().catch(() => {})
    }
  }
}

function init() {
  const button = document.getElementById('multi')
  if (!button || !window.isSecureContext || !window.showSaveFilePicker || !crypto.subtle ||
      !AbortSignal.timeout || !AbortSignal.prototype.throwIfAborted || window.top !== window) return
  const note = document.getElementById('transferInfo')
  const bar = document.getElementById('transferProgress')
  const entry = document.getElementById('moreFiles')
  const active = entry.firstChild
  const original = active.textContent
  let running
  document.getElementById('alternate').hidden = false
  const preventClose = event => { event.preventDefault(); event.returnValue = true }
  button.addEventListener('click', async () => {
    if (running) { running.abort(); return }
    let writer
    button.disabled = true
    try {
      const handle = await window.showSaveFilePicker({
        suggestedName:file, types:[{description:'ZIP 压缩包', accept:{'application/zip':['.zip']}}],
        excludeAcceptAllOption:true
      })
      if (!handle.name.toLowerCase().endsWith('.zip')) throw Error('Not a ZIP filename')
      running = new AbortController()
      window.addEventListener('beforeunload', preventClose)
      button.textContent = '取消下载'
      button.disabled = false
      note.textContent = '正在读取校验信息…'
      const r2Ready=availableR2(running.signal)
      const res = await fetch('/offline-' + version + '.json', {
        redirect:'error',signal:AbortSignal.timeout(8000)
      })
      if (!res.ok) throw Error('Index unavailable')
      const index = checkIndex(await res.json())
      running.signal.throwIfAborted()
      note.textContent = '正在比较下载速度…'
      const order=await routeOrder(index,running.signal,await r2Ready)
      running.signal.throwIfAborted()
      writer = await handle.createWritable()
      bar.hidden = false
      bar.max = index.size
      await transfer(index, writer, running.signal, (bytes, switching) => {
        const percent = Math.floor(bytes / index.size * 100) + '%'
        bar.value = bytes
        active.textContent = '离线包 ' + percent
        note.textContent = switching ? '正在切换线路，已保留 ' + percent
          : '已校验 ' + percent + '，请保留本页'
      },fetch,Math.random,order)
      running.signal.throwIfAborted()
      button.disabled = true
      note.textContent = '正在保存…'
      await writer.close()
      writer = null
      note.textContent = '已校验并保存，请全部解压后打开。'
    } catch (e) {
      if (writer) await writer.abort().catch(() => {})
      note.textContent = e.name === 'AbortError' ? '已取消多线路下载。'
        : '未能保存。请重试或用上面的直接下载。'
    } finally {
      window.removeEventListener('beforeunload', preventClose)
      active.textContent = original
      button.textContent = '试试多线路下载'
      bar.hidden = true
      button.disabled = false
      running = null
    }
  })
}
if (typeof document !== 'undefined') init()
