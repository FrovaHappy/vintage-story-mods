import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import * as cheerio from "cheerio";
import { MOD_CATALOG } from "./bump-mods.mjs";
import { parseReleaseTag, verifyAssets } from "./release-assets.mjs";
export { parseReleaseTag };

import { DEFAULT_BASE_URL, ModdbClient, PublishError, serializeForm } from "./moddb-client.mjs";
export * from "./moddb-client.mjs";
export const DEFAULT_MAX_UPLOAD_MB = 40;

export function escapeHtml(text) {
  return String(text)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
}

function inlineMarkdown(text) {
  return escapeHtml(text)
    .replace(/\*\*([^*]+)\*\*/g, "<strong>$1</strong>")
    .replace(/`([^`]+)`/g, "<code>$1</code>")
    .replace(/\[([^\]]+)\]\((https?:[^)\s]+)\)/g, '<a href="$2">$1</a>');
}

/**
 * Converts the Keep-a-Changelog markdown used by this repo into the simple HTML
 * ModDB stores in its release notes field.
 */
export function markdownToHtml(markdown) {
  if (!markdown || !markdown.trim()) return "";

  const lines = markdown.replace(/\r\n/g, "\n").split("\n").filter(line => !line.startsWith("<!-- change:"));
  const blocks = [];
  let bullets = [];
  let firstHeading = true;

  const flush = () => {
    if (bullets.length) {
      blocks.push(`<ul>${bullets.map((item) => `<li>${item}</li>`).join("")}</ul>`);
      bullets = [];
    }
  };

  for (const rawLine of lines) {
    const line = rawLine.trimEnd();
    if (!line.trim()) {
      flush();
      continue;
    }

    const heading = /^(#{1,6})\s+(.*)$/.exec(line);
    if (heading) {
      flush();
      const level = heading[1].length;
      const text = heading[2].trim();
      if (firstHeading && level === 1 && /^Release\b/i.test(text)) {
        firstHeading = false;
        continue;
      }
      firstHeading = false;
      blocks.push(`<h${level}>${inlineMarkdown(text)}</h${level}>`);
      continue;
    }

    const bullet = /^-\s+(.*)$/.exec(line);
    if (bullet) {
      bullets.push(inlineMarkdown(bullet[1]));
      continue;
    }

    const continuation = /^\s{2,}(.*)$/.exec(line);
    if (continuation && bullets.length) {
      bullets[bullets.length - 1] += ` ${inlineMarkdown(continuation[1].trim())}`;
      continue;
    }

    flush();
    blocks.push(`<p>${inlineMarkdown(line.trim())}</p>`);
  }

  flush();
  return blocks.join("\n");
}

/** Ensures every configured game version is offered by the ModDB release form. */
export function resolveGameVersions(configured, available) {
  const versions = Array.isArray(configured)
    ? [...new Set(configured.map((v) => String(v).trim()).filter(Boolean))]
    : [];
  if (!versions.length) {
    throw new PublishError(
      'Missing "gameVersions" in publisher/moddb.json. Add the compatible game versions (for example "1.22.7").',
    );
  }
  const offered = new Set(Array.isArray(available) ? available : []);
  const invalid = versions.filter((v) => !offered.has(v));
  if (invalid.length) {
    throw new PublishError(
      `Game version(s) not offered by ModDB: ${invalid.join(", ")}. ` +
        `Valid values include: ${[...offered].slice(0, 10).join(", ") || "(none)"}.`,
    );
  }
  return versions;
}

export function scrapeReleaseForm(html) {
  const $ = cheerio.load(html);
  const form = $("form[name='form1']").first();
  const cgvs = form.find("input[name='cgvs[]']");
  const versionInput = form.find("#inp-modversion");
  return {
    gameMod: cgvs.length > 0,
    retracted: /This release has been retracted/i.test(html),
    modid: form.find("input[name='modid']").attr("value") ?? "",
    validVersions: cgvs
      .map((_, el) => $(el).attr("value") ?? "")
      .get()
      .filter(Boolean),
    versionDisabled: versionInput.attr("disabled") !== undefined,
  };
}

function normalizeHtml(value) {
  return String(value ?? "")
    .replace(/\r\n/g, "\n")
    .replace(/[ \t]+$/gm, "")
    .trim();
}

async function updateDescription({ client, assetid, descriptionHtml, descriptionPath }) {
  const page = await client.getLoggedIn(`/edit/mod/?assetid=${assetid}`);
  if (page.status === 403) {
    throw new PublishError(`No edit permission for asset ${assetid} (HTTP 403).`, 403);
  }
  const fields = serializeForm(page.text, "form[name='form1']");
  if (!fields.save) {
    throw new PublishError(
      `Could not load the mod edit form for asset ${assetid}. Check that your account owns or can edit this mod.`,
    );
  }
  if (normalizeHtml(fields.text) === normalizeHtml(descriptionHtml)) {
    return { changed: false, path: descriptionPath };
  }
  fields.text = descriptionHtml;
  const response = await client.postForm(`/edit/mod/?assetid=${assetid}`, fields);
  client.assertSaved(response, "Updating the ModDB description");
  return { changed: true, path: descriptionPath };
}

async function uploadRelease({ client, info, release, filePath, changelogMarkdown, gameVersions }) {
  const page = await client.getLoggedIn(`/edit/release/?modid=${info.modid}`);
  if (page.status === 403) {
    throw new PublishError(`No edit permission for mod ${release.modId} (HTTP 403).`, 403);
  }
  const form = scrapeReleaseForm(page.text);
  if (!form.gameMod) {
    throw new PublishError(`"${release.name}" is not registered as a game mod on ModDB.`);
  }
  if (form.retracted) {
    throw new PublishError(`The release form for "${release.name}" is retracted and cannot be edited.`);
  }
  const versions = resolveGameVersions(gameVersions, form.validVersions);

  const fields = {
    save: "1",
    assetid: "",
    modid: String(info.modid),
    numsaved: "0",
    saveandback: "1",
    text: markdownToHtml(changelogMarkdown) || `<p>Release v${release.version}</p>`,
    "cgvs[]": versions,
  };
  const response = await client.postMultipart(
    `/edit/release/?modid=${info.modid}`,
    fields,
    { path: filePath, filename: path.basename(filePath) },
  );
  const location = client.assertSaved(response, `Uploading ${release.modId} v${release.version}`);
  return {
    versions,
    url: location ? new URL(location, client.baseUrl).toString() : `${client.baseUrl}/show/mod/${info.assetid}`,
  };
}

function loadGameVersions(rootDir, release) {
  const configPath = path.join(rootDir, release.dir, "publisher", "moddb.json");
  if (!fs.existsSync(configPath)) {
    throw new PublishError(
      `Missing ${path.relative(rootDir, configPath)}. Create it with a "gameVersions" array before publishing.`,
    );
  }
  const config = JSON.parse(fs.readFileSync(configPath, "utf8"));
  return config.gameVersions;
}

function loadManifestReleases(manifestPath) {
  const manifest = JSON.parse(fs.readFileSync(manifestPath, "utf8"));
  if (!Array.isArray(manifest.releases) || !manifest.releases.length) {
    throw new PublishError(`No releases found in manifest: ${manifestPath}`);
  }
  return manifest.releases;
}

export async function publish(options) {
  const {
    rootDir,
    releases,
    distDir,
    cookie,
    baseUrl = DEFAULT_BASE_URL,
    dryRun = false,
    updateDescription: shouldUpdateDescription = true,
    allowDev = false,
    maxUploadMb = DEFAULT_MAX_UPLOAD_MB,
    fetchImpl = fetch,
    log = console.log,
  } = options;

  const client = new ModdbClient({ baseUrl, cookie, fetchImpl });
  const summaries = [];

  for (const input of releases) {
    const release = parseReleaseTag(input.tag);
    if (release.isDev && !allowDev) {
      throw new PublishError(
        `Refusing to publish dev version ${release.modId} v${release.version}. Pass --allow-dev to publish it anyway.`,
      );
    }

    const verified = verifyAssets(distDir, release);
    const filePath = path.join(distDir, verified.zipName);
    if (input.filePath && path.resolve(input.filePath) !== path.resolve(filePath)) throw new PublishError("Unexpected ZIP path");
    const sizeMb = fs.statSync(filePath).size / (1024 * 1024);
    if (sizeMb > maxUploadMb) {
      throw new PublishError(
        `Release file is ${sizeMb.toFixed(1)} MB, over the ${maxUploadMb} MB ModDB limit.`,
      );
    }

    const notesPath = verified.notesFile ?? path.resolve(rootDir, input.notesFile ?? release.notesFile);
    const changelog = fs.existsSync(notesPath)
      ? fs.readFileSync(notesPath, "utf8")
      : "";

    if (!changelog.trim()) throw new PublishError(`Missing release notes for ${release.tag}`);
    const descriptionPath = path.join(rootDir, release.dir, "publisher", "description.html");
    const publishDescription = shouldUpdateDescription && !release.isDev;
    const descriptionHtml = publishDescription && fs.existsSync(descriptionPath)
      ? fs.readFileSync(descriptionPath, "utf8")
      : null;
    if (publishDescription && !descriptionHtml?.trim()) {
      throw new PublishError(`Description file not found: ${descriptionPath}`);
    }

    const api = await client.getPublicJson(`/api/mod/${encodeURIComponent(release.modId)}`);
    const mod = api?.mod ?? api;
    const info = {
      modid: Number(mod?.modid),
      assetid: Number(mod?.assetid),
      name: String(mod?.name ?? release.name),
    };
    if (!Number.isFinite(info.modid) || !Number.isFinite(info.assetid)) {
      throw new PublishError(`Could not resolve "${release.modId}" through the ModDB API.`);
    }

    const duplicate = (Array.isArray(mod.releases) ? mod.releases : []).some(
      (item) => String(item?.modversion) === release.version,
    );
    if (duplicate) {
      throw new PublishError(
        `ModDB already has a ${release.modId} v${release.version} release. Uploads are immutable; bump the version first.`,
      );
    }

    const gameVersions = loadGameVersions(rootDir, release);
    log(
      `${dryRun ? "[dry-run] " : ""}${release.modId} v${release.version} -> ModDB ${info.modid} ` +
        `(${sizeMb.toFixed(2)} MB, ${gameVersions.length} game versions, changelog: ${path.basename(notesPath)})`,
    );

    if (dryRun) {
      summaries.push({
        modId: release.modId,
        version: release.version,
        moddbId: info.modid,
        assetId: info.assetid,
        file: filePath,
        gameVersions,
        description: descriptionHtml ? descriptionPath : null,
        dryRun: true,
      });
      continue;
    }

    let descriptionResult = null;
    if (descriptionHtml) {
      descriptionResult = await updateDescription({
        client,
        assetid: info.assetid,
        descriptionHtml,
        descriptionPath,
      });
      log(`  description: ${descriptionResult.changed ? "updated" : "unchanged"}`);
    }

    const uploaded = await uploadRelease({
      client,
      info,
      release,
      filePath,
      changelogMarkdown: changelog,
      gameVersions,
    });
    log(`  release uploaded: ${uploaded.url}`);

    summaries.push({
      modId: release.modId,
      version: release.version,
      moddbId: info.modid,
      assetId: info.assetid,
      file: filePath,
      gameVersions: uploaded.versions,
      description: descriptionResult,
      url: uploaded.url,
    });
  }

  return summaries;
}

function parseArgs(argv) {
  const args = { updateDescription: true };
  for (let i = 0; i < argv.length; i++) {
    const token = argv[i];
    if (token === "--manifest") args.manifest = argv[++i];
    else if (token === "--tag") args.tag = argv[++i];
    else if (token === "--mod") args.mod = argv[++i];
    else if (token === "--version") args.version = argv[++i];
    else if (token === "--file") args.file = argv[++i];
    else if (token === "--notes") args.notes = argv[++i];
    else if (token === "--file-dir") args.fileDir = argv[++i];
    else if (token === "--root") args.root = argv[++i];
    else if (token === "--summary") args.summary = argv[++i];
    else if (token === "--base-url") args.baseUrl = argv[++i];
    else if (token === "--dry-run") args.dryRun = true;
    else if (token === "--allow-dev") args.allowDev = true;
    else if (token === "--no-description") args.updateDescription = false;
    else if (token === "--help" || token === "-h") args.help = true;
    else throw new PublishError(`Unknown argument: ${token}`);
  }
  return args;
}

function usage() {
  return `Usage:
  node scripts/publish-moddb.mjs --tag <modid>-v<version> [--file-dir dist] [options]
  node scripts/publish-moddb.mjs --manifest <release-manifest.json> [--file-dir dist] [options]

