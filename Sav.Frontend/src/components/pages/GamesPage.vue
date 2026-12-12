<template>
    <div class="games-page">
        <CompletedGamesPage v-if="activePreset === 'completed'" />
        <EasiestGamesPage v-else />
    </div>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { useRoute } from 'vue-router';
import CompletedGamesPage from '@/components/pages/CompletedGamesPage.vue';
import EasiestGamesPage from '@/components/pages/EasiestGamesPage.vue';
import { gamesPresetFromQuery } from '@/router/presets';

const route = useRoute();
const activePreset = computed(() => gamesPresetFromQuery(route.query));
</script>

<style scoped lang="scss">
.games-page {
    height: 100%;
    min-height: 0;
    background-color: var(--sav-bg, #101116);
    color: var(--sav-text, #f5f5fb);
}
</style>
