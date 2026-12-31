using Kiln;
using Kiln.Testing;
using Assert = Kiln.Testing.Assert;

namespace KilnParty;

public sealed class KilnPartyTests
{
    [KilnTest]
    public void Mod_is_loaded() => Assert.True(Mods.IsLoaded("kiln-party"));

    [KilnTest]
    public void Members_cannot_edit_other_members_or_join_twice()
    {
        var roster = new PartyRoster();
        Assert.True(roster.Create(1, "First party"));
        Assert.True(roster.Add(1, 2));
        Assert.True(!roster.Add(2, 3));
        Assert.True(!roster.Create(2, "Second party"));
        Assert.True(!roster.Remove(2, 1));
        Assert.True(roster.Remove(2, 2));
        Assert.True(roster.Find(2) is null);
    }

    [KilnTest]
    public void Leaving_as_leader_clears_only_that_party()
    {
        var roster = new PartyRoster();
        Assert.True(!roster.Create(0, "Unknown"));
        Assert.True(roster.Create(1, "First party"));
        Assert.True(roster.Add(1, 2));
        Assert.True(roster.Create(3, "Second party"));
        Assert.True(!roster.Add(1, 3));
        Assert.True(roster.Remove(1, 1));
        Assert.True(roster.Find(1) is null && roster.Find(2) is null);
        Assert.True(roster.Find(3)?.Leader == 3);
    }

    [KilnTest]
    public void Invitations_require_consent_and_expire()
    {
        var roster = new PartyRoster();
        Assert.True(roster.Create(1, "Test party"));
        Assert.True(roster.Invite(1, 2, 0));
        Assert.True(!roster.Invite(1, 2, 0));
        Assert.True(roster.Find(2) is null);
        Assert.True(!roster.Respond(3, 1, true, 10));
        Assert.True(roster.Respond(2, 1, false, 10));
        Assert.True(roster.Find(2) is null);
        Assert.True(roster.Invite(1, 2, 20));
        Assert.True(!roster.Respond(2, 1, true, 60_020));
        Assert.True(roster.Invite(1, 2, 60_020));
        Assert.True(roster.Cancel(1, 2, 60_021));
        Assert.True(!roster.Respond(2, 1, true, 60_022));
        Assert.True(roster.Invite(1, 2, 60_023));
        Assert.True(roster.Respond(2, 1, true, 60_024));
        Assert.True(ReferenceEquals(roster.Find(1), roster.Find(2)));
    }

    [KilnTest]
    public void Transfer_reassigns_leader_authority()
    {
        var roster = new PartyRoster();
        Assert.True(roster.Create(1, "Test party"));
        Assert.True(roster.Add(1, 2));
        Assert.True(roster.Create(3, "Other party"));
        Assert.True(!roster.Transfer(1, 3));
        Assert.True(!roster.Transfer(2, 1));
        Assert.True(roster.Transfer(1, 2));
        Assert.True(!roster.Disband(1));
        Assert.True(roster.Disband(2));
        Assert.True(roster.Find(1) is null);
        Assert.True(roster.Find(3) is not null);
    }

    public void Party_ui_hides_during_native_no_ui_and_resumes_during_play()
    {
        var gameplay = new GameScreen(GameUiState.Play, HudScreen.InGame, ScreenKind.InGame, 0, null, 0, 1);
        Assert.True(PartyUiVisibility.AllowsUi(gameplay, ClientState.Remote));
        Assert.True(!PartyUiVisibility.AllowsUi(gameplay with { Hud = HudScreen.NoUi }, ClientState.Remote));
        Assert.True(!PartyUiVisibility.AllowsUi(gameplay with { State = GameUiState.Load }, ClientState.Hosting));
        Assert.True(!PartyUiVisibility.AllowsUi(gameplay, ClientState.Menu));
        Assert.True(!PartyUiVisibility.AllowsUi(GameScreen.None, ClientState.Remote));
        Assert.True(PartyUiVisibility.AllowsUi(gameplay with { Kind = ScreenKind.Map }, ClientState.Hosting));
        Assert.True(PartyUiVisibility.AllowsUi(gameplay, ClientState.Remote));
    }

