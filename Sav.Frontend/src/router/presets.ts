export type AchievementsPreset = 'closest' | 'all-closest' | 'rarest' | 'last';
export type GamesPreset = 'completed' | 'easiest';

export const ACHIEVEMENTS_PRESETS: { value: AchievementsPreset; label: string }[] = [
    { value: 'closest', label: 'Closest' },
    { value: 'all-closest', label: 'All Closest' },
    { value: 'rarest', label: 'Rarest' },
    { value: 'last', label: 'Last Achieved' },
];

export const GAMES_PRESETS: { value: GamesPreset; label: string }[] = [
    { value: 'completed', label: 'Completed' },
    { value: 'easiest', label: 'Easiest' },
];

export function parseAchievementsPreset(value: unknown): AchievementsPreset {
    const raw = typeof value === 'string' ? value : '';
    return ACHIEVEMENTS_PRESETS.some(p => p.value === raw) ? (raw as AchievementsPreset) : 'all-closest';
}

export function parseGamesPreset(value: unknown): GamesPreset {
    return value === 'easiest' ? 'easiest' : 'completed';
}

export function achievementsPresetFromQuery(query: Record<string, unknown>): AchievementsPreset {
    if (typeof query.preset === 'string' && query.preset)
        return parseAchievementsPreset(query.preset);

    const locked = String(query.locked ?? 'true').toLowerCase();
    const sort = String(query.sort ?? '');
    if (locked === 'true' && sort === 'GlobalRateAsc')
        return 'rarest';
    if (locked === 'false' && sort === 'NewestFirst')
        return 'last';
    if (locked === 'true' && sort === 'GlobalRateDesc')
        return typeof query.appId === 'string' && query.appId ? 'closest' : 'all-closest';
    return 'all-closest';
}

export function gamesPresetFromQuery(query: Record<string, unknown>): GamesPreset {
    return parseGamesPreset(query.preset);
}

export function firstStringQuery(source: Record<string, unknown>): Record<string, string> {
    const query: Record<string, string> = {};
    for (const [key, value] of Object.entries(source)) {
        if (typeof value === 'string' && value)
            query[key] = value;
    }
    return query;
}
