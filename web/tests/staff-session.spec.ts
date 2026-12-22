import { expect, test } from "@playwright/test";
import { fakeStaffApi, problem } from "./fake-staff-api";

const enterPassword = async (page: import("@playwright/test").Page) => {
  await page.getByLabel("Email").fill("demo@example.com");
  await page.getByLabel("Password").fill("not a real password");
  await page.getByRole("button", { name: "Sign in" }).click();
};

test("password and code sign in, and the asked page opens", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], {
    "POST /auth/login": { json: { requiresTwoFactor: true, challengeToken: "step-1", requiresTwoFactorSetup: false } },
    "POST /auth/2fa": ({ body }) => {
      if ((body as { code: string }).code !== "123456") {
        return problem(401, "invalid-code", "The code is wrong.");
      }
      api.isSignedIn = true;
      return { json: { accessToken: `token-${api.renewals}`, expiresIn: 900 } };
    },
  });
  api.isSignedIn = false;
  await page.goto("/staff/certificates/?status=Draft");
  await expect(page).toHaveURL(/\/staff\/login\//);

  await enterPassword(page);
  await page.getByLabel("Code").fill("12");
  await page.getByRole("button", { name: "Verify" }).click();
  await expect(page.getByText("The code has 6 digits.")).toBeVisible();
  await page.getByLabel("Code").fill("000000");
  await page.getByRole("button", { name: "Verify" }).click();
  await expect(page.getByRole("main").getByRole("alert")).toContainText("The code is wrong.");
  await page.getByLabel("Code").fill("123 456");
  await page.getByRole("button", { name: "Verify" }).click();

  await expect(page).toHaveURL("/staff/certificates/?status=Draft");
  await expect(page.getByText("Demo Person")).toBeVisible();
  expect(await page.evaluate(() => JSON.stringify({ ...localStorage, ...sessionStorage }))).not.toContain("token-");
});

test("the first sign-in sets up the authenticator app", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    "POST /auth/login": { json: { requiresTwoFactor: false, requiresTwoFactorSetup: true, setupToken: "setup-1" } },
    "POST /auth/2fa/setup": { json: { sharedKey: "abcd efgh", authenticatorUri: "otpauth://totp/DEB:demo?secret=ABCDEFGH" } },
    "POST /auth/2fa/enable": { json: { accessToken: "token-0", expiresIn: 900 } },
  });
  await page.goto("/staff/login/");
  await enterPassword(page);

  await expect(page.getByRole("img", { name: "QR code for the authenticator app" })).toBeVisible();
  await expect(page.getByText("abcd efgh")).toBeVisible();
  await page.getByLabel("Code").fill("123456");
  await page.getByRole("button", { name: "Turn on and sign in" }).click();
  await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
});

test("a slow sign-in says that the server is waking up", async ({ page }) => {
  let answer = () => {};
  const answered = new Promise<void>((resolve) => (answer = resolve));
  await page.clock.install();
  await fakeStaffApi(page, ["Issuer"], {
    "POST /auth/login": async () => {
      await answered;
      return { json: { requiresTwoFactor: true, challengeToken: "step-1", requiresTwoFactorSetup: false } };
    },
  });
  await page.goto("/staff/login/");
  await enterPassword(page);
  await expect(page.getByRole("button", { name: "Sign in" })).toBeDisabled();
  await expect(page.getByText(/waking up/)).toHaveCount(0);

  await page.clock.runFor(5_000);
  await expect(page.getByText(/The server is waking up/)).toBeVisible();
  answer();

  await expect(page.getByLabel("Code")).toBeVisible();
  await expect(page.getByText(/waking up/)).toHaveCount(0);
});

test("a step that is too old starts again with the password", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    "POST /auth/login": { json: { requiresTwoFactor: true, challengeToken: "old", requiresTwoFactorSetup: false } },
    "POST /auth/2fa": problem(401, "session-expired", "Your session has ended. Please sign in again."),
  });
  await page.goto("/staff/login/");
  await enterPassword(page);
  await page.getByLabel("Code").fill("123456");
  await page.getByRole("button", { name: "Verify" }).click();

  await expect(page.getByRole("main").getByRole("alert")).toContainText("Your session has ended.");
  await expect(page.getByLabel("Password")).toBeVisible();
});

for (const bad of ["https://evil.example/", "//evil.example/staff/", "/\\evil.example/staff/", "/\t/evil.example/staff/", "javascript:alert(1)", "/staff/../v/x", "/staff/login/"]) {
  test(`after sign-in a link cannot send the user to ${JSON.stringify(bad)}`, async ({ page }) => {
    await fakeStaffApi(page, ["Issuer"], {
      "POST /auth/login": { json: { requiresTwoFactor: true, challengeToken: "step-1", requiresTwoFactorSetup: false } },
      "POST /auth/2fa": { json: { accessToken: "token-0", expiresIn: 900 } },
    });
    await page.goto(`/staff/login/?returnUrl=${encodeURIComponent(bad)}`);
    await enterPassword(page);
    await page.getByLabel("Code").fill("123456");
    await page.getByRole("button", { name: "Verify" }).click();
    await expect(page).toHaveURL("/staff/");
    await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
  });
}

test("calls at the same time renew the session only once", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"]);
  await page.goto("/staff/");
  await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
  expect(api.renewals).toBe(1);

  // The server refuses the token now. The form asks for two lists at once.
  api.renewals = 5;
  await page.getByRole("link", { name: "+ New certificate draft" }).click();
  await expect(page.getByRole("combobox", { name: "Exam and year" })).toBeVisible();
  expect(api.renewals).toBe(6);
});

test("an ended session goes to the login page and comes back later", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"]);
  api.isSignedIn = false;
  await page.goto("/staff/certificate/?id=abc");
  await expect(page).toHaveURL(`/staff/login/?returnUrl=${encodeURIComponent("/staff/certificate/?id=abc")}`);
});

test("a server that is down is not a sign-out", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"]);
  await page.route("**/api/v1/auth/refresh", (route) => route.fulfill({ status: 502 }));
  await page.goto("/staff/");
  await expect(page.getByRole("main").getByRole("alert")).toContainText("The server did not answer.");

  await page.unroute("**/api/v1/auth/refresh");
  await page.getByRole("button", { name: "Try again" }).click();
  await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
});

test("signing out ends every tab", async ({ page, context }) => {
  const api = await fakeStaffApi(page, ["Issuer"]);
  const second = await context.newPage();
  await page.goto("/staff/");
  await expect(page.getByRole("heading", { name: "Dashboard" })).toBeVisible();
  await second.goto("/staff/certificates/");
  await expect(second.getByRole("heading", { name: "Certificates" })).toBeVisible();

  await page.getByRole("button", { name: "Sign out" }).click();

  await expect(page).toHaveURL("/staff/login/");
  await expect(second).toHaveURL("/staff/login/");
  expect(api.calls.filter((call) => call.path === "/auth/logout")).toHaveLength(1);
});
