import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { bumpSemVer, runReleaseBump } from "./bump-mods.mjs";

function createTempRepoFixture() {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "vs-mods-release-"));
  const mods = [
    {
      dir: "mods/comerciantes",
      modinfo: {
        type: "code",
        modid: "tradersoverhaul",
        name: "Traders Overhaul",
        version: "0.1.0",
        dependencies: { game: "1.22.0", survival: "1.22.0" }
      },
      unreleased: "# Unreleased\n## Added\n<!-- change: TO-001; action: add -->\n- Trading.\n",
      metadata: "# Publisher Metadata\n- **Versión actual:** `0.1.0`\n"
    },
    {
      dir: "mods/seraph-qol",
      modinfo: {
        type: "code",
        modid: "seraphqol",
        name: "Seraph QoL",
        version: "0.1.0",
        dependencies: { game: "1.22.0", survival: "1.22.0" }
      },
      unreleased: "# Unreleased\n\n### Added\n<!-- change: SQ-001; action: add -->\n- **Inventory selector hatching (`InventoryButtonsComposer`)**: Diagonal hatch on inactive slots.\n",
      metadata: "# Publisher Metadata\n- **Versión actual:** `0.1.0`\n"
    }
  ];

  for (const mod of mods) {
    const modDir = path.join(root, mod.dir);
    fs.mkdirSync(path.join(modDir, "changelogs"), { recursive: true });
    fs.mkdirSync(path.join(modDir, "publisher"), { recursive: true });
    fs.writeFileSync(path.join(modDir, "modinfo.json"), JSON.stringify(mod.modinfo, null, 2) + "\n");
    fs.writeFileSync(path.join(modDir, "changelogs", "unreleased.md"), mod.unreleased);
    fs.writeFileSync(path.join(modDir, "publisher", "metadata.md"), mod.metadata);
  }

  return root;
}

test("bumpSemVer handles stable and dev transitions", () => {
  assert.equal(bumpSemVer("0.1.0", "fix"), "0.1.1");
  assert.equal(bumpSemVer("0.1.0", "minor"), "0.2.0");
  assert.equal(bumpSemVer("0.1.0", "major"), "1.0.0");
  assert.equal(bumpSemVer("0.1.0", "fix-dev"), "0.1.1-dev.0");
  assert.equal(bumpSemVer("0.1.0", "minor-dev"), "0.2.0-dev.0");
  assert.equal(bumpSemVer("0.5.4", "major-dev"), "1.0.0-dev.0");
  assert.equal(bumpSemVer("0.1.1-dev.0", "dev"), "0.1.1-dev.1");
  assert.equal(bumpSemVer("2.0.0-dev.3", "stable"), "2.0.0");
  for (const kind of ["fix", "minor", "major", "major-dev"]) assert.throws(() => bumpSemVer("1.0.0-dev.2", kind));
  for (const kind of ["dev", "stable"]) assert.throws(() => bumpSemVer("1.0.0", kind));
});

