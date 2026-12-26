# Unreleased

- Aligned gear icons with prices at 90% of the font size and added proportional spacing around gear and trend icons.

- Translated trade and directory messages control icon placement, emphasis and value order. Item and trader names display literally.

- The mod selector identifies the Settings host and version. Search results render above icons and scrollbars.

- Star favorite settings, switch to basic view and export or review shared settings JSON before saving.
- Add items or blocks to saturation groups and item value overrides from the local catalog or your hand. Preview trailing wildcards without expanding them.

- Expand a rule in Review changes to compare JSON values by path. Revert restores the entire setting.

- Fixed a crash when moving the pointer in Review changes.

- Blocked settings keep their controls. Click the label to find the prerequisite highlighted in the tooltip.

- Settings now explains prosperity prerequisites and previews base price changes. Review edits by JSON path, revert a setting or undo and redo draft changes before saving.

- **Known issue** (reported by the user in chat, 2026-12-25): four stacks of two flax seeds show a quote of 6 gears instead of the expected maximum of 4 at the reported two-for-one rate. The final payment remains unverified.

- Trade prices use a gold gear, a bent arrow before returned quantities and solid trend triangles without compass letters.

- **Interface icons (`SystemUI`)**: price trends, lot rates, returned units, settings navigation and save confirmation use graphical icons. Plain tooltips use signed percentages and localized exchange rates.

- Edit prosperity, requests, saturation groups, saturation caps and item values in Advanced settings. Hover over a JSON key to highlight its TypeScript declaration. Both panes show descriptions and limits in tooltips. Use `{ }` to format, apply to the draft, then save in Settings. Players without admin access can inspect and copy the rules.
- Search settings by name, help, category or JSON key. Filter for pending changes, saved customizations or server rules.

- **Shared settings**: Support client-only mods such as Seraph Atlas in the same settings dialog.
