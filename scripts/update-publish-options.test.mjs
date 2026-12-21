import test from "node:test";
import assert from "node:assert/strict";
import {
  collectPublishTags,
  compareVersionsDesc,
  parsePublishTag,
  renderOptionsBlock,
  replaceGeneratedOptions,
} from "./update-publish-options.mjs";

const WORKFLOW = `on:
  workflow_dispatch:
    inputs:
      tag:
        type: choice
        options:
          # BEGIN MODDB_PUBLISH_TAGS
          - seraphqol-v0.5.2
          # END MODDB_PUBLISH_TAGS
      other: value
`;

test("parsePublishTag only accepts known mods and valid versions", () => {
  assert.deepEqual(parsePublishTag("seraphqol-v0.5.4"), {
    modId: "seraphqol",
    version: "0.5.4",
  });
  assert.deepEqual(parsePublishTag("tradersoverhaul-v1.0.0-dev.2"), {
    modId: "tradersoverhaul",
    version: "1.0.0-dev.2",
  });
  assert.equal(parsePublishTag("seraphui-v0.1.1"), null);
  assert.equal(parsePublishTag("seraphqol-0.5.4"), null);
  assert.equal(parsePublishTag("seraphqol-v1.0.0-dev.x"), null);
  assert.equal(parsePublishTag(""), null);
});

test("compareVersionsDesc orders newest first and puts prereleases below stable", () => {
  const tags = [
    "seraphqol-v0.5.3",
    "seraphqol-v0.5.10",
    "seraphqol-v0.5.4-dev.1",
    "seraphqol-v0.5.4",
    "seraphqol-v0.5.2",
  ];
  assert.deepEqual(tags.sort(compareVersionsDesc), [
    "seraphqol-v0.5.10",
    "seraphqol-v0.5.4",
    "seraphqol-v0.5.4-dev.1",
    "seraphqol-v0.5.3",
    "seraphqol-v0.5.2",
  ]);
});

test("collectPublishTags deduplicates, groups by mod and caps each list", () => {
  const tags = collectPublishTags({
    existingTags: [
      "seraphqol-v0.5.2",
      "seraphqol-v0.5.3",
      "tradersoverhaul-v0.3.0",
      "seraphui-v0.1.1",
      "garbage",
    ],
    manifestTags: ["seraphqol-v0.5.4", "tradersoverhaul-v0.3.1", "seraphqol-v0.5.3"],
    limit: 2,
  });
  assert.deepEqual(tags, [
    "seraphqol-v0.5.4",
    "seraphqol-v0.5.3",
    "tradersoverhaul-v0.3.1",
    "tradersoverhaul-v0.3.0",
  ]);
});

test("replaceGeneratedOptions rewrites only the marked block and keeps indentation", () => {
  const updated = replaceGeneratedOptions(WORKFLOW, [
    "seraphqol-v0.5.4",
    "tradersoverhaul-v0.3.1",
  ]);
  assert.match(updated, /# BEGIN MODDB_PUBLISH_TAGS/);
  assert.match(updated, /          - seraphqol-v0\.5\.4/);
  assert.match(updated, /          - tradersoverhaul-v0\.3\.1/);
  assert.doesNotMatch(updated, /seraphqol-v0\.5\.2/);
  assert.match(updated, /      other: value/);
  assert.equal(renderOptionsBlock(["a"], "  "), "  # BEGIN MODDB_PUBLISH_TAGS\n  - a\n  # END MODDB_PUBLISH_TAGS");
});

test("replaceGeneratedOptions preserves CRLF line endings", () => {
  const crlf = WORKFLOW.replace(/\n/g, "\r\n");
  const updated = replaceGeneratedOptions(crlf, ["seraphqol-v0.5.4"]);
  assert.ok(updated.includes("type: choice\r\n"));
  assert.doesNotMatch(updated, /[^\r]\n/);
});

test("replaceGeneratedOptions fails loudly when markers are missing", () => {
  assert.throws(
    () => replaceGeneratedOptions("on: {}\n", ["seraphqol-v0.5.4"]),
    /Markers not found/,
  );
});
