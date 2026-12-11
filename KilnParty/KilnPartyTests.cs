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

    private const string RedPng = "89504E470D0A1A0A0000000D4948445200000001000000010802000000907753DE0000000F494441547801010400FBFF00FF0000030101008D1DE5820000000049454E44AE426082";
    private const string BluePng = "89504E470D0A1A0A0000000D4948445200000001000000010802000000907753DE0000000F494441547801010400FBFF000000FF010301007CC274DB0000000049454E44AE426082";

    private sealed class OfflineAvatarFiles : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("kilnparty-avatar-test-");
        internal CustomAvatars Custom { get; }

        internal OfflineAvatarFiles() => Custom = new(_root.FullName);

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
