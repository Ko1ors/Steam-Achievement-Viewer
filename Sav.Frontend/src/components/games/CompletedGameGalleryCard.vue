<template>
  <RouterLink class="gallery-card" :to="gameDetailsLink(game.game.appID)">
    <div class="gallery-cover">
      <GameCoverImage
        :sources="[game.logoUrl, gameCoverUrl(game.game?.appID), game.game?.gameLogoSmall, game.game?.gameIcon]"
        :alt="game.game.name"
        img-class="gallery-cover-image">
        <template #fallback>
          <span class="gallery-cover-fallback">{{ game.game.name }}</span>
        </template>
      </GameCoverImage>
    </div>

    <div class="gallery-body">
      <h3 class="gallery-title" :title="game.game.name">{{ game.game.name }}</h3>

      <dl class="gallery-stats">
        <div class="gallery-stat">
          <dt>Achievements</dt>
          <dd>{{ game.achievements.length }}</dd>
        </div>
        <div class="gallery-stat">
          <dt>Hours played</dt>
          <dd>{{ game.hoursPlayed }} h</dd>
        </div>
      </dl>

      <p class="gallery-date">{{ formatDate(game.completedAt) }}</p>
    </div>
  </RouterLink>
</template>

<script setup lang="ts">
import { gameDetailsLink } from '@/helpers/routing';
import GameCoverImage from '@/components/shared/GameCoverImage.vue';
import { gameCoverUrl } from '@/api/api';
import type { CompletedGameComposite } from '@/models/API/CompletedGameComposite';

defineProps<{
  game: CompletedGameComposite;
}>();

const formatDate = (dateString: string) => {
  if (!dateString)
    return '';

  const date = new Date(dateString);
  const options = { day: 'numeric', month: 'short', year: 'numeric' } as const;
  return date.toLocaleDateString('en-GB', options);
};
</script>

<style scoped lang="scss">
.gallery-card {
  color: inherit;
  text-decoration: none;
  display: flex;
  flex-direction: column;
  min-width: 0;
  border: 1px solid var(--sav-border, #282932);
  border-radius: 6px;
  background-color: var(--sav-panel, #15161e);
  overflow: hidden;
  transition: border-color 0.15s ease, background-color 0.15s ease;

  &:hover {
    border-color: var(--sav-input-border, #4d4c5e);
    background-color: var(--sav-hover, #3a3a48);
  }
}

.gallery-cover {
  aspect-ratio: 460 / 215;
  background-color: var(--sav-panel-raised, #262430);

  :deep(.gallery-cover-image) {
    display: block;
    width: 100%;
    height: 100%;
    object-fit: cover;
  }
}

.gallery-cover-fallback {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 100%;
  height: 100%;
  padding: 8px;
  box-sizing: border-box;
  color: var(--sav-text-soft, #a4a6b6);
  font-size: 15px;
  font-weight: 600;
  text-align: center;
  overflow-wrap: anywhere;
}

.gallery-body {
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 10px 12px 12px;
}

.gallery-title {
  display: -webkit-box;
  overflow: hidden;
  margin: 0;
  color: var(--sav-text, #f5f5fb);
  font-size: 15px;
  font-weight: 700;
  line-height: 1.3;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  overflow-wrap: anywhere;
}

.gallery-stats {
  display: flex;
  gap: 18px;
  margin: 0;

  .gallery-stat {
    min-width: 0;
  }

  dt {
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 10px;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }

  dd {
    margin: 2px 0 0;
    color: var(--sav-text-soft, #a4a6b6);
    font-size: 14px;
    font-weight: 600;
    font-variant-numeric: tabular-nums;
  }
}

.gallery-date {
  margin: 0;
  color: var(--sav-text-muted, #a4a6b6);
  font-size: 12px;
  font-variant-numeric: tabular-nums;
}
</style>
