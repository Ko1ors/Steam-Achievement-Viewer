<template>
    <div class="auth">
        <form class="auth-panel" @submit.prevent="signInAsync">
            <h1>{{ currentUser.isLoggedIn ? 'Change profile' : 'Sign in' }}</h1>

            <Button v-if="!attempt" type="button" class="steam-button" :disabled="busy" @click="startSteamSignInAsync">
                <i class="fa-brands fa-steam" aria-hidden="true"></i>
                Sign in through Steam
            </Button>
            <Button v-else type="button" class="cancel-button" @click="cancelSteamSignIn">
                <i class="pi pi-times" aria-hidden="true"></i>
                Cancel Steam sign-in
            </Button>

            <div class="divider">or</div>

            <div class="field-heading">
                <label for="steam-id">Steam ID</label>
                <a :href="HELP_URL" target="_blank" rel="noopener noreferrer">
                    Find your ID <i class="pi pi-external-link" aria-hidden="true"></i>
                </a>
            </div>
            <div class="controls">
                <InputText id="steam-id" v-model="steamId" class="steam-id" inputmode="numeric"
                    placeholder="76561198000000000" aria-describedby="id-hint"
                    autocomplete="off" :disabled="busy || !!attempt" />
                <Button type="submit" class="enter-button" :disabled="!canSubmit">
                    View profile
                </Button>
            </div>
            <p id="id-hint">17 digits, starting with 7656.</p>

            <div role="status" aria-live="polite">
                <p v-if="status" class="status" :class="{ 'is-error': statusError }">
                    <i :class="statusError ? 'pi pi-exclamation-circle' : 'pi pi-spin pi-spinner'" aria-hidden="true"></i>
                    {{ status }}
                </p>
            </div>
        </form>
    </div>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue';
import { getSteamSignInResultAsync, openSteamSignInAsync, redirectToSteam, takeSteamSignInAttempt } from '@/api/api';
import { useRouter } from 'vue-router';
import Button from 'primevue/button';
import InputText from 'primevue/inputtext';
import { PageTypes } from '@/helpers/routing';
import { GAMES_ERRORS, PROFILE_ERRORS, syncSteamIdAsync, type SteamSyncFailure, type SteamSyncStage } from '@/helpers/steamSession';
import { useCurrentUserStore } from '@/stores/currentUser';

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

    if (failure.stage === 'games' && failure.result === 'MissingApiKey' && currentUser.isWebMode)
        return 'The server is missing its Steam Web API key. Contact the site administrator.';

    if (failure.stage === 'games')
        return failure.result ? GAMES_ERRORS[failure.result] : UNREACHABLE_MESSAGE;

    return QUEUE_ERROR;
};

const router = useRouter();
const currentUser = useCurrentUserStore();

const steamId = ref(currentUser.steamId ?? '');
const busy = ref(false);
const attempt = ref<string | null>(null);
const status = ref('');
const statusError = ref(false);

watch(() => currentUser.steamId, value => {
    cancelSteamSignIn();
    steamId.value = value ?? '';
});

const canSubmit = computed(() => !busy.value && !attempt.value && steamId.value.trim().length > 0);

const setStatus = (message: string, isError = false) => {
    status.value = message;
    statusError.value = isError;
};

const cancelSteamSignIn = () => {
    if (!attempt.value) return;
    attempt.value = null;
    setStatus('');
};

onUnmounted(cancelSteamSignIn);

const finishSteamSignInAsync = async (id?: string | null) => {
    attempt.value = null;
    if (!id) {
        setStatus('Steam sign-in was cancelled or failed. Please try again.', true);
        return;
    }
    steamId.value = id;
    await signInAsync();
};

onMounted(async () => {
    if (router.currentRoute.value.query.steam !== 'return') return;
    await router.replace(PageTypes.Auth);
    let token;
    try {
        token = takeSteamSignInAttempt();
    } catch {
        token = null;
    }
    if (!token) {
        setStatus('Steam sign-in expired. Please try again.', true);
        return;
    }
    attempt.value = token;
    const result = await getSteamSignInResultAsync(token);
    if (attempt.value !== token) return;
    await finishSteamSignInAsync(result.data?.steamId);
});

const startSteamSignInAsync = async () => {
    if (busy.value || attempt.value) return;
    const token = crypto.randomUUID();
    if (!/Electron\//.test(navigator.userAgent)) {
        try {
            redirectToSteam(token);
        } catch {
            setStatus('Could not start Steam sign-in. Allow session storage or enter your Steam ID.', true);
        }
        return;
    }
    attempt.value = token;
    const opened = await openSteamSignInAsync(token);
    const deadline = Date.now() + 10 * 60_000;
    while (opened && attempt.value === token && Date.now() < deadline) {
        await new Promise(resolve => setTimeout(resolve, 1500));
        if (attempt.value !== token) return;
        const result = await getSteamSignInResultAsync(token);
        if (attempt.value !== token) return;
        if (!result.success) break;
        if (!result.data) continue;

        await finishSteamSignInAsync(result.data.steamId);
        return;
    }
    if (attempt.value === token) {
        attempt.value = null;
        setStatus('Could not complete Steam sign-in. Please try again.', true);
    }
};

