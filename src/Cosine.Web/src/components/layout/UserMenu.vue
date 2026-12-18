<script setup lang="ts">
import { computed } from 'vue';
import { useRouter } from 'vue-router';
import { LogOut, User as UserIcon } from 'lucide-vue-next';
import { useAuthStore } from '@/stores/auth';
import ContextMenu, { type MenuItem } from '@/components/ui/ContextMenu.vue';

const props = defineProps<{
  /** Sidebar collapsed state: keep the avatar, drop the name. */
  collapsed?: boolean;
  /** Avatar-only trigger for the mobile/tablet top bar. */
  avatarOnly?: boolean;
}>();

const router = useRouter();
const auth = useAuthStore();

const initials = computed(() => (auth.user?.username ?? '').slice(0, 2).toUpperCase());

const menuItems = computed<MenuItem[]>(() => [
  {
    label: auth.user?.username ?? 'Account',
    icon: UserIcon,
    onSelect: () => {
      router.push({ name: 'profile' });
    },
  },
  { separator: true, label: '' },
  {
    label: 'Sign out',
    icon: LogOut,
    onSelect: async () => {
      await auth.logout();
      router.push({ name: 'login' });
    },
  },
]);

const buttonClass = computed(() => {
  if (props.avatarOnly)
    return 'grid h-9 w-9 shrink-0 place-items-center rounded-full bg-surface-2 font-mono text-xs font-semibold text-text ring-1 ring-border transition-colors hover:ring-faint';
  if (props.collapsed)
    return 'flex w-full items-center justify-center rounded-control px-3 py-2 text-muted transition-colors hover:bg-surface-2 hover:text-text';
  return 'flex w-full items-center gap-3 rounded-control px-3 py-2 text-sm font-medium text-muted transition-colors hover:bg-surface-2 hover:text-text';
});
</script>

<template>
  <ContextMenu :items="menuItems">
    <button
      type="button"
      :class="buttonClass"
      :title="!avatarOnly && collapsed ? (auth.user?.username ?? 'Account') : undefined"
      aria-label="Account menu"
    >
      <template v-if="avatarOnly">{{ initials }}</template>
      <template v-else>
        <span
          class="grid shrink-0 place-items-center rounded-full bg-surface-2 font-mono font-semibold text-text ring-1 ring-border"
          :class="collapsed ? 'h-8 w-8 text-xs' : 'h-7 w-7 text-[10px]'"
        >
          {{ initials }}
        </span>
        <span v-if="!collapsed" class="min-w-0 flex-1 truncate text-left">
          {{ auth.user?.username ?? 'Account' }}
        </span>
      </template>
    </button>
  </ContextMenu>
</template>
