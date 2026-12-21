import { expect, test, type Page } from "@playwright/test";
import { fakeStaffApi } from "./fake-staff-api";

const PAGES = [
  "/", "/v/", "/staff/", "/staff/login/", "/staff/certificates/", "/staff/certificates/new/", "/staff/certificate/", "/staff/approvals/",
];

/** Keeps every matching request waiting until the returned function is called. */
async function holdBack(page: Page, files: RegExp) {
  let release = () => {};
  const released = new Promise<void>((resolve) => (release = resolve));
  await page.route(files, async (route) => {
    await released;
    await route.continue();
  });
  return release;
}

/** The addresses of all pages that the browser opens. */
function openedPages(page: Page) {
  const opened: string[] = [];
  page.on("request", (request) => {
    if (request.isNavigationRequest()) {
      opened.push(`${request.method()} ${request.url()}`);
    }
  });
  return opened;
}

test("a sign-in before the scripts are ready does not send the password", async ({ page, baseURL }) => {
  const api = await fakeStaffApi(page, ["Issuer"], {
    "POST /auth/login": { json: { requiresTwoFactor: true, challengeToken: "step-1", requiresTwoFactorSetup: false } },
  });
  const release = await holdBack(page, /\/_next\/static\/.*\.js/);
  const opened = openedPages(page);
  await page.goto("/staff/login/", { waitUntil: "commit" });

  await page.getByLabel("Email").fill("demo@example.com");
  await page.getByLabel("Password").fill("not a real password");
  await page.getByRole("button", { name: "Sign in" }).click({ force: true });
  await page.getByLabel("Password").press("Enter");
  release();

  // What was typed is still there, and the button works now.
  await page.getByRole("button", { name: "Sign in" }).click();
  await expect(page.getByLabel("Code")).toBeVisible();
  expect(api.calls.at(-1)?.body).toEqual({ email: "demo@example.com", password: "not a real password" });
  expect(opened).toEqual([`GET ${baseURL}/staff/login/`]);
});

test("a check before the scripts are ready does not put the number in the address", async ({ page, baseURL }) => {
  await page.route("**/api/v1/**", (route) => route.fulfill({ status: 404, json: {} }));
  const release = await holdBack(page, /\/_next\/static\/.*\.js/);
  const opened = openedPages(page);
  await page.goto("/", { waitUntil: "commit" });

  const number = page.getByLabel("Certificate number");
  await number.fill("DEB-2026-0000001");
  await page.getByRole("button", { name: "Verify", exact: true }).click({ force: true });
  await number.press("Enter");
  release();

  await expect(page.getByRole("button", { name: "Verify", exact: true })).toBeEnabled();
  await expect(number).toHaveValue("DEB-2026-0000001");
  expect(opened).toEqual([`GET ${baseURL}/`]);
});

test("no built page has a form that works without its script", async ({ request, page }) => {
  let forms = 0;
  for (const address of PAGES) {
    const html = await (await request.get(address)).text();
    const found = await page.evaluate((text) => {
      const document = new DOMParser().parseFromString(text, "text/html");
      return [...document.forms].map((form) => ({
        method: form.method,
        canSubmit: form.querySelector("button:not([type=button]):not(:disabled), input[type=submit]:not(:disabled)") !== null,
      }));
    }, html);
    forms += found.length;
    for (const form of found) {
      expect(form, address).toEqual({ method: "post", canSubmit: false });
    }
  }
  expect(forms).toBeGreaterThan(0);
});

test("a link opens its page when it is clicked before the page data is there", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"]);
  const release = await holdBack(page, /__PAGE__/);
  const missing: string[] = [];
  page.on("response", (response) => response.status() === 404 && missing.push(response.url()));
  await page.goto("/staff/");

  const asked = page.waitForRequest(/certificates\/new\/.*__PAGE__/);
  const link = page.getByRole("link", { name: "+ New certificate draft" });
  await link.hover();
  await asked;
  await link.click();
  release();

  await expect(page.getByRole("heading", { name: "New certificate draft" })).toBeVisible();
  expect(missing).toEqual([]);
});
