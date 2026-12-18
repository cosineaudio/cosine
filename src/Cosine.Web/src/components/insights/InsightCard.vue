<script setup lang="ts">
defineProps<{
  title?: string;
  subtitle?: string;
  /** Turn off inner padding when the card owns its own layout (e.g. full-bleed charts). */
  flush?: boolean;
}>();
</script>

<template>
  <section class="rounded-control border border-border bg-surface" :class="flush ? '' : 'p-4 sm:p-5'">
    <header v-if="title || $slots.action || subtitle" class="mb-4 flex items-start justify-between gap-3" :class="flush ? 'p-4 pb-0 sm:p-5 sm:pb-0' : ''">
      <div v-if="title">
        <h2 class="font-display text-base font-semibold tracking-tight text-text sm:text-lg">{{ title }}</h2>
        <p v-if="subtitle" class="mt-1 text-xs leading-relaxed text-muted">{{ subtitle }}</p>
      </div>
      <div v-if="$slots.action" class="shrink-0">
        <slot name="action" />
      </div>
    </header>
    <slot />
  </section>
</template>
