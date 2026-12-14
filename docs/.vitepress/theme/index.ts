import type { Theme } from 'vitepress'
import DefaultTheme from 'vitepress/theme'
import 'virtual:group-icons.css'
import ApiExplorer from './ApiExplorer.vue'
import CompatTable from './CompatTable.vue'
import FileTree from './FileTree.vue'
import Layout from './Layout.vue'
import './style.css'

export default {
  extends: DefaultTheme,
  Layout,
  enhanceApp({ app }) {
    app.component('ApiExplorer', ApiExplorer)
    app.component('CompatTable', CompatTable)
    app.component('FileTree', FileTree)
  },
} satisfies Theme
