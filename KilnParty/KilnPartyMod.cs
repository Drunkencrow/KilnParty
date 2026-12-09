using Kiln;

namespace KilnParty;

public sealed record PartyRow(int Slot, string Name, int? Level, int? Health, int? HealthMax, bool Leader, bool Online);
public sealed record PartyUpdate(Guid Id, string Name, bool Full, PartyRow[] Rows, PartyIcon Icon = PartyIcon.None);

public sealed record PartyRequest(string Action, int Target = 0, string Name = "",
    Guid PartyId = default, PartyIcon Icon = PartyIcon.None);
public sealed record PartyPerson(int Token, string Name, int? Level, bool Online, bool Leader, bool IsYou);
public sealed record PartyInvitation(PartyPerson Other, bool Incoming);
public sealed record PartyManagement(string? Name, bool CanLead, PartyPerson[] Members,
    PartyPerson[] Available, PartyInvitation[] Invitations, string YourLabel, string? Result = null, bool Open = false,
    Guid PartyId = default, PartyIcon Icon = PartyIcon.None);

public sealed class KilnPartyMod : Mod
{
    private readonly PartyRoster _roster = new();
    private readonly Dictionary<ulong, MemberState> _memberState = new();
    private readonly Dictionary<NetPeer, PartyUpdate> _sent = new();
    private sealed record MemberState(string Name, int? Level = null, int? Health = null,
        int? HealthMax = null, WorldPosition? Position = null, bool Online = false);

    private NetChannel? _channel;
    private PartyUpdate? _view;
    private long _nextUpdate;
    private uint _viewSession;
    private PartyPlacement? _placement;
    private UiWindow? _window;
    private PartyManagement? _management;
    private readonly Dictionary<ulong, int> _tokens = new();
    private readonly Dictionary<(NetPeer Peer, bool View), long> _requestTime = new();
    private int _lastToken;
    private long _nextRefresh;
    private string _partyName = "";
    private string _search = "";
    private PartyRequest? _confirmation;
    private string? _result;

    public override void OnLoad()
    {
        if (!Network.Available)
        {
            Log.Info("KilnParty needs the Kiln network capability.");
            return;
        }

        _channel = Network.Channel("kiln-party:roster", version: "2")
            .RegisterJson<PartyUpdate>(Receive, NetDirection.ToClient)
            .RegisterJson<PartyRequest>(HandleRequest, NetDirection.ToServer)
            .RegisterJson<PartyManagement>(ReceiveManagement, NetDirection.ToClient);
        if (!Client.IsClient)
            Context.Tick.Pre += Publish;
        else
        {
            Client.Tick += ClearDisconnectedView;
            if (Ui.Available)
            {
                _placement = new PartyPlacement(Context.DataDirectory);
                _window = Ui.Window("KilnParty", DrawSettings,
                    new UiWindowOptions { StartOpen = false, Interactive = true, Width = 570, Height = 650 });
                KeyBindings.Register("kiln-party.gui", "F9", _window.Toggle, "Open party management", "KilnParty");
            }
        }
    }

    public override void OnUnload()
    {
        if (Client.IsClient)
            Client.Tick -= ClearDisconnectedView;
        _window?.Dispose();
        _placement?.Dispose();
        _channel?.Dispose();
    }

    [Command("partydev create", Permission = CommandPermission.Everyone)]
    private string Create(CommandContext context, string name) => Run(context, "create", name: name);

    [Command("partydev leave", Permission = CommandPermission.Everyone)]
    private string Leave(CommandContext context) => Run(context, "leave");

    [Command("partydev invite", Permission = CommandPermission.Everyone)]
    private string Invite(CommandContext context, Player target) => Run(context, "invite", target);

    [Command("partydev accept", Permission = CommandPermission.Everyone)]
    private string Accept(CommandContext context, Player target) => Run(context, "accept", target);

    [Command("partydev decline", Permission = CommandPermission.Everyone)]
    private string Decline(CommandContext context, Player target) => Run(context, "decline", target);

    [Command("partydev transfer", Permission = CommandPermission.Everyone)]
    private string Transfer(CommandContext context, Player target) => Run(context, "transfer", target);

    [Command("partydev disband", Permission = CommandPermission.Everyone)]
    private string Disband(CommandContext context) => Run(context, "disband");

    [Command("partydev add", Permission = CommandPermission.Admin)]
    private string Add(CommandContext context, Player target) => Run(context, "direct-add", target);

    [Command("partydev remove", Permission = CommandPermission.Admin)]
    private string Remove(CommandContext context, Player target) => Run(context, "remove", target);

