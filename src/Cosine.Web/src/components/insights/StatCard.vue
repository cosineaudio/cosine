<script setup lang="ts">
import { computed, type Component } from 'vue';
import { ArrowDownRight, ArrowUpRight, Minus } from 'lucide-vue-next';
import Sparkline from '@/components/Sparkline.vue';

const props = withDefaults(defineProps<{
  label: string;
  value: string;
  hint?: string;
  delta?: string | null;
  /** null = neutral/unknown, true = positive, false = negative. */
  positive?: boolean | null;
  icon?: Component;
  sparkline?: number[];
}>(), {
  positive: null,
});

const deltaDirection = computed(() => {
  if (!props.delta) return null;
  if (props.delta.startsWith('-')) return 'down';
  if (props.delta.startsWith('+')) return 'up';
  return 'flat';
});
</script>

<template>
  <div class="rounded-control border border-border bg-surface p-4">
    <div class="flex items-start justify-between gap-2">
      <p class="label">{{ label }}</p>
      <span v-if="icon" class="shrink-0 text-muted">
        <component :is="icon" :size="16" :stroke-width="1.75" />
      </span>
    </div>
    <div class="mt-2 flex items-end justify-between gap-3">
      <div class="min-w-0">
        <p class="truncate font-mono text-2xl font-semibold tracking-tight text-text sm:text-[1.7rem]">{{ value }}</p>
        <div v-if="delta || hint" class="mt-1.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-[11px] text-muted">
          <span
            v-if="delta"
            class="inline-flex items-center gap-0.5 font-mono"
            :class="positive === true ? 'text-text/90' : positive === false ? 'text-muted' : 'text-faint'"
          >
            <ArrowUpRight v-if="deltaDirection === 'up'" :size="12" />
            <ArrowDownRight v-else-if="deltaDirection === 'down'" :size="12" />
            <Minus v-else :size="12" />
            {{ delta }}
          </span>
          <span v-if="hint">{{ hint }}</span>
        </div>
      </div>
      <div v-if="sparkline?.length" class="w-20 shrink-0 text-text/45 sm:w-24" aria-hidden="true">
        <Sparkline :values="sparkline" :width="110" :height="34" />
      </div>
    </div>
  </div>
</template>
