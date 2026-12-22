import { expect, test, type Page } from "@playwright/test";
import { fakeStaffApi, problem } from "./fake-staff-api";

/** US-25: a Super Admin sees the signing keys and makes the key of this server the active one. */

const key = (kid: string, status: "Active" | "Retired" | "Compromised", more: Partial<{ retiredAt: string; certificatesSigned: number; isTrusted: boolean }> = {}) => ({
  kid, algorithm: "ES256", status, createdAt: "2026-01-01T00:00:00+00:00", retiredAt: null as string | null, certificatesSigned: 0, isTrusted: true, ...more,
});
/** The one line a screen reader reads out after a rotation. It is on the page from the start, so a change is heard. */
const news = (page: Page) => page.getByRole("main").getByRole("status").and(page.locator(".sr-only"));
const keyReads = (calls: { method: string; path: string }[]) => calls.filter((c) => c.method === "GET" && c.path === "/signing-keys");

const before = {
  keys: [key("deb-2026-01", "Active", { certificatesSigned: 21400 })],
  serverKey: { kid: "deb-2027-01", fingerprint: "3f1c0a9e".repeat(8), status: null as string | null },
};
const after = {
  keys: [key("deb-2027-01", "Active"), key("deb-2026-01", "Retired", { retiredAt: "2026-12-22T03:00:00+00:00", certificatesSigned: 21400 })],
  serverKey: { ...before.serverKey, status: "Active" },
};

test("a Super Admin rotates in the key this server holds", async ({ page }) => {
  let rotated = false;
  const api = await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /signing-keys": () => ({ json: rotated ? after : before }),
    "POST /signing-keys/rotate": () => {
      rotated = true;
      return { json: after };
    },
  });
  await page.goto("/staff/signing-keys/");

  await expect(page.getByRole("heading", { level: 1, name: "Signing keys" })).toBeVisible();
  const table = page.getByRole("table");
  await expect(table.getByRole("row", { name: /deb-2026-01/ })).toContainText("Active");
  await expect(table.getByRole("row", { name: /deb-2026-01/ })).toContainText("21,400");
  await expect(page.getByRole("main")).toContainText("This server holds key deb-2027-01, which is not the active key. Approvals fail until you rotate.");
  await expect(page.getByRole("main")).toContainText("The private key is never stored here and cannot be shown or downloaded.");

  await expect(news(page)).toHaveText("");

  await page.getByRole("button", { name: "Rotate key…" }).click();
  const box = page.getByLabel("Type the key ID of the new key");
  await expect(box).toBeFocused();
  expect(await box.getAttribute("placeholder"), "the key ID is typed, not copied from a hint").toBeNull();
  await box.fill("deb-2027-01");
  await page.getByRole("button", { name: "Make deb-2027-01 the active key" }).click();

  await expect(news(page)).toHaveText(/^deb-2027-01 is now the active key/);
  await expect(page.getByRole("main")).toContainText("deb-2027-01 is now the active key. New certificates are signed with it; the certificates of deb-2026-01 stay valid.");
  await expect(page.getByRole("region", { name: "Signing keys" }), "focus stays on the page when the form goes").toBeFocused();
  expect(keyReads(api.calls), "the answer of the rotation is the new list").toHaveLength(1);
  await expect(table.getByRole("row", { name: /deb-2026-01/ })).toContainText("Retired");
  await expect(table.getByRole("row", { name: /deb-2027-01/ })).toContainText("Active");
  const posts = api.calls.filter((c) => c.method === "POST" && c.path === "/signing-keys/rotate");
  expect(posts.map((c) => c.body)).toEqual([{ kid: "deb-2027-01" }]);
});

test("a refused rotation says why and changes nothing", async ({ page }) => {
  await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /signing-keys": { json: { ...before, keys: [key("deb-2026-01", "Active", { isTrusted: false })] } },
    "POST /signing-keys/rotate": problem(409, "old-key-not-trusted",
      "This server does not trust key deb-2026-01, so every certificate it signed would show Tampered. Add its fingerprint to Signing:TrustedFingerprints and start the API again."),
  });
  await page.goto("/staff/signing-keys/");

  await expect(page.getByRole("table").getByRole("row", { name: /deb-2026-01/ })).toContainText("Not trusted here");
  await page.getByRole("button", { name: "Rotate key…" }).click();
  await page.getByLabel("Type the key ID of the new key").fill("deb-2027-01");
  await page.getByRole("button", { name: "Make deb-2027-01 the active key" }).click();

  await expect(page.getByRole("main").getByRole("alert")).toContainText("Add its fingerprint to Signing:TrustedFingerprints");
  await expect(page.getByLabel("Type the key ID of the new key"), "focus comes back to the field after a refusal").toBeFocused();
});

test("the menu shows the signing keys to a Super Admin only", async ({ page }) => {
  await fakeStaffApi(page, ["Approver"]);
  await page.goto("/staff/");
  await expect(page.getByRole("navigation").getByRole("link", { name: "Approval queue" })).toBeVisible();
  await expect(page.getByRole("navigation").getByRole("link", { name: "Signing keys" })).toHaveCount(0);
});
