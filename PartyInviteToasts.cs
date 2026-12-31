using Kiln;

namespace KilnParty;

// Keep pending invitations on the server, not in a stale client-side queue.
internal sealed class PartyInviteToasts
{
    internal sealed record Toast(string Text, double Seconds);
    private readonly object _gate = new();
    private readonly Dictionary<Guid, long> _shown = new();
    private uint _session;
    private Guid _query;
    private long _requestedAt;
    private long _nextPoll;

    internal static bool AllowsToasts(GameScreen screen, ClientState state) =>
        state is ClientState.Hosting or ClientState.Remote
        && screen.State == GameUiState.Play
        && screen.Hud != HudScreen.NoUi
        && screen.Kind is not (ScreenKind.Loading or ScreenKind.MainMenu or ScreenKind.Title);

    internal Guid? BeginPoll(uint session, long now)
    {
        lock (_gate)
        {
            if (_session != session)
            {
                _session = session;
                _shown.Clear();
                _query = Guid.Empty;
                _nextPoll = 0;
            }
            if (now < _nextPoll || (_query != Guid.Empty && now - _requestedAt < 5000))
                return null;
            _nextPoll = now + 1000;
            _requestedAt = now;
            _query = Guid.NewGuid();
            return _query;
        }
    }

    internal void Suspend()
    {
        lock (_gate)
        {
            _query = Guid.Empty;
            _nextPoll = 0;
        }
    }

    internal Toast[] Receive(PartyInviteSnapshot snapshot, uint session, long now)
    {
        lock (_gate)
        {
            if (session != _session || _query == Guid.Empty || snapshot.Query != _query)
                return [];
            _query = Guid.Empty;
            foreach (var id in _shown.Where(p => p.Value <= now).Select(p => p.Key).ToArray())
                _shown.Remove(id);

            var result = new List<Toast>();
            foreach (var invite in snapshot.Invitations)
            {
                // Deduct the entire round trip, without assuming synchronized clocks.
                long remaining = invite.RemainingMs - Math.Max(0, now - _requestedAt);
                if (invite.Id == Guid.Empty || remaining <= 0 || _shown.ContainsKey(invite.Id))
                    continue;
                _shown[invite.Id] = now + 60_000;
                result.Add(new Toast($"Party Invitation\n{invite.Inviter} has invited you to join a party.\nPress F9 to accept or decline.",
                    Math.Min(7, remaining / 1000.0)));
            }
            return result.ToArray();
        }
    }
}
