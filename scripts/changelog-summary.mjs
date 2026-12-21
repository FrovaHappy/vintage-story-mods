const categories = ["Added", "Changed", "Deprecated", "Removed", "Fixed", "Security"];
const marker = /^<!-- change: ([A-Z][A-Z0-9-]*); action: (add|update|fix|remove|replace|discard|internal)(?:; with: ([A-Z][A-Z0-9-]*))?(?:; summary: (.+))? -->$/;

export function applyChanges(changes, markdown, version) {
  let category, pending;
  for (const raw of markdown.split(/\r?\n/)) {
    const line = raw.trimEnd();
    if (!line) continue;
    if (!pending && /^# (Unreleased|Release v\S+ \(\d{4}-\d\d-\d\d\))$/.test(line)) continue;
    const heading = /^#{2,3} (.+)$/.exec(line);
    if (!pending && heading && categories.includes(heading[1])) {
      category = heading[1];
      continue;
    }
    if (!pending && category && (pending = marker.exec(line))) continue;
    if (!pending || !/^- \S/.test(line)) throw new Error(`Invalid changelog entry in ${version}: ${line}`);
    const [, id, action, target, summary = line.slice(2)] = pending;
    pending = null;
    const previous = changes[id];
    if (previous && (previous.status !== "active" || ["add","remove","internal"].includes(action))) {
      throw new Error(`Duplicate or inactive change: ${id}`);
    }
    if (!previous && ["update", "discard", "replace"].includes(action)) {
      throw new Error(`Unknown change: ${id}`);
    }
    const attributions = [...new Set([...(previous?.attributions ?? []), ...(line.match(/reported by [^)\n]+/gi) ?? [])])];
    if (action === "replace") {
      if (target === id || changes[target]?.status !== "active") throw new Error(`Invalid replacement for ${id}`);
      changes[target].attributions = [...new Set([...changes[target].attributions, ...attributions])];
    } else if (target) throw new Error(`Unexpected replacement for ${id}`);

    changes[id] = {
      status: ({discard:"discarded", replace:"replaced", internal:"internal"})[action] ?? "active",
      category: previous?.category ?? (action === "remove" ? "Removed" : action === "fix" ? "Fixed" : category),
      introduced: previous?.introduced ?? version,
      updated: version,
      summary,
      attributions,
      ...(target && { replacedBy: target }),
    };
  }
  if (pending) throw new Error(`Missing changelog bullet for ${pending[1]}`);
}

export function renderSummary(changes) {
  return categories.flatMap(category => {
    const bullets = Object.values(changes)
      .filter(change => change.status === "active" && change.category === category)
      .map(({summary, attributions}) => {
        const credits = attributions.filter(text => !summary.includes(text)).map(text => ` (${text})`).join("");
        return `- ${summary}${credits}`;
      });
    return bullets.length ? [`## ${category}\n\n${bullets.join("\n")}`] : [];
  }).join("\n\n");
}
