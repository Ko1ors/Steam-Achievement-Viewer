<template>
    <div class="close-achievements">
        <div class="achievements-panel">
            <div class="controls">
                <button :aria-pressed="locked" @click="changeStatus(true)">Locked
                    <span v-if="totalAchievements">{{ totalAchievements - earnedCount }}</span>
                </button>
                <button :aria-pressed="!locked" @click="changeStatus(false)">Unlocked
                    <span v-if="totalAchievements">{{ earnedCount }}</span>
                </button>
                <input v-model="achievementSearchInput" type="search" placeholder="Search" aria-label="Search achievements" />
                <select :value="sort" aria-label="Sort achievements" @change="changeSort">
                    <option value="GlobalRateDesc">Most Common</option>
                    <option value="GlobalRateAsc">Rarest first</option>
                    <option value="NameAsc">Name A-Z</option>
                    <option v-if="!locked" value="NewestFirst">Newest first</option>
                    <option v-if="!locked" value="OldestFirst">Oldest first</option>
                </select>
            </div>
            <div class="columns">
                <span>Achievement {{ achievementSearch && !loading ? '(' + totalCount + ')' : '' }}</span>
                <span><i class="pi pi-globe"></i> Global unlock rate</span>
            </div>

            <div ref="scrollContainer" class="achievements-scroll" @scroll="rememberActiveRow">
                <p v-if="loading && !achievements.length" class="list-state" role="status">Loading achievements…</p>

                <div v-else-if="achievements.length" class="achievements-list">
                    <AchievementCard v-for="achievement in achievements" :key="`${achievement.appID}-${achievement.apiname}`"
                        :achievement="achievement" :show-game="!appId" :show-unlock-time="!locked"
                        @select="selectedAchievement = $event" />
                </div>

                <div v-else-if="loadError && !loading" class="list-state empty-state" role="alert">
                    <i class="pi pi-exclamation-triangle empty-icon" aria-hidden="true"></i>
                    <p class="empty-title">Could not load achievements.</p>
                    <p class="empty-detail">Check your connection and try again.</p>
                    <Button label="Try again" class="retry-button" :loading="loading" @click="retryLoad" />
                </div>

                <p v-else-if="appId && library.loading" class="list-state" role="status">Loading games…</p>
                <div v-else-if="appId && library.failed" class="list-state empty-state" role="alert">
                    <p>Could not load games.</p>
                    <Button label="Try again" @click="library.refresh" />
                </div>

                <div v-else-if="!loading" class="list-state empty-state">
                    <i class="pi pi-trophy empty-icon" aria-hidden="true"></i>
                    <p class="empty-title">{{ emptyMessage }}</p>
                    <button v-if="achievementSearch" @click="achievementSearchInput = ''">Clear search</button>
                </div>

                <div v-if="loadingMore" class="list-state list-loading" role="status">Loading more…</div>
            </div>

            <div class="load-more-container" v-if="isMoreAvailable && achievements.length">
                <Button :label="loadError ? 'Retry loading more' : 'Load more'" class="load-more" size="large" :loading="loadingMore" @click="loadMoreAchievements" />
            </div>
        </div>

        <AchievementDetailDialog :achievement="selectedAchievement" @close="selectedAchievement = null" />
    </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onUnmounted, ref, watch } from 'vue';
import Button from 'primevue/button';
import { useGameLibrary } from '@/stores/gameLibrary';
import AchievementCard from '@/components/achievements/AchievementCard.vue';
import AchievementDetailDialog from '@/components/achievements/AchievementDetailDialog.vue';
import { useRoute, useRouter } from 'vue-router';
import { PageTypes } from '@/helpers/routing';
import type { AchievementSortKey } from '@/models/API/AchievementsPage';
import type { AchievementComposite } from '@/models/API/AchievementComposite';
import { getAchievementsAsync } from '@/api/api';
import { useCurrentUserStore } from '@/stores/currentUser';

const PAGE_SIZE = 100;
const SEARCH_DEBOUNCE_MS = 300;
const ACTIVE_ROW_KEY = 'sav-closest-active-row';

const currentUser = useCurrentUserStore();

const library = useGameLibrary();
const selectedGame = computed(() => library.selected);
const achievements = ref<AchievementComposite[]>([]);
const selectedAchievement = ref<AchievementComposite | null>(null);
const achievementSearchInput = ref('');
const achievementSearch = ref('');
const currentPage = ref(1);
const totalCount = ref(0);
const earnedCount = ref(0);
const totalAchievements = ref(0);
const loading = ref(false);
const loadingMore = ref(false);
const loadError = ref(false);
const scrollContainer = ref<HTMLElement | null>(null);

