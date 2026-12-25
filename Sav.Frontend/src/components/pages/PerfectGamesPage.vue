<template>
  <div class="perfect-games">
    <div class="perfect-toolbar">
      <span class="perfect-heading">Completed games</span>
      <div class="view-toggle" role="group" aria-label="Completed games view">
        <button
          type="button"
          class="view-toggle-button"
          :class="{ 'is-active': view === 'gallery' }"
          :aria-pressed="view === 'gallery'"
          @click="setView('gallery')">
          <i class="pi pi-th-large" aria-hidden="true"></i>
          <span>Gallery</span>
        </button>
        <button
          type="button"
          class="view-toggle-button"
          :class="{ 'is-active': view === 'list' }"
          :aria-pressed="view === 'list'"
          @click="setView('list')">
          <i class="pi pi-list" aria-hidden="true"></i>
          <span>List</span>
        </button>
      </div>
    </div>

    <div class="game-list">
      <p v-if="loadError && !perfectGames.length && !loading" class="list-state" role="alert">
        Could not load perfect games. Check your connection and try again.
        <Button label="Try again" class="retry-button" size="large" :loading="loading" @click="retryLoad" />
      </p>

      <div v-else-if="view === 'gallery'" class="gallery-grid">
        <CompletedGameGalleryCard v-for="(item, index) in perfectGames" :key="index" :game="item" />
      </div>

      <div v-else class="flex flex-column w-full">
        <GameCard v-for="(item, index) in perfectGames" :key="index" :game="item" />
      </div>
    </div>

    <p v-if="loadError && perfectGames.length && !loading" class="list-state" role="alert">
      Could not load more games.
      <Button label="Try again" class="retry-button" size="large" :loading="loading" @click="retryLoad" />
    </p>

    <div class="load-more-container flex justify-content-center p-3" v-if="isMoreGameAvailable && perfectGames.length">
      <Button label="Load more" class="w-full max-w-sm" size="large" :loading="loading" @click="loadMoreGames" />
    </div>
  </div>
</template>

<script setup lang="ts">
import { ref, onMounted, watch } from 'vue';
import Button from 'primevue/button';
import GameCard from '../games/CompletedGameCard.vue';
import CompletedGameGalleryCard from '../games/CompletedGameGalleryCard.vue';
import { getCompletedGamesAsync } from '@/api/api';
import { CompletedGameComposite } from '@/models/API/CompletedGameComposite';
import { useCurrentUserStore } from '@/stores/currentUser';

const VIEW_KEY = 'sav-perfect-view';

const currentUser = useCurrentUserStore();

// State
const perfectGames = ref<CompletedGameComposite[]>([]);
const isMoreGameAvailable = ref(true);
const skip = ref(0);
const take = ref(25);
const loading = ref(false);
const loadError = ref(false);
let requestToken = 0;

const view = ref<'gallery' | 'list'>(readView());

function readView(): 'gallery' | 'list' {
  try {
    return localStorage.getItem(VIEW_KEY) === 'list' ? 'list' : 'gallery';
  } catch {
    return 'gallery';
  }
}

function setView(next: 'gallery' | 'list') {
  view.value = next;
  try {
    localStorage.setItem(VIEW_KEY, next);
  } catch {
  }
}

// Fetch perfect games from the API
const fetchPerfectGamesAsync = async () => {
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
    perfectGames.value.push(...response.data.items ?? []);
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
  const loaded = await fetchPerfectGamesAsync();

  if (!loaded)
    skip.value -= take.value;
};

const retryLoad = async () => {
  if (loading.value)
    return;

  const append = perfectGames.value.length > 0;
  if (append)
    skip.value += take.value;

  const loaded = await fetchPerfectGamesAsync();

  if (!loaded && append)
    skip.value -= take.value;
};

const reloadForCurrentUserAsync = async () => {
  ++requestToken;
  perfectGames.value = [];
  skip.value = 0;
  isMoreGameAvailable.value = true;
  loadError.value = false;
  await fetchPerfectGamesAsync();
};

// Lifecycle hooks
onMounted(() => {
  fetchPerfectGamesAsync();
});

watch(() => currentUser.steamId, reloadForCurrentUserAsync);
</script>

<style scoped lang="scss">
.perfect-games {
  display: flex;
  flex-direction: column;
  height: 100%;
  min-height: 0;
  background-color: var(--sav-bg, #101116);
}

.perfect-toolbar {
  display: flex;
  align-items: center;
  gap: 12px;
  flex-shrink: 0;
  padding: 10px 16px;
  border-bottom: 1px solid var(--sav-border, #282932);
  background-color: var(--sav-panel, #15161e);
}

.perfect-heading {
  color: var(--sav-text, #f5f5fb);
  font-size: 15px;
  font-weight: 700;
}

.view-toggle {
  display: inline-flex;
  margin-left: auto;
  border: 1px solid var(--sav-border, #282932);
  border-radius: 6px;
  overflow: hidden;
}

.view-toggle-button {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  min-height: 36px;
  padding: 0 12px;
  border: none;
  background: transparent;
  color: var(--sav-text-muted, #a4a6b6);
  font: inherit;
  font-size: 13px;
  font-weight: 600;
  cursor: pointer;

  .pi {
    font-size: 12px;
  }

  &:hover {
    background-color: var(--sav-hover, #3a3a48);
    color: var(--sav-text, #f5f5fb);
  }

  &.is-active {
    background-color: var(--sav-selection, #2c2544);
    color: var(--sav-text, #f5f5fb);
  }
}

.game-list {
  flex: 1;
  overflow: auto;
}

.gallery-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(210px, 1fr));
  gap: 12px;
  padding: 16px;
  max-width: 1200px;
  margin: 0 auto;
  box-sizing: border-box;

  @include media-breakpoint-down(sm) {
    grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
    gap: 8px;
    padding: 10px;
  }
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