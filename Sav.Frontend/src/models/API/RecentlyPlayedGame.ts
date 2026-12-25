export type PlayDateSource = 'Steam' | 'TwoWeekPlaytime' | 'Detected';

export interface RemainingAchievement {
    apiname: string;
    name: string;
    description: string;
    iconClosed: string;
    percent: number;
}

export interface RecentlyPlayedGame {
    appID: string;
    name: string;
    gameIcon: string | null;
    logo: string | null;
    gameLogoSmall: string | null;
    storeLink: string | null;
    hoursOnRecord: string | null;
    hoursLast2Weeks: string | null;
    lastPlayedAt: string | null;
    playDetectedAt: string | null;
    playDateSource: PlayDateSource;
    earnedCount: number;
    totalCount: number;
    nextAchievements: RemainingAchievement[];
}
