// Download hand-off only. The installer checks each volume against its embedded manifest.
// Enable "backrooms" for the launcher, patch, four volumes and ZIP, or "1" for all objects.
const volume = /^(?:backrooms-0[1-4]|l4d2-(?:0[1-9]|1[0-9]|2[0-8]))\.bin$/
const current = '4.11.2.10'
// Large releases use immutable per-version redirects. Older installers pin the
// launcher hash, so never redirect a previous tag to the current executable.
const large = ['4.11.2.7','4.11.2.8','4.11.2.9',current]
const tags = new Set(large.map(v=>'v'+v))
const patches = new Map(large.map(v=>['Mimi-mods-'+v+'-Backrooms-Patch.zip','v'+v+'/']))
const archives = new Map(['4.11.2.3','4.11.2.4','4.11.2.5','4.11.2.6',...large].map(v=>['Mimi-mods-'+v+'-Backrooms-Offline.zip','v'+v+'/']))
const previous = new Map(['4.11.2.1','4.11.2.2'].map(v=>['Mimi-mods-'+v+'-Backrooms-Offline.zip','v'+v+'/']))
const cdn = 'https://dl.pwpxx.top/releases/download/'
const github = 'https://github.com/xxbbm/Mimi-mods/releases/download/'
const headers = {'Cache-Control':'no-store','X-Content-Type-Options':'nosniff','Referrer-Policy':'no-referrer'}

export function delivery(request, enabled) {
  if (!['GET','HEAD'].includes(request.method))
    return new Response(null,{status:405,headers:{...headers,Allow:'GET, HEAD'}})
  const query = new URL(request.url).searchParams
  const file = query.get('file')
  const tag = query.get('tag')
  const launcher = file==='Mimi-mods.exe' && query.getAll('tag').length===1 && tags.has(tag)
  const patch = patches.has(file)
  const pack = volume.test(file)
  if (query.getAll('file').length!==1 || !file || !/^[A-Za-z0-9._-]+$/.test(file)
      || !(archives.has(file) || previous.has(file) || pack || launcher || patch))
    return new Response(null,{status:404,headers})
  if (previous.has(file))
    return new Response(null,{status:307,headers:{...headers,Location:github+previous.get(file)+file}})
  const useCDN = enabled===true || enabled==='1' ||
    (enabled==='backrooms' && (!pack || file.startsWith('backrooms-')))
  if (archives.has(file) && query.get('mode')==='routes')
    return Response.json({r2:useCDN},{headers})
  // Avoid probing GitHub twice. A disabled route is left out of the installer's shortlist.
  if (pack && !useCDN) return new Response(null,{status:204,headers})
  const prefix = pack ? 'v4.11/' : launcher ? tag+'/' : patch ? patches.get(file) : archives.get(file)
  const target = (useCDN ? cdn : github) + prefix + file
  return new Response(null,{status:307,headers:{...headers,Location:target}})
}

export default {fetch(request) { return delivery(request,process.env.MIMI_CDN_READY) }}
