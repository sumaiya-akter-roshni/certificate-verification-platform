import { expect, test, type Page } from "@playwright/test";
import { fakeStaffApi, problem, type Call } from "./fake-staff-api";

const PAGE = "/staff/bulk-uploads/";
const UPLOAD = "44444444-4444-4444-4444-444444444444";
const CSV = "ExamType,ExamYear,EIIN,RollNo\nSSC,2026,100001,123456\n";

const summary = {
  id: UPLOAD, fileName: "results.csv", status: "Previewed", totalRows: 2, validRows: 1, invalidRows: 1, importedRows: 0,
  uploadedAt: "2026-12-21T23:30:00+00:00", uploadedBy: "Demo Issuer",
};
const mistakes = { items: [{ rowNumber: 3, column: "GPA", message: "The GPA is from 0.00 to 5.00." }], page: 1, pageSize: 20, totalCount: 1 };
const rows = {
  items: [{
    rowNumber: 2, exam: "SSC 2026", eiin: "100001", institution: "Sample School", rollNo: "123456", registrationNo: "9876543210",
    studentGroup: "BusinessStudies", gpa: 4.5, studentName: "Example <b>Student</b>", fatherName: "Example Father", motherName: "Example Mother",
    dateOfBirth: "2009-05-14",
  }],
  page: 1, pageSize: 20, totalCount: 1,
};
const empty = { items: [], page: 1, pageSize: 20, totalCount: 0 };

const chooseFile = (page: Page, name: string, buffer: Buffer, mimeType = "text/csv") =>
  page.getByLabel("File to check").setInputFiles({ name, mimeType, buffer });

test("an Issuer uploads a file, then sees the problems and the valid rows", async ({ page }) => {
  let sent: Call | undefined;
  const api = await fakeStaffApi(page, ["Issuer"], {
    "GET /bulk-uploads": { json: empty },
    "POST /bulk-uploads": (call) => {
      sent = call;
      return { status: 201, json: summary };
    },
    [`GET /bulk-uploads/${UPLOAD}`]: { json: summary },
    [`GET /bulk-uploads/${UPLOAD}/errors`]: { json: mistakes },
    [`GET /bulk-uploads/${UPLOAD}/rows`]: { json: rows },
  });
  await page.goto(PAGE);
  await expect(page.getByRole("heading", { name: "Bulk upload", level: 1 })).toBeVisible();
  await expect(page.getByText("No files uploaded yet.")).toBeVisible();

  await chooseFile(page, "results.csv", Buffer.from(CSV));
  await page.getByRole("button", { name: "Check the file" }).click();

  await expect(page).toHaveURL(`${PAGE}?id=${UPLOAD}`);
  expect(sent?.path).toBe("/bulk-uploads?fileName=results.csv");
  expect(sent?.headers["content-type"]).toBe("text/csv");
  expect(sent?.body).toBe(CSV);
  await expect(page.getByRole("heading", { name: "results.csv", level: 1 })).toBeVisible();
  await expect(page.getByText("Uploaded by Demo Issuer on 22 Dec 2026, 05:30")).toBeVisible();
  await expect(page.getByText("Checked", { exact: true })).toBeVisible();
  await expect(page.getByRole("cell", { name: "The GPA is from 0.00 to 5.00." })).toBeVisible();
  await expect(page.getByRole("cell", { name: "GPA", exact: true })).toBeVisible();

  await page.getByRole("link", { name: "Valid rows (1)" }).click();
  await expect(page).toHaveURL(`${PAGE}?id=${UPLOAD}&show=rows`);
  await expect(page.getByRole("cell", { name: "Example <b>Student</b>" })).toBeVisible();
  await expect(page.getByRole("cell", { name: "Business Studies" })).toBeVisible();
  await expect(page.getByRole("cell", { name: "Sample School (100001)" })).toBeVisible();
  expect(api.calls.map((call) => call.path).filter((path) => path.startsWith(`/bulk-uploads/${UPLOAD}/`))).toEqual([
    `/bulk-uploads/${UPLOAD}/errors?page=1&pageSize=20`, `/bulk-uploads/${UPLOAD}/rows?page=1&pageSize=20`,
  ]);
});

