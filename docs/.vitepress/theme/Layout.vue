<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vitepress'
import DefaultTheme from 'vitepress/theme'

const { Layout } = DefaultTheme
const route = useRoute()
const showHint = ref(false)
const BAR_HEIGHT = '36px'

const isZhRoute = computed(() => route.path.startsWith('/zh-cn'))
const isBannerVisible = computed(() => showHint.value && !isZhRoute.value)
const zhTarget = computed(() => {
  if (route.path === '/' || route.path === '/404' || route.path === '/404.html') return '/zh-cn/'
  return `/zh-cn${route.path.startsWith('/') ? route.path : `/${route.path}`}`
})

function syncTopOffset(visible: boolean) {
  if (typeof document === 'undefined') return
  document.documentElement.style.setProperty('--vp-layout-top-height', visible ? BAR_HEIGHT : '0px')
}

watch(isBannerVisible, syncTopOffset)

onMounted(() => {
  try {
    if (localStorage.getItem('ritsulib_zh_hint_dismissed') === '1') return
    const langs = navigator.languages?.length ? navigator.languages : [navigator.language || '']
    if (langs.some((l) => /^zh\b/i.test(String(l)))) {
      showHint.value = true
      syncTopOffset(isBannerVisible.value)
    }
  } catch {}
})

onBeforeUnmount(() => {
  syncTopOffset(false)
})

function dismiss() {
  showHint.value = false
  syncTopOffset(false)
  try {
    localStorage.setItem('ritsulib_zh_hint_dismissed', '1')
  } catch {}
}
</script>

<template>
  <Layout>
    <template #layout-top>
      <div v-if="isBannerVisible" class="rl-locale-bar">
        <span>检测到浏览器语言为中文，可切换至简体中文文档。</span>
        <a :href="zhTarget" class="rl-locale-go">切换至简体中文</a>
        <button type="button" class="rl-locale-close" @click="dismiss">忽略</button>
      </div>
    </template>
  </Layout>
</template>

<style scoped>
.rl-locale-bar {
  position: fixed;
  top: 0;
  left: 0;
  right: 0;
  z-index: 40;
  height: 36px;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 0.75rem;
  padding: 0 1rem;
  font-size: 0.82rem;
  line-height: 1;
  white-space: nowrap;
  color: var(--vp-c-text-2);
  background-color: var(--vp-c-bg-soft);
  border-bottom: 1px solid var(--vp-c-divider);
}

.rl-locale-go {
  color: var(--vp-c-brand-1);
  font-weight: 600;
  text-decoration: none;
}

.rl-locale-go:hover {
  text-decoration: underline;
}

.rl-locale-close {
  border: 1px solid var(--vp-c-divider);
  border-radius: 4px;
  padding: 0.16rem 0.5rem;
  font-size: 0.76rem;
  line-height: 1.2;
  color: var(--vp-c-text-2);
  background: transparent;
  cursor: pointer;
}

.rl-locale-close:hover {
  color: var(--vp-c-text-1);
}
</style>
