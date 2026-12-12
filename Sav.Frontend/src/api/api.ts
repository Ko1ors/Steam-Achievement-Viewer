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
import { notifyError } from "@/helpers/notifications";

// VITE_SERVICE_API_URL only applies to the Vite dev server. Packaged builds are always served by
// the API host itself, so baking a dev URL into a production bundle would point at localhost.
export const baseUrl = (import.meta.env.DEV && import.meta.env.VITE_SERVICE_API_URL) || window.location.origin;
export const apiUrl = baseUrl + "/api";

export const STEAM_ID_STORAGE_KEY = 'steamId';

export const getStoredSteamId = function() : string | null {
    try {
        return localStorage.getItem(STEAM_ID_STORAGE_KEY);
    } catch {
        return null;
    }
}

export const setStoredSteamId = function(steamId: string | null) : void {
    try {
        if (steamId) localStorage.setItem(STEAM_ID_STORAGE_KEY, steamId);
        else localStorage.removeItem(STEAM_ID_STORAGE_KEY);
    } catch {
        // Storage may be unavailable in restricted contexts; the request still works without a header.
    }
}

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

/**
 * Last-resort cover source for apps whose legacy ".../steam/apps/{appId}/header.jpg" URL no longer
 * exists. The endpoint resolves the hashed store asset URL and redirects to it.
 */
export const gameCoverUrl = function(appId?: string) : string | undefined {
    return appId ? apiUrl + "/games/GetGameCover" + toQueryString({ appid: appId }) : undefined;
}

export const getRarestAchievementsAsync = async function(steamId?: string, page: number = 1, count: number = 100, silent: boolean = false) : Promise<Response<AchievementComposite[]>> {
    const response = await getAsync<AchievementComposite[]>(apiUrl + "/achievements/GetRarestAchievements" + toQueryString({ steamId, page, count }), { silent });
    return response;
}

export const getLatestAchievementsAsync = async function(steamId?: string, page: number = 1, count: number = 100, silent: boolean = false) : Promise<Response<AchievementComposite[]>> {
    const response = await getAsync<AchievementComposite[]>(apiUrl + "/achievements/GetLatestAchievements" + toQueryString({ steamId, page, count }), { silent });
    return response;
}
export const getAchievementsAsync = async function(params: AchievementsQueryParams = {}) : Promise<Response<AchievementsPage>> {
    const { steamId, appId, locked = true, search, sort, page = 1, count = 50, silent = false } = params;
    const response = await getAsync<AchievementsPage>(
        apiUrl + "/achievements/GetAchievements" + toQueryString({ steamId, appId, locked, search, sort, page, count }),
        { silent });
    return response;
}

export const getAchievementGamesAsync = async function(steamId?: string, silent: boolean = false) : Promise<Response<AchievementGameOption[]>> {
    const response = await getAsync<AchievementGameOption[]>(apiUrl + "/achievements/GetAchievementGames" + toQueryString({ steamId }), { silent });
    return response;
}

// Steam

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
    const steamId = getStoredSteamId();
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

export const postAsync = async function <T>(url: string, body: any, options?: RequestOptions) {
    const { silent, ...init } = options ?? {};
    const response = await fetch(url, withSteamIdHeader({
        method: "POST",
        headers: {
            "Content-Type": "application/json"
        },
        body: JSON.stringify(body),
        credentials: "include",
        ...init
    }));
    if (!response.ok) {
        const message = await response.text();
        const errorResponse: Response<T> = { success: false, message, data: null, status: response.status };
        if (!silent) {
            console.error(errorResponse);
            notifyError("Could not save changes", message.slice(0, 300) || undefined);
        }
        return errorResponse;
    }
    return { success: true, message: "", data: await getResponseContentAsync(response) };
}

export const putAsync = async function <T>(url: string, body: any, options?: RequestOptions) {
    const { silent, ...init } = options ?? {};
    const response = await fetch(url, withSteamIdHeader({
        method: "PUT",
        headers: {
            "Content-Type": "application/json"
        },
        body: JSON.stringify(body),
        credentials: "include",
        ...init
    }));
    if (!response.ok) {
        const message = await response.text();
        const errorResponse: Response<T> = { success: false, message, data: null, status: response.status };
        if (!silent) {
            console.error(errorResponse);
            notifyError("Could not save changes", message.slice(0, 300) || undefined);
        }
        return errorResponse;
    }
    return { success: true, message: "", data: await getResponseContentAsync(response) };
}

export const deleteAsync = async function <T>(url: string, body: any, options?: RequestOptions) {
    const { silent, ...init } = options ?? {};
    const response = await fetch(url, withSteamIdHeader({
        method: "DELETE",
        headers: {
            "Content-Type": "application/json"
        },
        body: JSON.stringify(body),
        credentials: "include",
        ...init
    }));
    if (!response.ok) {
        const message = await response.text();
        const errorResponse: Response<T> = { success: false, message, data: null, status: response.status };
        if (!silent) {
            console.error(errorResponse);
            notifyError("Could not delete", message.slice(0, 300) || undefined);
        }
        return errorResponse;
    }
    return { success: true, message: "", data: await getResponseContentAsync(response) };
}
