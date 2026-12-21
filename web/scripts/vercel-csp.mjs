// On Vercel no server of ours sends the pages, so each stored page carries its own Content-Security-Policy.
// The policy is the one of ContentPolicies.StaticPage in src/CertVerify.WebDefaults. A <meta> tag cannot say
// "frame-ancestors"; vercel.json sends that part as a header.
import { createHash } from "node:crypto";
import { glob, readFile, writeFile } from "node:fs/promises";
import { join } from "node:path";

const out = join(import.meta.dirname, "..", "out");
const inlineScript = /<script(?![^>]*\ssrc=)[^>]*>(.*?)<\/script>/gis;
let count = 0;

for await (const name of glob("**/*.html", { cwd: out })) {
  const file = join(out, name);
  const html = await readFile(file, "utf8");
  if (!html.includes("<head>") || html.includes("http-equiv=\"Content-Security-Policy\"")) {
    throw new Error(`${name}: no <head>, or it has a policy already.`);
  }
  const hashes = new Set(Array.from(html.matchAll(inlineScript), ([, script]) => `'sha256-${createHash("sha256").update(script).digest("base64")}'`));
  const policy = ["default-src 'self'", ["script-src 'self'", ...hashes].join(" "), "img-src 'self' data:", "object-src 'none'", "base-uri 'self'", "form-action 'self'"].join("; ");
  await writeFile(file, html.replace("<head>", () => `<head><meta http-equiv="Content-Security-Policy" content="${policy}"/>`));
  count += 1;
}
if (count === 0) {
  throw new Error("There are no pages in out/. Run the build first.");
}
console.log(`Content-Security-Policy written into ${count} pages.`);
