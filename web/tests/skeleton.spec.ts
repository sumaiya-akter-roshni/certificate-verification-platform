import { expect, test, type Page } from "@playwright/test";
import { certificate, fakeStaffApi, ID, ME, OTHER } from "./fake-staff-api";

/**
 * A page that waits for the API shows the shape of what is coming: pale bars where the data will stand. The free host
 * sleeps when nobody uses it, so this wait can take a minute (docs/adr/0020-api-on-render.md).
 */

const UPLOAD = "44444444-4444-4444-4444-444444444444";
const list = <T,>(items: T[]) => ({ json: { items, page: 1, pageSize: 20, totalCount: items.length } });
const upload = {
  id: UPLOAD, fileName: "results.csv", status: "Previewed", totalRows: 2, validRows: 1, invalidRows: 1, importedRows: 0, skippedRows: 0,
  uploadedAt: "2026-12-21T23:30:00+00:00", completedAt: null, uploadedById: ME, uploadedBy: "Demo Person",
};
const person = { id: OTHER, fullName: "Example Person", email: "person@example.com", roles: ["Issuer"], state: "Active", lastLoginAt: null };

/** Everything the staff pages ask for. */
const DATA = {
  "GET /dashboard/summary": {
    json: {
      certificates: { draft: 3, pendingApproval: 2, issued: 1234, revoked: 1 }, verifications: { authentic: 40, revoked: 2, tampered: 1, invalid: 7 },
      recentVerifications: [{ verifiedAt: "2026-12-22T01:00:00Z", result: "Authentic", method: "Qr", certificateNo: "DEB-2026-0000001" }],
      ledger: { status: "Healthy", checkedAt: "2026-12-21T20:00:00Z" },
    },
  },
  "GET /ledger/health": { json: { status: "Healthy", checkedAt: "2026-12-21T20:00:00Z", entriesChecked: 12 } },
  "GET /exams": { json: [{ id: "e1", year: 2026, displayName: "SSC 2026" }] },
  "GET /institutions": list([{ id: "i1", eiin: "100001", name: "Sample School", district: "Dhaka", isActive: true }]),
  "GET /certificates": list([{ ...certificate, submittedAt: "2026-12-21T23:40:00Z" }]),
  [`GET /certificates/${ID}`]: { json: { ...certificate, createdById: OTHER }, headers: { ETag: '"1"' } },
  [`GET /certificates/${ID}/history`]: { json: [{ occurredAt: "2026-12-20T20:30:00Z", userName: "Demo Issuer", action: "Create", details: null }] },
  "GET /audit-logs": list([{ id: 1, occurredAt: "2026-12-20T20:30:00Z", userName: "Demo Issuer", userEmail: "issuer@example.com", action: "Create", entityType: "Certificate", entityId: ID, details: null, ipAddress: "203.0.113.9" }]),
  "GET /bulk-uploads": list([upload]),
  [`GET /bulk-uploads/${UPLOAD}`]: { json: upload },
  [`GET /bulk-uploads/${UPLOAD}/errors`]: list([{ rowNumber: 3, column: "GPA", message: "The GPA is from 0.00 to 5.00." }]),
  "GET /bulk-uploads/batches": list([{ id: UPLOAD, fileName: "class 10.csv", uploadedBy: "Demo Issuer", uploadedAt: "2026-12-21T23:30:00Z", pendingRows: 3, ownRows: 0, approval: null }]),
  "GET /users": list([person]),
  "GET /signing-keys": {
    json: {
      keys: [{ kid: "deb-2026-01", algorithm: "ES256", status: "Active", createdAt: "2026-01-01T00:00:00Z", retiredAt: null, certificatesSigned: 12, isTrusted: true }],
      serverKey: { kid: "deb-2026-01", fingerprint: "3f1c0a9e".repeat(8), status: "Active" },
    },
  },
};

