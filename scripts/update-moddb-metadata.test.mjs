import test, { after } from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import sharp from "sharp";
import { ModdbClient } from "./moddb-client.mjs";
import { updateMetadata, resolveTags, shortDescription } from "./update-moddb-metadata.mjs";
import { image, screenshotNames } from "./moddb-media.mjs";

const catalog = JSON.parse(fs.readFileSync("scripts/fixtures/moddb-tag-names.json"));
const options = catalog
  .map(
    (tag, i) =>
      `<option value="${500 + i}" ${tag === "Economy" ? "selected" : ""}>${tag}${tag === "Economy" ? " (1)" : ""}</option>`,
  )
  .join("");
const form = (content) => `<form name="form1"><select multiple name="tagids[]">${content}</select></form>`;
const root = fs.mkdtempSync(path.join(os.tmpdir(), "moddb-test-"));
after(() => fs.rmSync(root, { recursive: true, force: true }));
const dir = path.join(root, "mods/comerciantes/publisher");
const second = path.join(root, "mods/seraph-qol/publisher");
fs.mkdirSync(path.join(dir, "images"), { recursive: true });
fs.mkdirSync(path.join(dir, "screenshots"));
const config = {
  title: "Traders Overhaul",
  shortDescription: "Updated",
  tags: ["Traders", "Economy", "QoL"],
  links: { issueTrackerUrl: "https://example.com/Traders" },
};
fs.writeFileSync(path.join(dir, "moddb.json"), JSON.stringify(config));
fs.writeFileSync(path.join(dir, "description.html"), "<p>Hello &amp; welcome</p>");
async function jpeg(name, width, height, background) {
  const data = await sharp({ create: { width, height, channels: 3, background } })
    .jpeg()
    .toBuffer();
  fs.writeFileSync(path.join(dir, name), data);
}
await jpeg("images/moddb-logo.jpg", 480, 480, "white");
await jpeg("images/cover.jpg", 32, 20, "black");
await jpeg("images/external-logo.jpg", 480, 320, "blue");
for (let i = 1; i <= 4; i++) await jpeg(`screenshots/0${i}-test.jpg`, 32 + i, 20, "red");
fs.cpSync(dir, second, { recursive: true });

test("resolve original option values, selected counts, entities and exact names", () => {
  assert.equal(catalog.length, 211);
  const html = form(options + '<option value="9">A &amp; B</option>');
  assert.deepEqual(
    resolveTags(html, catalog),
    catalog.map((_, i) => String(500 + i)),
  );
  assert.deepEqual(resolveTags(html, ["A & B"]), ["9"]);
  assert.throws(() => resolveTags(html, ["Inventory"]), /Inventory/);
  assert.deepEqual(resolveTags(form(options + '<option value="29">Inventory</option>'), ["Inventory"]), [
    "29",
  ]);
  assert.throws(() => resolveTags(html, ["NPC", "NPC"]), /NPC/);
  assert.throws(() => resolveTags(form(options + '<option value="8">NPC</option>'), ["NPC"]), /NPC/);
  assert.throws(() => resolveTags(form('<option disabled value="1">NPC</option>'), ["NPC"]));
  assert.throws(() => resolveTags('<li data-option-array-index="1">NPC</li>', ["NPC"]));
});

test("summary and screenshots validate before editing", async () => {
  assert.equal(shortDescription("a".repeat(100)).length, 100);
  for (const bad of ["a".repeat(101), "", "one\ntwo"]) assert.throws(() => shortDescription(bad));
  assert.deepEqual(screenshotNames(["10-a.jpg", "README.md", "09-b.jpg"]), ["09-b.jpg", "10-a.jpg"]);
  for (const bad of [["README.md"], ["a.jpg"], ["1-a.jpg", "01-b.jpg"]])
    assert.throws(() => screenshotNames(bad));
  await assert.rejects(image(Buffer.from("bad"), "01-x.jpg"));
  const jpg = fs.readFileSync(path.join(dir, "images/cover.jpg"));
  await assert.rejects(image(jpg, "moddb-logo.jpg"), /dimensions/);
  const original = await image(jpg, "cover.jpg");
  const repacked = await image(Buffer.concat([jpg, Buffer.from("padding")]), "cover.jpg");
  assert.notEqual(original.hash, repacked.hash);
  assert.equal(original.pixels, repacked.pixels);
});

