<template>
    <aside id="app-sidebar" aria-label="Game library">
        <h2>My games <small>{{ library.games.length }}</small>
        </h2>
        <label>
            <i class="pi pi-search"></i>
            <input ref="search" v-model="query" type="search" placeholder="Search games" aria-label="Search games"
                @keydown.esc.stop="query ? query = '' : emit('close')" />
            <kbd v-if="!query">/</kbd>
        </label>
        <RouterLink class="all" :class="{ selected: !route.query.appId }" active-class="" :to="scope()" @click="emit('close')">
            <i class="pi pi-th-large"></i> All games
        </RouterLink>
        <p v-if="library.failed" role="alert">Could not load games. <button @click="library.refresh">Retry</button></p>
        <p v-else-if="library.loading && !games.length" role="status">Loading games…</p>
        <p v-else-if="!games.length">{{ query ? 'No matching games.' : 'No games with achievements yet.' }}</p>
        <div ref="shelf" class="shelf" role="region" aria-label="Games">
            <div class="rows" :style="{ height: virtualizer.getTotalSize() + 'px' }">
                <div v-for="{ row, item } in visibleGames" :key="item.appID" :ref="measureRow"
                    :data-index="row.index" class="row" :style="{ transform: 'translateY(' + row.start + 'px)' }">
                    <RouterLink v-slot="{ href, navigate }" custom :to="scope(item.appID)">
                        <a class="game" :href="href"
                            :class="{ selected: isSelected(item.appID) }"
                            :aria-current="isSelected(item.appID) ? 'page' : undefined"
                            @click="navigate($event); emit('close')">
                            <GameCoverImage :sources="[libraryCoverUrl(item.appID), item.gameIcon]" alt="">
                                <template #fallback><i class="pi pi-image cover"></i></template>
                            </GameCoverImage>
                            <span class="title">{{ item.name }}
                                <span class="progress">{{ item.earnedCount }} / {{ item.totalCount }}</span>
                            </span>
                            <i v-if="item.isCompleted" class="pi pi-trophy" aria-label="Perfect"></i>
                        </a>
                    </RouterLink>
                </div>
            </div>
        </div>
        <footer v-if="build.info">
            <a v-if="build.info.commitUrl" :href="build.info.commitUrl" target="_blank" rel="noopener noreferrer">{{ build.info.display }}</a>
            <span v-else>{{ build.info.display }}</span>
        </footer>
    </aside>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch, type ComponentPublicInstance } from 'vue';
import { useRoute } from 'vue-router';
import { useVirtualizer } from '@tanstack/vue-virtual';
import GameCoverImage from '@/components/shared/GameCoverImage.vue';
import { libraryCoverUrl } from '@/api/api';
import { PageTypes } from '@/helpers/routing';
import { useGameLibrary } from '@/stores/gameLibrary';
import { useBuildInfoStore } from '@/stores/buildInfo';
import { useCurrentUserStore } from '@/stores/currentUser';

const emit = defineEmits<{ close: [] }>();
const route = useRoute();
const library = useGameLibrary();
const user = useCurrentUserStore();
const build = useBuildInfoStore();
const query = ref('');
const search = ref<HTMLInputElement>();
const isSelected = (id: string) => String(id) === route.query.appId;
function scope(appId?: string) {
    const common = appId ? PageTypes.ClosestAchievements : PageTypes.AllClosestAchievements;
    const path = route.path === PageTypes.RarestAchievements || route.path === PageTypes.RecentlyUnlocked
        ? route.path : common;
    return { path, query: { ...route.query, appId } };
}
const games = computed(() => {
    const term = query.value.trim().toLowerCase();
    return term ? library.games.filter(g => g.name.toLowerCase().includes(term)) : library.games;
});
const shelf = ref<HTMLElement>();
const virtualizer = useVirtualizer(computed(() => {
    const items = games.value;
    return {
        count: items.length,
        getScrollElement: () => shelf.value ?? null,
        getItemKey: (index: number) => items[index].appID,
        estimateSize: () => 64,
        overscan: 5,
    };
}));
const visibleGames = computed(() => virtualizer.value.getVirtualItems().map(row => ({
    row, item: games.value[row.index],
})));
function measureRow(element: Element | ComponentPublicInstance | null) {
    if (element instanceof HTMLElement) virtualizer.value.measureElement(element);
}
watch(query, () => virtualizer.value.scrollToOffset(0));
watch(() => user.steamId, () => query.value = '');
onMounted(() => void build.loadAsync());
defineExpose({ focusSearch: () => search.value?.focus() });
</script>

<style scoped lang="scss">
aside {
    display: flex;
    flex-direction: column;
    flex: none;
    width: var(--sav-shelf);
    padding: 0 var(--sav-gap);
    border-right: 1px solid var(--sav-border);
    background: var(--sav-panel);
    color: var(--sav-text);
    font-size: 13px;
    overflow: auto;
}
h2, label, a { display: flex; align-items: center; gap: var(--sav-gap); }
h2 { margin: 18px 8px 14px; font-size: 19px; letter-spacing: -.5px; }
small, kbd { padding: 3px 6px; background: var(--sav-panel-raised); border-radius: 5px; font: 550 11px var(--font-family); color: var(--sav-text-soft); }
small { margin-left: auto; }
label {
    margin: 0 6px 8px;
    border: 1px solid var(--sav-input-border);
    background: var(--sav-bg);
    color: var(--sav-text-muted);
    border-radius: var(--sav-radius);
    padding: 0 10px;
}
label:focus-within { border-color: var(--sav-accent); }
input { background: none; color: var(--sav-text); height: 36px; border: 0; outline: none; font: inherit; min-width: 0; flex: 1; }
input::placeholder { color: var(--sav-text-muted); }
a { color: inherit; text-decoration: none; padding: 0 10px; font-weight: 550; border-radius: var(--sav-radius); }
a:hover { background: var(--sav-hover); }
a:focus-visible { outline-offset: -2px; }
.all { min-height: 44px; margin-bottom: 8px; }
.shelf { flex: 1; min-height: 100px; overflow-y: auto; overflow-anchor: none; border-top: 1px solid var(--sav-border); }
.rows { position: relative; }
.row { position: absolute; inset: 0 0 auto; }
.game { min-height: 64px; padding-block: 8px; }
.selected {
    position: relative;
    background: var(--sav-selection);

    &::before {
        content: '';
        position: absolute;
        left: 0;
        top: 50%;
        transform: translateY(-50%);
        width: 3px;
        height: 28px;
        border-radius: 2px;
        background: var(--sav-accent);
    }
}
.game :deep(img), .cover { flex: none; width: 32px; height: 48px; object-fit: contain; border-radius: 4px; background: var(--sav-bg); }
.cover { display: grid; place-items: center; }
.title { min-width: 0; overflow-wrap: anywhere; line-height: 1.35; }
.progress { display: block; color: var(--sav-text-muted); font-weight: 450; margin-top: 4px; font-size: 12px; }
.pi-trophy { margin-left: auto; color: var(--sav-accent-soft); }
footer { padding: 10px; color: var(--sav-text-muted); font-size: 11px; }
button { margin-left: auto; background: none; color: var(--sav-accent-soft); border: none; min-height: 44px; min-width: 44px; cursor: pointer; }
@include media-breakpoint-down(lg) {
    aside { width: 100%; height: 100%; }
    input { height: 44px; font-size: 16px; }
}
</style>
