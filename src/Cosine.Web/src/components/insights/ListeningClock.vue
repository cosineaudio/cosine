<script setup lang="ts">
import { computed } from 'vue';

const props = defineProps<{
  hours: number[];
}>();

const size = 210;
const cx = size / 2;
const cy = size / 2;
const inner = 48;
const outer = 84;
const max = computed(() => Math.max(1, ...props.hours));
const peakHour = computed(() => {
  let best = 0;
  props.hours.forEach((count, hour) => {
    if (count > (props.hours[best] ?? 0)) best = hour;
  });
  return best;
});

function polar(radius: number, angleDeg: number) {
  const rad = ((angleDeg - 90) * Math.PI) / 180;
  return { x: cx + radius * Math.cos(rad), y: cy + radius * Math.sin(rad) };
}

function sectorPath(index: number, count: number): string {
  const ratio = count / max.value;
  const r = inner + Math.max(2, ratio * (outer - inner));
  const gap = 1.2;
  const start = index * 15 + gap / 2;
  const end = (index + 1) * 15 - gap / 2;
  const p1 = polar(inner, start);
  const p2 = polar(r, start);
  const p3 = polar(r, end);
  const p4 = polar(inner, end);
  const large = end - start > 180 ? 1 : 0;
  return [
    `M ${p1.x.toFixed(2)} ${p1.y.toFixed(2)}`,
    `L ${p2.x.toFixed(2)} ${p2.y.toFixed(2)}`,
    `A ${r.toFixed(2)} ${r.toFixed(2)} 0 ${large} 1 ${p3.x.toFixed(2)} ${p3.y.toFixed(2)}`,
    `L ${p4.x.toFixed(2)} ${p4.y.toFixed(2)}`,
    `A ${inner} ${inner} 0 ${large} 0 ${p1.x.toFixed(2)} ${p1.y.toFixed(2)}`,
    'Z',
  ].join(' ');
}

function opacity(count: number): number {
  if (!count) return 0.06;
  return 0.2 + Math.pow(count / max.value, 0.6) * 0.8;
}

const labels = [
  { hour: 0, text: '00' },
  { hour: 6, text: '06' },
  { hour: 12, text: '12' },
  { hour: 18, text: '18' },
].map((item) => ({
  ...item,
  ...polar(outer + 11, item.hour * 15),
}));
</script>

<template>
  <div class="flex min-h-[250px] w-full flex-col items-center justify-center gap-3 text-center">
    <svg :viewBox="`0 0 ${size} ${size}`" class="h-56 w-56 shrink-0 sm:h-64 sm:w-64" role="img" aria-label="Listening by hour of day">
      <circle :cx="cx" :cy="cy" :r="inner" fill="none" stroke="var(--color-border)" stroke-width="1" />
      <path
        v-for="(count, hour) in hours"
        :key="hour"
        :d="sectorPath(hour, count)"
        fill="#ffffff"
        :fill-opacity="opacity(count)"
        class="transition-opacity hover:!fill-opacity-100"
      >
        <title>{{ String(hour).padStart(2, '0') }}:00 · {{ count }} {{ count === 1 ? 'play' : 'plays' }}</title>
      </path>
      <text
        v-for="label in labels"
        :key="label.text"
        :x="label.x"
        :y="label.y"
        text-anchor="middle"
        dominant-baseline="middle"
        class="fill-muted font-sans"
        font-size="12"
        font-weight="600"
      >
        {{ label.text }}
      </text>
      <text :x="cx" :y="cy - 6" text-anchor="middle" class="fill-muted" font-size="10" letter-spacing="1.2" style="text-transform: uppercase">
        Peak
      </text>
      <text :x="cx" :y="cy + 13" text-anchor="middle" class="fill-text font-mono" font-size="19" font-weight="600">
        {{ String(peakHour).padStart(2, '0') }}:00
      </text>
    </svg>
  </div>
</template>
