import { AchievementComposite } from "@/models/API/AchievementComposite";
import { CompletedGameComposite } from "@/models/API/CompletedGameComposite";
import { CompletionGameComposite } from "@/models/API/CompletionGameComposite";
import { CurrentUser } from "@/models/API/CurrentUser";
import { GameDto } from "@/models/API/GameDto";
import { PagedResult } from "@/models/API/PagedResult";
import { ProfileUpdateResult } from "@/models/API/ProfileUpdateResult";
import { GamesUpdateResult } from "@/models/API/GamesUpdateResult";
import { GameSyncStatusPage } from "@/models/API/GameSyncStatus";
import { SyncProgress } from "@/models/API/SyncProgress";
import { UserProfile } from "@/models/API/UserProfile";
import { UserSettings } from "@/models/API/UserSettings";
import type { AchievementGameOption, AchievementsPage, AchievementsQueryParams } from "@/models/API/AchievementsPage";
import type { GameDetails } from "@/models/API/GameDetails";
import type { RecentlyPlayedGame } from "@/models/API/RecentlyPlayedGame";
import { BuildInfo } from "@/models/API/BuildInfo";
import { notifyError } from "@/helpers/notifications";
import { useSteamIdentityStore } from "@/stores/steamIdentity";

// VITE_SERVICE_API_URL only applies to the Vite dev server. Packaged builds are always served by
// the API host itself, so baking a dev URL into a production bundle would point at localhost.
export const baseUrl = (import.meta.env.DEV && import.meta.env.VITE_SERVICE_API_URL) || window.location.origin;
export const apiUrl = baseUrl + "/api";

export interface Response<T> {
    success: boolean;
    message: string;
    status?: number;
    data: T | null;
}

/** Requests stay silent when the caller renders its own fallback state (e.g. the shell header). */
export interface RequestOptions extends RequestInit {
    silent?: boolean;
}


// Games

export const getGameDetailsAsync = (steamId: string, appId: string) =>
    getAsync<GameDetails>(apiUrl + "/games/GetGameDetails" + toQueryString({ steamId, appId }), { silent: true });

export const getCompletedGamesAsync = async function(steamId?: string, take: number = 25, skip: number = 0, silent: boolean = false) : Promise<Response<PagedResult<CompletedGameComposite>>> {
    const response = await getAsync<PagedResult<CompletedGameComposite>>(apiUrl + "/games/GetCompletedGames" + toQueryString({ steamId, take, skip }), { silent });
    return response;
}

export const getIncompleteGamesAsync = async function(steamId?: string, take: number = 25, skip: number = 0) : Promise<Response<GameDto[]>> {
    const response = await getAsync<GameDto[]>(apiUrl + "/games/GetIncompleteGames" + toQueryString({ steamId, take, skip }));
    return response;
}

export const getGameClosestAchievementsAsync = async function(steamId: string | undefined, gameId: string) : Promise<Response<AchievementComposite[]>> {
    const response = await getAsync<AchievementComposite[]>(apiUrl + "/games/GetGameClosestAchievements" + toQueryString({ steamId, appid: gameId }));
    return response;
}

export const getClosestAchievementsAsync = async function(steamId?: string, take: number = 25, skip: number = 0, silent: boolean = false) : Promise<Response<AchievementComposite[]>> {
    const response = await getAsync<AchievementComposite[]>(apiUrl + "/games/GetClosestAchievements" + toQueryString({ steamId, take, skip }), { silent });
    return response;
}

export const getEasiestGamesToCompleteAsync = async function(steamId?: string, page: number = 1, count: number = 25) : Promise<Response<PagedResult<CompletionGameComposite>>> {
    const response = await getAsync<PagedResult<CompletionGameComposite>>(apiUrl + "/games/GetPagedEasiestGamesToComplete" + toQueryString({ steamId, page, count }));
    return response;
}

export const getRecentlyPlayedGamesAsync = async function(steamId?: string, take: number = 6, silent: boolean = false) : Promise<Response<RecentlyPlayedGame[]>> {
    const response = await getAsync<RecentlyPlayedGame[]>(apiUrl + "/games/GetRecentlyPlayedGames" + toQueryString({ steamId, take }), { silent });
    return response;
}

/**
 * Last-resort cover source for apps whose legacy ".../steam/apps/{appId}/header.jpg" URL no longer
 * exists. The endpoint resolves the hashed store asset URL and redirects to it.
 */
export const gameCoverUrl = function(appId?: string) : string | undefined {
    return appId ? apiUrl + "/games/GetGameCover" + toQueryString({ appid: appId }) : undefined;
}