    [Command("partydev gui", Permission = CommandPermission.Everyone)]
    private string OpenGui(CommandContext context)
    {
        if (FindCaller(context) is not { State: PlayerState.InGame, AccountId: not 0 } caller || _channel is null)
            return "Open KilnParty in a dedicated server session.";
        var peer = Network.Peers.FirstOrDefault(p => p.Player == caller.Entity && p.State == NetPeerState.Ready);
        return peer is not null && _channel.SendTo(peer, Management(caller.AccountId) with { Open = true })
            ? "Opening KilnParty."
            : "The KilnParty client connection is unavailable. Try F9 after reconnecting.";
    }

    private void HandleRequest(PartyRequest request, NetContext context)
    {
        if (Client.IsClient || !Players.Available || _channel is null || context.Sender.IsServer ||
            context.Sender.State != NetPeerState.Ready ||
            Players.All.FirstOrDefault(p => p.Entity == context.Player) is not { State: PlayerState.InGame, AccountId: not 0 } player)
            return;

        long now = Environment.TickCount64;
        var bucket = (context.Sender, request.Action == "view");
        if (_requestTime.TryGetValue(bucket, out long last) && now - last < (bucket.Item2 ? 500 : 125))
            return;
        _requestTime[bucket] = now;
        var target = _tokens.FirstOrDefault(pair => pair.Value == request.Target).Key;
        string? result = request.Action switch
        {
            "view" => null,
            "set-icon" => _roster.SetIcon(player.AccountId, request.PartyId, request.Icon)
                ? "Group profile picture updated."
                : "Only the current party leader can select a supported group picture.",
            "create" or "invite" or "accept" or "decline" or "cancel" or "leave" or "remove" or "transfer" or "disband"
                => Apply(player.AccountId, request.Action, target, request.Name ?? "",
                    Players.All.Any(p => p.AccountId == target && p.State == PlayerState.InGame)),
            _ => "Party action refused."
        };
        _channel.SendTo(context.Sender, Management(player.AccountId) with { Result = result });
    }

    private PartyManagement Management(ulong viewer)
    {
        var online = Capabilities.Is("kiln.players") ? Players.All.Where(p => p.State == PlayerState.InGame && p.AccountId != 0).ToArray() : [];
        var party = _roster.Find(viewer);
        PartyPerson Person(ulong id)
        {
            var live = online.FirstOrDefault(p => p.AccountId == id);
            int? level = live?.Snapshot()?.Level ?? _memberState.GetValueOrDefault(id)?.Level;
            return new PartyPerson(Token(id), DisplayName(id, live), level is > 0 ? level : null, live is not null,
                party?.Leader == id, viewer == id);
        }
        var members = party?.Members.Select(Person).ToArray() ?? [];
        var available = party is null ? [] : online.Where(p => _roster.Find(p.AccountId) is null)
            .Select(p => Person(p.AccountId)).ToArray();
        var invitations = _roster.InvitationsFor(viewer, Environment.TickCount64)
            .Select(i => new PartyInvitation(Person(i.Recipient == viewer ? i.Sender : i.Recipient), i.Recipient == viewer))
            .ToArray();
        return new PartyManagement(party?.Name, party?.Leader == viewer, members, available, invitations,
            DisplayName(viewer, online.FirstOrDefault(p => p.AccountId == viewer)),
            PartyId: party?.Id ?? Guid.Empty, Icon: party?.Icon ?? PartyIcon.None);
    }

    private int Token(ulong id)
    {
        if (!_tokens.TryGetValue(id, out int token))
            _tokens[id] = token = ++_lastToken;
        return token;
    }

    private string DisplayName(ulong id, Player? player) =>
        string.IsNullOrWhiteSpace(player?.Name)
            ? _memberState.GetValueOrDefault(id)?.Name ?? "Name unavailable"
            : player.Name;

    private void ReceiveManagement(PartyManagement state, NetContext context)
    {
        if (!context.Sender.IsServer)
            return;
        if (state.Result is not null)
            _result = state.Result;
        Volatile.Write(ref _management, state);
        if (state.Open)
            _window?.Show();
    }

    private string Run(CommandContext context, string action, Player? target = null, string name = "")
    {
        var caller = FindCaller(context);
        return caller is { State: PlayerState.InGame, AccountId: not 0 }
            ? Apply(caller.AccountId, action, target?.AccountId ?? 0, name, target?.State == PlayerState.InGame)
            : "A signed-in player is required.";
    }

    private string Apply(ulong actor, string action, ulong target, string name, bool targetOnline)
    {
        var now = Environment.TickCount64;
        name = name.Trim();
        bool success = action switch
        {
            "create" => name.Length is >= 1 and <= 30 && !name.Any(char.IsControl) && _roster.Create(actor, name),
            "invite" => targetOnline && _roster.Invite(actor, target, now),
            "accept" => _roster.Respond(actor, target, true, now),
            "decline" => _roster.Respond(actor, target, false, now),
            "cancel" => _roster.Cancel(actor, target, now),
            "leave" => _roster.Remove(actor, actor),
            "remove" => actor != target && _roster.Remove(actor, target),
            "transfer" => _roster.Transfer(actor, target),
            "disband" => _roster.Disband(actor),
            "direct-add" => targetOnline && _roster.Add(actor, target),
            _ => false
        };
        if (!success)
            return "Party action refused. Check membership, leadership, player availability, or invitation expiry.";
        PruneMemberState();
        return $"Party action complete ({action}).";
    }

