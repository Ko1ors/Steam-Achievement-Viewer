<template>
    <Transition name="backdrop">
        <div v-if="isMobile && isOpen" class="sidebar-backdrop" @click="emit('close')"></div>
    </Transition>

    <aside
        id="app-sidebar"
        class="sidebar"
        :class="{ 'is-open': isOpen }"
        :inert="isMobile && !isOpen"
        :aria-hidden="isMobile && !isOpen ? 'true' : undefined">
        <div class="brand">
            <i class="fa-brands fa-steam brand-icon" aria-hidden="true"></i>
            <span class="brand-title">Steam Achievement Viewer</span>
            <button
                v-if="isMobile"
                ref="closeButton"
                type="button"
                class="sidebar-close"
                aria-label="Close navigation"
                @click="emit('close')">
                <i class="pi pi-times" aria-hidden="true"></i>
            </button>
        </div>
        <nav class="nav" aria-label="Main navigation">
            <template v-for="page in visiblePages" :key="page.path">
                <RouterLink
                    :to="page.path"
                    class="nav-item"
                    :class="{
                        'is-active': isActive(page),
                        'is-disabled': isDisabled(page),
                    }"
                    :aria-current="isActive(page) && !isDisabled(page) ? 'page' : undefined"
                    :aria-disabled="isDisabled(page)"
                    @click="preventNavigation($event, page)">
                    <i :class="page.icon" aria-hidden="true"></i>
                    <span class="nav-label">{{ page.label }}</span>
                </RouterLink>

                <div v-if="page.path === PageTypes.Achievements" class="nav-subitems" aria-label="Achievement views">
                    <RouterLink
                        v-for="preset in ACHIEVEMENTS_PRESETS"
                        :key="preset.path"
                        :to="preset.path"
                        class="nav-subitem"
                        :class="{
                            'is-active': route.path === preset.path,
                            'is-disabled': isSectionDisabled,
                        }"
                        :aria-current="route.path === preset.path ? 'page' : undefined"
                        :aria-disabled="isSectionDisabled"
                        @click="preventSectionNavigation($event)">
                        <span class="nav-subitem-dot" aria-hidden="true"></span>
                        <span class="nav-subitem-label">{{ preset.label }}</span>
                    </RouterLink>
                </div>

                <div v-if="page.path === PageTypes.Games" class="nav-subitems" aria-label="Game views">
                    <RouterLink
                        v-for="preset in GAMES_PRESETS"
                        :key="preset.path"
                        :to="preset.path"
                        class="nav-subitem"
                        :class="{
                            'is-active': route.path === preset.path,
                            'is-disabled': isSectionDisabled,
                        }"
                        :aria-current="route.path === preset.path ? 'page' : undefined"
                        :aria-disabled="isSectionDisabled"
                        @click="preventSectionNavigation($event)">
                        <span class="nav-subitem-dot" aria-hidden="true"></span>
                        <span class="nav-subitem-label">{{ preset.label }}</span>
                    </RouterLink>
                </div>
            </template>
        </nav>
        <div v-if="buildInfo" class="sidebar-footer">
            <a
                v-if="buildInfo.commitUrl"
                class="build-info"
                :href="buildInfo.commitUrl"
                target="_blank"
                rel="noopener noreferrer"
                :title="`Deployed commit ${buildInfo.commit}`">
                {{ buildInfo.display }}
            </a>
            <span
                v-else
                class="build-info"
                :title="buildInfo.commit ? `Deployed commit ${buildInfo.commit}` : undefined">
                {{ buildInfo.display }}
            </span>
        </div>
    </aside>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { appPages, type AppPage } from '@/router/pages';
import { PageTypes } from '@/helpers/routing';
import { useBuildInfoStore } from '@/stores/buildInfo';
import { useCurrentUserStore } from '@/stores/currentUser';

defineProps<{
    isOpen: boolean;
    isMobile: boolean;
}>();

const emit = defineEmits<{
    close: [];
}>();

const currentUser = useCurrentUserStore();
const buildInfoStore = useBuildInfoStore();
const buildInfo = computed(() => buildInfoStore.info);
const route = useRoute();
const closeButton = ref<HTMLButtonElement | null>(null);

onMounted(() => {
    void buildInfoStore.loadAsync();
});

// v1 kept Login and Settings reachable while no user was loaded; the API key is added in Settings
const ALWAYS_AVAILABLE: PageTypes[] = [PageTypes.Auth, PageTypes.Settings];

// Web mode has no per-user settings page: identity lives on Login, API key/interval are server-managed.
const visiblePages = computed(() => appPages.filter(page =>
    !(currentUser.isWebMode && page.path === PageTypes.Settings)));

const ACHIEVEMENTS_PRESETS: { path: PageTypes; label: string }[] = [
    { path: PageTypes.ClosestAchievements, label: 'Most Common by Game' },
    { path: PageTypes.AllClosestAchievements, label: 'Most Common' },
    { path: PageTypes.RarestAchievements, label: 'Rarest' },
    { path: PageTypes.RecentlyUnlocked, label: 'Recently Unlocked' },
];

const GAMES_PRESETS: { path: PageTypes; label: string }[] = [
    { path: PageTypes.PerfectGames, label: 'Perfect' },
    { path: PageTypes.EasiestGames, label: 'Easiest' },
];

const isDisabled = (page: AppPage) => !currentUser.isLoggedIn && !ALWAYS_AVAILABLE.includes(page.path);

// A section is active while any of its report pages is the current route.
const isActive = (page: AppPage) => {
    if (page.path === PageTypes.Home) return route.path === PageTypes.Home;
    if (page.path === PageTypes.Achievements)
        return ACHIEVEMENTS_PRESETS.some(p => p.path === (route.path as PageTypes)) || route.path === PageTypes.Achievements;
    if (page.path === PageTypes.Games)
        return GAMES_PRESETS.some(p => p.path === (route.path as PageTypes)) || route.path === PageTypes.Games;
    return route.path === page.path;
};

