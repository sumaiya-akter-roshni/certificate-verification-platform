import { expect, test, type Page } from "@playwright/test";
import { certificate, fakeStaffApi, ME, OTHER, problem } from "./fake-staff-api";

/** US-14 in the approval queue: approve every waiting certificate of an uploaded file with one action, and follow it. */

const UPLOAD = "44444444-4444-4444-4444-444444444444";
const BATCHES = "/bulk-uploads/batches";
const APPROVE = `/bulk-uploads/${UPLOAD}/approve`;
const APPROVAL = `/bulk-uploads/${UPLOAD}/approval`;

const list = <T,>(items: T[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length });
const batch = {
  id: UPLOAD, fileName: "class 10.csv", uploadedBy: "Demo Issuer", uploadedAt: "2026-12-21T23:30:00+00:00", pendingRows: 3, ownRows: 0,
  approval: null as null | ReturnType<typeof run>,
};
const run = (status: "Approving" | "Completed" | "Failed", approvedRows: number, more: { totalRows?: number; skippedRows?: number } = {}) => ({
  id: "55555555-5555-5555-5555-555555555555", bulkUploadId: UPLOAD, status, totalRows: 3, approvedRows, skippedRows: 0,
  startedAt: "2026-12-22T02:00:00+00:00", completedAt: status === "Approving" ? null : "2026-12-22T02:01:00+00:00", approverId: ME,
  approver: "Demo Person", ...more,
});
const pending = list([{ ...certificate, status: "PendingApproval", createdById: OTHER, createdByName: "Demo Issuer", submittedAt: "2026-12-21T23:40:00Z" }]);

/** The POST calls to the uploads; a renewal of the session is a POST too. */
const uploadPosts = (calls: { method: string; path: string }[]) =>
  calls.filter((call) => call.method === "POST" && call.path.startsWith("/bulk-uploads")).map((call) => call.path);
const reads = (calls: { method: string; path: string }[], path: string) => calls.filter((call) => call.method === "GET" && call.path.split("?")[0] === path);
/** The one line that a screen reader reads out when an approval starts or ends. It is on the page from the start, so a change is heard. */
const news = (page: Page) => page.getByRole("main").getByRole("status").and(page.locator(".sr-only"));
const mainAlert = (page: Page) => page.getByRole("main").getByRole("alert");
const card = (page: Page) => page.getByRole("region", { name: "class 10.csv" });

test("an Approver approves every waiting certificate of a file and follows it to its end", async ({ page }) => {
  const looks = [run("Approving", 1), run("Approving", 2), run("Completed", 3)];
  let looked = 0;
  let isDone = false;
  const api = await fakeStaffApi(page, ["Approver"], {
    [`GET ${BATCHES}`]: () => ({ json: list(isDone ? [] : [batch]) }),
    "GET /certificates": { json: pending },
    [`POST ${APPROVE}`]: { status: 202, json: run("Approving", 0) },
    [`GET ${APPROVAL}`]: () => {
      const answer = looks[Math.min(looked++, looks.length - 1)]!;
      isDone = answer.status === "Completed";
      return { json: answer };
    },
  });
  await page.goto("/staff/approvals/");

  await expect(page.getByRole("heading", { name: "Batches" })).toBeVisible();
  await expect(card(page)).toContainText("3 certificates waiting");
  await expect(card(page)).toContainText("Uploaded by Demo Issuer");
  await expect(card(page).getByRole("link", { name: "View rows" })).toHaveAttribute("href", `/staff/certificates/?status=PendingApproval&bulkUploadId=${UPLOAD}`);
  await expect(page.getByRole("heading", { name: "One at a time" })).toBeVisible();
  await expect(page.getByRole("link", { name: "123456" })).toBeVisible();
  await expect(news(page)).toHaveText("");

  await card(page).getByRole("button", { name: "Approve all 3" }).click();
  await expect(card(page)).toContainText("Each certificate is approved, numbered and signed on its own. An issued certificate can only be revoked.");
  expect(uploadPosts(api.calls)).toEqual([]);
  await card(page).getByRole("button", { name: "Approve and sign 3 certificates" }).click();

  await expect(card(page)).toBeFocused();
  await expect(card(page).getByRole("progressbar", { name: "Approval progress" })).toBeVisible();
  await expect(card(page).getByText(/Approving: [0-2] of 3 certificates/)).toBeVisible();
  await expect(news(page)).toHaveText("Approving the 3 certificates of class 10.csv.");
  await expect(news(page)).toHaveText("class 10.csv: 3 certificates approved and signed.", { timeout: 15_000 });
  await expect(page.getByText("class 10.csv: 3 certificates approved and signed.", { exact: true }).last()).toBeVisible();
  await expect(card(page)).toHaveCount(0);
  await expect(page.getByText("No uploaded file is waiting for approval.")).toBeVisible();
  await expect(page.getByRole("region", { name: "Batches" })).toBeFocused();
  expect(uploadPosts(api.calls)).toEqual([APPROVE]);
  // Both lists are loaded again when the approval ends: the certificates of the file are no longer waiting.
  expect(reads(api.calls, BATCHES)).toHaveLength(2);
  expect(reads(api.calls, "/certificates")).toHaveLength(2);
});

