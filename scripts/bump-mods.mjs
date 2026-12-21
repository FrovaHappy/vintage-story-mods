import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { planNotes } from "./versionlog.mjs";

export const MOD_CATALOG = {
  tradersoverhaul: {
    modId: "tradersoverhaul",
    name: "Traders Overhaul",
    dir: "mods/comerciantes"
  },
  seraphqol: {
    modId: "seraphqol",
    name: "Seraph QoL",
    dir: "mods/seraph-qol"
  }
};

const MOD_ORDER = ["tradersoverhaul", "seraphqol"];
const VALID_BUMPS = new Set(["major", "minor", "fix", "major-dev", "minor-dev", "fix-dev", "dev", "stable"]);

/**
 * Computes the next SemVer string for a mod given its current version and bump kind.
 */
export function bumpSemVer(currentVersion, bumpType) {
  if (!VALID_BUMPS.has(bumpType)) {
    throw new Error(`Unsupported bump type: ${bumpType}`);
  }

  const match = String(currentVersion).trim().match(/^(\d+)\.(\d+)\.(\d+)(?:-dev\.(\d+))?$/);
  if (!match) {
    throw new Error(`Invalid SemVer version: "${currentVersion}"`);
  }

  const major = Number(match[1]);
  const minor = Number(match[2]);
  const patch = Number(match[3]);
  if (match[4] !== undefined) {
    const target = `${major}.${minor}.${patch}`;
    if (bumpType === "stable") return target;
    if (bumpType === "dev") return `${target}-dev.${Number(match[4]) + 1}`;
    throw new Error(`Finish the active cycle before ${bumpType}`);
  }
  if (["dev", "stable"].includes(bumpType)) throw new Error(`${bumpType} requires an active cycle`);
  const targets = {major: `${major + 1}.0.0`, minor: `${major}.${minor + 1}.0`, fix: `${major}.${minor}.${patch + 1}`};
  return targets[bumpType.split("-")[0]] + (bumpType.endsWith("-dev") ? "-dev.0" : "");
}

function readJson(filePath) {
  return JSON.parse(fs.readFileSync(filePath, "utf8"));
}

function toPosixRelative(rootDir, absPath) {
  return path.relative(rootDir, absPath).split(path.sep).join("/");
}

function resolveModBumpPlan({ modBumps, selectedMods, bumpType }) {
  const normalizedBumps = new Map();

  if (modBumps && typeof modBumps === "object") {
    for (const [rawId, rawBump] of Object.entries(modBumps)) {
      const modId = String(rawId).trim().toLowerCase();
      if (!MOD_CATALOG[modId]) {
        throw new Error(`Unsupported mod id: ${rawId}`);
      }
      const bump = String(rawBump ?? "none").trim().toLowerCase();
      if (bump === "" || bump === "none") continue;
      if (!VALID_BUMPS.has(bump)) {
        throw new Error(`Unsupported bump type for ${modId}: ${rawBump}`);
      }
      normalizedBumps.set(modId, bump);
    }
  } else {
    if (!VALID_BUMPS.has(bumpType)) {
      throw new Error(`Unsupported bump type: ${bumpType}`);
    }
    for (const rawId of selectedMods || []) {
      const modId = rawId.trim().toLowerCase();
      if (!modId) continue;
      if (!MOD_CATALOG[modId]) {
        throw new Error(`Unsupported mod id: ${rawId}`);
      }
      normalizedBumps.set(modId, bumpType);
    }
  }

  const orderedPairs = MOD_ORDER
    .filter(id => normalizedBumps.has(id))
    .map(id => [id, normalizedBumps.get(id)]);

  if (orderedPairs.length === 0) {
    throw new Error("At least one mod must be selected for release.");
  }

  return { orderedPairs, selectedSet: new Set(normalizedBumps.keys()) };
}

/**
 * Bumps versions per mod, freezes per-mod changelogs, and builds the release manifest.
 */
