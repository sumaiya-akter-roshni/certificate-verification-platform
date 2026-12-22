import { expect, test, type Page } from "@playwright/test";
import { fakeStaffApi, ME, OTHER, problem } from "./fake-staff-api";

/** US-13 on the page of one upload: make drafts of the valid rows, follow the import, send the drafts, download the reasons. */

const UPLOAD = "44444444-4444-4444-4444-444444444444";
const PAGE = `/staff/bulk-uploads/?id=${UPLOAD}`;
const ONE = `/bulk-uploads/${UPLOAD}`;

const previewed = {
  id: UPLOAD, fileName: "results.csv", status: "Previewed", totalRows: 3, validRows: 2, invalidRows: 1, importedRows: 0, skippedRows: 0,
  uploadedAt: "2026-12-21T23:30:00+00:00", completedAt: null, uploadedById: ME, uploadedBy: "Demo Issuer",
};
const importing = { ...previewed, status: "Importing" };
const completed = { ...previewed, status: "Completed", importedRows: 2, completedAt: "2026-12-21T23:31:00+00:00" };
const mistakes = { items: [{ rowNumber: 3, column: "GPA", message: "The GPA is from 0.00 to 5.00." }], page: 1, pageSize: 20, totalCount: 1 };
const noRows = { items: [], page: 1, pageSize: 20, totalCount: 0 };
/** The POST calls to the uploads; a renewal of the session is a POST too. */
const uploadPosts = (calls: { method: string; path: string }[]) =>
  calls.filter((call) => call.method === "POST" && call.path.startsWith("/bulk-uploads")).map((call) => call.path);
/** The one line that a screen reader reads out when the import starts or ends. It is on the page from the start, so a change is heard. */
const news = (page: Page) => page.getByRole("main").getByRole("status").and(page.locator(".sr-only"));
const mainAlert = (page: Page) => page.getByRole("main").getByRole("alert");

test("the uploader makes drafts of the valid rows and follows the import to its end", async ({ page }) => {
  const answers = [previewed, { ...importing, importedRows: 0 }, { ...importing, importedRows: 1 }, completed];
  let reads = 0;
  const api = await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: () => ({ json: answers[Math.min(reads++, answers.length - 1)] }),
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/import`]: { status: 202, json: importing },
  });
  await page.goto(PAGE);
  await expect(page.getByRole("cell", { name: "The GPA is from 0.00 to 5.00." })).toBeVisible();
  await expect(news(page)).toHaveText("");

  await page.getByRole("button", { name: "Make 2 drafts" }).click();

  await expect(page.getByRole("region", { name: "Import" })).toBeFocused();
  await expect(page.getByRole("progressbar", { name: "Import progress" })).toBeVisible();
  await expect(page.getByText(/Making drafts: [01] of 2 rows/)).toBeVisible();
  await expect(news(page)).toHaveText("The drafts are being made.");
  await expect(news(page)).toHaveText("2 drafts made.", { timeout: 15_000 });
  await expect(page.getByText("2 drafts made.", { exact: true }).last()).toBeVisible();
  await expect(page.getByRole("progressbar")).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Make 2 drafts" })).toHaveCount(0);
  await expect(page.getByText("Imported", { exact: true })).toBeVisible();
  expect(uploadPosts(api.calls)).toEqual([`${ONE}/import`]);
  // The reasons are loaded when the page opens and once more when the import ends, not at every look at the counts.
  expect(api.calls.filter((call) => call.path.startsWith(`${ONE}/errors?`))).toHaveLength(2);
});

test("a single row is counted as one row while it becomes a draft", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: { ...importing, validRows: 1, invalidRows: 2 } },
    [`GET ${ONE}/errors`]: { json: mistakes },
  });
  await page.goto(PAGE);

  await expect(page.getByText("Making drafts: 0 of 1 row…")).toBeVisible();
  await expect(page.getByRole("progressbar", { name: "Import progress" })).toHaveAttribute("aria-valuetext", "0 of 1 row");
});

test("the page stops asking after three failed looks and asks again on request", async ({ page }) => {
  let isDown = false;
  let reads = 0;
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: () => {
      reads += 1;
      if (reads === 1) {
        return { json: importing };
      }
      return isDown ? problem(503, "unavailable", "The service is busy. Please try again.") : { json: completed };
    },
    [`GET ${ONE}/errors`]: { json: mistakes },
  });
  isDown = true;
  await page.goto(PAGE);

  await expect(mainAlert(page)).toHaveText("The counts could not be loaded: The service is busy. Please try again.", { timeout: 15_000 });
  const looks = reads;
  await page.waitForTimeout(3_500);
  expect(reads).toBe(looks);
  expect(looks).toBe(4);

  isDown = false;
  await page.getByRole("button", { name: "Check again" }).click();
  await expect(page.getByText("2 drafts made.", { exact: true }).last()).toBeVisible({ timeout: 10_000 });
  await expect(mainAlert(page)).toHaveCount(0);
});

test("an import refused because it runs already shows the file as it is now", async ({ page }) => {
  let reads = 0;
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: () => ({ json: reads++ === 0 ? previewed : { ...importing, importedRows: 1 } }),
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/import`]: problem(409, "invalid-status", "This file is being imported already."),
  });
  await page.goto(PAGE);

  await page.getByRole("button", { name: "Make 2 drafts" }).click();

  await expect(mainAlert(page)).toHaveText("This file is being imported already.");
  await expect(page.getByRole("progressbar", { name: "Import progress" })).toBeVisible();
  await expect(page.getByText("Making drafts: 1 of 2 rows…")).toBeVisible();
});

