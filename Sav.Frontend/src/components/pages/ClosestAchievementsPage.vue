<template>
    <div class="close-achievements">
        <div class="games-panel">
            <div class="search-container">
                <span class="pi pi-search search-icon" aria-hidden="true"></span>
                <InputText v-model="searchQuery" placeholder="Search games..." class="search-input"
                    aria-label="Search games" @keydown.esc="searchQuery = ''" />
                <button v-if="searchQuery" type="button" class="search-clear" aria-label="Clear search"
                    @click="searchQuery = ''">
                    <span class="pi pi-times" aria-hidden="true"></span>
                </button>
            </div>

            <div class="game-list-container">
                <ListBox v-model="selectedGame" :options="filteredGames" optionLabel="name" class="game-list"
                 listStyle="height:100%"
                    :virtualScrollerOptions="{ itemSize: 32 }" >
                    <template #option="slotProps">
                        <div class="game-list-item p-2">
                            <GameIconImage
                                :sources="[slotProps.option.gameIcon, gameCoverUrl(slotProps.option.appID), slotProps.option.logo, slotProps.option.gameLogoSmall]"
                                alt="Game icon" />
                            <span class="game-name" :title="slotProps.option.name">{{ slotProps.option.name }}</span>
                            <span v-if="'earnedCount' in slotProps.option && 'totalCount' in slotProps.option" class="game-progress">
                                {{ slotProps.option.earnedCount }}/{{ slotProps.option.totalCount }}
                            </span>
                        </div>
                    </template>
                </ListBox>
            </div>
        </div>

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

                <div v-else-if="gamesLoadError && !loading" class="list-state empty-state" role="alert">
                    <i class="pi pi-exclamation-triangle empty-icon" aria-hidden="true"></i>
                    <p class="empty-title">Could not load games.</p>
                    <p class="empty-detail">Check your connection and try again.</p>
                    <Button label="Try again" class="retry-button" :loading="gamesLoading" @click="retryGamesLoad" />
                </div>

                <div v-else-if="!loading" class="list-state empty-state">
                    <i class="pi pi-trophy empty-icon" aria-hidden="true"></i>
                    <p class="empty-title">{{ selectedGame ? (achievementSearch ? 'No achievements match your search.' : 'Nothing locked in this game.') : 'Choose a game to see its most common locked achievements.' }}</p>
                    <p class="empty-detail">{{ selectedGame ? (achievementSearch ? 'Try a shorter search, or clear it to see the full list.' : 'Every achievement in this game is already unlocked.') : 'Pick a game in the list to browse what is left to unlock.' }}</p>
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
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import Button from 'primevue/button';
import InputText from 'primevue/inputtext';
import ListBox from 'primevue/listbox';
import AchievementCard from '@/components/achievements/AchievementCard.vue';
import AchievementDetailDialog from '@/components/achievements/AchievementDetailDialog.vue';
import AchievementsToolbar from '@/components/achievements/AchievementsToolbar.vue';
import GameIconImage from '@/components/shared/GameIconImage.vue';
import type { AchievementComposite } from '@/models/API/AchievementComposite';
import { getAchievementsAsync, getAchievementGamesAsync, gameCoverUrl } from '@/api/api';
import { useCurrentUserStore } from '@/stores/currentUser';

const PAGE_SIZE = 100;
const SEARCH_DEBOUNCE_MS = 300;
const ACTIVE_ROW_KEY = 'sav-closest-active-row';

const currentUser = useCurrentUserStore();

interface GameOption {
    appID: string;
    name: string;
    gameIcon: string | null;
    logo: string | null;
    gameLogoSmall: string | null;
    earnedCount: number;
    totalCount: number;
}

const games = ref<GameOption[]>([]);
const searchQuery = ref("");
const selectedGame = ref<GameOption | null>(null);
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
const gamesLoading = ref(false);
const gamesLoadError = ref(false);

const scrollContainer = ref<HTMLElement | null>(null);

const isMoreAvailable = computed(() => closeAchievements.value.length < totalCount.value);
const countsLabel = computed(() => selectedGame.value && totalAchievements.value
    ? `${selectedGame.value.name} · ${earnedCount.value.toLocaleString()} of ${totalAchievements.value.toLocaleString()} earned`
    : '');

const filteredGames = computed(() => {
    if(games.value.length === 0)
        return [];

    if (!searchQuery.value) {
        return games.value;
    }

    const query = searchQuery.value.toLowerCase();
    return games.value.filter(game =>
        game.name.toLowerCase().includes(query)
    );
});


let gamesRequestToken = 0;

