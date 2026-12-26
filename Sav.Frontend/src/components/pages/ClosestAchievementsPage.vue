<template>
    <div class="close-achievements">
        <div class="achievements-panel">
            <AchievementsToolbar
                v-model:search="achievementSearchInput"
                searchable
                search-placeholder="Search name or description..."
                :subtitle="countsLabel"
                :total-count="totalCount" />

            <div ref="scrollContainer" class="achievements-scroll" @scroll="rememberActiveRow">
                <p v-if="loading && !closeAchievements.length" class="list-state" role="status">Loading achievements…</p>

                <div v-else-if="closeAchievements.length" class="achievements-list">
                    <AchievementCard v-for="achievement in closeAchievements" :key="`${achievement.appID}-${achievement.apiname}`"
                        :achievement="achievement" @select="selectedAchievement = $event" />
                </div>

                <div v-else-if="loadError && !loading" class="list-state empty-state" role="alert">
                    <i class="pi pi-exclamation-triangle empty-icon" aria-hidden="true"></i>
                    <p class="empty-title">Could not load achievements.</p>
                    <p class="empty-detail">Check your connection and try again.</p>
                    <Button label="Try again" class="retry-button" :loading="loading" @click="retryLoad" />
                </div>

                <p v-else-if="library.loading" class="list-state" role="status">Loading games…</p>
                <div v-else-if="library.failed" class="list-state empty-state" role="alert">
                    <p>Could not load games.</p>
                    <Button label="Try again" @click="library.refresh" />
                </div>

                <div v-else-if="!loading" class="list-state empty-state">
                    <i class="pi pi-trophy empty-icon" aria-hidden="true"></i>
                    <p class="empty-title">{{ selectedGame ? (achievementSearch ? 'No achievements match your search.' : 'Nothing locked in this game.') : 'Choose a game to see its most common locked achievements.' }}</p>
                    <p class="empty-detail">{{ selectedGame ? (achievementSearch ? 'Try a shorter search, or clear it to see the full list.' : 'Every achievement in this game is already unlocked.') : 'Open My games and choose a title to browse its locked achievements.' }}</p>
                </div>

                <div v-if="loadingMore" class="list-state list-loading" role="status">Loading more…</div>
            </div>

            <div class="load-more-container" v-if="isMoreAvailable && closeAchievements.length">
                <Button label="Load more" class="load-more" size="large" :loading="loadingMore" @click="loadMoreAchievements" />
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
import AchievementsToolbar from '@/components/achievements/AchievementsToolbar.vue';
import type { AchievementComposite } from '@/models/API/AchievementComposite';
import { getAchievementsAsync } from '@/api/api';
import { useCurrentUserStore } from '@/stores/currentUser';

const PAGE_SIZE = 100;
const SEARCH_DEBOUNCE_MS = 300;
const ACTIVE_ROW_KEY = 'sav-closest-active-row';

const currentUser = useCurrentUserStore();

const library = useGameLibrary();
const selectedGame = computed(() => library.selected);
const closeAchievements = ref<AchievementComposite[]>([]);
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

const isMoreAvailable = computed(() => closeAchievements.value.length < totalCount.value);
const countsLabel = computed(() => {
    const game = selectedGame.value;
    if (!game) return '';
    const earned = totalAchievements.value ? earnedCount.value : game.earnedCount;
    const total = totalAchievements.value || game.totalCount;
    return earned.toLocaleString() + ' of ' + total.toLocaleString() + ' earned';
});

let requestToken = 0;

const loadAchievements = async (append: boolean = false) => {
    if (!selectedGame.value)
        return false;

    const token = ++requestToken;
    const requestedSteamId = currentUser.steamId;
    const requestedAppId = selectedGame.value.appID;
    const requestedSearch = achievementSearch.value;

    if (append)
        loadingMore.value = true;
    else
        loading.value = true;

    try {
        const response = await getAchievementsAsync({
            steamId: requestedSteamId ?? undefined,
            appId: requestedAppId,
            locked: true,
            excludeCompleted: false,
            sort: 'GlobalRateDesc',
            search: requestedSearch || undefined,
            page: currentPage.value,
            count: PAGE_SIZE,
            silent: true,
        });

        if (token !== requestToken || currentUser.steamId !== requestedSteamId || selectedGame.value?.appID !== requestedAppId)
            return false;

        if (!response.success || !response.data) {
            loadError.value = true;
            return false;
        }

        loadError.value = false;
        closeAchievements.value = append
            ? [...closeAchievements.value, ...(response.data.items ?? [])]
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
    currentPage.value++;
    const loaded = await loadAchievements(true);

    if (!loaded)
        currentPage.value--;
};

const retryLoad = async () => {
    if (loading.value || loadingMore.value || !selectedGame.value)
        return;

    const append = !!closeAchievements.value.length && isMoreAvailable.value;
    if (append)
        currentPage.value++;

    const loaded = await loadAchievements(append);

    if (!loaded && append)
        currentPage.value--;
};

const resetAchievements = async () => {
    ++requestToken;
    loading.value = false;
    loadingMore.value = false;
    selectedAchievement.value = null;
    closeAchievements.value = [];
    currentPage.value = 1;
    totalCount.value = 0;
    earnedCount.value = 0;
    totalAchievements.value = 0;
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

watch([() => selectedGame.value?.appID, () => selectedGame.value?.earnedCount, () => currentUser.steamId], () => {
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
.close-achievements {
    display: flex;
    height: 100%;
    min-height: 0;
    background-color: var(--sav-panel, #15161e);
    padding: 10px;
    box-sizing: border-box;
    color: var(--sav-text, #f5f5fb);

    @include media-breakpoint-down(md) {
        flex-direction: column;
        gap: 8px;
        padding: 8px;
    }
}

.achievements-panel {
    flex: 1;
    min-width: 0;
    min-height: 0;
    display: flex;
    flex-direction: column;
    background-color: var(--sav-bg, #101116);
    overflow: hidden;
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
    max-width: 960px;
    margin: 0 auto;
    padding: 8px 12px 24px;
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
