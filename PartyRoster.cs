namespace KilnParty;

internal sealed class PartyRoster
{
    internal sealed class Party(Guid id, string name, ulong leader)
    {
        public Guid Id { get; } = id;
        public string Name { get; } = name;
        public ulong Leader { get; set; } = leader;
        public List<ulong> Members { get; } = [leader];
        public PartyProgressionSettings Sharing { get; set; } = new();
        public int SharingRevision { get; set; }
    }

    internal sealed record Invitation(ulong Sender, ulong Recipient, Guid Party, long Expires, Guid Id);

    private readonly Dictionary<ulong, Party> _memberships = new();
    private readonly Dictionary<(ulong Sender, ulong Recipient), Invitation> _invitations = new();

    public Party? Find(ulong member) => _memberships.GetValueOrDefault(member);

    public bool Create(ulong leader, string name, PartyProgressionSettings? defaults = null)
    {
        if (leader == 0 || Find(leader) is not null)
            return false;

        _memberships.Add(leader, new Party(Guid.NewGuid(), name, leader) { Sharing = defaults is { IsValid: true } ? defaults with { } : new() });
        RemoveIncoming(leader);
        return true;
    }

    public bool UpdateSharing(ulong actor, Guid partyId, int revision, PartyProgressionSettings settings)
    {
        if (Find(actor) is not { } party || party.Id != partyId || party.Leader != actor
            || party.SharingRevision != revision || !settings.IsValid)
            return false;
        party.Sharing = settings with { };
        party.SharingRevision++;
        return true;
    }

    public bool Add(ulong actor, ulong member)
    {
        if (Find(actor) is not { } party || party.Leader != actor || member == 0 || Find(member) is not null)
            return false;

        party.Members.Add(member);
        _memberships.Add(member, party);
        RemoveIncoming(member);
        return true;
    }

    public bool Remove(ulong actor, ulong member)
    {
        if (Find(actor) is not { } party || !ReferenceEquals(Find(member), party)
            || (actor != member && party.Leader != actor))
            return false;

        if (party.Leader == member)
        {
            return Disband(member);
        }
        else
        {
            party.Members.Remove(member);
            _memberships.Remove(member);
            RemoveOutgoing(member);
        }

        return true;
    }

    public bool Transfer(ulong actor, ulong member)
    {
        if (Find(actor) is not { } party || party.Leader != actor || actor == member ||
            !ReferenceEquals(party, Find(member)))
            return false;

        party.Leader = member;
        party.SharingRevision++;
        return true;
    }

    public bool Disband(ulong actor)
    {
        if (Find(actor) is not { } party || party.Leader != actor)
            return false;

        foreach (ulong member in party.Members)
        {
            RemoveOutgoing(member);
            _memberships.Remove(member);
        }
        return true;
    }

    public bool Invite(ulong actor, ulong recipient, long now)
    {
        Expire(now);
        if (Find(actor) is not { } party || recipient == 0 || Find(recipient) is not null ||
            _invitations.Values.Any(i => i.Party == party.Id && i.Recipient == recipient))
            return false;

        return _invitations.TryAdd((actor, recipient), new Invitation(actor, recipient, party.Id, now + 60_000, Guid.NewGuid()));
    }

    public bool Respond(ulong recipient, ulong sender, bool accept, long now)
    {
        Expire(now);
        if (!_invitations.Remove((sender, recipient), out var invite))
            return false;
        if (!accept)
            return true;

        var party = Find(sender);
        return party?.Id == invite.Party && Add(party.Leader, recipient);
    }

    public bool Cancel(ulong sender, ulong recipient, long now)
    {
        Expire(now);
        return _invitations.Remove((sender, recipient));
    }

    public IEnumerable<Invitation> InvitationsFor(ulong member, long now)
    {
        Expire(now);
        return _invitations.Values.Where(i => i.Sender == member || i.Recipient == member);
    }

    private void Expire(long now)
    {
        foreach (var entry in _invitations.Values.Where(i => i.Expires <= now).ToArray())
            _invitations.Remove((entry.Sender, entry.Recipient));
    }

    private void RemoveIncoming(ulong recipient)
    {
        foreach (var key in _invitations.Keys.Where(k => k.Recipient == recipient).ToArray())
            _invitations.Remove(key);
    }

    private void RemoveOutgoing(ulong sender)
    {
        foreach (var key in _invitations.Keys.Where(k => k.Sender == sender).ToArray())
            _invitations.Remove(key);
    }
}
