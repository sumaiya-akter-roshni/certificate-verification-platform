import { expect, test } from "@playwright/test";
import { certificate, fakeStaffApi, ID, OTHER, problem } from "./fake-staff-api";

const PAGE = `/staff/certificate/?id=${ID}`;
const pixel = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "base64");

for (const [role, sees, not] of [
  ["Issuer", ["Dashboard", "Certificates", "Bulk upload", "+ New certificate draft"], ["Approval queue", "Audit log"]],
  ["Approver", ["Dashboard", "Certificates", "Approval queue"], ["+ New certificate draft", "Audit log", "Bulk upload"]],
  ["Auditor", ["Dashboard", "Certificates", "Audit log"], ["Approval queue", "+ New certificate draft", "Bulk upload"]],
  ["SuperAdmin", ["Dashboard", "Certificates", "Bulk upload", "Approval queue", "Audit log", "+ New certificate draft"], []],
] as const) {
  test(`${role} sees only their links`, async ({ page }) => {
    await fakeStaffApi(page, [role], { "GET /ledger/health": { json: { status: "NotChecked", entriesChecked: 0 } } });
    await page.goto("/staff/");
    for (const name of sees) {
      await expect(page.getByRole("link", { name, exact: true })).toBeVisible();
    }
    for (const name of not) {
      await expect(page.getByRole("link", { name, exact: true })).toHaveCount(0);
    }
    await expect(page.getByText("The ledger has not been checked yet")).toHaveCount(role === "Auditor" || role === "SuperAdmin" ? 1 : 0);
    await expect(page.getByRole("button", { name: "Check now" })).toHaveCount(role === "SuperAdmin" ? 1 : 0);
  });
}

test("a page of another role is refused", async ({ page }) => {
  await fakeStaffApi(page, ["Auditor"]);
  for (const path of ["/staff/certificates/new/", "/staff/approvals/", "/staff/bulk-uploads/"]) {
    await page.goto(path);
    await expect(page.getByRole("heading", { name: "You cannot use this page" })).toBeVisible();
  }
});

test("a broken ledger is an alarm, and a check updates it", async ({ page }) => {
  const api = await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /ledger/health": { json: { status: "Healthy", checkedAt: "2026-01-01T00:00:00Z", entriesChecked: 1234 } },
    "POST /ledger/check": () => {
      api.answers["GET /ledger/health"] = { json: { status: "Broken", checkedAt: new Date().toISOString(), entriesChecked: 41, brokenSequence: 42, problem: "ChangedEntry" } };
      return { json: { status: "Broken", entriesChecked: 41 } };
    },
  });
  await page.goto("/staff/");
  await expect(page.getByText("The nightly check is late.")).toBeVisible();
  await expect(page.getByText("1,234 entries good · last checked 1 Jan 2026, 06:00 (Dhaka time)")).toBeVisible();
  await page.getByRole("button", { name: "Check now" }).click();
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Ledger broken at entry #42");
  await expect(page.getByRole("main").getByRole("alert")).toContainText("The entry was changed. Do not change the database");
});

test("the list filters by status and goes to other pages", async ({ page }) => {
  const row = { ...certificate, status: "Issued" };
  const api = await fakeStaffApi(page, ["Auditor"], {
    "GET /certificates": ({ path }) => ({ json: { items: [row], page: path.includes("page=2&") ? 2 : 1, pageSize: 20, totalCount: 21 } }),
  });
  await page.goto("/staff/certificates/?status=Nonsense&page=-3");
  await expect(page.getByRole("cell", { name: "21 Dec 2026, 02:30" })).toBeVisible();
  await page.getByRole("link", { name: "Issued" }).click();
  await expect(page).toHaveURL("/staff/certificates/?status=Issued");
  await page.getByRole("link", { name: "Next" }).click();
  await expect(page.getByText("Page 2 of 2 · 21 records")).toBeVisible();

  expect(api.calls.filter((call) => call.path.startsWith("/certificates")).map((call) => call.path)).toEqual([
    "/certificates?page=1&pageSize=20", "/certificates?page=1&pageSize=20&status=Issued", "/certificates?page=2&pageSize=20&status=Issued",
  ]);
});

