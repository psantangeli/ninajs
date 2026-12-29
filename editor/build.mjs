// Bundles the editor page into ../plugin/editor. Only JavaScript support is included.
import { build } from "esbuild";
import { cpSync, rmSync } from "node:fs";
const out = "../plugin/editor", m = "node_modules/monaco-editor/";
rmSync(out, { recursive: true, force: true });
const common = { bundle: true, minify: true, outdir: out, target: "chrome120", loader: { ".ttf": "file" }, assetNames: "[name]", legalComments: "none", logLevel: "warning" };
await build({ ...common, entryPoints: { editor: "editor.js" }, format: "iife" });
await build({ ...common, entryPoints: { "editor.worker": m + "esm/vs/editor/editor.worker.js", "ts.worker": m + "esm/vs/language/typescript/ts.worker.js" }, format: "iife" });
cpSync("index.html", out + "/index.html"); cpSync("../plugin/acorn-LICENSE.txt", out + "/acorn-LICENSE.txt"); cpSync(m + "LICENSE", out + "/monaco-LICENSE.txt"); cpSync(m + "ThirdPartyNotices.txt", out + "/monaco-ThirdPartyNotices.txt");
