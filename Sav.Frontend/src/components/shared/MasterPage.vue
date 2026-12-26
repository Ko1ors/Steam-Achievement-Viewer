<template>
    <div :class="{ signed: currentUser.isLoggedIn }" class="app-shell">
        <AppHeader />
        <main class="app-content">
            <RouterView />
        </main>
        <Toast position="top-right" />
    </div>
</template>

<script setup lang="ts">
import { onMounted, onUnmounted } from 'vue';
import Toast from 'primevue/toast';
import { useToast } from 'primevue/usetoast';
import AppHeader from '@/components/shared/AppHeader.vue';
import { subscribeToToasts } from '@/helpers/notifications';
import { useCurrentUserStore } from '@/stores/currentUser';

const toast = useToast();
const currentUser = useCurrentUserStore();
let unsubscribe: (() => void) | undefined;

onMounted(() => {
    unsubscribe = subscribeToToasts(options => toast.add(options));
    // Web hosting has no background updater: opening the app refreshes a stale Steam library.
    currentUser.requestLibraryRefreshAsync();
});

onUnmounted(() => {
    unsubscribe?.();
});
</script>

<style scoped lang="scss">
.app-shell {
    display: flex;
    flex-direction: column;
    box-sizing: border-box;
    height: 100vh;
    /* Mobile browser chrome shrinks the visible viewport; dvh keeps the shell fitting it. */
    height: 100dvh;
    overflow: hidden;
    background-color: var(--sav-bg, #101116);
    color: var(--sav-text-soft, #a4a6b6);
}

.app-shell > header { flex: none; }
@include media-breakpoint-down(md) {
    .signed { padding-bottom: var(--sav-nav-height); }
}


.app-content {
    flex: 1;
    min-height: 0;
    overflow: hidden;
}
</style>