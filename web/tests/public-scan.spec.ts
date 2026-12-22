import { generateKeyPairSync, sign } from "node:crypto";
import { expect, test, type Page } from "@playwright/test";

/**
 * US-19 and US-20 (wireframes M1 to M3): scan a certificate's QR on a phone. Online the API checks it; offline the phone
 * checks the Board's signature with the keys it kept, and says that revocation was not checked. Bad QR codes get their
 * own messages, and manual entry works as on the first page.
 */
const KID = "deb-test-01";
const { privateKey, publicKey } = generateKeyPairSync("ec", { namedCurve: "P-256" });
const jwk = publicKey.export({ format: "jwk" });
const keySet = { keys: [{ kid: KID, kty: "EC", crv: "P-256", x: jwk.x, y: jwk.y, use: "sig", alg: "ES256" }] };

const payload = {
  v: 1, no: "DEB-2026-0000001", name: "Ayesha Rahman", exam: "SSC", year: 2024, grp: "Science", inst: "100001",
  gpa: "5.00", iss: "2026-12-22", pd: "q1w2e3r4t5y6u7i8o9p0",
};
const b64 = (text: string) => Buffer.from(text).toString("base64url");

function signedQr(body: object = payload, kid = KID) {
  const head = b64(JSON.stringify({ alg: "ES256", kid, typ: "deb-cert+jws" }));
  const part = b64(JSON.stringify(body));
  const signature = sign("sha256", Buffer.from(`${head}.${part}`), { key: privateKey, dsaEncoding: "ieee-p1363" }).toString("base64url");
  return `${head}.${part}.${signature}`;
}

/** The QR text the camera or a photo gives; undefined: no QR in the picture. */
async function qrReads(page: Page, text: string | undefined) {
  await page.addInitScript((value) => {
    // A stand-in for the browser's own QR reader, so the test does not need a camera.
    (window as unknown as Record<string, unknown>).BarcodeDetector = class {
      static async getSupportedFormats() { return ["qr_code"]; }
      async detect() { return value === undefined ? [] : [{ rawValue: value, format: "qr_code" }]; }
    };
  }, text);
}

async function keysServed(page: Page, status = 200) {
  await page.route("**/.well-known/certificate-keys", (route) => route.fulfill({ status, json: status === 200 ? keySet : {} }));
}

async function apiAnswers(page: Page, body: object) {
  const calls: { path: string; body: unknown }[] = [];
  await page.route("**/api/**", async (route) => {
    const url = new URL(route.request().url());
    calls.push({ path: url.pathname, body: route.request().postDataJSON() });
    await route.fulfill({ json: body });
  });
  return calls;
}

const offline = (page: Page) => page.route("**/api/**", (route) => route.abort("internetdisconnected"));

const PHOTO = { name: "qr.png", mimeType: "image/png", buffer: Buffer.from("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==", "base64") };

async function scanPhoto(page: Page) {
  await page.getByLabel("Read a photo of the QR code").setInputFiles(PHOTO);
}

async function openScanWithKeys(page: Page) {
  await keysServed(page);
  await page.goto("/scan/");
  await expect(page.getByText(/Board keys saved on this device/)).toBeVisible();
}

test("the scan page is in the site menu", async ({ page }) => {
  await keysServed(page);
  await page.goto("/");
  await page.getByRole("banner").getByRole("link", { name: "Scan a QR" }).click();

  await expect(page.getByRole("heading", { level: 1, name: "Scan a certificate's QR code" })).toBeVisible();
  await expect(page).toHaveTitle(/^Scan a QR code/);
});

