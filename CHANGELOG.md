# Changelog

## Unreleased

### 0.2.10

- Match Enshrouded’s UI scale in the F9 manager and pixel-drawn overlays, and improve text containment across the layout.
- Add local health bar color presets, a custom hex color, a live preview, and a reset to the original red.
- Open the selected avatar’s folder when F9 opens and show expansion indicators for nested folders.
- Add a local Custom Avatars folder with PNG validation and refresh. Share content IDs through party updates and use the silhouette when the receiving client lacks the matching image.

### 0.2.9

- Rename the profile reset button to Use Steam name.
- Group avatars into expandable folders based on the supplied portrait categories and open the selected avatar’s folder by default.
- Increase party HUD avatars from 20 × 20 to 30 × 30 logical pixels and center them in the existing rows.
- Hide party UI on loading, title, and main-menu screens. Save and close active HUD placement and resume the HUD when gameplay returns.
- Keep the displayed party roster through temporary loading and continue live health and online updates.

## 0.2.8

- Add 28 supplied Survivor portraits to the local avatar catalog, with square PNG copies for offline use.

- Use a responsive, scrollable personal avatar grid with a consistent selection border and full names on hover.
- Resolve Survivor portraits through verified native game UI art references or local PNGs and preserve their aspect ratios.
- Save and synchronize stable portrait IDs even when a server or client lacks the catalog. Show the silhouette when art is unavailable.
- Wrap long avatar labels and narrow F9 button captions while keeping the existing theme.
- Show personal avatars in party management and fit long HUD names to the width next to the status.

## 0.2.7

- Arrange personal picture choices in two rows and remove the group picture.
- Add an Esc save hint beside Move Party HUD.
- Move the Available Players search label above the search box.

## 0.2.6

- Select a personal HUD icon and set a custom display name in F9. Both preferences are saved locally and synchronized to the party server.
- Notify invited players with a toast that identifies the inviter and party and points them to F9.

## 0.2.5

- Party leaders can select a shared group profile picture from F9. Party members see it beside the party name in the HUD.
- Display the installed KilnParty version in F9 and publish release bindings so Kiln can identify the installed archive.

## 0.2.4

- Automatically save HUD placement when the player releases a drag or exits placement. Escape now finishes placement.
- Load Enshrouded's native UI star for the party leader, with a text star fallback.
- Keep the existing silhouette while Survivor portrait sources are investigated.

## 0.2.3

- Show each player's platform display name in the HUD, party manager, and invitations. Keep the last known name for offline party members. Show “Name unavailable” when Kiln has no name.
- The pinned Kiln API does not expose Enshrouded's “Use Character Name” setting or the chosen character name.

## 0.2.2

- Show SteamID64 on the roster and the HUD when Kiln supplies it. Retain the last known ID for offline party members.
- Use a transparent Kiln theme during HUD placement so the game remains visible.

## 0.2.1

- Start the party window closed. Create the placement screen and its shortcut listener only after the player selects Move Party HUD.

## 0.2.0

- Added player-level party management and invitations that require acceptance. Membership changes and leader controls are validated on the server.
- Added the F9 party window and /partydev gui, with a roster, player picker, invitation actions, and leader controls.
- Added drag placement, a preview, reset, and a saved client-side HUD position.
- Replaced platform names in the HUD and management window with neutral labels while actual character names remain unverified. Kept generic icons.
- Kept admin-only restrictions on the existing direct-add and remove test commands.

## 0.1.0

- Scaffolded the mod from the official Kiln code-mod template and set up a matching local toolchain and dedicated server.
- Added an in-memory server roster, initial HUD, and temporary commands.
- Verified dedicated-server loading, hot reload, and three server-side tests.
