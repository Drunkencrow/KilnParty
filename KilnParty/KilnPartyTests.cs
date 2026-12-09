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
        var party = roster.Find(1)!;
        Assert.True(!roster.SetIcon(2, party.Id, PartyIcon.Star));
        Assert.True(!roster.SetIcon(1, Guid.Empty, PartyIcon.Star));
        Assert.True(!roster.SetIcon(1, party.Id, (PartyIcon)999));
        Assert.True(roster.SetIcon(1, party.Id, PartyIcon.Diamond));
        Assert.True(!roster.Transfer(1, 3));
        Assert.True(!roster.Transfer(2, 1));
        Assert.True(roster.Transfer(1, 2));
        Assert.True(party.Icon == PartyIcon.Diamond);
        Assert.True(!roster.SetIcon(1, party.Id, PartyIcon.None));
        Assert.True(roster.SetIcon(2, party.Id, PartyIcon.None));
        Assert.True(!roster.Disband(1));
        Assert.True(roster.Disband(2));
        Assert.True(roster.Find(1) is null);
        Assert.True(roster.Find(3) is not null);
    }
}
