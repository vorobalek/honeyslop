import { defineConfig } from '@playwright/test';

const PORT = '8094';

export const AUDIT_URL = `http://localhost:${PORT}`;

export default defineConfig({
    testDir: './tests',
    timeout: 3 * 60_000,
    expect: { timeout: 15_000 },
    fullyParallel: false,
    workers: 1,
    forbidOnly: !!process.env.CI,
    reporter: [['list']],
    // Never one that is running already: its database may have been changed.
    webServer: {
        command: '../tests/visual/serve-audit.sh',
        env: { PORT },
        url: AUDIT_URL,
        reuseExistingServer: false,
        timeout: 2 * 60_000,
    },
    use: {
        baseURL: AUDIT_URL,
        trace: 'retain-on-failure',
        viewport: { width: 1280, height: 900 },
    },
});
