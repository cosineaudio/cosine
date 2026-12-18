<script setup lang="ts">
import { computed } from 'vue';
import type { InsightsGenreTrend } from '@/api/insights';
import { formatNumber } from '@/lib/insights';

const props = defineProps<{
  trend: InsightsGenreTrend[];
}>();

const entries = computed(() => props.trend
  .filter((entry) => entry.current > 0 || entry.previous > 0)
  .sort((a, b) => b.current - a.current || b.previous - a.previous)
  .slice(0, 8));

const max = computed(() => Math.max(1, ...entries.value.map((entry) => Math.max(entry.current, entry.previous))));
</script>

<template>
  <div v-if="entries.length" class="flex h-full flex-1 flex-col">
    <div class="mb-4 flex items-center justify-end gap-4 text-xs text-muted">
      <span class="flex items-center gap-1.5"><span class="h-2 w-3 rounded-[1px] bg-text" /> This period</span>
      <span class="flex items-center gap-1.5"><span class="h-2 w-3 rounded-[1px] bg-text/35" /> Previous</span>
    </div>
    <div class="space-y-4">
      <div v-for="entry in entries" :key="entry.id">
        <div class="mb-1.5 flex items-baseline justify-between gap-3 text-sm">
          <RouterLink :to="{ name: 'genre', params: { name: entry.name } }" class="min-w-0 truncate text-text hover:underline">
            {{ entry.name }}
          </RouterLink>
          <span class="shrink-0 text-xs text-muted">
            <span class="font-mono">{{ formatNumber(entry.current) }}</span> plays
            <span v-if="entry.previous" class="text-faint"> · <span class="font-mono">{{ formatNumber(entry.previous) }}</span> before</span>
          </span>
        </div>
        <div class="space-y-1">
          <div class="h-2 overflow-hidden rounded-full bg-surface-2">
            <div class="h-full rounded-full bg-text transition-[width]" :style="{ width: `${(entry.current / max) * 100}%` }" />
          </div>
          <div v-if="entry.previous" class="h-1 overflow-hidden rounded-full bg-surface-2">
            <div class="h-full rounded-full bg-text/35 transition-[width]" :style="{ width: `${(entry.previous / max) * 100}%` }" />
          </div>
        </div>
      </div>
    </div>
  </div>
  <p v-else class="text-sm text-muted">No genre tags in this range.</p>
</template>