const isMoreAvailable = computed(() => achievements.value.length < totalCount.value);
const route = useRoute();
const router = useRouter();
const appId = computed(() => typeof route.query.appId === 'string' ? route.query.appId : undefined);
const locked = computed(() => route.path !== PageTypes.RecentlyUnlocked);
const sort = computed<AchievementSortKey>(() => {
    const value = route.query.sort;
    if (value === 'NameAsc' || value === 'GlobalRateAsc' || value === 'GlobalRateDesc') return value;
    if (!locked.value) return value === 'OldestFirst' ? value : 'NewestFirst';
    return route.path === PageTypes.RarestAchievements ? 'GlobalRateAsc' : 'GlobalRateDesc';
});
const emptyMessage = computed(() => {
    if (appId.value && !selectedGame.value) return 'Choose a game from your library.';
    if (achievementSearch.value) return 'No achievements match your search.';
    return locked.value ? 'No locked achievements.' : 'No achievements unlocked yet.';
});

function changeStatus(showLocked: boolean) {
    if (showLocked === locked.value) return;
    const common = appId.value ? PageTypes.ClosestAchievements : PageTypes.AllClosestAchievements;
    router.push({ path: showLocked ? common : PageTypes.RecentlyUnlocked, query: { ...route.query, sort: undefined } });
}

function changeSort(event: Event) {
    const value = (event.target as HTMLSelectElement).value;
    const common = appId.value ? PageTypes.ClosestAchievements : PageTypes.AllClosestAchievements;
    const path = locked.value ? (value === 'GlobalRateAsc' ? PageTypes.RarestAchievements : common) : PageTypes.RecentlyUnlocked;
    router.push({ path, query: { ...route.query, sort: locked.value && value !== 'NameAsc' ? undefined : value } });
}

let requestToken = 0;

const loadAchievements = async (append: boolean = false) => {
    if (appId.value && !selectedGame.value)
        return false;

    const token = ++requestToken;
    const requestedSteamId = currentUser.steamId;
    const requestedAppId = appId.value;
    const requestedSearch = achievementSearch.value;

    if (append)
        loadingMore.value = true;
    else
        loading.value = true;

    try {
        const response = await getAchievementsAsync({
            steamId: requestedSteamId ?? undefined,
            appId: requestedAppId,
            locked: locked.value,
            excludeCompleted: !requestedAppId && locked.value && sort.value === 'GlobalRateDesc',
            sort: sort.value,
            search: requestedSearch || undefined,
            page: append ? currentPage.value + 1 : 1,
            count: PAGE_SIZE,
            silent: true,
        });

        if (token !== requestToken || currentUser.steamId !== requestedSteamId || appId.value !== requestedAppId)
            return false;

        if (!response.success || !response.data) {
            loadError.value = true;
            return false;
        }

        if (append) currentPage.value++;
        loadError.value = false;
        achievements.value = append
            ? [...achievements.value, ...(response.data.items ?? [])]
            : (response.data.items ?? []);
        totalCount.value = response.data.totalCount ?? 0;
        earnedCount.value = response.data.earnedCount ?? 0;
        totalAchievements.value = response.data.totalAchievements ?? 0;
        return true;
    } finally {
        if (token === requestToken) {
            loading.value = false;
            loadingMore.value = false;
        }
    }
};

const loadMoreAchievements = async () => {
    if (loading.value || loadingMore.value || !isMoreAvailable.value)
        return;
    await loadAchievements(true);
};

const retryLoad = () => loadAchievements();

const resetAchievements = async () => {
    ++requestToken;
    loading.value = false;
    loadingMore.value = false;
    selectedAchievement.value = null;
    achievements.value = [];
    currentPage.value = 1;
    totalCount.value = 0;
    earnedCount.value = selectedGame.value?.earnedCount ?? 0;
    totalAchievements.value = selectedGame.value?.totalCount ?? 0;
    loadError.value = false;
    if (scrollContainer.value)
        scrollContainer.value.scrollTop = 0;
    await loadAchievements(false);
    await nextTick();
    restoreActiveRow();
};

function rememberActiveRow() {
    const container = scrollContainer.value;
    if (!container)
        return;

    const containerRect = container.getBoundingClientRect();
    let bestKey: string | null = null;
    let bestDistance = Infinity;

    container.querySelectorAll<HTMLElement>('[data-achievement-key]').forEach(row => {
        const rect = row.getBoundingClientRect();
        if (rect.bottom < containerRect.top || rect.top > containerRect.bottom)
            return;
        const distance = Math.abs(rect.top - containerRect.top);
        if (distance < bestDistance) {
            bestDistance = distance;
            bestKey = row.dataset.achievementKey ?? null;
        }
    });

    if (bestKey) {
        try {
            localStorage.setItem(ACTIVE_ROW_KEY, bestKey);
        } catch {
        }
    }
}

