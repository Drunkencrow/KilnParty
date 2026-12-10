# KilnParty

KilnParty is an MMO-style party HUD and management window for Enshrouded. The dedicated server owns membership and sends party updates to its members. The client draws the HUD and stores its own HUD position.

## Install and open

1. Upgrade both the server and each test client to the same KilnParty package. Version 0.2.8 targets Kiln 0.2.0-dev.32.18 and mod API 0.2.46. Replace the old party mod on both sides before joining. Import the published ZIP through the Kiln launcher to record which archive you installed, then refresh the update check.
2. Press **F9** in game, or enter **/partydev gui** in Enshrouded text chat. F9 can be rebound in Kiln's Keys menu and works with server text chat disabled.
3. Create a party, find a player under **Available Players**, and send an invitation. The recipient gets a toast and can respond in F9 under **Pending Invitations**.

In **F9 → Your profile**, select the icon beside your name and save a custom display name of up to 30 characters. **Use platform name** restores the default. The profile stays with your local Kiln profile and is shared with the party server when you connect.

### Survivor portrait assets

Add approved portraits to the mod’s `assets/avatars/survivors/catalog.json` as an array of entries with `id`, `name`, and optional `gameArt`. Keep each lowercase ID stable. Use `gameArt` for a verified dotted Enshrouded UI configuration texture field. Kiln resolves those fields from the installed game. For entries with an approved local image, name the file `<id>.png` and place it beside the catalog. The pinned Kiln image loader accepts 8-bit RGB, RGBA, or grayscale PNGs up to 4096 × 4096. RGBA preserves transparency. The grid and HUD preserve the image’s aspect ratio.

Clients need the catalog and any corresponding PNGs to display the portrait. The server relays IDs and does not need the images or the catalog. A client uses the silhouette when the ID or art is unavailable and retains the saved ID. Native art lookup only covers texture fields exposed by the game’s UI configuration. Other game asset references and non-PNG images cannot be passed directly to these Kiln APIs.

The local development ZIP includes 28 supplied Survivor portraits. The source files are 250 × 250 WebP thumbnails in the `Craftspeople`, `Assistants`, and `Villagers` folders. The catalog uses 128 × 128 transparent PNG copies. The three source folders are excluded from the ZIP.

Enshrouded artwork belongs to Keen Games. Redistribution permission for these copies remains unverified. The supplied portraits are included for local testing. [Survivor index](https://enshrouded.wiki.gg/wiki/Survivors) · [Wiki copyright policy](https://enshrouded.wiki.gg/wiki/Enshrouded_Wiki:Copyrights)


Every player can create, join, leave, invite, and configure their HUD. The leader can remove members, transfer leadership, or disband. Removing and disbanding through the GUI require confirmation. Invites expire in 60 seconds. The development shortcuts **/partydev add** and **/partydev remove** still require admin and party leadership. Leaving as leader through the legacy command disbands the party.

## UI Placement

The F9 window shows the installed KilnParty version.

The window starts closed. Open KilnParty and choose **UI Placement → Move Party HUD**. Drag the HUD and press **Esc** to finish. Releasing the mouse and exiting placement both save a changed position. **Reset to Default Position** clears the saved location. A preview roster appears while moving the HUD outside a party. Placement uses the existing client-profile preference file in the mod's Kiln data directory.

## Data and compatibility

The HUD and management window use the saved display name when set and the platform name otherwise. Offline party members keep their last known name. The pinned SDK does not expose Enshrouded's “Use Character Name” setting or the chosen character name.

The HUD loads Enshrouded's leadership star from the local game through Kiln's UI asset reader at `icons.genericIcons.star5`. A text star covers missing or still-loading art.

The roster retains offline members and the leader in memory. Restart persistence and Warden team linking were absent from 0.1.0 and remain unimplemented. KilnParty is independent of Warden and its PvP rules.

## Development

The local tools use .NET SDK 10.0.404 and the matching Kiln MDK. The installed dedicated server is Steam build 27094742. Client build 27093864 is the test target. Use the workspace-local tools in .kilnparty-tools and the commands in the [Kiln setup guide](https://frostdev.io/kiln/wiki/first-mod). See [TESTING.md](TESTING.md) for verification status.
