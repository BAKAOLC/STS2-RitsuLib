import { mkdir, readdir, readFile, rm, writeFile } from 'node:fs/promises'
import { dirname, relative, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'

const scriptDir = dirname(fileURLToPath(import.meta.url))
const docsRoot = resolve(scriptDir, '..')
const repoRoot = resolve(docsRoot, '..')
const srcRoot = resolve(repoRoot, 'src')

const generatedJsonPath = resolve(docsRoot, '.vitepress', 'generated', 'api-index.json')
const generatedSidebarPath = resolve(docsRoot, '.vitepress', 'generated', 'api-sidebar.json')
const enModulesDir = resolve(docsRoot, 'api', 'modules')
const zhModulesDir = resolve(docsRoot, 'zh-cn', 'api', 'modules')

const GITHUB_REPO_BLOB_BASE = 'https://github.com/BAKAOLC/STS2-RitsuLib/blob/main'

const MODULE_META = {
  STS2RitsuLib: {
    slug: 'core',
    order: 1,
    en: { title: 'Core & Bootstrap', desc: 'Framework entrypoints, identifiers, logger helpers, and global registration accessors.' },
    zh: { title: '核心与启动引导', desc: '框架主入口、常量标识、日志辅助与全局注册表访问点。' },
  },
  'STS2RitsuLib.Content': {
    slug: 'content',
    order: 2,
    en: { title: 'Content Registries', desc: 'Mod content registries, pools, cards, relics, potions, powers, characters, acts, and encounters.' },
    zh: { title: '内容注册表', desc: '模组内容注册表、卡池、卡牌、遗物、药水、能力、角色、章节与遭遇战注册接口。' },
  },
  'STS2RitsuLib.Scaffolding': {
    slug: 'scaffolding',
    order: 3,
    en: { title: 'Scaffolding & Assets', desc: 'Content packs, character/unlock scaffolding, asset profiles, Godot scene helpers, and visuals.' },
    zh: { title: '脚手架与资源体系', desc: '内容包、角色与解锁脚手架、资源配置与回退链、Godot 场景与视觉辅助。' },
  },
  'STS2RitsuLib.Patching': {
    slug: 'patching',
    order: 4,
    en: { title: 'Patching & Harmony', desc: 'Typed Harmony patch abstractions, patchers, rollback guards, and compatibility helpers.' },
    zh: { title: '补丁与 Harmony', desc: '类型化 Harmony 补丁抽象、补丁管理器、回滚保护与运行时兼容辅助。' },
  },
  'STS2RitsuLib.Cards': {
    slug: 'cards',
    order: 5,
    en: { title: 'Cards & DynamicVars', desc: 'Card extensions, dynamic variable toolkit, free-play rules, and transform hooks.' },
    zh: { title: '卡牌与动态变量', desc: '卡牌扩展、动态变量工具集、免费打出规则与卡牌变形钩子。' },
  },
  'STS2RitsuLib.CardPiles': {
    slug: 'card-piles',
    order: 6,
    en: { title: 'Card Piles', desc: 'Custom combat card piles, hover tips, pile UI nodes, and pile routing hooks.' },
    zh: { title: '自定义牌堆', desc: '自定义战斗牌堆、悬停提示、牌堆 UI 节点与牌堆流转钩子。' },
  },
  'STS2RitsuLib.CardTags': {
    slug: 'card-tags',
    order: 7,
    en: { title: 'Card Tags', desc: 'Custom card tag definitions, registry, and serialization support.' },
    zh: { title: '卡牌标签', desc: '自定义卡牌标签定义、注册表与序列化支持。' },
  },
  'STS2RitsuLib.Keywords': {
    slug: 'keywords',
    order: 8,
    en: { title: 'Keywords', desc: 'Mod-owned card keywords, hover tips, placement rules, and icon token integration.' },
    zh: { title: '关键词系统', desc: '模组归属关键词、悬停提示、卡面位置规则与标准图标令牌集成。' },
  },
  'STS2RitsuLib.Combat': {
    slug: 'combat',
    order: 9,
    en: { title: 'Combat & Secondary Resources', desc: 'Secondary resources, attack hits, card targeting, hand size, healing, health bars, powers, and rewards.' },
    zh: { title: '战斗与次级资源扩展', desc: '次级资源系统、攻击段数、目标选择、手牌上限、治疗、血条、能力与奖励扩展。' },
  },
  'STS2RitsuLib.Relics': {
    slug: 'relics',
    order: 10,
    en: { title: 'Relics', desc: 'Relic authoring helpers and custom relic extension contracts.' },
    zh: { title: '遗物扩展', desc: '遗物编写辅助与自定义遗物扩展契约。' },
  },
  'STS2RitsuLib.Models': {
    slug: 'models',
    order: 11,
    en: { title: 'Model Capabilities', desc: 'Model capability interfaces, display contributors, and cross-model metadata helpers.' },
    zh: { title: '模型能力契约', desc: '模型能力接口、显示贡献者与跨模型元数据辅助。' },
  },
  'STS2RitsuLib.Timeline': {
    slug: 'timeline',
    order: 12,
    en: { title: 'Timeline & Epochs', desc: 'Custom timeline stories, epochs, column ordering, and unlock layout registration.' },
    zh: { title: '时间线与历史节点', desc: '自定义时间线故事、历史节点、列排序与解锁布局注册。' },
  },
  'STS2RitsuLib.Unlocks': {
    slug: 'unlocks',
    order: 13,
    en: { title: 'Unlocks', desc: 'Mod unlock registries and unlock rule hooks.' },
    zh: { title: '解锁系统', desc: '模组解锁注册表与解锁规则钩子。' },
  },
  'STS2RitsuLib.Localization': {
    slug: 'localization',
    order: 14,
    en: { title: 'Localization & SmartFormat', desc: 'Localization tables, standard icon tokens, and SmartFormat placeholder resolution.' },
    zh: { title: '本地化与占位符解析', desc: '本地化表、原版标准图标令牌与 SmartFormat 占位符解析。' },
  },
  'STS2RitsuLib.Audio': {
    slug: 'audio',
    order: 15,
    en: { title: 'Audio & FMOD', desc: 'FMOD sound bank loading, event triggers, SFX playback, and audio routing.' },
    zh: { title: '音频与 FMOD', desc: 'FMOD 音频库加载、事件触发、音效播放与音频路由。' },
  },
  'STS2RitsuLib.Settings': {
    slug: 'settings',
    order: 16,
    en: { title: 'Mod Settings UI', desc: 'Declarative mod settings pages, controls, bindings, validation, and BaseLib integration.' },
    zh: { title: '模组设置界面', desc: '声明式模组设置页面、控件、数据绑定、校验与 BaseLib 兼容接入。' },
  },
  'STS2RitsuLib.Ui': {
    slug: 'ui',
    order: 17,
    en: { title: 'UI, Overlays & File Dialogs', desc: 'Toast notifications, shell theme primitives, overlays, and in-game file dialogs.' },
    zh: { title: 'UI、悬浮层与文件对话框', desc: 'Toast 提示、壳层主题原语、覆盖层与游戏内文件对话框。' },
  },
  'STS2RitsuLib.TopBar': {
    slug: 'top-bar',
    order: 18,
    en: { title: 'Top Bar', desc: 'Custom top-bar items, badges, and layout integration.' },
    zh: { title: '顶部栏扩展', desc: '自定义顶部栏条目、徽章与布局集成。' },
  },
  'STS2RitsuLib.Screens': {
    slug: 'screens',
    order: 19,
    en: { title: 'Screens', desc: 'Custom screen helpers and navigation hooks.' },
    zh: { title: '界面屏幕', desc: '自定义游戏屏幕辅助与导航钩子。' },
  },
  'STS2RitsuLib.Interactions': {
    slug: 'interactions',
    order: 20,
    en: { title: 'Interactions', desc: 'Right-click handlers and custom interactive card/UI gestures.' },
    zh: { title: '交互扩展', desc: '右键交互处理器与自定义卡牌/界面手势。' },
  },
  'STS2RitsuLib.RuntimeInput': {
    slug: 'runtime-input',
    order: 21,
    en: { title: 'Runtime Input', desc: 'Keyboard shortcut bindings, chord listening, and runtime input dispatch.' },
    zh: { title: '运行时输入', desc: '快捷键绑定、组合键监听与运行时输入分发。' },
  },
  'STS2RitsuLib.Search': {
    slug: 'search',
    order: 22,
    en: { title: 'Search', desc: 'Search indexing and query helpers for compendium and settings.' },
    zh: { title: '搜索辅助', desc: '图鉴与设置界面使用的搜索索引与查询工具。' },
  },
  'STS2RitsuLib.Data': {
    slug: 'data',
    order: 23,
    en: { title: 'Persistence & Migrations', desc: 'Scoped mod data stores, profile/global persistence, and schema migrations.' },
    zh: { title: '持久化与迁移', desc: '作用域数据存储、存档/全局持久化与数据迁移。' },
  },
  'STS2RitsuLib.Saves': {
    slug: 'saves',
    order: 24,
    en: { title: 'Saves', desc: 'Save lifecycle integration and save-file helpers.' },
    zh: { title: '存档集成', desc: '存档生命周期集成与存档文件辅助。' },
  },
  'STS2RitsuLib.RunData': {
    slug: 'run-data',
    order: 25,
    en: { title: 'Run Data', desc: 'Per-run state attachment and serialization contracts.' },
    zh: { title: '局内数据', desc: '单局状态附加与序列化契约。' },
  },
  'STS2RitsuLib.RunRngs': {
    slug: 'run-rngs',
    order: 26,
    en: { title: 'Run RNGs', desc: 'Deterministic per-run random number stream registration.' },
    zh: { title: '局内随机数流', desc: '确定性单局随机数流注册。' },
  },
  'STS2RitsuLib.Networking': {
    slug: 'networking',
    order: 27,
    en: { title: 'Networking & Multiplayer', desc: 'Network message extensions, custom multiplayer checksums, synchronization contracts, and multiplayer helpers.' },
    zh: { title: '联机与网络消息', desc: '网络消息扩展、自定义联机校验和、同步契约与多人联机辅助。' },
  },
  'STS2RitsuLib.Diagnostics': {
    slug: 'diagnostics',
    order: 28,
    en: { title: 'Diagnostics & DevTools', desc: 'Runtime attribution, self-check bundles, debug console commands, log viewer, and card export.' },
    zh: { title: '诊断与开发工具', desc: '运行时错误归因、自检报告包、调试控制台命令、日志查看器与卡牌导出。' },
  },
  'STS2RitsuLib.Compat': {
    slug: 'compat',
    order: 29,
    en: { title: 'Game Version Compatibility', desc: 'STS2 API compatibility baselines and version capability markers.' },
    zh: { title: '游戏版本兼容', desc: 'STS2 API 兼容基线与版本能力标记。' },
  },
  'STS2RitsuLib.Interop': {
    slug: 'interop',
    order: 30,
    en: { title: 'Interop & Auto-Registration', desc: 'Cross-mod interop attributes and automatic discovery contracts.' },
    zh: { title: '互操作与自动注册', desc: '跨模组互操作特性与自动发现注册契约。' },
  },
  'STS2RitsuLib.Telemetry': {
    slug: 'telemetry',
    order: 31,
    en: { title: 'Telemetry', desc: 'Opt-in anonymous telemetry models, transport contracts, and diagnostic reporting.' },
    zh: { title: '遥测与统计', desc: '可选匿名遥测模型、上报契约与诊断上报。' },
  },
  'STS2RitsuLib.Updates': {
    slug: 'updates',
    order: 32,
    en: { title: 'Update Checks', desc: 'Update manifest polling models and release notification contracts.' },
    zh: { title: '更新检查', desc: '更新清单检查模型与版本通知契约。' },
  },
  'STS2RitsuLib.Utils': {
    slug: 'utils',
    order: 33,
    en: { title: 'Utilities', desc: 'Reflection, Godot helpers, shader utilities, and general-purpose extensions.' },
    zh: { title: '通用工具集', desc: '反射、Godot 辅助、着色器工具与通用扩展方法。' },
  },
}

function getModuleKey(ns) {
  if (!ns) return 'STS2RitsuLib'
  const parts = ns.split('.')
  if (parts.length >= 2 && parts[0] === 'STS2RitsuLib') {
    return `${parts[0]}.${parts[1]}`
  }
  return parts[0]
}

function getModuleMeta(moduleKey) {
  if (MODULE_META[moduleKey]) return MODULE_META[moduleKey]
  const short = moduleKey.replace(/^STS2RitsuLib\./, '')
  const slug = short.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()
  return {
    slug,
    order: 99,
    en: { title: short, desc: `Public types in ${moduleKey}.` },
    zh: { title: short, desc: `${moduleKey} 命名空间下的公开类型。` },
  }
}

async function collectCsFiles(dir) {
  const results = []
  const entries = await readdir(dir, { withFileTypes: true })
  for (const entry of entries) {
    if (entry.name === 'obj' || entry.name === 'bin' || entry.name.startsWith('.')) continue
    const full = resolve(dir, entry.name)
    if (entry.isDirectory()) {
      results.push(...(await collectCsFiles(full)))
    } else if (entry.isFile() && entry.name.endsWith('.cs')) {
      results.push(full)
    }
  }
  return results
}

function decodeXmlEntities(text) {
  return text
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&amp;/g, '&')
    .replace(/&quot;/g, '"')
    .replace(/&apos;/g, "'")
}

