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
                <img v-if="art" :key="art" :src="art" alt="" @error="artIndex++" />
                <button type="button" aria-controls="app-sidebar" :aria-expanded="compact ? open : expanded"
                    :aria-label="compact ? 'Change game' : expanded ? 'Hide game library' : 'Show game library'"
                    @click="toggle">
                    <i :class="compact ? 'pi pi-chevron-down' : 'pi pi-bars'"></i>
                    <span v-if="compact">Change game</span>
                </button>
                <div class="title">
                    <h1>
                        <RouterLink v-if="library.selected" :to="gameDetailsLink(library.selected.appID)">
                            {{ library.selected.name }} <i class="pi pi-angle-right"></i>
                        </RouterLink>
                        <template v-else>{{ appId ? 'Game ' + appId : 'All games' }}</template>
                    </h1>
                    <template v-if="library.selected && library.selected.totalCount">
                        <div class="score">
                            <i class="pi pi-trophy"></i>
                            {{ library.selected.earnedCount }} of {{ library.selected.totalCount }} unlocked
                            <strong>{{ Math.round(progress) }}%</strong>
                        </div>
                        <div class="track" aria-hidden="true"><div :style="{ width: progress + '%' }"></div></div>
                    </template>
                </div>
            </div>
            <div class="results">
                <RouterView v-slot="{ Component }">
                    <component :is="Component" :key="appId" />
                </RouterView>
            </div>
        </section>
    </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import { useRoute } from 'vue-router';
import { gameCoverUrl, gameHeroUrl } from '@/api/api';
import { gameDetailsLink } from '@/helpers/routing';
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
const artIndex = ref(0);
const art = computed(() => {
    const game = library.selected;
    if (!game) return;
    return [gameHeroUrl(game.appID), game.logo, gameCoverUrl(game.appID)].filter(Boolean)[artIndex.value];
});
watch(() => library.selected?.appID, () => artIndex.value = 0);
const progress = computed(() => {
    const game = library.selected;
    return game?.totalCount ? 100 * game.earnedCount / game.totalCount : 0;
});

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
.browser { height: 100%; display: flex; }
section { flex: 1; min-width: 0; display: flex; flex-direction: column; }
.results { flex: 1; min-height: 0; }
.scope, button { display: flex; align-items: center; gap: var(--sav-gap); }
.scope {
    position: relative;
    isolation: isolate;
    padding: 14px 24px 14px 8px;
    background: var(--sav-bg);
    img {
        position: absolute;
        inset: 0;
        z-index: -1;
        width: 100%;
        height: 100%;
        object-fit: cover;
        object-position: center 40%;
        mask-image: linear-gradient(90deg, transparent 10%, #0003 35%, black 85%);
    }
}
.title { flex: 1; min-width: 0; text-shadow: 0 1px 5px var(--sav-bg); }
.score { display: flex; align-items: center; gap: 8px; margin: 6px 0 9px; font-size: 13px; }
.score i { color: var(--sav-accent); font-size: 14px; }
.track {
    width: min(320px, 100%);
    height: 6px;
    background: var(--sav-hover);
    transform: skew(-15deg);
    mask-image: repeating-linear-gradient(90deg, black 0 3px, transparent 3px 5px);
    div { height: 100%; background: var(--sav-accent); }
}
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
h1 a { color: inherit; text-decoration: none; &:hover { color: var(--sav-accent-soft); } }
h1 { margin: 0; font-size: 26px; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; color: var(--sav-text); min-width: 0; overflow-wrap: anywhere; }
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
    .scope { flex-direction: row-reverse; justify-content: space-between; padding: 10px 12px; img { opacity: .48; } }
    button { flex: none; gap: 6px; }
    h1 { font-size: 17px; }
    button { background: var(--sav-bg); padding: 0 9px; }
    .track { max-width: 180px; }
    .score { font-size: 12px; gap: 4px; flex-wrap: wrap; }
}
@media (max-height: 500px) {
    .score, .track { display: none; }
    .scope { padding-block: 0; }
}
</style>
