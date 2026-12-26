import assert from 'node:assert/strict';
import test from 'node:test';
import { chromium } from 'playwright-core';
import { createServer } from 'vite';

test('game shelf wraps titles, measures rows and keeps covers paired after filtering', async t => {
    let browser;
    try {
        browser = await chromium.launch({ channel: process.platform === 'win32' ? 'msedge' : 'chrome' });
    } catch (error) {
        if (!/not found|doesn't exist/i.test(error.message)) throw error;
        return t.skip('Requires Edge on Windows or Chrome on other platforms');
    }
    t.after(() => browser.close());
    const server = await createServer({ server: { host: '127.0.0.1', port: 0 }, envFile: false });
    t.after(() => server.close());
    await server.listen();
    const origin = new URL(server.resolvedUrls.local[0]).origin;
    const page = await browser.newPage();
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    const games = Array.from({ length: 300 }, (_, i) => ({
        appID: String(1000 + i),
        name: i === 0 ? '100 RUB: Operation Global Denomination ' + 'X'.repeat(60) : 'Game ' + i,
        logo: '/wide.jpg', gameIcon: '/icon.svg', earnedCount: 0, totalCount: 10,
    }));
    await page.route('**/*', route => {
        const url = new URL(route.request().url());
        if (url.pathname.endsWith('/1001/library_600x900.jpg')) return route.abort();
        if (url.origin !== origin || url.pathname === '/icon.svg') {
            return route.fulfill({ contentType: 'image/svg+xml', body: '<svg xmlns="http://www.w3.org/2000/svg" width="32" height="48"/>' });
        }
        if (!url.pathname.startsWith('/api/')) return route.continue();
        const responses = {
            currentUser: { appMode: 'Desktop', steamId: '76561198000000001' },
            GetAchievementGames: games,
            GetAchievements: { items: [], totalCount: 0 },
        };
        return route.fulfill({ json: responses[url.pathname.split('/').pop()] ?? {} });
    });
    await page.goto(origin + '/ClosestAchievements?appId=1000&appId=1001');
    await page.waitForURL(origin + '/AllClosestAchievements');
    await page.locator('.game').first().click();
    await page.waitForSelector('.game.selected img');
    await page.evaluate(() => document.fonts.ready);
    await page.waitForSelector('.game img[src="/icon.svg"]');
    assert.match(await page.locator('.game.selected img').getAttribute('src'), /\/1000\/library_600x900.jpg$/);
    async function checkRows() {
        await page.waitForFunction(() => {
            const rows = document.querySelectorAll('.game');
            return rows.length > 1 && rows[0].getBoundingClientRect().bottom <= rows[1].getBoundingClientRect().top + 1;
        }, null, { timeout: 3000 });
        const title = page.locator('.game.selected .title');
        assert.equal(await title.evaluate(el => el.scrollWidth <= el.clientWidth && el.scrollHeight <= el.clientHeight), true);
        const marker = await page.locator('.game.selected').evaluate(el => {
            const style = getComputedStyle(el, '::before');
            return [style.width, style.height, parseFloat(style.top) - el.offsetHeight / 2];
        });
        assert.deepEqual(marker.slice(0, 2), ['3px', '28px']);
        assert.ok(Math.abs(marker[2]) < 1);
    }
    await checkRows();
    await page.locator('.shelf').evaluate(el => el.scrollTop = el.scrollHeight);
    await page.locator('.row[data-index="299"] .game').waitFor({ timeout: 5000 });
    await page.getByLabel('Search games').fill('Operation');
    await page.locator('.game.selected').waitFor();
    assert.equal(await page.locator('.game').count(), 1);
    await page.setViewportSize({ width: 360, height: 800 });
    await page.getByRole('button', { name: 'Change game' }).click();
    await checkRows();
    await page.keyboard.press('Escape');
    assert.equal(await page.locator('h1').evaluate(el => el.scrollWidth <= el.clientWidth), true);
    await page.getByRole('link', { name: 'Rarest' }).click();
    await page.waitForURL(origin + '/RarestAchievements?appId=1000');
    await page.getByRole('button', { name: 'Change game' }).click();
    await page.getByRole('link', { name: 'All games' }).click();
    await page.waitForURL(origin + '/RarestAchievements');
    assert.deepEqual(errors, []);
});
