# KilnParty testing

## 0.2.25 (pending manual in-game testing)

- [ ] Change parties, transfer leadership and remove a target while F9 confirmation is open. Verify stale requests fail and fresh commands still work.
- [ ] Block the avatar directory, refresh, restore access and retry. Verify the previous list survives.
- [ ] Check idle to active transitions, delayed quest XP, busy retries, world rollback and reload. Compare HUD and invitation visibility across menus.

## 0.2.24 (pending manual in-game testing)

- [ ] Press Ctrl+F9 in gameplay before opening Greeneye's Autoloot (Shift+L), then close the external menu and press Ctrl+F9 again. Confirm the HUD restores its exact saved position and size.
- [ ] While hidden, open F9, confirm management and invitation toasts still work, and confirm Move Party HUD displays its preview. Closing the placement editor must not unhide the normal roster.
- [ ] Verify plain F9 remains distinct, the shortcut is rebindable in Kiln Keys, and loading/menu suppression still applies.

## 0.2.23 (pending manual in-game testing)

- [ ] Open the Kiln menu, Creative, and other Kiln-managed mod screens/windows over the party roster. Verify the roster never obscures the menu and returns in its saved position when the menu closes.
- [ ] Verify Move Party HUD still displays the preview, resize handle and hint; save with Escape and reopen the editor.
- [ ] Repeat loading/fast travel tests and confirm roster suppression is unchanged.
- [ ] Confirm native invitation toasts appear independently over supported menus; test valid, canceled and expired invites across loading, duplicate prevention, and accept/decline using matching client/server packages.
- [ ] Third-party renderers outside Kiln's window/input capture API require separate testing; no universal z-order control is exposed.

## 0.2.21

Pending manual in-game testing.

- [ ] Verify F9 opens Party Controls, sharing is inside that section and members see it read-only.
- [ ] Time a ten-second invitation. Press F9 early on the next invite and confirm the toast clears and Accept and Cancel remain available.
- [ ] Use two players below level cap. Enable Share XP, Share combat XP, Enable logging, Log all XP and Log every share at multiplier 1. Compare numerical XP before and after single kills near and far, switch killers and repeat after transferring leadership.
- [ ] Check the server log for Party XP observed and Party XP gain. Compare each distant award to the recipient payment status. No combat gain means no reported amount to share. Confirm nearby awards are not duplicated and None events do not repeat.
- [ ] Repeat with rapid kills and combat sharing off. Disable verbose logging after testing.

## 0.2.20 (local only)

Pending manual in-game testing.

- [ ] Open F9 to Party Controls. Check Party Sharing without a party, as a member and as leader at different UI scales.
- [ ] Change profile then apply sharing immediately. Check Discard Changes, reopening F9, transfer and stale edit rejection.
- [ ] Disable Share XP while sharing books and discoveries. Verify no bonus XP on a server supporting suppressed grants.
- [ ] Join or leave and rejoin during the five-second quest delay. Check no old reward arrives. Verify self-share only works solo.

## 0.2.19

Pending manual in-game testing.

- [ ] Create two parties and confirm changing one party's settings does not affect the other.
- [ ] Check member read-only controls, leader transfer, stale edits, all defaults, and immediate Apply Sharing Settings without rebooting.
- [ ] Compare near and distant combat XP, quest XP with Double Quest XP on/off, multiplier at 0, 1 and 10, lore, discoveries, announcements, and diagnostics.

## 0.2.18

Pending manual in-game testing.

- [ ] On Kiln dev.33.11, test with two party members across the map and an unrelated player. Test combat XP near and far, several kills in one step, mining, lore, discovery, and active quest progress.
- [ ] Check unsupported inventory or named-query objectives and confirm no quest is started or rewarded twice by mirrored knowledge.
- [ ] Leave a party during sharing, reconnect, and change each server config switch. Confirm offline and unrelated players receive no KilnParty grants.

## 0.2.17

Pending manual in-game testing.

- [ ] On Kiln dev.33.11, check F9 window sizing, avatar art, toast placement, roster synchronization, and HUD placement after loading transitions.

