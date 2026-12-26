<template>
    <header class="app-header">
        <div class="brand">
            <img src="/favicon.svg" width="32" height="32" alt="" />
            <span>Steam Achievement Viewer</span>
        </div>
        <nav v-if="currentUser.isLoggedIn" ref="navigation" aria-label="Main navigation" @keydown.esc="dismiss">
            <RouterLink :to="PageTypes.Home" class="destination" exact-active-class="active" @click="opened = false">
                <i class="pi pi-home"></i> Home
            </RouterLink>
            <RouterLink class="destination" :class="{ active: route.meta.achievements }"
                :to="route.meta.achievements ? route.fullPath : PageTypes.AllClosestAchievements" @click="opened = false">
                <i class="pi pi-trophy"></i> Achievements
            </RouterLink>
            <div class="group">
                <button class="destination" :class="{ active: route.name === PageTypes.GameDetails || gameReports.some(link => link.path === route.path) }"
                    :aria-expanded="opened" @click="opened = !opened">
                    <i class="pi pi-th-large"></i> Games <i class="pi pi-angle-down"></i>
                </button>
                <div v-if="opened" class="reports">
                    <RouterLink v-for="link in gameReports" :key="link.path" :to="link.path" @click="opened = false">
                        <i :class="link.icon" aria-hidden="true"></i>
                        {{ link.label }}
                        <i v-if="route.path === link.path" class="pi pi-check" aria-hidden="true"></i>
                    </RouterLink>
                </div>
            </div>
        </nav>
        <div class="spacer"></div>
        <div v-if="currentUser.isLoggedIn && syncLabel" class="sync-status" :class="{ 'is-syncing': isSyncing }" :title="syncTitle" role="status" aria-live="polite">
            <i :class="isSyncing ? 'pi pi-spin pi-spinner' : 'pi pi-cloud-upload'" aria-hidden="true"></i>
            <span class="sync-label">{{ syncLabel }}</span>
        </div>
        <RouterLink v-if="!currentUser.isWebMode" :to="PageTypes.Settings" class="menu-button" aria-label="Settings" title="Settings">
            <i class="pi pi-cog"></i>
        </RouterLink>
        <RouterLink :to="PageTypes.Auth" class="profile" :title="displayName || 'Login'" :aria-label="displayName ? 'Change profile, ' + displayName : 'Login'">
            <div class="avatar" :class="{ 'has-frame': !!frameUrl }">
                <img v-if="avatarUrl" :src="avatarUrl" :alt="displayName" class="avatar-image" />
                <i v-else class="pi pi-user avatar-fallback" aria-hidden="true"></i>
                <img v-if="frameUrl" :src="frameUrl" alt="" class="avatar-frame" />
            </div>
        </RouterLink>
    </header>
</template>

<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue';
import { useCurrentUserStore } from '@/stores/currentUser';
import { useRoute } from 'vue-router';
import { PageTypes } from '@/helpers/routing';

const route = useRoute();
const gameReports = [
    { path: PageTypes.PerfectGames, label: 'Perfect', icon: 'pi pi-trophy' },
    { path: PageTypes.EasiestGames, label: 'Easiest', icon: 'pi pi-sort-amount-down' },
];
const navigation = ref<HTMLElement>();
const opened = ref(false);
function dismiss() {
    navigation.value?.querySelector<HTMLButtonElement>('[aria-expanded="true"]')?.focus();
    opened.value = false;
}
function outside(event: Event) {
    if (!navigation.value?.contains(event.target as Node)) opened.value = false;
}

const SYNC_POLL_INTERVAL = 2000;

const currentUser = useCurrentUserStore();
let pollHandle: ReturnType<typeof setInterval> | undefined;

const displayName = computed(() => currentUser.profile?.customURL || currentUser.profile?.steamID || currentUser.profile?.steamID64 || '');
const avatarUrl = computed(() => currentUser.profile?.avatarFull || currentUser.profile?.avatarMedium || currentUser.profile?.avatarIcon || '');
const frameUrl = computed(() => currentUser.profile?.avatarFrame ?? '');
const isSyncing = computed(() => currentUser.isSyncing);
const formatNumber = (value: number) => value.toLocaleString();
const syncLabel = computed(() => {
    const progress = currentUser.syncProgress;

    if (!progress)
        return '';

    if (!progress.isRunning)
        return 'Up to date';

    if (progress.totalGames <= 0)
        return progress.queueSize > 0
            ? `Syncing ${formatNumber(progress.queueSize)} game${progress.queueSize === 1 ? '' : 's'}`
            : 'Syncing achievements';

    return `Syncing ${formatNumber(progress.processedGames)}/${formatNumber(progress.totalGames)} · ${formatNumber(progress.queueSize)} left`;
});
const syncTitle = computed(() => {
    const progress = currentUser.syncProgress;

    if (!progress) {
        return 'Achievement sync status is unavailable';
    }

    if (!progress.isRunning) {
        return 'Achievement update queue is empty';
    }

    return progress.lastGameName
        ? `Updating ${progress.lastGameName}`
        : 'Achievements are being updated';
});

onMounted(() => {
    document.addEventListener('pointerdown', outside);
    document.addEventListener('focusin', outside);
    currentUser.refreshSyncProgressAsync();
    pollHandle = setInterval(() => currentUser.refreshSyncProgressAsync(), SYNC_POLL_INTERVAL);
});

onUnmounted(() => {
    document.removeEventListener('pointerdown', outside);
    document.removeEventListener('focusin', outside);
    if (pollHandle) {
        clearInterval(pollHandle);
    }
});

</script>

<style scoped lang="scss">

