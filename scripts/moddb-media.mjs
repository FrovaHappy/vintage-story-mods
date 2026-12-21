import fs from "node:fs";
import path from "node:path";
import { createHash } from "node:crypto";
import * as cheerio from "cheerio";
import sharp from "sharp";

const special = { moddb_logo: "moddb-logo.jpg", cover: "cover.jpg", external_logo: "external-logo.jpg" };
export const roles = ["moddb_logo", "cover", "screenshots", "external_logo"];
const sha = (data) => createHash("sha256").update(data).digest("hex");
const equivalent = (a, b) => a.hash === b.hash || a.pixels === b.pixels;

export function screenshotNames(entries) {
  const numbered = new Map();
  for (const name of entries) {
    if (name === "README.md") continue;
    const prefix = Number(/^(\d+).*?\.(jpg|png|webp|gif)$/.exec(name)?.[1]);
    if (!Number.isSafeInteger(prefix) || numbered.has(prefix))
      throw Error(`Invalid or repeated screenshot number: ${name}`);
    numbered.set(prefix, name);
  }
  if (!numbered.size) throw Error("Empty screenshots folder");
  return [...numbered.keys()].sort((a, b) => a - b).map((n) => numbered.get(n));
}

export async function image(data, name, local = true) {
  const decoder = sharp(data, { limitInputPixels: 16_000_000, autoOrient: true });
  const { format, pages, width, height } = await decoder.metadata();
  if (pages > 1) throw Error(`Cannot safely compare animated image: ${name}`);
  if (local) {
    const ext = format === "jpeg" ? "jpg" : format;
    if (!name.endsWith(`.${ext}`) || width > 1920 || height > 1080 || data.length > 2 * 1024 * 1024)
      throw Error(`Invalid format, size or dimensions: ${name}`);
    const logoHeight = name === special.moddb_logo ? 480 : name === special.external_logo ? 320 : null;
    if (logoHeight && (width !== 480 || height !== logoHeight)) throw Error(`Wrong logo dimensions: ${name}`);
  }
  const raw = await decoder.ensureAlpha().raw().toBuffer({ resolveWithObject: true });
  return {
    name,
    hash: sha(data),
    pixels: `${raw.info.width}x${raw.info.height}:${sha(raw.data)}`,
    ...(local ? { data, type: `image/${format}` } : {}),
  };
}

export async function localMedia(dir, selected) {
  const media = {};
  for (const role of roles.filter((key) => selected.includes(key))) {
    const folder = path.join(dir, role === "screenshots" ? "screenshots" : "images");
    const names = special[role] ? [special[role]] : screenshotNames(fs.readdirSync(folder));
    media[role] = [];
    for (const name of names) {
      const file = await image(fs.readFileSync(path.join(folder, name)), name);
      if (media[role].some((other) => equivalent(file, other))) throw Error(`Duplicate image: ${name}`);
      media[role].push(file);
    }
  }
  return media;
}

export async function gallery(client, html, fields, cache) {
  const $ = cheerio.load(html);
  const list = $("form[name=form1] ol.files");
  const ids = [fields["fileIds[]"] ?? []].flat();
  const items = list.find("li.file").get();
  if (list.length !== 1 || items.length !== ids.length || new Set(ids).size !== ids.length)
    throw Error("Incomplete or ambiguous gallery");
  const files = [];
  for (const [i, item] of items.entries()) {
    const id = $(item).find("input[name='fileIds[]']").attr("value");
    const name = $(item).find(".filename").text().trim();
    const href = $(item).find("a[href]").first().attr("href");
    if (!name || !href || id !== ids[i] || !/^[1-9]\d*$/.test(id)) throw Error("Invalid gallery entry");
    const url = new URL(href, client.baseUrl);
    if (![client.origin, "https://moddbcdn.vintagestory.at"].includes(url.origin))
      throw Error("Unexpected image host");
    if (!cache.has(url.href)) {
      // Never send the session cookie to the CDN.
      const res = await client.fetchImpl(url.href, { redirect: "error" });
      if (!res.ok) throw Error(`Image download failed (HTTP ${res.status})`);
      cache.set(url.href, await image(Buffer.from(await res.arrayBuffer()), name, false));
    }
    files.push({ ...cache.get(url.href), name, id });
  }
  return files;
}

