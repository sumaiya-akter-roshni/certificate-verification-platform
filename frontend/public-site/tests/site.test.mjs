// Runs the built site ("npm run build" first) against a stand-in for the API and checks what a browser gets.
import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createServer } from "node:http";
import { after, before, beforeEach, test } from "node:test";
import { fileURLToPath } from "node:url";

const certificate = {
  certificateNo: "DEB-2026-0000001", studentName: "Example <b>Student</b>", exam: "SSC", year: 2026, group: "BusinessStudies",
  institute: "Sample School", eiin: "100001", gpa: 5, issuedAt: "2026-03-09",
};
const checkedAt = "2026-12-21T19:30:00+00:00";
const authentic = { status: 200, body: { result: "Authentic", checkedAt, certificate, keyId: "deb-2026-12" } };

let answer;
let calls;
let site;
let base;
const api = createServer(async (request, response) => {
  let body = "";
  for await (const chunk of request) body += chunk;
  calls.push({ method: request.method, url: request.url, visitor: request.headers["x-forwarded-for"], body });
  response.writeHead(answer.status, { "Content-Type": "application/json" }).end(JSON.stringify(answer.body));
});

before(async () => {
  await once(api.listen(0, "127.0.0.1"), "listening");
  const port = await freePort();
  base = `http://localhost:${port}`;
  site = spawn(process.execPath, ["server.js"], {
    cwd: fileURLToPath(new URL("../.next/standalone", import.meta.url)),
    env: { ...process.env, NODE_ENV: "production", PORT: String(port), HOSTNAME: "127.0.0.1", API_BASE_URL: `http://127.0.0.1:${api.address().port}` },
    stdio: "ignore",
  });
  for (let i = 0; i < 100; i++) {
    if (await fetch(`${base}/icon.png`).then(() => true, () => false)) return;
    await new Promise((resolve) => setTimeout(resolve, 100));
  }
  throw new Error("The site did not start.");
});
after(() => {
  site?.kill();
  api.close();
});
beforeEach(() => {
  answer = authentic;
  calls = [];
});

async function freePort() {
  const probe = createServer();
  await once(probe.listen(0, "127.0.0.1"), "listening");
  const { port } = probe.address();
  probe.close();
  return port;
}

const open = (path, init) => fetch(base + path, { redirect: "manual", ...init });
const page = async (path, init) => (await open(path, init)).text();
// Without scripts and tags: the data Next.js embeds for the browser is not what a visitor reads.
const text = (html) => html.replace(/<script[\s\S]*?<\/script>/g, "").replace(/<[^>]+>/g, " ").replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/\s+/g, " ");

test("a QR link shows the certificate, and asks the API once", async () => {
  const html = await page("/v/AbC_123-xyz0");
  const shown = text(html);

  for (const part of ["Authentic", "DEB-2026-0000001", "SSC 2026 · Business Studies", "Sample School (EIIN 100001)", "5.00", "9 Mar 2026", "deb-2026-12"]) {
    assert.ok(shown.includes(part), part);
  }
  assert.match(shown, /22 Dec 2026, 01:30 \(Dhaka time\)/);
  assert.ok(!html.includes("<b>Student</b>"), "names are shown as text, not as HTML");
  assert.deepEqual(calls.map((c) => c.url), ["/api/v1/public/verify/AbC_123-xyz0"]);
});

for (const [result, extra, words] of [
  ["Revoked", { certificate, revokedAt: "2026-04-01" }, ["no longer valid", "Revoked on", "1 Apr 2026"]],
  ["Tampered", {}, ["Do not accept it"]],
  ["Invalid", {}, ["No certificate of Dhaka Education Board", "Check that the QR code or link is complete."]],
]) {
  test(`${result} has its own message`, async () => {
    answer = { status: 200, body: { result, checkedAt, ...extra } };
    const shown = text(await page("/v/AbC"));
    for (const word of [result, ...words]) assert.ok(shown.includes(word), word);
  });
}

test("a certificate number is checked from the address", async () => {
  assert.ok(text(await page("/verify?certificateNo=DEB-2026-0000001%20")).includes("Authentic"));
  assert.equal(calls[0].url, "/api/v1/public/verify?certificateNo=DEB-2026-0000001");
});

