import {test} from 'node:test'
import {verifyFile} from '../distribution/verify-r2.mjs'
import {createHash} from 'node:crypto'
import assert from 'node:assert/strict'
import {serve} from '../distribution/download-worker.mjs'

const zip='/releases/download/v4.11.2.10/Mimi-mods-4.11.2.10-Backrooms-Offline.zip'
const vol='/releases/download/v4.11/backrooms-01.bin'
const assets={[zip]:{size:12,sha:'hash',chunks:[['a',5],['b',7]]},
  [vol]:{size:5,sha:'hash',chunks:[['a',5]]}}
const bytes={a:Buffer.from('01234'),b:Buffer.from('56789ab')}
globalThis.FixedLengthStream=class extends TransformStream {
  constructor(len){
    let sent=0
    super({transform(chunk,ctl){sent+=chunk.length;ctl.enqueue(chunk)},flush(){assert.equal(sent,len)}})
  }
}
function make(){
  let reads=0
  const storage={
    async head(key){reads++;return {size:bytes[key].length}},
    async get(key,{range}){
      reads++
      const buf=bytes[key].subarray(range.offset,range.offset+range.length)
      return {size:bytes[key].length,range,body:new Response(buf).body}
    }
  }
  return {storage, count:()=>reads,load(path,range,method='GET',origin='https://mimi.pwpxx.top'){
    const h=new Headers()
    if(range!=null)h.set('Range',range)
    if(origin)h.set('Origin',origin)
    return serve(new Request('https://dl.pwpxx.top'+path,{method,headers:h}),{PACKS:storage},{waitUntil(){}},assets)
  }}
}
test('read-only, path restricted, CORS allowed only for the two official sites',async()=>{
  const d=make()
  for (const bad of ['/',zip+'.001',vol+'?to=bad',vol+'/x','/releases/download/v4.11/other.bin','/constructor'])
    assert.equal((await d.load(bad)).status,404)
  assert.equal((await d.load(vol,null,'POST')).status,405)
  assert.equal((await d.load(vol,null,'GET','https://other.invalid')).status,403)
  const preflight=await d.load(vol,null,'OPTIONS','https://mimi-mods.vercel.app')
  assert.equal(preflight.status,204)
  assert.equal(preflight.headers.get('Access-Control-Allow-Origin'),'https://mimi-mods.vercel.app')
  assert.equal(d.count(),0)
})
test('serve native, resume, suffix, cross-part and full body responses with at most two reads',async()=>{
  for(const [path,range,expect,reads] of [
    [vol,null,'01234',1],[vol,'bytes=0-2','012',1],[zip,null,'0123456789ab',2],
    [zip,'bytes=2-6','23456',2],[zip,'bytes=4-5','45',2],[zip,'bytes=5-','56789ab',1],
    [zip,'bytes=-3','9ab',1],[zip,'bytes=7-200','789ab',1],[zip,'bytes=0-11','0123456789ab',2]
  ]){
    const d=make(),r=await d.load(path,range)
    assert.equal(r.status,range?206:200)
    assert.equal(Number(r.headers.get('Content-Length')),expect.length)
    assert.equal(r.headers.get('Accept-Ranges'),'bytes')
    assert.equal(r.headers.get('Access-Control-Allow-Origin'),'https://mimi.pwpxx.top')
    assert.match(r.headers.get('Access-Control-Expose-Headers'),/Content-Range/)
    if(range){
      const i='0123456789ab'.indexOf(expect)
      assert.equal(r.headers.get('Content-Range'),'bytes '+i+'-'+(i+expect.length-1)+'/'+assets[path].size)
    }
    assert.equal(await r.text(),expect)
    assert.equal(d.count(),reads)
  }
  const d=make(),head=await d.load(zip,null,'HEAD',null)
  assert.equal(head.status,200)
  assert.equal(head.body,null)
  assert.equal(d.count(),2)
})
test('invalid ranges cost no bucket reads and missing data safely fails over',async()=>{
  const d=make()
  for(const range of ['bytes=','bytes=-0','bytes=12-','bytes=9-1','bytes=0-1,2-3','words=1-3']){
    const r=await d.load(zip,range)
    assert.equal(r.status,416)
    assert.equal(r.headers.get('Content-Range'),'bytes */12')
  }
  assert.equal(d.count(),0)
  d.storage.get=async()=>null
  const missing=await d.load(vol)
  assert.equal(missing.status,503)
  assert.equal(missing.headers.get('Cache-Control'),'no-store')
  d.storage.get=async()=>({size:1,body:new Response('a').body})
  assert.equal((await d.load(vol)).status,503)
})

test('offline verifier checks release bytes and detects range corruption, independent of ETag',async()=>{
  const data=Buffer.alloc(131088)
  for(let i=0;i<data.length;i++)data[i]=(i*13+61)%251
  const size=data.length, cut=65540
  const file={size,chunks:[['a',cut],['b',size-cut]],sha:createHash('sha256').update(data).digest('hex')}
  let bad=false,reads=0
  const request=async(url,opts)=>{
    assert.equal(url,'https://dl.pwpxx.top'+zip)
    assert.equal(opts.redirect,'error')
    const bucket={async get(k,{range}){
      reads++
      const part=k==='a'?data.subarray(0,cut):data.subarray(cut)
      const buf=part.slice(range.offset,range.offset+range.length)
      const copy=Buffer.from(buf)
      if(bad && opts.headers?.Range==='bytes=65536-65543')copy[0]^=1
      return {size:part.length,body:new Response(copy).body,range}
    }}
    return serve(new Request(url,opts),{PACKS:bucket},{waitUntil(){}},{[zip]:file})
  }
  assert.equal(await verifyFile(zip,file,request),size)
  assert.equal(reads,6)
  bad=true
  await assert.rejects(()=>verifyFile(zip,file,request),{code:'ERR_ASSERTION'})
  await assert.rejects(()=>verifyFile('/'+zip,file,request),{code:'ERR_ASSERTION'})
  assert.equal(reads,12)
})

test('three-part archive resumes on every seam and checks the full stream and the tagged EXE',async()=>{
  const parts=[Buffer.alloc(77000,17),Buffer.alloc(82000,35),Buffer.alloc(80500,75)]
  for(const path of [zip,'/releases/download/v4.11.2.10/Mimi-mods.exe']){
    const data=Buffer.concat(parts)
    const file={size:data.length,chunks:parts.map((p,i)=>[i,p.length]),sha:createHash('sha256').update(data).digest('hex')}
    const table={[path]:file}
    let reads=0
    const storage={
      async get(k,{range}){
        reads++
        const part=parts[k]
        const buf=part.subarray(range.offset,range.offset+range.length)
        return {size:part.length,body:new Response(buf).body,range}
      }
    }
    const request=(url,opts)=>serve(new Request(url,opts),{PACKS:storage},{waitUntil(){}},table)
    assert.equal(await verifyFile(path,file,request),data.length)
    assert.equal(reads,9)
    const whole=await request('https://dl.pwpxx.top'+path,{headers:{Range:'bytes=76998-159001'}})
    assert.equal(whole.status,206)
    assert.deepEqual(Buffer.from(await whole.arrayBuffer()),data.subarray(76998,159002))
    assert.equal(reads,12)
    file.chunks.push([4,20])
    assert.equal((await request('https://dl.pwpxx.top'+path)).status,503)
    assert.equal(reads,12)
  }
})
