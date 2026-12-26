export interface GameDetails {
    appID: string;
    name: string;
    logo: string | null;
    hoursPlayed: number | null;
    lastPlayedAt: string | null;
    earnedCount: number;
    totalCount: number;
}
