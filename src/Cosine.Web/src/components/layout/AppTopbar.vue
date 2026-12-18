<script setup lang="ts">
import SearchBar from '@/components/layout/SearchBar.vue';
import UserMenu from '@/components/layout/UserMenu.vue';
import NavProgress from '@/components/ui/NavProgress.vue';
</script>

<template>
  <header class="relative flex h-16 shrink-0 items-center gap-3 border-b border-border bg-bg/80 px-4 backdrop-blur sm:px-6">
    <!-- route/chunk loading hairline, riding the header's bottom border -->
    <NavProgress />

    <!-- mobile wordmark -->
    <RouterLink :to="{ name: 'home' }" class="font-display text-xl font-bold lowercase tracking-tight text-text lg:hidden">
      cosine
    </RouterLink>

    <!-- one search field for the whole app, centered in the bar -->
    <div class="flex min-w-0 flex-1 justify-center">
      <SearchBar class="w-full max-w-2xl" />
    </div>

    <!-- account menu on screens without the sidebar -->
    <div class="shrink-0 lg:hidden">
      <UserMenu avatar-only />
    </div>
  </header>
</template>