test("an Excel workbook is sent as it is, with its own type", async ({ page }) => {
  let sent: Call | undefined;
  await fakeStaffApi(page, ["SuperAdmin"], {
    "GET /bulk-uploads": { json: empty },
    "POST /bulk-uploads": (call) => {
      sent = call;
      return { status: 201, json: { ...summary, fileName: "results 2026.xlsx", invalidRows: 0, validRows: 2 } };
    },
    [`GET /bulk-uploads/${UPLOAD}`]: { json: { ...summary, fileName: "results 2026.xlsx", invalidRows: 0, validRows: 2 } },
    [`GET /bulk-uploads/${UPLOAD}/rows`]: { json: rows },
  });
  await page.goto(PAGE);
  await chooseFile(page, "results 2026.xlsx", Buffer.from("PK\u0003\u0004"), "application/octet-stream");
  await page.getByRole("button", { name: "Check the file" }).click();

  await expect(page.getByRole("heading", { name: "results 2026.xlsx", level: 1 })).toBeVisible();
  expect(sent?.path).toBe("/bulk-uploads?fileName=results+2026.xlsx"); // ASP.NET reads + in a query as a space
  expect(sent?.headers["content-type"]).toBe("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
  // Every row is valid: the valid rows are shown first, and there is no list of problems.
  await expect(page.getByText("No problems: every row can become a draft.")).toBeVisible();
  await expect(page.getByRole("cell", { name: "123456" })).toBeVisible();
});

test("a file the API refuses says why, and the file can be changed", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], {
    "GET /bulk-uploads": { json: empty },
    "POST /bulk-uploads": problem(422, "validation", "Some fields are wrong.", { file: ["The file has no column GPA."] }),
  });
  await page.goto(PAGE);
  await chooseFile(page, "results.csv", Buffer.from(CSV));
  await page.getByRole("button", { name: "Check the file" }).click();

  await expect(page.getByText("The file has no column GPA.")).toBeVisible();
  await expect(page.getByLabel("File to check")).toHaveAttribute("aria-invalid", "true");
  await expect(page.getByLabel("File to check")).toBeFocused();
  await expect(page).toHaveURL(PAGE);

  await chooseFile(page, "fixed.csv", Buffer.from(CSV));
  await expect(page.getByText("The file has no column GPA.")).toHaveCount(0);
  expect(api.calls.filter((call) => call.path.startsWith("/bulk-uploads?fileName="))).toHaveLength(1);
});

test("a busy server or the hourly limit says why", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    "GET /bulk-uploads": { json: empty },
    "POST /bulk-uploads": problem(429, "too-many-uploads", "You uploaded 30 files in the last hour. Try again later."),
  });
  await page.goto(PAGE);
  await chooseFile(page, "results.csv", Buffer.from(CSV));
  await page.getByRole("button", { name: "Check the file" }).click();
  await expect(page.getByText("You uploaded 30 files in the last hour. Try again later.")).toBeVisible();
});

test("the page checks the file before it sends it", async ({ page }) => {
  const api = await fakeStaffApi(page, ["Issuer"], { "GET /bulk-uploads": { json: empty } });
  await page.goto(PAGE);

  await page.getByRole("button", { name: "Check the file" }).click();
  await expect(page.getByText("Choose an .xlsx or .csv file.")).toBeVisible();

  await chooseFile(page, "results.pdf", Buffer.from("%PDF"), "application/pdf");
  await page.getByRole("button", { name: "Check the file" }).click();
  await expect(page.getByText("Choose an .xlsx or .csv file.")).toBeVisible();

  await chooseFile(page, "huge.csv", Buffer.alloc(10 * 1024 * 1024 + 1, "a"));
  await page.getByRole("button", { name: "Check the file" }).click();
  await expect(page.getByText("The file is larger than 10 MB. Split it into smaller files.")).toBeVisible();

  expect(api.calls.filter((call) => call.path.startsWith("/bulk-uploads?fileName="))).toHaveLength(0);
});

test("a file can be dropped on the page", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], { "GET /bulk-uploads": { json: empty } });
  await page.goto(PAGE);
  const drop = await page.evaluateHandle(() => {
    const data = new DataTransfer();
    data.items.add(new File(["ExamType\n"], "dropped.csv", { type: "text/csv" }));
    return data;
  });
  await page.getByText("Drop the file here, or choose it").dispatchEvent("drop", { dataTransfer: drop });
  await expect(page.getByText("dropped.csv", { exact: true })).toBeVisible();
});

test("the list shows the uploads, newest first, and leads to each one", async ({ page }) => {
  const older = { ...summary, id: "55555555-5555-5555-5555-555555555555", fileName: "older.xlsx", uploadedAt: "2026-12-20T10:00:00+00:00", uploadedBy: null };
  await fakeStaffApi(page, ["Issuer"], {
    "GET /bulk-uploads": { json: { items: [summary, older], page: 1, pageSize: 20, totalCount: 2 } },
    [`GET /bulk-uploads/${UPLOAD}`]: { json: summary },
    [`GET /bulk-uploads/${UPLOAD}/errors`]: { json: mistakes },
  });
  await page.goto(PAGE);
  const table = page.getByRole("region", { name: "Uploads" });
  await expect(table.getByRole("row")).toHaveCount(3);
  await expect(table.getByRole("row").nth(2)).toContainText("No account");
  await table.getByRole("link", { name: "results.csv" }).click();
  await expect(page).toHaveURL(`${PAGE}?id=${UPLOAD}`);
  await page.getByRole("link", { name: "All uploads" }).click();
  await expect(page).toHaveURL(PAGE);
});

test("an upload that does not exist says so", async ({ page }) => {
  await fakeStaffApi(page, ["Issuer"], {
    "GET /bulk-uploads/66666666-6666-6666-6666-666666666666": problem(404, "not-found", "This upload does not exist."),
  });
  await page.goto(`${PAGE}?id=66666666-6666-6666-6666-666666666666`);
  await expect(page.getByRole("heading", { name: "This upload does not exist" })).toBeVisible();
});

test("only an Issuer can use the page", async ({ page }) => {
  await fakeStaffApi(page, ["Approver"]);
  await page.goto(PAGE);
  await expect(page.getByRole("heading", { name: "You cannot use this page" })).toBeVisible();
  await expect(page.getByRole("link", { name: "Bulk upload" })).toHaveCount(0);
});
