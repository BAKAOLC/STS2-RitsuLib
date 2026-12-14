<script setup lang="ts">
import { computed, ref } from 'vue'
import apiIndex from '../generated/api-index.json'

const props = defineProps<{ lang?: 'en' | 'zh' }>()
const isZh = computed(() => props.lang === 'zh')
const prefix = computed(() => (isZh.value ? '/zh-cn' : ''))

const query = ref('')
const selectedModule = ref('all')
const selectedKind = ref('all')

const kinds = ['all', 'class', 'record', 'interface', 'struct', 'enum', 'delegate']
const modules = apiIndex.modules
const types = apiIndex.types

const isFiltering = computed(
  () => query.value.trim().length > 0 || selectedModule.value !== 'all' || selectedKind.value !== 'all',
)

const filtered = computed(() => {
  const q = query.value.trim().toLowerCase()
  return types.filter((t) => {
    if (selectedModule.value !== 'all' && t.moduleSlug !== selectedModule.value) return false
    if (selectedKind.value !== 'all' && !t.kind.includes(selectedKind.value)) return false
    if (!q) return true
    const desc = (isZh.value ? t.zh : t.en).toLowerCase()
    return (
      t.name.toLowerCase().includes(q) ||
      t.namespace.toLowerCase().includes(q) ||
      desc.includes(q)
    )
  })
})

const shown = computed(() => filtered.value.slice(0, 150))
</script>

<template>
  <div class="api-explorer">
    <div class="api-controls">
      <input
        v-model="query"
        type="search"
        class="api-search"
        :placeholder="isZh ? '搜索类型名、命名空间或说明（如 ModKeywordRegistry）...' : 'Filter by type, namespace, or summary...'"
      />
      <select v-model="selectedModule" class="api-select" :aria-label="isZh ? '筛选模块' : 'Filter module'">
        <option value="all">{{ isZh ? `全部模块 (${modules.length})` : `All Modules (${modules.length})` }}</option>
        <option v-for="m in modules" :key="m.slug" :value="m.slug">
          {{ isZh ? `${m.zh.title} (${m.typeCount})` : `${m.en.title} (${m.typeCount})` }}
        </option>
      </select>
    </div>

    <div class="api-kinds">
      <button
        v-for="k in kinds"
        :key="k"
        type="button"
        class="api-kind-btn"
        :class="{ active: selectedKind === k }"
        @click="selectedKind = k"
      >
        {{ k === 'all' ? (isZh ? '全部' : 'All') : k }}
      </button>
      <span v-if="isFiltering" class="api-count">
        {{
          isZh
            ? `匹配 ${filtered.length} 项${filtered.length > 150 ? '（显示前 150 项）' : ''}`
            : `${filtered.length} matches${filtered.length > 150 ? ' (showing first 150)' : ''}`
        }}
      </span>
    </div>

    <div v-if="isFiltering" class="api-table-wrap">
      <table>
        <thead>
          <tr>
            <th>{{ isZh ? '类型' : 'Type' }}</th>
            <th>{{ isZh ? '种类' : 'Kind' }}</th>
            <th>{{ isZh ? '命名空间' : 'Namespace' }}</th>
            <th>{{ isZh ? '说明' : 'Summary' }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="shown.length === 0">
            <td colspan="4">{{ isZh ? '没有匹配的公开类型。' : 'No matching public types.' }}</td>
          </tr>
          <tr v-for="t in shown" :key="`${t.namespace}.${t.name}`">
            <td>
              <a :href="`${prefix}/api/modules/${t.moduleSlug}#${t.anchor}`">
                <code>{{ t.name }}</code>
              </a>
            </td>
            <td><code>{{ t.kind }}</code></td>
            <td><code>{{ t.namespace }}</code></td>
            <td>{{ (isZh ? t.zh : t.en) || '—' }}</td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-else class="api-module-grid">
      <a
        v-for="m in modules"
        :key="m.slug"
        class="api-mod-card"
        :href="`${prefix}/api/modules/${m.slug}`"
      >
        <div class="api-mod-head">
          <span class="api-mod-ns">{{ m.key }}</span>
          <span class="api-mod-count">{{ m.typeCount }}</span>
        </div>
        <div class="api-mod-title">{{ isZh ? m.zh.title : m.en.title }}</div>
        <div class="api-mod-desc">{{ isZh ? m.zh.desc : m.en.desc }}</div>
      </a>
    </div>
  </div>
</template>

<style scoped>
.api-explorer {
  margin-top: 1.25rem;
}

.api-controls {
  display: grid;
  grid-template-columns: 1fr 220px;
  gap: 0.75rem;
  margin-bottom: 0.75rem;
}

@media (max-width: 640px) {
  .api-controls {
    grid-template-columns: 1fr;
  }
}

.api-search,
.api-select {
  width: 100%;
  padding: 0.5rem 0.75rem;
  border-radius: 8px;
  border: 1px solid var(--vp-c-divider);
  background-color: var(--vp-c-bg-soft);
  color: var(--vp-c-text-1);
  font-size: 0.9rem;
}

.api-search:focus,
.api-select:focus {
  outline: none;
  border-color: var(--vp-c-brand-1);
}

.api-kinds {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.4rem;
  margin-bottom: 1.25rem;
}

.api-kind-btn {
  padding: 0.24rem 0.6rem;
  border-radius: 6px;
  border: 1px solid var(--vp-c-divider);
  background-color: var(--vp-c-bg-soft);
  color: var(--vp-c-text-2);
  font-size: 0.8rem;
  font-family: var(--vp-font-family-mono);
  cursor: pointer;
}

.api-kind-btn:hover {
  color: var(--vp-c-text-1);
  border-color: var(--vp-c-brand-1);
}

.api-kind-btn.active {
  background-color: var(--vp-c-brand-soft);
  border-color: var(--vp-c-brand-1);
  color: var(--vp-c-brand-1);
  font-weight: 600;
}

.api-count {
  margin-left: auto;
  font-size: 0.84rem;
  color: var(--vp-c-text-2);
}

.api-module-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
  gap: 0.9rem;
}

.api-mod-card {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
  padding: 1rem 1.1rem;
  border-radius: 10px;
  border: 1px solid var(--vp-c-divider);
  background-color: var(--vp-c-bg-soft);
  text-decoration: none !important;
  color: inherit !important;
  transition: border-color 0.2s;
}

.api-mod-card:hover {
  border-color: var(--vp-c-brand-1);
}

.api-mod-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  font-family: var(--vp-font-family-mono);
  font-size: 0.76rem;
  color: var(--vp-c-text-3);
}

.api-mod-count {
  padding: 0.05rem 0.45rem;
  border-radius: 999px;
  background-color: var(--vp-c-default-soft);
  color: var(--vp-c-text-2);
}

.api-mod-title {
  font-size: 0.96rem;
  font-weight: 600;
  color: var(--vp-c-text-1);
}

.api-mod-desc {
  font-size: 0.84rem;
  line-height: 1.5;
  color: var(--vp-c-text-2);
}

.api-table-wrap {
  overflow-x: auto;
}
</style>
