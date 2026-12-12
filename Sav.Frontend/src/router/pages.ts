import type { RouteComponent } from 'vue-router';
import { PageTypes } from '@/helpers/routing';
import HomePage from '@/components/pages/HomePage.vue';
import SettingsPage from '@/components/pages/SettingsPage.vue';
import AuthPage from '@/components/pages/AuthPage.vue';

export interface AppPage {
    path: PageTypes;
    label: string;
    icon: string;
    // Absent for section entries (Achievements, Games): the router redirects
    // them to their default report page instead of rendering a component.
    component?: RouteComponent;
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
        icon: 'pi pi-trophy'
    },
    {
        path: PageTypes.Games,
        label: 'Games',
        icon: 'pi pi-th-large'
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
