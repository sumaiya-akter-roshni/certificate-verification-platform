// Sends the files of out/ as the API does. Only for the tests.
import { readFile } from "node:fs/promises";
import { createServer } from "node:http";
import { extname, join, normalize } from "node:path";

const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".css": "text/css", ".png": "image/png" };
const root = join(import.meta.dirname, "..", "out");

createServer(async (request, response) => {
  const { pathname } = new URL(request.url, "http://localhost");
  const path = pathname.startsWith("/v/") ? "/v/index.html" : pathname.endsWith("/") ? `${pathname}index.html` : pathname;
  try {
    const file = await readFile(join(root, normalize(path)));
    response.writeHead(200, { "Content-Type": types[extname(path)] ?? "text/plain" }).end(file);
  } catch {
    response.writeHead(404, { "Content-Type": types[".html"] }).end(await readFile(join(root, "404.html")));
  }
}).listen(Number(process.argv[2]), "localhost");
