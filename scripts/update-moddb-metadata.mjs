import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import * as cheerio from "cheerio";
import { MOD_CATALOG } from "./bump-mods.mjs";
import { ModdbClient, serializeForm } from "./moddb-client.mjs";
import { roles, localMedia, gallery, planGallery, syncGallery } from "./moddb-media.mjs";

const choices = ["title", "short_description", "description", "tags", "links", ...roles];
const links = ["homepageUrl", "sourceCodeUrl", "issueTrackerUrl", "wikiUrl", "donateUrl", "trailerVideoUrl"];
const array = (value) => [value ?? []].flat();
const sameSet = (a, b) => JSON.stringify(array(a).sort()) === JSON.stringify(array(b).sort());
const canonical = (html) =>
  cheerio
    .load(html.trim(), {}, false)
    .html()
    .replace(/>\s*\n\s*</g, "><");

function sameField(key, a, b) {
  if (key === "text") return canonical(a) === canonical(b);
  if (key.endsWith("[]")) return sameSet(a, b);
  return a === b;
}

export function shortDescription(value) {
  if (
    typeof value !== "string" ||
    !value.trim() ||
    /[\r\n\u2028\u2029]/.test(value) ||
    [...value].length > 100
  )
    throw Error("shortDescription must be a single line of 1–100 characters");
  return value;
}

export function resolveTags(html, names) {
  const $ = cheerio.load(html);
  const select = $("form[name=form1] select[multiple][name='tagids[]']:not([disabled])");
  const options = select.find("option:not([disabled]):not(optgroup[disabled] option)");
  if (select.length !== 1 || !options.length) throw Error(`Unreadable tag catalog: ${names.join(", ")}`);
  const catalog = new Map();
  const ids = new Set();
  options.each((_, option) => {
    const el = $(option);
    const label = el.text().trim();
    const name = el.attr("selected") === undefined ? label : label.replace(/\s+\(\d+\)$/, "");
    const id = el.attr("value");
    if (!name && !id) return;
    if (!name || !/^[1-9]\d*$/.test(id) || catalog.has(name) || ids.has(id))
      throw Error(`Invalid or ambiguous tag: ${name}`);
    catalog.set(name, id);
    ids.add(id);
  });
  const invalid = names.filter((name, i) => !catalog.has(name) || names.indexOf(name) !== i);
  if (invalid.length) throw Error(`Unknown or repeated tags: ${invalid.join(", ")}`);
  return names.map((name) => catalog.get(name));
}

