import { expect, test } from "@playwright/test";
import { certificate, fakeStaffApi, ID, ME, OTHER, problem } from "./fake-staff-api";

const summary = {
  certificates: { draft: 3, pendingApproval: 2, issued: 1234, revoked: 1 },
  verifications: { authentic: 40, revoked: 2, tampered: 1, invalid: 7 },
  recentVerifications: [
    { verifiedAt: "2026-12-22T01:00:00Z", result: "Tampered", method: "Qr", certificateNo: "DEB-2026-0000001" },
    { verifiedAt: "2026-12-22T00:00:00Z", result: "Invalid", method: "RollSearch", certificateNo: null },
  ],
  ledger: { status: "Healthy", checkedAt: "2026-12-21T20:00:00Z" },
};

test("the dashboard shows the state of the system and leads to the lists", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], {
    "GET /dashboard/summary": { json: summary },
    "GET /certificates": { json: { items: [certificate], page: 1, pageSize: 5, totalCount: 1 } },
  });
  await page.goto("/staff/");
  await expect(page.getByRole("link", { name: "1,234 Issued" })).toHaveAttribute("href", "/staff/certificates/?status=Issued");
  await expect(page.getByRole("link", { name: "2 Pending approval" })).toBeVisible();
  const checks = page.getByRole("region", { name: "Public checks, last 7 days" });
  await expect(checks.getByText("40", { exact: true })).toBeVisible();
  await expect(checks.getByText("QR code · DEB-2026-0000001")).toBeVisible();
  await expect(checks.getByText("Exam and roll · no match")).toBeVisible();
  await expect(page.getByRole("region", { name: "Newest certificates" }).getByRole("link", { name: "123456" })).toBeVisible();
  await expect(page.getByText("Ledger healthy")).toBeVisible();
  expect(api.calls.some((call) => call.path === "/ledger/health")).toBe(false);
});

test("the list is searched and filtered, and the status tabs keep the search", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Auditor"]);
  await page.goto("/staff/certificates/");
  await page.getByLabel("Number, name, roll or registration").fill(" Example ");
  await page.getByLabel("Exam", { exact: true }).selectOption("SSC 2026");
  await page.getByLabel("Institute").selectOption({ index: 1 });
  await page.getByRole("button", { name: "Search" }).click();
  await expect(page).toHaveURL("/staff/certificates/?search=Example&examId=e1&institutionId=i1");
  await page.getByRole("link", { name: "Issued" }).click();
  await expect(page).toHaveURL("/staff/certificates/?status=Issued&search=Example&examId=e1&institutionId=i1");
  await expect(page.getByText("No certificates match.")).toBeVisible();
  await expect(page.getByLabel("Exam", { exact: true })).toHaveValue("e1");
  await expect.poll(() => api.calls.at(-1)?.path).toBe("/certificates?page=1&pageSize=20&status=Issued&search=Example&examId=e1&institutionId=i1");
  await page.getByRole("link", { name: "Clear" }).click();
  await expect(page).toHaveURL("/staff/certificates/?status=Issued");
  await expect(page.getByLabel("Number, name, roll or registration")).toHaveValue("");
});

test("an address with filters fills the form, also with slow choices and after Back", async ({ page }) => {
  let sendChoices = () => {};
  const choices = new Promise<void>((resolve) => (sendChoices = resolve));
  const api = await fakeStaffApi(page, ["Auditor"], { "GET /exams": async () => { await choices; return { json: [{ id: "e0", year: 2026, displayName: "HSC 2026" }, { id: "e1", year: 2026, displayName: "SSC 2026" }] }; } });
  await page.goto("/staff/certificates/?search=Rahim&examId=e1&institutionId=closed-one");
  await expect(page.getByLabel("Number, name, roll or registration")).toHaveValue("Rahim");
  sendChoices();
  await expect(page.getByLabel("Exam", { exact: true })).toHaveValue("e1");
  // An institute that is not among the choices must not be lost by the next search.
  await expect(page.getByLabel("Institute")).toHaveValue("closed-one");
  await page.getByLabel("Number, name, roll or registration").fill("Karim");
  await page.getByRole("button", { name: "Search" }).click();
  await expect(page).toHaveURL("/staff/certificates/?search=Karim&examId=e1&institutionId=closed-one");
  await page.goBack();
  await expect(page.getByLabel("Number, name, roll or registration")).toHaveValue("Rahim");
  await expect(page.getByLabel("Exam", { exact: true })).toHaveValue("e1");
  await expect.poll(() => api.calls.at(-1)?.path).toContain("search=Rahim&examId=e1&institutionId=closed-one");
});

