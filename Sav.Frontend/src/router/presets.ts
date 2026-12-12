export type AchievementsPreset = 'closest' | 'all-closest' | 'rarest' | 'recently-unlocked';
export type GamesPreset = 'completed' | 'easiest';

export const ACHIEVEMENTS_PRESETS: { value: AchievementsPreset; label: string }[] = [
    { value: 'closest', label: 'Closest' },
    { value: 'all-closest', label: 'All Closest' },
    { value: 'rarest', label: 'Rarest' },
    { value: 'recently-unlocked', label: 'Recently Unlocked' },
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

export function firstStringQuery(source: Record<string, unknown>): Record<string, string> {
    const query: Record<string, string> = {};
    for (const [key, value] of Object.entries(source)) {
        if (typeof value === 'string' && value)
            query[key] = value;
    }
    return query;
}
