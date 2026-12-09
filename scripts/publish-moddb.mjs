import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import * as cheerio from "cheerio";
import { MOD_CATALOG } from "./bump-mods.mjs";

export const DEFAULT_BASE_URL = "https://mods.vintagestory.at";
export const DEFAULT_MAX_UPLOAD_MB = 40;
const USER_AGENT = "vintage-story-mods-publisher (+https://github.com/FrovaHappy/vintage-story-mods)";
const TAG_RE = /^(tradersoverhaul|seraphqol)-v(\d+\.\d+\.\d+(?:-(?:rc|pre|dev)\.\d+)?)$/;

export class PublishError extends Error {
  constructor(message, status) {
    super(message);
    this.name = "PublishError";
    this.status = status;
  }
}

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

  const lines = markdown.replace(/\r\n/g, "\n").split("\n");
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

/** Accepts either a full Cookie header or a bare vs_websessionkey value. */
export function normalizeCookie(raw) {
  const value = String(raw ?? "").trim();
  if (!value) return "";
  if (value.includes("vs_websessionkey=")) return value;
  return `vs_websessionkey=${value}`;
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

export function scrapeUser(html) {
  const block = /window\.user\s*=\s*\{([^}]*)\}/.exec(html);
  if (!block) return null;
  const hash = /hash\s*:\s*(?:"([^"]+)"|'([^']+)'|null)/.exec(block[1]);
  const at = /at\s*:\s*(?:"([^"]+)"|'([^']+)'|null)/.exec(block[1]);
  if (!hash && !at) return null;
  return {
    hash: hash?.[1] ?? hash?.[2] ?? null,
    at: at?.[1] ?? at?.[2] ?? null,
  };
}

export function isLoginPage(html) {
  return /<title>Vintage Story Game Account<\/title>/i.test(html);
}

export function extractMessages(html) {
  const $ = cheerio.load(html);
  const messages = [];
  $("#message-container > div").each((_, el) => {
    const text = $(el).text().replace(/\s+/g, " ").trim();
    if (text) messages.push(text);
  });
  if (!messages.length) {
    $(".bg-error").each((_, el) => {
      const text = $(el).text().replace(/\s+/g, " ").trim();
      if (text) messages.push(text);
    });
  }
  return messages;
}

/** Serializes the server-rendered ModDB form exactly like a browser would submit it. */
export function serializeForm(html, formSelector) {
  const $ = cheerio.load(html);
  const form = $(formSelector).first();
  const fields = {};
  const add = (name, value) => {
    const existing = fields[name];
    if (existing === undefined) fields[name] = value;
    else if (Array.isArray(existing)) existing.push(value);
    else fields[name] = [existing, value];
  };

  form.find("input").each((_, el) => {
    const $el = $(el);
    if ($el.attr("disabled") !== undefined) return;
    const name = $el.attr("name");
    if (!name) return;
    const type = ($el.attr("type") ?? "text").toLowerCase();
    if (["submit", "button", "reset", "file", "image"].includes(type)) return;
    if (type === "checkbox" || type === "radio") {
      if ($el.attr("checked") !== undefined) add(name, $el.attr("value") ?? "on");
      return;
    }
    add(name, $el.attr("value") ?? "");
  });

  form.find("textarea").each((_, el) => {
    const $el = $(el);
    if ($el.attr("disabled") !== undefined) return;
    const name = $el.attr("name");
    if (!name) return;
    add(name, $el.text() ?? "");
  });

  form.find("select").each((_, el) => {
    const $el = $(el);
    if ($el.attr("disabled") !== undefined) return;
    const name = $el.attr("name");
    if (!name) return;
    const selected = $el
      .find("option")
      .filter((_, option) => $(option).attr("selected") !== undefined)
      .map((_, option) => $(option).attr("value") ?? "")
      .get();
    if ($el.attr("multiple") !== undefined) {
      for (const value of selected) add(name, value);
    } else {
      add(name, selected[0] ?? $el.find("option").first().attr("value") ?? "");
    }
  });

  return fields;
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

export function parseReleaseTag(tag) {
  const match = TAG_RE.exec(String(tag ?? "").trim());
  if (!match) {
    throw new PublishError(
      `Invalid release tag "${tag}". Expected "<modid>-v<version>", for example "seraphqol-v0.5.4".`,
    );
  }
  const [, modId, version] = match;
  const spec = MOD_CATALOG[modId];
  return {
    modId,
    name: spec.name,
    dir: spec.dir,
    version,
    isDev: /-dev\.\d+$/.test(version),
    tag: `${modId}-v${version}`,
    zipName: `${modId}.zip`,
    notesFile: path.posix.join(spec.dir, "changelogs", `v${version}.md`),
  };
}

function normalizeHtml(value) {
  return String(value ?? "")
    .replace(/\r\n/g, "\n")
    .replace(/[ \t]+$/gm, "")
    .trim();
}

function encodeForm(fields) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(fields)) {
    if (value === undefined) continue;
    if (Array.isArray(value)) {
      for (const item of value) params.append(key, String(item));
    } else {
      params.append(key, String(value));
    }
  }
  return params.toString();
}

