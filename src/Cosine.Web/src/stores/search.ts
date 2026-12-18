import { ref } from 'vue';
import { defineStore } from 'pinia';
import { search3 } from '@/api/browsing';
import { useFavoritesStore } from '@/stores/favorites';
import type { SearchResults } from '@/api/types';

const RECENT_KEY = 'cosine_recent_searches';
const MAX_RECENT = 8;

export const useSearchStore = defineStore('search', () => {
  const favorites = useFavoritesStore();

  const query = ref('');
  const results = ref<SearchResults | null>(null);
  const loading = ref(false);
  const recent = ref<string[]>([]);

  let reqId = 0;

  function loadRecent() {
    try {
      recent.value = JSON.parse(localStorage.getItem(RECENT_KEY) ?? '[]').slice(0, MAX_RECENT);
    } catch {
      recent.value = [];
    }
  }

  function pushRecent(term: string) {
    const t = term.trim();
    if (!t) return;
    recent.value = [t, ...recent.value.filter((r) => r.toLowerCase() !== t.toLowerCase())].slice(0, MAX_RECENT);
    try {
      localStorage.setItem(RECENT_KEY, JSON.stringify(recent.value));
    } catch {
      /* ignore */
    }
  }

  function clearRecent() {
    recent.value = [];
    try {
      localStorage.removeItem(RECENT_KEY);
    } catch {
      /* ignore */
    }
  }

  async function run(term: string) {
    const q = term.trim();
    const id = ++reqId;
    if (!q) {
      results.value = null;
      loading.value = false;
      return;
    }
    loading.value = true;
    try {
      const data = await search3(q, { artistCount: 12, albumCount: 24, songCount: 40 });
      if (id !== reqId) return; // stale response
      results.value = data.searchResult3;
      favorites.seed(data.searchResult3);
    } catch {
      if (id === reqId) results.value = { artist: [], album: [], song: [] };
    } finally {
      if (id === reqId) loading.value = false;
    }
  }

  function reset() {
    reqId++;
    query.value = '';
    results.value = null;
    loading.value = false;
  }

  return { query, results, loading, recent, loadRecent, pushRecent, clearRecent, run, reset };
});