const fetchGames = async () => {
    const token = ++gamesRequestToken;
    const requestedSteamId = currentUser.steamId;
    gamesLoading.value = true;
    gamesLoadError.value = false;

    try {
        const response = await getAchievementGamesAsync(requestedSteamId ?? undefined, true);

        if (token !== gamesRequestToken || currentUser.steamId !== requestedSteamId)
            return false;

        if (!response.success || !response.data) {
            gamesLoadError.value = true;
            return false;
        }

        games.value = response.data
            .filter(game => !game.isCompleted)
            .map(game => ({
                appID: game.appID,
                name: game.name,
                gameIcon: game.gameIcon,
                logo: game.logo,
                gameLogoSmall: game.gameLogoSmall,
                earnedCount: game.earnedCount,
                totalCount: game.totalCount,
            }));
        return true;
    } finally {
        if (token === gamesRequestToken)
            gamesLoading.value = false;
    }
};

const retryGamesLoad = async () => {
    await fetchGames();
};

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
            excludeCompleted: true,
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

const reloadForCurrentUserAsync = async () => {
    ++gamesRequestToken;
    ++requestToken;
    games.value = [];
    selectedGame.value = null;
    closeAchievements.value = [];
    currentPage.value = 1;
    totalCount.value = 0;
    earnedCount.value = 0;
    totalAchievements.value = 0;
    loadError.value = false;
    gamesLoadError.value = false;
    await fetchGames();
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

watch(selectedGame, () => {
    resetAchievements();
});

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

onMounted(() => {
    fetchGames();
});

onUnmounted(() => {
    rememberActiveRow();
    clearTimeout(searchTimer);
});

watch(() => currentUser.steamId, reloadForCurrentUserAsync);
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

.games-panel {
    width: 232px;
    flex-shrink: 0;
    background-color: var(--sav-bg, #101116);
    border-right: 1px solid var(--sav-border, #282932);
    display: flex;
    flex-direction: column;
    min-height: 0;

    @include media-breakpoint-down(md) {
        width: 100%;
        height: 180px;
        border-right: none;
        border-bottom: 1px solid var(--sav-border, #282932);
    }
}

.search-container {
    position: relative;
    display: flex;
    align-items: center;
    flex-shrink: 0;
    padding: 8px;
    background-color: var(--sav-panel, #15161e);
    border-bottom: 1px solid var(--sav-border, #282932);
}

.search-icon {
    position: absolute;
    left: 17px;
    font-size: 12px;
    color: var(--sav-text-muted, #a4a6b6);
    pointer-events: none;
}

.search-input {
    width: 100%;
    min-width: 0;
    min-height: 36px;
    padding: 0 26px 0 27px;
    background-color: var(--sav-bg, #101116);
    color: var(--sav-text, #f5f5fb);
    border: 1px solid var(--sav-border, #282932);
    border-radius: 4px;
    font-family: inherit;
    font-size: 12px;
    transition: border-color 0.15s ease, box-shadow 0.15s ease;
}

.search-input::placeholder {
    color: var(--sav-text-muted, #a4a6b6);
}

.search-input:enabled:hover {
    border-color: var(--sav-border, #282932);
}

.search-input:enabled:focus {
    border-color: var(--sav-accent, #a588ff);
    box-shadow: 0 0 0 2px rgba(165, 136, 255, 0.25);
}

.search-clear {
    position: absolute;
    right: 15px;
    display: flex;
    align-items: center;
    justify-content: center;
    width: 16px;
    height: 16px;
    padding: 0;
    border: none;
    border-radius: 50%;
    background-color: transparent;
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 10px;
    line-height: 1;
    cursor: pointer;
}

.search-clear:hover {
    background-color: var(--sav-panel-raised, #262430);
    color: var(--sav-text, #f5f5fb);
}

.game-list-container {
    position: relative;
    flex-grow: 1;
    overflow: hidden;
}

:deep(.game-list) {
    background-color: var(--sav-bg, #101116);
    border: none;
    height: 100%;
}

/* nowrap option labels must not widen the virtual list past the panel */
:deep(.p-virtualscroller-content) {
    max-width: 100%;
}

:deep(.p-listbox-item) {
    padding: 0;
}

.game-list-item {
    display: flex;
    align-items: center;
    gap: 6px;
    padding: 5px;
    min-width: 0;
}

.game-name {
    flex: 1;
    min-width: 0;
    color: var(--sav-text, #f5f5fb);
    font-weight: bold;
    font-size: 11px;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
}

.game-progress {
    flex-shrink: 0;
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 11px;
    font-variant-numeric: tabular-nums;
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