test("online, a QR of the Board is checked by the API with its signed data", async ({ page, baseURL }) => {
  const link = `${baseURL}/v/AbC_123#${signedQr()}`;
  await qrReads(page, link);
  const calls = await apiAnswers(page, {
    result: "Authentic", checkedAt: "2026-12-22T04:30:00+00:00", keyId: KID,
    certificate: { certificateNo: "DEB-2026-0000001", studentName: "Ayesha Rahman", exam: "SSC", year: 2024, group: "Science", institute: "Sample Govt. High School", eiin: "100001", gpa: 5, issuedAt: "2026-12-22" },
  });
  await openScanWithKeys(page);
  await scanPhoto(page);

  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  await expect(page.getByText("Sample Govt. High School (EIIN 100001)")).toBeVisible();
  await expect(page.getByText(/Revocation not checked/)).toHaveCount(0);
  expect(calls).toEqual([{ path: "/api/v1/public/verify/qr", body: { payload: link } }]);
});

test("a slow answer says that the server is waking up", async ({ page, baseURL }) => {
  let answer = () => {};
  const answered = new Promise<void>((resolve) => (answer = resolve));
  await page.clock.install();
  await qrReads(page, `${baseURL}/v/AbC_123#${signedQr()}`);
  await openScanWithKeys(page);
  await page.route("**/api/**", async (route) => {
    await answered;
    await route.fulfill({ json: { result: "Invalid", checkedAt: "2026-12-22T04:30:00+00:00" } });
  });
  const asked = page.waitForRequest("**/api/**");
  await scanPhoto(page);
  await asked;
  await expect(page.getByText("Checking the QR…")).toBeVisible();
  await expect(page.getByText(/waking up/)).toHaveCount(0);

  await page.clock.runFor(5_000);
  await expect(page.getByText(/The server is waking up/)).toBeVisible();
  answer();

  await expect(page.getByRole("heading", { name: "Invalid" })).toBeVisible();
  await expect(page.getByText(/waking up/)).toHaveCount(0);
});

test("offline, the phone checks the signature and says revocation was not checked", async ({ page, baseURL }) => {
  await qrReads(page, `${baseURL}/v/AbC_123#${signedQr()}`);
  await openScanWithKeys(page);
  await offline(page);
  await scanPhoto(page);

  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  await expect(page.getByText("You are offline. Revocation not checked. Connect to the internet to check it.")).toBeVisible();
  for (const part of ["DEB-2026-0000001", "Ayesha Rahman", "SSC 2024 · Science", "EIIN 100001", "5.00"]) {
    await expect(page.getByText(part, { exact: true })).toBeVisible();
  }
});

test("offline, a changed QR is Tampered", async ({ page, baseURL }) => {
  const [head, , signature] = signedQr().split(".");
  const changed = `${head}.${b64(JSON.stringify({ ...payload, gpa: "4.00" }))}.${signature}`;
  await qrReads(page, `${baseURL}/v/AbC_123#${changed}`);
  await openScanWithKeys(page);
  await offline(page);
  await scanPhoto(page);

  await expect(page.getByRole("heading", { name: "Tampered" })).toBeVisible();
});

test("offline, a key the phone does not know is Tampered", async ({ page, baseURL }) => {
  await qrReads(page, `${baseURL}/v/AbC_123#${signedQr(payload, "deb-unknown")}`);
  await openScanWithKeys(page);
  await offline(page);
  await scanPhoto(page);

  await expect(page.getByRole("heading", { name: "Tampered" })).toBeVisible();
});

test("offline, a date that does not exist is shown as it is", async ({ page, baseURL }) => {
  await qrReads(page, `${baseURL}/v/AbC_123#${signedQr({ ...payload, iss: "9999-99-99" })}`);
  await openScanWithKeys(page);
  await offline(page);
  await scanPhoto(page);

  await expect(page.getByText("9999-99-99", { exact: true })).toBeVisible();
});