    [KilnTest]
    public void Party_hud_yields_to_mod_menus_without_suppressing_placement_preview()
    {
        Assert.True(PartyUiVisibility.AllowsHud(true, false, false, false));
        Assert.True(!PartyUiVisibility.AllowsHud(true, true, false, false));
        Assert.True(!PartyUiVisibility.AllowsHud(true, false, true, false));
        Assert.True(!PartyUiVisibility.AllowsHud(false, false, false, false));
        Assert.True(PartyUiVisibility.AllowsHud(true, false, true, true));
        Assert.True(!PartyUiVisibility.AllowsHud(true, true, true, true));
        Assert.True(!PartyUiVisibility.AllowsHud(false, false, true, true));
    }

    [KilnTest]
    public void Manual_hud_toggle_preserves_preview_and_menu_suppression()
    {
        Assert.True(!PartyUiVisibility.AllowsHud(true, false, false, false, manuallyHidden: true));
        Assert.True(PartyUiVisibility.AllowsHud(true, false, false, false, manuallyHidden: false));
        Assert.True(PartyUiVisibility.AllowsHud(true, false, true, true, manuallyHidden: true));
        Assert.True(!PartyUiVisibility.AllowsHud(false, false, false, false, manuallyHidden: false));
        Assert.True(!PartyUiVisibility.AllowsHud(true, true, false, false, manuallyHidden: false));
        Assert.True(!PartyUiVisibility.AllowsHud(true, false, true, false, manuallyHidden: false));
    }

    public void Centered_settings_keep_three_panels_and_safe_inventory_slots()
    {
        (float Width, float Height, float Scale)[] viewports =
            [(1440, 820, 1), (1280, 720, .8f), (3840, 2160, 1.4f), (3440, 1440, 1.25f), (1024, 768, 1.5f)];
        foreach (var (width, height, scale) in viewports)
        {
            var layout = PartySettingsLayout.Create(width, height, scale);
            Assert.True(layout.Navigation.X >= 0
                && layout.Navigation.X + layout.Navigation.Width < layout.Content.X
                && layout.Content.X + layout.Content.Width < layout.Profile.X
                && layout.Profile.X + layout.Profile.Width < width
                && layout.Profile.Y + layout.Profile.Height < layout.FooterY
                && layout.FooterY + 22 * layout.Scale < height
                && layout.Profile.Height > 104 * layout.Scale);

            float contentWidth = layout.Content.Width - 64 * layout.Scale;
            float gap = 10 * layout.Scale;
            var (columns, size) = PartySettingsLayout.AvatarGrid(contentWidth, gap, layout.Scale);
            Assert.True(columns is >= 1 and <= 7 && size > 0 && columns * size + (columns - 1) * gap <= contentWidth);
            if (width == 1440)
                Assert.True(columns == 7);
        }
    }

    public void Avatar_fit_preserves_full_image_and_top_padding()
    {
        (float Width, float Height)[] images = [(128, 128), (64, 128), (128, 64)];
        foreach (var (width, height) in images)
        {
            var bounds = SurvivorPortraits.FitAvatar(width, height, 100);
            Assert.True(Math.Abs(bounds.Y - 15) < .01f && bounds.X >= 11.99f && bounds.X + bounds.Width <= 88.01f
                && bounds.Y + bounds.Height <= 88.01f && bounds.Width / bounds.Height == width / height);
        }
    }

