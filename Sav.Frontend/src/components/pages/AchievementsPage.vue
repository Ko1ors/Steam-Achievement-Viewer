<template>
    <div class="achievements-page">
        <ClosestAchievementsPage v-if="activePreset === 'closest'" />
        <AllClosestAchievementsPage v-else-if="activePreset === 'all-closest'" />
        <RareAchievementsPage v-else-if="activePreset === 'rarest'" />
        <LastAchievedPage v-else />
    </div>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { useRoute } from 'vue-router';
import ClosestAchievementsPage from '@/components/pages/ClosestAchievementsPage.vue';
import AllClosestAchievementsPage from '@/components/pages/AllClosestAchievementsPage.vue';
import RareAchievementsPage from '@/components/pages/RareAchievementsPage.vue';
import LastAchievedPage from '@/components/pages/LastAchievedPage.vue';
import { achievementsPresetFromQuery } from '@/router/presets';

const route = useRoute();
const activePreset = computed(() => achievementsPresetFromQuery(route.query));
</script>

<style scoped lang="scss">
.achievements-page {
    height: 100%;
    min-height: 0;
    background-color: var(--sav-bg, #101116);
    color: var(--sav-text, #f5f5fb);
}
</style>