test("an Issuer downloads the upload template from the list", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], { "GET /bulk-uploads/template": problem(503, "unavailable", "The template cannot be made right now.") });
  await page.goto("/staff/certificates/");
  const button = page.getByRole("button", { name: "Download the upload template" });

  await button.click();
  const message = page.getByRole("alert").filter({ hasText: "The template cannot be made right now." });
  await expect(message).toBeVisible();

  let release = () => {};
  const held = new Promise<void>((resolve) => (release = resolve));
  api.answers["GET /bulk-uploads/template"] = async () => {
    await held;
    return { body: Buffer.from("PK"), headers: { "Content-Type": "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" } };
  };
  const download = page.waitForEvent("download");
  await button.click();
  await expect(page.getByRole("button", { name: "Preparing…" })).toBeDisabled();
  release();
  expect((await download).suggestedFilename()).toBe("certificate-upload-template.xlsx");
  await expect(button).toBeEnabled();
  await expect(message).toHaveCount(0);
  expect(api.calls.filter((call) => call.path === "/bulk-uploads/template")).toHaveLength(2);
});

test("only an Issuer sees the upload template", async ({ page }) => {
  await fakeStaffApi(page, ["Auditor"]);
  await page.goto("/staff/certificates/");
  await expect(page.getByRole("heading", { name: "Certificates", level: 1 })).toBeVisible();
  await expect(page.getByRole("button", { name: "Download the upload template" })).toHaveCount(0);
});

test("a new draft shows the API's messages, keeps the input, then saves and submits", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], {
    "POST /certificates": problem(422, "validation", "Some fields are not valid.", { gpa: ["GPA must be between 0.00 and 5.00."] }),
    [`POST /certificates/${ID}/submit`]: { json: { id: ID, status: "PendingApproval" } },
  });
  await page.goto("/staff/certificates/new/");
  await page.getByRole("combobox", { name: "Exam and year" }).selectOption("SSC 2026");
  await page.getByRole("combobox", { name: "Group" }).selectOption("Business Studies");
  await page.getByRole("combobox", { name: "Institute" }).selectOption({ index: 1 });
  await page.getByLabel("GPA").fill("6");
  await page.getByLabel("Roll").fill(" 123456 ");
  await page.getByLabel("Registration no.").fill("9876543210");
  await page.getByLabel("Student name").fill("Example Student");
  await page.getByLabel("Date of birth").fill("2009-05-14");
  await page.getByLabel("Father's name").fill("Example Father");
  await page.getByLabel("Mother's name").fill("Example Mother");
  await page.getByRole("button", { name: "Save draft" }).click();
  await expect(page.getByLabel("GPA")).toHaveAccessibleDescription("GPA must be between 0.00 and 5.00.");
  await expect(page.getByLabel("Student name")).toHaveValue("Example Student");

  api.answers["POST /certificates"] = problem(409, "duplicate-roll", "This roll already has a certificate.");
  await page.getByLabel("GPA").fill("4.5");
  await page.getByRole("button", { name: "Save draft" }).click();
  await expect(page.getByLabel("Roll")).toHaveAccessibleDescription("This roll already has a certificate.");

  api.answers["POST /certificates"] = { status: 201, json: { id: ID, status: "Draft" } };
  await page.getByRole("button", { name: "Save and submit for approval" }).click();
  await expect(page.getByRole("status").first()).toContainText("Draft saved and sent for approval: roll 123456.");
  await expect(page.getByLabel("Student name")).toHaveValue("");
  expect(api.calls.filter((call) => call.path === "/certificates").at(-1)?.body).toEqual({
    examId: "e1", institutionId: "i1", studentGroup: "BusinessStudies", gpa: 4.5, rollNo: "123456", registrationNo: "9876543210",
    studentName: "Example Student", dateOfBirth: "2009-05-14", fatherName: "Example Father", motherName: "Example Mother",
  });
});

test("an edit sends the version that was loaded, and shows the rejection", async ({ page }) => {
  const edited = { ...certificate, institutionId: "i999", institutionName: "Far School", rejectionReason: "Wrong GPA" };
  const api = await fakeStaffApi(page, ["Issuer"], {
    [`GET /certificates/${ID}`]: { json: edited, headers: { ETag: '"7"' } },
    [`PUT /certificates/${ID}`]: problem(412, "version-mismatch", "Someone else changed this draft."),
  });
  await page.goto(PAGE);
  await expect(page.getByText('Rejected by the Approver: "Wrong GPA"')).toBeVisible();
  // Not in the first 100 institutes, but it must not be lost.
  await expect(page.getByRole("combobox", { name: "Institute" })).toHaveValue("i999");
  await page.getByLabel("GPA").fill("4.75");
  await page.getByRole("button", { name: "Save draft" }).click();
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Someone else changed this draft.");

  api.answers[`PUT /certificates/${ID}`] = { json: { id: ID }, headers: { ETag: '"8"' } };
  api.answers[`GET /certificates/${ID}`] = { json: { ...edited, gpa: 4.8 }, headers: { ETag: '"8"' } };
  await page.getByRole("button", { name: "Save draft" }).click();
  await expect(page.getByRole("status").first()).toContainText("Draft saved.");
  await expect(page.getByLabel("GPA")).toHaveValue("4.80");
  const put = api.calls.find((call) => call.method === "PUT")!;
  expect(put.headers["if-match"]).toBe('"7"');
  expect(put.body).toMatchObject({ institutionId: "i999", gpa: 4.75 });
});