    public void Supplied_avatar_catalog_retains_legacy_ids_and_folders(string modDirectory)
    {
        var portraits = new SurvivorPortraits(path => File.ReadAllBytes(Path.Combine(modDirectory, path)),
            directory => Directory.EnumerateFiles(Path.Combine(modDirectory, directory), "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(modDirectory, path).Replace(Path.DirectorySeparatorChar, '/')).ToArray(),
            message => throw new InvalidDataException(message));
        AssertSuppliedAvatarCatalog(portraits);
    }

    public void Packaged_avatar_catalog_matches_folder_layout(string package)
    {
        using var archive = System.IO.Compression.ZipFile.OpenRead(package);
        var portraits = new SurvivorPortraits(path =>
        {
            using var stream = archive.GetEntry(path)!.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }, directory => archive.Entries.Where(entry => entry.FullName.StartsWith(directory + "/", StringComparison.Ordinal))
            .Select(entry => entry.FullName).ToArray(), message => throw new InvalidDataException(message));
        AssertSuppliedAvatarCatalog(portraits);
    }

    private static void AssertSuppliedAvatarCatalog(SurvivorPortraits portraits)
    {
        var folders = portraits.CreateFolders();
        Assert.True(folders.Count == 42 && folders.Children["Survivors"].Count == 0);
        Assert.True(folders.Children["Assistants"].Count == 7 && folders.Children["Craftspeople"].Count == 11
            && folders.Children["Villagers"].Count == 10);
        Assert.True(folders.OpenSelection("hunter-assistant") && folders.Children["Assistants"].Open
            && !folders.Children["Craftspeople"].Open);
        Assert.True(portraits.Find("lunar-new-year-trader")?.Folder == "Craftspeople"
            && portraits.Find("ramone-jones")?.Folder == "Villagers");
        Assert.True(SurvivorPortraits.Defaults.Length == 14 && portraits.IsDefault("icon-crow"));
        Assert.True(!portraits.Contains("missing-avatar"));
    }

    public void Custom_F9_art_stays_inside_the_scrolling_content_viewport()
    {
        var cursor = new UiCursor(8, -72, 108, 228, 180, 460, 100, 300, 200, 250, 16, 20, 80, 210);
        var clip = PartyContentClip.FromChild(cursor);
        Assert.True(clip.Contains(108, 308, 288, 330));
        Assert.True(!clip.Contains(108, 299, 288, 330));
        Assert.True(!clip.Contains(108, 530, 288, 549));
        Assert.True(!clip.Contains(108, 308, 301, 330));
    }

    public void Health_bar_fill_and_white_value_are_drawn_without_a_backplate()
    {
        var bars = new List<(float Right, Color Color)>();
        var labels = new List<(string Value, Color Color)>();
        var colors = new HealthBarSettings.BarColors(new(255, 200, 10), new(12, 13, 14));
        PartyHealthBar.Draw(25, 100, 0, 0, 200, 15, 1, colors,
            (_, _, right, _, color) => bars.Add((right, color)),
            (message, font) => (message.Length * 6, font),
            (_, _, value, color, _) => labels.Add((value, color)));
        Assert.True(bars.Count == 2 && bars[0].Equals((200f, colors.Missing)) && bars[1].Equals((50f, colors.Fill)));
        Assert.True(labels.Count == 1 && labels[^1].Value == "25 / 100"
            && labels[^1].Color.Equals(new Color(255, 255, 255)));
    }

    [KilnTest]
    public void Confirmations_require_the_same_party_leader_and_member()
    {
        var id = Guid.NewGuid();
        var state = new PartyManagement("Party", true, [new(7, "Member", null, true, false, false)], [], [], "Me", PartyId: id);
        foreach (string action in new[] { "remove", "disband" })
        {
            var request = new PartyRequest(action, 7, PartyId: id);
            Assert.True(KilnPartyMod.IsCurrent(request, state));
            Assert.True(!KilnPartyMod.MatchesParty(request, null));
            Assert.True(!KilnPartyMod.IsCurrent(request, state with { PartyId = Guid.NewGuid() }));
            Assert.True(!KilnPartyMod.IsCurrent(request, state with { CanLead = false }));
            Assert.True(!KilnPartyMod.IsCurrent(request with { PartyId = default }, state));
            if (action == "remove")
                Assert.True(!KilnPartyMod.IsCurrent(request, state with { Members = [] }));
        }
    }

    [KilnTest]
    public void Only_empty_progression_queues_are_idle()
    {
        Assert.True(!PartyProgression.HasWork(0, 0, 0, 0));
        Assert.True(PartyProgression.HasWork(1, 0, 0, 0));
        Assert.True(PartyProgression.HasWork(0, 1, 0, 0));
        Assert.True(PartyProgression.HasWork(0, 0, 1, 0));
        Assert.True(PartyProgression.HasWork(0, 0, 0, 1));
    }

    public void Failed_avatar_scan_retains_catalog_and_can_retry()
    {
        int errors = 0;
        using var avatars = new OfflineAvatarFiles(_ => errors++);
        avatars.Add("one.png", RedPng);
        avatars.Refresh();
        string path = avatars.Custom.DirectoryPath;
        Directory.Move(path, path + ".old");
        File.WriteAllText(path, "blocked");
        var scan = avatars.Custom.Refresh();
        Assert.True(SpinWait.SpinUntil(() => scan.IsCompleted, 5000));
        Assert.True(!avatars.Custom.ApplyRefresh());
        Assert.True(!avatars.Custom.ApplyRefresh() && errors == 1);
        Assert.True(avatars.Custom.Contains(CustomAvatars.Id(Convert.FromHexString(RedPng))));
        File.Delete(path);
        avatars.Add("two.png", BluePng);
        avatars.Refresh();
        Assert.True(avatars.Custom.Contains(CustomAvatars.Id(Convert.FromHexString(BluePng))));
    }

    // These use temporary client files and run only in the offline harness.
    public void Custom_avatars_match_bytes_across_names_and_folders()
    {
        using var avatars = new OfflineAvatarFiles();
        avatars.Add("Alpha/icon.png", RedPng);
        avatars.Add("Beta/renamed.png", RedPng);
        avatars.Add("Beta/icon.png", BluePng);
        avatars.Refresh();

        string redId = CustomAvatars.Id(Convert.FromHexString(RedPng));
        string blueId = CustomAvatars.Id(Convert.FromHexString(BluePng));
        Assert.True(redId != blueId);
        Assert.True(SurvivorPortraits.IsValidId(redId));
        Assert.True(!SurvivorPortraits.IsValidId("custom-" + new string('g', 64)));
        Assert.True(avatars.Custom.Contains(redId) && avatars.Custom.Contains(blueId));
        Assert.True(avatars.Custom.Folder.Children.Values.Sum(folder => folder.Entries.Count) == 2);
    }

    public void Missing_and_invalid_custom_avatars_use_the_silhouette()
    {
        using var avatars = new OfflineAvatarFiles();
        avatars.Add("broken.png", RedPng[..^2] + "00");
        avatars.Add("same-name.png", BluePng);
        avatars.Refresh();

        string missingId = CustomAvatars.Id(Convert.FromHexString(RedPng));
        Assert.True(!avatars.Custom.Contains(missingId));
        Assert.True(avatars.Custom.Image(missingId) is null);
        Assert.True(PartyIcons.Fallback(PartyIcon.Star, missingId) == PartyIcon.None);
        Assert.True(PartyIcons.Fallback(PartyIcon.Star, null) == PartyIcon.Star);
        Assert.True(CustomAvatars.ReadPng(Path.Combine(avatars.Custom.DirectoryPath, "broken.png")) is null);
    }

    public void Bright_health_colors_meet_white_text_contrast()
    {
        foreach (uint rgb in new uint[] { 0x9e342f, 0x46c77b, 0x58a6ff, 0xf0ce49, 0xb489ef, 0xffffff })
        {
            var colors = HealthBarSettings.ReadableColors(rgb);
            Check(colors.Fill);
            Check(colors.Missing);
        }
        Assert.True(HealthBarSettings.ReadableColors(0x9e342f).Fill.Equals(new Color(158, 52, 47)));

        static void Check(Color color) => Assert.True(1.05 / (.05 +
            HealthBarSettings.Luminance(color.R, color.G, color.B)) >= 4.5);
    }

    [KilnTest]
    public void Progression_sharing_defaults_and_combat_award_deduplication()
    {
        var settings = new PartyProgressionSettings();
        Assert.True(settings.ShareQuests && settings.ShareLore && settings.ShareDiscoveries && settings.ShareExperience);
        Assert.True(PartyProgression.SharedCount(ExperienceSource.Combat, [1, 1, 1]) == 1);
        Assert.True(PartyProgression.SharedCount(ExperienceSource.Combat, [2, 1, 0]) == 2);
        Assert.True(PartyProgression.SharedCount(ExperienceSource.Mining, [2, 1]) == 3);
        Assert.True(!PartyProgression.SharesSource(settings, PartyProgression.GrantSource(ExperienceSource.Combat)));
        Assert.True(PartyProgression.RetryPayment(false, "busy", 1));
        Assert.True(!PartyProgression.RetryPayment(true, "busy", 1));
        Assert.True(!PartyProgression.RetryPayment(false, "busy", 4));
        Assert.True(!PartyProgression.RetryPayment(false, "not_found", 1));
        var solo = settings with { TestSelfShare = true };
        Assert.True(PartyProgression.SelfTest(solo, ExperienceSource.Mining, 1));
        Assert.True(!PartyProgression.SelfTest(solo, ExperienceSource.Mining, 2));
        Assert.True(!PartyProgression.SelfTest(solo, ExperienceSource.Combat, 1));
        Assert.True(!PartyProgression.SelfTest(solo with { ShareQuestXp = false }, ExperienceSource.Quest, 1));
        foreach (var source in Enum.GetValues<ExperienceSource>())
            Assert.True(!PartyProgression.SharesSource(settings with { ShareExperience = false }, source));
    }

    [KilnTest]
    public void Native_invite_toasts_are_deduplicated_and_revalidated_after_loading()
    {
        var notices = new PartyInviteToasts();
        var invite = new PartyInviteNotice(Guid.NewGuid(), "Crow", 60_000);
        Guid query = notices.BeginPoll(1, 0)!.Value;
        Assert.True(notices.BeginPoll(1, 500) is null);
        var response = new PartyInviteSnapshot(query, [invite, invite]);
        var toast = notices.Receive(response, 1, 20).Single();
        Assert.True(toast.Text == "Party Invitation\nCrow has invited you to join a party.\nPress F9 to accept or decline.");
        Assert.True(toast.Seconds == 7);
        Assert.True(notices.Receive(response, 1, 21).Length == 0);
        query = notices.BeginPoll(1, 1000)!.Value;
        Assert.True(notices.Receive(new PartyInviteSnapshot(query, [invite]), 1, 1010).Length == 0);
        query = notices.BeginPoll(1, 2000)!.Value;
        var second = invite with { Id = Guid.NewGuid() };
        notices.Suspend();
        Assert.True(notices.Receive(new PartyInviteSnapshot(query, [second]), 1, 3000).Length == 0);
        query = notices.BeginPoll(1, 3000)!.Value;
        Assert.True(notices.Receive(new PartyInviteSnapshot(query, [second with { RemainingMs = 10 }]), 1, 3010).Length == 0);
        query = notices.BeginPoll(1, 4000)!.Value;
        Assert.True(notices.Receive(new PartyInviteSnapshot(query, [second]), 2, 4010).Length == 0);
        query = notices.BeginPoll(2, 4011)!.Value;
        Assert.True(notices.Receive(new PartyInviteSnapshot(query, [second]), 2, 4020).Length == 1);
    }

    [KilnTest]
    public void Toast_policy_allows_game_menus_but_not_loading()
    {
        var screen = new GameScreen(GameUiState.Play, HudScreen.InGame, ScreenKind.InGame, 0, null, 0, 1);
        foreach (var kind in new[] { ScreenKind.InGame, ScreenKind.PauseMenu, ScreenKind.Inventory,
            ScreenKind.Character, ScreenKind.Crafting, ScreenKind.SkillTree, ScreenKind.Map,
            ScreenKind.Journal, ScreenKind.Other })
            Assert.True(PartyUiVisibility.AllowsUi(screen with { Kind = kind }, ClientState.Remote));
        Assert.True(!PartyUiVisibility.AllowsUi(screen with { Kind = ScreenKind.Loading }, ClientState.Remote));
        Assert.True(!PartyUiVisibility.AllowsUi(screen with { State = GameUiState.Load }, ClientState.Remote));
        Assert.True(!PartyUiVisibility.AllowsUi(screen with { Hud = HudScreen.NoUi }, ClientState.Remote));
        Assert.True(!PartyUiVisibility.AllowsUi(screen, ClientState.Menu));
    }

    [KilnTest]
    public void Server_invitation_ids_are_unique_and_pending_only()
    {
        var roster = new PartyRoster();
        Assert.True(roster.Create(1, "Party"));
        Assert.True(roster.Invite(1, 2, 0));
        var first = roster.InvitationsFor(2, 1).Single();
        Assert.True(first.Id != Guid.Empty);
        Assert.True(roster.Cancel(1, 2, 2));
        Assert.True(!roster.InvitationsFor(2, 3).Any());
        Assert.True(roster.Invite(1, 2, 4));
        var second = roster.InvitationsFor(2, 5).Single();
        Assert.True(second.Id != first.Id);
        Assert.True(!roster.InvitationsFor(2, 60_004).Any());
    }

    [KilnTest]
    public void Party_sharing_settings_are_leader_owned_and_versioned()
    {
        var roster = new PartyRoster();
        Assert.True(roster.Create(1, "one") && roster.Add(1, 2) && roster.Create(3, "two"));
        var party = roster.Find(1)!;
        var defaults = party.Sharing;
        Assert.True(defaults.ShareExperience && defaults.ShareQuests && defaults.ShareLore && defaults.ShareDiscoveries);
        Assert.True(defaults.Multiplier == 1 && defaults.ShareQuestXp && defaults.ShareCombatXp && defaults.Log
            && defaults.AnnounceInChat && !defaults.DoubleQuestXp && !defaults.LogEveryShare
            && !defaults.TestSelfShare && !defaults.LogAllXp);
        var changed = defaults with { ShareCombatXp = false, Multiplier = 2.5f };
        Assert.True(!roster.UpdateSharing(2, party.Id, 0, changed));
        Assert.True(!roster.UpdateSharing(3, party.Id, 0, changed));
        Assert.True(!roster.UpdateSharing(1, party.Id, 0, changed with { Multiplier = float.NaN }));
        Assert.True(!roster.UpdateSharing(1, party.Id, 0, changed with { Multiplier = 11 }));
        Assert.True(roster.UpdateSharing(1, party.Id, 0, changed));
        Assert.True(party.Sharing == changed && roster.Find(3)!.Sharing == defaults);
        Assert.True(!PartyProgression.SharesSource(party.Sharing, ExperienceSource.Combat));
        Assert.True(PartyProgression.SharesSource(party.Sharing, ExperienceSource.Quest));
        Assert.True(PartyProgression.SharedAmount(100, 2, 2.5f) == 500);
        Assert.True(PartyProgression.SharedAmount(100, 1, 0) == 0);
        Assert.True(!roster.UpdateSharing(1, party.Id, 0, defaults));
        Assert.True(roster.Transfer(1, 2));
        Assert.True(!roster.UpdateSharing(1, party.Id, 1, defaults));
        Assert.True(!roster.UpdateSharing(2, party.Id, 1, defaults));
        Assert.True(roster.UpdateSharing(2, party.Id, 2, defaults));
    }

    private const string RedPng = "89504E470D0A1A0A0000000D4948445200000001000000010802000000907753DE0000000F494441547801010400FBFF00FF0000030101008D1DE5820000000049454E44AE426082";
    private const string BluePng = "89504E470D0A1A0A0000000D4948445200000001000000010802000000907753DE0000000F494441547801010400FBFF000000FF010301007CC274DB0000000049454E44AE426082";

    private sealed class OfflineAvatarFiles : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("kilnparty-avatar-test-");
        internal CustomAvatars Custom { get; }

        internal OfflineAvatarFiles(Action<string>? log = null) => Custom = new(_root.FullName, log);

        internal void Add(string relative, string bytes)
        {
            string path = Path.Combine(Custom.DirectoryPath, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, Convert.FromHexString(bytes));
        }

        internal void Refresh()
        {
            Custom.Refresh().GetAwaiter().GetResult();
            Assert.True(Custom.ApplyRefresh());
        }

        public void Dispose()
        {
            Custom.Dispose();
            _root.Delete(recursive: true);
        }
    }
}
