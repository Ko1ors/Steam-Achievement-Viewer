import assert from 'node:assert/strict';
import { after, beforeEach, test } from 'node:test';
import { createPinia, setActivePinia } from 'pinia';
import { createServer } from 'vite';

// Load the same TypeScript modules and aliases as the app without starting an HTTP listener.
const server = await createServer({
    server: { middlewareMode: true, hmr: false, watch: null },
    optimizeDeps: { noDiscovery: true },
    envFile: false,
});
after(() => server.close());
globalThis.window = { location: { origin: 'http://localhost' } };
const { useCurrentUserStore } = await server.ssrLoadModule('/src/stores/currentUser.ts');
const { syncSteamIdAsync } = await server.ssrLoadModule('/src/helpers/steamSession.ts');
const first = '76561198000000001';
const second = '76561198000000002';
let user;

beforeEach(() => {
    Object.defineProperty(globalThis, 'localStorage', {
        configurable: true,
        value: {
            getItem: () => first,
            setItem: () => { throw new Error('Storage disabled'); },
        },
    });
    setActivePinia(createPinia());
    user = useCurrentUserStore();
    user.appMode = 'Web';
    user.profile = { steamID64: first };
    user.syncProgress = { isRunning: true, lastGameName: 'First game' };
});

test('a rejected profile keeps the previous selection', async t => {
    t.mock.method(globalThis, 'fetch', async () => new Response('Private'));
    const failure = await syncSteamIdAsync(second, undefined, user.selectValidatedProfile);
    assert.deepEqual(failure, { stage: 'profile', result: 'Private' });
    assert.equal(user.steamId, first);
    assert.equal(user.profile.steamID64, first);
});

test('the queue uses the validated ID even when storage still contains the previous ID', async t => {
    const requests = [];
    t.mock.method(globalThis, 'fetch', async (url, options) => {
        requests.push([new URL(url).pathname, new Headers(options.headers).get('X-Steam-Id')]);
        return new Response('Success');
    });
    const failure = await syncSteamIdAsync(second, undefined, user.selectValidatedProfile);
    assert.equal(failure, null);
    assert.deepEqual(requests, [
        ['/api/steam/updateProfile', first],
        ['/api/steam/updateGames', second],
        ['/api/steam/queueAchievementsUpdate', second],
    ]);
    assert.equal(user.steamId, second);
});

test('a game list network failure clears the previous profile and progress', async t => {
    t.mock.method(globalThis, 'fetch', async url => {
        if (url.endsWith('/updateProfile')) return new Response('Success');
        throw new TypeError('Offline');
    });
    const failure = await syncSteamIdAsync(second, undefined, user.selectValidatedProfile);
    assert.deepEqual(failure, { stage: 'games', result: null });
    assert.equal(user.steamId, second);
    assert.equal(user.profile, null);
    assert.equal(user.syncProgress, null);
});

test('a late progress response cannot overwrite a new selection', async t => {
    t.mock.method(globalThis, 'fetch', async () => new Response('{"queueSize":10}'));
    const pending = user.refreshSyncProgressAsync();
    user.selectValidatedProfile(second);
    await pending;
    assert.equal(user.syncProgress, null);
    assert.equal(user.queueSize, null);
});

test('Steam sign-in redirects the current tab and consumes its attempt once', async t => {
    const { redirectToSteam, takeSteamSignInAttempt } = await server.ssrLoadModule('/src/api/api.ts');
    const storage = new Map();
    globalThis.sessionStorage = {
        setItem: (key, value) => storage.set(key, value),
        getItem: key => storage.get(key) ?? null,
        removeItem: key => storage.delete(key),
    };
    t.after(() => { delete globalThis.sessionStorage; delete window.location.assign; });
    const assign = window.location.assign = t.mock.fn();
    redirectToSteam('test-attempt');
    assert.equal(assign.mock.calls[0].arguments[0], 'http://localhost/api/steam/sign-in/test-attempt');
    assert.equal(takeSteamSignInAttempt(), 'test-attempt');
    assert.equal(takeSteamSignInAttempt(), null);
});
