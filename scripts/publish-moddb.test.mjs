import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import { createHash } from "node:crypto";
import { prepareAssets } from "./release-assets.mjs";
import os from "node:os";
import path from "node:path";
import {
  ModdbClient,
  PublishError,
  markdownToHtml,
  normalizeCookie,
  parseReleaseTag,
  publish,
  resolveGameVersions,
  scrapeReleaseForm,
  scrapeUser,
  serializeForm,
} from "./publish-moddb.mjs";

const HOME_HTML = `<!doctype html><html><body><script>window.user={hash:"a1b2c3",at:"d4e5f6"};</script></body></html>`;
const MOD_FORM_HTML = `<script>window.user={hash:"a1b2c3",at:"d4e5f6"};</script>
<form name="form1">
  <input name="save" value="1">
  <input name="name" value="Seraph QoL">
  <textarea name="text">Old description</textarea>
  <select name="side"><option value="client">Client</option><option value="both" selected>Both</option></select>
  <input type="checkbox" name="tagids[]" value="10" checked>
  <input type="checkbox" name="tagids[]" value="11">
</form>`;
const RELEASE_FORM_HTML = `<script>window.user={hash:"a1b2c3",at:"d4e5f6"};</script>
<form name="form1">
  <input name="modid" value="13656">
  <input type="checkbox" name="cgvs[]" value="1.22.7" checked>
  <input type="checkbox" name="cgvs[]" value="1.23.0-pre.2">
  <input id="inp-modversion" value="0.5.3" disabled>
</form>`;
const MOD_API = {
  mod: {
    modid: 13656,
    assetid: 80881,
    name: "Seraph QoL",
    releases: [{ modversion: "0.5.3" }],
  },
};

function createFixture() {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "vs-moddb-"));
  const modDir = path.join(root, "mods", "seraph-qol");
  fs.mkdirSync(path.join(modDir, "publisher"), { recursive: true });
  fs.mkdirSync(path.join(modDir, "changelogs"), { recursive: true });
  fs.mkdirSync(path.join(root, "dist"), { recursive: true });
  fs.writeFileSync(path.join(modDir, "publisher", "description.html"), "<div>New description</div>\n");
  fs.writeFileSync(
    path.join(modDir, "publisher", "moddb.json"),
    JSON.stringify({ gameVersions: ["1.22.7", "1.23.0-pre.2"] }),
  );
  fs.writeFileSync(
    path.join(modDir, "changelogs", "v0.5.4.md"),
    "# Release v0.5.4 (2026-12-09)\n\n### Fixed\n- **Sorting (`Inventory`)**: Keep locked slots in place.\n",
  );
  fs.writeFileSync(path.join(root, "dist", "seraphqol.zip"), "fake-zip");
  const hash = createHash("sha256").update("fake-zip").digest("hex");
  fs.writeFileSync(path.join(root, "dist", "SHA256SUMS.txt"), `${hash}  seraphqol.zip\n`);
  return root;
}

function createFakeFetch({ modApi = MOD_API } = {}) {
  const calls = [];
  const fetchImpl = async (url, options = {}) => {
    calls.push({ url: String(url), options });
    const value = String(url);
    const method = options.method ?? "GET";
    if (value.endsWith("/home")) return new Response(HOME_HTML, { status: 200 });
    if (value.includes("/api/mod/")) {
      return new Response(JSON.stringify(modApi), { status: 200 });
    }
    if (value.includes("/edit/mod/")) {
      if (method === "POST") {
        return new Response(null, { status: 303, headers: { location: "/seraphqol" } });
      }
      return new Response(MOD_FORM_HTML, { status: 200 });
    }
    if (value.includes("/edit/release/")) {
      if (method === "POST") {
        return new Response(null, { status: 303, headers: { location: "/show/mod/80881" } });
      }
      return new Response(RELEASE_FORM_HTML, { status: 200 });
    }
    throw new Error(`Unexpected request: ${method} ${value}`);
  };
  return { fetchImpl, calls };
}

async function runPublish(overrides = {}) {
  const rootDir = createFixture();
  const { fetchImpl, calls } = createFakeFetch(overrides);
  const summaries = await publish({
    rootDir,
    releases: [parseReleaseTag("seraphqol-v0.5.4")],
    distDir: path.join(rootDir, "dist"),
    cookie: "abc123",
    fetchImpl,
    log: () => {},
    ...overrides,
  });
  return { rootDir, calls, summaries };
}