function restoreActiveRow() {
    try {
        const key = localStorage.getItem(ACTIVE_ROW_KEY);
        if (!key)
            return;
        scrollContainer.value
            ?.querySelector<HTMLElement>(`[data-achievement-key="${CSS.escape(key)}"]`)
            ?.scrollIntoView({ block: 'start' });
    } catch {
    }
}

watch([locked, sort, () => selectedGame.value?.appID, () => selectedGame.value?.earnedCount, () => currentUser.steamId], () => {
    resetAchievements();
}, { immediate: true });

let searchTimer: ReturnType<typeof setTimeout> | undefined;
watch(achievementSearchInput, value => {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => {
        if (value.trim() === achievementSearch.value)
            return;
        achievementSearch.value = value.trim();
        resetAchievements();
    }, SEARCH_DEBOUNCE_MS);
});

onUnmounted(() => {
    rememberActiveRow();
    clearTimeout(searchTimer);
});

</script>

<style scoped lang="scss">
.controls, .columns {
    display: flex;
    align-items: center;
    gap: 16px;
    border-bottom: 1px solid var(--sav-border);
}
.controls {
    button, select, input {
        color: var(--sav-text-soft);
        font: 500 13px var(--font-family);
        background: var(--sav-bg);
        border: 0;
        min-height: 44px;
        padding: 0;
        cursor: pointer;
    }
    button:hover, button[aria-pressed=true] { color: var(--sav-text); }
    button[aria-pressed=true] { box-shadow: inset 0 -3px var(--sav-accent); }
    span { padding: 3px 5px; background: var(--sav-panel-raised); border-radius: 5px; font-size: 11px; }
    [aria-pressed=true] span { background: var(--sav-selection); color: var(--sav-accent-soft); }
    input, select {
        min-height: 34px;
        border-radius: 6px;
        border: 1px solid var(--sav-input-border);
        padding: 0 8px;
        color: var(--sav-text);
    }
    input { margin-left: auto; min-width: 0; width: min(28%, 250px); cursor: text; }
}
.columns, .achievements-scroll {
    box-sizing: border-box;
    scrollbar-gutter: stable;
    padding-inline-end: clamp(12px, 1.3vw, 20px);
}
.columns {
    overflow: hidden;
    justify-content: space-between;
    color: var(--sav-text-soft);
    font-size: 12px;
    padding-block: 7px;
    i { font-size: inherit; margin-right: 4px; }
}
@media (max-width: 720px) {
    .controls {
        display: grid;
        grid-template-columns: 1fr 1fr;
        gap: 0 10px;
        padding-bottom: 6px;
        input, select { order: 1; min-height: 40px; }
        input { width: 100%; }
        select { min-width: 0; }
        button { font-size: 12px; }
    }
}
.close-achievements {
    display: flex;
    height: 100%;
    min-height: 0;
    background-color: var(--sav-bg);
    padding: 0 3%;
    box-sizing: border-box;
    color: var(--sav-text, #f5f5fb);

    @include media-breakpoint-down(md) {
        flex-direction: column;
        gap: 8px;
        padding: 0 10px;
    }
}

.achievements-panel {
    flex: 1;
    min-width: 0;
    min-height: 0;
    display: flex;
    flex-direction: column;
    background-color: var(--sav-bg, #101116);
}

.achievements-scroll {
    flex: 1;
    min-height: 0;
    width: 100%;
    overflow-y: auto;
    overscroll-behavior: contain;
}

.achievements-list {
    display: flex;
    flex-direction: column;
    align-items: stretch;

    margin: 0 auto;
    padding: 0 0 24px;
    box-sizing: border-box;
}

.list-state {
    padding: 32px 20px;
    text-align: center;
    color: var(--sav-text-muted, #a4a6b6);
}

.empty-state {
    .empty-icon {
        display: block;
        margin-bottom: 10px;
        color: var(--sav-accent, #a588ff);
        font-size: 34px;
    }

    .empty-title {
        margin: 0;
        color: var(--sav-text, #f5f5fb);
        font-size: 16px;
        font-weight: 700;
    }

    .empty-detail {
        margin: 6px 0 0;
        font-size: 13px;
    }
}

.list-loading {
    padding: 16px;
}

.retry-button {
    margin-top: 16px;
}

.load-more-container {
    display: flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    min-height: 60px;
    padding: 8px;
    background-color: var(--sav-bg, #101116);
}

.load-more {
    width: 200px;
    min-height: 44px;
    font-size: 16px;
}
</style>