export const gameHeroUrl = (appId: string) =>
    `https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/${appId}/library_hero.jpg`;

export const libraryCoverUrl = (appId: string) =>
    `https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/${appId}/library_600x900.jpg`;

export const getRarestAchievementsAsync = async function(steamId?: string, page: number = 1, count: number = 100, silent: boolean = false) : Promise<Response<AchievementComposite[]>> {
    const response = await getAsync<AchievementComposite[]>(apiUrl + "/achievements/GetRarestAchievements" + toQueryString({ steamId, page, count }), { silent });
    return response;
}

export const getLatestAchievementsAsync = async function(steamId?: string, page: number = 1, count: number = 100, silent: boolean = false) : Promise<Response<AchievementComposite[]>> {
    const response = await getAsync<AchievementComposite[]>(apiUrl + "/achievements/GetLatestAchievements" + toQueryString({ steamId, page, count }), { silent });
    return response;
}
export const getAchievementsAsync = async function(params: AchievementsQueryParams = {}) : Promise<Response<AchievementsPage>> {
    const { steamId, appId, locked = true, excludeCompleted = false, search, sort, page = 1, count = 50, silent = false } = params;
    const response = await getAsync<AchievementsPage>(
        apiUrl + "/achievements/GetAchievements" + toQueryString({ steamId, appId, locked, excludeCompleted: excludeCompleted || undefined, search, sort, page, count }),
        { silent });
    return response;
}

export const getAchievementGamesAsync = async function(steamId?: string, silent: boolean = false) : Promise<Response<AchievementGameOption[]>> {
    const response = await getAsync<AchievementGameOption[]>(apiUrl + "/achievements/GetAchievementGames" + toQueryString({ steamId }), { silent });
    return response;
}

// Steam

const steamSignInUrl = apiUrl + '/steam/sign-in';

const pendingSteamSignIn = 'sav-steam-sign-in';

export const redirectToSteam = (attempt: string) => {
    sessionStorage.setItem(pendingSteamSignIn, attempt);
    window.location.assign(steamSignInUrl + '/' + attempt);
};

export const takeSteamSignInAttempt = () => {
    const attempt = sessionStorage.getItem(pendingSteamSignIn);
    sessionStorage.removeItem(pendingSteamSignIn);
    return attempt;
};

export const openSteamSignInAsync = async (attempt: string) =>
    (await postAsync<void>(steamSignInUrl + '/open', { attempt }, { silent: true })).success;

export const getSteamSignInResultAsync = (attempt: string) =>
    postAsync<{ steamId: string | null }>(steamSignInUrl + '/result', { attempt }, { silent: true });

export const getCurrentUserAsync = async function() : Promise<Response<CurrentUser>> {
    return await getAsync<CurrentUser>(apiUrl + "/steam/currentUser", { silent: true });
}

export const updateCurrentUserAsync = async function(steamId: string) : Promise<Response<CurrentUser>> {
    return await postAsync<CurrentUser>(apiUrl + "/steam/currentUser", { steamId });
}

export const getUserProfileAsync = async function(steamId?: string) : Promise<Response<UserProfile>> {
    return await getAsync<UserProfile>(apiUrl + "/steam/profile" + toQueryString({ steamId }));
}

export const getQueueSizeAsync = async function() : Promise<Response<number>> {
    return await getAsync<number>(apiUrl + "/steam/queueSize", { silent: true });
}

export const getSyncProgressAsync = async function() : Promise<Response<SyncProgress>> {
    return await getAsync<SyncProgress>(apiUrl + "/steam/syncProgress", { silent: true });
}

export const getGameSyncStatusAsync = async function(page: number = 1, count: number = 25, search?: string, status?: string) : Promise<Response<GameSyncStatusPage>> {
    return await getAsync<GameSyncStatusPage>(apiUrl + "/steam/gameSyncStatus" + toQueryString({ page, count, search, status }), { silent: true });
}

export const updateProfileAsync = async function(steamId: string) : Promise<Response<ProfileUpdateResult>> {
    return await postAsync<ProfileUpdateResult>(apiUrl + "/steam/updateProfile", steamId, { silent: true });
}

export const updateGamesAsync = async function(steamId: string) : Promise<Response<GamesUpdateResult>> {
    return await postAsync<GamesUpdateResult>(apiUrl + "/steam/updateGames", steamId, { silent: true });
}

