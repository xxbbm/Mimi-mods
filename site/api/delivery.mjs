// Download hand-off only. The installer checks each volume against its embedded manifest.
// Enable "backrooms" for four volumes and the ZIP, or "1" for all verified objects.
const volume = /^(?:backrooms-0[1-4]|l4d2-(?:0[1-9]|1[0-9]|2[0-8]))\.bin$/
const archives = new Map(['4.11.2.3','4.11.2.4','4.11.2.5','4.11.2.6'].map(v=>['Mimi-mods-'+v+'-Backrooms-Offline.zip','v'+v+'/']))
const previous = new Map(['4.11.2.1','4.11.2.2'].map(v=>['Mimi-mods-'+v+'-Backrooms-Offline.zip','v'+v+'/']))
const cdn = 'https://dl.pwpxx.top/releases/download/'
const github = 'https://github.com/xxbbm/Mimi-mods/releases/download/'
const headers = {'Cache-Control':'no-store','X-Content-Type-Options':'nosniff','Referrer-Policy':'no-referrer'}

export function delivery(request, enabled) {
  if (!['GET','HEAD'].includes(request.method))
    return new Response(null,{status:405,headers:{...headers,Allow:'GET, HEAD'}})
  const query = new URL(request.url).searchParams
  const file = query.get('file')
  if (query.getAll('file').length!==1 || !file || !/^[A-Za-z0-9._-]+$/.test(file)
      || !(archives.has(file) || previous.has(file) || volume.test(file)))
    return new Response(null,{status:404,headers})
  if (previous.has(file))
    return new Response(null,{status:307,headers:{...headers,Location:github+previous.get(file)+file}})
  const pack = !archives.has(file)
  const useCDN = enabled===true || enabled==='1' ||
    (enabled==='backrooms' && (!pack || file.startsWith('backrooms-')))
  if (!pack && query.get('mode')==='routes')
    return Response.json({r2:useCDN},{headers})
  // Avoid probing GitHub twice. A disabled route is left out of the installer's shortlist.
  if (pack && !useCDN) return new Response(null,{status:204,headers})
  const target = (useCDN ? cdn : github) + (pack ? 'v4.11/' : archives.get(file)) + file
  return new Response(null,{status:307,headers:{...headers,Location:target}})
}

export default {fetch(request) { return delivery(request,process.env.MIMI_CDN_READY) }}
