<script setup lang="ts">
import { computed } from 'vue';
import { formatNumber } from '@/lib/insights';

const props = defineProps<{
  weekdays: number[];
}>();

const DAYS = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];
const max = computed(() => Math.max(1, ...props.weekdays));
const total = computed(() => props.weekdays.reduce((sum, value) => sum + value, 0));
</script>

<template>
  <div>
    <div class="mb-2 flex justify-end text-xs text-muted">plays</div>
    <div class="flex h-44 items-end gap-2 sm:gap-3" role="img" aria-label="Plays by weekday">
      <div v-for="(count, index) in weekdays" :key="DAYS[index]" class="flex h-full min-w-0 flex-1 flex-col justify-end gap-1.5">
        <span class="text-center font-mono text-xs text-muted">{{ count ? formatNumber(count) : '' }}</span>
        <div
          class="mx-auto w-full max-w-12 rounded-t-sm bg-text transition-opacity hover:opacity-80"
          :style="{ height: `${Math.max(2, (count / max) * 100)}%`, opacity: count === max && count > 0 ? 0.95 : count ? 0.55 : 0.12 }"
          :title="`${DAYS[index]}: ${count} ${count === 1 ? 'play' : 'plays'}`"
          :aria-label="`${DAYS[index]}: ${count} ${count === 1 ? 'play' : 'plays'}`"
        />
        <span class="text-center text-xs text-muted">{{ DAYS[index] }}</span>
      </div>
    </div>
    <div class="mt-4 grid grid-cols-2 gap-4 border-t border-border pt-4 text-xs">
      <div>
        <p class="label">Weekday</p>
        <p class="mt-1 font-mono text-xl font-semibold text-text">{{ total ? Math.round((weekdays.slice(0, 5).reduce((s, v) => s + v, 0) / total) * 100) : 0 }}%</p>
      </div>
      <div>
        <p class="label">Weekend</p>
        <p class="mt-1 font-mono text-xl font-semibold text-text">{{ total ? Math.round(((weekdays[5]! + weekdays[6]!) / total) * 100) : 0 }}%</p>
      </div>
    </div>
  </div>
</template>