async function loadLocal(dir, selected) {
  const config = selected.some((k) => ["title", "short_description", "tags", "links"].includes(k))
    ? JSON.parse(fs.readFileSync(path.join(dir, "moddb.json"), "utf8"))
    : {};
  const values = {};
  if (selected.includes("title")) {
    if (
      typeof config.title !== "string" ||
      !config.title.trim() ||
      Buffer.byteLength(config.title) > 255 ||
      /[\r\n]/.test(config.title)
    )
      throw Error("Invalid title");
    values.title = { name: config.title };
  }
  if (selected.includes("short_description"))
    values.short_description = { summary: shortDescription(config.shortDescription) };
  if (selected.includes("description")) {
    const text = fs.readFileSync(path.join(dir, "description.html"), "utf8").trim();
    if (!text || Buffer.byteLength(text) > 65535) throw Error("description.html must contain 1–65535 bytes");
    values.description = { text };
  }
  if (selected.includes("links")) {
    if (!config.links || typeof config.links !== "object" || !Object.keys(config.links).length)
      throw Error("Missing links");
    for (const [key, url] of Object.entries(config.links)) {
      if (
        !links.includes(key) ||
        typeof url !== "string" ||
        (url !== "" && (!/^https:\/\//.test(url) || !URL.canParse(url) || /\s/.test(url)))
      )
        throw Error(`Invalid link: ${key}`);
    }
    if (config.links.trailerVideoUrl)
      config.links.trailerVideoUrl = config.links.trailerVideoUrl.replace(
        /^https:\/\/(?:www\.)?youtube\.com\//,
        "https://www.youtube-nocookie.com/",
      );
    values.links = config.links;
  }
  if (
    selected.includes("tags") &&
    (!Array.isArray(config.tags) || !config.tags.every((n) => typeof n === "string" && n.trim()))
  )
    throw Error("Invalid tag list");
  return {
    values,
    tags: selected.includes("tags") ? config.tags : null,
    media: await localMedia(dir, selected),
  };
}

async function prepare(client, { values, tags, media }, report) {
  await client.ensureSession();
  const api = await client.getPublicJson(`/api/mod/${report.mod}`).catch(() => {
    throw Error("Unable to resolve ModDB asset");
  });
  const { assetid, modid } = api.mod ?? api;
  if (![assetid, modid].every((id) => /^[1-9]\d*$/.test(id))) throw Error("Invalid ModDB asset");
  const route = `/edit/mod/?assetid=${assetid}`;
  const cache = new Map();
  const hasMedia = Object.keys(media).length > 0;

  async function read() {
    const { status, text } = await client.getLoggedIn(route);
    const fields = serializeForm(text, "form[name=form1]");
    const required = [
      "name",
      "summary",
      "text",
      "urlAlias",
      "category",
      "statusId",
      "side",
      "cardLogoFileId",
      "embedLogoFileId",
      ...links,
    ];
    if (
      status !== 200 ||
      fields.save !== "1" ||
      fields.assetid !== String(assetid) ||
      required.some((key) => typeof fields[key] !== "string") ||
      fields.newownerid ||
      fields.delete
    )
      throw Error("Unexpected or inaccessible ModDB edit form");
    if (tags) values.tags = { "tagids[]": resolveTags(text, tags) };
    else if (
      cheerio.load(text)("form[name=form1] select[multiple][name='tagids[]']:not([disabled])").length !== 1
    )
      throw Error("Cannot preserve current tags");
    const files = hasMedia ? await gallery(client, text, fields, cache) : [];
    if (hasMedia) report.order = files.map((f) => f.name);
    return { fields, files };
  }

  async function save(state, files, updates, sorted = false) {
    const fields = { ...state.fields, ...updates };
    if (hasMedia) fields["fileIds[]"] = files.map((f) => f.id);
    const response = await client.postForm(route, fields);
    if (response.status !== 303) throw Error(`ModDB save failed (HTTP ${response.status})`);
    const next = await read();
    for (const key of new Set([...Object.keys(fields), "tagids[]", "fileIds[]"])) {
      if (["at", "reason", "saveandback"].includes(key)) continue;
      if (!sameField(key, fields[key], next.fields[key])) throw Error(`Verification failed: ${key}`);
    }
    if (sorted || !hasMedia) {
      if (array(fields["fileIds[]"]).join() !== array(next.fields["fileIds[]"]).join())
        throw Error("Gallery order verification failed");
    }
    for (const file of files) {
      const actual = next.files.find((f) => f.id === file.id);
      if (!actual || actual.pixels !== file.pixels) throw Error("Gallery content verification failed");
    }
    return next;
  }

  let state = await read();
  const plan = hasMedia && planGallery(state.files, state.fields, media);
  const edits = Object.keys(values).filter((key) =>
    Object.entries(values[key]).some(([name, value]) => !sameField(name, value, state.fields[name])),
  );
  report.identical = Object.keys(values).filter((key) => !edits.includes(key));
  return async () => {
    if (edits.length) {
      state = await save(state, state.files, Object.assign({}, ...edits.map((key) => values[key])));
      report.updated.push(...edits);
    }
    if (plan) {
      state = await syncGallery({ client, assetid, modid, plan, report, state, save });
      const final = planGallery(state.files, state.fields, media);
      if (final.changed.length || final.target.some((f, i) => f.id !== state.files[i]?.id))
        throw Error("Final gallery verification failed");
      for (const key of Object.keys(media))
        (plan.changed.includes(key) || report.sorted ? report.updated : report.identical).push(key);
    }
  };
}

function summary(reports, selected) {
  const list = (values) => values.join(", ") || "—";
  const lines = [`## ModDB · ${process.env.GITHUB_SHA ?? "local"}`];
  for (const r of reports) {
    const pending = selected.filter((k) => !r.identical.includes(k) && !r.updated.includes(k));
    lines.push(
      `### ${r.mod}`,
      `- Omitidos: ${list(choices.filter((k) => !selected.includes(k)))}`,
      `- Idénticos: ${list(r.identical)}`,
      `- Actualizados: ${list(r.updated)}`,
      `- ${r.failed ? "Fallidos o sin verificar" : "Pendientes"}: ${list(pending)}`,
      `- Altas: ${r.added} · Bajas: ${r.removed} · Último orden leído: ${list(r.order).replace(/[^\p{L}\p{N}., _—-]/gu, "")}`,
    );
  }
  const text = lines.join("\n") + "\n";
  if (process.env.GITHUB_STEP_SUMMARY) fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, text);
  else console.log(text);
}

export async function updateMetadata(
  inputs,
  client = new ModdbClient({ cookie: process.env.VSMODDB_COOKIE }),
  root = process.cwd(),
  output = summary,
) {
  const selected = choices.filter((key) => inputs.update_everything === true || inputs[key] === true);
  if (!selected.length) throw Error("Select at least one metadata field");
  const mods = inputs.mod === "all" ? Object.keys(MOD_CATALOG) : [inputs.mod];
  if (mods.some((mod) => !Object.hasOwn(MOD_CATALOG, mod))) throw Error("Unknown mod");
  const reports = mods.map((mod) => ({ mod, identical: [], updated: [], order: [], added: 0, removed: 0 }));
  let current;
  try {
    // Complete both preflight passes for every mod before the first POST.
    const local = new Map(),
      actions = new Map();
    for (current of reports)
      local.set(
        current,
        await loadLocal(path.join(root, MOD_CATALOG[current.mod].dir, "publisher"), selected),
      );
    for (current of reports) actions.set(current, await prepare(client, local.get(current), current));
    for (current of reports) await actions.get(current)();
    return reports;
  } catch (error) {
    current.failed = true;
    throw Error(`${current.mod}: ${error.message}`);
  } finally {
    output(reports, selected);
  }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  try {
    await updateMetadata(JSON.parse(process.env.MODDB_INPUTS ?? "{}"));
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}