function formatInlineXml(fragment, linkResolver = null) {
  let s = fragment
  s = s.replace(/<b\b[^>]*>([\s\S]*?)<\/b>/gi, (_, inner) => `**${inner.trim()}**`)
  s = s.replace(/<i\b[^>]*>([\s\S]*?)<\/i>/gi, (_, inner) => `*${inner.trim()}*`)
  s = s.replace(/<see\s+langword="([^"]+)"\s*\/?>/gi, (_, w) => `\`${w}\``)
  s = s.replace(/<see\s+cref="([^"]+)"\s*\/>/gi, (_, cref) => {
    const clean = cref.replace(/^[A-Z]:/, '').replace(/\{([^}]+)\}/g, '<$1>')
    return linkResolver ? linkResolver(clean, clean) : `\`${clean}\``
  })
  s = s.replace(/<see\s+cref="([^"]+)"[^>]*>([\s\S]*?)<\/see>/gi, (_, cref, inner) => {
    const clean = cref.replace(/^[A-Z]:/, '').replace(/\{([^}]+)\}/g, '<$1>')
    const label = inner.trim() || clean
    return linkResolver ? linkResolver(clean, label) : `\`${label}\``
  })
  s = s.replace(/<see\s+href="([^"]+)"[^>]*>([\s\S]*?)<\/see>/gi, (_, href, inner) => {
    const label = inner.trim() || href
    return `[${label}](${href})`
  })
  s = s.replace(/<see\s+href="([^"]+)"\s*\/>/gi, (_, href) => `[${href}](${href})`)
  s = s.replace(/<(?:paramref|typeparamref)\s+name="([^"]+)"\s*\/?>/gi, (_, name) => `\`${name}\``)
  s = s.replace(/<c>([\s\S]*?)<\/c>/gi, (_, code) => `\`${decodeXmlEntities(code.trim())}\``)
  s = s.replace(/<code>([\s\S]*?)<\/code>/gi, (_, code) => `\`${decodeXmlEntities(code.trim().replace(/\s+/g, ' '))}\``)
  s = s.replace(/<item[^>]*>([\s\S]*?)<\/item>/gi, (_, inner) => `; ${inner.trim()}`)
  s = s.replace(/<\/?(?:list|term|description|para)[^>]*>/gi, '\n')
  s = s.replace(/<[^>]+>/g, '')
  s = decodeXmlEntities(s)
  // Escape CLR generic arity backticks such as Namespace.Box`1 outside inline code spans
  s = s.replace(/([A-Za-z0-9_])`(\d+)/g, '$1\\`$2')
  // Escape bare <, >, and {{ outside inline backticks so VitePress Vue template compiler never parses generics/mustache as HTML/Vue syntax
  s = s
    .split(/(`[^`]*`)/g)
    .map((seg, i) =>
      i % 2 === 1
        ? seg
        : seg
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/\{\{/g, '&#123;&#123;')
            .replace(/\}\}/g, '&#125;&#125;'),
    )
    .join('')
  return s
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
    .join(' ')
    .replace(/\s+/g, ' ')
    .replace(/([\u4e00-\u9fff\u3000-\u303f\uff00-\uffef])\s+([\u4e00-\u9fff\u3000-\u303f\uff00-\uffef])/g, '$1$2')
    .replace(/([\u4e00-\u9fff\u3000-\u303f\uff00-\uffef])\s+([\u4e00-\u9fff\u3000-\u303f\uff00-\uffef])/g, '$1$2')
    .trim()
}

function extractBilingualBlock(xmlInner) {
  if (!xmlInner) return { en: '', zh: '', rawEn: '', rawZh: '', rawPlain: '' }
  const enRaw = []
  const zhRaw = []
  const paraRe = /<para\s+xml:lang="(en|zh-CN|zh)"[^>]*>([\s\S]*?)<\/para>/gi
  let match
  while ((match = paraRe.exec(xmlInner)) !== null) {
    const lang = match[1].toLowerCase()
    const body = match[2].trim()
    if (!body) continue
    if (lang.startsWith('zh')) zhRaw.push(body)
    else enRaw.push(body)
  }
  if (enRaw.length > 0 || zhRaw.length > 0) {
    return {
      en: enRaw.map((p) => formatInlineXml(p)).filter(Boolean).join('\n\n'),
      zh: zhRaw.map((p) => formatInlineXml(p)).filter(Boolean).join('\n\n'),
      rawEn: enRaw.join('\n\n'),
      rawZh: zhRaw.join('\n\n'),
      rawPlain: '',
    }
  }
  const plain = formatInlineXml(xmlInner)
  return { en: plain, zh: '', rawEn: '', rawZh: '', rawPlain: xmlInner.trim() }
}

function renderBilingualDoc(docPair, lang, linkResolver) {
  if (!docPair) return ''
  const raw = lang === 'zh' ? (docPair.rawZh || docPair.rawEn || docPair.rawPlain) : (docPair.rawEn || docPair.rawPlain || docPair.rawZh)
  if (!raw) return pickDoc(docPair, lang)
  return raw
    .split('\n\n')
    .map((p) => formatInlineXml(p, linkResolver))
    .filter(Boolean)
    .join('\n\n')
}

function parseXmlDoc(lines) {
  if (!lines || lines.length === 0) {
    return { summary: { en: '', zh: '' }, remarks: { en: '', zh: '' }, returns: { en: '', zh: '' }, params: [], typeParams: [] }
  }
  const raw = lines.map((l) => l.replace(/^\s*\/\/\/\s?/, '')).join('\n')

  const getTag = (tag) => {
    const m = raw.match(new RegExp(`<${tag}[^>]*>([\\s\\S]*?)<\\/${tag}>`, 'i'))
    return m ? extractBilingualBlock(m[1]) : { en: '', zh: '' }
  }

  const params = []
  const paramRe = /<param\s+name="([^"]+)"[^>]*>([\s\S]*?)<\/param>/gi
  let m
  while ((m = paramRe.exec(raw)) !== null) {
    params.push({ name: m[1], doc: extractBilingualBlock(m[2]) })
  }

  const typeParams = []
  const tpRe = /<typeparam\s+name="([^"]+)"[^>]*>([\s\S]*?)<\/typeparam>/gi
  while ((m = tpRe.exec(raw)) !== null) {
    typeParams.push({ name: m[1], doc: extractBilingualBlock(m[2]) })
  }

  const exceptions = []
  const exRe = /<exception\s+cref="([^"]+)"[^>]*>([\s\S]*?)<\/exception>/gi
  while ((m = exRe.exec(raw)) !== null) {
    exceptions.push({
      type: m[1].replace(/^[A-Z]:/, '').replace(/\{([^}]+)\}/g, '<$1>'),
      doc: extractBilingualBlock(m[2]),
    })
  }

  const inheritMatch = raw.match(/<inheritdoc(?:\s+cref="([^"]+)")?\s*\/>/i)
  return {
    summary: getTag('summary'),
    remarks: getTag('remarks'),
    returns: getTag('returns'),
    params,
    typeParams,
    exceptions,
    inheritCref: inheritMatch ? (inheritMatch[1] || '__base__') : null,
  }
}

function stripCommentsAndStringsForBraces(line, state) {
  let out = ''
  let i = 0
  while (i < line.length) {
    const ch = line[i]
    const next = line[i + 1]
    if (state.inBlockComment) {
      if (ch === '*' && next === '/') {
        state.inBlockComment = false
        i += 2
      } else {
        i++
      }
      continue
    }
    if (state.inRawString) {
      if (ch === '"' && line.slice(i, i + state.rawQuotes) === '"'.repeat(state.rawQuotes)) {
        state.inRawString = false
        i += state.rawQuotes
      } else {
        i++
      }
      continue
    }
    if (state.inVerbatimString) {
      if (ch === '"') {
        if (next === '"') {
          i += 2
          continue
        }
        state.inVerbatimString = false
      }
      i++
      continue
    }
    if (ch === '/' && next === '/') break
    if (ch === '/' && next === '*') {
      state.inBlockComment = true
      i += 2
      continue
    }
    if (ch === '@' && next === '"') {
      state.inVerbatimString = true
      i += 2
      continue
    }
    if (ch === '"' && line[i + 1] === '"' && line[i + 2] === '"') {
      let q = 3
      while (line[i + q] === '"') q++
      state.inRawString = true
      state.rawQuotes = q
      i += q
      continue
    }
    if (ch === '"') {
      i++
      while (i < line.length) {
        if (line[i] === '\\') {
          i += 2
          continue
        }
        if (line[i] === '"') {
          i++
          break
        }
        i++
      }
      continue
    }
    if (ch === "'") {
      i++
      while (i < line.length) {
        if (line[i] === '\\') {
          i += 2
          continue
        }
        if (line[i] === "'") {
          i++
          break
        }
        i++
      }
      continue
    }
    out += ch
    i++
  }
  return out
}

function normalizeSignature(sig) {
  return sig
    .replace(/\s+/g, ' ')
    .replace(/\(\s+/g, '(')
    .replace(/\s+\)/g, ')')
    .replace(/\s+,/g, ',')
    .replace(/\s+;/g, ';')
    .trim()
}

function parseCsFile(content, relPath) {
  const lines = content.split(/\r?\n/)
  let currentNamespace = ''
  let braceDepth = 0
  let fileScopedNamespace = false
  const ifBraceStack = []
  const scanState = { inBlockComment: false, inVerbatimString: false, inRawString: false, rawQuotes: 0 }

  let docBuffer = []
  let attrBuffer = []
  let activeType = null
  const types = []

  for (let idx = 0; idx < lines.length; idx++) {
    const rawLine = lines[idx]
    const trimmed = rawLine.trim()
    const lineNo = idx + 1

    // Handle preprocessor directives safely so #if / #else never breaks brace depth
    if (trimmed.startsWith('#')) {
      if (/^#if\b/.test(trimmed)) {
        ifBraceStack.push({ startDepth: braceDepth, endDepth: null })
      } else if (/^#(elif|else)\b/.test(trimmed) && ifBraceStack.length > 0) {
        const top = ifBraceStack[ifBraceStack.length - 1]
        if (top.endDepth === null) top.endDepth = braceDepth
        braceDepth = top.startDepth
      } else if (/^#endif\b/.test(trimmed) && ifBraceStack.length > 0) {
        const top = ifBraceStack.pop()
        if (top.endDepth !== null) braceDepth = top.endDepth
      }
      continue
    }

    if (trimmed.startsWith('///')) {
      docBuffer.push(trimmed)
      continue
    }

    if (trimmed === '' || trimmed.startsWith('//')) {
      if (trimmed === '' && attrBuffer.length === 0) {
        // Keep doc buffer only if right above declaration; blank lines break association
        docBuffer = []
      }
      continue
    }

    // Track namespace
    const nsMatch = trimmed.match(/^namespace\s+([A-Za-z0-9_.]+)\s*(;)?/)
    if (nsMatch && !activeType) {
      currentNamespace = nsMatch[1]
      fileScopedNamespace = Boolean(nsMatch[2])
      docBuffer = []
      attrBuffer = []
      const clean = stripCommentsAndStringsForBraces(rawLine, scanState)
      for (const ch of clean) {
        if (ch === '{') braceDepth++
        else if (ch === '}') braceDepth--
      }
      continue
    }

    // Skip attribute lines while preserving pending XML doc
    if (trimmed.startsWith('[')) {
      let attrLine = trimmed
      let brackets = 0
      const countBrackets = (s) => {
        for (const c of s) {
          if (c === '[') brackets++
          else if (c === ']') brackets--
        }
      }
      countBrackets(attrLine)
      while (brackets > 0 && idx + 1 < lines.length) {
        idx++
        countBrackets(lines[idx].trim())
      }
      attrBuffer.push(attrLine)
      continue
    }

    const typeTargetDepth = fileScopedNamespace ? 0 : 1

    // Top-level public type declaration
    if (!activeType && braceDepth === typeTargetDepth) {
      const delegateMatch = trimmed.match(/^public\s+(?:unsafe\s+)?delegate\s+(.+)/)
      if (delegateMatch) {
        let decl = trimmed
        let endIdx = idx
        while (!decl.includes(';') && endIdx + 1 < lines.length) {
          endIdx++
          decl += ' ' + lines[endIdx].trim()
        }
        const sig = normalizeSignature(decl)
        const nameMatch = sig.match(/delegate\s+[^\(]+\s+([A-Za-z_]\w*(?:<[^>]+>)?)\s*\(/)
        if (nameMatch) {
          types.push({
            namespace: currentNamespace,
            name: nameMatch[1],
            kind: 'delegate',
            signature: sig,
            doc: parseXmlDoc(docBuffer),
            sources: [{ path: relPath, line: lineNo }],
            members: [],
            enumValues: [],
          })
        }
        docBuffer = []
        attrBuffer = []
        idx = endIdx
        continue
      }

      const typeMatch = trimmed.match(
        /^public\s+((?:(?:static|abstract|sealed|readonly|partial|ref|unsafe|new)\s+)*)(record\s+struct|record\s+class|record|class|struct|interface|enum)\s+([A-Za-z_]\w*(?:<[^>]+>)?)/,
      )
      if (typeMatch) {
        const modifiers = typeMatch[1].trim()
        const kind = typeMatch[2].replace(/\s+/g, ' ')
        const name = typeMatch[3]

        let headerLines = [trimmed]
        let endIdx = idx
        let cleanHeader = stripCommentsAndStringsForBraces(rawLine, scanState)
        while (!cleanHeader.includes('{') && !cleanHeader.includes(';') && endIdx + 1 < lines.length) {
          endIdx++
          const nextRaw = lines[endIdx]
          headerLines.push(nextRaw.trim())
          cleanHeader += ' ' + stripCommentsAndStringsForBraces(nextRaw, scanState)
        }

        const fullHeader = normalizeSignature(headerLines.join(' ').replace(/\{[\s\S]*$/, '').replace(/;$/, ''))
        const typeObj = {
          namespace: currentNamespace,
          name,
          kind,
          modifiers,
          signature: fullHeader,
          doc: parseXmlDoc(docBuffer),
          sources: [{ path: relPath, line: lineNo }],
          members: [],
          enumValues: [],
        }
        types.push(typeObj)
        docBuffer = []
        attrBuffer = []

        const depthBefore = braceDepth
        for (const ch of cleanHeader) {
          if (ch === '{') braceDepth++
          else if (ch === '}') braceDepth--
        }
        if (braceDepth > depthBefore) {
          activeType = { typeObj, memberDepth: braceDepth, closeDepth: depthBefore }
        }
        idx = endIdx
        continue
      }
    }

    // Inside active public type: parse public members (or enum values)
    if (activeType && braceDepth === activeType.memberDepth) {
      const { typeObj } = activeType

      if (typeObj.kind === 'enum') {
        const clean = stripCommentsAndStringsForBraces(rawLine, scanState)
        const enumMatch = trimmed.match(/^([A-Za-z_]\w*)(?:\s*=\s*([^,\/\}]+))?\s*,?/)
        if (enumMatch && !trimmed.startsWith('}')) {
          typeObj.enumValues.push({
            name: enumMatch[1],
            value: enumMatch[2] ? enumMatch[2].trim() : null,
            doc: parseXmlDoc(docBuffer),
            line: lineNo,
          })
        }
        docBuffer = []
        attrBuffer = []
        for (const ch of clean) {
          if (ch === '{') braceDepth++
          else if (ch === '}') braceDepth--
        }
        if (braceDepth <= activeType.closeDepth) activeType = null
        continue
      }

      const isInterface = typeObj.kind === 'interface'
      const isPublicMember = trimmed.startsWith('public ') || (isInterface && !trimmed.startsWith('}') && !trimmed.startsWith('private ') && !trimmed.startsWith('internal ') && !trimmed.startsWith('protected '))

      if (isPublicMember) {
        // Ignore nested type declarations as members here (capture brief signature if nested public type)
        let declParts = [trimmed]
        let endIdx = idx
        let cleanDecl = stripCommentsAndStringsForBraces(rawLine, scanState)
        let parenDepth = 0
        for (const c of cleanDecl) {
          if (c === '(') parenDepth++
          else if (c === ')') parenDepth--
        }

        while (
          (parenDepth > 0 ||
            (cleanDecl.includes('=>')
              ? !cleanDecl.includes(';')
              : !cleanDecl.includes('{') && !cleanDecl.includes(';'))) &&
          endIdx + 1 < lines.length
        ) {
          endIdx++
          const nextRaw = lines[endIdx]
          declParts.push(nextRaw.trim())
          const nextClean = stripCommentsAndStringsForBraces(nextRaw, scanState)
          cleanDecl += ' ' + nextClean
          for (const c of nextClean) {
            if (c === '(') parenDepth++
            else if (c === ')') parenDepth--
          }
        }

        const joined = declParts.join(' ')
        let rawSig = joined
        // Capture compact auto-property accessor list even when followed by `= defaultValue;` (including multi-line initializers)
        const autoPropMatch = rawSig.match(
          /^([\s\S]*?)\s*\{\s*((?:(?:(?:private|protected|internal)\s+)?(?:get|set|init)\s*;\s*)+)\}\s*(?:=\s*([\s\S]*?))?;?\s*$/,
        )
        if (autoPropMatch) {
          const head = autoPropMatch[1].trim()
          const acc = autoPropMatch[2].replace(/\s+/g, ' ').trim()
          const rhs = (autoPropMatch[3] || '').replace(/;\s*$/, '').trim()
          rawSig = normalizeSignature(`${head} { ${acc} }${rhs ? ` = ${rhs}` : ''}`)
        } else {
          rawSig = normalizeSignature(
            rawSig
              .replace(/\s*=>[\s\S]*$/, '')
              .replace(/\s*\{[\s\S]*$/, '')
              .replace(/\s*=\s*$/, '')
              .replace(/;$/, ''),
          )
        }

        const memberKind = classifyMember(rawSig, typeObj.name)
        if (memberKind) {
          typeObj.members.push({
            kind: memberKind,
            name: extractMemberName(rawSig, memberKind, typeObj.name),
            signature: rawSig,
            doc: parseXmlDoc(docBuffer),
            source: { path: relPath, line: lineNo },
          })
        }

        docBuffer = []
        attrBuffer = []

        for (const ch of cleanDecl) {
          if (ch === '{') braceDepth++
          else if (ch === '}') braceDepth--
        }
        if (braceDepth <= activeType.closeDepth) activeType = null
        idx = endIdx
        continue
      }
    }

    // Default line: advance brace depth & reset pending doc
    const clean = stripCommentsAndStringsForBraces(rawLine, scanState)
    for (const ch of clean) {
      if (ch === '{') braceDepth++
      else if (ch === '}') braceDepth--
    }
    if (activeType && braceDepth <= activeType.closeDepth) {
      activeType = null
    }
    docBuffer = []
    attrBuffer = []
  }

  return types
}

function classifyMember(sig, typeName) {
  const bareTypeName = typeName.replace(/<.*$/, '')
  if (/\b(class|struct|interface|enum|record)\s+\w+/.test(sig)) return 'nested'
  if (/\bdelegate\s+/.test(sig)) return 'nested'
  if (/\bevent\s+/.test(sig)) return 'event'
  if (new RegExp(`^public\\s+(?:static\\s+)?${bareTypeName}\\s*\\(`).test(sig)) return 'constructor'
  if (/\boperator\b|\bimplicit\s+operator\b|\bexplicit\s+operator\b/.test(sig)) return 'method'
  if (/\bthis\s*\[/.test(sig)) return 'property'
  if (/\bconst\b/.test(sig)) return 'field'
  if (/\(/.test(sig) && !/\{\s*(?:get|set|init)/.test(sig) && !/=/.test(sig.split('(')[0])) return 'method'
  if (/\{\s*(?:get|set|init)/.test(sig) || !/=/.test(sig)) return 'property'
  return 'field'
}

function extractMemberName(sig, kind, typeName) {
  const bareTypeName = typeName.replace(/<.*$/, '')
  if (kind === 'constructor') return bareTypeName
  if (kind === 'event') {
    const m = sig.match(/\bevent\s+.+?\s+([A-Za-z_]\w*)\s*$/)
    return m ? m[1] : sig
  }
  if (kind === 'method') {
    const m = sig.match(/([A-Za-z_]\w*(?:<[^>]+>)?)\s*\(/)
    return m ? m[1] : sig
  }
  if (kind === 'property') {
    if (/\bthis\s*\[/.test(sig)) return 'this[...]'
    const beforeBrace = sig.replace(/\s*\{[\s\S]*$/, '').replace(/\s*=[\s\S]*$/, '').trim()
    const m = beforeBrace.match(/([A-Za-z_]\w*)\s*$/)
    return m ? m[1] : beforeBrace
  }
  if (kind === 'field') {
    const beforeEq = sig.split('=')[0].trim()
    const m = beforeEq.match(/([A-Za-z_]\w*)\s*$/)
    return m ? m[1] : beforeEq
  }
  return sig
}

function pickDoc(docPair, lang) {
  if (!docPair) return ''
  if (lang === 'zh') return docPair.zh || docPair.en || ''
  return docPair.en || docPair.zh || ''
}

function escHtml(text) {
  return String(text || '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
}

function escMdTable(text) {
  return String(text || '')
    .replace(/\|/g, '\\|')
    .replace(/\r?\n/g, ' ')
    .trim()
}

function slugifyAnchor(name) {
  return name
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
}

function formatCSharpSignature(sig) {
  if (sig.length <= 88) return sig
  const openIdx = sig.indexOf('(')
  const closeIdx = sig.lastIndexOf(')')
  if (openIdx <= 0 || closeIdx <= openIdx + 1) return sig
  const prefix = sig.slice(0, openIdx + 1)
  const inner = sig.slice(openIdx + 1, closeIdx)
  const suffix = sig.slice(closeIdx)
  // Split top-level parameter commas (respecting generic <...>, nested (...), and quotes)
  const params = []
  let cur = ''
  let angle = 0
  let paren = 0
  let inStr = false
  for (let i = 0; i < inner.length; i++) {
    const ch = inner[i]
    if (ch === '"' && inner[i - 1] !== '\\') inStr = !inStr
    if (!inStr) {
      if (ch === '<') angle++
      else if (ch === '>') angle = Math.max(0, angle - 1)
      else if (ch === '(') paren++
      else if (ch === ')') paren = Math.max(0, paren - 1)
      else if (ch === ',' && angle === 0 && paren === 0) {
        params.push(cur.trim())
        cur = ''
        continue
      }
    }
    cur += ch
  }
  if (cur.trim()) params.push(cur.trim())
  if (params.length <= 1) return sig
  return `${prefix}\n    ${params.join(',\n    ')}${suffix}`
}

function formatShortSourceLabel(src, primaryPath) {
  if (!primaryPath || src.path === primaryPath) return `L${src.line}`
  const file = src.path.split('/').pop() || src.path
  return `${file}#L${src.line}`
}

function parseSimpleMember(rawSig, kind) {
  let s = rawSig.trim()
  const modifiers = []
  const modRe = /^(public|private|protected|internal|static|readonly|const|required|virtual|override|abstract|sealed|new|volatile|unsafe|ref|event|extern|partial)\s+/
  let m
  while ((m = s.match(modRe))) {
    const kw = m[1]
    if (kw !== 'public' && kw !== 'event') modifiers.push(kw)
    s = s.slice(m[0].length)
  }

  let accessors = ''
  let defaultValue = ''

  if (kind === 'property') {
    const propRe = /^([\s\S]*?)\s*\{\s*([^}]+)\s*\}\s*(?:=\s*([\s\S]*))?$/
    const pm = s.match(propRe)
    if (pm) {
      s = pm[1].trim()
      accessors = pm[2].replace(/\s+/g, ' ').replace(/;\s*$/, '').trim()
      if (pm[3] && pm[3].trim()) defaultValue = pm[3].trim()
    } else {
      const eqIdx = s.indexOf('=')
      if (eqIdx > 0) {
        defaultValue = s.slice(eqIdx + 1).trim()
        s = s.slice(0, eqIdx).trim()
      }
    }
  } else if (kind === 'field') {
    const eqIdx = s.indexOf('=')
    if (eqIdx > 0) {
      defaultValue = s.slice(eqIdx + 1).trim()
      s = s.slice(0, eqIdx).trim()
    }
  }

  // Strip trailing semicolon or stray `=`
  s = s.replace(/\s*=\s*$/, '').replace(/;\s*$/, '').trim()
  const nameMatch = s.match(/^([\s\S]+?)\s+([A-Za-z_]\w*)$/)
  if (!nameMatch) {
    return { modifiers, type: '', name: s, accessors, defaultValue }
  }
  return {
    modifiers,
    type: nameMatch[1].trim(),
    name: nameMatch[2].trim(),
    accessors,
    defaultValue,
  }
}

function extractSignatureBadges(rawSig, kind) {
  const badges = []
  const head = rawSig.split('(')[0]
  for (const kw of ['static', 'abstract', 'virtual', 'override', 'sealed', 'async', 'readonly', 'unsafe']) {
    if (new RegExp(`\\b${kw}\\b`).test(head)) badges.push(kw)
  }
  if (kind === 'method' && /\(\s*this\s+/.test(rawSig)) {
    badges.push('extension')
  }
  return badges
}

function linkTypeExpression(typeExpr, linkResolver) {
  if (!typeExpr) return '—'
  const clean = typeExpr.trim()
  // If the entire type (minus nullable `?` or array `[]`) resolves directly, link it as one crisp code link
  const directMatch = clean.match(/^([A-Za-z_][A-Za-z0-9_.]*)(\?|\[\])?$/)
  if (directMatch) {
    const linked = linkResolver(directMatch[1], directMatch[1])
    if (linked.startsWith('[')) {
      return directMatch[2] ? `${linked}\`${directMatch[2]}\`` : linked
    }
  }
  return `\`${escMdTable(clean)}\``
}

function renderMemberCard(m, lang, linkResolver, primaryPath) {
  const isZh = lang === 'zh'
  const mDoc = renderBilingualDoc(m.doc.summary, lang, linkResolver)
  const mSrc = `${GITHUB_REPO_BLOB_BASE}/${m.source.path}#L${m.source.line}`
  const shortSrc = formatShortSourceLabel(m.source, primaryPath)
  const badges = extractSignatureBadges(m.signature, m.kind)
  const displayName = m.kind === 'constructor' ? `${m.name}(...)` : m.name
  const badgeHtml = badges.map((b) => `<span class="rl-api-badge">${escHtml(b)}</span>`).join('')

  const out = []
  out.push('<div class="rl-api-member">')
  out.push('<div class="rl-api-member-head">')
  out.push(
    `<div class="rl-api-member-title"><code class="rl-api-member-name">${escHtml(displayName)}</code>${badgeHtml}</div>`,
  )
  out.push(
    `<a class="rl-api-member-src" href="${mSrc}" target="_blank" rel="noreferrer">${escHtml(shortSrc)} ↗</a>`,
  )
  out.push('</div>')
  out.push('<div class="rl-api-member-sig">')
  out.push('')
  out.push('```csharp')
  out.push(formatCSharpSignature(m.signature))
  out.push('```')
  out.push('')
  out.push('</div>')

  const metaRows = []
  if (m.doc.typeParams?.length > 0) {
    const items = m.doc.typeParams
      .map((tp) => {
        const desc = renderBilingualDoc(tp.doc, lang, linkResolver)
        return desc ? `\`${tp.name}\` — ${desc}` : null
      })
      .filter(Boolean)
    if (items.length > 0) {
      metaRows.push({ label: isZh ? '类型参数' : 'Type Params', items })
    }
  }
  if (m.doc.params?.length > 0) {
    const items = m.doc.params
      .map((p) => {
        const desc = renderBilingualDoc(p.doc, lang, linkResolver)
        return desc ? `\`${p.name}\` — ${desc}` : null
      })
      .filter(Boolean)
    if (items.length > 0) {
      metaRows.push({ label: isZh ? '参数' : 'Parameters', items })
    }
  }
  if (m.doc.returns && pickDoc(m.doc.returns, lang)) {
    metaRows.push({ label: isZh ? '返回' : 'Returns', items: [renderBilingualDoc(m.doc.returns, lang, linkResolver)] })
  }
  if (m.doc.exceptions?.length > 0) {
    const items = m.doc.exceptions.map((ex) => {
      const desc = renderBilingualDoc(ex.doc, lang, linkResolver)
      return desc ? `\`${ex.type}\` — ${desc}` : `\`${ex.type}\``
    })
    metaRows.push({ label: isZh ? '异常' : 'Throws', items })
  }
  if (m.doc.remarks && pickDoc(m.doc.remarks, lang)) {
    const rem = renderBilingualDoc(m.doc.remarks, lang, linkResolver).replace(/\n\n/g, ' ')
    metaRows.push({ label: isZh ? '说明' : 'Remarks', items: [rem] })
  }

  if (mDoc || metaRows.length > 0) {
    out.push('<div class="rl-api-member-body">')
    out.push('')
    if (mDoc) {
      out.push(mDoc)
      out.push('')
    }
    if (metaRows.length > 0) {
      out.push('<div class="rl-api-meta">')
      for (const row of metaRows) {
        out.push('<div class="rl-api-meta-row">')
        out.push(`<div class="rl-api-meta-label">${escHtml(row.label)}</div>`)
        out.push('<div class="rl-api-meta-val">')
        for (const item of row.items) {
          out.push('<div class="rl-api-meta-item">')
          out.push('')
          out.push(item)
          out.push('')
          out.push('</div>')
        }
        out.push('</div>')
        out.push('</div>')
      }
      out.push('</div>')
    }
    out.push('</div>')
  }

  out.push('</div>')
  out.push('')
  return out
}

function renderSimpleMemberTable(items, kind, lang, linkResolver, primaryPath) {
  const isZh = lang === 'zh'
  const out = []
  out.push('<div class="rl-api-members">')
  out.push('')
  if (kind === 'field') {
    out.push(isZh ? '| 名称 | 类型 | 说明 |' : '| Name | Type | Summary |')
  } else if (kind === 'event') {
    out.push(isZh ? '| 事件 | 委托类型 | 说明 |' : '| Event | Delegate | Summary |')
  } else {
    out.push(isZh ? '| 属性 | 类型 | 说明 |' : '| Property | Type | Summary |')
  }
  out.push('| :--- | :--- | :--- |')

  for (const m of items) {
    const parsed = parseSimpleMember(m.signature, kind)
    const mSrc = `${GITHUB_REPO_BLOB_BASE}/${m.source.path}#L${m.source.line}`
    const shortSrc = formatShortSourceLabel(m.source, primaryPath)
    const modBadges = parsed.modifiers
      .filter((kw) => ['static', 'const', 'readonly', 'required', 'abstract', 'virtual', 'override'].includes(kw))
      .map((kw) => `<span class="rl-api-badge">${escHtml(kw)}</span>`)
      .join('')
    const nameCell = `<code>${escHtml(parsed.name || m.name)}</code>${modBadges} <a class="rl-api-src-inline" href="${mSrc}" target="_blank" rel="noreferrer">${escHtml(shortSrc)}</a>`

    let typeCell = linkTypeExpression(parsed.type, linkResolver)
    const typeExtras = []
    if (parsed.accessors) typeExtras.push(`{ ${parsed.accessors} }`)
    if (kind === 'field' && parsed.modifiers.includes('const') && parsed.defaultValue && parsed.defaultValue.length <= 36) {
      typeExtras.push(`= ${parsed.defaultValue}`)
    }
    if (typeExtras.length > 0) {
      typeCell += `<br><span class="rl-api-type-extra">${escHtml(typeExtras.join(' '))}</span>`
    }

    const parts = []
    const summary = renderBilingualDoc(m.doc.summary, lang, linkResolver)
    if (summary) parts.push(summary)
    if (m.doc.remarks && pickDoc(m.doc.remarks, lang)) {
      const rem = renderBilingualDoc(m.doc.remarks, lang, linkResolver).replace(/\n\n/g, ' ')
      parts.push(isZh ? `**说明：** ${rem}` : `**Remarks:** ${rem}`)
    }
    if (m.doc.exceptions?.length > 0) {
      const exs = m.doc.exceptions
        .map((ex) => {
          const d = renderBilingualDoc(ex.doc, lang, linkResolver)
          return d ? `\`${ex.type}\`（${d}）` : `\`${ex.type}\``
        })
        .join('；')
      parts.push(isZh ? `**异常：** ${exs}` : `**Throws:** ${exs}`)
    }
    const descCell = escMdTable(parts.join(' ')) || '—'
    out.push(`| ${nameCell} | ${typeCell} | ${descCell} |`)
  }

  out.push('')
  out.push('</div>')
  out.push('')
  return out
}

function renderModuleMarkdown(mod, lang, makeLinkResolver) {
  const isZh = lang === 'zh'
  const meta = isZh ? mod.meta.zh : mod.meta.en
  const lines = []

  lines.push('---')
  lines.push(`title: "${meta.title.replace(/"/g, '\\"')}"`)
  lines.push(`description: "${meta.desc.replace(/"/g, '\\"')}"`)
  lines.push('aside: false')
  lines.push('editLink: false')
  lines.push('---')
  lines.push('')
  lines.push(`# ${meta.title}`)
  lines.push('')
  lines.push(meta.desc)
  lines.push('')
  lines.push(isZh ? '## 类型总览' : '## Types')
  lines.push('')
  lines.push('<div class="rl-api-types">')
  lines.push('')
  lines.push(
    isZh
      ? '| 类型 | 种类 | 说明 |'
      : '| Type | Kind | Summary |',
  )
  lines.push('| :--- | :--- | :--- |')

  for (const t of mod.types) {
    const anchor = slugifyAnchor(t.name)
    const firstPara = (pickDoc(t.doc.summary, lang) || '').split('\n\n')[0]
    const summary = escMdTable(firstPara) || '—'
    lines.push(`| [\`${t.name}\`](#${anchor}) | \`${t.kind}\` | ${summary} |`)
  }
  lines.push('')
  lines.push('</div>')
  lines.push('')

  for (const t of mod.types) {
    const linkResolver = makeLinkResolver(t.namespace, lang)
    const anchor = slugifyAnchor(t.name)
    const primaryPath = t.sources[0]?.path || ''
    lines.push(`## ${escHtml(t.name)} {#${anchor}}`)
    lines.push('')

    const sourceLinks = t.sources
      .map(
        (s) =>
          `<a class="rl-api-type-src" href="${GITHUB_REPO_BLOB_BASE}/${s.path}#L${s.line}" target="_blank" rel="noreferrer">${escHtml(s.path)}#L${s.line} ↗</a>`,
      )
      .join('<span class="rl-api-dot">·</span>')

    lines.push(
      `<div class="rl-api-type-meta"><span class="rl-api-kind-badge">${escHtml(t.kind)}</span><code class="rl-api-ns">${escHtml(t.namespace)}</code><span class="rl-api-type-srcs">${sourceLinks}</span></div>`,
    )
    lines.push('')

    const summary = renderBilingualDoc(t.doc.summary, lang, linkResolver)
    if (summary) {
      lines.push(summary)
      lines.push('')
    }

    const remarks = renderBilingualDoc(t.doc.remarks, lang, linkResolver)
    if (remarks) {
      lines.push(isZh ? `**说明：** ${remarks}` : `**Remarks:** ${remarks}`)
      lines.push('')
    }

    if (t.doc.typeParams?.length > 0) {
      lines.push(isZh ? '**类型参数：**' : '**Type Parameters:**')
      for (const tp of t.doc.typeParams) {
        const desc = renderBilingualDoc(tp.doc, lang, linkResolver)
        if (desc) lines.push(`- \`${tp.name}\` — ${desc}`)
      }
      lines.push('')
    }

    lines.push('<div class="rl-api-type-sig">')
    lines.push('')
    lines.push('```csharp')
    lines.push(formatCSharpSignature(t.signature))
    lines.push('```')
    lines.push('')
    lines.push('</div>')
    lines.push('')

    if (t.kind === 'enum' && t.enumValues.length > 0) {
      lines.push(isZh ? '### 枚举值' : '### Enum Values')
      lines.push('')
      lines.push('<div class="rl-api-enum">')
      lines.push('')
      lines.push(isZh ? '| 名称 | 值 | 说明 |' : '| Name | Value | Summary |')
      lines.push('| :--- | :--- | :--- |')
      for (const ev of t.enumValues) {
        const valStr = ev.value ? `\`${escMdTable(ev.value)}\`` : '—'
        const desc = escMdTable(renderBilingualDoc(ev.doc.summary, lang, linkResolver)) || '—'
        lines.push(`| \`${ev.name}\` | ${valStr} | ${desc} |`)
      }
      lines.push('')
      lines.push('</div>')
      lines.push('')
    }

    const groups = [
      { key: 'constructor', en: 'Constructors', zh: '构造函数', table: false },
      { key: 'field', en: 'Constants & Fields', zh: '常量与字段', table: true },
      { key: 'property', en: 'Properties', zh: '属性', table: true },
      { key: 'event', en: 'Events', zh: '事件', table: true },
      { key: 'method', en: 'Methods', zh: '方法', table: false },
      { key: 'nested', en: 'Nested Types', zh: '嵌套类型', table: false },
    ]

    for (const g of groups) {
      const items = t.members.filter((m) => m.kind === g.key)
      if (items.length === 0) continue

      lines.push(`### ${isZh ? g.zh : g.en}`)
      lines.push('')

      if (g.table) {
        const simpleItems = items.filter((m) => !/\bthis\s*\[/.test(m.signature) && !(m.doc.params?.length > 0))
        const complexItems = items.filter((m) => /\bthis\s*\[/.test(m.signature) || m.doc.params?.length > 0)

        if (simpleItems.length > 0) {
          lines.push(...renderSimpleMemberTable(simpleItems, g.key, lang, linkResolver, primaryPath))
        }
        for (const m of complexItems) {
          lines.push(...renderMemberCard(m, lang, linkResolver, primaryPath))
        }
      } else {
        for (const m of items) {
          lines.push(...renderMemberCard(m, lang, linkResolver, primaryPath))
        }
      }
    }
  }

  return `${lines.join('\n').trim()}\n`
}

async function main() {
  const csFiles = await collectCsFiles(srcRoot)
  const mergedMap = new Map()

  for (const file of csFiles) {
    const relPath = relative(repoRoot, file).replace(/\\/g, '/')
    const content = await readFile(file, 'utf8')
    const parsed = parseCsFile(content, relPath)

    for (const t of parsed) {
      if (!t.namespace || /(?:^|\.)Internal(?:\.|$)/.test(t.namespace)) continue
      const key = `${t.namespace}::${t.name}`
      if (!mergedMap.has(key)) {
        mergedMap.set(key, t)
      } else {
        const existing = mergedMap.get(key)
        existing.sources.push(...t.sources)
        existing.members.push(...t.members)
        existing.enumValues.push(...t.enumValues)
        if (!existing.doc.summary.en && t.doc.summary.en) existing.doc.summary.en = t.doc.summary.en
        if (!existing.doc.summary.zh && t.doc.summary.zh) existing.doc.summary.zh = t.doc.summary.zh
        if (!existing.doc.remarks.en && t.doc.remarks.en) existing.doc.remarks.en = t.doc.remarks.en
        if (!existing.doc.remarks.zh && t.doc.remarks.zh) existing.doc.remarks.zh = t.doc.remarks.zh
      }
    }
  }

  // Resolve <inheritdoc /> and <inheritdoc cref="..." /> across parsed public types
  const typesByShortName = new Map()
  const typesByFullName = new Map()
  for (const t of mergedMap.values()) {
    typesByFullName.set(`${t.namespace}.${t.name}`, t)
    typesByShortName.set(t.name, t)
  }

  for (const t of mergedMap.values()) {
    if (!t.doc.summary.en && !t.doc.summary.zh && t.doc.inheritCref) {
      let target = null
      if (t.doc.inheritCref === '__base__') {
        const baseMatch = t.signature.match(/:\s*([A-Za-z_][A-Za-z0-9_.]*)/)
        if (baseMatch) {
          const baseName = baseMatch[1]
          target = typesByFullName.get(`${t.namespace}.${baseName}`) || typesByFullName.get(baseName) || typesByShortName.get(baseName)
        }
      } else {
        const cleanCref = t.doc.inheritCref.replace(/^[A-Z]:/, '')
        target = typesByFullName.get(`${t.namespace}.${cleanCref}`) || typesByFullName.get(cleanCref) || typesByShortName.get(cleanCref)
      }
      if (target && (target.doc.summary.en || target.doc.summary.zh)) {
        t.doc.summary = { ...target.doc.summary }
      }
    }
  }

  // Group into modules
  const moduleGroups = new Map()
  for (const t of mergedMap.values()) {
    const modKey = getModuleKey(t.namespace)
    if (!moduleGroups.has(modKey)) {
      moduleGroups.set(modKey, { key: modKey, meta: getModuleMeta(modKey), types: [] })
    }
    moduleGroups.get(modKey).types.push(t)
  }

  const sortedModules = [...moduleGroups.values()].sort(
    (a, b) => a.meta.order - b.meta.order || a.key.localeCompare(b.key),
  )

  for (const mod of sortedModules) {
    mod.types.sort((a, b) => a.name.localeCompare(b.name))
    for (const t of mod.types) {
      t.members.sort((a, b) => a.name.localeCompare(b.name))
    }
  }

  // Clean and regenerate module docs
  await rm(enModulesDir, { recursive: true, force: true })
  await rm(zhModulesDir, { recursive: true, force: true })
  await mkdir(enModulesDir, { recursive: true })
  await mkdir(zhModulesDir, { recursive: true })
  await mkdir(dirname(generatedJsonPath), { recursive: true })

  let totalTypes = 0
  let totalMembers = 0
  let typesWithEn = 0
  let typesWithZh = 0
  let membersWithEn = 0
  let membersWithZh = 0
  const missingSummaryTypes = []

  const indexModules = []
  const flatTypes = []

  // Build lookup tables for <see cref="..." /> cross-linking and member <inheritdoc />
  const typeLinkByFull = new Map()
  const typeLinkByShort = new Map()
  for (const mod of sortedModules) {
    for (const t of mod.types) {
      const info = { slug: mod.meta.slug, anchor: slugifyAnchor(t.name) }
      const bareName = t.name.replace(/<.*$/, '')
      typeLinkByFull.set(`${t.namespace}.${t.name}`, info)
      typeLinkByFull.set(`${t.namespace}.${bareName}`, info)
      if (!typeLinkByShort.has(t.name)) typeLinkByShort.set(t.name, info)
      if (!typeLinkByShort.has(bareName)) typeLinkByShort.set(bareName, info)
    }
  }

  // Member-level <inheritdoc /> resolution from base/interface types
  for (const t of mergedMap.values()) {
    const baseMatch = t.signature.match(/:\s*([^\n]+)/)
    const baseCandidates = baseMatch
      ? baseMatch[1]
          .split(',')
          .map((s) => s.trim().replace(/<.*$/, ''))
          .map((b) => typesByFullName.get(`${t.namespace}.${b}`) || typesByFullName.get(b) || typesByShortName.get(b))
          .filter(Boolean)
      : []

    for (const m of t.members) {
      if (!m.doc.summary.en && !m.doc.summary.zh && m.doc.inheritCref) {
        let donor = null
        if (m.doc.inheritCref !== '__base__') {
          const clean = m.doc.inheritCref.replace(/^[A-Z]:/, '').replace(/\(.*$/, '')
          const lastDot = clean.lastIndexOf('.')
          if (lastDot > 0) {
            const ownerName = clean.slice(0, lastDot)
            const memName = clean.slice(lastDot + 1)
            const ownerType =
              typesByFullName.get(`${t.namespace}.${ownerName}`) ||
              typesByFullName.get(ownerName) ||
              typesByShortName.get(ownerName)
            donor = ownerType?.members.find((cand) => cand.name === memName)
          }
        }
        if (!donor) {
          for (const baseType of baseCandidates) {
            donor = baseType.members.find((cand) => cand.name === m.name && (cand.doc.summary.en || cand.doc.summary.zh))
            if (donor) break
          }
        }
        if (donor) {
          m.doc = {
            ...m.doc,
            summary: { ...donor.doc.summary },
            returns: m.doc.returns.en || m.doc.returns.zh ? m.doc.returns : { ...donor.doc.returns },
            params: m.doc.params.length ? m.doc.params : donor.doc.params,
          }
        }
      }
    }
  }

  const makeLinkResolver = (currentNamespace, lang) => {
    const prefix = lang === 'zh' ? '/zh-cn' : ''
    return (cref, label) => {
      const clean = cref.replace(/\(.*$/, '')
      const bare = clean.replace(/<.*$/, '')
      const hit =
        typeLinkByFull.get(`${currentNamespace}.${clean}`) ||
        typeLinkByFull.get(`${currentNamespace}.${bare}`) ||
        typeLinkByFull.get(clean) ||
        typeLinkByFull.get(bare) ||
        typeLinkByShort.get(clean) ||
        typeLinkByShort.get(bare)
      if (!hit) return `\`${label}\``
      return `[\`${label}\`](${prefix}/api/modules/${hit.slug}#${hit.anchor})`
    }
  }

  for (const mod of sortedModules) {
    await writeFile(resolve(enModulesDir, `${mod.meta.slug}.md`), renderModuleMarkdown(mod, 'en', makeLinkResolver), 'utf8')
    await writeFile(resolve(zhModulesDir, `${mod.meta.slug}.md`), renderModuleMarkdown(mod, 'zh', makeLinkResolver), 'utf8')

    indexModules.push({
      key: mod.key,
      slug: mod.meta.slug,
      order: mod.meta.order,
      en: mod.meta.en,
      zh: mod.meta.zh,
      typeCount: mod.types.length,
      memberCount: mod.types.reduce((acc, t) => acc + t.members.length + t.enumValues.length, 0),
    })

    for (const t of mod.types) {
      totalTypes++
      if (t.doc.summary.en) typesWithEn++
      if (t.doc.summary.zh) typesWithZh++
      if (!t.doc.summary.en && !t.doc.summary.zh) {
        missingSummaryTypes.push(`${t.namespace}.${t.name} (${t.sources[0]?.path})`)
      }

      for (const m of t.members) {
        totalMembers++
        if (m.doc.summary.en) membersWithEn++
        if (m.doc.summary.zh) membersWithZh++
      }

      flatTypes.push({
        name: t.name,
        namespace: t.namespace,
        moduleSlug: mod.meta.slug,
        moduleKey: mod.key,
        kind: t.kind,
        anchor: slugifyAnchor(t.name),
        memberCount: t.members.length + t.enumValues.length,
        en: t.doc.summary.en || '',
        zh: t.doc.summary.zh || t.doc.summary.en || '',
        source: t.sources[0],
      })
    }
  }

  const apiIndex = {
    generatedAt: new Date().toISOString(),
    stats: {
      scannedFiles: csFiles.length,
      moduleCount: sortedModules.length,
      typeCount: totalTypes,
      memberCount: totalMembers,
      typesWithEn,
      typesWithZh,
      membersWithEn,
      membersWithZh,
      missingSummaryTypesCount: missingSummaryTypes.length,
    },
    modules: indexModules,
    types: flatTypes,
  }

  const sidebarGroups = [
    {
      id: 'core',
      en: 'Core & Runtime',
      zh: '核心与运行时',
      slugs: ['core', 'patching', 'compat', 'interop', 'runtime-input', 'utils'],
    },
    {
      id: 'gameplay',
      en: 'Content & Gameplay',
      zh: '内容、卡牌与玩法',
      slugs: ['content', 'scaffolding', 'cards', 'card-piles', 'card-tags', 'keywords', 'combat', 'relics', 'models', 'timeline', 'unlocks'],
    },
    {
      id: 'media',
      en: 'Localization & Audio',
      zh: '本地化与音频',
      slugs: ['localization', 'audio'],
    },
    {
      id: 'ui',
      en: 'UI & Settings',
      zh: '界面、设置与交互',
      slugs: ['settings', 'ui', 'top-bar', 'screens', 'interactions', 'search'],
    },
    {
      id: 'data',
      en: 'Persistence & Networking',
      zh: '持久化与联机',
      slugs: ['data', 'saves', 'run-data', 'run-rngs', 'networking'],
    },
    {
      id: 'ops',
      en: 'Diagnostics & Ops',
      zh: '诊断、遥测与更新',
      slugs: ['diagnostics', 'telemetry', 'updates'],
    },
  ]

  const buildGroupedSidebar = (lang) => {
    const prefix = lang === 'zh' ? '/zh-cn' : ''
    const bySlug = new Map(indexModules.map((m) => [m.slug, m]))
    const assigned = new Set()
    const groups = []

    for (const g of sidebarGroups) {
      const items = []
      for (const slug of g.slugs) {
        const mod = bySlug.get(slug)
        if (!mod) continue
        assigned.add(slug)
        items.push({ text: mod[lang].title, link: `${prefix}/api/modules/${mod.slug}` })
      }
      if (items.length > 0) {
        groups.push({ text: g[lang], collapsed: true, items })
      }
    }

    const leftover = indexModules.filter((m) => !assigned.has(m.slug))
    if (leftover.length > 0) {
      groups.push({
        text: lang === 'zh' ? '其他模块' : 'Other Modules',
        collapsed: true,
        items: leftover.map((m) => ({ text: m[lang].title, link: `${prefix}/api/modules/${m.slug}` })),
      })
    }

    return groups
  }

  await writeFile(generatedJsonPath, `${JSON.stringify(apiIndex, null, 2)}\n`, 'utf8')
  const sidebarData = {
    en: buildGroupedSidebar('en'),
    zh: buildGroupedSidebar('zh'),
  }
  await writeFile(generatedSidebarPath, `${JSON.stringify(sidebarData, null, 2)}\n`, 'utf8')

  console.log(
    `[api-gen] Scanned ${csFiles.length} .cs files -> ${sortedModules.length} modules, ${totalTypes} public types (${typesWithEn} EN / ${typesWithZh} ZH docs), ${totalMembers} public members (${membersWithEn} EN / ${membersWithZh} ZH docs). Missing type summary: ${missingSummaryTypes.length}.`,
  )
}

main().catch((err) => {
  console.error('[api-gen] Failed:', err)
  process.exit(1)
})