export class ModdbClient {
  constructor({ baseUrl = DEFAULT_BASE_URL, cookie = "", fetchImpl = fetch } = {}) {
    this.baseUrl = baseUrl.replace(/\/+$/, "");
    this.origin = new URL(this.baseUrl).origin;
    this.cookie = normalizeCookie(cookie);
    this.fetchImpl = fetchImpl;
    this.at = null;
    this.hash = null;
  }

  headers(extra = {}) {
    const headers = { "user-agent": USER_AGENT };
    if (this.cookie) headers.cookie = this.cookie;
    return { ...headers, ...extra };
  }

  async request(pathOrUrl, { method = "GET", body, headers } = {}) {
    const followRedirects = method === "GET";
    let url = new URL(pathOrUrl, `${this.baseUrl}/`);
    for (let redirects = 0; redirects < 8; redirects++) {
      const response = await this.fetchImpl(url.toString(), {
        method,
        headers: this.headers(headers),
        body,
        redirect: "manual",
      });
      if (!followRedirects) return this.decode(response, url.toString());
      if ([301, 302, 303, 307, 308].includes(response.status)) {
        const location = response.headers.get("location");
        if (!location) return this.decode(response, url.toString());
        const next = new URL(location, url);
        if (next.origin !== this.origin) {
          const cross = await this.fetchImpl(next.toString(), {
            headers: { "user-agent": USER_AGENT },
            redirect: "follow",
          });
          return this.decode(cross, cross.url);
        }
        url = next;
        continue;
      }
      return this.decode(response, url.toString());
    }
    throw new PublishError(`Too many redirects while fetching ${pathOrUrl}`);
  }

  async decode(response, url) {
    return {
      status: response.status,
      url,
      headers: response.headers,
      text: await response.text(),
    };
  }

  assertLoggedIn(response) {
    if (new URL(response.url).origin !== this.origin || isLoginPage(response.text)) {
      throw new PublishError(
        "The ModDB session has expired. Refresh the VSMODDB_COOKIE secret with a new vs_websessionkey value.",
        401,
      );
    }
    const user = scrapeUser(response.text);
    if (!user?.at || !user?.hash) {
      throw new PublishError(
        "The ModDB session is not valid. Refresh the VSMODDB_COOKIE secret with a new vs_websessionkey value.",
        401,
      );
    }
  }

  async ensureSession() {
    if (!this.cookie) {
      throw new PublishError("Missing VSMODDB_COOKIE. Set it to the vs_websessionkey cookie value.");
    }
    if (this.at && this.hash) return;
    const response = await this.request("/home");
    this.assertLoggedIn(response);
    const user = scrapeUser(response.text);
    this.at = user.at;
    this.hash = user.hash;
  }

  async getLoggedIn(pathOrUrl) {
    await this.ensureSession();
    const response = await this.request(pathOrUrl);
    this.assertLoggedIn(response);
    const user = scrapeUser(response.text);
    if (user?.at) {
      this.at = user.at;
      this.hash = user.hash ?? this.hash;
    }
    return response;
  }

