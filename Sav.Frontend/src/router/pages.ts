import type { RouteComponent } from 'vue-router';
import { PageTypes } from '@/helpers/routing';
import HomePage from '@/components/pages/HomePage.vue';
import AchievementsPage from '@/components/pages/AchievementsPage.vue';
import GamesPage from '@/components/pages/GamesPage.vue';
import SettingsPage from '@/components/pages/SettingsPage.vue';
import AuthPage from '@/components/pages/AuthPage.vue';

export interface AppPage {
    path: PageTypes;
    label: string;
    icon: string;
    component: RouteComponent;
}

export const appPages: AppPage[] = [
    {
        path: PageTypes.Home,
        label: 'Home',
        icon: 'pi pi-home',
        component: HomePage
    },
    {
        path: PageTypes.Achievements,
        label: 'Achievements',
        icon: 'pi pi-trophy',
        component: AchievementsPage
    },
    {
        path: PageTypes.Games,
        label: 'Games',
        icon: 'pi pi-th-large',
        component: GamesPage
    },
    {
        path: PageTypes.Settings,
        label: 'Settings',
        icon: 'pi pi-cog',
        component: SettingsPage
    },
    {
        path: PageTypes.Auth,
        label: 'Login',
        icon: 'pi pi-sign-in',
        component: AuthPage
    }
];
