import type { RouteLocationRaw } from 'vue-router';
import { PageTypes } from '@/helpers/routing';
import { firstStringQuery } from '@/router/presets';

type LegacyTarget = (to: { query: Record<string, unknown> }) => RouteLocationRaw;

export const legacyRedirects: Record<string, LegacyTarget> = {
    [PageTypes.ClosestAchievements]: to => ({
        path: PageTypes.Achievements,
        query: { ...firstStringQuery(to.query), preset: 'closest' },
        replace: true,
    }),
    [PageTypes.AllClosestAchievements]: to => ({
        path: PageTypes.Achievements,
        query: { ...firstStringQuery(to.query), preset: 'all-closest' },
        replace: true,
    }),
    [PageTypes.RarestAchievements]: to => ({
        path: PageTypes.Achievements,
        query: { ...firstStringQuery(to.query), preset: 'rarest' },
        replace: true,
    }),
    [PageTypes.LastAchieved]: to => ({
        path: PageTypes.Achievements,
        query: { ...firstStringQuery(to.query), preset: 'last' },
        replace: true,
    }),
    [PageTypes.CompletedGames]: to => ({
        path: PageTypes.Games,
        query: { ...firstStringQuery(to.query), preset: 'completed' },
        replace: true,
    }),
    [PageTypes.EasiestGames]: to => ({
        path: PageTypes.Games,
        query: { ...firstStringQuery(to.query), preset: 'easiest' },
        replace: true,
    }),
};
