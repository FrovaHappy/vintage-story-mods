import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { MOD_CATALOG } from "./bump-mods.mjs";

export const BEGIN_MARKER = "# BEGIN MODDB_PUBLISH_TAGS";
export const END_MARKER = "# END MODDB_PUBLISH_TAGS";
export const DEFAULT_LIMIT = 10;
export const PUBLISH_MOD_ORDER = ["seraphqol", "tradersoverhaul"];
const TAG_RE = new RegExp(
  `^(${PUBLISH_MOD_ORDER.join("|")})-v(\\d+\\.\\d+\\.\\d+(?:-(?:dev|rc|pre)\\.\\d+)?)$`,
);

export function parsePublishTag(tag) {
  const match = TAG_RE.exec(String(tag ?? "").trim());
  if (!match) return null;
  return { modId: match[1], version: match[2] };
}

function compareIdentifiers(a, b) {
  const aNumeric = /^\d+$/.test(a);
  const bNumeric = /^\d+$/.test(b);
  if (aNumeric && bNumeric) return Number(b) - Number(a);
  if (aNumeric) return -1;
  if (bNumeric) return 1;
  return b.localeCompare(a, "en");
}

/** Descending SemVer comparison: newest releases first. */
export function compareVersionsDesc(a, b) {
  const pa = parsePublishTag(a);
  const pb = parsePublishTag(b);
  if (!pa || !pb) return String(b).localeCompare(String(a), "en");

  const coreA = pa.version.split("-")[0].split(".").map(Number);
  const coreB = pb.version.split("-")[0].split(".").map(Number);
  for (let i = 0; i < 3; i++) {
    if (coreA[i] !== coreB[i]) return coreB[i] - coreA[i];
  }

  const preA = pa.version.includes("-") ? pa.version.split("-").slice(1).join("-") : null;
  const preB = pb.version.includes("-") ? pb.version.split("-").slice(1).join("-") : null;
  if (preA === null && preB === null) return 0;
  if (preA === null) return -1;
  if (preB === null) return 1;

  const idsA = preA.split(".");
  const idsB = preB.split(".");
  for (let i = 0; i < Math.max(idsA.length, idsB.length); i++) {
    if (idsA[i] === undefined) return 1;
    if (idsB[i] === undefined) return -1;
    const cmp = compareIdentifiers(idsA[i], idsB[i]);
    if (cmp !== 0) return cmp;
  }
  return 0;
}

/**
 * Collects the tags shown in the Publish to ModDB dropdowns, newest first and
 * capped per mod so the workflow file does not grow forever.
 */
export function collectPublishTags({ existingTags = [], manifestTags = [], limit = DEFAULT_LIMIT }) {
  const missing = Object.keys(MOD_CATALOG).filter((modId) => !PUBLISH_MOD_ORDER.includes(modId));
  if (missing.length) {
    throw new Error(
      `PUBLISH_MOD_ORDER is missing configured mods: ${missing.join(", ")}. ` +
        "Add them to PUBLISH_MOD_ORDER in scripts/update-publish-options.mjs.",
    );
  }

  const byMod = new Map(PUBLISH_MOD_ORDER.map((modId) => [modId, new Set()]));

  for (const tag of [...existingTags, ...manifestTags]) {
    const parsed = parsePublishTag(tag);
    if (!parsed) continue;
    if (!byMod.has(parsed.modId)) continue;
    byMod.get(parsed.modId).add(tag);
  }

  const result = [];
  const cap = Number.isFinite(limit) && limit > 0 ? Math.floor(limit) : DEFAULT_LIMIT;
  for (const modId of PUBLISH_MOD_ORDER) {
    result.push(...[...byMod.get(modId)].sort(compareVersionsDesc).slice(0, cap));
  }
  return result;
}

export function renderOptionsBlock(tags, indent = "          ") {
  const lines = tags.map((tag) => `${indent}- ${tag}`);
  return [
    `${indent}${BEGIN_MARKER}`,
    ...lines,
    `${indent}${END_MARKER}`,
  ].join("\n");
}

export function replaceGeneratedOptions(workflowContent, tags) {
  const eol = workflowContent.includes("\r\n") ? "\r\n" : "\n";
  const lines = workflowContent.split(/\r?\n/);
  const begin = lines.findIndex((line) => line.trim() === BEGIN_MARKER);
  const end = lines.findIndex((line, index) => index > begin && line.trim() === END_MARKER);
  if (begin === -1 || end === -1) {
    throw new Error(`Markers not found: ${BEGIN_MARKER} / ${END_MARKER}`);
  }
  const indent = /^[ \t]*/.exec(lines[begin])[0];
  const replacement = renderOptionsBlock(tags, indent).split("\n");
  lines.splice(begin, end - begin + 1, ...replacement);
  return lines.join(eol);
}

function readGitTags() {
  try {
    return execFileSync("git", ["tag", "--list"], { encoding: "utf8" })
      .split(/\r?\n/)
      .map((tag) => tag.trim())
      .filter(Boolean);
  } catch {
    return [];
  }
}

function parseArgs(argv) {
  const args = { limit: DEFAULT_LIMIT };
  for (let i = 0; i < argv.length; i++) {
    const token = argv[i];
    if (token === "--manifest") args.manifest = argv[++i];
    else if (token === "--workflow") args.workflow = argv[++i];
    else if (token === "--limit") args.limit = Number(argv[++i]);
    else if (token === "--dry-run") args.dryRun = true;
    else if (token === "--check") args.check = true;
    else throw new Error(`Unknown argument: ${token}`);
  }
  return args;
}

function main() {
  const args = parseArgs(process.argv.slice(2));
  const rootDir = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");
  const workflowPath = path.resolve(rootDir, args.workflow ?? ".github/workflows/publish-moddb.yml");

  const manifestTags = args.manifest
    ? (JSON.parse(fs.readFileSync(path.resolve(args.manifest), "utf8")).releases ?? []).map(
        (release) => release.tag,
      )
    : [];
  const tags = collectPublishTags({
    existingTags: readGitTags(),
    manifestTags,
    limit: args.limit,
  });
  if (!tags.length) {
    throw new Error("No publishable tags found for the configured mods.");
  }

  const before = fs.readFileSync(workflowPath, "utf8");
  const after = replaceGeneratedOptions(before, tags);
  const changed = before !== after;

  if (args.check && changed) {
    console.error("Publish tag options are out of date. Run scripts/update-publish-options.mjs.");
    process.exit(1);
  }
  if (changed && !args.dryRun) {
    fs.writeFileSync(workflowPath, after, "utf8");
  }

  console.log(
    `${changed ? (args.dryRun ? "Would update" : "Updated") : "Unchanged"}: ` +
      `${path.relative(rootDir, workflowPath)} (${tags.length} tags)`,
  );
  for (const tag of tags) console.log(`  - ${tag}`);
}

const isEntrypoint =
  process.argv[1] &&
  path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);

if (isEntrypoint) {
  main();
}
