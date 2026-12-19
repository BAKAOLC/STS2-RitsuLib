import { existsSync, readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vitepress'
import { groupIconMdPlugin, groupIconVitePlugin } from 'vitepress-plugin-group-icons'

const dir = fileURLToPath(new URL('.', import.meta.url))
const sidebarPath = resolve(dir, 'generated', 'api-sidebar.json')
const apiSidebar = existsSync(sidebarPath)
  ? JSON.parse(readFileSync(sidebarPath, 'utf8'))
  : { en: [], zh: [] }

export default defineConfig({
  title: 'RitsuLib',
  description: 'Modding framework and API reference for Slay the Spire 2.',
  outDir: './dist',
  cleanUrls: true,
  lastUpdated: false,
  head: [
    ['link', { rel: 'icon', type: 'image/png', href: '/favicon.png' }],
  ],
  markdown: {
    theme: {
      light: 'github-light',
      dark: 'github-dark',
    },
    config(md) {
      md.use(groupIconMdPlugin)
    },
  },
  vite: {
    plugins: [
      groupIconVitePlugin({
        customIcon: {
          cs: 'vscode-icons:file-type-csharp2',
          csharp: 'vscode-icons:file-type-csharp2',
          csproj: 'vscode-icons:file-type-csproj',
          props: 'vscode-icons:file-type-xml',
          targets: 'vscode-icons:file-type-xml',
          xml: 'vscode-icons:file-type-xml',
          json: 'vscode-icons:file-type-light-json',
          powershell: 'vscode-icons:file-type-powershell',
          ps1: 'vscode-icons:file-type-powershell',
        },
      }),
    ],
  },
  themeConfig: {
    logo: '/ritsulib-icon.png',
    siteTitle: 'RitsuLib',
    search: {
      provider: 'local',
    },
    socialLinks: [
      { icon: 'github', link: 'https://github.com/BAKAOLC/STS2-RitsuLib' },
    ],
    editLink: {
      pattern: 'https://github.com/BAKAOLC/STS2-RitsuLib/edit/main/docs/:path',
    },
  },
  locales: {
    root: {
      label: 'English',
      lang: 'en',
      themeConfig: {
        nav: [
          { text: 'Guides', link: '/guide/getting-started', activeMatch: '/guide/' },
          { text: 'API', link: '/api/', activeMatch: '/api/' },
          { text: 'Stats', link: 'https://ritsulib-stats.ritsukage.com/' },
          { text: 'Support', link: '/support' },
        ],
        sidebar: {
          '/guide/': [
            {
              text: 'Getting Started',
              collapsed: true,
              items: [
                { text: 'Overview', link: '/guide/' },
                { text: 'Getting Started', link: '/guide/getting-started' },
                { text: 'Architecture & Concepts', link: '/guide/framework-design' },
                { text: 'Diagnostics & Compatibility', link: '/guide/diagnostics-and-compatibility' },
                { text: 'Update Checks', link: '/guide/update-checks' },
              ],
            },
            {
              text: 'Content & Gameplay',
              collapsed: true,
              items: [
                { text: 'Content Authoring Toolkit', link: '/guide/content-authoring-toolkit' },
                { text: 'Content Packs & Registries', link: '/guide/content-packs-and-registries' },
                { text: 'Characters & Scaffolding', link: '/guide/character-and-unlock-scaffolding' },
                { text: 'Cards, DynamicVars & Piles', link: '/guide/card-dynamic-var-toolkit' },
                { text: 'Custom Events', link: '/guide/custom-events' },
                { text: 'Timeline & Unlocks', link: '/guide/timeline-and-unlocks' },
                { text: 'Combat & Secondary Resources', link: '/guide/secondary-resources' },
              ],
            },
            {
              text: 'Assets, Scenes & Audio',
              collapsed: true,
              items: [
                { text: 'Asset Profiles & Fallbacks', link: '/guide/asset-profiles-and-fallbacks' },
                { text: 'Godot Scene Authoring', link: '/guide/godot-scene-authoring' },
                { text: 'Creature Visuals & Animation', link: '/guide/creature-visuals-and-animation' },
                { text: 'FMOD & Audio', link: '/guide/fmod-and-audio' },
              ],
            },
            {
              text: 'Runtime, Patching & Localization',
              collapsed: true,
              items: [
                { text: 'Lifecycle Events', link: '/guide/lifecycle-events' },
                { text: 'Harmony Patching', link: '/guide/patching-guide' },
                { text: 'Scoped Persistence', link: '/guide/persistence-guide' },
                { text: 'Multiplayer Net Checksums', link: '/guide/net-checksums' },
                { text: 'Localization & Keywords', link: '/guide/localization-and-keywords' },
                { text: 'SmartFormat Placeholders', link: '/guide/loc-string-placeholder-resolution' },
              ],
            },
            {
              text: 'UI, Settings & Operations',
              collapsed: true,
              items: [
                { text: 'Mod Settings & BaseLib', link: '/guide/mod-settings' },
                { text: 'Shell & Themes', link: '/guide/shell-theme' },
                { text: 'Debug Console & Log Viewer', link: '/guide/debug-log-viewer' },
                { text: 'Telemetry & Public Stats', link: '/guide/telemetry-backend' },
              ],
            },
          ],
          '/api/': [
            { text: 'API Index', link: '/api/' },
            ...apiSidebar.en,
          ],
        },
        footer: {
          message: 'Released under the MIT License.',
          copyright: 'RitsuLib · Slay the Spire 2 Modding Framework',
        },
      },
    },
    'zh-cn': {
      label: '简体中文',
      lang: 'zh-CN',
      link: '/zh-cn/',
      themeConfig: {
        nav: [
          { text: '指南', link: '/zh-cn/guide/getting-started', activeMatch: '/zh-cn/guide/' },
          { text: 'API 参考', link: '/zh-cn/api/', activeMatch: '/zh-cn/api/' },
          { text: '遥测统计', link: 'https://ritsulib-stats.ritsukage.com/' },
          { text: '赞助支持', link: '/zh-cn/support' },
        ],
        sidebar: {
          '/zh-cn/guide/': [
            {
              text: '入门与核心',
              collapsed: true,
              items: [
                { text: '文档总览', link: '/zh-cn/guide/' },
                { text: '快速入门', link: '/zh-cn/guide/getting-started' },
                { text: '框架架构与术语', link: '/zh-cn/guide/framework-design' },
                { text: '诊断与版本兼容', link: '/zh-cn/guide/diagnostics-and-compatibility' },
                { text: '更新检查', link: '/zh-cn/guide/update-checks' },
              ],
            },
            {
              text: '内容与玩法',
              collapsed: true,
              items: [
                { text: '内容编写工具链', link: '/zh-cn/guide/content-authoring-toolkit' },
                { text: '内容包与注册表', link: '/zh-cn/guide/content-packs-and-registries' },
                { text: '角色与解锁脚手架', link: '/zh-cn/guide/character-and-unlock-scaffolding' },
                { text: '卡牌、动态变量与牌堆', link: '/zh-cn/guide/card-dynamic-var-toolkit' },
                { text: '自定义事件', link: '/zh-cn/guide/custom-events' },
                { text: '时间线与解锁', link: '/zh-cn/guide/timeline-and-unlocks' },
                { text: '战斗扩展与次级资源', link: '/zh-cn/guide/secondary-resources' },
              ],
            },
            {
              text: '视听与场景资源',
              collapsed: true,
              items: [
                { text: '资源配置与回退', link: '/zh-cn/guide/asset-profiles-and-fallbacks' },
                { text: 'Godot 场景编写', link: '/zh-cn/guide/godot-scene-authoring' },
                { text: '角色视觉与动画', link: '/zh-cn/guide/creature-visuals-and-animation' },
                { text: 'FMOD 与音频', link: '/zh-cn/guide/fmod-and-audio' },
              ],
            },
            {
              text: '运行时、补丁与本地化',
              collapsed: true,
              items: [
                { text: '生命周期事件', link: '/zh-cn/guide/lifecycle-events' },
                { text: 'Harmony 补丁指南', link: '/zh-cn/guide/patching-guide' },
                { text: '数据持久化', link: '/zh-cn/guide/persistence-guide' },
                { text: '联机自定义校验和', link: '/zh-cn/guide/net-checksums' },
                { text: '本地化与关键词', link: '/zh-cn/guide/localization-and-keywords' },
                { text: 'SmartFormat 占位符', link: '/zh-cn/guide/loc-string-placeholder-resolution' },
              ],
            },
            {
              text: '界面、设置与运维',
              collapsed: true,
              items: [
                { text: '模组设置与 BaseLib', link: '/zh-cn/guide/mod-settings' },
                { text: 'UI 壳层与主题', link: '/zh-cn/guide/shell-theme' },
                { text: '调试控制台与日志查看器', link: '/zh-cn/guide/debug-log-viewer' },
                { text: '遥测与公开看板', link: '/zh-cn/guide/telemetry-backend' },
              ],
            },
          ],
          '/zh-cn/api/': [
            { text: 'API 索引', link: '/zh-cn/api/' },
            ...apiSidebar.zh,
          ],
        },
        outline: {
          label: '本页目录',
        },
        docFooter: {
          prev: '上一页',
          next: '下一页',
        },
        editLink: {
          pattern: 'https://github.com/BAKAOLC/STS2-RitsuLib/edit/main/docs/:path',
          text: '在 GitHub 上编辑此页',
        },
        returnToTopLabel: '回到顶部',
        sidebarMenuLabel: '目录',
        darkModeSwitchLabel: '主题',
        footer: {
          message: '基于 MIT 协议开源。',
          copyright: 'RitsuLib ·《杀戮尖塔 2》模组开发框架',
        },
      },
    },
  },
})
