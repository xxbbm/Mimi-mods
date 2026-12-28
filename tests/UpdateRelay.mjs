// Run with node --test tests/UpdateRelay.mjs. No network requests.
import {test} from 'node:test'
import assert from 'node:assert/strict'
import relay from '../site/api/latest.mjs'

const url='https://api.github.com/repos/xxbbm/Mimi-mods/releases/latest'
const releases='https://github.com/xxbbm/Mimi-mods/releases/'
const request=new Request('https://mimi.pwpxx.top/api/latest?url=https://example.org/')
const digest='sha256:'+'a'.repeat(64)
const name='Mimi-mods-Setup.exe'
const metadata={draft:false,prerelease:false,tag_name:'v4.11.2',assets:[{name,digest,size:1024,state:'uploaded'}]}
function stub(t,fn) {
  const saved=globalThis.fetch
  globalThis.fetch=fn
  t.after(()=>{globalThis.fetch=saved})
}

test('uses one fixed GitHub origin and includes only verified release fields', async t=>{
  let called=0
  stub(t,async (u,o)=>{
    called++
    assert.equal(u,url)
    assert.equal(o.headers.Authorization,undefined)
    return Response.json({...metadata,body:'not forwarded',assets:[...metadata.assets,{name:'mod-pack.bin'}]})
  })
  const response=await relay.fetch(request)
  assert.equal(response.status,200)
  assert.deepEqual(await response.json(),metadata)
  assert.equal(called,1)
  assert.equal((await relay.fetch(new Request(request,{method:'POST'}))).status,405)
  assert.equal(called,1)
})

test('a release without an installer is never downloaded', async t=>{
  stub(t,async()=>Response.json({...metadata,assets:[]}))
  assert.deepEqual((await (await relay.fetch(request)).json()).assets,[])
})

test('shared API limit uses only GitHub Latest and its matching installer digest', async t=>{
  const calls=[]
  stub(t,async u=>{
    calls.push(u)
    if(u===url) return new Response(null,{status:403})
    if(u===releases+'latest')return Response.redirect(releases+'tag/v4.11.2',302)
    return new Response('<a href="/xxbbm/Mimi-mods/releases/download/v4.11.2/'+name+'"></a><clipboard-copy id="clipboard-button-'+digest+'" aria-label="Copy to clipboard digest for '+name+'"></clipboard-copy></li>')
  })
  const r=await relay.fetch(request)
  assert.equal(r.status,200)
  assert.equal((await r.json()).assets[0].digest,digest)
  assert.deepEqual(calls,[url,releases+'latest',releases+'expanded_assets/v4.11.2'])
})

test('rejects outside redirect destinations and untrusted assets',async t=>{
  const calls=[]
  stub(t,async u=>{
    calls.push(u)
    if(u===url)return Response.json({...metadata,prerelease:true,tag_name:'v4.11.2-beta'})
    return Response.redirect('https://example.org/tag/v4.11.2',302)
  })
  const r=await relay.fetch(request)
  assert.equal(r.status,503)
  assert.deepEqual(calls,[url,releases+'latest'])
})