// Reduced edit-mod.tpl and edit-asset.js contract. Changes to attachments are immediate.
function site({ missingTag, failSave, missingId, interrupt, wrongLogo, extra, lostTags } = {}) {
  const calls = [];
  const fields = {
    name: "Old",
    summary: "Original",
    text: "Hello",
    side: "both",
    category: "1",
    statusId: "2",
    urlAlias: "alias",
    cardLogoFileId: "1",
    embedLogoFileId: "3",
    assetid: "20",
    save: "1",
    homepageUrl: "",
    wikiUrl: "",
    trailerVideoUrl: "",
    donateUrl: "",
    sourceCodeUrl: "",
    issueTrackerUrl: "",
  };
  const bytes = (name) => fs.readFileSync(path.join(dir, name));
  const files = new Map(
    ["images/moddb-logo.jpg", "images/cover.jpg", "images/external-logo.jpg"].map((path, i) => [
      String(i + 1),
      { name: path.split("/")[1], data: bytes(wrongLogo && i === 0 ? "images/external-logo.jpg" : path) },
    ]),
  );
  if (extra) files.set("8", { name: "old.jpg", data: bytes("screenshots/01-test.jpg") });
  let order = [...files.keys()],
    tags = ["500"],
    next = 4,
    saved = false;
  const client = new ModdbClient({
    cookie: "fake",
    fetchImpl: async (url, { method, body, headers }) => {
      const path = new URL(url).pathname;
      const user = `<script>window.user={hash:"test",at:"token"}</script>`;
      if (path === "/home") return new Response(user);
      if (path.startsWith("/api/mod/"))
        return Response.json({
          mod: { modid: 10, assetid: missingTag && path.endsWith("seraphqol") ? 21 : 20 },
        });
      if (url.startsWith("https://moddbcdn.vintagestory.at/")) {
        assert.equal(headers?.cookie, undefined);
        return new Response(files.get(path.slice(1)).data);
      }
      if (method === "GET") {
        calls.push("read");
        if (interrupt && saved) {
          interrupt = false;
          throw Error("interrupted");
        }
        const current = { ...fields, assetid: new URL(url).searchParams.get("assetid") };
        const escape = (v) => v.replaceAll("&", "&amp;").replaceAll('"', "&quot;").replaceAll("<", "&lt;");
        return new Response(
          user +
            `<form name="form1">${Object.entries(current)
              .map(([k, v]) => {
                if (k === "text") return `<textarea name="text">${escape(v)}</textarea>`;
                if (k.endsWith("LogoFileId"))
                  return `<select name="${k}"><option value=""></option>${order
                    .map((id) => `<option value="${id}" ${id === v ? "selected" : ""}>image</option>`)
                    .join("")}</select>`;
                return `<input name="${k}" value="${escape(v)}">`;
              })
              .join("")}
        <select multiple name="tagids[]">${
          current.assetid === "21"
            ? ""
            : catalog
                .map(
                  (name, i) =>
                    `<option value="${500 + i}" ${tags.includes(String(500 + i)) ? "selected" : ""}>${name}</option>`,
                )
                .join("")
        }</select>
        <ol class="files">${order
          .map(
            (id) => `<li class="file"><input name="fileIds[]" value="${id}">
          <a href="https://moddbcdn.vintagestory.at/${id}"><h5 class="filename">${files.get(id).name}</h5></a></li>`,
          )
          .join("")}</ol></form>`,
        );
      }
      if (path === "/edit-uploadfile") {
        calls.push("upload");
        assert.equal(body.get("assettypeid"), "1");
        while (files.has(String(next))) next++;
        const file = body.get("file"),
          id = String(next++);
        files.set(id, { name: file.name, data: Buffer.from(await file.arrayBuffer()) });
        if (!missingId) order.push(id);
        return Response.json({ status: "ok", fileid: id });
      }
      const params = new URLSearchParams(body);
      assert.equal(params.get("at"), "token");
      if (path === "/edit-deletefile") {
        calls.push("delete");
        const id = params.get("fileid");
        assert.ok(![fields.cardLogoFileId, fields.embedLogoFileId].includes(id));
        files.delete(id);
        order = order.filter((x) => x !== id);
        return Response.json({ status: "ok" });
      }
      const ids = params.getAll("fileIds[]");
      calls.push(ids.join() === order.join() || missingId ? "save" : "sort");
      if (failSave) return new Response("error");
      if (!missingId) order = ids;
      tags = lostTags ? [] : params.getAll("tagids[]");
      for (const k of Object.keys(fields)) fields[k] = params.get(k);
      saved = true;
      return new Response(null, { status: 303 });
    },
  });
  return {
    calls,
    fields,
    files,
    order: () => order,
    tags: () => tags,
    run: (inputs) => updateMetadata({ mod: "tradersoverhaul", ...inputs }, client, root, () => {}),
  };
}