test("certificates of one year, from every exam", async ({ page }) => {
  const exam = (id: string, type: string, year: number) => ({ id, type, year, displayName: `${type} ${year}` });
  const api = await fakeStaffApi(page, ["Auditor"], { "GET /exams": { json: [exam("e3", "SSC", 2026), exam("e2", "HSC", 2026), exam("e1", "SSC", 2025)] } });
  await page.goto("/staff/certificates/");
  const year = page.getByLabel("Year");
  await expect(year.getByRole("option")).toHaveText(["All years", "2026", "2025"]);
  await year.selectOption("2026");
  await page.getByRole("button", { name: "Search" }).click();

  await expect(page).toHaveURL("/staff/certificates/?year=2026");
  await expect.poll(() => api.calls.at(-1)?.path).toBe("/certificates?page=1&pageSize=20&year=2026");
  await page.reload();
  await expect(year).toHaveValue("2026");
});

test("what is typed before the choices are there stays", async ({ page }) => {
  let sendChoices = () => {};
  const choices = new Promise<void>((resolve) => (sendChoices = resolve));
  await fakeStaffApi(page, ["Auditor"], { "GET /exams": async () => { await choices; return { json: [{ id: "e1", year: 2026, displayName: "SSC 2026" }] }; } });
  await page.goto("/staff/certificates/?examId=e1");
  await page.getByLabel("Number, name, roll or registration").fill("Karim");
  sendChoices();
  await expect(page.getByLabel("Exam", { exact: true }).getByRole("option", { name: "SSC 2026" })).toBeAttached();
  await expect(page.getByLabel("Exam", { exact: true })).toHaveValue("e1");
  await expect(page.getByLabel("Number, name, roll or registration")).toHaveValue("Karim");
});

test("what is typed at the very first moment stays", async ({ page }) => {
  await fakeStaffApi(page, ["Auditor"]);
  await page.addInitScript(() => {
    new MutationObserver((_, observer) => {
      const input = document.querySelector<HTMLInputElement>("#search");
      if (input) {
        observer.disconnect();
        input.value = "Karim";
      }
    }).observe(document, { childList: true, subtree: true });
  });
  await page.goto("/staff/certificates/?examId=e1");
  await expect(page.getByLabel("Exam", { exact: true })).toHaveValue("e1");
  await expect(page.getByLabel("Number, name, roll or registration")).toHaveValue("Karim");
});

test("the keyboard stays in the page after going to another page of a list", async ({ page }) => {
  await fakeStaffApi(page, ["Auditor"], {
    "GET /certificates": ({ path }) => ({ json: { items: [certificate], page: path.includes("page=2&") ? 2 : 1, pageSize: 20, totalCount: 21 } }),
  });
  await page.goto("/staff/certificates/");
  await page.getByRole("link", { name: "Next" }).press("Enter");
  await expect(page.getByText("Page 2 of 2")).toBeVisible();
  await expect(page.getByRole("main")).toBeFocused();
});

const person = { id: OTHER, fullName: "Example Person", email: "person@example.com", roles: ["Auditor"], state: "Active", createdAt: "2026-12-01T00:00:00Z", lastLoginAt: null };
const me = { ...person, id: ME, fullName: "Demo Person", email: "demo@example.com", roles: ["SuperAdmin"] };
const staff = (...items: object[]) => ({ json: { items, page: 1, pageSize: 20, totalCount: items.length } });

