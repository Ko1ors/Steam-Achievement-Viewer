export interface AchievementComposite {
    appID: string;
    gameName: string;
    gameIcon: string;
    iconClosed: string;
    iconOpen: string;
    name: string;
    apiname: string;
    description: string;
    percent: number;
    unlocked: boolean;
    unlockTime: string;
    globalStatsLink?: string | null;
}