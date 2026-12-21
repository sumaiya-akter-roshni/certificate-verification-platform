// Next.js 16.5 on Windows writes the data files of a page into folders (__next.staff/login/__PAGE__.txt),
// but the browser asks for one flat name (__next.staff.login.__PAGE__.txt). It gets a 404, and a link that was
// clicked in that moment shows an empty page. On Linux the names are right, and this changes nothing.
import { readdir, rename, rm } from "node:fs/promises";
import { join, relative, sep } from "node:path";

const PREFIX = "__next.";
const root = join(import.meta.dirname, "..", "out");

const foldersIn = async (folder) => (await readdir(folder, { withFileTypes: true })).filter((entry) => entry.isDirectory());

async function flatten(page, dataFolder) {
  const entries = await readdir(dataFolder, { withFileTypes: true, recursive: true });
  for (const entry of entries.filter((item) => item.isFile())) {
    const file = join(entry.parentPath, entry.name);
    await rename(file, join(page, relative(page, file).replaceAll(sep, ".")));
  }
  await rm(dataFolder, { recursive: true });
}

async function visit(page) {
  for (const { name } of await foldersIn(page)) {
    const folder = join(page, name);
    await (name.startsWith(PREFIX) ? flatten(page, folder) : visit(folder));
  }
}

await visit(root);
