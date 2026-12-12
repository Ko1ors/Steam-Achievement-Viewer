import type { UserProfile } from './UserProfile';

export interface CurrentUser {
    appMode: string | null;
    isLoggedIn: boolean;
    steamId: string | null;
    profile: UserProfile | null;
    queueSize: number;
}
