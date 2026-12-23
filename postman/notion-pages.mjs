// Writes the API documentation for Notion (assignment point R3) into docs/notion/: one Markdown page for each folder of
// the Postman collection, and an overview with the general rules of docs/05_API_Design.md. Every request, body,
// example answer and check comes from the collection itself, so the pages say what Postman really sends and tests.
// Run it again after changing the collection or document 05:  node postman/notion-pages.mjs
import { mkdir, readFile, readdir, rm, writeFile } from "node:fs/promises";
import { join } from "node:path";

const root = join(import.meta.dirname, "..");
const out = join(root, "docs", "notion");
const collection = JSON.parse(await readFile(join(root, "postman", "CertVerify.postman_collection.json"), "utf8"));
const design = await readFile(join(root, "docs", "05_API_Design.md"), "utf8");

const ROLES = { adminToken: "Super Admin", issuerToken: "Issuer", approverToken: "Approver", auditorToken: "Auditor" };
const fence = "```";

/** A section of document 05, without its heading. Links to files of the repository become plain text: Notion cannot open them. */
function designSection(number) {
  const start = design.indexOf(`\n## ${number}. `);
  const length = design.slice(start + 1).search(/\n(---|## )/); // up to the next line across the page, or the next heading
  if (start < 0 || length < 0) {
    throw new Error(`docs/05_API_Design.md has no section ${number}.`);
  }
  return design
    .slice(design.indexOf("\n", start + 1) + 1, start + 1 + length)
    .replace(/\[([^\]]+)\]\((?!https?:)[^)]*\)/g, "$1")
    .trim();
}

const pathOf = (request) => (typeof request.url === "string" ? request.url : request.url.raw).replace("{{baseUrl}}", "");

function login(request) {
  if (request.auth?.type === "noauth") {
    return "No login";
  }
  const variable = request.auth?.bearer?.find((entry) => entry.key === "token")?.value.replace(/[{}]/g, "");
  return `\`Authorization: Bearer <access token>\`${ROLES[variable] ? ` of a staff member with the role **${ROLES[variable]}**` : ""}`;
}

function json(text) {
  try {
    return JSON.stringify(JSON.parse(text), null, 2);
  } catch {
    return text; // a body with a {{variable}} that is not a string, or not JSON at all
  }
}

const checksOf = (item) =>
  (item.event ?? [])
    .filter((event) => event.listen === "test")
    .flatMap((event) => Array.from(event.script.exec.join("\n").matchAll(/pm\.test\((['"`])(.+?)\1/g), (match) => match[2]));

function requestPage(item) {
  const { request } = item;
  const lines = [`## ${item.name}`, "", `${fence}http`, `${request.method} ${pathOf(request)}`, fence, "", `**Login:** ${login(request)}`, ""];
  if (request.description) {
    lines.push(request.description.trim(), "");
  }
  const headers = (request.header ?? []).filter((header) => header.key !== "Content-Type");
  if (headers.length > 0) {
    lines.push("**Headers:** " + headers.map((header) => `\`${header.key}: ${header.value}\``).join(", "), "");
  }
  if (request.body?.mode === "raw" && request.body.raw.trim()) {
    lines.push("**Request body**", "", `${fence}json`, json(request.body.raw), fence, "");
  } else if (request.body?.mode === "formdata") {
    lines.push("**Request body:** `multipart/form-data`: " + request.body.formdata.map((field) => `\`${field.key}\` (${field.type})`).join(", "), "");
  }
  for (const example of item.response ?? []) {
    lines.push(`**Example answer:** ${example.code} ${example.status}`, "");
    if (example.body?.trim()) {
      lines.push(`${fence}json`, json(example.body), fence, "");
    }
  }
  const checks = checksOf(item);
  if (checks.length > 0) {
    lines.push("**What the Postman test checks**", "", ...checks.map((check) => `- ${check}`), "");
  }
  return lines.join("\n");
}

const slug = (index, name) => `${String(index + 1).padStart(2, "0")}-${name.replace(/^\d+\.\s*/, "").toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "")}.md`;

await mkdir(out, { recursive: true });
for (const name of await readdir(out)) {
  if (name !== "README.md") {
    await rm(join(out, name));
  }
}

const folders = collection.item;
const rows = [];
for (const [index, folder] of folders.entries()) {
  const page = [`# ${folder.name}`, "", folder.description?.trim() ?? "", "", ...folder.item.map(requestPage)].join("\n");
  await writeFile(join(out, slug(index, folder.name)), `${page.trimEnd()}\n`);
  for (const item of folder.item) {
    rows.push(`| ${folder.name} | ${item.request.method} | \`${pathOf(item.request).split("?")[0]}\` | ${item.name} |`);
  }
}

const overview = [
  "# CertVerify API",
  "",
  "The REST API of the Secure Digital Certificate Verification Platform of the Dhaka Education Board: staff log in to issue, approve and revoke certificates; anyone can verify one without login.",
  "",
  "- **Live:** the API runs on Render (`deb-certverify-api.onrender.com`), and the website on Vercel (`certificate-verification-iota.vercel.app`) passes its calls on.",
  "- **Swagger:** every endpoint, field and error, with examples to try: https://deb-certverify-api.onrender.com/swagger. It is also at `/swagger` when the API runs on your own computer, and in the file `docs/openapi.json` of the repository.",
  "- **Postman:** `postman/CertVerify.postman_collection.json` in the repository. Each page below is one folder of it, with the request, an example answer and what its test checks.",
  "",
  "Values in `{{…}}` are Postman variables. `{{baseUrl}}` is the address of the API.",
  "",
  "## General rules",
  "",
  designSection(1),
  "",
  "## Status codes",
  "",
  designSection(5),
  "",
  "## Error format",
  "",
  designSection(6),
  "",
  "## Every request",
  "",
  "| Page | Method | Path | What it does |",
  "|---|---|---|---|",
  ...rows,
  "",
].join("\n");
await writeFile(join(out, "00-overview.md"), overview);
console.log(`docs/notion: an overview and ${folders.length} pages, ${rows.length} requests.`);
