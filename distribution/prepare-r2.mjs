// Usage: node distribution/prepare-r2.mjs <v4.11 volumes> <release files> <staging directory>
// Never upload the staging directory as a whole. Only pages/ and the named R2 objects are public.
import {createHash} from 'node:crypto'
import {createReadStream, createWriteStream} from 'node:fs'
import {lstat, readFile, writeFile, mkdir} from 'node:fs/promises'
import {join, resolve} from 'node:path'
import {pipeline} from 'node:stream/promises'
import assert from 'node:assert/strict'

const [volumes, release, out] = process.argv.slice(2).map(p=>resolve(p))
if (!volumes || !release || !out) throw Error('Expected three paths')
const version='4.11.2.10'
// Only exact, already-built files are eligible. Each version gets its own private keys.
const pinned=JSON.parse(await readFile(new URL('./release-'+version+'.json',import.meta.url),'utf8'))
const targets=['Mimi-mods.exe','Mimi-mods-'+version+'-Backrooms-Patch.zip','Mimi-mods-'+version+'-Backrooms-Offline.zip']
assert.deepEqual(Object.keys(pinned).sort(),targets.slice().sort())
const boundary=160*1024*1024 // already uploaded 4.11.2.3–6 ZIPs
const partSize=208*1024*1024 // at most three R2 reads for one response
const pieces=join(out,'split'), pages=join(out,'pages')
await mkdir(pieces,{recursive:true})
await mkdir(pages,{recursive:true})
const catalog={}, uploads=[]
async function check(path, length, digest) {
  const stat=await lstat(path)
  assert.ok(stat.isFile() && stat.size===length, path)
  const sha=createHash('sha256')
  for await(const chunk of createReadStream(path,{highWaterMark:1024*1024})) sha.update(chunk)
  const actual=sha.digest('hex')
  if (digest) assert.equal(actual,digest,path)
  return actual
}
const manifest=await readFile(new URL('../installer/pack-manifest.txt',import.meta.url),'utf8')
const files=manifest.trim().split(/\r?\n/)
assert.equal(files.length,32)
for (const row of files) {
  const [game,key,count,hex]=row.trim().split(/\s+/)
  assert.match(key,/^(backrooms-0[1-4]|l4d2-(0[1-9]|1[0-9]|2[0-8]))\.bin$/)
  assert.ok(key.startsWith(game+'-'))
  const size=Number(count),path=join(volumes,key)
  const sha=await check(path,size,hex.toLowerCase())
  catalog['/releases/download/v4.11/'+key]={size,sha,chunks:[[key,size]]}
  uploads.push({key,size,sha,path})
}
assert.equal(Object.keys(catalog).length,32)
let totalBytes=3102277884
for (const name of targets) {
  const {size:length,sha:digest}=pinned[name]
  assert.ok(Number.isSafeInteger(length) && length>0 && length<=3*partSize)
  assert.match(digest,/^[0-9a-f]{64}$/)
  const source=join(release,name)
  await check(source,length,digest)
  const prefix=name==='Mimi-mods.exe'?'Mimi-mods-'+version+'.exe':name
  const chunks=[], combined=createHash('sha256')
  for(let start=0;start<length;start+=partSize) {
    const end=Math.min(start+partSize,length)-1
    const key=prefix+'.'+String(chunks.length+1).padStart(3,'0')
    const path=join(pieces,key),size=end-start+1
    try{await pipeline(createReadStream(source,{start,end}),createWriteStream(path,{flags:'wx'}))}
    catch(err){if(err.code!=='EEXIST')throw err}
    const sha=await check(path,size)
    for await(const buf of createReadStream(path,{highWaterMark:1024*1024}))combined.update(buf)
    chunks.push([key,size])
    uploads.push({key,size,sha,path})
  }
  assert.equal(combined.digest('hex'),digest,'Bad staging file for '+name)
  catalog['/releases/download/v'+version+'/'+name]={size:length,sha:digest,chunks}
  totalBytes+=length
}
const total=uploads.reduce((sum,u)=>sum+u.size,0)
assert.equal(total,totalBytes)
assert.equal(new Set(uploads.map(u=>u.key)).size,uploads.length)
await writeFile(join(out,'upload-local.json'),JSON.stringify(uploads,null,2))
await writeFile(join(out,'catalog.json'),JSON.stringify(catalog,null,2))
console.log('Validated',uploads.length,'private objects,',Object.keys(catalog).length,'download paths,',total,'bytes')
if (!process.argv.includes('--objects-only')) {
  const handler=await readFile(new URL('./download-worker.mjs',import.meta.url),'utf8')
  const marker='/* RELEASE_FILES */ {}'
  assert.ok(handler.includes(marker))
  // Keep previous URLs and in-flight range requests valid. Reuse existing objects.
  const served={...catalog}
  for (const [v,size,sha] of [
    ['4.11.2.3',340924486,'d903767ae9029736a26bad240dadbd263528744b10dab8dcd1fe5fb04fac96aa'],
    ['4.11.2.4',340969818,'680c833ff4e9300197210bfc1513f9c6065833d1e95a03dda8719f102a34d06d'],
    ['4.11.2.5',340970555,'9ca7d30aee3fd55f2b74b163a7c737e4a2fb662cb261ed6037ca2f19e4502ac3'],
    ['4.11.2.6',340970822,'ba5ebbcaae65e9bbd6c0ce982bc5aa8c2a37fe92a9aa862bf4e1336be323376d']
  ]) {
    const prior='Mimi-mods-'+v+'-Backrooms-Offline.zip'
    served['/releases/download/v'+v+'/'+prior]={
      size,sha,chunks:[[prior+'.001',boundary],[prior+'.002',size-boundary]]
    }
  }
  // Keep published launcher, patch and offline chunks pinned to their original bytes.
  // Add their URLs to the worker only. Never put prior objects in the upload list.
  const oldPart=208*1024*1024
  for (const v of ['4.11.2.7','4.11.2.8','4.11.2.9']) {
    const prior=JSON.parse(await readFile(new URL('./release-'+v+'.json',import.meta.url),'utf8'))
    for(const [name,{size,sha}] of Object.entries(prior)){
      const prefix=name==='Mimi-mods.exe'?'Mimi-mods-'+v+'.exe':name
      const chunks=Array.from({length:Math.ceil(size/oldPart)},(_,i)=>
        [prefix+'.'+String(i+1).padStart(3,'0'),Math.min(oldPart,size-i*oldPart)])
      served['/releases/download/v'+v+'/'+name]={size,sha,chunks}
    }
  }
  await writeFile(join(pages,'_worker.js'),handler.replace(marker,JSON.stringify(served)))
  await writeFile(join(pages,'404.html'),'<!doctype html><title>Not found</title>')
  console.log('Ready for Cloudflare Pages direct upload')
}