test("a Super Admin invites a person and gets a link to pass on", async ({ page }) => {
  const api = await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /users": staff(me),
    "POST /users": problem(422, "validation", "Some fields are not valid.", { fullName: ["Enter the name."], roles: ["Choose at least one role."] }),
  });
  await page.goto("/staff/accounts/");
  await page.getByRole("button", { name: "+ Invite a person" }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByRole("button", { name: "Create the invitation" }).click();
  await expect(dialog.getByLabel("Full name")).toHaveAccessibleDescription("Enter the name.");
  await expect(dialog.getByRole("group", { name: "Roles" })).toHaveAccessibleDescription("Choose at least one role.");

  api.answers["POST /users"] = problem(409, "email-taken", "This email address already has an account.");
  await dialog.getByLabel("Full name").fill("Example Person");
  await dialog.getByLabel("Email").fill("person@example.com");
  await dialog.getByLabel("Issuer").check();
  await dialog.getByLabel("Approver").check();
  await dialog.getByRole("button", { name: "Create the invitation" }).click();
  await expect(dialog.getByLabel("Email")).toHaveAccessibleDescription("This email address already has an account.");

  api.answers["POST /users"] = { status: 201, json: { id: OTHER, inviteToken: "abc.def", expiresAt: "2026-12-25T04:00:00Z" } };
  api.answers["GET /users"] = staff(me, { ...person, state: "Invited" });
  await dialog.getByRole("button", { name: "Create the invitation" }).click();
  await expect(dialog.getByLabel("Invitation link")).toHaveValue(/^http:\/\/localhost:\d+\/staff\/invite\/#abc\.def$/);
  await expect(dialog).toContainText("25 Dec 2026, 10:00");
  await dialog.getByRole("button", { name: "Done" }).click();
  await expect(page.getByRole("row", { name: /Example Person/ })).toContainText("Invited");
  expect(api.calls.filter((call) => call.method === "POST" && call.path === "/users").at(-1)?.body)
    .toEqual({ fullName: "Example Person", email: "person@example.com", roles: ["Issuer", "Approver"] });
});

test("roles are changed, an account is switched off, and a new invitation is made", async ({ page }) => {
  const api = await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /users": staff(me, person),
    [`PATCH /users/${OTHER}`]: { json: person },
    [`POST /users/${OTHER}/invite`]: { json: { id: OTHER, inviteToken: "new.one", expiresAt: "2026-12-25T04:00:00Z" } },
  });
  const patches = () => api.calls.filter((call) => call.method === "PATCH").map((call) => call.body);
  await page.goto("/staff/accounts/");
  await expect(page.getByRole("row", { name: /Demo Person/ }).getByRole("button")).toHaveCount(0);
  const change = page.getByRole("button", { name: "Change Example Person" });

  await change.click();
  await expect(page.getByRole("dialog").getByLabel("Auditor")).toBeChecked();
  await page.getByRole("dialog").getByLabel("Issuer").check();
  await page.getByRole("button", { name: "Save the roles" }).click();
  await expect(page.getByRole("dialog")).toHaveCount(0);
  expect(patches()).toEqual([{ roles: ["Issuer", "Auditor"] }]);

  await change.click();
  api.answers["GET /users"] = staff(me, { ...person, state: "Off" });
  await page.getByRole("button", { name: "Switch the account off" }).click();
  await expect(page.getByRole("row", { name: /Example Person/ })).toContainText("Off");
  expect(patches().at(-1)).toEqual({ isActive: false });

  api.answers["GET /users"] = staff(me, person);
  await page.reload();
  await change.click();
  await page.getByRole("button", { name: "Make a new invitation" }).click();
  await expect(page.getByRole("dialog").getByLabel("Invitation link")).toHaveValue(/#new\.one$/);
});

test("Escape does not throw away an invitation that is being made", async ({ page }) => {
  let answer = () => {};
  const answered = new Promise<void>((resolve) => (answer = resolve));
  await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /users": staff(me),
    "POST /users": async () => { await answered; return { status: 201, json: { id: OTHER, inviteToken: "abc.def", expiresAt: "2026-12-25T04:00:00Z" } }; },
  });
  await page.goto("/staff/accounts/");
  await page.getByRole("button", { name: "+ Invite a person" }).click();
  await page.getByRole("button", { name: "Create the invitation" }).click();
  await expect(page.getByRole("button", { name: "Saving…" })).toBeVisible();
  for (let i = 0; i < 4; i++) {
    await page.keyboard.press("Escape");
  }
  answer();
  await expect(page.getByRole("dialog").getByLabel("Invitation link")).toBeFocused();
});

