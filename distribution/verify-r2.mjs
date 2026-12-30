// Run after prepare-r2.mjs and before enabling the Vercel delivery fork.
// Only the published download host is contacted. No credentials or bucket writes.
import assert from 'node:assert/strict'
import {createHash} from 'node:crypto'
import {readFile} from 'node:fs/promises'
import {join,resolve} from 'node:path'
import {pathToFileURL} from 'node:url'
import {delivery} from '../site/api/delivery.mjs'

const site='https://mimi.pwpxx.top'
const secondary='https://mimi-mods.vercel.app'
const cdn='https://dl.pwpxx.top'

export async function verifyFile(path,file,request=fetch) {
  const url=cdn+path
  const name=path.split('/').pop()
  assert.match(name,/^[A-Za-z0-9._-]+$/)
  const tag=name==='Mimi-mods.exe'?'&tag='+path.split('/').at(-2):''
  const route=delivery(new Request(site+'/api/delivery?file='+name+tag),'1')
  assert.equal(route.status,307)
  assert.equal(route.headers.get('location'),url)
  assert.ok(Number.isSafeInteger(file.size) && file.size>=65536)
  assert.match(file.sha,/^[0-9a-f]{64}$/)
  assert.ok(file.chunks.length>=1 && file.chunks.length<=3)
  if(name.endsWith('.bin'))assert.equal(file.chunks.length,1)
  assert.ok(file.chunks.every(([,size])=>Number.isSafeInteger(size) && size>0))
  assert.equal(file.chunks.reduce((n,[,size])=>n+size,0),file.size)
  const checks=[[0,65535],[file.size-65536,file.size-1]]
  let cut=0
  for (const [,size] of file.chunks.slice(0,-1)) {
    cut+=size
    checks.push([Math.max(0,cut-4),Math.min(file.size-1,cut+3)])
  }
  const options={redirect:'error',credentials:'omit',referrerPolicy:'no-referrer'}
  const full=await request(url,{...options,signal:AbortSignal.timeout(600000)})
  const hash=createHash('sha256'), samples=checks.map(()=>createHash('sha256'))
  let bytes=0
  try {
    assert.equal(full.status,200)
    assert.equal(full.headers.get('Content-Length'),String(file.size))
    assert.equal(full.headers.get('Accept-Ranges'),'bytes')
    for await(const block of full.body) {
      hash.update(block)
      for(const [i,[start,end]] of checks.entries()) {
        const left=Math.max(0,start-bytes), right=Math.min(block.length,end+1-bytes)
        if(right>left) samples[i].update(block.subarray(left,right))
      }
      bytes+=block.length
      assert.ok(bytes<=file.size)
    }
    assert.equal(bytes,file.size)
    assert.equal(hash.digest('hex'),file.sha)
  } finally { await full.body?.cancel().catch(()=>{}) }
  for(const [i,[start,end]] of checks.entries()) {
    const Origin=i===1?secondary:site
    // The installer probes a closed interval and resumes with an open-ended one.
    const Range='bytes='+start+'-'+(i===1?'':end)
    const resp=await request(url,{...options,headers:{Origin,Range},signal:AbortSignal.timeout(25000)})
    try {
      assert.equal(resp.status,206)
      assert.equal(resp.headers.get('Access-Control-Allow-Origin'),Origin)
      assert.match(resp.headers.get('Access-Control-Expose-Headers')||'',/Content-Range/i)
      assert.equal(resp.headers.get('Content-Range'),'bytes '+start+'-'+end+'/'+file.size)
      assert.equal(resp.headers.get('Content-Length'),String(end-start+1))
      const sample=new Uint8Array(await resp.arrayBuffer())
      assert.equal(sample.length,end-start+1)
      assert.equal(createHash('sha256').update(sample).digest('hex'),samples[i].digest('hex'))
    } finally { await resp.body?.cancel().catch(()=>{}) }
  }
  return bytes
}

if (process.argv[1] && import.meta.url===pathToFileURL(resolve(process.argv[1])).href) {
  const [, , dir,mode]=process.argv
  assert.ok(dir && (!mode || mode==='--backrooms'),'Expected staging directory [--backrooms]')
  const entries=Object.entries(JSON.parse(await readFile(join(dir,'catalog.json'),'utf8')))
  assert.equal(entries.length,35)
  const chosen=entries.filter(([path])=>!mode || !path.includes('/l4d2-'))
  assert.equal(chosen.length,mode?7:35)
  let total=0
  for(const [path,file] of chosen) {
    const n=await verifyFile(path,file)
    total+=n
    console.log('OK',path,n)
  }
  console.log('Verified',chosen.length,'files,',total,'bytes. Configuration unchanged.')
}