## 0.2.16

Pending manual in-game testing.

- [ ] Close F9 from another tab, reopen it, and confirm Party Controls is selected.
- [ ] Send an invitation, check the default Kiln toast, open F9 while it is visible, and accept or cancel the invitation. Repeat after the toast expires and verify expired invitations cannot be accepted.

## 0.2.15

Pending manual in-game testing.

- [ ] Check the repaired slot border, centered button labels, alphabetized categories, and game font.
- [ ] Drag the HUD corner, test each size preset and both resets, and confirm preferences persist after restart.
- [ ] Compare white health numbers across the HUD and previews, including bright custom colors.

## 0.2.14

Pending manual in-game testing.

- [ ] Compare the centered F9 window with the F7 Creative menu. Check resize, game UI scale, and independent scrolling.
- [ ] Verify heads and hoods remain visible in the grid, selected avatar, HUD preview, and roster. Check corner and divider proportions at several window sizes.
- [ ] Verify native F9 Save/Close and Esc Close hints with keyboard and mouse. Check standard-player access, saved profiles, and party management.

## 0.2.13

Pending manual in-game testing.

- [ ] Open F9 as a standard player and check all three columns simultaneously at 1920 × 1080. Repeat at smaller, larger, and ultrawide resolutions and with different game UI scales.
- [ ] Verify independent scrolling, clipped hit targets, seven aligned avatar slots per row at 1080p, and nested categories. Compare frame and slot artwork with the supplied reference.
- [ ] Change avatar, draft display name, and health bar color. Confirm the lower-right preview updates and retains outlined health values and the leader indicator where applicable.
- [ ] Verify F9 Save / Close, Esc Close, HUD placement, loading-screen suppression, invitations, and offline member retention. Check saved and synced avatar IDs, including custom avatars and missing-image fallback.

## 0.2.12

Pending manual in-game testing.

- [ ] Check the three-panel layout and the narrow-window navigation at different game UI scales. Expand nested categories, scroll each column, and check square alignment and clipped input.
- [ ] Preview a profile outside and inside a party. Change the draft display name, avatar, and health color. Compare the rendered row with actual level, health, and leadership where available.
- [ ] Verify F9 and Escape behavior, existing saved icons, and the missing portrait fallback on a clean package install.

## 0.2.11

Pending manual in-game testing.

- [ ] Scroll F9 with multiple nested folders expanded. Check that the title and close button remain stationary, artwork and controls stay within the viewport, and clipped controls do not respond to clicks outside it.
- [ ] Compare the health preview and the HUD at low, high, and zero health, with bright and dark custom colors. Check for continuous fill and centered white outlined numbers.
- [ ] Check shrine and Flame Altar fast travel, joining, world loading, respawn, disconnect, and return to the main menu. Confirm all party UI hides during transitions and that the HUD returns with F9 closed.

## 0.2.10

- [ ] In F9, test the smallest usable window and narrow, wide, and high-DPI displays. Check controls, long unbroken names, the profile inputs, the avatar folder disclosure indicators, and scroll access to all sections.
- [ ] Change Enshrouded's UI scale in game. Check F9, notifications, HUD, placement preview, and saved position. Change Kiln's match setting and verify the native F9 behavior.
- [ ] Switch between all health colors, enter valid and invalid hex values, and verify live preview, numeric contrast, deceased status, reset, and persistence after restart.
- [ ] Use three clients with a matching custom PNG, a byte-identical copy with a different name, and a differently encoded or absent copy. Confirm silhouettes on the unmatched client, then add the exact file and refresh without reconnecting.
- [ ] Open the avatar directory from F9 and refresh nested folders containing valid, corrupt, and oversized images. Reopen F9 and verify the selected folder expands.

## 0.2.9 GUI and HUD