export function planGallery(files, fields, media) {
  const card = fields.cardLogoFileId,
    embed = fields.embedLogoFileId;
  if (card && card === embed) throw Error("Both logos refer to the same file");
  const groups = Object.fromEntries(roles.map((role) => [role, []]));
  for (const file of files) {
    const named = Object.keys(special).find((key) => special[key] === file.name.toLowerCase());
    const assigned = file.id === card ? "moddb_logo" : file.id === embed ? "external_logo" : null;
    if (assigned && named && assigned !== named) throw Error("Conflicting logo references");
    groups[assigned ?? named ?? "screenshots"].push(file);
  }
  const target = [],
    remove = [],
    changed = [];
  for (const role of roles) {
    const current = groups[role];
    const ref = role === "moddb_logo" ? card : role === "external_logo" ? embed : null;
    if (ref && !current.some((f) => f.id === ref)) throw Error(`Missing ${role} reference`);
    if (!media[role]) {
      if (role !== "screenshots" && (current.length !== 1 || (role !== "cover" && !ref)))
        throw Error(`Cannot identify protected ${role}`);
      target.push(...current);
      continue;
    }
    const remaining = [...current];
    const desired = media[role].map((local) => {
      // Prefer the assigned logo when more than one original matches.
      const match =
        remaining.find((f) => f.id === ref && equivalent(f, local)) ??
        remaining.find((f) => equivalent(f, local));
      if (match) remaining.splice(remaining.indexOf(match), 1);
      return match ?? local;
    });
    if (
      remaining.length ||
      desired.some((f, i) => !f.id || f.id !== current[i]?.id) ||
      (role.endsWith("_logo") && ref !== desired[0].id)
    )
      changed.push(role);
    remove.push(...remaining);
    target.push(...desired);
  }
  const add = target.filter((f) => !f.id);
  if (add.length && files.length + add.length > 12)
    throw Error("Uploads would exceed ModDB's 12 attachments before cleanup. Free space first.");
  return { target, add, remove, changed };
}

function fileResult(response) {
  let result;
  try {
    result = JSON.parse(response.text);
  } catch {
    /* Never print the response body. */
  }
  if (response.status !== 200 || result?.status !== "ok")
    throw Error(`Attachment operation failed (HTTP ${response.status})`);
  return result;
}

export async function syncGallery({ client, assetid, modid, plan, report, state, save }) {
  const { target, add, remove } = plan;
  const expected = [...state.files];
  for (const file of add) {
    const body = new FormData();
    for (const [key, value] of Object.entries({
      upload: 1,
      assettypeid: 1,
      assetid,
      modId: modid,
      at: client.at,
    }))
      body.append(key, String(value));
    body.append("file", new Blob([file.data], { type: file.type }), file.name);
    const { fileid } = fileResult(await client.request("/edit-uploadfile", { method: "POST", body }));
    if (!/^[1-9]\d*$/.test(fileid) || expected.some((f) => f.id === String(fileid)))
      throw Error("Invalid upload ID");
    file.id = String(fileid);
    expected.push(file);
    report.added++;
  }
  // Only use IDs confirmed by a fresh edit form for assignment, deletion and sorting.
  if (add.length) state = await save(state, expected, {});
  const logos = { cardLogoFileId: target[0].id, embedLogoFileId: target.at(-1).id };
  if (Object.keys(logos).some((key) => state.fields[key] !== logos[key]))
    state = await save(state, state.files, logos);
  for (const file of remove) {
    if (Object.values(logos).includes(file.id)) throw Error("Refusing to delete an active logo");
    fileResult(await client.postForm("/edit-deletefile", { fileid: file.id }));
    report.removed++;
  }
  if (remove.length)
    state = await save(
      state,
      state.files.filter((f) => !remove.some((r) => r.id === f.id)),
      {},
    );
  if (target.some((file, i) => state.files[i]?.id !== file.id)) {
    state = await save(state, target, {}, true);
    report.sorted = true;
  }
  return state;
}
