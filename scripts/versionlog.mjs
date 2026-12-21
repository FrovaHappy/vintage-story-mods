import fs from "node:fs";
import path from "node:path";
import { applyChanges, renderSummary } from "./changelog-summary.mjs";

export function notesPath(dir, version) {
  const [target, dev] = version.split("-dev.");
  return path.posix.join(dir, "changelogs", dev === undefined ? "" : target, `v${version}.md`);
}

// Plan every write in memory, so a validation failure in another mod leaves both untouched.
export function planNotes({rootDir, spec, current, version, date, writes}) {
  const [target, index] = version.split("-dev.");
  const dev = index !== undefined;
  const [, last] = current.split("-dev.");
  const dir = `${spec.dir}/changelogs`;
  const pending = `${dir}/unreleased.md`;
  const cyclePath = `${dir}/${target}/cycle.json`;
  const file = notesPath(spec.dir, version);
  const exists = name => fs.existsSync(path.join(rootDir, name));
  const read = name => fs.readFileSync(path.join(rootDir, name), "utf8").replace(/\r\n/g, "\n");
  if (exists(file)) throw new Error(`Already frozen: ${file}`);
  let base = current;
  const changes = {};
  if (last !== undefined) {
    const cycle = JSON.parse(read(cyclePath));
    base = cycle.baseVersion;
    const [major, minor, patch] = String(base).split(".").map(Number);
    const targets = [`${major + 1}.0.0`, `${major}.${minor + 1}.0`, `${major}.${minor}.${patch + 1}`];
    const snapshots = fs.readdirSync(path.join(rootDir, dir, target)).filter(name => name.endsWith(".md"));
    if (cycle.modId !== spec.modId || cycle.targetVersion !== target ||
        cycle.status !== "active" || cycle.currentDev !== Number(last) ||
        snapshots.length !== Number(last) + 1 || !targets.includes(target) ||
        !/^\d+\.\d+\.\d+$/.test(base)) throw new Error(`Invalid cycle: ${cyclePath}`);
    for (let i = 0; i <= Number(last); i++) {
      const previous = `${target}-dev.${i}`;
      const frozen = read(notesPath(spec.dir, previous));
      if (!frozen.startsWith(`# Release v${previous} (`)) throw new Error(`Invalid notes: ${previous}`);
      applyChanges(changes, frozen, previous);
    }
    if (JSON.stringify(changes) !== JSON.stringify(cycle.changes)) throw new Error(`Inconsistent history: ${cyclePath}`);
  } else if (exists(`${dir}/${target}`)) throw new Error(`Cycle already exists: ${cyclePath}`);

  const raw = read(pending);
  applyChanges(changes, raw, version);
  const body = dev ? raw.replace(/^# Unreleased\s*/, "").trim() : renderSummary(changes);
  if (!/^- \S/m.test(body)) throw new Error(`Empty release notes: ${version}`);
  if (dev || last !== undefined) {
    writes.set(cyclePath, JSON.stringify({
      modId: spec.modId, baseVersion: base, targetVersion: target,
      currentDev: Number(index ?? last), status: dev ? "active" : "closed", changes,
    }, null, 2) + "\n");
  }
  writes.set(file, `# Release v${version} (${date})\n\n${body}\n`);
  writes.set(pending, "# Unreleased\n");
  return file;
}
