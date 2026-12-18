<script setup lang="ts">
import { computed } from 'vue';
import type { InsightsGenreEntry } from '@/api/insights';
import { formatMinutes, formatNumber, squarify } from '@/lib/insights';

const props = defineProps<{
  entries: InsightsGenreEntry[];
}>();

const rects = computed(() => squarify(props.entries, (entry) => entry.playCount, 0, 0, 100, 100));
const shades = [
  { bg: 'rgba(245,245,243,0.94)', fg: '#0a0a0a' },
  { bg: 'rgba(245,245,243,0.76)', fg: '#0a0a0a' },
  { bg: 'rgba(245,245,243,0.56)', fg: '#0a0a0a' },
  { bg: 'rgba(245,245,243,0.40)', fg: '#f5f5f3' },
  { bg: 'rgba(245,245,243,0.29)', fg: '#f5f5f3' },
  { bg: 'rgba(245,245,243,0.21)', fg: '#f5f5f3' },
  { bg: 'rgba(245,245,243,0.15)', fg: '#f5f5f3' },
  { bg: 'rgba(245,245,243,0.10)', fg: '#f5f5f3' },
];
function shade(index: number) {
  return shades[Math.min(index, shades.length - 1)]!;
}
</script>

<template>
  <div v-if="entries.length" class="relative min-h-64 h-full w-full overflow-hidden rounded-control border border-border bg-bg" role="img" aria-label="Genre share treemap">
    <RouterLink
      v-for="(rect, index) in rects"
      :key="rect.item.id"
      :to="{ name: 'genre', params: { name: rect.item.name } }"
      class="group absolute overflow-hidden border border-bg/80 p-2.5 transition-opacity hover:z-10 hover:opacity-90"
      :style="{
        left: `${rect.x}%`,
        top: `${rect.y}%`,
        width: `${rect.w}%`,
        height: `${rect.h}%`,
        backgroundColor: shade(index).bg,
        color: shade(index).fg,
      }"
      :title="`${rect.item.name}: ${rect.item.playCount} plays · ${formatMinutes(rect.item.minutes)}`"
    >
      <p class="truncate text-xs font-semibold leading-tight sm:text-sm">{{ rect.item.name }}</p>
      <p class="mt-0.5 text-xs opacity-85">
        {{ formatNumber(rect.item.playCount) }} plays · {{ Math.round(rect.item.share * 100) }}%
      </p>
    </RouterLink>
  </div>
  <p v-else class="text-sm text-muted">No genre tags on the tracks played in this range.</p>
</template>