test("the exam form works without JavaScript and keeps the registration number out of addresses and the page", async () => {
  const form = await page("/verify?by=roll");
  const body = new FormData();
  for (const [input] of form.matchAll(/<input type="hidden"[^>]*>/g)) {
    const value = (/value="([^"]*)"/.exec(input)?.[1] ?? "").replaceAll("&quot;", '"').replaceAll("&amp;", "&");
    body.set(/name="([^"]*)"/.exec(input)[1], value);
  }
  for (const [name, value] of Object.entries({ examType: "HSC", year: "2026", rollNo: "104520", registrationNo: "9988776655" })) body.set(name, value);

  const html = await page("/verify?by=roll", { method: "POST", body, headers: { Origin: base } });

  assert.ok(text(html).includes("Authentic"));
  assert.ok(!html.includes("9988776655"));
  assert.equal(calls[0].method, "POST");
  assert.equal(calls[0].url, "/api/v1/public/verify/search");
  assert.deepEqual(JSON.parse(calls[0].body), { examType: "HSC", year: 2026, rollNo: "104520", registrationNo: "9988776655" });
});

test("a form sent from another website is refused", async () => {
  const form = await page("/verify?by=roll");
  const body = new FormData();
  for (const [input] of form.matchAll(/<input type="hidden"[^>]*>/g)) {
    body.set(/name="([^"]*)"/.exec(input)[1], (/value="([^"]*)"/.exec(input)?.[1] ?? "").replaceAll("&quot;", '"'));
  }
  body.set("rollNo", "1");

  const response = await open("/verify?by=roll", { method: "POST", body, headers: { Origin: "https://evil.example" } });

  assert.ok(response.status >= 400);
  assert.equal(calls.length, 0);
});

test("too many checks", async () => {
  answer = { status: 429, body: {} };
  assert.ok(text(await page("/v/AbC")).includes("Wait a minute and try again"));
});

test("the API gets the address that our own proxy wrote, not one the visitor made up", async () => {
  await page("/v/AbC", { headers: { "X-Forwarded-For": "1.2.3.4, 198.51.100.7" } });
  assert.equal(calls[0].visitor, "198.51.100.7");
});

test("an error page shows no internal detail", async () => {
  answer = { status: 500, body: { detail: "secret-internal-detail" } };
  const response = await open("/v/AbC");
  const html = await response.text();

  assert.equal(response.status, 500);
  assert.ok(response.headers.has("content-security-policy"));
  for (const word of ["secret-internal-detail", "The API answered", "127.0.0.1"]) assert.ok(!html.includes(word), word);
});

test("every page has the security headers, and a new nonce on every script", async () => {
  const seen = new Set();
  for (const path of ["/verify", "/verify?by=roll", "/v/AbC", "/no-such-page"]) {
    const response = await open(path, { headers: { "X-Forwarded-Proto": "https", Host: "verify.example" } });
    const policy = response.headers.get("content-security-policy");
    const nonce = /script-src 'self' 'nonce-([^']+)';/.exec(policy)?.[1];
    const html = await response.text();

    assert.ok(nonce, path);
    assert.ok(!seen.has(nonce), "a nonce is used once");
    seen.add(nonce);
    assert.doesNotMatch(policy, /unsafe/);
    for (const [script] of html.matchAll(/<script[^>]*>/g)) assert.ok(script.includes(`nonce="${nonce}"`), `${path}: ${script}`);
    assert.doesNotMatch(html, /<[a-z][^>]*\sstyle=/, `${path}: the policy blocks inline styles`);
    assert.equal(response.headers.get("x-frame-options"), "DENY");
    assert.equal(response.headers.get("x-content-type-options"), "nosniff");
    assert.equal(response.headers.get("referrer-policy"), "no-referrer");
    assert.equal(response.headers.get("x-powered-by"), null);
    assert.match(response.headers.get("cache-control"), /no-store/);
  }
});

test("an unknown address is 404", async () => {
  const response = await open("/no-such-page");
  assert.equal(response.status, 404);
  assert.ok(text(await response.text()).includes("Page not found"));
});
