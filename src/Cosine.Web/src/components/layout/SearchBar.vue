<script setup lang="ts">
import { ref, watch, nextTick } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { Search, X } from 'lucide-vue-next';
import { useSearchStore } from '@/stores/search';

const route = useRoute();
const router = useRouter();
const search = useSearchStore();
const inputEl = ref<HTMLInputElement | null>(null);

function submit() {
  const term = search.query.trim();
  if (!term) return;
  if (route.name !== 'search') {
    router.push({ name: 'search', query: { q: term } });
    return;
  }
  search.query = term;
  router.replace({ query: { q: term } });
  search.pushRecent(term);
  void search.run(term);
}

function clear() {
  search.query = '';
  inputEl.value?.focus();
}

// Keep the shared field in step with the search route, and move focus to it whenever
// the search page opens (including from the sidebar link, palette, or browser history).
watch(
  () => route.name,
  async (name) => {
    if (name !== 'search') {
      search.reset();
      return;
    }
    const q = typeof route.query.q === 'string' ? route.query.q : '';
    if (q !== search.query) search.query = q;
    await nextTick();
    inputEl.value?.focus();
  },
  { immediate: true },
);

watch(
  () => route.query.q,
  (q) => {
    if (route.name !== 'search') return;
    const next = typeof q === 'string' ? q : '';
    if (next !== search.query && next.trim() !== search.query.trim()) search.query = next;
  },
);
</script>

<template>
  <div class="relative w-full">
    <Search
      :size="17"
      :stroke-width="2"
      class="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 text-muted"
    />
    <input
      id="global-search"
      ref="inputEl"
      v-model="search.query"
      type="search"
      placeholder="Search artists, albums, songs, lyrics…"
      class="h-11 w-full rounded-control border border-border bg-surface pl-10 pr-10 text-sm text-text transition-colors placeholder:text-faint focus:border-faint focus:outline-none"
      @keydown.enter.prevent="submit"
    />
    <button
      v-if="search.query"
      type="button"
      class="absolute right-2.5 top-1/2 grid h-7 w-7 -translate-y-1/2 place-items-center rounded-control text-muted transition-colors hover:bg-surface-2 hover:text-text"
      aria-label="Clear search"
      @click="clear"
    >
      <X :size="15" :stroke-width="2" />
    </button>
  </div>
</template>
