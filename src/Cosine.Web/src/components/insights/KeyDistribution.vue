<script setup lang="ts">
import { computed } from 'vue';
import type { InsightsKeyCount } from '@/api/insights';
import { formatNumber } from '@/lib/insights';

const props = defineProps<{
  keys: InsightsKeyCount[];
}>();

const pitchNames = ['C', 'C#', 'D', 'D#', 'E', 'F', 'F#', 'G', 'G#', 'A', 'A#', 'B'];
const keyMap = computed(() => new Map(props.keys.map((key) => [`${key.mode}-${key.root}`, key])));
const max = computed(() => Math.max(1, ...props.keys.map((key) => key.count)));
const total = computed(() => props.keys.reduce((sum, key) => sum + key.count, 0));
const topKey = computed(() => [...props.keys].sort((a, b) => b.count - a.count)[0] ?? null);

function count(root: number, mode: 'major' | 'minor'): number {
  return keyMap.value.get(`${mode}-${root}`)?.count ?? 0;
}
function barHeight(value: number): string {
  return `${Math.max(1.5, (value / max.value) * 100)}%`;
}
</script>

<template>
  <div class="flex h-full min-h-[280px] flex-1 flex-col">
    <div class="mb-4 flex items-baseline justify-between gap-4">
      <p class="label">Top key</p>
      <p class="text-base font-semibold text-text">{{ topKey?.count ? topKey.name : '—' }}</p>
    </div>
    <div class="flex min-h-48 flex-1 items-end gap-1.5 sm:gap-2" role="img" aria-label="Key distribution by mode">
      <div v-for="root in 12" :key="root - 1" class="flex h-full min-w-0 flex-1 flex-col justify-end gap-1.5">
        <div class="flex min-h-0 flex-1 items-end justify-center gap-[3px]">
          <div
            class="w-1/2 max-w-3 rounded-t-[2px] bg-text transition-opacity hover:opacity-80"
            :style="{ height: barHeight(count(root - 1, 'major')), opacity: count(root - 1, 'major') ? 0.9 : 0.1 }"
            :title="`${pitchNames[root - 1]} major: ${count(root - 1, 'major')} plays`"
          />
          <div
            class="w-1/2 max-w-3 rounded-t-[2px] bg-text transition-opacity hover:opacity-80"
            :style="{ height: barHeight(count(root - 1, 'minor')), opacity: count(root - 1, 'minor') ? 0.4 : 0.06 }"
            :title="`${pitchNames[root - 1]} minor: ${count(root - 1, 'minor')} plays`"
          />
        </div>
        <span class="text-center text-xs text-muted">{{ pitchNames[root - 1] }}</span>
      </div>
    </div>
    <div class="mt-4 flex items-center justify-between border-t border-border pt-3 text-xs text-muted">
      <span class="flex items-center gap-4">
        <span class="flex items-center gap-1.5"><span class="h-2 w-3 rounded-[1px] bg-text/90" /> Major</span>
        <span class="flex items-center gap-1.5"><span class="h-2 w-3 rounded-[1px] bg-text/40" /> Minor</span>
      </span>
      <span><span class="font-mono">{{ formatNumber(total) }}</span> plays</span>
    </div>
  </div>
</template>
