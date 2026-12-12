<template>
  <div class="completed-games">
    <div class="game-list">
      <p v-if="loadError && !completedGames.length && !loading" class="list-state" role="alert">
        Could not load completed games. Check your connection and try again.
        <Button label="Try again" class="retry-button" size="large" :loading="loading" @click="retryLoad" />
      </p>

      <div v-else class="flex flex-column w-full">
        <GameCard v-for="(item, index) in completedGames" :key="index" :game="item" />
      </div>
    </div>

    <p v-if="loadError && completedGames.length && !loading" class="list-state" role="alert">
      Could not load more games.
      <Button label="Try again" class="retry-button" size="large" :loading="loading" @click="retryLoad" />
    </p>

    <div class="load-more-container flex justify-content-center p-3" v-if="isMoreGameAvailable && completedGames.length">
      <Button label="Load more" class="w-full max-w-sm" size="large" :loading="loading" @click="loadMoreGames" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, watch } from 'vue';
import Button from 'primevue/button';
import GameCard from '../games/CompletedGameCard.vue';
import { getCompletedGamesAsync } from '@/api/api';
import { CompletedGameComposite } from '@/models/API/CompletedGameComposite';
import { useCurrentUserStore } from '@/stores/currentUser';

const currentUser = useCurrentUserStore();

// State
const completedGames = ref<CompletedGameComposite[]>([]);
const isMoreGameAvailable = ref(true);
const skip = ref(0);
const take = ref(25);
const loading = ref(false);
const loadError = ref(false);
let requestToken = 0;

// Fetch completed games from the API
const fetchCompletedGamesAsync = async () => {
  const token = ++requestToken;
  const requestedSteamId = currentUser.steamId;
  const requestedSkip = skip.value;
  loading.value = true;

  try {
    const response = await getCompletedGamesAsync(requestedSteamId ?? undefined, take.value, requestedSkip, true);

    if (token !== requestToken || currentUser.steamId !== requestedSteamId)
      return false;

    if (!response.success || !response.data) {
      loadError.value = true;
      return false;
    }

    loadError.value = false;
    completedGames.value.push(...response.data.items ?? []);
    isMoreGameAvailable.value = response.data.totalCount > requestedSkip + take.value;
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
  skip.value += take.value;
  const loaded = await fetchCompletedGamesAsync();

  if (!loaded)
    skip.value -= take.value;
};

const retryLoad = async () => {
  if (loading.value)
    return;

  const append = completedGames.value.length > 0;
  if (append)
    skip.value += take.value;

  const loaded = await fetchCompletedGamesAsync();

  if (!loaded && append)
    skip.value -= take.value;
};

const reloadForCurrentUserAsync = async () => {
  ++requestToken;
  completedGames.value = [];
  skip.value = 0;
  isMoreGameAvailable.value = true;
  loadError.value = false;
  await fetchCompletedGamesAsync();
};

// Lifecycle hooks
onMounted(() => {
  fetchCompletedGamesAsync();
});

watch(() => currentUser.steamId, reloadForCurrentUserAsync);
</script>

<style scoped lang="scss">
.completed-games {
  display: flex;
  flex-direction: column;
  height: 100%;
  min-height: 0;
  background-color: var(--sav-bg, #101116);
}

.game-list {
  flex: 1;
  overflow: auto;
}

.list-state {
  padding: 32px 20px;
  text-align: center;
  color: var(--sav-text-muted, #a4a6b6);

  .retry-button {
    display: block;
    margin: 16px auto 0;
  }
}

.load-more-container {
  height: 60px;
  background-color: var(--sav-bg, #101116);
}

:deep(.p-virtualscroller) {
  background-color: var(--sav-bg, #101116);
  border: none;
}

:deep(.p-button) {
  font-size: 16px;
  height: 40px;
}
</style>