test("Cancel leaves the file as it is", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Approver"], { [`GET ${BATCHES}`]: { json: list([batch]) } });
  await page.goto("/staff/approvals/");

  await card(page).getByRole("button", { name: "Approve all 3" }).click();
  await card(page).getByRole("button", { name: "Cancel" }).click();

  await expect(card(page).getByRole("button", { name: "Approve all 3" })).toBeFocused();
  await expect(card(page).getByRole("button", { name: "Approve and sign 3 certificates" })).toHaveCount(0);
  expect(uploadPosts(api.calls)).toEqual([]);
});

test("the certificates that the Approver created are left for another Approver and counted", async ({ page }) => {
  let isDone = false;
  await fakeStaffApi(page, ["Approver"], {
    [`GET ${BATCHES}`]: () => ({ json: list([{ ...batch, ...(isDone ? { pendingRows: 1, ownRows: 1, approval: run("Completed", 2, { totalRows: 2, skippedRows: 1 }) } : { ownRows: 1 }) }]) }),
    [`POST ${APPROVE}`]: { status: 202, json: run("Approving", 0, { totalRows: 2, skippedRows: 1 }) },
    [`GET ${APPROVAL}`]: () => {
      isDone = true;
      return { json: run("Completed", 2, { totalRows: 2, skippedRows: 1 }) };
    },
  });
  await page.goto("/staff/approvals/");
  await expect(card(page)).toContainText("You created 1 of them: another Approver must approve it.");

  await card(page).getByRole("button", { name: "Approve all 2" }).click();
  await card(page).getByRole("button", { name: "Approve and sign 2 certificates" }).click();

  const said = "class 10.csv: 2 certificates approved and signed. 1 that you created is left for another Approver.";
  await expect(news(page)).toHaveText(said, { timeout: 15_000 });
  await expect(page.getByText(said, { exact: true }).last()).toBeVisible();
  await expect(card(page)).toContainText("1 certificate waiting");
  await expect(card(page).getByRole("button", { name: /Approve all/ })).toHaveCount(0);
});

test("a file whose waiting certificates the Approver all created cannot be approved by them", async ({ page }) => {
  await fakeStaffApi(page, ["SuperAdmin"], { [`GET ${BATCHES}`]: { json: list([{ ...batch, pendingRows: 2, ownRows: 2 }]) } });
  await page.goto("/staff/approvals/");

  await expect(card(page)).toContainText("You created every waiting certificate of this file, so another Approver must approve them.");
  await expect(card(page).getByRole("button", { name: /Approve all/ })).toHaveCount(0);
  await expect(card(page).getByRole("link", { name: "View rows" })).toBeVisible();
});

test("a refused start says why and shows the file as it is now", async ({ page }) => {
  let isStarted = false;
  const api = await fakeStaffApi(page, ["Approver"], {
    [`GET ${BATCHES}`]: () => ({ json: list([{ ...batch, approval: isStarted ? run("Approving", 1) : null }]) }),
    [`POST ${APPROVE}`]: () => {
      isStarted = true; // another Approver was quicker
      return problem(409, "invalid-status", "This batch is being approved already.");
    },
    [`GET ${APPROVAL}`]: { json: run("Approving", 1) },
  });
  await page.goto("/staff/approvals/");

  await card(page).getByRole("button", { name: "Approve all 3" }).click();
  await card(page).getByRole("button", { name: "Approve and sign 3 certificates" }).click();

  await expect(mainAlert(page)).toHaveText("This batch is being approved already.");
  await expect(card(page).getByText("Approving: 1 of 3 certificates…")).toBeVisible();
  expect(reads(api.calls, BATCHES)).toHaveLength(2);
});