Options:
  --root <dir>         Repository root (default: parent of this script)
  --file-dir <dir>     Directory containing the release zips (default: <root>/dist)
  --summary <path>     Write the publish summary as JSON
  --base-url <url>     Override the ModDB base URL
  --dry-run            Validate inputs and show the plan without uploading
  --allow-dev          Allow publishing a -dev.N version
  --no-description     Do not update the ModDB description

Environment:
  VSMODDB_COOKIE       vs_websessionkey cookie value (or full Cookie header)
  VSMODDB_MAX_UPLOAD_MB  Upload size limit (default: 40)`;
}

async function main() {
  const args = parseArgs(process.argv.slice(2));
  if (args.help) {
    console.log(usage());
    return;
  }

  const rootDir = path.resolve(
    args.root ?? path.join(path.dirname(fileURLToPath(import.meta.url)), ".."),
  );
  const distDir = path.resolve(rootDir, args.fileDir ?? "dist");

  let releases;
  if (args.manifest) {
    releases = loadManifestReleases(path.resolve(args.manifest));
  } else if (args.tag) {
    const release = parseReleaseTag(args.tag);
    if (args.notes) release.notesFile = args.notes;
    releases = [release];
  } else if (args.mod) {
    if (!MOD_CATALOG[args.mod]) throw new PublishError(`Unknown mod id: ${args.mod}`);
    if (!args.version) throw new PublishError("--version is required with --mod");
    const release = parseReleaseTag(`${args.mod}-v${args.version}`);
    if (args.notes) release.notesFile = args.notes;
    releases = [release];
  } else {
    throw new PublishError(`Provide --tag, --mod/--version or --manifest.\n\n${usage()}`);
  }

  if (args.file) {
    if (releases.length > 1) {
      throw new PublishError("--file only supports a single release; use --file-dir for manifests.");
    }
    const filePath = path.resolve(args.file);
    releases = releases.map((release) => ({
      ...release,
      filePath,
    }));
  }

  const summaries = [];
  for (const release of releases) {
    const singleDist = release.filePath ? path.dirname(release.filePath)
      : args.manifest ? path.join(distDir, parseReleaseTag(release.tag).modId) : distDir;
    summaries.push(
      ...(await publish({
        rootDir,
        releases: [release],
        distDir: singleDist,
        cookie: process.env.VSMODDB_COOKIE,
        baseUrl: args.baseUrl ?? process.env.VSMODDB_BASE_URL,
        dryRun: args.dryRun,
        updateDescription: args.updateDescription,
        allowDev: args.allowDev,
        maxUploadMb: Number(process.env.VSMODDB_MAX_UPLOAD_MB ?? DEFAULT_MAX_UPLOAD_MB),
      })),
    );
  }

  const json = `${JSON.stringify(summaries, null, 2)}\n`;
  if (args.summary) {
    fs.writeFileSync(path.resolve(args.summary), json, "utf8");
  } else {
    process.stdout.write(json);
  }
}

const isEntrypoint =
  process.argv[1] &&
  path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);

if (isEntrypoint) {
  main().catch((error) => {
    console.error(`\nError: ${error instanceof Error ? error.message : String(error)}`);
    process.exitCode = 1;
  });
}
