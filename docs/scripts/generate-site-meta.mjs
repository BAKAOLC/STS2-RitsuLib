import { mkdir, readFile, writeFile } from 'node:fs/promises'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const scriptDir = dirname(fileURLToPath(import.meta.url))
const docsRoot = resolve(scriptDir, '..')
const repoRoot = resolve(docsRoot, '..')

const manifestPath = resolve(repoRoot, 'mod_manifest.json')
const compatPropsPath = resolve(repoRoot, 'build', 'RitsuLib.Compatibility.props')
const outPath = resolve(docsRoot, '.vitepress', 'generated', 'site-meta.json')

function extractXmlProp(xml, name) {
  const m = xml.match(new RegExp(`<${name}[^>]*>([^<]+)</${name}>`))
  return m ? m[1].trim() : ''
}

async function main() {
  const [manifestText, propsText] = await Promise.all([
    readFile(manifestPath, 'utf8'),
    readFile(compatPropsPath, 'utf8'),
  ])

  const manifest = JSON.parse(manifestText)
  const rawTargets = extractXmlProp(propsText, 'RitsuLibCompatTargets')
  const latestApiCompat = extractXmlProp(propsText, 'RitsuLibLatestApiCompat')
  const latestGameVersion = extractXmlProp(propsText, 'RitsuLibLatestGameVersion')
  const sharedApiCompat = extractXmlProp(propsText, 'RitsuLibSharedApiCompat')

  const targets = rawTargets
    .split(';')
    .map((s) => s.trim())
    .filter(Boolean)

  const siteMeta = {
    version: manifest.version || '',
    modId: manifest.id || 'STS2-RitsuLib',
    latestApiCompat,
    latestGameVersion,
    sharedApiCompat,
    compatTargets: targets.map((t, idx) => ({
      target: t,
      isLatest: t === latestApiCompat,
      isFloor: idx === targets.length - 1,
    })),
  }

  await mkdir(dirname(outPath), { recursive: true })
  await writeFile(outPath, `${JSON.stringify(siteMeta, null, 2)}\n`, 'utf8')
  console.log(`[site-meta] v${siteMeta.version}, compat targets: ${targets.join(', ')}`)
}

main().catch((err) => {
  console.error('[site-meta] Failed:', err)
  process.exit(1)
})