test("empty selection and invalid second catalog cause zero writes", async () => {
  const s = site({ missingTag: true });
  await assert.rejects(s.run({}), /select/i);
  assert.deepEqual(s.calls, []);
  await assert.rejects(s.run({ mod: "all", tags: true }), /seraphqol/);
  assert.deepEqual(s.calls, ["read", "read"]);
});

test("selective title edit preserves tags, other fields and file order", async () => {
  const s = site();
  await s.run({ title: true });
  assert.equal(s.fields.name, "Traders Overhaul");
  assert.equal(s.fields.summary, "Original");
  assert.equal(s.fields.side, "both");
  assert.deepEqual(s.tags(), ["500"]);
  assert.deepEqual(s.order(), ["1", "2", "3"]);
  assert.deepEqual(s.calls, ["read", "save", "read"]);
  await s.run({ tags: true, links: true, short_description: true });
  assert.equal(s.tags().length, 3);
  assert.match(s.fields.issueTrackerUrl, /Traders/);
  s.tags().reverse();
  s.calls.length = 0;
  await s.run({ tags: true, links: true, short_description: true });
  assert.deepEqual(s.calls, ["read"]);
});

test("save and reload uploads before sorting, then no writes on repeat", async () => {
  const s = site();
  await s.run({ screenshots: true });
  assert.deepEqual(s.calls, ["read", "upload", "upload", "upload", "upload", "save", "read", "sort", "read"]);
  assert.deepEqual(s.order(), ["1", "2", "4", "5", "6", "7", "3"]);
  s.calls.length = 0;
  await s.run({ screenshots: true });
  assert.deepEqual(s.calls, ["read"]);
});

test("a failed save or missing attachment prevents ordering and deletion", async () => {
  for (const failure of [{ failSave: true }, { missingId: true }]) {
    const s = site(failure);
    await assert.rejects(s.run({ screenshots: true }));
    assert.ok(!s.calls.includes("sort") && !s.calls.includes("delete"));
  }
});

test("retry reuses persisted uploads and switches logo before deletion", async () => {
  const s = site({ interrupt: true, wrongLogo: true });
  await assert.rejects(s.run({ moddb_logo: true }));
  await s.run({ moddb_logo: true });
  assert.equal(s.calls.filter((x) => x === "upload").length, 1);
  assert.equal(s.fields.cardLogoFileId, "4");
  assert.deepEqual(s.order(), ["4", "2", "3"]);
  assert.ok(!s.files.has("1"));
});

test("update_everything verifies HTML, links, tags, files and repeats without a write", async () => {
  const s = site();
  await s.run({ update_everything: true });
  assert.equal(s.fields.text, "<p>Hello &amp; welcome</p>");
  assert.equal(s.fields.issueTrackerUrl, config.links.issueTrackerUrl);
  assert.equal(s.tags().length, 3);
  assert.deepEqual(s.order(), ["1", "2", "4", "5", "6", "7", "3"]);
  s.calls.length = 0;
  await s.run({ update_everything: true });
  assert.deepEqual(s.calls, ["read"]);
});

test("cover replacement retains other slides; only screenshots removes extras", async () => {
  const s = site({ extra: true });
  s.files.get("2").data = s.files.get("1").data;
  await s.run({ cover: true });
  assert.deepEqual(s.order(), ["1", "4", "8", "3"]);
  assert.equal(s.files.has("2"), false);
  s.files.get("8").data = s.files.get("1").data;
  await s.run({ screenshots: true });
  assert.equal(s.files.has("8"), false);
  assert.deepEqual(s.order(), ["1", "4", "5", "6", "7", "9", "3"]);
});

test("ambiguous protected cover prevents deletion and missing tags stop uploads", async () => {
  const s = site();
  s.files.get("2").name = "other.jpg";
  await assert.rejects(s.run({ screenshots: true }), /cover/);
  assert.deepEqual(s.calls, ["read"]);
  const other = site({ lostTags: true });
  await assert.rejects(other.run({ update_everything: true }), /tagids/);
  assert.deepEqual(other.calls, ["read", "save", "read"]);
});

test("all validates 101 characters on second mod before login", async () => {
  const s = site();
  const filename = path.join(second, "moddb.json");
  fs.writeFileSync(filename, JSON.stringify({ ...config, shortDescription: "a".repeat(101) }));
  try {
    await assert.rejects(s.run({ mod: "all", short_description: true }), /seraphqol.*100/);
    assert.deepEqual(s.calls, []);
  } finally {
    fs.writeFileSync(filename, JSON.stringify(config));
  }
});
