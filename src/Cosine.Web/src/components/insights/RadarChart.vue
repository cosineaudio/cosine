<script setup lang="ts">
import { computed } from 'vue';
import type { InsightsFingerprintFacet } from '@/api/insights';

const props = defineProps<{
  axes: InsightsFingerprintFacet[];
}>();

const size = 320;
const cx = size / 2;
const cy = size / 2;
const radius = 102;

function point(index: number, value: number): [number, number] {
  const angle = (Math.PI * 2 * index) / Math.max(1, props.axes.length) - Math.PI / 2;
  const r = (Math.max(0, Math.min(100, value)) / 100) * radius;
  return [cx + r * Math.cos(angle), cy + r * Math.sin(angle)];
}

const polygon = computed(() => props.axes
  .map((axis, i) => point(i, axis.value).map((v) => v.toFixed(1)).join(','))
  .join(' '));

const labelPositions = computed(() => props.axes.map((axis, i) => {
  const angle = (Math.PI * 2 * i) / Math.max(1, props.axes.length) - Math.PI / 2;
  const r = radius + 26;
  return {
    name: axis.name,
    value: Math.round(axis.value),
    x: cx + r * Math.cos(angle),
    y: cy + r * Math.sin(angle) + 3,
  };
}));

const rings = [0.25, 0.5, 0.75, 1].map((f) => props.axes
  .map((_, i) => point(i, f * 100).map((v) => v.toFixed(1)).join(','))
  .join(' '));
</script>

<template>
  <svg :viewBox="`0 0 ${size} ${size}`" class="mx-auto h-auto w-full max-w-[360px]" role="img" aria-label="Relative sound profile radar">
    <polygon v-for="(ring, i) in rings" :key="i" :points="ring" fill="none" stroke="var(--color-border)" stroke-width="1" />
    <line
      v-for="(axis, i) in axes"
      :key="axis.name"
      :x1="cx"
      :y1="cy"
      :x2="point(i, 100)[0]"
      :y2="point(i, 100)[1]"
      stroke="var(--color-border)"
      stroke-width="1"
    />
    <polygon :points="polygon" fill="#ffffff" fill-opacity="0.16" stroke="var(--color-text)" stroke-width="1.5" />
    <circle
      v-for="(axis, i) in axes"
      :key="`dot-${axis.name}`"
      :cx="point(i, axis.value)[0]"
      :cy="point(i, axis.value)[1]"
      r="2.5"
      fill="var(--color-text)"
    >
      <title>{{ axis.name }}: {{ Math.round(axis.value) }}%</title>
    </circle>
    <text
      v-for="label in labelPositions"
      :key="label.name"
      :x="label.x"
      :y="label.y"
      text-anchor="middle"
      class="fill-muted"
      font-size="12"
      font-weight="500"
      style="text-transform: capitalize"
    >
      {{ label.name }}
    </text>
  </svg>
</template>
