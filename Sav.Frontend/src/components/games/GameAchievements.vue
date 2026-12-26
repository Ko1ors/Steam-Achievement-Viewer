<template>
    <section aria-label="Achievements">
        <div class="controls">
            <button :aria-pressed="locked" @click="changeStatus(true)">Locked
                <span>{{ game.totalCount - game.earnedCount }}</span>
            </button>
            <button :aria-pressed="!locked" @click="changeStatus(false)">Unlocked
                <span>{{ game.earnedCount }}</span>
            </button>
            <input v-model="input" type="search" placeholder="Search" aria-label="Search achievements" />
            <select :value="sort" aria-label="Sort achievements" @change="changeSort">
                <option value="GlobalRateDesc">Most Common</option>
                <option value="GlobalRateAsc">Rarest first</option>
                <option value="NameAsc">Name A-Z</option>
                <option v-if="!locked" value="NewestFirst">Newest first</option>
                <option v-if="!locked" value="OldestFirst">Oldest first</option>
            </select>
        </div>
        <div class="columns">
            <span>Achievement {{ search && !loading ? '(' + totalCount + ')' : '' }}</span>
            <span><i class="pi pi-globe"></i> Global unlock rate</span>
        </div>

        <div ref="scroll" class="achievements-scroll">
            <AchievementCard v-for="item in items" :key="item.apiname" :achievement="item"
                :show-unlock-time="!locked" @select="selected = $event" />
            <p v-if="loading" role="status">Loading achievements…</p>
            <div v-else-if="failed" role="alert">
                <p>Could not load achievements.</p>
                <Button label="Try again" @click="load()" />
            </div>
            <p v-else-if="!items.length">
                {{ search ? 'No achievements match your search.' : locked ? 'No locked achievements.' : 'No achievements unlocked yet.' }}
            </p>
            <Button v-else-if="items.length < totalCount" label="Load more" @click="load()" />
        </div>
        <AchievementDetailDialog :achievement="selected" @close="selected = null" />
    </section>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import Button from 'primevue/button';
import AchievementCard from '@/components/achievements/AchievementCard.vue';
import AchievementDetailDialog from '@/components/achievements/AchievementDetailDialog.vue';
import { getAchievementsAsync } from '@/api/api';
import type { AchievementComposite } from '@/models/API/AchievementComposite';
import type { AchievementSortKey } from '@/models/API/AchievementsPage';
import type { GameDetails } from '@/models/API/GameDetails';
import { useCurrentUserStore } from '@/stores/currentUser';

const props = defineProps<{ game: GameDetails }>();
const route = useRoute();
const router = useRouter();
const user = useCurrentUserStore();
const items = ref<AchievementComposite[]>([]);
const selected = ref<AchievementComposite | null>(null);
const scroll = ref<HTMLElement>();
const input = ref('');
const search = ref('');
const loading = ref(false);
const failed = ref(false);
const totalCount = ref(0);
let nextPage = 1;
let sequence = 0;

const locked = computed(() => {
    if (route.query.status === 'locked') return true;
    return route.query.status !== 'unlocked' && props.game.earnedCount < props.game.totalCount;
});
const sort = computed<AchievementSortKey>(() => {
    const value = route.query.sort;
    if (value === 'NameAsc' || value === 'GlobalRateAsc' || value === 'GlobalRateDesc') return value;
    if (locked.value) return 'GlobalRateDesc';
    return value === 'OldestFirst' ? value : 'NewestFirst';
});

function changeStatus(showLocked: boolean) {
    if (showLocked !== locked.value)
        router.push({ query: { status: showLocked ? 'locked' : 'unlocked' } });
}

function changeSort(event: Event) {
    router.push({ query: { ...route.query, sort: (event.target as HTMLSelectElement).value } });
}

async function load() {
    const steamId = user.steamId;
    if (!steamId || loading.value) return;
    const token = ++sequence;
    loading.value = true;
    failed.value = false;
    const response = await getAchievementsAsync({
        steamId, appId: props.game.appID, locked: locked.value, sort: sort.value,
        search: search.value || undefined, page: nextPage, count: 100, silent: true,
    });
    if (token !== sequence || user.steamId !== steamId) return;
    loading.value = false;
    if (!response.success || !response.data) {
        failed.value = true;
        return;
    }
    items.value.push(...response.data.items);
    totalCount.value = response.data.totalCount;
    nextPage++;
}

watch(input, (value, _, cleanup) => {
    const timer = setTimeout(() => search.value = value.trim(), 300);
    cleanup(() => clearTimeout(timer));
});

watch([() => props.game, locked, sort, search], () => {
    items.value = [];
    selected.value = null;
    nextPage = 1;
    loading.value = false;
    if (scroll.value) scroll.value.scrollTop = 0;
    void load();
}, { immediate: true });
</script>

<style scoped lang="scss">
section {
    display: flex;
    flex-direction: column;
    height: 100%;
    padding: 0 3%;
    color: var(--sav-text);
}
.achievements-scroll {
    overflow-y: auto;
    flex: 1;
    > p, [role="alert"] { text-align: center; padding: 20px; }
    > button { display: block; margin: 16px auto; }
}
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
</style>
