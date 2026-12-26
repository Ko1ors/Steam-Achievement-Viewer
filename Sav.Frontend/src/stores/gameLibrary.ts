import { computed, ref, watch } from 'vue';
import { defineStore } from 'pinia';
import { useRoute } from 'vue-router';
import { getAchievementGamesAsync } from '@/api/api';
import type { AchievementGameOption } from '@/models/API/AchievementsPage';
import { useCurrentUserStore } from './currentUser';

export const useGameLibrary = defineStore('gameLibrary', () => {
    const user = useCurrentUserStore();
    const route = useRoute();
    const games = ref<AchievementGameOption[]>([]);
    const loading = ref(false);
    const failed = ref(false);
    const selected = computed(() => games.value.find(game => String(game.appID) === route.query.appId));
    let sequence = 0;

    async function refresh() {
        const token = ++sequence;
        const id = user.steamId;
        failed.value = false;
        loading.value = !!id;
        if (!id) return;
        try {
            const response = await getAchievementGamesAsync(id, true);
            if (sequence !== token || user.steamId !== id) return;
            if (response.success && response.data)
                games.value = response.data;
            else
                failed.value = true;
        } finally {
            if (sequence === token) loading.value = false;
        }
    }

    watch(() => user.steamId, () => {
        games.value = [];
        void refresh();
    }, { immediate: true });
    watch(() => user.isSyncing, (syncing, wasSyncing) => {
        if (wasSyncing && !syncing) void refresh();
    });
    return { games, selected, loading, failed, refresh };
});
