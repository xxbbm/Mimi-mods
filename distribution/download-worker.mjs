// Cloudflare Pages advanced mode. The R2 bucket stays private. Never proxy arbitrary URLs.
// Build this file with prepare-r2.mjs. Do not deploy upload-local.json or any credentials.
const objects=/* RELEASE_FILES */ {}
const sites=new Set(['https://mimi.pwpxx.top','https://mimi-mods.vercel.app'])

function interval(raw,size) {
  if(raw===null) return [0,size-1]
  const m=/^bytes=(\d*)-(\d*)$/i.exec(raw.trim())
  if(!m || (!m[1] && !m[2])) return
  const from=m[1] ? Number(m[1]) : Math.max(0,size-Number(m[2]))
  const to=m[1] && m[2] ? Math.min(Number(m[2]),size-1) : size-1
  if(Number.isSafeInteger(from) && Number.isSafeInteger(to) && from<=to && from<size)
    return [from,to]
}

async function combine(streams,output) {
  try {
    for(const stream of streams) await stream.pipeTo(output,{preventClose:true})
    await output.close()
  } catch(e) {
    await output.abort(e).catch(()=>{})
    for(const stream of streams) if(!stream.locked) await stream.cancel().catch(()=>{})
  }
}

export async function serve(request,env,ctx,table=objects) {
  const url=new URL(request.url)
  const file=Object.hasOwn(table,url.pathname) && table[url.pathname]
  const headers={'Cache-Control':'no-store','X-Content-Type-Options':'nosniff','Vary':'Origin'}
  const origin=request.headers.get('Origin')
  if(sites.has(origin)){
    headers['Access-Control-Allow-Origin']=origin
    headers['Access-Control-Expose-Headers']='Content-Range, Content-Length, Accept-Ranges, ETag'
  }
  const empty=(status,more)=>new Response(null,{status,headers:{...headers,...more}})
  if (!file || url.search) return empty(404)
  if (origin && !sites.has(origin)) return empty(403)
  if (request.method==='OPTIONS') return empty(204,{
    'Access-Control-Allow-Methods':'GET, HEAD, OPTIONS','Access-Control-Allow-Headers':'Range',
    'Access-Control-Max-Age':'3600'
  })
  if (request.method!=='GET' && request.method!=='HEAD') return empty(405,{Allow:'GET, HEAD, OPTIONS'})
  const range=request.headers.get('Range'), span=interval(range,file.size)
  if(!span) return empty(416,{'Content-Range':'bytes */'+file.size})
  if(!env.PACKS) return empty(503,{'Retry-After':'60'})
  const [start,end]=span, length=end-start+1, head=request.method==='HEAD'
  const streams=[]
  // Keep reads bounded even for the full offline installer and malformed catalogs.
  if(!Array.isArray(file.chunks) || !file.chunks.length || file.chunks.length>3) return empty(503)
  let offset=0
  try {
    for(const [key,size] of file.chunks) {
      const first=Math.max(0,start-offset), last=Math.min(size-1,end-offset)
      offset+=size
      if (first>last) continue
      const chunkLength=last-first+1
      const obj=head ? await env.PACKS.head(key) :
        await env.PACKS.get(key,{range:{offset:first,length:chunkLength}})
      if(obj?.body) streams.push(obj.body)
      if (!obj || obj.size!==size || (!head && (!obj.body ||
        (obj.range?.length!=null && obj.range.length!==chunkLength) ||
        (obj.range?.offset!=null && obj.range.offset!==first)))) throw Error('Unexpected object')
    }
    if(offset!==file.size || (!head && !streams.length)) throw Error('Incomplete manifest')
    let body=null
    if(!head){
      if(streams.length===1)body=streams[0]
      else{
        const pipe=new FixedLengthStream(length)
        body=pipe.readable
        ctx.waitUntil(combine(streams,pipe.writable))
      }
    }
    const name=url.pathname.split('/').pop()
    return new Response(body,{status:range===null?200:206,headers:{
      ...headers,'Accept-Ranges':'bytes','Content-Length':String(length),
      'Content-Type':name.endsWith('.zip')?'application/zip':'application/octet-stream',
      'Content-Disposition':'attachment; filename="'+name+'"',
      'Cache-Control':'public, max-age=86400, immutable, no-transform',
      'ETag':'"'+file.sha+'"',
      ...(range===null?{}:{'Content-Range':'bytes '+start+'-'+end+'/'+file.size})
    }})
  } catch {
    for(const s of streams) if(!s.locked) await s.cancel().catch(()=>{})
    return empty(503,{'Retry-After':'60'})
  }
}
export default {fetch(request,env,ctx){return serve(request,env,ctx)}}