.app-header, .brand, nav, .destination {
    display: flex;
    align-items: center;
    gap: 9px;
}
.app-header {
    height: var(--sav-header-height);
    padding: 0 20px;
    background: var(--sav-header);
    border-bottom: 1px solid var(--sav-border);
    color: var(--sav-text);
}
.brand {
    flex: none;
    margin-right: 24px;
    font-size: 18px;
    font-weight: 750;
    line-height: 1.15;
    letter-spacing: -.5px;
}
.spacer { margin-left: auto; }
nav { height: 100%; gap: 26px; }
.group { position: relative; height: 100%; }
a { text-decoration: none; color: inherit; }
.destination {
    height: 100%;
    padding: 0;
    font: 550 14px var(--font-family);
    background: none;
    border: 0;
    cursor: pointer;
    color: var(--sav-text-soft);
    &:hover, &[aria-expanded=true] { color: var(--sav-accent-soft); }
    &.active { color: var(--sav-text); box-shadow: inset 0 -3px var(--sav-accent); }
    &.active i { color: var(--sav-accent-soft); }
}
.pi-angle-down { font-size: 12px; }
[aria-expanded=true] .pi-angle-down { transform: rotate(180deg); }
.reports {
    position: absolute;
    top: calc(100% + 6px);
    display: grid;
    gap: 4px;
    z-index: 15;
    background: var(--sav-panel);
    border: 1px solid var(--sav-border);
    border-radius: var(--sav-radius);
    box-shadow: 0 10px 24px #0006;
    width: 210px;
    padding: 6px;
    max-height: 65dvh;
    overflow: auto;
    a {
        display: flex;
        align-items: center;
        gap: 11px;
        min-height: 44px;
        padding: 0 12px;
        border-radius: 5px;
        font-size: 14px;
        font-weight: 500;
        color: var(--sav-text-soft);
        i { font-size: 15px; }
        .pi-check { margin-left: auto; font-size: 13px; }
        &:hover {
            background: #ffffff10;
            color: var(--sav-text);
        }
        &[aria-current="page"] {
            background: var(--sav-selection);
            color: var(--sav-accent-soft);
            font-weight: 650;
            &:hover { background: #3b315a; }
        }
        &:focus-visible {
            outline: 2px solid var(--sav-accent-soft);
            outline-offset: -2px;
        }
        @media (prefers-reduced-motion: no-preference) {
            transition: background-color 120ms, color 120ms;
        }
    }
}
.menu-button {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: 44px;
    height: 44px;
    padding: 0;
    border: none;
    border-radius: 4px;
    background-color: transparent;
    color: var(--sav-accent-soft, #b8a2ff);
    font-size: 18px;
    cursor: pointer;

    &:hover {
        background-color: var(--sav-hover, #3a3a48);
        color: var(--sav-text, #f5f5fb);
    }

    &:focus-visible {
        outline: 2px solid var(--sav-accent-soft, #b8a2ff);
        outline-offset: 2px;
    }
}

.profile {
    display: flex;
    align-items: center;
    flex: none;
    justify-content: center;
    width: 44px;
    height: 44px;
}

.avatar {
    --avatar-size: 32px;
    /* Steam frames are authored for a 184px avatar inside a 224px canvas. */
    --avatar-frame-scale: 1.2174;
    position: relative;
    flex-shrink: 0;
    width: var(--avatar-size);
    height: var(--avatar-size);
}

.avatar-image,
.avatar-fallback {
    display: block;
    width: 100%;
    height: 100%;
    border-radius: 50%;
    object-fit: cover;
}

.avatar.has-frame .avatar-image {
    border-radius: 0;
}

.avatar-fallback {
    display: flex;
    align-items: center;
    justify-content: center;
    background-color: var(--sav-panel-raised, #262430);
    color: var(--sav-accent, #a588ff);
    font-size: 18px;
}

.avatar-frame {
    position: absolute;
    top: 50%;
    left: 50%;
    width: calc(var(--avatar-size) * var(--avatar-frame-scale));
    height: calc(var(--avatar-size) * var(--avatar-frame-scale));
    transform: translate(-50%, -50%);
    pointer-events: none;
}

.sync-status {
    display: flex;
    align-items: center;
    gap: 8px;
    min-width: 0;
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 13px;

    &.is-syncing {
        color: var(--sav-accent, #a588ff);
    }
}

.sync-label {
    overflow: hidden;
    white-space: nowrap;
    text-overflow: ellipsis;
}


@include media-breakpoint-down(lg) {
    .brand { margin-right: 8px; font-size: 15px; }
    .app-header { padding: 0 10px; gap: 6px; }
    nav { gap: 14px; }
}
@include media-breakpoint-down(md) {
    nav {
        position: fixed;
        inset: auto 0 0;
        z-index: 15;
        justify-content: space-evenly;
        height: var(--sav-nav-height);
        padding-bottom: env(safe-area-inset-bottom);
        background: var(--sav-header);
        border-top: 1px solid var(--sav-border);
    }
    .destination { flex-direction: column; justify-content: center; gap: 5px; min-width: 70px; font-size: 12px; }
    .pi-angle-down { display: none; }
    .reports { top: auto; bottom: 100%; left: 50%; transform: translateX(-50%); }
    .group:last-child .reports { left: auto; right: 0; transform: none; }
    .sync-status { font-size: 11px; }
    .brand img { width: 26px; height: 26px; }
}
@media (max-width: 480px), (min-width: 769px) and (max-width: 880px) {
    .brand { margin-right: 0; gap: 7px; font-size: 14px; }
    .brand span { max-width: 10em; }
}
@media (max-width: 360px) {
    .brand { font-size: 12px; }
    .app-header { gap: 3px; padding: 0 5px; }
}
</style>
