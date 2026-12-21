import { defineConfig } from "@playwright/test";

const PORT = 4173;

/**
 * Checks the built pages ("npm run build" first) in the Chrome of this computer. The API's answers are made up.
 * With ALL_BROWSERS=1 also in Firefox and WebKit, the engine of Safari: "npx playwright install firefox webkit" first.
 */
export default defineConfig({
  testDir: "tests",
  fullyParallel: true,
  use: { baseURL: `http://localhost:${PORT}` },
  projects: [
    { name: "chrome", use: { channel: "chrome" } },
    ...(process.env.ALL_BROWSERS ? (["firefox", "webkit"] as const).map((browserName) => ({ name: browserName, use: { browserName } })) : []),
  ],
  webServer: { command: `node tests/serve.mjs ${PORT}`, url: `http://localhost:${PORT}` },
});