test("markdownToHtml renders changelog headings, bullets and inline styles", () => {
  const html = markdownToHtml(
    "# Release v1.2.3 (2026-01-01)\n\n### Fixed\n- **Sorting** (`Inventory`): Uses <slots> & keeps `code`.\n",
  );
  assert.equal(
    html,
    "<h3>Fixed</h3>\n<ul><li><strong>Sorting</strong> (<code>Inventory</code>): Uses &lt;slots&gt; &amp; keeps <code>code</code>.</li></ul>",
  );
});

test("normalizeCookie accepts a bare session value or a full cookie header", () => {
  assert.equal(normalizeCookie("abc"), "vs_websessionkey=abc");
  assert.equal(normalizeCookie("vs_websessionkey=abc"), "vs_websessionkey=abc");
  assert.equal(normalizeCookie("abc=="), "vs_websessionkey=abc==");
  assert.equal(normalizeCookie("  "), "");
});

test("resolveGameVersions validates against the versions ModDB offers", () => {
  assert.deepEqual(resolveGameVersions(["1.22.7", "1.22.7"], ["1.22.7", "1.23.0"]), ["1.22.7"]);
  assert.throws(() => resolveGameVersions(["9.9.9"], ["1.22.7"]), /not offered by ModDB/);
  assert.throws(() => resolveGameVersions([], ["1.22.7"]), /Missing "gameVersions"/);
});

test("parseReleaseTag derives the catalog entry and changelog path", () => {
  assert.deepEqual(parseReleaseTag("seraphqol-v0.5.4"), {
    modId: "seraphqol",
    name: "Seraph QoL",
    dir: "mods/seraph-qol",
    version: "0.5.4",
    isDev: false,
    tag: "seraphqol-v0.5.4",
    zipName: "seraphqol-v0.5.4.zip",
    notesFile: "mods/seraph-qol/changelogs/v0.5.4.md",
  });
  assert.equal(parseReleaseTag("tradersoverhaul-v1.0.0-dev.2").isDev, true);
  assert.throws(() => parseReleaseTag("seraphqol-0.5.4"), /Invalid release tag/);
});

test("serializeForm keeps the existing fields a browser would submit", () => {
  const fields = serializeForm(MOD_FORM_HTML, "form[name='form1']");
  assert.equal(fields.save, "1");
  assert.equal(fields.name, "Seraph QoL");
  assert.equal(fields.text, "Old description");
  assert.equal(fields.side, "both");
  assert.deepEqual(fields["tagids[]"], "10");
});

test("release form and logged-in user are scraped correctly", () => {
  const form = scrapeReleaseForm(RELEASE_FORM_HTML);
  assert.equal(form.gameMod, true);
  assert.equal(form.modid, "13656");
  assert.equal(form.versionDisabled, true);
  assert.deepEqual(form.validVersions, ["1.22.7", "1.23.0-pre.2"]);
  assert.deepEqual(scrapeUser(HOME_HTML), { hash: "a1b2c3", at: "d4e5f6" });
  assert.deepEqual(
    scrapeUser(`<script>window.user = { at: "abc", hash: "def" };</script>`),
    { hash: "def", at: "abc" },
  );
  assert.equal(scrapeUser("<html></html>"), null);
});

test("publish updates the description and uploads the release with its changelog", async () => {
  const { rootDir, calls, summaries } = await runPublish();
  const posts = calls.filter((call) => (call.options.method ?? "GET") === "POST");
  assert.equal(posts.length, 2);

  const modPost = posts.find((call) => call.url.includes("/edit/mod/"));
  const modBody = new URLSearchParams(modPost.options.body);
  assert.equal(modBody.get("text"), "<div>New description</div>\n");
  assert.equal(modBody.get("name"), "Seraph QoL");
  assert.equal(modBody.get("side"), "both");
  assert.equal(modBody.get("at"), "d4e5f6");

  const releasePost = posts.find((call) => call.url.includes("/edit/release/"));
  const form = releasePost.options.body;
  assert.ok(form instanceof FormData);
  assert.equal(form.get("modid"), "13656");
  assert.deepEqual(form.getAll("cgvs[]"), ["1.22.7", "1.23.0-pre.2"]);
  assert.match(String(form.get("text")), /<strong>Sorting \(<code>Inventory<\/code>\)<\/strong>/);
  const file = form.get("newfile");
  assert.ok(file instanceof Blob);
  assert.equal(file.name, "seraphqol.zip");
  assert.equal(file.size, fs.statSync(path.join(rootDir, "dist", "seraphqol.zip")).size);

  assert.equal(summaries[0].version, "0.5.4");
  assert.equal(summaries[0].url, "https://mods.vintagestory.at/show/mod/80881");
});

