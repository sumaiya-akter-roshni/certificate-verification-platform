import { defineConfig } from "@playwright/test";

const PORT = 4173;

/**
 * Checks the built pages ("npm run build" first) in the Chrome of this computer. The API's answers are made up.
 * With ALL_BROWSERS=1 in Playwright's own Chromium, Firefox and WebKit (the engine of Safari): "npx playwright install" first.
 */
export default defineConfig({
  testDir: "tests",
  fullyParallel: true,
  // The site's service worker would answer before page.route() sees a request. Its own test lets it run.
  use: { baseURL: `http://localhost:${PORT}`, serviceWorkers: "block" },
  projects: process.env.ALL_BROWSERS
    ? (["chromium", "firefox", "webkit"] as const).map((browserName) => ({ name: browserName, use: { browserName } }))
    : [{ name: "chrome", use: { channel: "chrome" } }],
  webServer: { command: `node tests/serve.mjs ${PORT}`, url: `http://localhost:${PORT}` },
});
