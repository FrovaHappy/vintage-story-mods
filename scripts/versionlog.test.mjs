import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import {runReleaseBump} from "./bump-mods.mjs";

test("closing validates the frozen cycle before committing any pending entries", t => {
  const rootDir = fs.mkdtempSync(path.join(os.tmpdir(), "cycle-"));
  t.after(() => fs.rmSync(rootDir, {recursive:true, force:true}));
  const dir = path.join(rootDir,"mods/seraph-qol");
  fs.mkdirSync(path.join(dir,"changelogs"), {recursive:true});
  fs.writeFileSync(path.join(dir,"modinfo.json"), JSON.stringify({modid:"seraphqol", version:"0.5.4"}));
  const pending = path.join(dir,"changelogs/unreleased.md");
  fs.writeFileSync(pending, "# Unreleased\n## Added\n<!-- change: A; action: add; summary: Short. -->\n- Long.");
  const bump = kind => runReleaseBump({rootDir, modBumps:{seraphqol:kind}}).releases[0];
  const first = bump("major-dev");
  const cycle = path.join(dir, "changelogs/1.0.0/cycle.json");
  const snapshot = fs.readFileSync(cycle,"utf8");
  fs.writeFileSync(cycle, snapshot.replace("Short.", "Broken."));
  assert.throws(() => bump("stable"), /Inconsistent/);
  fs.writeFileSync(cycle, snapshot);
  const stable = bump("stable");
  assert.match(fs.readFileSync(path.join(rootDir, first.notesFile),"utf8"), /- Long\./);
  assert.match(fs.readFileSync(path.join(rootDir, stable.notesFile),"utf8"), /- Short\./);
  assert.equal(JSON.parse(fs.readFileSync(cycle)).status,"closed");
});
