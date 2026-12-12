<template>
    <div class="achievements-page">
        <nav class="preset-bar" aria-label="Achievement views">
            <RouterLink
                v-for="preset in ACHIEVEMENTS_PRESETS"
                :key="preset.value"
                :to="presetLink(preset.value)"
                class="preset-tab"
                :class="{ 'is-active': activePreset === preset.value }"
                :aria-current="activePreset === preset.value ? 'page' : undefined">
                {{ preset.label }}
            </RouterLink>
        </nav>

        <div class="preset-body">
            <ClosestAchievementsPage v-if="activePreset === 'closest'" />
            <AllClosestAchievementsPage v-else-if="activePreset === 'all-closest'" />
            <RareAchievementsPage v-else-if="activePreset === 'rarest'" />
            <LastAchievedPage v-else />
        </div>
    </div>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import { useRoute } from 'vue-router';
import ClosestAchievementsPage from '@/components/pages/ClosestAchievementsPage.vue';
import AllClosestAchievementsPage from '@/components/pages/AllClosestAchievementsPage.vue';
import RareAchievementsPage from '@/components/pages/RareAchievementsPage.vue';
import LastAchievedPage from '@/components/pages/LastAchievedPage.vue';
import { PageTypes } from '@/helpers/routing';
import { achievementsPresetFromQuery, ACHIEVEMENTS_PRESETS, firstStringQuery } from '@/router/presets';

const route = useRoute();
const activePreset = computed(() => achievementsPresetFromQuery(route.query));

function presetLink(preset: string) {
    return {
        path: PageTypes.Achievements,
        query: { ...firstStringQuery(route.query), preset },
    };
}
</script>

<style scoped lang="scss">
.achievements-page {
    display: flex;
    flex-direction: column;
    height: 100%;
    min-height: 0;
    background-color: var(--sav-bg, #101116);
    color: var(--sav-text, #f5f5fb);
}

.preset-bar {
    display: flex;
    gap: 4px;
    flex-wrap: wrap;
    flex-shrink: 0;
    padding: 10px 16px 0;
}

.preset-tab {
    display: inline-flex;
    align-items: center;
    min-height: 44px;
    padding: 0 14px;
    border-radius: 999px;
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 13px;
    font-weight: 600;
    text-decoration: none;

    &:hover {
        background-color: var(--sav-panel-raised, #262430);
        color: var(--sav-text, #f5f5fb);
    }

    &.is-active {
        background-color: var(--sav-accent, #a588ff);
        color: #101116;
    }

    &:focus-visible {
        outline: 2px solid var(--sav-accent, #a588ff);
        outline-offset: 2px;
    }
}

.preset-body {
    flex: 1;
    min-height: 0;
}
</style>
