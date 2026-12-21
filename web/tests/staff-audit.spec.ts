import { expect, test } from "@playwright/test";
import { certificate, fakeStaffApi, ID, OTHER, problem } from "./fake-staff-api";

const PAGE = `/staff/certificate/?id=${ID}`;
const NUMBER = "DEB-2026-0000001";
const issued = {
  ...certificate, status: "Issued", createdById: OTHER, certificateNo: NUMBER,
  issuedAt: "2026-12-22T00:00:00Z", approvedByName: "Demo Approver", keyId: "deb-2026-12",
};
const loaded = (value: object, version: number) => ({ json: value, headers: { ETag: `"${version}"` } });

test("an approver revokes only with a reason and the number typed again", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Approver"], {
    [`GET /certificates/${ID}`]: loaded(issued, 3),
    [`POST /certificates/${ID}/revoke`]: problem(422, "validation", "Some fields are not valid.", {
      reason: ["Write a reason of 5 to 500 characters."], confirmCertificateNo: ["Type the number of this certificate to confirm."],
    }),
  });
  await page.goto(PAGE);
  await page.getByRole("button", { name: "Revoke this certificate" }).click();
  const dialog = page.getByRole("dialog", { name: `Revoke ${NUMBER}?` });
  await expect(dialog).toContainText("This cannot be undone.");
  await expect(dialog.getByLabel("Reason")).toBeFocused();
  await dialog.getByRole("button", { name: "Revoke for good" }).click();
  await expect(dialog.getByLabel("Reason")).toHaveAccessibleDescription("Write a reason of 5 to 500 characters.");
  await expect(dialog.getByLabel("Certificate number")).toHaveAccessibleDescription("Type the number of this certificate to confirm.");

  api.answers[`POST /certificates/${ID}/revoke`] = () => {
    api.answers[`GET /certificates/${ID}`] = loaded({ ...issued, status: "Revoked" }, 4);
    return { json: { id: ID, status: "Revoked", certificateNo: NUMBER } };
  };
  await dialog.getByLabel("Reason").fill("Issued with a wrong GPA.");
  await dialog.getByLabel("Certificate number").fill(NUMBER);
  await dialog.getByRole("button", { name: "Revoke for good" }).click();

  await expect(dialog).toHaveCount(0);
  await expect(page.getByRole("status").first()).toContainText("Revoked. Everyone who checks it now sees that it is no longer valid.");
  await expect(page.getByRole("button", { name: "Revoke this certificate" })).toHaveCount(0);
  expect(api.calls.filter((call) => call.path.endsWith("/revoke")).at(-1)?.body).toEqual({ reason: "Issued with a wrong GPA.", confirmCertificateNo: NUMBER });
});

test("when the page cannot load again after revoking, it still says that the certificate is revoked", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Approver"], {
    [`GET /certificates/${ID}`]: loaded(issued, 3),
    [`POST /certificates/${ID}/revoke`]: () => {
      api.answers[`GET /certificates/${ID}`] = { status: 500 };
      return { json: { id: ID, status: "Revoked", certificateNo: NUMBER } };
    },
  });
  await page.goto(PAGE);
  await page.getByRole("button", { name: "Revoke this certificate" }).click();
  await page.getByRole("dialog").getByRole("button", { name: "Revoke for good" }).click();
  await expect(page.getByRole("status").first()).toContainText("Revoked. Everyone who checks it now sees");
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Something went wrong");
  api.answers[`GET /certificates/${ID}`] = loaded({ ...issued, status: "Revoked" }, 4);
  await page.getByRole("button", { name: "Try again" }).click();
  await expect(page.getByRole("button", { name: "Revoke this certificate" })).toHaveCount(0);
  await expect(page.getByRole("main").getByRole("alert")).toHaveCount(0);
});

test("the revoke dialog closes with Cancel and Escape, and nothing is sent", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Approver"], { [`GET /certificates/${ID}`]: loaded(issued, 3) });
  await page.goto(PAGE);
  const open = page.getByRole("button", { name: "Revoke this certificate" });
  await open.click();
  await page.getByRole("dialog").getByLabel("Reason").fill("Something");
  await page.getByRole("dialog").getByRole("button", { name: "Cancel" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);
  await open.click();
  await expect(page.getByRole("dialog").getByLabel("Reason")).toHaveValue("");
  await page.keyboard.press("Escape");
  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(api.calls.some((call) => call.method === "POST" && call.path.endsWith("/revoke"))).toBe(false);
});

test("other roles cannot revoke, and drafts have nothing to revoke", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer", "Auditor"], { [`GET /certificates/${ID}`]: loaded(issued, 3) });
  await page.goto(PAGE);
  await expect(page.getByText(NUMBER, { exact: true })).toBeVisible();
  await expect(page.getByRole("button", { name: "Revoke this certificate" })).toHaveCount(0);

  api.answers["GET /me"] = { json: { id: OTHER, fullName: "Demo Approver", email: "a@example.com", roles: ["Approver"] } };
  api.answers[`GET /certificates/${ID}`] = loaded(certificate, 1);
  await page.reload();
  await expect(page.getByText("can change it")).toBeVisible();
  await expect(page.getByRole("button", { name: "Revoke this certificate" })).toHaveCount(0);
});