test("publish skips the description when it is already identical", async () => {
  const rootDir = createFixture();
  fs.writeFileSync(
    path.join(rootDir, "mods", "seraph-qol", "publisher", "description.html"),
    "Old description",
  );
  const { fetchImpl, calls } = createFakeFetch();
  await publish({
    rootDir,
    releases: [parseReleaseTag("seraphqol-v0.5.4")],
    distDir: path.join(rootDir, "dist"),
    cookie: "abc123",
    fetchImpl,
    log: () => {},
  });
  const posts = calls.filter((call) => (call.options.method ?? "GET") === "POST");
  assert.equal(posts.length, 1);
  assert.ok(posts[0].url.includes("/edit/release/"));
});

test("dry-run plans without authenticating or posting", async () => {
  const { calls, summaries } = await runPublish({ dryRun: true, cookie: undefined });
  assert.equal(calls.filter((call) => (call.options.method ?? "GET") === "POST").length, 0);
  assert.equal(summaries[0].dryRun, true);
  assert.deepEqual(summaries[0].gameVersions, ["1.22.7", "1.23.0-pre.2"]);
});

test("publish refuses an existing version because releases are immutable", async () => {
  await assert.rejects(
    runPublish({
      modApi: {
        mod: { ...MOD_API.mod, releases: [{ modversion: "0.5.4" }] },
      },
    }),
    /already has a seraphqol v0.5.4 release/,
  );
});

test("publish refuses dev versions unless explicitly allowed", async () => {
  await assert.rejects(
    runPublish({ releases: [parseReleaseTag("seraphqol-v0.5.4-dev.1")] }),
    /Refusing to publish dev version/,
  );
});

test("allowed dev uploads use verified notes and never access the ModDB description", async t => {
  const rootDir = createFixture();
  t.after(() => fs.rmSync(rootDir, {recursive:true, force:true}));
  const release = parseReleaseTag("seraphqol-v1.0.0-dev.0");
  fs.writeFileSync(path.join(rootDir, release.dir, "modinfo.json"), JSON.stringify({modid:release.modId, version:release.version}));
  const notes = path.join(rootDir, release.notesFile);
  fs.mkdirSync(path.dirname(notes), {recursive:true});
  fs.writeFileSync(notes, "# Release v1.0.0-dev.0 (2026-12-20)\n## Added\n<!-- change: A; action: add -->\n- Dev only.");
  const distDir = prepareAssets(rootDir, release);
  const {calls, fetchImpl} = createFakeFetch({});
  const options = {
    rootDir, distDir, fetchImpl, cookie:"test", log: () => {},
    releases: [release],
    allowDev: true,
    updateDescription: true,
  };
  await publish(options);
  const posts = calls.filter(({ options }) => options.method === "POST");
  assert.equal(posts.length, 1);
  assert.equal(posts[0].options.body.get("newfile").name, release.zipName);
  assert.match(posts[0].options.body.get("text"), /Dev only/);
  assert.doesNotMatch(posts[0].options.body.get("text"), /change:/);
  assert.match(posts[0].url, /\/edit\/release\//);
  assert.ok(calls.every(({ url }) => !url.includes("/edit/mod/")));
  calls.length = 0;
  fs.appendFileSync(path.join(distDir, release.zipName), "altered");
  await assert.rejects(publish(options), /checksum/);
  assert.equal(calls.length, 0);
});

test("client reports an expired session clearly", async () => {
  const client = new ModdbClient({
    cookie: "abc",
    fetchImpl: async () =>
      new Response("<html><title>Vintage Story Game Account</title></html>", { status: 200 }),
  });
  await assert.rejects(client.ensureSession(), (error) => {
    assert.ok(error instanceof PublishError);
    assert.match(error.message, /session has expired/);
    return true;
  });
});
