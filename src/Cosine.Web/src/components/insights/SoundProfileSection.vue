<script setup lang="ts">
import { computed } from 'vue';
import { AudioLines } from 'lucide-vue-next';
import type { InsightsAudio } from '@/api/insights';
import InsightCard from '@/components/insights/InsightCard.vue';
import StatCard from '@/components/insights/StatCard.vue';
import HistogramBars from '@/components/insights/HistogramBars.vue';
import KeyDistribution from '@/components/insights/KeyDistribution.vue';
import RadarChart from '@/components/insights/RadarChart.vue';
import ScatterChart from '@/components/insights/ScatterChart.vue';
import ActivityTrendChart from '@/components/insights/ActivityTrendChart.vue';
import { formatMonthYear, formatNumber } from '@/lib/insights';

const props = defineProps<{
  audio: InsightsAudio;
}>();

const hasData = computed(() => props.audio.available && props.audio.analyzedPlayedTracks > 0);

const bpmTimeline = computed(() => props.audio.timeline
  .filter((p) => p.averageBpm > 0)
  .map((p) => ({ label: formatMonthYear(p.period), value: Math.round(p.averageBpm) })));
const loudnessTimeline = computed(() => props.audio.timeline
  .filter((p) => p.averageLoudnessDb > -60)
  .map((p) => ({ label: formatMonthYear(p.period), value: Math.round(p.averageLoudnessDb * 10) / 10 })));

const keyStrengthLabel = computed(() => {
  if (props.audio.averageKeyStrength == null) return '—';
  return props.audio.averageKeyStrength.toFixed(2);
});
</script>

<template>
  <div v-if="!hasData" class="rounded-control border border-border bg-surface p-5">
    <div class="flex items-start gap-3">
      <AudioLines :size="18" :stroke-width="1.75" class="mt-0.5 shrink-0 text-muted" />
      <div>
        <h2 class="font-display text-lg font-semibold text-text">Sound profile</h2>
        <p v-if="!audio.available" class="mt-1 text-sm text-muted">Audio analysis unavailable.</p>
        <p v-else class="mt-1 text-sm text-muted">{{ audio.analyzedPlayedTracks }}/{{ audio.playedTracks }} tracks analysed.</p>
      </div>
    </div>
  </div>
  <div v-else class="space-y-4">
    <div class="grid grid-cols-2 gap-4 lg:grid-cols-4">
      <StatCard label="Average tempo" :value="audio.averageBpm != null ? `${Math.round(audio.averageBpm)}BPM` : '—'" />
      <StatCard label="Average loudness" :value="audio.averageLoudnessDb != null ? `${audio.averageLoudnessDb.toFixed(1)}dB` : '—'" />
      <StatCard label="Key confidence" :value="keyStrengthLabel" />
      <StatCard label="Coverage" :value="`${audio.coveragePercent}%`" :hint="`${formatNumber(audio.analyzedPlayedTracks)}/${formatNumber(audio.playedTracks)}`" />
    </div>

    <div class="grid gap-4 lg:grid-cols-2">
      <InsightCard title="Tempo distribution" class="flex flex-col">
        <HistogramBars :bins="audio.bpm" unit="plays" value-unit="BPM" />
      </InsightCard>
      <InsightCard title="Key distribution" class="flex flex-col">
        <KeyDistribution :keys="audio.keys" />
      </InsightCard>
    </div>

    <div class="grid gap-4 lg:grid-cols-2">
      <InsightCard title="Loudness distribution" class="flex flex-col">
        <HistogramBars :bins="audio.loudness" unit="plays" value-unit="dB" />
      </InsightCard>
      <InsightCard title="Sound fingerprint" class="flex flex-col">
        <div class="flex flex-1 items-center justify-center">
          <RadarChart :axes="audio.fingerprint" />
        </div>
      </InsightCard>
    </div>

    <InsightCard title="Tempo × loudness map">
      <ScatterChart :points="audio.scatter" />
    </InsightCard>

    <div v-if="audio.timeline.length > 1" class="grid gap-4 lg:grid-cols-2">
      <InsightCard title="Tempo over time">
        <ActivityTrendChart :points="bpmTimeline" :height="160" value-label="BPM" attach-unit />
      </InsightCard>
      <InsightCard title="Loudness over time">
        <ActivityTrendChart :points="loudnessTimeline" :height="160" value-label="dB" attach-unit />
      </InsightCard>
    </div>
  </div>
</template>
