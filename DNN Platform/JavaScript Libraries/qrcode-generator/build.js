// Copies the library from its npm package, and sets its version in the manifest.
import { copyFileSync, readFileSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import { dirname, join } from "node:path";

const script = createRequire(import.meta.url).resolve("qrcode-generator");
const { version } = JSON.parse(readFileSync(join(dirname(script), "..", "package.json"), "utf8"));
const dnnVersion = version.split(".").map((part) => part.padStart(2, "0")).join(".");

copyFileSync(script, "qrcode.js");

const manifest = readFileSync("qrcode-generator.dnn", "utf8");
writeFileSync(
    "qrcode-generator.dnn",
    manifest
        .replace(/(type="JavaScript_Library" version=")[^"]+/, `$1${dnnVersion}`)
        .replace(/(\/qrcode-generator\/)[^/]+/, `$1${version}`)
);
