# KilnParty testing

## Unreleased 0.2.10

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
