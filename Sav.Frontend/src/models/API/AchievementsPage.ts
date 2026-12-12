import type { AchievementComposite } from './AchievementComposite';

export type AchievementSortKey = 'GlobalRateDesc' | 'GlobalRateAsc' | 'NewestFirst' | 'OldestFirst' | 'NameAsc';

export interface AchievementsPage {
    items: AchievementComposite[];
    page: number;
    count: number;
    totalCount: number;
    earnedCount: number;
    totalAchievements: number;
}

export interface AchievementGameOption {
    appID: string;
    name: string;
    gameIcon: string | null;
    logo: string | null;
    gameLogoSmall: string | null;
    earnedCount: number;
    totalCount: number;
    isCompleted: boolean;
}

export interface AchievementsQueryParams {
    steamId?: string;
    appId?: string;
    locked?: boolean;
    search?: string;
    sort?: AchievementSortKey;
    page?: number;
    count?: number;
    silent?: boolean;
}

/** Unknown global rates use the -1 sentinel and must never render as 0.0%. */
export function formatGlobalRate(percent: number): string {
    return percent < 0 ? 'Rate unknown' : `${percent.toFixed(1)}%`;
}
