<template>
  <div class="easiest-games">
    <p class="ranking-note">
      <i class="pi pi-info-circle" aria-hidden="true"></i>
      <span>
        Easiest ranks games with unfinished achievements by their rarest achievement's global unlock rate,
        highest first. The higher that rate, the more Steam players have unlocked the achievement, so the
        game is closer to completion.
      </span>
    </p>

    <div class="game-list">
      <div class="game-items">
        <CompletionGameCard v-for="item in completionGames" :key="item.appID" :game="item" />
      </div>

      <p v-if="loadError && !completionGames.length && !loading" class="empty" role="alert">
        Could not load games. Check your connection and try again.
        <Button label="Try again" class="retry-button" :loading="loading" @click="retryLoad" />
      </p>

      <p v-else-if="hasLoaded && !completionGames.length" class="empty">
        No games with unfinished achievements yet.
      </p>
    </div>

    <p v-if="loadError && completionGames.length && !loading" class="empty" role="alert">
      Could not load more games.
      <Button label="Try again" class="retry-button" :loading="loading" @click="retryLoad" />
    </p>

    <div class="load-more-container" v-if="isMoreGameAvailable && completionGames.length">
      <Button label="Load more" class="load-more" size="large" :loading="loading" @click="loadMoreGames" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, watch } from 'vue';
import Button from 'primevue/button';
import CompletionGameCard from '../games/CompletionGameCard.vue';
import { getEasiestGamesToCompleteAsync } from '@/api/api';
import { CompletionGameComposite } from '@/models/API/CompletionGameComposite';
import { useCurrentUserStore } from '@/stores/currentUser';

const currentUser = useCurrentUserStore();

// State
const completionGames = ref<CompletionGameComposite[]>([]);
const isMoreGameAvailable = ref(true);
const currentPage = ref(1);
const pageSize = ref(25);
const loading = ref(false);
const hasLoaded = ref(false);
const loadError = ref(false);
let requestToken = 0;

// Fetch games from the API
const fetchGamesAsync = async () => {
  const token = ++requestToken;
  const requestedSteamId = currentUser.steamId;
  const requestedPage = currentPage.value;
  loading.value = true;

  try {
    const response = await getEasiestGamesToCompleteAsync(requestedSteamId ?? undefined, requestedPage, pageSize.value);

    if (token !== requestToken || currentUser.steamId !== requestedSteamId)
      return false;

    if (!response.success || !response.data) {
      loadError.value = true;
      return false;
    }

    loadError.value = false;
    hasLoaded.value = true;
    completionGames.value.push(...(response.data.items ?? []));
    isMoreGameAvailable.value = requestedPage * pageSize.value < response.data.totalCount;
    return true;
  } finally {
    if (token === requestToken)
      loading.value = false;
  }
};

// Load more games
const loadMoreGames = async () => {
  if (loading.value || !isMoreGameAvailable.value)
    return;
  currentPage.value++;
  const loaded = await fetchGamesAsync();

  if (!loaded)
    currentPage.value--;
};

const retryLoad = async () => {
  if (loading.value)
    return;

  const append = completionGames.value.length > 0;
  if (append)
    currentPage.value++;

  const loaded = await fetchGamesAsync();

  if (!loaded && append)
    currentPage.value--;
};

const reloadForCurrentUserAsync = async () => {
  ++requestToken;
  completionGames.value = [];
  currentPage.value = 1;
  isMoreGameAvailable.value = true;
  hasLoaded.value = false;
  loadError.value = false;
  await fetchGamesAsync();
};

// Lifecycle hooks
onMounted(() => {
  fetchGamesAsync();
});

watch(() => currentUser.steamId, reloadForCurrentUserAsync);
</script>

<style scoped lang="scss">
.easiest-games {
  display: flex;
  flex-direction: column;
  height: 100%;
  min-height: 0;
  background-color: var(--sav-bg, #101116);
}

.ranking-note {
  display: flex;
  align-items: flex-start;
  gap: 8px;
  flex-shrink: 0;
  max-width: 1000px;
  margin: 0 auto;
  padding: 12px 16px 0;
  box-sizing: border-box;
  width: 100%;
  color: var(--sav-text-muted, #a4a6b6);
  font-size: 13px;
  line-height: 1.4;

  .pi {
    flex-shrink: 0;
    margin-top: 2px;
    color: var(--sav-accent, #a588ff);
    font-size: 13px;
  }
}

.game-list {
  flex: 1;
  overflow: auto;
  padding: 16px;
}

.game-items {
  display: flex;
  flex-direction: column;
  gap: 12px;
  max-width: 1000px;
  margin: 0 auto;
}

.empty {
  max-width: 1000px;
  margin: 48px auto 0;
  color: var(--sav-text-muted, #a4a6b6);
  font-size: 15px;
  text-align: center;

  .retry-button {
    display: block;
    margin: 16px auto 0;
  }
}

.load-more-container {
  display: flex;
  align-items: center;
  justify-content: center;
  flex-shrink: 0;
  height: 60px;
  background-color: var(--sav-bg, #101116);
}

.load-more {
  width: 200px;
  height: 40px;
  font-size: 16px;
}
</style>