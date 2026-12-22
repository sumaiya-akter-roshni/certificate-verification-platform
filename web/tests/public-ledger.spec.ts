import { expect, test, type Page } from "@playwright/test";

/** US-26: anyone can see each finished day's Merkle root, and keep a copy to compare later. */
const day = (d: string, count: number, first: number, hex: string) => ({
  day: d, rootHash: hex.repeat(64 / hex.length), firstSequence: first, lastSequence: first + count - 1, entryCount: count,
});
const page1 = [day("2026-12-21", 3, 9, "ab"), day("2026-12-20", 8, 1, "0f")];
const page2 = [day("2026-12-19", 1, 1, "c4")];

async function roots(page: Page, pages: (typeof page1)[], status = 200) {
  const calls: string[] = [];
  await page.route("**/api/v1/public/ledger/roots**", async (route) => {
    const url = new URL(route.request().url());
    calls.push(url.pathname + url.search);
    const n = Number(url.searchParams.get("page") ?? "1");
    const size = Number(url.searchParams.get("pageSize") ?? "20");
    const all = pages.flat();
    const items = all.slice((n - 1) * size, n * size);
    await route.fulfill({ status, json: status === 200 ? { items, page: n, pageSize: size, totalCount: all.length } : { title: "Down" } });
  });
  return calls;
}

test("lists each finished day with its events and full Merkle root, newest first", async ({ page }) => {
  await roots(page, [page1]);
  await page.goto("/ledger/");

  await expect(page.getByRole("heading", { level: 1, name: "Daily ledger roots" })).toBeVisible();
  const rows = page.getByRole("row");
  await expect(rows).toHaveCount(3);
  await expect(rows.nth(1)).toContainText("21 Dec 2026");
  await expect(rows.nth(1)).toContainText("3");
  await expect(rows.nth(1)).toContainText("ab".repeat(32));
  await expect(rows.nth(2)).toContainText("20 Dec 2026");
  await expect(page).toHaveTitle(/^Daily ledger roots/);
});

test("links to the public keys and is reached from the site menu", async ({ page }) => {
  await roots(page, [page1]);
  await page.goto("/");
  await page.getByRole("banner").getByRole("link", { name: "Ledger roots" }).click();

  await expect(page).toHaveURL(/\/ledger\/$/);
  await expect(page.getByRole("link", { name: "Public keys (JSON)" })).toHaveAttribute("href", "/.well-known/certificate-keys");
});

test("older days are on the next page", async ({ page }) => {
  const calls = await roots(page, [page1, page2]);
  await page.goto("/ledger/?page=1&size=2");
  await page.route("**/api/v1/public/ledger/roots**", async (route) => route.fallback());

  await expect(page.getByRole("row")).toHaveCount(3);
  await page.getByRole("link", { name: "Older days" }).click();

  await expect(page.getByRole("row")).toHaveCount(2);
  await expect(page.getByRole("row").nth(1)).toContainText("19 Dec 2026");
  expect(calls).toEqual(["/api/v1/public/ledger/roots?page=1&pageSize=2", "/api/v1/public/ledger/roots?page=2&pageSize=2"]);
});

test("Download all (CSV) saves every day, from every page", async ({ page }) => {
  await roots(page, [page1, page2]);
  await page.goto("/ledger/");

  const download = page.waitForEvent("download");
  await page.getByRole("button", { name: "Download all (CSV)" }).click();
  const file = await download;

  expect(file.suggestedFilename()).toBe("ledger-roots.csv");
  const text = (await (await file.createReadStream()).toArray()).join("");
  expect(text.trim().split("\n")).toEqual([
    "date,events,merkle_root,first_sequence,last_sequence",
    `2026-12-21,3,${"ab".repeat(32)},9,11`,
    `2026-12-20,8,${"0f".repeat(32)},1,8`,
    `2026-12-19,1,${"c4".repeat(32)},1,1`,
  ]);
});

test("says so when no day is finished yet", async ({ page }) => {
  await roots(page, []);
  await page.goto("/ledger/");

  await expect(page.getByText("No day has been finished yet.")).toBeVisible();
  await expect(page.getByRole("button", { name: "Download all (CSV)" })).toHaveCount(0);
});

test("says so when the list cannot be loaded", async ({ page }) => {
  await roots(page, [page1], 503);
  await page.goto("/ledger/");

  await expect(page.getByRole("main").getByRole("alert")).toContainText("The list could not be loaded");
});