/** Every page behind the sign-in, with a text that is there only when the API has answered. */
const STAFF_PAGES = [
  ["/staff/", "1,234"],
  ["/staff/certificates/", "Example <b>Student</b>"],
  ["/staff/certificates/new/", "Father's name *"],
  [`/staff/certificate/?id=${ID}`, "9876543210"],
  ["/staff/approvals/", "3 certificates waiting"],
  ["/staff/audit-log/", "203.0.113.9"],
  ["/staff/bulk-uploads/", "results.csv"],
  [`/staff/bulk-uploads/?id=${UPLOAD}`, "The GPA is from 0.00 to 5.00."],
  ["/staff/accounts/", "person@example.com"],
  ["/staff/master-data/", "Sample School"],
  ["/staff/signing-keys/", "ES256"],
] as const;

const authentic = {
  result: "Authentic", checkedAt: "2026-12-22T04:30:00+00:00", keyId: "deb-2026-01",
  certificate: { certificateNo: "DEB-2026-0000001", studentName: "Ayesha Rahman", exam: "SSC", year: 2024, group: "Science", institute: "Sample Govt. High School", eiin: "100001", gpa: 5, issuedAt: "2026-12-22" },
};
const roots = { items: [{ day: "2026-12-21", rootHash: "ab".repeat(32), firstSequence: 9, lastSequence: 11, entryCount: 3 }], page: 1, pageSize: 20, totalCount: 1 };

const skeleton = (page: Page) => page.getByRole("main").locator(".skeleton");
const wakingUp = (page: Page) => page.getByText(/The server is waking up/).filter({ visible: true });

/** Nothing is wider than the screen. Only a table may be: the real one scrolls sideways too. */
async function expectToFit(page: Page, when?: string) {
  const tooWide = await page.evaluate(() => {
    const { clientWidth, scrollWidth } = document.documentElement;
    const bars = [...document.querySelectorAll(".bone, .bone-line")].filter((bar) => !bar.closest("table"));
    return [scrollWidth, ...bars.map((bar) => bar.getBoundingClientRect().right)].filter((right) => right > clientWidth);
  });
  expect(tooWide, when).toEqual([]);
}

/** Something waits for `opened` until `open` is called. */
function gate() {
  let open = () => {};
  const opened = new Promise<void>((resolve) => (open = resolve));
  return { open: () => open(), opened };
}

/** Keeps the scripts of the site waiting, as on a slow connection: all of them, or those that `isHeld` picks. */
async function holdScripts(page: Page, isHeld = (_path: string) => true) {
  const scripts = gate();
  await page.route(/\/_next\/static\/.*\.js/, async (route) => {
    if (isHeld(new URL(route.request().url()).pathname)) {
      await scripts.opened;
    }
    await route.continue();
  });
  return scripts;
}

/** The staff API of a sleeping server: first it says who is signed in, then it gives the data of the page. */
async function slowStaffApi(page: Page) {
  const profile = gate();
  const data = gate();
  const held = Object.fromEntries(
    Object.entries(DATA).map(([name, answer]) => [name, async () => {
      await data.opened;
      return answer;
    }]),
  );
  await fakeStaffApi(page, ["SuperAdmin"], {
    ...held,
    "GET /me": async () => {
      await profile.opened;
      return { json: { id: ME, fullName: "Demo Person", email: "demo@example.com", roles: ["SuperAdmin"] } };
    },
  });
  return { profile, data };
}

/** The public API gives `json` as soon as the gate opens. */
async function slowAnswer(page: Page, json: object) {
  const answer = gate();
  await page.route("**/api/**", async (route) => {
    await answer.opened;
    await route.fulfill({ json });
  });
  return answer;
}

