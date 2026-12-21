import { defineConfig } from "@playwright/test";

const PORT = 4173;

/** Checks the built pages ("npm run build" first) in the Chrome of this computer. The API's answers are made up. */
export default defineConfig({
  testDir: "tests",
  fullyParallel: true,
  use: { baseURL: `http://localhost:${PORT}`, channel: "chrome" },
  webServer: { command: `node tests/serve.mjs ${PORT}`, url: `http://localhost:${PORT}` },
});