test("an invited person sets a password without being signed in", async ({ page }) => {
  const chosen = "a made-up Example 9";
  const api = await fakeStaffApi(page, [], {
    "POST /auth/invite/accept": problem(422, "validation", "Some fields are not valid.", { password: ["Passwords must be at least 10 characters."] }),
  });
  api.isSignedIn = false;
  await page.goto("/staff/invite/#abc.def");
  await page.getByLabel("New password").fill("short");
  await page.getByRole("button", { name: "Save the password" }).click();
  await expect(page.getByLabel("New password")).toHaveAccessibleDescription(/a capital letter.* Passwords must be at least 10 characters\.$/);
  await expect(page.getByLabel("New password")).toBeFocused();

  api.answers["POST /auth/invite/accept"] = problem(401, "invite-invalid", "This invitation was used already or is too old.");
  await page.getByRole("button", { name: "Save the password" }).click();
  await expect(page.getByRole("main").getByRole("alert")).toContainText("This invitation was used already or is too old.");

  api.answers["POST /auth/invite/accept"] = { status: 204 };
  await page.getByLabel("New password").fill(chosen);
  await page.getByRole("button", { name: "Save the password" }).click();
  await expect(page.getByRole("link", { name: "Sign in" })).toHaveAttribute("href", "/staff/login/");
  await expect(page.getByRole("link", { name: "Sign in" })).toBeFocused();
  await expect(page).toHaveURL("/staff/invite/");
  expect(api.calls.map((call) => call.path)).toEqual(Array(3).fill("/auth/invite/accept"));
  expect(api.calls.at(-1)?.body).toEqual({ token: "abc.def", password: chosen });

  await page.goto("/staff/invite/");
  await expect(page.getByText("This link is not complete.")).toBeVisible();
});

test("a Super Admin adds an exam and an institute, and closes one", async ({ page }) => {
  const institute = { id: "i1", eiin: "100001", name: "Sample School", district: "Dhaka", isActive: true };
  const list = (item: object) => ({ json: { items: [item], page: 1, pageSize: 20, totalCount: 1 } });
  const api = await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /institutions": list(institute),
    "POST /exams": problem(409, "already-exists", "HSC 2026 already exists."),
    "POST /institutions": problem(422, "validation", "Some fields are not valid.", { eiin: ["The EIIN has 6 digits."] }),
    "PATCH /institutions/i1": () => {
      api.answers["GET /institutions"] = list({ ...institute, isActive: false });
      return { json: institute };
    },
  });
  await page.goto("/staff/master-data/");
  await expect(page.getByRole("listitem").filter({ hasText: "SSC 2026" })).toBeVisible();
  await page.getByLabel("Exam", { exact: true }).selectOption("HSC");
  await page.getByLabel("Year").fill("2026");
  await page.getByRole("button", { name: "Add the exam" }).click();
  await expect(page.getByRole("main").getByRole("alert")).toContainText("HSC 2026 already exists.");
  expect(api.calls.find((call) => call.path === "/exams" && call.method === "POST")?.body).toEqual({ type: "HSC", year: 2026 });

  await page.getByLabel("EIIN").fill("12");
  await page.getByRole("button", { name: "Add the institute" }).click();
  await expect(page.getByLabel("EIIN")).toHaveAccessibleDescription("The EIIN has 6 digits.");

  await page.getByRole("button", { name: "Close Sample School" }).click();
  await expect(page.getByText("Sample School is closed.")).toBeVisible();
  await expect(page.getByRole("button", { name: "Open Sample School again" })).toBeVisible();
  expect(api.calls.find((call) => call.method === "PATCH")?.body).toEqual({ isActive: false });
});

test("the administration is only for Super Admins", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer", "Approver", "Auditor"], { "GET /ledger/health": { json: { status: "NotChecked", entriesChecked: 0 } } });
  for (const path of ["/staff/accounts/", "/staff/master-data/"]) {
    await page.goto(path);
    await expect(page.getByRole("heading", { name: "You cannot use this page" })).toBeVisible();
  }
  for (const name of ["Staff accounts", "Exams and institutes"]) {
    await expect(page.getByRole("link", { name })).toHaveCount(0);
  }
});

test("the administration fits a phone", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /ledger/health": { json: { status: "NotChecked", entriesChecked: 0 } },
    "GET /dashboard/summary": { json: summary },
    "GET /users": staff(me, person),
    [`GET /certificates/${ID}`]: { json: certificate, headers: { ETag: '"1"' } },
  });
  for (const path of ["/staff/", "/staff/certificates/", "/staff/accounts/", "/staff/master-data/", "/staff/invite/#abc"]) {
    await page.goto(path);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(page.getByText("Loading…")).toHaveCount(0);
    expect(await page.evaluate(() => document.documentElement.scrollWidth), path).toBeLessThanOrEqual(360);
  }
});