test("a draft is deleted only after a second click", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], {
    [`GET /certificates/${ID}`]: { json: certificate, headers: { ETag: '"1"' } },
    [`DELETE /certificates/${ID}`]: { status: 204 },
  });
  await page.goto(PAGE);
  await page.getByRole("button", { name: "Delete draft" }).click();
  expect(api.calls.some((call) => call.method === "DELETE")).toBe(false);
  await page.getByRole("button", { name: "Yes, delete this draft" }).click();
  await expect(page).toHaveURL("/staff/certificates/?status=Draft");
});

test("an approver rejects with a reason or approves", async ({ page }) => {
  const pending = { ...certificate, status: "PendingApproval", createdById: OTHER, submittedAt: "2026-12-21T00:00:00Z" };
  const api = await fakeStaffApi(page, ["Approver"], {
    [`GET /certificates/${ID}`]: { json: pending, headers: { ETag: '"2"' } },
    [`POST /certificates/${ID}/reject`]: problem(422, "validation", "Some fields are not valid.", { reason: ["Write the reason."] }),
    [`GET /certificates/${ID}/qr.png`]: { body: pixel, headers: { "Content-Type": "image/png" } },
    [`GET /certificates/${ID}/certificate.pdf`]: { body: Buffer.from("%PDF-1.7"), headers: { "Content-Type": "application/pdf" } },
    [`POST /certificates/${ID}/approve`]: () => {
      api.answers[`GET /certificates/${ID}`] = {
        json: { ...pending, status: "Issued", certificateNo: "DEB-2026-0000001", issuedAt: "2026-12-22T00:00:00Z", approvedByName: "Demo Person", keyId: "deb-2026-12" },
        headers: { ETag: '"3"' },
      };
      return { json: { id: ID, status: "Issued" } };
    },
  });
  await page.goto(PAGE);
  await expect(page.getByText("Example <b>Student</b>")).toBeVisible();
  await page.getByRole("button", { name: "Reject and send back" }).click();
  await expect(page.getByLabel("Reason for rejecting")).toHaveAccessibleDescription("Write the reason.");
  await page.getByRole("button", { name: "Approve and issue" }).click();

  await expect(page.getByRole("status").first()).toContainText("Approved and issued.");
  await expect(page.getByText("DEB-2026-0000001", { exact: true })).toBeVisible();
  await expect(page.getByRole("img", { name: "QR code of certificate DEB-2026-0000001" })).toBeVisible();
  const download = page.waitForEvent("download");
  await page.getByRole("button", { name: "Download PDF" }).click();
  expect((await download).suggestedFilename()).toBe("DEB-2026-0000001.pdf");
});

test("nobody can decide on their own certificate", async ({ page }) => {
  await fakeStaffApi(page, ["SuperAdmin"], { [`GET /certificates/${ID}`]: { json: { ...certificate, status: "PendingApproval" }, headers: { ETag: '"2"' } } });
  await page.goto(PAGE);
  await expect(page.getByText("another Approver must check it")).toBeVisible();
  await expect(page.getByRole("button", { name: "Approve and issue" })).toHaveCount(0);
});

test("a missing certificate says so", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"]);
  await page.goto(PAGE);
  await expect(page.getByRole("heading", { name: "Certificate not found" })).toBeVisible();
});

test("a phone screen needs no sideways scrolling", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /ledger/health": { json: { status: "NotChecked", entriesChecked: 0 } },
    "GET /certificates": { json: { items: [certificate], page: 1, pageSize: 20, totalCount: 1 } },
    [`GET /certificates/${ID}`]: { json: certificate, headers: { ETag: '"1"' } },
  });
  for (const path of ["/staff/", "/staff/certificates/", "/staff/certificates/new/", PAGE, "/staff/audit-log/", "/staff/login/"]) {
    await page.goto(path);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(page.getByText("Loading…")).toHaveCount(0);
    expect(await page.evaluate(() => document.documentElement.scrollWidth), path).toBeLessThanOrEqual(360);
  }
});