for (const [path, text] of STAFF_PAGES) {
  test(`${path.replace(/=.*/, "=…")} shows its shape until its data is there`, async ({ page }) => {
    const scripts = await holdScripts(page);
    const { profile, data } = await slowStaffApi(page);
    await page.goto(path, { waitUntil: "commit" });

    // The stored page has it already, before a script runs.
    await expect(skeleton(page).first()).toBeVisible();
    await expect(page.getByRole("main").getByRole("status")).toHaveText("Loading…");

    // The scripts run, and it is not known yet who is signed in.
    const asked = page.waitForRequest("**/api/v1/me");
    scripts.open();
    await asked;
    await expect(skeleton(page).first()).toBeVisible();
    await expect(page.getByRole("navigation", { name: "Main menu" })).toHaveCount(0);

    // The person is known, and the page waits for its own data.
    profile.open();
    await expect(page.getByRole("navigation", { name: "Main menu" })).toBeVisible();
    await expect(skeleton(page).first()).toBeVisible();
    await expect(page.getByText(text, { exact: true })).toHaveCount(0);

    data.open();
    await expect(page.getByText(text, { exact: true }).first()).toBeVisible();
    await expect(page.locator(".skeleton")).toHaveCount(0);
    await expect(page.getByText("Loading…")).toHaveCount(0);
  });
}

test("the shape of every staff page fits a phone", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  for (const [path] of STAFF_PAGES) {
    const { profile } = await slowStaffApi(page);
    await page.goto(path);
    await expect(skeleton(page).first()).toBeVisible();
    await expectToFit(page, `${path} before the person is known`);
    profile.open();
    await expect(page.getByRole("navigation", { name: "Main menu" })).toBeVisible();
    await expect(skeleton(page).first()).toBeVisible();
    await expectToFit(page, `${path} before its data`);
    await page.context().unrouteAll({ behavior: "ignoreErrors" });
  }
});

test("a staff page says once that the server is waking up", async ({ page }) => {
  await page.clock.install();
  const { profile, data } = await slowStaffApi(page);
  const asked = page.waitForRequest("**/api/v1/me");
  await page.goto("/staff/");
  await asked;
  await expect(wakingUp(page)).toHaveCount(0);
  await page.clock.runFor(5_000);
  await expect(wakingUp(page)).toHaveCount(1);

  // The dashboard loads three things at once. One line is enough.
  profile.open();
  await expect(page.getByRole("heading", { name: "Newest certificates" })).toBeVisible();
  await expect(wakingUp(page)).toHaveCount(0);
  await page.clock.runFor(5_000);
  await expect(wakingUp(page)).toHaveCount(1);
  data.open();
  await expect(page.getByText("1,234")).toBeVisible();
  await expect(wakingUp(page)).toHaveCount(0);
});

test("a part of a page that waits alone says it too", async ({ page }) => {
  await page.clock.install();
  const { profile, data } = await slowStaffApi(page);
  profile.open();
  data.open();
  await page.goto("/staff/master-data/");
  await expect(page.getByText("Sample School")).toBeVisible();

  // The server fell asleep before this search. The exams above are there already.
  const answer = gate();
  await page.route("**/api/v1/institutions*", async (route) => {
    await answer.opened;
    await route.fulfill(DATA["GET /institutions"]);
  });
  await page.getByRole("searchbox", { name: "Find an institute" }).fill("Sample");
  await page.getByRole("button", { name: "Search" }).click();
  await expect(skeleton(page)).toBeVisible();
  await page.clock.runFor(5_000);
  await expect(wakingUp(page)).toHaveCount(1);
  answer.open();
  await expect(page.getByText("Sample School")).toBeVisible();
  await expect(wakingUp(page)).toHaveCount(0);
});

test("one upload shows its own shape, and not that of the list, before the person is known", async ({ page }) => {
  await slowStaffApi(page);
  await page.goto(`/staff/bulk-uploads/?id=${UPLOAD}`);
  await expect(skeleton(page).getByText("Problem", { exact: true })).toBeVisible();
  await expect(skeleton(page).getByText("Uploaded files")).toHaveCount(0);
});

