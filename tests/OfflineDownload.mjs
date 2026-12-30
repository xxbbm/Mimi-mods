import {test} from 'node:test'
import assert from 'node:assert/strict'
import {createHash} from 'node:crypto'
import {readFileSync} from 'node:fs'
import {transfer, file, version, checkIndex, routeOrder} from '../site/offline.mjs'
import {delivery} from '../site/api/delivery.mjs'
import {setTimeout as delay} from 'node:timers/promises'

const hash = data => createHash('sha256').update(data).digest('hex')
const bytes = Buffer.from('1234567890abcdefg')
const chunk = 5
const index = {file, size:bytes.length, block:chunk, hashes:[0,5,10,15].map(i=>hash(bytes.subarray(i,i+chunk)))}
function reply(body,offset=0) {
  return new Response(body,{status:206,headers:{'Content-Range':'bytes '+offset+'-16/17'}})
}
const web = readFileSync(new URL('../site/index.html',import.meta.url),'utf8')
const config = JSON.parse(readFileSync(new URL('../site/vercel.json',import.meta.url)))
test('same-origin versioned checksum index and mirror CSP',()=>{
  const good = {file, size:340900000, block:4194304, hashes:Array(82).fill(hash(bytes))}
  assert.equal(checkIndex(good),good)
  const large = {...good,size:648350000}
  large.hashes = Array(Math.ceil(large.size/large.block)).fill(hash(bytes))
  assert.equal(checkIndex(large),large)
  assert.throws(()=>checkIndex({...large,hashes:good.hashes}))
  assert.throws(()=>checkIndex({...large,size:1024**3+1,hashes:Array(257).fill(hash(bytes))}))
  for (const change of [{file:'custom.zip'},{size:-1},{block:0},{hashes:[]},{hashes:Array(82).fill('invalid')}])
    assert.throws(()=>checkIndex({...good,...change}))
  assert.ok(web.includes(file) && web.includes('src="/offline.mjs"') && web.includes(version))
  const policy = config.headers.at(-1).headers.find(v=>v.key==='Content-Security-Policy').value
  assert.ok(policy.includes("connect-src 'self' https://gh-proxy.com https://gh-proxy.org https://fastgit.cc https://gh.monlor.com https://ghm.078465.xyz https://dl.pwpxx.top;"))
})
test('the public links hand off only this release to R2 or GitHub, including ranged GET and HEAD',async()=>{
  const origin='https://mimi.pwpxx.top'
  const tag='v'+version
  const patch='Mimi-mods-'+version+'-Backrooms-Patch.zip'
  const links=[
    ['/api/delivery?file='+file,file],
    ['/'+tag+'/Mimi-mods.exe','Mimi-mods.exe'],
    ['/'+patch,patch]
  ]
  for(const [link,name] of links){
    assert.ok(web.includes('href="'+link+'"'),link)
    const path=name===file ? link : config.rewrites.find(rule=>rule.source===link)?.destination
    assert.ok(path?.startsWith('/api/delivery?file='),link)
    for(const enabled of ['1','backrooms','0',undefined]){
      const r2=enabled==='1'||enabled==='backrooms'
      const target=r2?'https://dl.pwpxx.top':'https://github.com/xxbbm/Mimi-mods'
      for(const method of ['GET','HEAD']){
        const response=delivery(new Request(origin+path,{method,headers:{Range:'bytes=4096-'}}),enabled)
        assert.equal(response.status,307)
        assert.equal(response.body,null)
        assert.equal(response.headers.get('cache-control'),'no-store')
        assert.equal(response.headers.get('location'),target+'/releases/download/'+tag+'/'+name)
      }
      if(name===file)
        assert.deepEqual(await delivery(new Request(origin+path+'&mode=routes'),enabled).json(),{r2})
    }
  }
  for(const query of ['','&tag=v4.11','&tag='+tag+'&tag='+tag,'&tag='+tag+'&file='+patch])
    assert.equal(delivery(new Request(origin+'/api/delivery?file=Mimi-mods.exe'+query),'1').status,404)
  assert.ok(web.includes('href="/Mimi-mods-Setup.exe"'))
  assert.ok(web.includes('href="/Mimi-mods-'+version+'-Report-Only.zip"'))
})
test('a corrupt block and a stalled mirror cannot replace the verified prefix',async()=>{
  const written=[], attempts=[], urls=[]
  const request=async(url,options)=>{
    assert.equal(options.credentials,'omit')
    assert.equal(options.redirect,'error')
    assert.equal(options.referrerPolicy,'no-referrer')
    assert.ok(url.endsWith('/https://github.com/xxbbm/Mimi-mods/releases/download/v'+version+'/'+file))
    urls.push(url)
    attempts.push(options.headers.Range)
    if (attempts.length===1) return reply(Buffer.from('12345xxxxx'))
    if (attempts.length===2) return reply(bytes.subarray(5,12),5)
    return reply(bytes.subarray(10),10)
  }
  await transfer(index,{write:block=>written.push(Buffer.from(block))},
    new AbortController().signal,()=>{},request,()=>0)
  assert.deepEqual(attempts,['bytes=0-16','bytes=5-16','bytes=10-16'])
  assert.equal(new Set(urls).size,3)
  assert.deepEqual(Buffer.concat(written),bytes)
})
test('new mirrors serve a verified continuation when all three old routes fail',async()=>{
  const origins=[], written=[]
  const request=async(url,options)=>{
    origins.push(new URL(url).hostname)
    if (origins.length<=3) throw new TypeError('offline')
    if (origins.length===4) return reply(bytes.subarray(0,8))
    assert.equal(options.headers.Range,'bytes=5-16')
    return reply(bytes.subarray(5),5)
  }
  await transfer(index,{write:b=>written.push(Buffer.from(b))},new AbortController().signal,()=>{},request,()=>0)
  assert.deepEqual(origins,['gh-proxy.org','gh-proxy.com','fastgit.cc','gh.monlor.com','ghm.078465.xyz'])
  assert.deepEqual(Buffer.concat(written),bytes)
})
test('HTTP 429, bad range, unexpected 200 and a write failure never produce success',async()=>{
  let attempts=0,writes=0
  const request=async()=>[new Response(null,{status:429}),reply(bytes,2),new Response(bytes),
    new Response(null,{status:503}),reply(Buffer.from('wrong'))][attempts++]
  await assert.rejects(transfer(index,{write:()=>writes++},new AbortController().signal,()=>{},request))
  assert.equal(attempts,5)
  assert.equal(writes,0)
  attempts=0
  await assert.rejects(transfer(index,{write:()=>{throw Error('Disk unavailable')}},
    new AbortController().signal,()=>{},async()=>{attempts++;return reply(bytes)}),/Disk unavailable/)
  assert.equal(attempts,1)
})
test('cancel during a download does not contact another host',async()=>{
  let n=0
  const stop=new AbortController()
  const request=async()=>{n++;return reply(bytes)}
  await assert.rejects(transfer(index,{write:()=>stop.abort()},stop.signal,()=>{},request),{name:'AbortError'})
  assert.equal(n,1)
})
test('clean transfer checks fragments across multiple network reads',async()=>{
  const written=[]
  const request=async()=>reply(new ReadableStream({start(c){
    for(const b of bytes)c.enqueue(Uint8Array.of(b))
    c.close()
  }}))
  await transfer(index,{write:data=>written.push(Buffer.from(data))},new AbortController().signal,()=>{},request)
  assert.deepEqual(Buffer.concat(written),bytes)
})
const dl='https://dl.pwpxx.top/releases/download/v'+version+'/'+file
function race(mode) {
  let active=0,peak=0
  const calls=[]
  const request=async (url,opts)=>{
    peak=Math.max(++active,peak)
    calls.push(url)
    try {
      if(url===dl && mode==='down')return new Response(null,{status:503})
      if(url===dl && mode==='wrong')return new Response('bad',{status:200})
      await delay((url===dl)===(mode==='fast') ? 1 : 45,null,{signal:opts.signal})
      return new Response(new Uint8Array(65536),{status:206,headers:{'Content-Range':'bytes 0-65535/340924486'}})
    }finally{active--}
  }
  return {run:async(signal)=>routeOrder({size:340924486},signal,mode!=='off',request,()=>0),peak:()=>peak,calls}
}
test('R2 takes part only when enabled, quick and slow paths win on merit',async()=>{
  for(const mode of ['off','fast','slow','down','wrong']){
    const mock=race(mode),order=await mock.run(new AbortController().signal)
    assert.equal(mock.peak(),4)
    assert.equal(mock.calls.includes(dl),mode!=='off')
    assert.equal(order[0]===dl,mode==='fast')
    assert.equal(order.includes(dl),['fast','slow'].includes(mode))
    assert.equal(new Set(order.filter(u=>u!==dl)).size,5)
  }
})
test('R2 dropout resumes on a mirror at the last good block, and cancellation stops a race',async()=>{
  const mock=race('fast'), order=await mock.run(new AbortController().signal)
  const saved=[],attempts=[]
  const request=async (url,opts)=>{
    attempts.push([url,opts.headers.Range])
    if(url===dl) return reply(bytes.subarray(0,8))
    return reply(bytes.subarray(5),5)
  }
  await transfer(index,{write:v=>saved.push(Buffer.from(v))},new AbortController().signal,()=>{},request,()=>0,order)
  assert.deepEqual(attempts,[[dl,'bytes=0-16'],[order[1],'bytes=5-16']])
  assert.deepEqual(Buffer.concat(saved),bytes)
  const c=new AbortController(),probe=race('slow'),pending=probe.run(c.signal)
  c.abort()
  await assert.rejects(pending,{name:'AbortError'})
  assert.ok(probe.calls.length<=4)
  await assert.rejects(transfer(index,null,c.signal,()=>{},request,()=>0,['https://example.net']),/Invalid route/)
})