test("runReleaseBump updates selected mod, freezes changelog, and versions zipName", () => {
  const root = createTempRepoFixture();
  try {
    const manifest = runReleaseBump({
      rootDir: root,
      selectedMods: ["seraphqol"],
      bumpType: "fix",
      releaseDate: "2026-11-21"
    });

    assert.equal(manifest.releases.length, 1);
    assert.deepEqual(manifest.releases[0], {
      modId: "seraphqol",
      name: "Seraph QoL",
      dir: "mods/seraph-qol",
      bumpType: "fix",
      isDev: false,
      version: "0.1.1",
      tag: "seraphqol-v0.1.1",
      zipName: "seraphqol-v0.1.1.zip",
      notesFile: "mods/seraph-qol/changelogs/v0.1.1.md"
    });

    const modinfo = JSON.parse(fs.readFileSync(path.join(root, "mods/seraph-qol/modinfo.json"), "utf8"));
    assert.equal(modinfo.version, "0.1.1");

    const frozen = fs.readFileSync(path.join(root, "mods/seraph-qol/changelogs/v0.1.1.md"), "utf8");
    assert.match(frozen, /^# Release v0\.1\.1 \(2026-11-21\)/);
    assert.match(frozen, /Inventory selector hatching/);

    const resetUnreleased = fs.readFileSync(path.join(root, "mods/seraph-qol/changelogs/unreleased.md"), "utf8");
    assert.equal(resetUnreleased, "# Unreleased\n");

    const metadata = fs.readFileSync(path.join(root, "mods/seraph-qol/publisher/metadata.md"), "utf8");
    assert.match(metadata, /\*\*Versión actual:\*\* `0\.1\.1`/);
  } finally {
    fs.rmSync(root, { recursive: true, force: true });
  }
});

test("cycle freezes deltas and closes with pending changes exactly once", () => {
  const root = createTempRepoFixture();
  try {
    const bump = kind => runReleaseBump({rootDir: root, modBumps: {seraphqol: kind}}).releases[0];
    const notes = release => fs.readFileSync(path.join(root, release.notesFile), "utf8");
    const pending = path.join(root, "mods/seraph-qol/changelogs/unreleased.md");
    const first = bump("major-dev");
    const snapshot = notes(first);
    assert.equal(first.notesFile, "mods/seraph-qol/changelogs/1.0.0/v1.0.0-dev.0.md");
    assert.throws(() => bump("dev"), /empty/i);
    for (let i = 1; i <= 10; i++) {
      fs.writeFileSync(pending, `## Changed\n<!-- change: SQ-001; action: update -->\n- Revision ${i}.`);
      assert.doesNotMatch(notes(bump("dev")), /Inventory selector/);
    }
    fs.writeFileSync(pending, "## Removed\n<!-- change: SQ-002; action: remove -->\n- Legacy feature.");
    const stable = notes(bump("stable"));
    assert.match(stable, /Revision 10\./);
    assert.equal(stable.match(/Legacy feature/g).length, 1);
    assert.equal(notes(first), snapshot);
    assert.equal(fs.readFileSync(pending, "utf8"), "# Unreleased\n");
  } finally {
    fs.rmSync(root, { recursive: true, force: true });
  }
});

test("runReleaseBump supports per-mod bump types with none skipped", () => {
  const root = createTempRepoFixture();
  try {
    const manifest = runReleaseBump({
      rootDir: root,
      modBumps: {
        tradersoverhaul: "fix",
        seraphqol: "minor"
      },
      releaseDate: "2026-11-22"
    });

    assert.equal(manifest.releases.length, 2);
    assert.equal(manifest.releases[0].modId, "tradersoverhaul");
    assert.equal(manifest.releases[0].version, "0.1.1");
    assert.equal(manifest.releases[0].isDev, false);
    assert.equal(manifest.releases[1].modId, "seraphqol");
    assert.equal(manifest.releases[1].version, "0.2.0");
    assert.equal(manifest.releases[1].isDev, false);
  } finally {
    fs.rmSync(root, { recursive: true, force: true });
  }
});

test("runReleaseBump isolates mixed dev and stable releases per mod and rejects all none", () => {
  const root = createTempRepoFixture();
  try {
    assert.throws(() => {
      runReleaseBump({
        rootDir: root,
        modBumps: {
          tradersoverhaul: "none",
          seraphqol: "none"
        },
        releaseDate: "2026-11-22"
      });
    }, /At least one mod/i);

    const manifest = runReleaseBump({
      rootDir: root,
      modBumps: {
        tradersoverhaul: "fix-dev",
        seraphqol: "none"
      },
      releaseDate: "2026-11-22"
    });

    assert.equal(manifest.releases.length, 1);
    assert.equal(manifest.releases[0].modId, "tradersoverhaul");
    assert.equal(manifest.releases[0].isDev, true);
    assert.equal(manifest.releases[0].version, "0.1.1-dev.0");

    const qolModinfo = JSON.parse(fs.readFileSync(path.join(root, "mods/seraph-qol/modinfo.json"), "utf8"));
    assert.equal(qolModinfo.version, "0.1.0");
    assert.throws(() => runReleaseBump({rootDir: root, modBumps: {tradersoverhaul:"stable",seraphqol:"dev"}}));
    const mixed = runReleaseBump({rootDir: root, modBumps: {tradersoverhaul:"stable",seraphqol:"minor-dev"}});
    assert.deepEqual(mixed.releases.map(r => r.isDev), [false,true]);
  } finally {
    fs.rmSync(root, { recursive: true, force: true });
  }
});