test("an approval that stopped says how far it came, and it can be started again", async ({ page }) => {
  await fakeStaffApi(page, ["Approver"], { [`GET ${BATCHES}`]: { json: list([{ ...batch, pendingRows: 2, approval: run("Failed", 1) }]) } });
  await page.goto("/staff/approvals/");

  await expect(card(page)).toContainText("The last approval stopped after 1 of 3 certificates. The other 2 still wait: try again.");
  await expect(card(page).getByRole("button", { name: "Approve all 2" })).toBeVisible();
});

test("an approval that runs when the page opens is followed", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Approver"], {
    [`GET ${BATCHES}`]: { json: list([{ ...batch, approval: run("Approving", 1) }]) },
    [`GET ${APPROVAL}`]: { json: run("Approving", 2) },
  });
  await page.goto("/staff/approvals/");

  await expect(card(page).getByText("Approving: 2 of 3 certificates…")).toBeVisible({ timeout: 10_000 });
  await expect(card(page).getByRole("button", { name: /Approve all/ })).toHaveCount(0);
  expect(reads(api.calls, APPROVAL).length).toBeGreaterThan(0);
});

test("progress that cannot be loaded three times is no longer asked for, until the Approver asks again", async ({ page }) => {
  let isBroken = true;
  const api = await fakeStaffApi(page, ["Approver"], {
    [`GET ${BATCHES}`]: { json: list([{ ...batch, approval: run("Approving", 1) }]) },
    [`GET ${APPROVAL}`]: () => (isBroken ? problem(500, "server-error", "Something went wrong.") : { json: run("Approving", 2) }),
  });
  await page.goto("/staff/approvals/");

  await expect(card(page).getByText("The progress could not be loaded: Something went wrong.")).toBeVisible({ timeout: 15_000 });
  const asked = reads(api.calls, APPROVAL).length;
  expect(asked).toBe(3);
  await page.waitForTimeout(2_000);
  expect(reads(api.calls, APPROVAL)).toHaveLength(asked);

  isBroken = false;
  await card(page).getByRole("button", { name: "Check again" }).click();
  await expect(card(page).getByText("Approving: 2 of 3 certificates…")).toBeVisible({ timeout: 10_000 });
});

test("the certificate list shows the rows of one file, and keeps to it in every search", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Approver"], { "GET /certificates": { json: pending } });
  await page.goto(`/staff/certificates/?status=PendingApproval&bulkUploadId=${UPLOAD}`);

  await expect(page.getByText("Only the certificates of one uploaded file.")).toBeVisible();
  await expect(page.getByRole("link", { name: "Show all certificates" })).toHaveAttribute("href", "/staff/certificates/?status=PendingApproval");
  await expect(page.getByRole("link", { name: "Issued", exact: true })).toHaveAttribute("href", `/staff/certificates/?status=Issued&bulkUploadId=${UPLOAD}`);
  expect(reads(api.calls, "/certificates").at(-1)?.path).toContain(`bulkUploadId=${UPLOAD}`);

  await page.getByLabel("Number, name, roll or registration").fill("Example");
  await page.getByRole("button", { name: "Search" }).click();

  await expect(page).toHaveURL(`/staff/certificates/?status=PendingApproval&bulkUploadId=${UPLOAD}&search=Example`);
  await expect.poll(() => reads(api.calls, "/certificates").at(-1)?.path).toContain(`bulkUploadId=${UPLOAD}`);
});

test("an address with a broken file id shows every certificate", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Approver"], { "GET /certificates": { json: pending } });
  await page.goto("/staff/certificates/?bulkUploadId=not-an-id");

  await expect(page.getByRole("link", { name: "123456" })).toBeVisible();
  await expect(page.getByText("Only the certificates of one uploaded file.")).toHaveCount(0);
  expect(reads(api.calls, "/certificates").at(-1)?.path).not.toContain("bulkUploadId");
});