test("a page opened from the menu shows its own shape while its script is on the way", async ({ page }) => {
  await page.clock.install();
  const { profile, data } = await slowStaffApi(page);
  profile.open();
  data.open();
  const dashboard = await (await page.request.get("/staff/")).text();
  const scripts = await holdScripts(page, (path) => !dashboard.includes(path));
  await page.goto("/staff/");
  await expect(page.getByText("1,234")).toBeVisible();

  await page.getByRole("navigation", { name: "Main menu" }).getByRole("link", { name: "Certificates", exact: true }).click();
  await expect(page).toHaveURL(/\/staff\/certificates\/$/);
  await expect(skeleton(page).first()).toBeVisible();
  await expect(page.getByText("1,234")).toHaveCount(0); // not the page before it
  await expect(page.getByRole("heading", { level: 1 })).toHaveCount(0);
  await page.clock.runFor(5_000);
  await expect(wakingUp(page)).toHaveCount(0); // the server is awake: only a file is slow
  scripts.open();
  await expect(page.getByRole("heading", { level: 1, name: "Certificates" })).toBeVisible();
  await expect(page.locator(".skeleton")).toHaveCount(0);
});

test("the page of an invitation shows its shape before its script runs", async ({ page }) => {
  const scripts = await holdScripts(page);
  await page.goto("/staff/invite/#abc", { waitUntil: "commit" });
  await expect(page.getByRole("heading", { name: "Set your password" })).toBeVisible();
  await expect(skeleton(page)).toBeVisible();
  scripts.open();
  await expect(page.getByLabel("New password")).toBeVisible();
  await expect(page.locator(".skeleton")).toHaveCount(0);
});

test("a QR link shows the shape of the result while it is checked", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  const scripts = await holdScripts(page);
  const answer = await slowAnswer(page, authentic);
  await page.goto("/v/AbC", { waitUntil: "commit" });
  await expect(skeleton(page).first()).toBeVisible();
  await expect(page.getByText("Checking the certificate…")).toBeVisible();
  await expectToFit(page);

  scripts.open();
  answer.open();
  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  await expect(page.locator(".skeleton")).toHaveCount(0);
});

test("a check by number shows the shape of the result, and no result of its own", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  const answer = await slowAnswer(page, authentic);
  await page.goto("/");
  await expect(page.locator(".skeleton")).toHaveCount(0); // nothing to wait for yet
  await page.getByLabel("Certificate number").fill("DEB-2026-0000001");
  await page.getByLabel("Registration number").fill("2024000101");
  await page.getByRole("button", { name: "Verify", exact: true }).click();

  await expect(skeleton(page).first()).toBeVisible();
  await expect(page.getByText("Checking the certificate…")).toBeVisible();
  await expect(page.getByRole("article")).toHaveCount(0);
  await expectToFit(page);
  answer.open();
  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  await expect(page.locator(".skeleton")).toHaveCount(0);
});

test("the ledger roots are announced by their heading and a shape before the script runs", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  const scripts = await holdScripts(page);
  const answer = await slowAnswer(page, roots);
  await page.goto("/ledger/", { waitUntil: "commit" });
  await expect(page.getByRole("heading", { level: 1, name: "Daily ledger roots" })).toBeVisible();
  await expect(page.getByRole("link", { name: "Public keys (JSON)" })).toBeVisible();
  await expect(skeleton(page).first()).toBeVisible();
  await expectToFit(page);

  const asked = page.waitForRequest("**/api/**");
  scripts.open();
  await asked;
  await expect(skeleton(page).first()).toBeVisible();
  await expect(page.getByRole("row")).toHaveCount(0); // the bars are no rows for a screen reader
  answer.open();
  await expect(page.getByRole("row")).toHaveCount(2);
  await expect(page.locator(".skeleton")).toHaveCount(0);
});

test("the light on the shapes stands still when the system asks for less motion", async ({ page }) => {
  await slowAnswer(page, authentic);
  const light = () => skeleton(page).last().evaluate((element) => getComputedStyle(element, "::after").animationName);
  await page.emulateMedia({ reducedMotion: "no-preference" });
  await page.goto("/v/AbC");
  expect(await light()).toBe("light");
  await page.emulateMedia({ reducedMotion: "reduce" });
  expect(await light()).toBe("none");
});
