<template>
    <div class="recently-unlocked">
        <AchievementsToolbar
            v-model:search="searchInput"
            searchable
            :search-placeholder="appId ? 'Search name or description...' : 'Search name, description or game...'"
            :subtitle="countsLabel"
            :total-count="totalCount" />

        <div ref="scrollContainer" class="achievements-scroll" @scroll="rememberActiveRow">
            <p v-if="loading && !achievements.length" class="list-state" role="status">Loading achievements…</p>

            <div v-else-if="achievements.length" class="achievements-list">
                <AchievementCard v-for="achievement in achievements" :key="`${achievement.appID}-${achievement.apiname}`"
                    :achievement="achievement" show-unlock-time :show-game="!appId" @select="selectedAchievement = $event" />
            </div>

            <div v-else-if="loadError && !loading" class="list-state empty-state" role="alert">
                <i class="pi pi-exclamation-triangle empty-icon" aria-hidden="true"></i>
                <p class="empty-title">Could not load achievements.</p>
                <p class="empty-detail">Check your connection and try again.</p>
                <Button label="Try again" class="retry-button" :loading="loading" @click="retryLoad" />
            </div>

            <div v-else-if="!loading" class="list-state empty-state">
                <i class="pi pi-trophy empty-icon" aria-hidden="true"></i>
                <p class="empty-title">{{ search ? 'No achievements match your search.' : 'Nothing unlocked yet.' }}</p>
                <p class="empty-detail">{{ search ? 'Try a shorter search, or clear it to see the full list.' : 'Unlocked achievements will appear here.' }}</p>
            </div>

            <div v-if="loadingMore" class="list-state list-loading" role="status">Loading more…</div>
        </div>

        <div class="load-more-container" v-if="isMoreAvailable && achievements.length">
            <Button label="Load more" class="load-more" size="large" :loading="loadingMore" @click="loadMoreAchievements" />
        </div>

        <AchievementDetailDialog :achievement="selectedAchievement" @close="selectedAchievement = null" />
    </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue';
import Button from 'primevue/button';
import { AchievementComposite } from '@/models/API/AchievementComposite';
import { getAchievementsAsync } from '@/api/api';
import AchievementCard from '@/components/achievements/AchievementCard.vue';
import AchievementDetailDialog from '@/components/achievements/AchievementDetailDialog.vue';
import AchievementsToolbar from '@/components/achievements/AchievementsToolbar.vue';
import { useCurrentUserStore } from '@/stores/currentUser';

const { appId } = defineProps<{ appId?: string }>();

const PAGE_SIZE = 100;
const SEARCH_DEBOUNCE_MS = 300;
const ACTIVE_ROW_KEY = 'sav-recently-unlocked-active-row';

const currentUser = useCurrentUserStore();

const achievements = ref<AchievementComposite[]>([]);
const selectedAchievement = ref<AchievementComposite | null>(null);
const searchInput = ref('');
const search = ref('');
const currentPage = ref(1);
const totalCount = ref(0);
const earnedCount = ref(0);
const totalAchievements = ref(0);
const loading = ref(false);
const loadingMore = ref(false);
const hasLoaded = ref(false);
const loadError = ref(false);

const scrollContainer = ref<HTMLElement | null>(null);

const isMoreAvailable = computed(() => achievements.value.length < totalCount.value);
const countsLabel = computed(() => hasLoaded.value && totalAchievements.value
    ? `${earnedCount.value.toLocaleString()} of ${totalAchievements.value.toLocaleString()} earned`
    : '');

let requestToken = 0;

const fetchAchievements = async (append: boolean) => {
    const token = ++requestToken;
    const requestedSteamId = currentUser.steamId;
    const requestedSearch = search.value;

    if (append)
        loadingMore.value = true;
    else
        loading.value = true;

    try {
        const response = await getAchievementsAsync({
            steamId: requestedSteamId ?? undefined,
            appId,
            locked: false,
            sort: 'NewestFirst',
            search: requestedSearch || undefined,
            page: currentPage.value,
            count: PAGE_SIZE,
            silent: true,
        });

        if (token !== requestToken || currentUser.steamId !== requestedSteamId)
            return false;

        if (!response.success || !response.data) {
            loadError.value = true;
            return false;
        }

        loadError.value = false;
        hasLoaded.value = true;
        achievements.value = append ? [...achievements.value, ...(response.data.items ?? [])] : (response.data.items ?? []);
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
    const loaded = await fetchAchievements(true);

    if (!loaded)
        currentPage.value--;
};

const retryLoad = async () => {
    if (loading.value || loadingMore.value)
        return;

    const append = !!achievements.value.length && isMoreAvailable.value;
    if (append)
        currentPage.value++;

    const loaded = await fetchAchievements(append);

    if (!loaded && append)
        currentPage.value--;
};

const reloadForCurrentUserAsync = async () => {
    ++requestToken;
    achievements.value = [];
    currentPage.value = 1;
    totalCount.value = 0;
    earnedCount.value = 0;
    totalAchievements.value = 0;
    hasLoaded.value = false;
    loadError.value = false;
    if (scrollContainer.value)
        scrollContainer.value.scrollTop = 0;
    await fetchAchievements(false);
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

let searchTimer: ReturnType<typeof setTimeout> | undefined;
watch(searchInput, value => {
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => {
        if (value.trim() === search.value)
            return;
        search.value = value.trim();
        currentPage.value = 1;
        achievements.value = [];
        totalCount.value = 0;
        loadError.value = false;
        fetchAchievements(false);
    }, SEARCH_DEBOUNCE_MS);
});

onMounted(async () => {
    await fetchAchievements(false);
    await nextTick();
    restoreActiveRow();
});

onUnmounted(() => {
    rememberActiveRow();
    clearTimeout(searchTimer);
});

watch(() => currentUser.steamId, reloadForCurrentUserAsync);
</script>

<style scoped lang="scss">
.recently-unlocked {
    display: flex;
    flex-direction: column;
    height: 100%;
    min-height: 0;
    background-color: var(--sav-bg, #101116);
    color: var(--sav-text, #f5f5fb);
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
