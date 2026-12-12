import { computed, ref } from 'vue';
import { defineStore } from 'pinia';
import { getCurrentUserAsync, getStoredSteamId, getSyncProgressAsync, setStoredSteamId, updateCurrentUserAsync } from '@/api/api';
import type { CurrentUser } from '@/models/API/CurrentUser';
import type { SyncProgress } from '@/models/API/SyncProgress';
import type { UserProfile } from '@/models/API/UserProfile';

export const useCurrentUserStore = defineStore('currentUser', () => {
    const appMode = ref<string | null>(null);
    const steamId = ref<string | null>(getStoredSteamId());
    const profile = ref<UserProfile | null>(null);
    const queueSize = ref<number | null>(null);
    const syncProgress = ref<SyncProgress | null>(null);
    const loading = ref(false);
    const loaded = ref(false);

    const isWebMode = computed(() => appMode.value?.toLowerCase() === 'web');
    const isLoggedIn = computed(() => steamId.value !== null);
    const isSyncing = computed(() => syncProgress.value?.isRunning ?? (queueSize.value ?? 0) > 0);

    // Stop polling a progress endpoint that keeps failing (e.g. an older running backend).
    const SYNC_PROGRESS_MAX_FAILURES = 3;
    const syncProgressFailures = ref(0);

    let pendingLoad: Promise<boolean> | null = null;
    let loadSequence = 0;

    const applyCurrentUser = (currentUser: CurrentUser) => {
        if (steamId.value !== currentUser.steamId) {
            syncProgress.value = null;
            syncProgressFailures.value = 0;
        }

        appMode.value = currentUser.appMode;

        // In web mode a null SteamId only means no identity header was sent; keep the
        // locally stored selection instead of wiping it.
        if (appMode.value?.toLowerCase() === 'web' && !currentUser.steamId) {
            profile.value = currentUser.profile;
            queueSize.value = currentUser.queueSize;
            return;
        }

        steamId.value = currentUser.steamId;
        setStoredSteamId(currentUser.steamId);
        profile.value = currentUser.profile;
        queueSize.value = currentUser.queueSize;
    };

    const fetchCurrentUserAsync = async (sequence: number) => {
        loading.value = true;
        try {
            const response = await getCurrentUserAsync();

            if (sequence !== loadSequence || !response.success || !response.data)
                return false;

            applyCurrentUser(response.data);
            return true;
        } finally {
            if (sequence === loadSequence)
                loading.value = false;
        }
    };

    const loadAsync = async (force: boolean = false) => {
        if (!force && pendingLoad) {
            await pendingLoad;
            return;
        }

        const sequence = ++loadSequence;
        const promise = fetchCurrentUserAsync(sequence);
        pendingLoad = promise;

        try {
            const succeeded = await promise;

            if (sequence === loadSequence)
                loaded.value = succeeded;
        } finally {
            if (pendingLoad === promise)
                pendingLoad = null;
        }
    };

    const ensureLoadedAsync = async () => {
        if (loaded.value)
            return;

        await loadAsync();
    };

    const refreshSyncProgressAsync = async () => {
        if (syncProgressFailures.value >= SYNC_PROGRESS_MAX_FAILURES)
            return;

        const response = await getSyncProgressAsync();

        if (!response.success || !response.data) {
            syncProgressFailures.value++;
            return;
        }

        syncProgressFailures.value = 0;
        syncProgress.value = response.data;
        queueSize.value = response.data.queueSize;
    };

    const setCurrentUserAsync = async (id: string) => {
        ++loadSequence;
        setStoredSteamId(id);
        steamId.value = id;
        const response = await updateCurrentUserAsync(id);

        if (!response.success || !response.data)
            return false;

        applyCurrentUser(response.data);
        loaded.value = true;
        return true;
    };

    return {
        steamId,
        profile,
        queueSize,
        syncProgress,
        loading,
        loaded,
        appMode,
        isWebMode,
        isLoggedIn,
        isSyncing,
        loadAsync,
        ensureLoadedAsync,
        refreshSyncProgressAsync,
        setCurrentUserAsync,
    };
});
