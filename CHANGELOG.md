# Changelog

## Unreleased

### 0.2.25

- Bind F9 removal and disband confirmations to the current party. Update clients and server together.
- Keep the last avatar catalog after a failed scan and allow a manual retry.
- Skip idle progression scans, share play-state checks and remove unused icon and wrapping helpers.

## 0.2.24

- Add a rebindable Ctrl+F9 shortcut to hide or restore the party HUD for the current mod session without changing its saved position or size.
- Keep F9 management, native invitation toasts, automatic menu/loading suppression, and the HUD placement preview independent of manual visibility.

## 0.2.23

- Keep the party roster on Kiln's native background play-HUD layer. Suppress it while the Kiln menu or an input-capturing mod screen/window is open, so the HUD cannot obscure those menus; restore it when the menu closes.
- Preserve the move/resize preview when its own screen captures input, and keep loading suppression and native invitation toasts independent of roster visibility.
- Native rendering places the roster under Kiln-managed windows; arbitrary third-party rendering outside Kiln's UI is not controllable through the supported API. Actual client layering needs live verification.

## 0.2.22 (local only)

- Restore native Kiln `Hud.Toast` for party invitations and profile warnings/errors; remove KilnParty's custom notification renderer.
- Use the configured inviter display name and native multiline title/body; keep notifications independent of party HUD rendering and menu focus.
- Fetch current pending invitations from the server once per second during playable client sessions; revalidate after loading, reject stale responses and deduplicate per invitation ID.
- Preserve party management, consent, permissions, and loading HUD suppression. Network channel version 5 requires matching client/server builds.
- Installed runtime dev.33.42 / API 0.2.82 confirms `Hud.Toast(string, ToastKind, double)`; the API has no exposed toast z-order, dismissal or focus options. Menu coverage needs a live client check.

## 0.2.21

- Return Sharing Settings to Party Controls and remove the separate tab from the local 0.2.20 build.
- Show invitations in the KilnParty overlay for ten seconds or until F9. Keep the invitation available to accept or cancel.
- Request native XP feedback for shared combat awards without resharing the event. Wait up to two seconds for progression availability and retry explicit busy refusals up to three times.
- Include the recipient, amount, source, attempt and result in payment diagnostics.

## 0.2.20 (local only)

- Move sharing to its own F9 Party Sharing tab. Keep Party Controls as the opening tab and allow leaders to discard pending edits.
- Separate sharing requests from profile and party action throttling. Invalidate stale settings on leadership transfer.
- Suppress mirrored knowledge XP even with sharing off when Kiln supports it. Restrict self-share testing to one-person parties.
- Freeze delayed XP recipients at the first gain and prune queued XP and knowledge when a player leaves.

## 0.2.19

- Add leader-only per-party Sharing Settings in F9 with read-only member views, verified leadership, and revision-checked live updates.
- Add default-enabled core sharing, multiplier, quest and combat XP sharing controls, announcements, logging and opt-in diagnostics.
- Delay ordinary shared quest XP for five seconds and avoid sharing it to recipients whose matching quest is already completed or rewarded.

## 0.2.18

- Add server-controlled, default-enabled same-party sharing of supported quest knowledge, lore, discoveries, and combat, mining and item-set XP.
- Preserve normal quest eligibility and game-calculated quest rewards. Coalesce same-step combat awards to reduce duplicates.
- Keep shared progress confined to online members of the current party.

### 0.2.17

- Migrate the development baseline to official Kiln 0.2.0-dev.33.11 and mod API 0.2.66.
- Keep the F9 window explicitly in Kiln's game look.
- Read bundled avatar and GUI artwork through Context.Files for folder and .kiln installs.

## 0.2.16

- Open Party Controls by default on F9.
- Use Kiln's built-in toast with default settings for incoming invitations.
- Show incoming invitations at the top of Party Controls with Accept and Cancel actions, including after the toast expires.

## 0.2.15

- Move HUD placement and size controls into Party Controls. Add four size presets, proportional drag resizing, and independent size and position resets.
- Discover and sort sibling avatar folders while preserving existing avatar identifiers.
- Repair the normal slot top border from its original artwork and center action captions.
- Improve white health number contrast across all presets and custom colors. Use the game font in the F9 window.

## 0.2.14

- Return F9 to a centered, resizable window with separate navigation, section controls, profile, and live HUD preview.
- Fit the entire avatar image with top padding and a common anchor for slots and previews.
- Preserve ornament proportions in panel frames, folder and slot artwork, and dividers. Use native F9 and Esc keycap hints.

### 0.2.13

- Replace the F9 popup with a full-screen layout with fixed navigation, independently scrolling section and profile content, and a versioned heading and shortcut footer.
- Use the supplied GUI frames, buttons, dividers, folders, and slot artwork. Show up to seven inventory slots per row and bundle 14 default icons and 28 Survivor portraits in their supplied categories.
- Keep the selected avatar details and live player HUD preview in the right panel. Retain saved avatar IDs and local custom avatar support.

### 0.2.12

- Redesign F9 with charcoal and muted gold panels for avatar categories, inventory-style slots, and independently scrolling settings.
- Add 14 original parchment-gold silhouettes and reusable folder, disclosure, and selection-corner textures. Retain legacy shape IDs.
- Anchor a live HUD row preview under the settings, using the draft display name, current avatar and health color, and available player vitals.
- Exclude unverified Survivor PNGs from the ZIP while preserving the local catalog and portrait files.

### 0.2.11

- Put the F9 content in a single clipped scrolling region below the stationary window title. Keep custom art inside the visible viewport.
- Draw every health bar and preview with a continuous fill and centered white values with a dark text outline.
- Hide party UI when Kiln reports the native no-UI state, which its screen-kind summary counts as in-game. Resume the HUD without reopening F9.

## 0.2.10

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