test("a camera that starts after a photo was chosen is turned off again", async ({ page }) => {
  await qrReads(page, undefined);
  await page.addInitScript(() => {
    const test = window as unknown as { startCamera: () => void; cameraStops: number };
    test.cameraStops = 0;
    const camera = new Promise((resolve) => (test.startCamera = () => resolve({ getTracks: () => [{ stop: () => test.cameraStops++ }] })));
    Object.defineProperty(navigator, "mediaDevices", { configurable: true, value: { getUserMedia: () => camera } });
  });
  await openScanWithKeys(page);
  await page.getByRole("button", { name: "Scan with the camera" }).click();
  await scanPhoto(page);
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Could not read the QR.");

  await page.evaluate(() => (window as unknown as { startCamera: () => void }).startCamera());
  await expect.poll(() => page.evaluate(() => (window as unknown as { cameraStops: number }).cameraStops)).toBe(1);
  await expect(page.getByRole("button", { name: "Stop the camera" })).toHaveCount(0);
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Could not read the QR.");
});

test("offline without saved keys, it says what to do", async ({ page, baseURL }) => {
  await qrReads(page, `${baseURL}/v/AbC_123#${signedQr()}`);
  await keysServed(page, 503);
  await page.goto("/scan/");
  await offline(page);
  await scanPhoto(page);

  await expect(page.getByRole("main").getByRole("alert")).toContainText("Open this page once while online");
});

test("a QR from somewhere else is not from the Board's platform", async ({ page }) => {
  await qrReads(page, "https://example.com/pay?to=someone");
  const calls = await apiAnswers(page, {});
  await openScanWithKeys(page);
  await scanPhoto(page);

  await expect(page.getByRole("main").getByRole("alert")).toContainText("This QR is not from the Board's platform.");
  expect(calls).toEqual([]);
});

test("a damaged or cut QR says to use manual entry", async ({ page, baseURL }) => {
  await qrReads(page, `${baseURL}/v/AbC_123#eyJhbGciOi.broken`);
  const calls = await apiAnswers(page, {});
  await openScanWithKeys(page);
  await scanPhoto(page);

  await expect(page.getByRole("main").getByRole("alert")).toContainText("The QR is damaged or cut. Use manual entry.");
  expect(calls).toEqual([]);
});

test("a photo without a QR says how to try again", async ({ page }) => {
  await qrReads(page, undefined);
  await openScanWithKeys(page);
  await scanPhoto(page);

  await expect(page.getByRole("main").getByRole("alert")).toContainText("Could not read the QR. Hold steady, add light, try again.");
});

test("manual entry works as on the first page", async ({ page }) => {
  const calls = await apiAnswers(page, { result: "Invalid", checkedAt: "2026-12-22T04:30:00+00:00" });
  await openScanWithKeys(page);
  await page.getByLabel("Certificate number").fill("DEB-2026-0000001");
  await page.getByLabel("Registration number").first().fill("9999999999");
  await page.getByRole("button", { name: /^Verify/ }).click();

  await expect(page.getByRole("heading", { name: "Invalid" })).toBeVisible();
  expect(calls).toEqual([{ path: "/api/v1/public/verify/number", body: { certificateNo: "DEB-2026-0000001", registrationNo: "9999999999" } }]);
});

test("a QR link opened offline is checked on the phone too", async ({ page }) => {
  await openScanWithKeys(page);
  await offline(page);
  await page.goto(`/v/AbC_123#${signedQr()}`);

  await expect(page.getByRole("heading", { name: "Authentic" })).toBeVisible();
  await expect(page.getByText("You are offline. Revocation not checked. Connect to the internet to check it.")).toBeVisible();
});

test.describe("without internet", () => {
  test.use({ serviceWorkers: "allow" });

  test("the scan page opens again after one visit online", async ({ page, context, browserName }) => {
    test.skip(browserName !== "chromium", "Playwright runs service workers offline reliably only in Chromium");
    await keysServed(page);
    await page.goto("/scan/");
    await page.evaluate(async () => {
      await navigator.serviceWorker.ready;
    });

    await context.setOffline(true);
    await page.reload();

    await expect(page.getByRole("heading", { level: 1, name: "Scan a certificate's QR code" })).toBeVisible();
    await context.setOffline(false);
  });
});
