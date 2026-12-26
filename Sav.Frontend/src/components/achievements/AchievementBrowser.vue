<template>
    <div class="browser">
        <dialog v-if="compact" ref="picker" aria-label="Choose a game" @close="open = false"
            @click.self="picker?.close()">
            <button type="button" class="close" aria-label="Close game library" @click="picker?.close()">
                <i class="pi pi-times"></i>
            </button>
            <AppSidebar v-if="open" ref="shelf" @close="picker?.close()" />
        </dialog>
        <AppSidebar v-else-if="expanded" ref="shelf" />
        <section>
            <div class="scope">
                <button type="button" aria-controls="app-sidebar" :aria-expanded="compact ? open : expanded"
                    :aria-label="compact ? 'Change game' : expanded ? 'Hide game library' : 'Show game library'"
                    @click="toggle">
                    <i :class="compact ? 'pi pi-chevron-down' : 'pi pi-bars'"></i>
                    <span v-if="compact">Change game</span>
                </button>
                <h1>
                    <RouterLink v-if="library.selected" :to="gameDetailsLink(library.selected.appID)">
                        {{ library.selected.name }} <i class="pi pi-angle-right"></i>
                    </RouterLink>
                    <template v-else>{{ appId ? 'Game ' + appId : 'All games' }}</template>
                </h1>
            </div>
            <nav aria-label="Achievement reports">
                <RouterLink v-for="report in reports" :key="report.path"
                    :to="{ path: report.path, query: route.query }">{{ report.label }}</RouterLink>
            </nav>
            <div class="results">
                <RouterView v-slot="{ Component }">
                    <component :is="Component" :key="appId"
                        v-bind="supportsScope ? { appId } : {}" />
                </RouterView>
            </div>
        </section>
    </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import { useRoute } from 'vue-router';
import { gameDetailsLink, PageTypes } from '@/helpers/routing';
import { useGameLibrary } from '@/stores/gameLibrary';
import { useMediaQuery } from '@/composables/useMediaQuery';
import AppSidebar from '@/components/shared/AppSidebar.vue';

const route = useRoute();
const library = useGameLibrary();
const compact = useMediaQuery('(max-width: 992px)');
const expanded = ref(true);
const open = ref(false);
const picker = ref<HTMLDialogElement>();
const shelf = ref<InstanceType<typeof AppSidebar>>();
const appId = computed(() => typeof route.query.appId === 'string' ? route.query.appId : undefined);
const supportsScope = computed(() => route.path === PageTypes.RarestAchievements || route.path === PageTypes.RecentlyUnlocked);
const reports = computed(() => [
    { path: appId.value ? PageTypes.ClosestAchievements : PageTypes.AllClosestAchievements, label: 'Most Common' },
    { path: PageTypes.RarestAchievements, label: 'Rarest' },
    { path: PageTypes.RecentlyUnlocked, label: 'Recently Unlocked' },
]);

function toggle() {
    if (!compact.value) {
        expanded.value = !expanded.value;
        return;
    }
    open.value = true;
    picker.value?.showModal();
    nextTick(() => shelf.value?.focusSearch());
}

function searchGames(event: KeyboardEvent) {
    if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey
        || (event.target as HTMLElement)?.closest('input, textarea, [contenteditable], [role="dialog"]')) return;
    event.preventDefault();
    if (compact.value && !open.value) toggle();
    else {
        expanded.value = true;
        nextTick(() => shelf.value?.focusSearch());
    }
}

watch(compact, () => open.value = false);
watch(() => route.fullPath, () => picker.value?.close());
onMounted(() => document.addEventListener('keydown', searchGames));
onUnmounted(() => document.removeEventListener('keydown', searchGames));
</script>

<style scoped lang="scss">
h1 a { color: inherit; text-decoration: none; &:hover { color: var(--sav-accent-soft); } }
.browser { height: 100%; display: flex; }
section { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.results { flex: 1; min-height: 0; }
.scope, nav, button { display: flex; align-items: center; gap: var(--sav-gap); }
.scope { padding: 8px 16px 0; }
button {
    border: 0;
    background: transparent;
    font: 550 13px var(--font-family);
    color: var(--sav-accent-soft);
    cursor: pointer;
    min-width: 44px;
    min-height: 44px;
    justify-content: center;
    border-radius: var(--sav-radius);
    &:hover { background: var(--sav-selection); }
}
h1 { margin: 0; font-size: 21px; color: var(--sav-text); min-width: 0; overflow-wrap: anywhere; }
nav { padding: 0 24px; gap: 24px; border-bottom: 1px solid var(--sav-border); }
a {
    font-size: 13px;
    font-weight: 550;
    color: var(--sav-text-soft);
    text-decoration: none;
    line-height: 44px;
    &:hover { color: var(--sav-accent-soft); }
    &.router-link-active { color: var(--sav-text); box-shadow: inset 0 -2px var(--sav-accent); }
}
dialog {
    position: fixed;
    margin: auto auto 0;
    padding: 0;
    width: min(460px, 100%);
    max-width: 100%;
    height: 80dvh;
    background: var(--sav-panel);
    border: 0;
    border-radius: 14px 14px 0 0;
    &::backdrop { background: #05060bab; }
    .close { position: absolute; top: 7px; right: 10px; }
    :deep(h2) { padding-right: 42px; }
}
@include media-breakpoint-down(lg) {
    .scope { flex-direction: row-reverse; justify-content: space-between; padding-top: 2px; }
    button { flex: none; gap: 6px; }
    h1 { font-size: 17px; }
    nav { padding: 0 10px; gap: 6px; justify-content: space-around; }
    a { font-size: clamp(11px, 3.2vw, 13px); }
}
</style>
