import { expect, test, type Page } from "@playwright/test";

const certificate = {
  certificateNo: "DEB-2026-0000001", studentName: "Example <b>Student</b>", exam: "SSC", year: 2026, group: "BusinessStudies",
  institute: "Sample School", eiin: "100001", gpa: 5, issuedAt: "2026-03-09",
};
const checkedAt = "2026-12-21T19:30:00+00:00";
const authentic = { result: "Authentic", checkedAt, certificate, keyId: "deb-2026-12" };

/** Answers every API call the same way, and keeps the calls. */
async function answerWith(page: Page, body: object, status = 200) {
  const calls: { method: string; path: string; body: unknown }[] = [];
  await page.route("**/api/**", async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    calls.push({ method: request.method(), path: url.pathname + url.search, body: request.postDataJSON() });
    await route.fulfill({ status, json: body });
  });
  return calls;
}

test("a whole QR link is checked with its signed data", async ({ page }) => {
  const calls = await answerWith(page, authentic);
  await page.goto("/v/AbC_123-xyz0#head.body.sign");

  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  for (const part of ["Example <b>Student</b>", "SSC 2026 · Business Studies", "Sample School (EIIN 100001)", "5.00", "9 Mar 2026"]) {
    await expect(page.getByText(part, { exact: true })).toBeVisible();
  }
  await expect(page.getByText("22 Dec 2026, 01:30 (Dhaka time)")).toBeVisible();
  await expect(page).toHaveTitle(/^Authentic/);
  expect(calls).toEqual([
    { method: "POST", path: "/api/v1/public/verify/qr", body: { payload: "http://localhost:4173/v/AbC_123-xyz0#head.body.sign" } },
  ]);
});

test("the result stays the title when the page puts in its own title later", async ({ page }) => {
  // Next.js may add its title to the head after the result is shown, on a slow computer.
  await answerWith(page, authentic);
  await page.goto("/v/AbC");
  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();

  await page.evaluate(() => {
    const late = document.createElement("title");
    late.textContent = "Certificate Verification · Dhaka Education Board";
    document.head.prepend(late);
  });

  await expect(page).toHaveTitle(/^Authentic/);
});

test("a link without signed data is checked by its token", async ({ page }) => {
  const calls = await answerWith(page, authentic);
  await page.goto("/v/AbC_123-xyz0");

  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  expect(calls.map((call) => call.path)).toEqual(["/api/v1/public/verify/AbC_123-xyz0"]);
});

for (const [result, extra, words] of [
  ["Revoked", { certificate, revokedAt: "2026-04-01" }, "1 Apr 2026"],
  ["Tampered", {}, /Do not accept it/],
  ["Invalid", {}, /Check that the QR code or link is complete/],
] as const) {
  test(`${result} has its own message`, async ({ page }) => {
    await answerWith(page, { result, checkedAt, ...extra });
    await page.goto("/v/AbC");
    await expect(page.getByRole("heading", { name: result })).toBeVisible();
    await expect(page.getByText(words)).toBeVisible();
  });
}

test("a certificate number is checked together with the registration number", async ({ page }) => {
  const calls = await answerWith(page, authentic);
  await page.goto("/");
  await page.getByLabel("Certificate number").fill("DEB-2026-0000001 ");
  await page.getByRole("button", { name: "Verify", exact: true }).click();
  expect(calls).toEqual([]); // the registration number is missing

  await page.getByLabel("Registration number").fill("9988776655");
  await page.getByRole("button", { name: "Verify", exact: true }).click();
  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  expect(calls).toEqual([
    { method: "POST", path: "/api/v1/public/verify/number", body: { certificateNo: "DEB-2026-0000001", registrationNo: "9988776655" } },
  ]);
});

test("the exam form keeps the registration number out of addresses", async ({ page }) => {
  const calls = await answerWith(page, { result: "Invalid", checkedAt });
  await page.goto("/");
  await page.getByRole("button", { name: "Exam + roll" }).click();
  await page.getByRole("combobox", { name: "Exam" }).selectOption("HSC");
  await page.getByLabel("Year").fill("2026");
  await page.getByLabel("Roll", { exact: true }).fill("104520");
  await page.getByLabel("Registration number").fill("9988776655");
  await page.getByRole("button", { name: "Verify", exact: true }).click();

  await expect(page.getByText(/Check the exam, year, roll and registration number/)).toBeVisible();
  expect(calls).toEqual([
    { method: "POST", path: "/api/v1/public/verify/search", body: { examType: "HSC", year: 2026, rollNo: "104520", registrationNo: "9988776655" } },
  ]);
  expect(page.url()).not.toContain("9988776655");
});

test("the home page explains the platform and leads to the staff sign-in", async ({ page }) => {
  await answerWith(page, authentic);
  await page.goto("/");
  await expect(page.getByRole("heading", { level: 1, name: "Check if a certificate is genuine" })).toBeVisible();
  const how = page.getByRole("region", { name: "How it works" });
  await expect(how.getByRole("listitem")).toHaveCount(3);
  const results = page.getByRole("region", { name: "What the result means" });
  for (const result of ["Authentic", "Revoked", "Tampered", "Invalid"]) {
    await expect(results.getByText(result, { exact: true })).toBeVisible();
  }
  await expect(page.getByRole("navigation", { name: "Site" }).getByRole("link", { name: "How it works" })).toHaveAttribute("href", "/#how-it-works");
  await expect(page.getByRole("link", { name: "Staff sign in" })).toHaveAttribute("href", "/staff/login/");
  await expect(page.getByText("student project")).toHaveCount(0); // only the demo has the banner
});

test("a slow answer says that the server is waking up", async ({ page }) => {
  let answer = () => {};
  const answered = new Promise<void>((resolve) => (answer = resolve));
  await page.clock.install();
  await page.route("**/api/**", async (route) => {
    await answered;
    await route.fulfill({ json: authentic });
  });
  await page.goto("/v/AbC");
  await expect(page.getByText("Checking the certificate…")).toBeVisible();
  await expect(page.getByText(/waking up/)).toHaveCount(0);

  await page.clock.runFor(5_000);
  await expect(page.getByText(/The server is waking up/)).toBeVisible();
  answer();

  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  await expect(page.getByText(/waking up/)).toHaveCount(0);
});

test("too many checks", async ({ page }) => {
  await answerWith(page, {}, 429);
  await page.goto("/v/AbC");
  await expect(page.getByText(/Wait a minute and try again/)).toBeVisible();
});

test("when the API fails, the page says nothing about the certificate and shows no internal detail", async ({ page }) => {
  await answerWith(page, { detail: "secret-internal-detail" }, 500);
  await page.goto("/v/AbC");
  await expect(page.getByRole("heading", { name: "The check did not work" })).toBeVisible();
  await expect(page.getByText("secret-internal-detail")).toHaveCount(0);
});

test("the pages fit a phone of 360 pixels", async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await answerWith(page, authentic);
  for (const path of ["/", "/v/AbC"]) {
    await page.goto(path);
    await expect(page.getByRole("heading").first()).toBeAttached();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(360);
  }
});

test("an unknown address says so", async ({ page }) => {
  expect((await page.goto("/no-such-page"))?.status()).toBe(404);
  await expect(page.getByRole("heading", { name: "Page not found" })).toBeVisible();
});
