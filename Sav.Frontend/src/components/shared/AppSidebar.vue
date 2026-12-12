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
            <template v-for="page in appPages" :key="page.path">
                <RouterLink
                    :to="page.path"
                    class="nav-item"
                    :class="{ 'is-disabled': isDisabled(page) }"
                    :aria-disabled="isDisabled(page)"
                    @click="preventNavigation($event, page)">
                    <i :class="page.icon" aria-hidden="true"></i>
                    <span class="nav-label">{{ page.label }}</span>
                </RouterLink>

                <div v-if="page.path === PageTypes.Achievements" class="nav-subitems" aria-label="Achievement views">
                    <RouterLink
                        v-for="preset in ACHIEVEMENTS_PRESETS"
                        :key="preset.value"
                        :to="{ path: PageTypes.Achievements, query: { preset: preset.value } }"
                        class="nav-subitem"
                        :class="{
                            'is-active': activeAchievementsPreset === preset.value,
                            'is-disabled': isSectionDisabled,
                        }"
                        :aria-current="activeAchievementsPreset === preset.value ? 'page' : undefined"
                        :aria-disabled="isSectionDisabled"
                        @click="preventSectionNavigation($event)">
                        <span class="nav-subitem-dot" aria-hidden="true"></span>
                        <span>{{ preset.label }}</span>
                    </RouterLink>
                </div>

                <div v-if="page.path === PageTypes.Games" class="nav-subitems" aria-label="Game views">
                    <RouterLink
                        v-for="preset in GAMES_PRESETS"
                        :key="preset.value"
                        :to="{ path: PageTypes.Games, query: { preset: preset.value } }"
                        class="nav-subitem"
                        :class="{
                            'is-active': activeGamesPreset === preset.value,
                            'is-disabled': isSectionDisabled,
                        }"
                        :aria-current="activeGamesPreset === preset.value ? 'page' : undefined"
                        :aria-disabled="isSectionDisabled"
                        @click="preventSectionNavigation($event)">
                        <span class="nav-subitem-dot" aria-hidden="true"></span>
                        <span>{{ preset.label }}</span>
                    </RouterLink>
                </div>
            </template>
        </nav>
    </aside>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue';
import { useRoute } from 'vue-router';
import { appPages, type AppPage } from '@/router/pages';
import { PageTypes } from '@/helpers/routing';
import { achievementsPresetFromQuery, gamesPresetFromQuery, ACHIEVEMENTS_PRESETS, GAMES_PRESETS } from '@/router/presets';
import { useCurrentUserStore } from '@/stores/currentUser';

defineProps<{
    isOpen: boolean;
    isMobile: boolean;
}>();

const emit = defineEmits<{
    close: [];
}>();

const currentUser = useCurrentUserStore();
const route = useRoute();
const closeButton = ref<HTMLButtonElement | null>(null);

const activeAchievementsPreset = computed(() =>
    route.path === PageTypes.Achievements ? achievementsPresetFromQuery(route.query) : '');
const activeGamesPreset = computed(() =>
    route.path === PageTypes.Games ? gamesPresetFromQuery(route.query) : '');
const isSectionDisabled = computed(() => !currentUser.isLoggedIn);

// v1 kept Login and Settings reachable while no user was loaded; the API key is added in Settings
const ALWAYS_AVAILABLE: PageTypes[] = [PageTypes.Auth, PageTypes.Settings];

const isDisabled = (page: AppPage) => !currentUser.isLoggedIn && !ALWAYS_AVAILABLE.includes(page.path);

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
    width: 240px;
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
    padding: 0 8px 20px;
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
    gap: 4px;
}

.nav-item {
    display: flex;
    align-items: center;
    gap: 10px;
    padding: 10px 12px;
    border-radius: 4px;
    color: var(--sav-accent-soft, #b8a2ff);
    font-size: 14px;
    text-decoration: none;
    transition: background-color 0.15s ease, color 0.15s ease;

    .pi {
        width: 16px;
        font-size: 14px;
    }

    &:hover {
        background-color: var(--sav-hover, #3a3a48);
        color: var(--sav-text, #f5f5fb);
    }

    &.router-link-exact-active {
        background-color: var(--sav-selection, #2c2544);
        color: var(--sav-text, #f5f5fb);
        box-shadow: inset 3px 0 0 var(--sav-accent, #a588ff);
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
    margin: 0 0 2px 14px;
    padding-left: 12px;
    border-left: 1px solid var(--sav-border, #282932);
}

.nav-subitem {
    display: flex;
    align-items: center;
    gap: 8px;
    min-height: 44px;
    padding: 8px 10px;
    border-radius: 4px;
    color: var(--sav-text-soft, #a4a6b6);
    font-size: 13px;
    text-decoration: none;
    transition: background-color 0.15s ease, color 0.15s ease;

    &:hover {
        background-color: var(--sav-hover, #3a3a48);
        color: var(--sav-text, #f5f5fb);
    }

    &.is-active {
        background-color: var(--sav-selection, #2c2544);
        color: var(--sav-text, #f5f5fb);
        box-shadow: inset 3px 0 0 var(--sav-accent, #a588ff);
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