test("the history says who did what, in words", async ({ page }) => {
  await fakeStaffApi(page, ["Auditor"], {
    [`GET /certificates/${ID}`]: loaded(issued, 3),
    [`GET /certificates/${ID}/history`]: {
      json: [
        { occurredAt: "2026-12-20T20:30:00Z", userName: "Demo Issuer", action: "Create", details: { exam: "SSC 2026", rollNo: "123456" } },
        { occurredAt: "2026-12-20T21:00:00Z", userName: "Demo Issuer", action: "Update", details: { changes: { gpa: { from: "4.00", to: "4.50" }, fatherName: "changed", examId: { from: "e1", to: "e2" } } } },
        { occurredAt: "2026-12-21T01:00:00Z", userName: "Demo Approver", action: "Reject", details: { reason: "Wrong <i>GPA</i>" } },
        { occurredAt: "2026-12-22T00:00:00Z", userName: "Demo Approver", action: "Approve", details: { certificateNo: NUMBER, kid: "deb-2026-12", ledgerSequence: 7 } },
        { occurredAt: "2026-12-22T01:00:00Z", userName: null, action: "SomethingNew", details: null },
      ],
    },
  });
  await page.goto(PAGE);
  const history = page.getByRole("region", { name: "History" }).getByRole("listitem");
  await expect(history).toHaveCount(5);
  await expect(history.nth(0)).toContainText("Created by Demo Issuer");
  await expect(history.nth(0)).toContainText("21 Dec 2026, 02:30");
  await expect(history.nth(1)).toContainText("GPA: 4.00 → 4.50");
  await expect(history.nth(1)).toContainText("Father's name: changed");
  await expect(history.nth(1)).toContainText("Exam: changed");
  await expect(history.nth(2)).toContainText('Reason: Wrong <i>GPA</i>');
  await expect(history.nth(3)).toContainText("Approved and issued by Demo Approver");
  await expect(history.nth(3)).toContainText("Ledger entry: 7");
  await expect(history.nth(4)).toContainText("SomethingNew");
});

test("a history that does not load does not hide the certificate", async ({ page }) => {
  await fakeStaffApi(page, ["Auditor"], {
    [`GET /certificates/${ID}`]: loaded(issued, 3),
    [`GET /certificates/${ID}/history`]: { status: 500 },
  });
  await page.goto(PAGE);
  await expect(page.getByText(NUMBER, { exact: true })).toBeVisible();
  await expect(page.getByRole("region", { name: "History" }).getByRole("button", { name: "Try again" })).toBeVisible();
});

const entry = {
  id: 9, occurredAt: "2026-12-21T01:00:00Z", userId: OTHER, userName: "Demo Approver", userEmail: "approver@example.com", action: "Approve",
  entityType: "Certificate", entityId: ID, certificateNo: NUMBER, details: { certificateNo: NUMBER, ledgerSequence: 7 }, ipAddress: "203.0.113.9",
};

test("the audit log filters, shows the API's messages and goes to other pages", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Auditor"], {
    "GET /audit-logs": ({ path }) => ({ json: { items: [entry], page: path.includes("page=2&") ? 2 : 1, pageSize: 20, totalCount: 21 } }),
  });
  await page.goto("/staff/");
  await page.getByRole("link", { name: "Audit log" }).click();
  await expect(page.getByRole("cell", { name: "Demo Approver approver@example.com" })).toBeVisible();
  await expect(page.getByRole("link", { name: NUMBER })).toHaveAttribute("href", PAGE);
  await expect(page.getByRole("cell", { name: "203.0.113.9" })).toBeVisible();

  await page.getByLabel("Name or email").fill(" approver ");
  await page.getByLabel("What was done").selectOption("Approved and issued");
  await page.getByLabel("From").fill("2026-12-01");
  await page.getByLabel("Certificate number").fill(NUMBER);
  await page.getByRole("button", { name: "Show" }).click();
  await expect(page).toHaveURL(`/staff/audit-log/?user=approver&action=Approve&from=2026-12-01&certificateNo=${NUMBER}`);
  await page.getByRole("link", { name: "Next" }).click();
  await expect(page.getByText("Page 2 of 2 · 21 records")).toBeVisible();
  await expect(page.getByLabel("Name or email")).toHaveValue("approver");
  expect(api.calls.filter((call) => call.path.startsWith("/audit-logs")).at(-1)?.path)
    .toBe(`/audit-logs?user=approver&action=Approve&from=2026-12-01&certificateNo=${NUMBER}&page=2&pageSize=20`);

  api.answers["GET /audit-logs"] = problem(422, "validation", "Some fields are not valid.", { to: ["The last day cannot be before the first day."] });
  await page.getByLabel("To").fill("2026-11-01");
  await page.getByRole("button", { name: "Show" }).click();
  await expect(page.getByLabel("To")).toHaveAccessibleDescription("The last day cannot be before the first day.");

  api.answers["GET /audit-logs"] = { json: { items: [], page: 1, pageSize: 20, totalCount: 0 } };
  await page.getByRole("link", { name: "Clear" }).click();
  await expect(page.getByText("No entries match.")).toBeVisible();
  await expect(page.getByLabel("Name or email")).toHaveValue("");
});

test("the audit log is exported with the same filters", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Auditor"], {
    "GET /audit-logs": { json: { items: [entry], page: 1, pageSize: 20, totalCount: 1 } },
    "GET /audit-logs.csv": { body: Buffer.from("Time\r\n"), headers: { "Content-Type": "text/csv" } },
  });
  await page.goto("/staff/audit-log/?action=Approve&page=1");
  const download = page.waitForEvent("download");
  await page.getByRole("button", { name: "Download as CSV" }).click();
  expect((await download).suggestedFilename()).toMatch(/^audit-log-\d{4}-\d\d-\d\d\.csv$/);
  expect(api.calls.at(-1)?.path).toBe("/audit-logs.csv?action=Approve");
});

test("the audit log is only for Auditors", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer", "Approver"]);
  await page.goto("/staff/audit-log/");
  await expect(page.getByRole("heading", { name: "You cannot use this page" })).toBeVisible();
  await expect(page.getByRole("link", { name: "Audit log" })).toHaveCount(0);
});
