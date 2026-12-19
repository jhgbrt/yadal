// Builds Net.Code.ADONet.Playground/wwwroot/lib/codemirror/editor.js (one minified ES module) from src/editor.js, and
// LICENSES.txt with the licence of every package in it. The bundle starts with a comment naming each bundled package
// and its version (PlaygroundEditorBundleTests compares them with package.json and package-lock.json). Fails when a
// bundled package isn't MIT-licensed. Run through build.sh, which installs the pinned packages first.
import { build } from "esbuild";
import { mkdirSync, readFileSync, readdirSync, writeFileSync } from "node:fs";
import { dirname, join, relative, sep } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const output = join(here, "..", "..", "Net.Code.ADONet.Playground", "wwwroot", "lib", "codemirror");
const allowedLicences = new Set(["MIT"]);

const result = await build({
  entryPoints: [join(here, "src", "editor.js")],
  bundle: true,
  format: "esm",
  minify: true,
  target: "es2020",
  legalComments: "none",
  metafile: true,
  write: false,
  logLevel: "warning",
});

// The packages whose files esbuild put in the bundle, by their folder under node_modules.
const packages = new Map();
for (const input of Object.keys(result.metafile.inputs)) {
  const parts = input.split(/[\\/]/);
  const at = parts.lastIndexOf("node_modules");
  if (at < 0) continue;
  const name = parts[at + 1].startsWith("@") ? `${parts[at + 1]}/${parts[at + 2]}` : parts[at + 1];
  const folder = join(here, ...parts.slice(0, at + 1), ...name.split("/"));
  if (!packages.has(name)) packages.set(name, folder);
}

const names = [...packages.keys()].sort();
const sections = [];
const failures = [];
for (const name of names) {
  const folder = packages.get(name);
  const manifest = JSON.parse(readFileSync(join(folder, "package.json"), "utf8"));
  const licence = typeof manifest.license === "string" ? manifest.license : manifest.license?.type;
  if (!allowedLicences.has(licence)) failures.push(`${name}@${manifest.version}: ${licence ?? "no licence"}`);
  const file = readdirSync(folder).find(entry => /^licen[cs]e(\.(md|txt))?$/i.test(entry));
  if (!file) {
    failures.push(`${name}@${manifest.version}: no licence file`);
    continue;
  }
  const text = readFileSync(join(folder, file), "utf8").replace(/\r\n?/g, "\n").trim();
  sections.push(`${name}@${manifest.version} (${licence})\n${"-".repeat(name.length + manifest.version.length + licence.length + 4)}\n\n${text}\n`);
  packages.set(name, `${name}@${manifest.version}`);
}

if (failures.length) {
  console.error(`Bundled packages without an allowed licence (${[...allowedLicences].join(", ")}):\n  ${failures.join("\n  ")}`);
  process.exit(1);
}

const banner =
  "/* yadal playground editor: CodeMirror 6, built by tools/playground-editor (see LICENSES.txt).\n" +
  `   packages: ${names.map(name => packages.get(name)).join(" ")} */\n`;
const code = new TextDecoder().decode(result.outputFiles[0].contents);

mkdirSync(output, { recursive: true });
writeFileSync(join(output, "editor.js"), banner + code);
writeFileSync(
  join(output, "LICENSES.txt"),
  "The playground's editor bundle (editor.js) contains these packages, each under the licence below.\n\n" +
    sections.join("\n"));

const size = Buffer.byteLength(banner + code);
console.log(`Wrote ${relative(process.cwd(), join(output, "editor.js")).split(sep).join("/")} (${(size / 1024).toFixed(0)} KB, ${names.length} packages) and LICENSES.txt.`);