test("the button makes one import, also when it is pressed twice", async ({ page }) => {
  let answer: () => void = () => {};
  const api = await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: previewed },
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/import`]: () => new Promise((resolve) => (answer = () => resolve({ status: 202, json: completed }))),
  });
  await page.goto(PAGE);
  const button = page.getByRole("button", { name: "Make 2 drafts" });

  await button.evaluate((element: HTMLButtonElement) => {
    element.click();
    element.click();
  });
  await expect(page.getByRole("button", { name: "Starting…" })).toBeDisabled();
  answer();

  await expect(page.getByText("2 drafts made.", { exact: true }).last()).toBeVisible();
  expect(uploadPosts(api.calls)).toHaveLength(1);
});

test("a refused import says why and leaves the page as it was", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: previewed },
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/import`]: problem(409, "invalid-status", "This file is being imported already."),
  });
  await page.goto(PAGE);

  await page.getByRole("button", { name: "Make 2 drafts" }).click();

  await expect(mainAlert(page)).toHaveText("This file is being imported already.");
  await expect(page.getByRole("button", { name: "Make 2 drafts" })).toBeEnabled();
});

test("only the person who uploaded a file is offered its import", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: { ...previewed, uploadedById: OTHER, uploadedBy: "Another Issuer" } },
    [`GET ${ONE}/errors`]: { json: mistakes },
  });
  await page.goto(PAGE);

  await expect(page.getByText("Only Another Issuer can make drafts of this file.")).toBeVisible();
  await expect(page.getByRole("button", { name: /Make .* drafts?/ })).toHaveCount(0);
});

test("a file without a valid row offers no import", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: { ...previewed, validRows: 0, invalidRows: 3 } },
    [`GET ${ONE}/errors`]: { json: mistakes },
  });
  await page.goto(PAGE);

  await expect(page.getByRole("cell", { name: "The GPA is from 0.00 to 5.00." })).toBeVisible();
  await expect(page.getByRole("button", { name: /Make/ })).toHaveCount(0);
});

