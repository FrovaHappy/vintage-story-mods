import fs from "node:fs";
import path from "node:path";
import { createHash } from "node:crypto";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { MOD_CATALOG } from "./bump-mods.mjs";
import { notesPath } from "./versionlog.mjs";

export function parseReleaseTag(tag) {
  const match = /^([a-z]+)-v(\d+\.\d+\.\d+(?:-(?:rc|pre|dev)\.\d+)?)$/.exec(tag);
  if (!match || !Object.hasOwn(MOD_CATALOG, match[1])) throw new Error(`Invalid release tag: ${tag}`);
  const [, modId, version] = match;
  const spec = MOD_CATALOG[modId];
  return {...spec, version, tag, isDev: version.includes("-"), zipName: `${tag}.zip`,
    notesFile: notesPath(spec.dir, version)};
}

export function recoverRelease(root, tag) {
  const release = parseReleaseTag(tag);
  const info = JSON.parse(fs.readFileSync(path.join(root, release.dir, "modinfo.json")));
  if (info.modid !== release.modId || info.version !== release.version) {
    throw new Error(`Manifest does not match ${tag}`);
  }
  return release;
}

function digest(dir, name) {
  const bytes = fs.readFileSync(path.join(dir, name));
  if (!bytes.length || (name.endsWith(".html") && !bytes.toString().trim())) throw new Error(`Empty asset: ${name}`);
  return createHash("sha256").update(bytes).digest("hex");
}

export function verifyAssets(dir, {tag, modId, version}) {
  const names = fs.readdirSync(dir);
  const zips = names.filter(name => /\.zip$/i.test(name));
  const [zipName] = zips;
  const legacy = zipName === `${modId}.zip`;
  if (zips.length !== 1 || (!legacy && zipName !== `${tag}.zip`)) throw new Error(`Unexpected ZIP selection: ${zips}`);
  const notes = `v${version}.md`;
  if (names.some(name => /\.md$/i.test(name) && name !== notes)) throw new Error(`Unexpected Markdown for ${tag}`);
  const required = [zipName];
  if (!legacy || names.includes(notes)) required.push(notes);
  if (!legacy || names.includes("description.html")) required.push("description.html");
  const sums = fs.readFileSync(path.join(dir, "SHA256SUMS.txt"), "utf8").trim().split(/\r?\n/);
  for (const name of required) {
    const entries = sums.filter(line => line.slice(66) === name);
    if (entries.length !== 1 || entries[0] !== `${digest(dir, name)}  ${name}`) {
      throw new Error(`Invalid checksum: ${name}`);
    }
  }
  const notesFile = required.includes(notes) ? path.join(dir, notes) : null;
  if (notesFile) {
    const text = fs.readFileSync(notesFile, "utf8");
    if (!text.startsWith(`# Release v${version} (`) || !/^- \S/m.test(text)) throw new Error(`Invalid notes: ${notes}`);
  }
  return {zipName, notesFile};
}

export function prepareAssets(root, release) {
  const {modId, dir, zipName, notesFile} = recoverRelease(root, release.tag);
  const dest = path.join(root, "release-assets", modId);
  fs.mkdirSync(dest, {recursive:true});
  const files = [
    [`dist/${modId}.zip`, zipName],
    [notesFile, path.basename(notesFile)],
    [`${dir}/publisher/description.html`, "description.html"],
  ];
  const sums = files.map(([source, name]) => {
    fs.copyFileSync(path.join(root, source), path.join(dest, name));
    return `${digest(dest, name)}  ${name}\n`;
  });
  fs.writeFileSync(path.join(dest, "SHA256SUMS.txt"), sums.join(""));
  verifyAssets(dest, release);
  return dest;
}

// A published release is terminal, even when the repository permits edits.
export function publishRelease(release, dir, isDraft, gh) {
  if (isDraft === false) return;
  const {tag, isDev} = release;
  const {zipName, notesFile} = verifyAssets(dir, release);
  const assets = [path.join(dir, zipName), notesFile, path.join(dir, "description.html"), path.join(dir, "SHA256SUMS.txt")];
  const options = ["--title", tag, "--notes-file", notesFile];
  if (isDraft) {
    gh("release", "upload", tag, ...assets, "--clobber");
    gh("release", "edit", tag, ...options, `--prerelease=${isDev}`, "--draft=false");
  } else {
    gh("release", "create", tag, "--verify-tag", ...assets, ...options, ...(isDev ? ["--prerelease"] : []));
  }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const [, , command, manifest, tag] = process.argv;
  const root = process.cwd();
  if (command === "recover") {
    fs.writeFileSync(manifest, JSON.stringify({releases:[recoverRelease(root, tag)]}));
  } else {
    const {releases} = JSON.parse(fs.readFileSync(manifest));
    if (command === "prepare") {
      for (const release of releases) prepareAssets(root, release);
    } else if (command === "publish") {
      const gh = (...args) => execFileSync("gh", args, {encoding:"utf8"});
      const pages = gh("api", "--paginate", "--slurp", "repos/{owner}/{repo}/releases?per_page=100");
      const existing = JSON.parse(pages).flat();
      for (const release of releases) {
        const matches = existing.filter(item => item.tag_name === release.tag);
        if (matches.length > 1) throw new Error(`Ambiguous release: ${release.tag}`);
        publishRelease(release, path.join(root,"release-assets",release.modId), matches[0]?.draft, gh);
      }
    } else throw new Error(`Unknown release command: ${command}`);
  }
}
