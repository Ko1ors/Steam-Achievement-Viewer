<template>
    <div class="auth">
        <form class="auth-panel" @submit.prevent="signInAsync">
            <h1 class="title">Enter your Steam ID</h1>

            <p class="hint">
                Your SteamID64 is a 17-digit number starting with 7656.
                <a :href="HELP_URL" target="_blank" rel="noopener noreferrer">Where do I find it?</a>
            </p>

            <div class="controls">
                <InputText
                    v-model="steamId"
                    class="steam-id"
                    placeholder="76561198000000000"
                    aria-label="Steam ID"
                    autocomplete="off"
                    autofocus
                    :disabled="busy" />
                <Button type="submit" label="Enter" :loading="busy" :disabled="!canSubmit" />
            </div>

            <p class="status" :class="{ 'is-error': statusError }" role="status" aria-live="polite">{{ status }}</p>
        </form>
    </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { useRouter } from 'vue-router';
import Button from 'primevue/button';
import InputText from 'primevue/inputtext';
import { PageTypes } from '@/helpers/routing';
import { GAMES_ERRORS, PROFILE_ERRORS, syncSteamIdAsync, type SteamSyncFailure, type SteamSyncStage } from '@/helpers/steamSession';
import { useCurrentUserStore } from '@/stores/currentUser';
import { setStoredSteamId } from '@/api/api';

const HELP_URL = 'https://github.com/Ko1ors/Steam-Achievement-Viewer/blob/master/README.md#login';
const STEAM_ID64_PATTERN = /^7656\d{13}$/;
const SUCCESS_REDIRECT_DELAY = 1200;

const STAGE_MESSAGES: Record<SteamSyncStage, string> = {
    profile: 'Retrieving profile data...',
    games: 'Retrieving the game list...',
    sync: 'Starting the achievement sync...',
};

const UNREACHABLE_MESSAGE = 'Could not reach the server. Please try again.';
const QUEUE_ERROR = 'Failed to start the achievement sync. Please try again.';

const describeFailure = (failure: SteamSyncFailure) => {
    if (failure.stage === 'profile')
        return failure.result ? PROFILE_ERRORS[failure.result] : UNREACHABLE_MESSAGE;

    if (failure.stage === 'games')
        return failure.result ? GAMES_ERRORS[failure.result] : UNREACHABLE_MESSAGE;

    return QUEUE_ERROR;
};

const router = useRouter();
const currentUser = useCurrentUserStore();

const steamId = ref(currentUser.steamId ?? '');
const busy = ref(false);
const status = ref('');
const statusError = ref(false);

watch(() => currentUser.steamId, value => {
    steamId.value = value ?? '';
});

const canSubmit = computed(() => !busy.value && steamId.value.trim().length > 0);

const setStatus = (message: string, isError = false) => {
    status.value = message;
    statusError.value = isError;
};

const signInAsync = async () => {
    if (busy.value)
        return;

    const id = steamId.value.trim();
    if (!STEAM_ID64_PATTERN.test(id)) {
        setStatus('Enter a valid Steam ID: 17 digits starting with 7656 (for example, 76561198064082850).', true);
        return;
    }

    busy.value = true;

    // Web identity is the X-Steam-Id header; persist it before any request so the server
    // resolves this browser to the entered user (and reloads keep the selection).
    setStoredSteamId(id);
    currentUser.steamId = id;

    try {
        const failure = await syncSteamIdAsync(id, stage => setStatus(STAGE_MESSAGES[stage]));

        if (failure) {
            // The profile step may already have saved the Steam ID, so refresh the shell state
            // before reporting a later failure (e.g. the missing API key) and pointing at Settings.
            await currentUser.loadAsync(true);
            setStatus(describeFailure(failure), true);
            return;
        }

        await currentUser.loadAsync(true);
        await currentUser.refreshSyncProgressAsync();

        const queuedGames = currentUser.queueSize ?? 0;
        setStatus(queuedGames > 0
            ? `Achievements are syncing for ${queuedGames} game${queuedGames === 1 ? '' : 's'}. Redirecting...`
            : 'Achievements are syncing. Redirecting...');

        await new Promise(resolve => setTimeout(resolve, SUCCESS_REDIRECT_DELAY));
        await router.replace(PageTypes.Home);
    } finally {
        busy.value = false;
    }
};
</script>

<style scoped lang="scss">
.auth {
    display: flex;
    align-items: center;
    justify-content: center;
    height: 100%;
    padding: 24px;
    box-sizing: border-box;
    overflow: auto;
    background-color: var(--sav-bg, #101116);
    color: var(--sav-text-soft, #a4a6b6);
}

.auth-panel {
    display: flex;
    flex-direction: column;
    width: min(520px, 100%);
    padding: 32px;
    box-sizing: border-box;
    border: 1px solid var(--sav-border, #282932);
    border-radius: 8px;
    background-color: var(--sav-panel, #15161e);
    box-shadow: 0 12px 40px rgba(0, 0, 0, 0.45);
}

.title {
    margin: 0 0 8px;
    color: var(--sav-text, #f5f5fb);
    font-family: inherit;
    font-size: 24px;
    text-align: center;
}

.hint {
    margin: 0 0 20px;
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 13px;
    line-height: 1.5;
    text-align: center;

    a {
        color: var(--sav-accent, #a588ff);
    }
}

.controls {
    display: flex;
    align-items: stretch;
    gap: 8px;
    flex-wrap: wrap;
}

.steam-id {
    flex: 1;
    min-width: 0;
    background-color: var(--sav-bg, #101116);
    border-color: var(--sav-border, #282932);
    color: var(--sav-text, #f5f5fb);
    font-family: inherit;
}

.status {
    min-height: 20px;
    margin: 16px 0 0;
    color: var(--sav-text-soft, #a4a6b6);
    font-size: 14px;
    line-height: 1.4;
    text-align: center;

    &.is-error {
        color: #ff8080;
    }
}

@include media-breakpoint-down(sm) {
    .auth {
        padding: 16px;
    }

    .auth-panel {
        padding: 24px 20px;
    }

    .title {
        font-size: 20px;
    }

    .controls {
        flex-direction: column;
    }
}
</style>