const isSectionDisabled = computed(() => !currentUser.isLoggedIn);

const preventNavigation = (event: MouseEvent, page: AppPage) => {
    if (isDisabled(page))
        event.preventDefault();
};

const preventSectionNavigation = (event: MouseEvent) => {
    if (isSectionDisabled.value)
        event.preventDefault();
};

defineExpose({
    focusCloseButton: () => closeButton.value?.focus(),
});
</script>

<style scoped lang="scss">
.sidebar {
    display: flex;
    flex-direction: column;
    flex-shrink: 0;
    width: 248px;
    padding: 16px 12px;
    background-color: var(--sav-panel, #15161e);
    border-right: 1px solid var(--sav-border, #282932);
    overflow-y: auto;
    overscroll-behavior: contain;
}

.brand {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 2px 10px 20px;
    color: var(--sav-text-soft, #a4a6b6);
}

.brand-icon {
    font-size: 26px;
    color: var(--sav-accent, #a588ff);
}

.brand-title {
    flex: 1;
    font-size: 14px;
    font-weight: 700;
    line-height: 1.25;
}

.sidebar-close {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: 36px;
    height: 36px;
    margin-right: -4px;
    padding: 0;
    border: none;
    border-radius: 4px;
    background-color: transparent;
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 16px;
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

.nav {
    display: flex;
    flex-direction: column;
    gap: 2px;
}

.nav-item {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 10px 12px;
    border-radius: 6px;
    /* Hover reads as a flat charcoal row, not an accent tint. */
    background-color: transparent;
    color: var(--sav-accent-soft, #b8a2ff);
    font-size: 14px;
    text-decoration: none;
    transition: background-color 0.15s ease, color 0.15s ease;

    .pi {
        flex-shrink: 0;
        width: 16px;
        font-size: 14px;
        text-align: center;
    }

    &:hover {
        background-color: var(--sav-hover, #3a3a48);
        color: var(--sav-text, #f5f5fb);
    }

    /* Active section keeps the full-width violet wash (ribbon removed). */
    &.is-active,
    &.router-link-exact-active {
        background-color: var(--sav-selection, #2c2544);
        color: var(--sav-text, #f5f5fb);
    }

    &:focus-visible {
        outline: 2px solid var(--sav-accent-soft, #b8a2ff);
        outline-offset: 2px;
    }

    &.is-disabled {
        opacity: 0.45;
        pointer-events: none;
    }
}

.nav-subitems {
    display: flex;
    flex-direction: column;
    gap: 2px;
    margin: 2px 0 4px 20px;
}

.nav-subitem {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 44px;
    padding: 8px 10px;
    border-radius: 6px;
    background-color: transparent;
    color: var(--sav-text-soft, #a4a6b6);
    font-size: 13px;
    text-decoration: none;
    transition: background-color 0.15s ease, color 0.15s ease;

    &:hover {
        background-color: var(--sav-hover, #3a3a48);
        color: var(--sav-text, #f5f5fb);
    }

    /* Active sub-item uses the same full-width wash; no left accent bar. */
    &.is-active {
        background-color: var(--sav-selection, #2c2544);
        color: var(--sav-text, #f5f5fb);
    }

    &.is-disabled {
        opacity: 0.45;
        pointer-events: none;
    }

    &:focus-visible {
        outline: 2px solid var(--sav-accent-soft, #b8a2ff);
        outline-offset: 2px;
    }
}

.nav-subitem-dot {
    flex-shrink: 0;
    width: 6px;
    height: 6px;
    border-radius: 50%;
    background-color: var(--sav-text-muted, #a4a6b6);
}

.nav-subitem.is-active .nav-subitem-dot {
    background-color: var(--sav-accent, #a588ff);
}

.nav-subitem-label {
    white-space: nowrap;
}

.sidebar-footer {
    margin-top: auto;
    padding: 16px 10px 2px;
}

.build-info {
    display: inline-block;
    max-width: 100%;
    overflow: hidden;
    color: var(--sav-text-faint, #8b8d9c);
    font-size: 11px;
    font-family: ui-monospace, SFMono-Regular, Menlo, monospace;
    text-overflow: ellipsis;
    white-space: nowrap;

    &:hover {
        color: var(--sav-text-soft, #a4a6b6);
    }
}

a.build-info {
    text-decoration: none;

    &:hover {
        text-decoration: underline;
    }
}

.sidebar-backdrop {
    position: fixed;
    inset: 0;
    z-index: 55;
    background-color: rgba(9, 9, 14, 0.65);
}

.backdrop-enter-active,
.backdrop-leave-active {
    transition: opacity 0.2s ease;
}

.backdrop-enter-from,
.backdrop-leave-to {
    opacity: 0;
}

@include media-breakpoint-down(lg) {
    .sidebar {
        position: fixed;
        top: 0;
        bottom: 0;
        left: 0;
        z-index: 60;
        width: min(280px, 82vw);
        padding-bottom: calc(16px + env(safe-area-inset-bottom, 0px));
        box-shadow: 0 0 24px rgba(0, 0, 0, 0.5);
        transform: translateX(-100%);
        transition: transform 0.22s ease;

        &.is-open {
            transform: translateX(0);
        }
    }

    .nav-item {
        padding: 12px;
        font-size: 15px;
    }
}

@media (prefers-reduced-motion: reduce) {
    .sidebar {
        transition: none;
    }

    .backdrop-enter-active,
    .backdrop-leave-active {
        transition: none;
    }
}
</style>