  async getPublicJson(pathOrUrl) {
    const response = await this.request(pathOrUrl);
    let json;
    try {
      json = JSON.parse(response.text);
    } catch {
      throw new PublishError(
        `ModDB returned non-JSON (HTTP ${response.status}) for ${pathOrUrl}: ${response.text.slice(0, 200)}`,
        response.status,
      );
    }
    const code = Number(json?.statuscode ?? response.status);
    if (response.status >= 400 || code >= 400) {
      throw new PublishError(
        String(json?.errormessage ?? json?.error ?? `ModDB API error (HTTP ${code})`),
        code,
      );
    }
    return json;
  }

  async postForm(pathOrUrl, fields) {
    await this.ensureSession();
    return this.request(pathOrUrl, {
      method: "POST",
      headers: { "content-type": "application/x-www-form-urlencoded" },
      body: encodeForm({ ...fields, at: this.at }),
    });
  }

  async postMultipart(pathOrUrl, fields, file) {
    await this.ensureSession();
    const form = new FormData();
    for (const [key, value] of Object.entries({ ...fields, at: this.at })) {
      if (value === undefined) continue;
      if (Array.isArray(value)) {
        for (const item of value) form.append(key, String(item));
      } else {
        form.append(key, String(value));
      }
    }
    const data = await fs.promises.readFile(file.path);
    form.append(
      "newfile",
      new Blob([data], { type: "application/zip" }),
      file.filename,
    );
    return this.request(pathOrUrl, { method: "POST", body: form });
  }

  assertSaved(response, action) {
    if (isLoginPage(response.text)) {
      throw new PublishError(
        `${action} failed because the ModDB session expired. Refresh the VSMODDB_COOKIE secret.`,
        401,
      );
    }
    if (response.status === 303) {
      return response.headers.get("location");
    }
    if (response.status === 200) {
      const messages = extractMessages(response.text);
      throw new PublishError(
        `${action} failed:\n${messages.length ? messages.map((m) => `- ${m}`).join("\n") : "ModDB re-rendered the form without a specific error."}`,
      );
    }
    throw new PublishError(`${action} failed (HTTP ${response.status}).`, response.status);
  }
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
  return manifest.releases.map((release) => ({
    ...release,
    isDev: release.isDev ?? /-dev\.\d+$/.test(release.version),
  }));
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

  for (const release of releases) {
    if (release.isDev && !allowDev) {
      throw new PublishError(
        `Refusing to publish dev version ${release.modId} v${release.version}. Pass --allow-dev to publish it anyway.`,
      );
    }

    const filePath = release.filePath ?? path.join(distDir, release.zipName);
    if (!fs.existsSync(filePath)) {
      throw new PublishError(`Release file not found: ${filePath}`);
    }
    const sizeMb = fs.statSync(filePath).size / (1024 * 1024);
    if (sizeMb > maxUploadMb) {
      throw new PublishError(
        `Release file is ${sizeMb.toFixed(1)} MB, over the ${maxUploadMb} MB ModDB limit.`,
      );
    }

    const notesPath = release.notesFile
      ? path.resolve(rootDir, release.notesFile)
      : null;
    const changelog = notesPath && fs.existsSync(notesPath)
      ? fs.readFileSync(notesPath, "utf8")
      : "";

    const descriptionPath = path.join(rootDir, release.dir, "publisher", "description.html");
    const descriptionHtml = shouldUpdateDescription && fs.existsSync(descriptionPath)
      ? fs.readFileSync(descriptionPath, "utf8")
      : null;
    if (shouldUpdateDescription && !descriptionHtml) {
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
        `(${(sizeMb).toFixed(2)} MB, ${gameVersions.length} game versions, changelog: ${notesPath ? path.basename(notesPath) : "none"})`,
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
    if (args.file) release.zipName = path.basename(args.file);
    if (args.notes) release.notesFile = args.notes;
    releases = [release];
  } else if (args.mod) {
    if (!MOD_CATALOG[args.mod]) throw new PublishError(`Unknown mod id: ${args.mod}`);
    if (!args.version) throw new PublishError("--version is required with --mod");
    const release = parseReleaseTag(`${args.mod}-v${args.version}`);
    if (args.file) release.zipName = path.basename(args.file);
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
      zipName: path.basename(filePath),
    }));
  }

  const summaries = [];
  for (const release of releases) {
    const singleDist = release.filePath ? path.dirname(release.filePath) : distDir;
    if (release.filePath) release.zipName = path.basename(release.filePath);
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