export function runReleaseBump({ rootDir, modBumps, selectedMods, bumpType, releaseDate }) {
  const { orderedPairs } = resolveModBumpPlan({ modBumps, selectedMods, bumpType });

  const dateStr = releaseDate || new Date().toISOString().slice(0, 10);
  const writes = new Map();
  const releases = [];

  for (const [modId, modBump] of orderedPairs) {
    const spec = MOD_CATALOG[modId];
    const modinfoPath = path.join(rootDir, spec.dir, "modinfo.json");
    const modinfo = readJson(modinfoPath);
    if (modinfo.modid !== modId) throw new Error(`Unexpected mod ID in ${modinfoPath}`);
    const nextVersion = bumpSemVer(modinfo.version, modBump);
    const tag = `${modId}-v${nextVersion}`;

    const isDev = nextVersion.includes("-dev.");
    const notesFile = planNotes({rootDir, spec, current: modinfo.version, version: nextVersion, date: dateStr, writes});
    modinfo.version = nextVersion;
    writes.set(toPosixRelative(rootDir, modinfoPath), JSON.stringify(modinfo, null, 2) + "\n");

    if (!isDev) {
      const metadataPath = path.join(rootDir, spec.dir, "publisher", "metadata.md");
      if (fs.existsSync(metadataPath)) {
        const currentMeta = fs.readFileSync(metadataPath, "utf8");
        const updatedMeta = currentMeta.replace(
          /(\*\*(?:Versión actual|Manifest version):\*\*\s*`)[^`]+(`)/,
          `$1${nextVersion}$2`
        );
        if (updatedMeta !== currentMeta) {
          writes.set(toPosixRelative(rootDir, metadataPath), updatedMeta);
        }
      }
    }

    releases.push({
      modId: spec.modId,
      name: spec.name,
      dir: spec.dir,
      bumpType: modBump,
      isDev,
      version: nextVersion,
      tag,
      zipName: `${tag}.zip`,
      notesFile
    });
  }

  for (const [relative, content] of writes) {
    const file = path.join(rootDir, relative);
    fs.mkdirSync(path.dirname(file), {recursive:true});
    fs.writeFileSync(file, content);
  }
  const summaryParts = releases.map(r => `${r.modId} v${r.version}`);
  return {
    commitMessage: `chore(release): ${summaryParts.join(", ")}`,
    changedFiles: [...writes.keys()],
    releases
  };
}

function parseArgs(argv) {
  const args = { modSpecs: {} };
  let hasModSpecs = false;
  for (let i = 0; i < argv.length; i++) {
    const token = argv[i];
    if (token === "--mod") {
      const pair = argv[++i] || "";
      const eqIdx = pair.indexOf("=");
      if (eqIdx <= 0) {
        throw new Error(`Invalid --mod specification: "${pair}". Expected id=bump.`);
      }
      args.modSpecs[pair.slice(0, eqIdx)] = pair.slice(eqIdx + 1);
      hasModSpecs = true;
    } else if (token === "--mods") args.mods = argv[++i];
    else if (token === "--bump") args.bump = argv[++i];
    else if (token === "--date") args.date = argv[++i];
    else if (token === "--root") args.root = argv[++i];
    else if (token === "--manifest") args.manifest = argv[++i];
  }
  args.hasModSpecs = hasModSpecs;
  return args;
}

const isEntrypoint =
  process.argv[1] &&
  path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);

if (isEntrypoint) {
  const args = parseArgs(process.argv.slice(2));
  const rootDir = path.resolve(args.root || path.join(path.dirname(fileURLToPath(import.meta.url)), ".."));
  const manifest = args.hasModSpecs
    ? runReleaseBump({
        rootDir,
        modBumps: args.modSpecs,
        releaseDate: args.date
      })
    : runReleaseBump({
        rootDir,
        selectedMods: (args.mods || "").split(",").map(s => s.trim()).filter(Boolean),
        bumpType: args.bump || "dev",
        releaseDate: args.date
      });

  const jsonOut = JSON.stringify(manifest, null, 2) + "\n";
  if (args.manifest) {
    fs.writeFileSync(args.manifest, jsonOut, "utf8");
  } else {
    process.stdout.write(jsonOut);
  }
}
