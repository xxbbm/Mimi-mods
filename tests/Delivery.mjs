import {test} from 'node:test'
import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {delivery} from '../site/api/delivery.mjs'

const url='https://mimi.pwpxx.top/api/delivery?file='
const volumes=readFileSync(new URL('../installer/pack-manifest.txt',import.meta.url),'utf8')
  .trim().split(/\r?\n/).map(line=>line.split(' ')[1])
test('all pinned volumes are opt-in 307 responses, without any content relay',()=>{
  assert.equal(volumes.length,32)
  for(const file of volumes) for(const method of ['GET','HEAD']) {
    const req=new Request(url+file,{method,headers:{Range:'bytes=2467-'}})
    const disabled=delivery(req,false)
    assert.equal(disabled.status,204)
    assert.equal(disabled.headers.get('Location'),null)
    const response=delivery(req,true)
    assert.equal(response.status,307)
    assert.equal(response.headers.get('location'),'https://dl.pwpxx.top/releases/download/v4.11/'+file)
    assert.equal(response.body,null)
    assert.equal(response.headers.get('cache-control'),'no-store')
  }
})
test('offline ZIP uses GitHub until the matching object is ready',()=>{
  const file='Mimi-mods-4.11.2.10-Backrooms-Offline.zip'
  const req=new Request(url+file)
  for(const enabled of [false,true]) {
    const r=delivery(req,enabled)
    assert.equal(r.status,307)
    assert.equal(r.headers.get('Location'),(enabled?'https://dl.pwpxx.top':'https://github.com/xxbbm/Mimi-mods')+'/releases/download/v4.11.2.10/'+file)
  }
})
test('website learns only whether its fixed private-bucket download path is enabled',async()=>{
  const file='Mimi-mods-4.11.2.10-Backrooms-Offline.zip'
  for (const mode of ['backrooms','1','0',undefined,'false']){
    const response=delivery(new Request(url+file+'&mode=routes'),mode)
    assert.equal(response.status,200)
    assert.deepEqual(await response.json(),{r2:['backrooms','1'].includes(mode)})
    assert.equal(response.headers.get('cache-control'),'no-store')
  }
})
test('only the release artifact allowlist can be requested',()=>{
  for(const v of ['','https://example.org','..%2Fbackrooms-01.bin','l4d2-01.bin%0a','l4d2-29.bin','backrooms-05.bin','l4d2-00.bin','l4d2-10.bin&file=l4d2-02.bin','Mimi-mods.exe']) {
    const r=delivery(new Request(url+v),true)
    assert.equal(r.status,404)
    assert.equal(r.headers.get('location'),null)
  }
  assert.equal(delivery(new Request(url+volumes[0],{method:'POST'}),true).status,405)
})
test('the limited CDN setting keeps all 28 optional volumes off the paid host',()=>{
  for(const file of volumes) {
    const req=new Request(url+file)
    const partial=delivery(req,'backrooms')
    assert.equal(partial.status,file.startsWith('backrooms-') ? 307 : 204)
    assert.equal(delivery(req,'1').status,307)
    assert.equal(delivery(req,'false').status,204)
    assert.equal(delivery(req,undefined).status,204)
  }
  for (const v of ['4.11.2.1','4.11.2.2']) for (const mode of [undefined,'backrooms','1']) {
    const prior='Mimi-mods-'+v+'-Backrooms-Offline.zip'
    assert.equal(delivery(new Request(url+prior),mode).headers.get('location'),
      'https://github.com/xxbbm/Mimi-mods/releases/download/v'+v+'/'+prior)
  }
  for (const version of ['4.11.2.3','4.11.2.4','4.11.2.5','4.11.2.6','4.11.2.7','4.11.2.8','4.11.2.9']) {
    const old='Mimi-mods-'+version+'-Backrooms-Offline.zip'
    for (const mode of ['1','backrooms',undefined]) {
      const expected=mode?'https://dl.pwpxx.top':'https://github.com/xxbbm/Mimi-mods'
      assert.equal(delivery(new Request(url+old),mode).headers.get('location'),
        expected+'/releases/download/v'+version+'/'+old)
    }
  }
  const current='Mimi-mods-4.11.2.10-Backrooms-Offline.zip'
  assert.equal(delivery(new Request(url+current),'backrooms').headers.get('location'),
    'https://dl.pwpxx.top/releases/download/v4.11.2.10/'+current)
})

test('same-named launchers stay pinned to their own release along with the matching patches',()=>{
  const {rewrites}=JSON.parse(readFileSync(new URL('../site/vercel.json',import.meta.url),'utf8'))
  for(const v of ['4.11.2.7','4.11.2.8','4.11.2.9','4.11.2.10']){
    for(const name of ['Mimi-mods.exe','Mimi-mods-'+v+'-Backrooms-Patch.zip']){
      const path=(name.endsWith('.exe')?'/v'+v+'/':'/')+name
      const route=rewrites.find(item=>item.source===path)
      assert.ok(route,path)
      const req=new Request(new URL(route.destination,url))
      for(const enabled of [false,true]){
        const host=enabled?'https://dl.pwpxx.top':'https://github.com/xxbbm/Mimi-mods'
        assert.equal(delivery(req,enabled).headers.get('location'),host+'/releases/download/v'+v+'/'+name)
      }
    }
  }
})

test('only an explicitly supported launcher and exact patch can use large-file routes',()=>{
  const tag='v4.11.2.10'
  const exe='Mimi-mods.exe'
  const patch='Mimi-mods-4.11.2.10-Backrooms-Patch.zip'
  for (const mode of ['1','backrooms',false]) for(const method of ['GET','HEAD']) {
    const host=mode?'https://dl.pwpxx.top':'https://github.com/xxbbm/Mimi-mods'
    for(const file of [exe,patch]){
      const q=file===exe?'&tag='+tag:''
      const res=delivery(new Request(url+file+q,{method}),mode)
      assert.equal(res.status,307)
      assert.equal(res.headers.get('location'),host+'/releases/download/'+tag+'/'+file)
    }
  }
  for (const q of ['&tag=v4.11.2.6','&tag='+tag+'&tag='+tag,'&tag=../'+tag,'&tag='+tag+'&file='+patch])
    assert.equal(delivery(new Request(url+exe+q),'1').status,404)
})
