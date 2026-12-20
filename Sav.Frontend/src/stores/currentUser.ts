import { computed, ref } from 'vue';
import { defineStore } from 'pinia';
import { getCurrentUserAsync, getSyncProgressAsync, refreshLibraryIfStaleAsync, updateCurrentUserAsync } from '@/api/api';
import { useSteamIdentityStore } from './steamIdentity';
import type { CurrentUser } from '@/models/API/CurrentUser';
import type { SyncProgress } from '@/models/API/SyncProgress';
import type { UserProfile } from '@/models/API/UserProfile';

export const useCurrentUserStore = defineStore('currentUser', () => {
    const appMode = ref<string | null>(null);
    const identity = useSteamIdentityStore();
    const steamId = computed(() => identity.steamId);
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

    const changeSelection = (id: string | null) => {
        if (steamId.value === id) return;

        profile.value = null;
        queueSize.value = null;
        syncProgress.value = null;
        syncProgressFailures.value = 0;
        identity.select(id, isWebMode.value);
    };

    const selectValidatedProfile = (id: string) => {
        // Discard requests started before this switch, even if the next profile load fails.
        ++loadSequence;
        pendingLoad = null;
        loaded.value = false;
        loading.value = false;
        changeSelection(id);
    };

    const applyCurrentUser = (currentUser: CurrentUser) => {
        appMode.value = currentUser.appMode;
        changeSelection(currentUser.steamId);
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
        if (!isLoggedIn.value || syncProgressFailures.value >= SYNC_PROGRESS_MAX_FAILURES)
            return;

        const sequence = loadSequence;
        const requestedId = steamId.value;
        const response = await getSyncProgressAsync();
        if (sequence !== loadSequence || requestedId !== steamId.value)
            return;

        if (!response.success || !response.data) {
            syncProgressFailures.value++;
            return;
        }

        syncProgressFailures.value = 0;
        syncProgress.value = response.data;
        queueSize.value = response.data.queueSize;
    };

    /** Asks the web host to refresh a Steam library that went stale; the host throttles it. */
    const requestLibraryRefreshAsync = async () => {
        if (!isWebMode.value || !isLoggedIn.value)
            return;

        await refreshLibraryIfStaleAsync();
    };

    const setCurrentUserAsync = async (id: string) => {
        const sequence = ++loadSequence;
        loading.value = false;
        const response = await updateCurrentUserAsync(id);

        if (sequence !== loadSequence || !response.success || !response.data)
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
        requestLibraryRefreshAsync,
        selectValidatedProfile,
        setCurrentUserAsync,
    };
});
