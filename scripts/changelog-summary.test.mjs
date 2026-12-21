import test from "node:test";
import assert from "node:assert/strict";
import { applyChanges, renderSummary } from "./changelog-summary.mjs";

test("summaries distinguish abandoned experiments, replacements and stable removals", () => {
  const state = {};
  const apply = (id, action, text, target = "") => applyChanges(state,
    `## Added\n<!-- change: ${id}; action: ${action}${target} -->\n- ${text}`, "1.0.0-dev.0");
  apply("A", "add", "Old (reported by @tester)");
  apply("A", "update", "Current");
  apply("B", "add", "Temporary");
  apply("B", "discard", "Gone");
  apply("C", "remove", "Legacy");
  apply("D", "internal", "Technical");
  apply("E", "add", "Obsolete");
  assert.throws(() => apply("E", "replace", "Unknown", "; with: X"));
  apply("E", "replace", "Replaced", "; with: A");
  assert.throws(() => apply("A", "add", "Duplicate"));
  assert.throws(() => apply("X", "update", "Missing"));
  assert.equal(renderSummary(state), "## Added\n\n- Current (reported by @tester)\n\n## Removed\n\n- Legacy");
});
