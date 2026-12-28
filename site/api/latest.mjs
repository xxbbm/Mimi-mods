// Fixed, read-only metadata relay. No caller-provided URLs, headers, tokens, or binaries.
const repo = 'xxbbm/Mimi-mods'
const name = 'Mimi-mods-Setup.exe'
const stable = /^v?\d{1,5}\.\d{1,5}(?:\.\d{1,5}){0,2}$/
const sha = /^sha256:[a-f0-9]{64}$/i
const github = 'https://github.com/' + repo + '/releases/'
const headers = {'User-Agent': 'Mimi-mods-release-check', 'Accept': 'application/vnd.github+json'}

async function metadata() {
  const res = await fetch('https://api.github.com/repos/' + repo + '/releases/latest',
    {headers, redirect: 'error', signal: AbortSignal.timeout(3400)})
  if (!res.ok) throw Error('GitHub API unavailable')
  const r = await res.json()
  if (r.draft !== false || r.prerelease !== false || typeof r.tag_name !== 'string' || !stable.test(r.tag_name))
    throw Error('No stable version')
  const file = r.assets?.find(f => f.name === name && f.state === 'uploaded')
  if (!file) return {tag_name:r.tag_name, assets:[]}
  if (!sha.test(file.digest) || !Number.isSafeInteger(file.size) || file.size < 1 || file.size > 33554432)
    throw Error('Installer metadata incomplete')
  return {tag_name:r.tag_name, assets:[{name, state:'uploaded', digest:file.digest, size:file.size}]}
}

// For shared API rate limits, check GitHub's official Latest redirect and the digest
// displayed on that exact release. Never visit the redirect or links from the HTML.
async function published() {
  const signal = AbortSignal.timeout(3600)
  const first = await fetch(github+'latest',{redirect:'manual',signal})
  if (![301,302,303,307,308].includes(first.status)) throw Error('Latest unavailable')
  const location = new URL(first.headers.get('location') || '',github).href
  const tag = location.slice((github+'tag/').length)
  if (!location.startsWith(github+'tag/') || !stable.test(tag)) throw Error('Unexpected tag')
  const res = await fetch(github+'expanded_assets/'+tag,{redirect:'error',signal})
  if (!res.ok) throw Error('Assets unavailable')
  const page = await res.text()
  const link = 'href="/'+repo+'/releases/download/'+tag+'/'+name+'"'
  const at = page.indexOf(link)
  if (at < 0) throw Error('Installer not published')
  const row = page.slice(at, at+5000).split('</li>')[0]
  const digest = row.match(/id="clipboard-button-(sha256:[a-f0-9]{64})"\s+aria-label="Copy to clipboard digest for Mimi-mods-Setup\.exe"/i)?.[1]
  if (!digest) throw Error('Digest unavailable')
  return {tag_name:tag, assets:[{name, state:'uploaded', digest, size:0}]}
}

export default {
  async fetch(request) {
    if (request.method !== 'GET' && request.method !== 'HEAD')
      return new Response(null,{status:405,headers:{Allow:'GET, HEAD'}})
    try {
      const latest = await metadata().catch(published)
      return Response.json({draft:false, prerelease:false, ...latest}, {headers:{
        'Cache-Control':'public, max-age=0, must-revalidate',
        'Vercel-CDN-Cache-Control':'public, s-maxage=180, stale-while-revalidate=60',
        'X-Content-Type-Options':'nosniff'
      }})
    } catch {
      console.error('Mimi-mods release metadata unavailable')
      return Response.json({error:'unavailable'},{status:503,headers:{'Cache-Control':'no-store'}})
    }
  }
}