export const queueAchievementsUpdateAsync = async function(force: boolean = false) : Promise<Response<unknown>> {
    return await postAsync<unknown>(apiUrl + "/steam/queueAchievementsUpdate" + toQueryString({ force: force || undefined }), {}, { silent: true });
}

/**
 * Asks the web host to refresh the Steam library when it went stale. Returns true when a
 * background refresh was started; the host throttles it, so it is cheap to call on every visit.
 */
export const refreshLibraryIfStaleAsync = async function() : Promise<Response<boolean>> {
    return await postAsync<boolean>(apiUrl + "/steam/refreshIfStale", {}, { silent: true });
}



// Build

export const getBuildInfoAsync = async function() : Promise<Response<BuildInfo>> {
    return await getAsync<BuildInfo>(apiUrl + "/version", { silent: true });
}

// Settings

export const getSettingsAsync = async function() : Promise<Response<UserSettings>> {
    return await getAsync<UserSettings>(apiUrl + "/settings", { silent: true });
}

export const updateSettingsAsync = async function(settings: UserSettings) : Promise<Response<UserSettings>> {
    return await putAsync<UserSettings>(apiUrl + "/settings", settings, { silent: true });
}



// Shared

const toQueryString = function(params: Record<string, string | number | boolean | undefined>) {
    const query = new URLSearchParams();
    Object.entries(params).forEach(([key, value]) => {
        if (value !== undefined && value !== '')
            query.append(key, String(value));
    });
    const result = query.toString();
    return result ? `?${result}` : '';
}

const getResponseContentAsync = async function(response: globalThis.Response) {
    const text = await response.text();
    try {
        return JSON.parse(text);
    } catch (e) {
        return text;
    }  
}

const withSteamIdHeader = function(init: RequestInit) : RequestInit {
    const steamId = useSteamIdentityStore().steamId;
    if (!steamId) return init;

    const headers = new Headers(init.headers);
    headers.set('X-Steam-Id', steamId);
    return { ...init, headers };
}

export const getAsync = async function <T>(url: string, options?: RequestOptions, ignoreRedirect: boolean = false) {
    const { silent, ...init } = options ?? {};
    try {
        const response = await fetch(url, withSteamIdHeader({
            credentials: "include",
            redirect: 'manual',
            ...init
        }))
        const isRedirect = response.type === "opaqueredirect";
        if (!ignoreRedirect && isRedirect) {
            const redirectUrl = response.url;
            if (redirectUrl) {
                window.open(redirectUrl, '_blank'); // Open in a new tab/window
            } else {
                console.error('Redirect URL not found in headers.');
            }
            return { success: false, message: "Redirect", data: null } as Response<T>;
        }
        if (!response.ok) {
            const message = isRedirect ? "Redirect" : await response.text();
            const errorResponse: Response<T> = { success: false, message, data: null, status: response.status };
            if (!silent) {
                console.error(errorResponse);
                notifyError("Could not load data", message.slice(0, 300) || undefined);
            }
            return errorResponse;
        }
        return { success: true, message: "", data: await getResponseContentAsync(response) } as Response<T>;
    }
    catch (error) {
        if (!silent) {
            console.error(error);
            notifyError("Could not reach the server", error instanceof Error ? error.message : String(error));
        }
        return { success: false, message: error, data: null } as Response<T>;
    }
}

async function sendJsonAsync<T>(method: 'POST' | 'PUT' | 'DELETE', url: string, body: unknown, options?: RequestOptions): Promise<Response<T>> {
    const { silent, ...init } = options ?? {};
    try {
        const response = await fetch(url, withSteamIdHeader({
            method,
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(body),
            credentials: "include",
            ...init
        }));
        if (response.ok)
            return { success: true, message: "", data: await getResponseContentAsync(response) };

        const message = await response.text();
        if (!silent)
            notifyError(method === 'DELETE' ? "Could not delete" : "Could not save changes", message.slice(0, 300) || undefined);

        return { success: false, message, data: null, status: response.status };
    } catch (error) {
        const message = "Could not reach the server. Please try again.";
        if (!silent)
            notifyError(message, error instanceof Error ? error.message : String(error));

        return { success: false, message, data: null };
    }
}

export const postAsync = <T>(url: string, body: unknown, options?: RequestOptions) =>
    sendJsonAsync<T>('POST', url, body, options);

export const putAsync = <T>(url: string, body: unknown, options?: RequestOptions) =>
    sendJsonAsync<T>('PUT', url, body, options);

export const deleteAsync = <T>(url: string, body: unknown, options?: RequestOptions) =>
    sendJsonAsync<T>('DELETE', url, body, options);
