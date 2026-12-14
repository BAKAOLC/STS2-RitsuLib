<script setup lang="ts">
import { computed } from 'vue'
import siteMeta from '../generated/site-meta.json'

const props = defineProps<{ lang?: 'en' | 'zh'; showPackage?: boolean }>()
const isZh = computed(() => props.lang === 'zh')
const targets = siteMeta.compatTargets
</script>

<template>
  <table>
    <thead>
      <tr>
        <th v-if="showPackage">{{ isZh ? 'NuGet 包名' : 'NuGet Package' }}</th>
        <th>{{ isZh ? '兼容基线' : 'ABI Baseline' }}</th>
        <th><code>Sts2ApiCompat</code></th>
        <th>{{ isZh ? '角色' : 'Role' }}</th>
        <th>{{ isZh ? '说明' : 'Notes' }}</th>
      </tr>
    </thead>
    <tbody>
      <tr v-for="item in targets" :key="item.target">
        <td v-if="showPackage">
          <code>{{ item.isLatest ? 'STS2.RitsuLib' : `STS2.RitsuLib.Compat.${item.target}` }}</code>
        </td>
        <td>
          <strong>{{ item.isLatest ? `>= ${item.target}` : item.target }}</strong>
        </td>
        <td><code>{{ item.target }}</code></td>
        <td>
          <span v-if="item.isLatest">{{ isZh ? '默认 / 最新' : 'Default / Latest' }}</span>
          <span v-else-if="item.isFloor">{{ isZh ? '最低支持基线' : 'Minimum Baseline' }}</span>
          <span v-else>{{ isZh ? '兼容基线' : 'Supported' }}</span>
        </td>
        <td>
          <template v-if="item.isLatest">
            {{
              isZh
                ? '默认推荐，覆盖该基线及后续 ABI 兼容游戏版本。'
                : 'Default baseline covering this release and newer ABI-compatible game updates.'
            }}
          </template>
          <template v-else-if="item.isFloor">
            {{ isZh ? '当前支持的最低宿主 API 基线。' : 'Lowest supported host API baseline.' }}
          </template>
          <template v-else>
            {{ isZh ? '对应历史 API 分支的兼容构建目标。' : 'Compatibility target for the corresponding historical API branch.' }}
          </template>
        </td>
      </tr>
    </tbody>
  </table>
</template>
