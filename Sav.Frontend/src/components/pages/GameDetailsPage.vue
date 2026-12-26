<template>
    <div class="details">
        <p v-if="loading" role="status">Loading game…</p>
        <div v-else-if="!game" role="alert">
            <p>{{ missing ? 'This game isn’t in your library.' : 'Could not load game details.' }}</p>
            <Button label="Try again" @click="load()" />
            <RouterLink :to="PageTypes.Home">Home</RouterLink>
        </div>
        <template v-else>
            <header>
                <GameCoverImage :sources="[gameHeroUrl(game.appID), game.logo, gameCoverUrl(game.appID)]" alt="" />
                <h1>{{ game.name }}</h1>
                <div class="facts">
                    <span v-if="game.hoursPlayed != null"><i class="pi pi-clock"></i> {{ game.hoursPlayed.toLocaleString() }} h played</span>
                    <span v-if="game.lastPlayedAt">Last played {{ new Date(game.lastPlayedAt).toLocaleDateString() }}</span>
                    <a :href="`https://store.steampowered.com/app/${game.appID}/`" target="_blank" rel="noopener noreferrer">
                        Steam Store <i class="pi pi-external-link"></i>
                    </a>
                </div>
                <div v-if="game.totalCount" class="progress">
                    <strong><i class="pi pi-trophy"></i> {{ game.earnedCount }} of {{ game.totalCount }} unlocked</strong>
                    <span>{{ game.earnedCount === game.totalCount ? 'Perfect' : Math.floor(progress) + '%' }}</span>
                    <div class="track"><div :style="{ width: progress + '%' }"></div></div>
                </div>
            </header>
            <div v-if="game.totalCount" class="list">
                <GameAchievements :game="game" />
            </div>
            <p v-else>No achievements to track for this game.</p>
        </template>
    </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useRoute } from 'vue-router';
import Button from 'primevue/button';
import { gameCoverUrl, gameHeroUrl, getGameDetailsAsync } from '@/api/api';
import { PageTypes } from '@/helpers/routing';
import { useCurrentUserStore } from '@/stores/currentUser';
import type { GameDetails } from '@/models/API/GameDetails';
import GameCoverImage from '@/components/shared/GameCoverImage.vue';
import GameAchievements from '@/components/games/GameAchievements.vue';

const route = useRoute();
const user = useCurrentUserStore();
const game = ref<GameDetails | null>(null);
const loading = ref(false);
const missing = ref(false);
const progress = computed(() => game.value?.totalCount ? 100 * game.value.earnedCount / game.value.totalCount : 0);
let sequence = 0;

async function load(refresh = false) {
    const token = ++sequence;
    const steamId = user.steamId;
    const appId = String(route.params.appId);
    if (!refresh) game.value = null;
    missing.value = false;
    loading.value = !!steamId && !game.value;
    if (!steamId) return;

    const response = await getGameDetailsAsync(steamId, appId);
    if (token !== sequence || steamId !== user.steamId || appId !== route.params.appId) return;
    loading.value = false;
    missing.value = response.status === 404;
    if (missing.value) game.value = null;
    else if (response.success) game.value = response.data;
}

watch([() => user.steamId, () => route.params.appId], () => load(), { immediate: true });
watch(() => user.isSyncing, (syncing, previous) => {
    if (previous && !syncing) void load(true);
});
</script>

<style scoped lang="scss">
.details {
    height: 100%;
    overflow: auto;
    display: flex;
    flex-direction: column;
    > p, > [role="alert"] { margin: 3rem auto; text-align: center; }
    [role="alert"] a { margin-left: 1rem; }
}
header {
    position: relative;
    isolation: isolate;
    padding: clamp(18px, 4vh, 48px) 3%;
    background: var(--sav-panel);
    color: var(--sav-text);
    :deep(img) {
        position: absolute;
        inset: 0;
        z-index: -1;
        width: 100%;
        height: 100%;
        object-fit: cover;
        mask-image: linear-gradient(90deg, transparent, #0002 35%, #000b 90%);
    }
}
h1 { margin: 0; font-size: clamp(22px, 3vw, 40px); overflow-wrap: anywhere; }
.facts, .progress { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 18px; font-size: 14px; }
.facts { margin-top: 10px; }
a, .progress span, .pi-trophy { color: var(--sav-accent-soft); }
i { font-size: .9em; }
.progress { max-width: 430px; margin-top: 24px; justify-content: space-between; }
.track {
    width: 100%;
    height: 7px;
    background: var(--sav-hover);
    border-radius: 4px;
    overflow: hidden;
    div { height: 100%; background: var(--sav-accent); }
}
.list { flex: 1; min-height: 290px; }
@media (max-width: 760px) {
    header :deep(img) { opacity: .35; }
    .facts { font-size: 12px; }
    .progress { margin-top: 14px; }
}
</style>
