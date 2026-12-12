import type { RouteLocationRaw } from 'vue-router';
import { PageTypes } from '@/helpers/routing';
import { parseAchievementsPreset, parseGamesPreset, firstStringQuery } from '@/router/presets';

const ACHIEVEMENTS_BY_PRESET = {
    closest: PageTypes.ClosestAchievements,
    'all-closest': PageTypes.AllClosestAchievements,
    rarest: PageTypes.RarestAchievements,
    'recently-unlocked': PageTypes.RecentlyUnlocked,
} as const;

const GAMES_BY_PRESET = {
    completed: PageTypes.CompletedGames,
    easiest: PageTypes.EasiestGames,
} as const;

type LegacyTarget = (to: { query: Record<string, unknown> }) => RouteLocationRaw;

function withoutPreset(query: Record<string, unknown>) {
    const rest = firstStringQuery(query);
    delete rest.preset;
    return rest;
}

// Short-lived preset bookmarks resolve to the proper report page URL, keeping any other filters.
export const legacyRedirects: Record<string, LegacyTarget> = {
    [PageTypes.Achievements]: to => ({
        path: ACHIEVEMENTS_BY_PRESET[parseAchievementsPreset(to.query.preset)],
        query: withoutPreset(to.query),
        replace: true,
    }),
    [PageTypes.Games]: to => ({
        path: GAMES_BY_PRESET[parseGamesPreset(to.query.preset)],
        query: withoutPreset(to.query),
        replace: true,
    }),
};