const signInAsync = async () => {
    if (busy.value || attempt.value)
        return;

    const id = steamId.value.trim();
    if (!STEAM_ID64_PATTERN.test(id)) {
        setStatus('Enter a valid Steam ID: 17 digits starting with 7656 (for example, 76561198064082850).', true);
        return;
    }

    busy.value = true;

    try {
        const failure = await syncSteamIdAsync(
            id,
            stage => setStatus(STAGE_MESSAGES[stage]),
            currentUser.selectValidatedProfile);

        if (failure) {
            // A validated profile may already have been persisted (games/queue failures);
            // refresh the shell state before reporting the failure.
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
    height: 100%;
    padding: 24px 16px;
    box-sizing: border-box;
    overflow: auto;
    color: var(--sav-text);
    background: var(--sav-bg);
}

.auth-panel {
    margin: auto;
    width: min(440px, 100%);
    min-width: 0;
    padding: clamp(20px, 6vw, 28px);
    box-sizing: border-box;
    border: 1px solid var(--sav-border);
    border-radius: var(--sav-radius);
    background: var(--sav-panel);
}

h1 {
    margin: 0 0 20px;
    font-size: 22px;
    text-align: center;
}

p {
    margin: 0;
    color: var(--sav-text-soft);
    font-size: 13px;
    line-height: 1.5;
}

.auth-panel button {
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 10px;
    min-height: 46px;
    padding: 10px 16px;
    border-radius: 9px;
    font-family: inherit;
    font-size: 14px;
    font-weight: 600;
    transition: background .15s, border-color .15s;

    &:focus-visible { outline-offset: 3px; }
    &:disabled { opacity: 1; cursor: default; }
}

.auth-panel .steam-button, .auth-panel .cancel-button {
    width: 100%;
    font-size: 15px;
    background: var(--sav-accent);
    color: var(--sav-bg);
    border-color: transparent;

    &:enabled:hover { background: var(--sav-accent-soft); }
    &:enabled:active { background: var(--sav-accent); }
    &:disabled { opacity: .6; }

    .fa-steam { font-size: 21px; }
}

.divider, .field-heading, .controls {
    display: flex;
    align-items: center;
    gap: 10px;
}

.divider {
    margin: 16px 0;
    gap: 16px;
    color: var(--sav-text-muted);
    font-size: 14px;

    &::before, &::after {
        content: '';
        flex: 1;
        border-top: 1px solid var(--sav-hover);
    }
}

.field-heading {
    justify-content: space-between;
    margin-bottom: 9px;
    font-size: 14px;
    font-weight: 600;

    a {
        color: var(--sav-accent-soft);
        font-size: 13px;
        font-weight: 500;
        text-decoration: none;
        &:hover { text-decoration: underline; }
    }

    i { margin-left: 3px; font-size: 11px; }
}

.steam-id {
    flex: 1;
    min-width: 0;
    height: 46px;
    border: 1px solid var(--sav-input-border);
    border-radius: 9px;
    background: var(--sav-bg);
    color: var(--sav-text);
    font: 16px/1.4 ui-monospace, Consolas, monospace;

    &::placeholder { color: var(--sav-text-faint); }
    &:enabled:hover { border-color: var(--sav-text-muted); }
    &:enabled:focus {
        border-color: var(--sav-accent);
        box-shadow: 0 0 0 3px var(--sav-accent-dim);
        outline: none;
    }
}

.auth-panel .enter-button {
    background: var(--sav-panel-raised);
    color: var(--sav-text);
    border-color: var(--sav-input-border);

    &:enabled:hover { background: var(--sav-hover); }
    &:disabled { border-color: transparent; color: var(--sav-text-soft); }
}

#id-hint { margin-top: 8px; }

.status {
    display: flex;
    gap: 10px;
    margin-top: 18px;
    padding: 12px;
    border-radius: 8px;
    background: var(--sav-accent-dim);
    color: var(--sav-text);

    i { margin-top: 2px; }
    &.is-error { color: #ffb0b0; background: rgb(255 100 100 / 10%); }
}

@media (max-width: 440px) {
    .controls { flex-direction: column; align-items: stretch; }
    .steam-id { flex: none; width: 100%; }
}
</style>