    private static Player? FindCaller(CommandContext context) =>
        !Client.IsClient && Capabilities.Is("kiln.players") && context.Source.IsPlayer
            ? Players.Find(context.Source.Player)
            : null;

    private void PruneMemberState()
    {
        foreach (var id in _memberState.Keys.Where(id => _roster.Find(id) is null).ToArray())
            _memberState.Remove(id);
    }

    private void Publish(in TickInfo tick)
    {
        long now = Environment.TickCount64;
        if (now < _nextUpdate || !Players.Available || _channel is null)
            return;
        _nextUpdate = now + 250;

        var players = Players.All.Where(p => p.State == PlayerState.InGame && p.AccountId != 0).ToArray();
        var peers = Network.Peers;
        foreach (var old in _requestTime.Keys.Where(p => !peers.Contains(p.Peer)).ToArray())
            _requestTime.Remove(old);
        foreach (var old in _sent.Keys.Where(p => !peers.Contains(p)).ToArray())
            _sent.Remove(old);

        var snapshots = new Dictionary<Guid, PartyUpdate>();
        foreach (var peer in peers)
        {
            if (peer.State != NetPeerState.Ready)
                continue;

            var viewer = players.FirstOrDefault(p => p.Entity == peer.Player);
            _sent.TryGetValue(peer, out var previous);
            var party = viewer is null ? null : _roster.Find(viewer.AccountId);
            if (party is null)
            {
                if (previous is not null && _channel.SendTo(peer, new PartyUpdate(Guid.Empty, "", true, [])))
                    _sent.Remove(peer);
                continue;
            }

            if (!snapshots.TryGetValue(party.Id, out var current))
            {
                var rows = new PartyRow[party.Members.Count];
                for (int slot = 0; slot < rows.Length; slot++)
                {
                    ulong id = party.Members[slot];
                    var player = players.FirstOrDefault(p => p.AccountId == id);
                    var vitals = player?.Snapshot();
                    var last = _memberState.GetValueOrDefault(id) ?? new MemberState("Unknown character");
                    var sample = new MemberState(
                        DisplayName(id, player),
                        vitals?.Level is > 0 ? vitals.Level : last.Level,
                        vitals?.Health, vitals?.HealthMax, player?.Position, player is not null);
                    _memberState[id] = sample;
                    rows[slot] = new PartyRow(slot, sample.Name, sample.Level, sample.Health, sample.HealthMax,
                        id == party.Leader, sample.Online);
                }
                current = new PartyUpdate(party.Id, party.Name, true, rows, party.Icon);
                snapshots.Add(party.Id, current);
            }

            PartyUpdate message = current;
            if (previous?.Id == party.Id && previous.Rows.Length == current.Rows.Length && previous.Icon == current.Icon)
            {
                var changed = current.Rows.Where(row => row != previous.Rows[row.Slot]).ToArray();
                if (changed.Length == 0)
                    continue;
                message = current with { Full = false, Rows = changed };
            }
            if (_channel.SendTo(peer, message))
                _sent[peer] = current;
        }
    }

    private void Receive(PartyUpdate update, NetContext context)
    {
        if (!context.Sender.IsServer)
            return;

        Volatile.Write(ref _viewSession, Client.ClientWorldSession);
        var previous = Volatile.Read(ref _view);
        if (!update.Full && previous?.Id == update.Id)
        {
            var rows = (PartyRow[])previous.Rows.Clone();
            foreach (var row in update.Rows)
            {
                if ((uint)row.Slot < rows.Length)
                    rows[row.Slot] = row;
            }
            Volatile.Write(ref _view, previous with { Rows = rows });
        }
        else if (update.Full)
        {
            Volatile.Write(ref _view, update.Id == Guid.Empty ? null : update);
        }
    }

    private void ClearDisconnectedView(in TickInfo tick)
    {
        if (!Network.ServerHasKiln)
        {
            Volatile.Write(ref _view, null);
            Volatile.Write(ref _management, null);
            _confirmation = null;
            return;
        }

        long now = Environment.TickCount64;
        if (_window?.Open == true && now >= _nextRefresh)
        {
            _nextRefresh = now + 1000;
            _channel?.SendToServer(new PartyRequest("view"));
        }
    }

