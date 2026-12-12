export interface UserSettings {
    steamId: string | null;
    // Desktop mode only; web mode never returns the server-global key.
    steamApiKey: string | null;
    autoUpdateIntervalMinutes: number;
}
