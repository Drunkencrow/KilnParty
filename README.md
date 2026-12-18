# KilnParty

KilnParty is an MMO-style party HUD and management window for Enshrouded. The dedicated server owns membership and sends party updates to its members. The client draws the HUD and stores its own HUD position.

## Install and open

1. Upgrade both the server and each test client to the same KilnParty package. Version 0.2.16 targets Kiln 0.2.0-dev.32.18 and mod API 0.2.46. Replace the old party mod on both sides before joining. Import the published ZIP through the Kiln launcher to record which archive you installed, then refresh the update check.
2. Press **F9** in game, or enter **/partydev gui** in Enshrouded text chat. F9 can be rebound in Kiln's Keys menu and works with server text chat disabled.
3. Create a party, find a player under **Available Players**, and send an invitation. The recipient gets a standard Kiln toast. F9 opens Party Controls and shows pending incoming invitations at the top with Accept and Cancel actions.

In **F9 → Personal Picture**, choose the icon beside your name. In **Your Profile**, save a custom display name of up to 30 characters. **Use Steam name** restores the default. The profile stays with your local Kiln profile and is shared with the party server when you connect.

### Survivor portrait assets

The supplied artwork pack provides 14 default icons and 28 stylized portraits. Assistants, Craftspeople, and Villagers are separate categories. The independent Survivors category is empty until it has its own portrait files. KilnParty packages the final artwork and catalog under the mod’s assets directory. Development references, source atlases, and custom player images stay outside the ZIP. The client loads packaged PNGs through Kiln’s image loader. The server relays stable IDs, including IDs from earlier releases. The client shows the silhouette when a selected image is missing.

KilnParty is a free, unofficial fan project. Enshrouded and its artwork belong to Keen Games GmbH. The supplied portraits are stylized derivatives. Verify redistribution permission for the supplied pack before publishing it. [Keen Games fan project guidelines](https://seafile.keengames.com/f/fb6dd5e1ca764daf9a99/)

Every player can create, join, leave, invite, and configure their HUD. The leader can remove members, transfer leadership, or disband. Removing and disbanding through the GUI require confirmation. Invites expire in 60 seconds. The development shortcuts **/partydev add** and **/partydev remove** still require admin and party leadership. Leaving as leader through the legacy command disbands the party.

## Avatar browser and live preview

F9 opens a centered, resizable three-panel window. Its initial size is 1440 × 820 at UI scale 1. Kiln adapts it to the viewport and game UI scale. The footer uses native keycap hints. The left panel selects a section and the center panel scrolls through its controls. **Personal Picture** shows expandable avatar categories and square slots. The independently scrolling right panel shows profile settings and selected-avatar details, with a fixed HUD preview at the bottom. The preview uses the actual HUD row renderer with live vitals when available and example values otherwise.

Avatar and color changes save automatically. **F9** saves a draft name and closes the menu. **Esc** closes the menu. **Use Steam name** clears a custom name. The selected avatar remains compatible with earlier shape IDs, and the selected-avatar controls include the default silhouette.

## Custom avatars

Open **F9 → Personal Picture → Custom Avatars** and choose **Open Custom Avatar Folder**. On clients, KilnParty creates `CustomAvatars` under its private Kiln data directory (`ModContext.DataDirectory`). Add PNGs, optionally in subfolders, then choose **Refresh Custom Avatars**. Refresh runs in the background.

The custom loader accepts non-interlaced, 8-bit RGB, RGBA, and grayscale PNGs up to 512 × 512 pixels and 2 MiB. It scans up to 256 files, indexes up to 64 distinct images, and skips directory links. Images are matched by the SHA-256 of the full file. Clients need byte-identical copies. Other clients use the silhouette when their folder lacks a match. The server receives only the selected identifier, and custom image files stay outside the mod package.

## Accessibility and scaling

F9’s **Accessibility** section previews and saves the local health bar color. Choose a preset or enter a custom `#RRGGBB` color. **Reset to Default** restores the original red. Health values use white text. Bright colors are darkened to meet a 4.5:1 contrast ratio. Overlay HUD and toast text use the Kiln overlay font because the native game text API applies its own colors and lacks matching text measurement. These settings apply only to your client.

F9 uses Kiln’s game look. That look inherits Enshrouded’s UI scale unless the player disables **Match the game’s UI scale** in Kiln. Pixel-drawn overlays read `UiGameLook.Scale` each frame and apply it once. The pinned runtime falls back to a viewport-derived scale when it cannot read the game setting. The HUD fits inside the viewport and retains its saved relative position. The pinned GUI has no dedicated color picker, so custom colors use a hex field.

## UI Placement

Open **F9 → Party Controls** for HUD position and size. Select 75%, 100%, 125%, or 150%, or drag the lower-right handle in placement mode. Size and position are saved locally. Reset Size and Reset to Default Position work independently.

The F9 window shows the installed KilnParty version.

KilnParty uses the native top-level UI state, the raw HUD screen, and Kiln’s client-world state to hide the window, HUD, placement preview, and notices. Kiln classifies the raw NoUi screen as InGame, so the raw value matters during transitions. An active HUD drag is saved and placement closes. The HUD resumes in gameplay at its saved position, with F9 closed. The pinned API exposes no independent loading-overlay or fast-travel signal. If a transition continues to report Play with a visible HUD screen and a live client world, this build cannot distinguish it from gameplay. Party UI stays hidden when the screen read is unavailable.

The window starts closed. Open KilnParty and choose **Party Controls → Move Party HUD**. Drag the HUD and press **Esc** to finish. Releasing the mouse and exiting placement both save a changed position. **Reset to Default Position** clears the saved location. A preview roster appears while moving the HUD outside a party. Placement uses the existing client-profile preference file in the mod's Kiln data directory.

## Data and compatibility

The HUD and management window use the saved display name when set and the platform name otherwise. Offline party members keep their last known name. The pinned SDK does not expose Enshrouded's “Use Character Name” setting or the chosen character name.

The HUD loads Enshrouded's leadership star from the local game through Kiln's UI asset reader at `icons.genericIcons.star5`. A text star covers missing or still-loading art.

The roster retains offline members and the leader in memory. Restart persistence and Warden team linking were absent from 0.1.0 and remain unimplemented. KilnParty is independent of Warden and its PvP rules.

## Development

The local tools use .NET SDK 10.0.404 and the matching Kiln MDK. The installed dedicated server is Steam build 27094742. Client build 27093864 is the test target. Use the workspace-local tools in .kilnparty-tools and the commands in the [Kiln setup guide](https://frostdev.io/kiln/wiki/first-mod). See [TESTING.md](TESTING.md) for verification status.
