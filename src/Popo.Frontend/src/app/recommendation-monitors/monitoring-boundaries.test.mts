import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { dirname, isAbsolute, join, relative, resolve, sep } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import ts from "typescript";

const sourceRoot = fileURLToPath(new URL("../../", import.meta.url));
const appRoot = join(sourceRoot, "app");
const monitorRoute = join(appRoot, "recommendation-monitors");

function isWithin(directory: string, file: string) {
  const path = relative(directory, file);
  return path !== ".." && !path.startsWith(`..${sep}`) && !isAbsolute(path);
}

test("monitor imports stay within the feature or use shared modules", () => {
  const violations: string[] = [];

  for (const entry of readdirSync(sourceRoot, { recursive: true, withFileTypes: true })) {
    if (!entry.isFile() || !/\.[cm]?tsx?$/.test(entry.name)) continue;

    const file = join(entry.parentPath, entry.name);
    const fromMonitor = isWithin(monitorRoute, file);
    const source = readFileSync(file, "utf8");
    const imports = ts.preProcessFile(source, true, true).importedFiles;
    for (const { fileName } of imports) {
      if (!fileName.startsWith(".")) continue;

      const target = resolve(dirname(file), fileName);
      const toMonitor = isWithin(monitorRoute, target);
      const toOtherRoute = isWithin(appRoot, target) && dirname(target) !== appRoot && !toMonitor;
      if ((fromMonitor && toOtherRoute) || (!fromMonitor && toMonitor)) {
        violations.push(`${relative(sourceRoot, file)} → ${fileName}`);
      }
    }
  }

  assert.deepEqual(violations, []);
});
