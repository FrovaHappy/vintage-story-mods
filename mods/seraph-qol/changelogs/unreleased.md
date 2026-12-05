# Unreleased

### Added
- **Compass HUD (`CompassHudRenderer`, `CompassPlanner`, `CompassGeometry`, `SeraphQoLCompassPatches`)**: Borderless, minimalist gold strip with outward arrowheads, a reusable SVG diamond for the eight cardinal/ordinal bearings, localized uppercase labels, projected own map waypoints with their real icons and colors, and the distance of the centered waypoint. Configurable ordinals, waypoints, unpinned waypoints, maximum waypoint distance, vertical offset, horizontal margin, scale and opacity. The block info HUD is moved down through a bounded Harmony transpiler that is skipped automatically if another mod already patched the same method.

### Changed
- **Beehive HUD placement (`BeehiveAlertRenderer`, `SeraphQoLClientConfig`)**: Replaced the configurable corner card with a fixed bottom-center blue bee above the hotbar; and moved the distance number above the icon.

