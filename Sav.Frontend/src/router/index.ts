import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router';
import AchievementBrowser from '@/components/achievements/AchievementBrowser.vue';
import MasterPage from '@/components/shared/MasterPage.vue';
import { appPages } from '@/router/pages';
import { legacyRedirects } from '@/router/legacyRedirects';
import { PageTypes } from '@/helpers/routing';
import { useCurrentUserStore } from '@/stores/currentUser';
import ClosestAchievementsPage from '@/components/pages/ClosestAchievementsPage.vue';
import AllClosestAchievementsPage from '@/components/pages/AllClosestAchievementsPage.vue';
import RareAchievementsPage from '@/components/pages/RareAchievementsPage.vue';
import RecentlyUnlockedPage from '@/components/pages/RecentlyUnlockedPage.vue';
import PerfectGamesPage from '@/components/pages/PerfectGamesPage.vue';
import EasiestGamesPage from '@/components/pages/EasiestGamesPage.vue';

// Each report is a proper page URL.
// Achievements / Games are section entries that land on their default report.
const reportRoutes: RouteRecordRaw[] = [
    {
        path: PageTypes.Achievements,
        redirect: legacyRedirects[PageTypes.Achievements],
        component: AchievementBrowser,
        meta: { achievements: true },
        children: [
            { path: PageTypes.ClosestAchievements, component: ClosestAchievementsPage },
            { path: PageTypes.AllClosestAchievements, component: AllClosestAchievementsPage },
            { path: PageTypes.RarestAchievements, component: RareAchievementsPage },
            { path: PageTypes.RecentlyUnlocked, component: RecentlyUnlockedPage },
        ],
    },
    {
        path: PageTypes.GameDetails,
        name: PageTypes.GameDetails,
        component: () => import('@/components/pages/GameDetailsPage.vue'),
    },
    { path: PageTypes.PerfectGames, component: PerfectGamesPage },
    { path: PageTypes.EasiestGames, component: EasiestGamesPage },
];

const routes: RouteRecordRaw[] = [
    {
        path: '/',
        component: MasterPage,
        children: [
            { path: PageTypes.Games, redirect: legacyRedirects[PageTypes.Games] },
            ...appPages.flatMap(page => page.component ? [{
                path: page.path === PageTypes.Home ? '' : page.path,
                component: page.component,
            }] : []),
            ...reportRoutes,
        ],
    },
    { path: '/:pathMatch(.*)*', redirect: '/' },
];

const router = createRouter({
    history: createWebHistory(),
    routes,
});

router.beforeEach(async to => {
    const currentUser = useCurrentUserStore();
    await currentUser.ensureLoadedAsync();

    if (to.meta.achievements) {
        const value = to.query.appId;
        const appId = typeof value === 'string' && /^\d+$/.test(value) ? value : undefined;
        const common = to.path === PageTypes.ClosestAchievements || to.path === PageTypes.AllClosestAchievements;
        const path = common
            ? (appId ? PageTypes.ClosestAchievements : PageTypes.AllClosestAchievements)
            : to.path;
        if (path !== to.path || value !== appId)
            return { path, query: { ...to.query, appId }, hash: to.hash, replace: true };
    }

    const isRedirect = to.path in legacyRedirects
        || to.path === PageTypes.Achievements
        || to.path === PageTypes.Games;

    if (currentUser.isWebMode && to.path === PageTypes.Settings)
        return { path: PageTypes.Auth };

    // v1 kept Settings reachable while no user was loaded (the Steam Web API key lives there)
    const isAlwaysAvailable = !isRedirect && (to.path === PageTypes.Auth || to.path === PageTypes.Settings);

    if (!currentUser.isLoggedIn && !isAlwaysAvailable)
        return { path: PageTypes.Auth };

    return true;
});

export default router;