test("the drafts of a finished import are sent for approval together, once", async ({ page }) => {
  let answer: () => void = () => {};
  const api = await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: completed },
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/submit`]: () => new Promise((resolve) => (answer = () => resolve({ json: { submitted: 2 } }))),
  });
  await page.goto(PAGE);
  const button = page.getByRole("button", { name: "Send the drafts for approval" });

  await button.evaluate((element: HTMLButtonElement) => {
    element.click();
    element.click();
  });
  await expect(page.getByRole("button", { name: "Sending…" })).toBeDisabled();
  answer();

  await expect(page.getByRole("region", { name: "Import" })).toBeFocused();
  await expect(page.getByRole("status").filter({ hasText: "2 drafts sent for approval." })).toBeVisible();
  await expect(page.getByRole("link", { name: "See them in the list of certificates" })).toHaveAttribute("href", "/staff/certificates/?status=PendingApproval");
  expect(uploadPosts(api.calls)).toEqual([`${ONE}/submit`]);
});

test("sending says so when every draft was sent already", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: completed },
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/submit`]: { json: { submitted: 0 } },
  });
  await page.goto(PAGE);

  await page.getByRole("button", { name: "Send the drafts for approval" }).click();

  await expect(page.getByText("No draft of this file was left to send.")).toBeVisible();
});

test("the rows that the import skipped are counted and listed with the others", async ({ page }) => {
  const skippedToo = { ...mistakes, items: [...mistakes.items, { rowNumber: 4, column: "RollNo", message: "SSC 2026 roll 123457 already exists." }], totalCount: 2 };
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: { ...completed, importedRows: 1, skippedRows: 1 } },
    [`GET ${ONE}/errors`]: { json: skippedToo },
  });
  await page.goto(PAGE);

  await expect(page.getByText("1 draft made. 1 row was skipped: its reason is below.")).toBeVisible();
  await expect(page.getByRole("link", { name: "Rows with problems (2)" })).toBeVisible();
  await expect(page.getByRole("cell", { name: "SSC 2026 roll 123457 already exists." })).toBeVisible();
  await expect(page.getByText("Drafts made", { exact: true })).toBeVisible();
  await expect(page.getByText("Skipped", { exact: true })).toBeVisible();
});

test("the reasons download as a CSV file named after the upload", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: previewed },
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`GET ${ONE}/errors.csv`]: { body: Buffer.from("\uFEFFRow,Column,Reason\r\n3,\"GPA\",\"The GPA is from 0.00 to 5.00.\"\r\n"), headers: { "content-type": "text/csv" } },
  });
  await page.goto(PAGE);

  const download = page.waitForEvent("download");
  await page.getByRole("button", { name: "Download the reasons (.csv)" }).click();

  expect((await download).suggestedFilename()).toBe("results-errors.csv");
});

test("an import that stopped on an error can be started again", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: { ...previewed, status: "Failed", importedRows: 1 } },
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/import`]: { status: 202, json: completed },
  });
  await page.goto(PAGE);

  await expect(mainAlert(page)).toHaveText("The import stopped on an error. 1 draft made so far is kept; start it again to make the others.");
  await page.getByRole("button", { name: "Start the import again" }).click();

  await expect(page.getByText("2 drafts made.", { exact: true }).last()).toBeVisible();
  expect(uploadPosts(api.calls)).toEqual([`${ONE}/import`]);
});

test("a refused restart keeps saying that the import stopped", async ({ page }) => {
  const failed = { ...previewed, status: "Failed", importedRows: 1 };
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: failed },
    [`GET ${ONE}/errors`]: { json: mistakes },
    [`POST ${ONE}/import`]: problem(409, "invalid-status", "This file was imported already."),
  });
  await page.goto(PAGE);

  await page.getByRole("button", { name: "Start the import again" }).click();

  await expect(mainAlert(page)).toHaveText([
    "This file was imported already.",
    "The import stopped on an error. 1 draft made so far is kept; start it again to make the others.",
  ]);
});

test("after the import the valid rows are drafts, so they are no longer listed here", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    [`GET ${ONE}`]: { json: { ...completed, invalidRows: 0, totalRows: 2 } },
    [`GET ${ONE}/rows`]: { json: noRows },
  });
  await page.goto(PAGE);

  await expect(page.getByText("Every valid row is a draft now.")).toBeVisible();
});

test("the list of uploads shows how many drafts each one made", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    "GET /bulk-uploads": { json: { items: [{ ...completed, importedRows: 1234 }], page: 1, pageSize: 20, totalCount: 1 } },
  });
  await page.goto("/staff/bulk-uploads/");

  await expect(page.getByRole("columnheader", { name: "Drafts" })).toBeVisible();
  await expect(page.getByRole("cell", { name: "1,234" })).toBeVisible();
});