    private void Send(PartyRequest request)
    {
        Client.Post(() =>
        {
            if (_channel?.SendToServer(request) != true)
                _result = "The matching KilnParty server connection is unavailable.";
            _nextRefresh = Environment.TickCount64 + 500;
        });
    }

    private void DrawSettings(UiDraw ui)
    {
        if (_window is null)
            return;
        ui.Text($"KilnParty {Context.Info.Version}");
        _placement?.Controls(ui, _window);

        var state = Volatile.Read(ref _management);
        if (state is null)
        {
            ui.Text("Join a server running this version of KilnParty to manage a party.");
            return;
        }

        if (_result is { } result)
            ui.Text(result);
        if (_confirmation is { } pending)
        {
            ui.Text(pending.Action == "disband" ? "Disband this party?" : "Remove this member?");
            if (ui.Button("Confirm"))
            {
                Send(pending);
                _confirmation = null;
            }
            ui.SameLine();
            if (ui.Button("Cancel"))
                _confirmation = null;
            return;
        }

        ui.Text($"Your display name: {state.YourLabel}");
        ui.Separator("Party Controls");
        if (state.Name is null)
        {
            ui.InputText("Party name", ref _partyName, 120);
            if (ui.Button("Create Party"))
                Send(new PartyRequest("create", Name: _partyName));
        }
        else if (state.CanLead)
        {
            if (ui.Button("Disband Party"))
                _confirmation = new PartyRequest("disband");
        }
        else if (ui.Button("Leave Party"))
        {
            Send(new PartyRequest("leave"));
        }

        ui.Separator("Current Party");
        if (state.Name is not null)
        {
            ui.Text(state.Name);
            DrawGroupPicture(ui, state);
        }
        foreach (var member in state.Members)
        {
            ui.Text(PersonLabel(member));
            if (state.CanLead && !member.IsYou)
            {
                if (ui.Button($"Remove##{member.Token}"))
                    _confirmation = new PartyRequest("remove", member.Token);
                ui.SameLine();
                if (ui.Button($"Transfer leadership##{member.Token}"))
                    Send(new PartyRequest("transfer", member.Token));
            }
        }

        ui.Separator("Available Players");
        if (state.Name is null)
            ui.Text("Create or join a party to invite others.");
        else
            ui.InputText("Search by display name", ref _search);
        foreach (var person in state.Available.Where(p => p.Name.Contains(_search, StringComparison.OrdinalIgnoreCase)))
        {
            ui.Text(PersonLabel(person));
            if (ui.Button($"Invite##{person.Token}"))
                Send(new PartyRequest("invite", person.Token));
        }

        ui.Separator("Pending Invitations");
        foreach (var invitation in state.Invitations)
        {
            var person = invitation.Other;
            ui.Text(invitation.Incoming ? $"From {person.Name}" : $"Pending for {person.Name}");
            if (invitation.Incoming)
            {
                if (ui.Button($"Accept##{person.Token}"))
                    Send(new PartyRequest("accept", person.Token));
                ui.SameLine();
                if (ui.Button($"Decline##{person.Token}"))
                    Send(new PartyRequest("decline", person.Token));
            }
            else if (ui.Button($"Cancel invitation##{person.Token}"))
            {
                Send(new PartyRequest("cancel", person.Token));
            }
        }
    }

    private void DrawGroupPicture(UiDraw ui, PartyManagement state)
    {
        ui.Text($"Group profile picture: {state.Icon}");
        if (PartyIcons.Image(state.Icon) is { } preview)
            ui.Image(preview, 32, 32);
        if (!state.CanLead)
            return;

        foreach (var icon in PartyIcons.Choices)
        {
            if (icon == state.Icon)
                continue;

            bool clicked;
            if (PartyIcons.Image(icon) is { } image)
            {
                clicked = ui.ImageButton($"##group-picture-{icon}", image, 26, 26);
                ui.SameLine();
                ui.Text(icon.ToString());
            }
            else
            {
                clicked = ui.Button(icon == PartyIcon.None ? "Clear picture" : $"{PartyIcons.Symbol(icon)} {icon}");
            }
            if (clicked)
                Send(new PartyRequest("set-icon", PartyId: state.PartyId, Icon: icon));
        }
    }

    private static string PersonLabel(PartyPerson person)
    {
        string level = person.Level is int value ? $" · Lv {value}" : "";
        string leader = person.Leader ? " · Leader" : "";
        string status = person.Online ? " · Online" : " · Offline";
        return $"● {person.Name}{level}{leader}{status}";
    }

    [Subscribe]
    private void DrawParty(RenderFrameEvent frame)
    {
        bool inWorld = Network.ServerHasKiln && Volatile.Read(ref _viewSession) == Client.ClientWorldSession;
        _placement?.Draw(frame, inWorld ? Volatile.Read(ref _view) : null);
    }
}
