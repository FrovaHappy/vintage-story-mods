import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { prepareAssets, verifyAssets, recoverRelease, publishRelease } from "./release-assets.mjs";

test("recover by tag, verify all files, reject tampering and ambiguous packages", t => {
  const root = fs.mkdtempSync(path.join(os.tmpdir(),"release-"));
  t.after(() => fs.rmSync(root, {recursive:true,force:true}));
  const write = (name, value) => {
    const file = path.join(root,name);
    fs.mkdirSync(path.dirname(file), {recursive:true});
    fs.writeFileSync(file,value);
  };
  const tag = "seraphqol-v1.0.0-dev.0";
  write("mods/seraph-qol/modinfo.json", '{"modid":"seraphqol","version":"1.0.0-dev.0"}');
  write("mods/seraph-qol/publisher/description.html", "Description");
  write("mods/seraph-qol/changelogs/1.0.0/v1.0.0-dev.0.md","# Release v1.0.0-dev.0 (2026-01-01)\n\n## Added\n- Example");
  write("dist/seraphqol.zip","zip");
  assert.throws(() => recoverRelease(root,"seraphqol-v1.0.0"));
  const release = recoverRelease(root,tag);
  const dir = prepareAssets(root,release);
  assert.equal(verifyAssets(dir,release).zipName,`${tag}.zip`);
  const calls = [];
  const gh = (...args) => calls.push(args);
  publishRelease(release,dir,false,gh);
  assert.equal(calls.length,0);
  publishRelease(release,dir,true,gh);
  assert.deepEqual(calls.map(args => args[1]),["upload","edit"]);
  assert.ok(calls[1].includes("--draft=false"));
  publishRelease(release,dir,undefined,gh);
  assert.ok(calls[2].includes("--prerelease"));
  fs.writeFileSync(path.join(dir,"seraphqol.zip"),"legacy");
  assert.throws(() => verifyAssets(dir,release),/ZIP/);
  fs.rmSync(path.join(dir,"seraphqol.zip"));
  fs.appendFileSync(path.join(dir,`${tag}.zip`),"altered");
  assert.throws(() => verifyAssets(dir,release),/checksum/);
});