- [ ] Expand and collapse Default Icons and the Survivor categories. Verify only the selected branch opens by default and that all expanded grids align as the window and UI scale change.
- [ ] Check that the larger portraits fit the original HUD rows, the leader star remains separate, and names, levels, and health bars align.
- [ ] With F9 open or the HUD being dragged, join a world, fast travel, respawn, and return to the main menu. At each detected loading screen, check HUD, window, placement, input capture, and notice visibility. After gameplay resumes, check the saved position, unchanged party membership, updated health and online status, and that F9 remains closed.

## Avatar grid

- [ ] Resize the F9 window and change UI scale. Verify the avatar grid reflows, scrolls vertically, keeps cells aligned, and highlights the chosen avatar.
- [ ] Verify long custom names wrap in F9 and fit beside the status in the HUD. Check the leader star and confirm buttons at narrow widths.
- [ ] With an approved portrait catalog on both clients and none on the server, select the same portrait on two clients and check the HUD and party manager with local game art or approved packaged PNGs. Restart one client and verify its selection is restored. Check the silhouette fallback with a missing portrait.

## 0.2.6 profiles and invitations

- [ ] With two clients, change the personal picture and display name from F9 and verify both HUDs update. Check that the selected icon replaces the silhouette beside the name.
- [ ] Restart the client and reconnect. Verify the local profile is restored and shared again. Verify Use Steam name and Default silhouette reset their respective settings.
- [ ] Send an invitation through F9 and through chat. Verify only the recipient sees a toast, including with F9 closed, and duplicate or rejected invitations produce no toast.

## 0.2.4 HUD

- [ ] Drag the HUD, release the mouse, and verify the saved location after relaunch. Repeat with Esc, a disconnect, and a server or party change.
- [ ] Reuse a 0.2.3 placement file, reset the position, and verify gameplay input returns after placement closes.
- [ ] Check that the game star appears only on the leader and follows transfers. Confirm the offline leader retains the star.
- [ ] Verify the text star fallback on a client where the game UI art is unavailable.

## 0.2.3 display names

- [ ] Verify the HUD, party manager, and invitations show the platform display name. Verify an offline member keeps their last known name and the player picker filters by display name.

## 0.2.2 display checks

- [ ] Check that the HUD and management window show the same full SteamID64. Disconnect and verify the offline row retains the last known ID.
- [ ] Enter placement mode and verify the scene and HUD remain visible. Drag, save, and cancel with each Kiln look setting.

## 0.2.1 launch regression

- [ ] Launch the client with KilnParty enabled. Verify the party window, placement preview, and input capture are absent.
- [ ] Press F9. Verify the party window opens and placement begins only after clicking Move Party HUD.
- [ ] Exit placement, then verify gameplay input is restored.

## 0.2.0 verification

- [x] Built the permissions and HUD placement implementation against Kiln MDK 0.2.0-dev.32.18.
- [x] Built and packaged the integrated 0.2.0 mod. Manifest lint reported zero errors and warnings, plus a notice that a license was unspecified. NuGet vulnerability metadata was unavailable.
- [x] Ran four roster tests offline against the built assembly. They cover duplicate membership, authorization, leader departure and transfer, invitation consent and expiry, cancellation, and cross-party access.
- [ ] Verify 0.2.0 loads on a dedicated server and both game clients.
- [ ] With two standard players, open the GUI via F9 and /partydev gui. Create a party, invite, decline, invite again, accept, then verify the HUD and health updates.
- [ ] Verify members cannot remove players or disband. Transfer leadership, then confirm remove and disband with the new leader.
- [ ] Disconnect and reconnect a member and verify online status, cleared offline vitals, and a restored roster within the running server. Check that an unrelated player cannot see the roster.
- [ ] Use Move Party HUD in and out of a party. Verify pointer capture, Reset, gameplay input restoration, restart persistence of HUD position, and viewport clamping at a smaller resolution.
- [ ] Compare actual in-game names and specialization data to the API when supported. This build uses character labels and generic icons.
- [ ] Verify Warden integration and durable party storage in a future implementation. Both are currently absent.

The earlier 0.1.0 dedicated-server load and hot-reload results apply to that release. The local server stayed stopped during the 0.2.0 update.

