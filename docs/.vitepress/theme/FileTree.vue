<script setup lang="ts">
import { computed } from 'vue'
import { Icon } from '@iconify/vue'
import { TreeItem, TreeRoot } from 'reka-ui'

interface TreeNode {
  id: string
  title: string
  icon: string
  isDir: boolean
  description?: string
  highlight?: boolean
  children?: TreeNode[]
}

const props = defineProps<{
  title?: string
  lines: string[]
}>()

function iconForFile(name: string): string {
  const lower = name.toLowerCase()
  if (/\.(json|jsonc|manifest|schema)$/.test(lower)) return 'mdi:code-json'
  if (/\.(dll|pck|rpak|zip|bank|nupkg)$/.test(lower)) return 'mdi:cube-outline'
  if (/\.(cs|props|targets|csproj|xml|tscn|tres|gd|shader|gdshader)$/.test(lower)) return 'mdi:file-code-outline'
  if (/\.(png|jpg|jpeg|webp|svg|ico)$/.test(lower)) return 'mdi:image-outline'
  if (/\.(ogg|wav|mp3|flac)$/.test(lower)) return 'mdi:music'
  return 'mdi:file-document-outline'
}

const parsed = computed(() => {
  const roots: TreeNode[] = []
  const expandedKeys: string[] = []
  const stack: Array<{ depth: number; node: TreeNode }> = []

  props.lines.forEach((raw, idx) => {
    const m = raw.match(/^(\s*)-\s+(.*)$/)
    const indent = m ? m[1].length : 0
    const depth = Math.floor(indent / 2)
    let rest = (m ? m[2] : raw).trim()
    let description = ''
    const hashIdx = rest.indexOf(' #')
    if (hashIdx >= 0) {
      description = rest.slice(hashIdx + 2).trim()
      rest = rest.slice(0, hashIdx).trim()
    }
    const highlight = /^\*\*.*\*\*$/.test(rest)
    const rawName = highlight ? rest.slice(2, -2) : rest
    const isDir = rawName.endsWith('/')
    const name = isDir ? rawName.slice(0, -1) : rawName
    if (!name) return

    const id = `${idx}-${depth}-${name}`
    const node: TreeNode = {
      id,
      title: isDir ? `${name}/` : name,
      icon: isDir ? 'mdi:folder' : iconForFile(name),
      isDir,
      description: description || undefined,
      highlight,
    }
    if (isDir) expandedKeys.push(id)

    while (stack.length > 0 && stack[stack.length - 1].depth >= depth) {
      stack.pop()
    }
    if (stack.length === 0) {
      roots.push(node)
    } else {
      const parent = stack[stack.length - 1].node
      if (!parent.children) parent.children = []
      parent.children.push(node)
    }
    stack.push({ depth, node })
  })

  return { roots, expandedKeys }
})
</script>

<template>
  <TreeRoot
    v-slot="{ flattenItems }"
    class="rl-tree-root"
    :items="parsed.roots"
    :get-key="(item) => item.id"
    :default-expanded="parsed.expandedKeys"
  >
    <div v-if="title" class="rl-tree-header">{{ title }}</div>
    <TreeItem
      v-for="item in flattenItems"
      v-slot="{ isExpanded }"
      :key="item._id"
      :style="{ paddingLeft: `${0.5 + (item.level - 1) * 1.15}rem` }"
      v-bind="item.bind"
      class="rl-tree-item"
    >
      <template v-if="item.value.isDir">
        <Icon :icon="item.hasChildren && isExpanded ? 'mdi:folder-open' : 'mdi:folder'" class="rl-tree-icon" />
      </template>
      <Icon v-else :icon="item.value.icon" class="rl-tree-icon" />
      <div class="rl-tree-text">
        <span class="rl-tree-title" :class="{ 'is-strong': item.value.isDir || item.value.highlight }">
          {{ item.value.title }}
        </span>
        <span v-if="item.value.description" class="rl-tree-desc">{{ item.value.description }}</span>
      </div>
    </TreeItem>
  </TreeRoot>
</template>

<style scoped>
.rl-tree-root {
  list-style: none;
  user-select: none;
  width: 100%;
  background: var(--vp-c-bg);
  color: var(--vp-c-text-1);
  border-radius: 8px;
  border: 1px solid var(--vp-c-divider);
  box-shadow: 0 1px 3px 0 rgba(0, 0, 0, 0.1);
  padding: 0.5rem 0.65rem;
  margin: 1.25rem 0;
  font-size: 14px;
}

.rl-tree-header {
  font-weight: 600;
  font-size: 15px;
  color: var(--vp-c-text-2);
  padding: 0.25rem 0.5rem 0.65rem;
}

.rl-tree-item {
  display: flex;
  align-items: center;
  padding: 0.3rem 0.55rem;
  margin: 0.1rem 0;
  border-radius: 6px;
  outline: none;
  cursor: pointer;
  transition: background-color 0.15s;
}

.rl-tree-item:hover {
  background: var(--vp-c-default-soft);
}

.rl-tree-item:focus-visible {
  box-shadow: 0 0 0 1px var(--vp-c-brand-1);
}

.rl-tree-icon {
  width: 1rem;
  height: 1rem;
  margin-right: 0.5rem;
  flex-shrink: 0;
  color: var(--vp-c-text-2);
}

.rl-tree-text {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  flex: 1;
  min-width: 0;
}

.rl-tree-title {
  font-family: var(--vp-font-family-mono);
  font-size: 0.84rem;
  color: var(--vp-c-text-1);
}

.rl-tree-title.is-strong {
  font-weight: 600;
}

.rl-tree-desc {
  color: var(--vp-c-text-2);
  font-size: 12.5px;
  font-weight: 400;
  margin-left: auto;
  text-align: right;
  overflow-wrap: break-word;
}

@media (max-width: 720px) {
  .rl-tree-text {
    flex-direction: column;
    align-items: flex-start;
    gap: 0.1rem;
  }

  .rl-tree-desc {
    margin-left: 0;
    text-align: left;
  }
}
</style>
