using Kiln;

namespace KilnParty;

public sealed record PartyRow(int Slot, string Name, int? Level, int? Health, int? HealthMax, bool Leader, bool Online,
    PartyIcon PersonalIcon = PartyIcon.None, string? Portrait = null);
public sealed record PartyUpdate(Guid Id, string Name, bool Full, PartyRow[] Rows);

public sealed record PartyRequest(string Action, int Target = 0, string Name = "",
    PartyIcon Icon = PartyIcon.None, string? Portrait = null);
public sealed record PartyPerson(int Token, string Name, int? Level, bool Online, bool Leader, bool IsYou,
    PartyIcon Icon = PartyIcon.None, string? Portrait = null);
public sealed record PartyInvitation(PartyPerson Other, bool Incoming);
public sealed record PartyInviteNotice(string Inviter, string Party);
public sealed record PartyManagement(string? Name, bool CanLead, PartyPerson[] Members,
    PartyPerson[] Available, PartyInvitation[] Invitations, string YourLabel, string? Result = null, bool Open = false,
    PartyIcon PersonalIcon = PartyIcon.None,
    string PersonalName = "", string? PersonalPortrait = null);

public sealed class KilnPartyMod : Mod
{
    private readonly PartyRoster _roster = new();
    private readonly Dictionary<ulong, MemberState> _memberState = new();
    private readonly Dictionary<ulong, PlayerProfile> _profiles = new();
    private sealed record PlayerProfile(PartyIcon Icon = PartyIcon.None, string Name = "", string? Portrait = null);
    private static readonly PlayerProfile DefaultProfile = new();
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
    private PlayerProfile _personalProfile = DefaultProfile;
    private PlayerProfile? _confirmedProfile;
    private uint _iconSession;
    private long _nextIconSync;
    private string _profileFile = "";
    private string _displayNameInput = "";
    private SurvivorPortraits _portraits = null!;

    public override void OnLoad()
    {
        _portraits = new SurvivorPortraits(Context.Info.Directory, message => Log.Info(message));
        if (!Network.Available)
        {
            Log.Info("KilnParty needs the Kiln network capability.");
            return;
        }

        _channel = Network.Channel("kiln-party:roster", version: "3")
            .RegisterJson<PartyUpdate>(Receive, NetDirection.ToClient)
            .RegisterJson<PartyRequest>(HandleRequest, NetDirection.ToServer)
            .RegisterJson<PartyManagement>(ReceiveManagement, NetDirection.ToClient)
            .RegisterJson<PartyInviteNotice>(ReceiveInviteNotice, NetDirection.ToClient);
        if (!Client.IsClient)
            Context.Tick.Pre += Publish;
        else
        {
            _profileFile = Path.Combine(Context.DataDirectory, "personal-profile.json");
            LoadPersonalProfile();
            Client.Tick += ClearDisconnectedView;
            if (Ui.Available)
            {
                _placement = new PartyPlacement(Context.DataDirectory, _portraits);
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
        if (request.Action == "set-profile")
        {
            if (TryNormalizeProfile(request.Icon, request.Name, request.Portrait, out var profile))
            {
                if (profile == DefaultProfile)
                    _profiles.Remove(player.AccountId);
                else
                    _profiles[player.AccountId] = profile;
                _channel.SendTo(context.Sender, Management(player.AccountId));
            }
            return;
        }

        var target = _tokens.FirstOrDefault(pair => pair.Value == request.Target).Key;
        string? result = request.Action switch
        {
            "view" => null,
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
            var memberProfile = _profiles.GetValueOrDefault(id, DefaultProfile);
            return new PartyPerson(Token(id), DisplayName(id, live), level is > 0 ? level : null, live is not null,
                party?.Leader == id, viewer == id, memberProfile.Icon, memberProfile.Portrait);
        }
        var members = party?.Members.Select(Person).ToArray() ?? [];
        var available = party is null ? [] : online.Where(p => _roster.Find(p.AccountId) is null)
            .Select(p => Person(p.AccountId)).ToArray();
        var invitations = _roster.InvitationsFor(viewer, Environment.TickCount64)
            .Select(i => new PartyInvitation(Person(i.Recipient == viewer ? i.Sender : i.Recipient), i.Recipient == viewer))
            .ToArray();
        var profile = _profiles.GetValueOrDefault(viewer, DefaultProfile);
        return new PartyManagement(party?.Name, party?.Leader == viewer, members, available, invitations,
            DisplayName(viewer, online.FirstOrDefault(p => p.AccountId == viewer)),
            PersonalIcon: profile.Icon, PersonalName: profile.Name, PersonalPortrait: profile.Portrait);
    }

    private int Token(ulong id)
    {
        if (!_tokens.TryGetValue(id, out int token))
            _tokens[id] = token = ++_lastToken;
        return token;
    }

    private string DisplayName(ulong id, Player? player) =>
        _profiles.TryGetValue(id, out var profile) && profile.Name.Length != 0 ? profile.Name : PlatformName(id, player);

    private string PlatformName(ulong id, Player? player) =>
        string.IsNullOrWhiteSpace(player?.Name)
            ? _memberState.GetValueOrDefault(id)?.Name ?? "Name unavailable"
            : player.Name;

    private void ReceiveManagement(PartyManagement state, NetContext context)
    {
        if (!context.Sender.IsServer)
            return;
        if (state.Result is not null)
            _result = state.Result;
        _iconSession = Client.ClientWorldSession;
        _confirmedProfile = new PlayerProfile(state.PersonalIcon, state.PersonalName, state.PersonalPortrait);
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
        if (action == "invite" && _roster.Find(actor) is { } party)
            NotifyInvite(actor, target, party.Name);
        PruneMemberState();
        return $"Party action complete ({action}).";
    }

    private void NotifyInvite(ulong actor, ulong target, string party)
    {
        if (_channel is null || !Capabilities.Is("kiln.players"))
            return;

        var players = Players.All;
        var recipient = players.FirstOrDefault(p => p.AccountId == target && p.State == PlayerState.InGame);
        if (recipient is null)
            return;
        var peer = Network.Peers.FirstOrDefault(p => p.State == NetPeerState.Ready && p.Player == recipient.Entity);
        if (peer is null)
            return;

        var inviter = players.FirstOrDefault(p => p.AccountId == actor);
        _channel.SendTo(peer, new PartyInviteNotice(DisplayName(actor, inviter), party));
    }

    private static void ReceiveInviteNotice(PartyInviteNotice notice, NetContext context)
    {
        if (context.Sender.IsServer && Ui.Available)
            Hud.Toast($"{notice.Inviter} invited you to {notice.Party}. Press F9 to respond.", seconds: 7);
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
                        PlatformName(id, player),
                        vitals?.Level is > 0 ? vitals.Level : last.Level,
                        vitals?.Health, vitals?.HealthMax, player?.Position, player is not null);
                    _memberState[id] = sample;
                    var profile = _profiles.GetValueOrDefault(id, DefaultProfile);
                    rows[slot] = new PartyRow(slot, DisplayName(id, player), sample.Level, sample.Health, sample.HealthMax,
                        id == party.Leader, sample.Online, profile.Icon, profile.Portrait);
                }
                current = new PartyUpdate(party.Id, party.Name, true, rows);
                snapshots.Add(party.Id, current);
            }

            PartyUpdate message = current;
            if (previous?.Id == party.Id && previous.Rows.Length == current.Rows.Length)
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
            _confirmedProfile = null;
            return;
        }

        long now = Environment.TickCount64;
        if ((_iconSession != Client.ClientWorldSession || _confirmedProfile != _personalProfile) && now >= _nextIconSync)
        {
            _nextIconSync = now + 1000;
            var profile = _personalProfile;
            _channel?.SendToServer(new PartyRequest("set-profile", Name: profile.Name, Icon: profile.Icon,
                Portrait: profile.Portrait));
        }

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
        ui.TextWrapped($"KilnParty {Context.Info.Version}");
        _placement?.Controls(ui, _window);
        ui.Separator("Your profile");
        ui.TextWrapped("Display name");
        ui.NextItemWidth(-1);
        ui.InputText("##display-name", ref _displayNameInput, 120);
        bool nameButtonsFit = ButtonsFit(ui, "Save display name", "Use platform name");
        if (SettingsButton(ui, "Save display name"))
            SavePersonalProfile(_personalProfile.Icon, _displayNameInput, _personalProfile.Portrait);
        if (nameButtonsFit)
            ui.SameLine(spacing: MathF.Ceiling(8 * ui.Scale));
        if (SettingsButton(ui, "Use platform name"))
            SavePersonalProfile(_personalProfile.Icon, "", _personalProfile.Portrait);
        ui.TextWrapped("Personal picture");
        DrawIconChoices(ui);

        var state = Volatile.Read(ref _management);
        if (state is null)
        {
            ui.TextWrapped("Join a server running this version of KilnParty to manage a party.");
            return;
        }

        if (_result is { } result)
            ui.TextWrapped(result);
        if (_confirmation is { } pending)
        {
            ui.TextWrapped(pending.Action == "disband" ? "Disband this party?" : "Remove this member?");
            bool confirmButtonsFit = ButtonsFit(ui, "Confirm", "Cancel");
            if (SettingsButton(ui, "Confirm"))
            {
                Send(pending);
                _confirmation = null;
            }
            if (confirmButtonsFit)
                ui.SameLine(spacing: MathF.Ceiling(8 * ui.Scale));
            if (SettingsButton(ui, "Cancel"))
                _confirmation = null;
            return;
        }

        ui.TextWrapped($"Your display name: {state.YourLabel}");
        ui.Separator("Party Controls");
        if (state.Name is null)
        {
            ui.TextWrapped("Party name");
            ui.NextItemWidth(-1);
            ui.InputText("##party-name", ref _partyName, 120);
            if (SettingsButton(ui, "Create Party"))
                Send(new PartyRequest("create", Name: _partyName));
        }
        else if (state.CanLead)
        {
            if (SettingsButton(ui, "Disband Party"))
                _confirmation = new PartyRequest("disband");
        }
        else if (SettingsButton(ui, "Leave Party"))
        {
            Send(new PartyRequest("leave"));
        }

        ui.Separator("Current Party");
        if (state.Name is not null)
            ui.TextWrapped(state.Name);
        foreach (var member in state.Members)
        {
            DrawPerson(ui, member);
            if (state.CanLead && !member.IsYou)
            {
                bool actionsFit = ButtonsFit(ui, "Remove", "Transfer leadership");
                if (SettingsButton(ui, $"Remove##{member.Token}"))
                    _confirmation = new PartyRequest("remove", member.Token);
                if (actionsFit)
                    ui.SameLine(spacing: MathF.Ceiling(8 * ui.Scale));
                if (SettingsButton(ui, $"Transfer leadership##{member.Token}"))
                    Send(new PartyRequest("transfer", member.Token));
            }
        }

        ui.Separator("Available Players");
        if (state.Name is null)
            ui.TextWrapped("Create or join a party to invite others.");
        else
        {
            ui.TextWrapped("Search by display name");
            ui.NextItemWidth(-1);
            ui.InputText("##available-player-search", ref _search);
        }
        foreach (var person in state.Available.Where(p => p.Name.Contains(_search, StringComparison.OrdinalIgnoreCase)))
        {
            DrawPerson(ui, person);
            if (SettingsButton(ui, $"Invite##{person.Token}"))
                Send(new PartyRequest("invite", person.Token));
        }

        ui.Separator("Pending Invitations");
        foreach (var invitation in state.Invitations)
        {
            var person = invitation.Other;
            DrawPerson(ui, person, invitation.Incoming ? "From " : "Pending for ");
            if (invitation.Incoming)
            {
                bool inviteButtonsFit = ButtonsFit(ui, "Accept", "Decline");
                if (SettingsButton(ui, $"Accept##{person.Token}"))
                    Send(new PartyRequest("accept", person.Token));
                if (inviteButtonsFit)
                    ui.SameLine(spacing: MathF.Ceiling(8 * ui.Scale));
                if (SettingsButton(ui, $"Decline##{person.Token}"))
                    Send(new PartyRequest("decline", person.Token));
            }
            else if (SettingsButton(ui, $"Cancel invitation##{person.Token}"))
            {
                Send(new PartyRequest("cancel", person.Token));
            }
        }
    }

    private static bool ButtonsFit(UiDraw ui, string first, string second) =>
        ui.MeasureText(first).Width + ui.MeasureText(second).Width + 5 * MathF.Ceiling(8 * ui.Scale) <= ui.Cursor.AvailWidth;

    internal static bool SettingsButton(UiDraw ui, string label)
    {
        int separator = label.IndexOf("##", StringComparison.Ordinal);
        string caption = separator < 0 ? label : label[..separator];
        float padding = MathF.Ceiling(8 * ui.Scale);
        float width = ui.Cursor.AvailWidth - 2 * padding;
        using var framePadding = ui.PushVar(UiStyleVar.FramePadding, padding, 4 * ui.Scale);
        if (ui.MeasureText(caption).Width <= width)
            return ui.Button(label);

        List<string> lines = [];
        string rest = caption;
        while (rest.Length > 0)
        {
            var (line, remaining) = PartyText.TakeLine(rest, width, text => ui.MeasureText(text).Width);
            if (line.Length == 0)
                return ui.Button(label);
            lines.Add(line);
            rest = remaining;
        }
        return ui.Button(string.Join("\n", lines) + "###" + label, ui.Cursor.AvailWidth);
    }

    private void DrawIconChoices(UiDraw ui)
    {
        float scale = ui.Scale;
        float gap = MathF.Ceiling(8 * scale);
        float idealWidth = MathF.Ceiling(108 * scale);
        float artSize = 36 * scale;
        float height = MathF.Ceiling(artSize + 3 * gap + 2 * ui.Cursor.LineHeight);
        float scrollbar = MathF.Ceiling(18 * scale);
        int count = PartyIcons.Choices.Length + _portraits.Entries.Count();
        bool hasSelectedPortrait = _portraits.Contains(_personalProfile.Portrait);
        float maxHeight = Math.Max(height, Math.Min(ui.Cursor.AvailHeight, 235 * scale));
        float outerWidth = ui.Cursor.AvailWidth;
        int columns = Math.Clamp((int)((outerWidth + gap) / (idealWidth + gap)), 1, count);
        int rows = (count + columns - 1) / columns;
        bool scroll = rows * (height + gap) - gap > maxHeight;
        if (scroll)
        {
            columns = Math.Clamp((int)((outerWidth - scrollbar + gap) / (idealWidth + gap)), 1, columns);
            rows = (count + columns - 1) / columns;
        }
        float regionHeight = Math.Min(rows * (height + gap) - gap, maxHeight);
        using var scrollbarStyle = ui.PushVar(UiStyleVar.ScrollbarSize, scrollbar);
        bool visible = ui.BeginChild("personal-picture-grid", 0, regionHeight, UiChildFlags.None,
            scroll ? UiWindowFlags.AlwaysVerticalScrollbar : UiWindowFlags.None);
        try
        {
            if (!visible)
                return;
            float contentWidth = Math.Min(ui.Cursor.AvailWidth, outerWidth - (scroll ? scrollbar : 0));
            float width = Math.Min(idealWidth, MathF.Floor((contentWidth - (columns - 1) * gap) / columns));
            if (width <= 0)
                return;
            using var spacing = ui.PushVar(UiStyleVar.ItemSpacing, gap, gap);
            int index = 0;
            void Cell(PartyIcon icon, string? portrait, string title)
            {
                if (index++ % columns != 0)
                    ui.SameLine(spacing: gap);

                bool saved = portrait is not null
                    ? _personalProfile.Portrait == portrait
                    : _personalProfile.Portrait is null && _personalProfile.Icon == icon;
                if (ui.Button($"##avatar-{portrait ?? icon.ToString()}", width, height) && !saved)
                    SavePersonalProfile(icon, _personalProfile.Name, portrait);
                bool selected = saved || (portrait is null && icon == PartyIcon.None
                    && _personalProfile.Portrait is not null && !hasSelectedPortrait);
                var bounds = ui.LastItem;
                ui.Tooltip(selected ? $"{title} (selected)" : title);
                if (!bounds.Visible)
                    return;

                if (selected)
                    ui.DrawRect(UiLayer.Window, bounds.MinX + 1, bounds.MinY + 1, bounds.MaxX - 1, bounds.MaxY - 1,
                        ui.Palette.Accent, rounding: 4 * scale, thickness: 2 * scale);
                float center = (bounds.MinX + bounds.MaxX) / 2;
                float size = Math.Min(artSize, Math.Max(1, width - 2 * gap));
                DrawAvatarArt(ui, icon, portrait, center - size / 2,
                    bounds.MinY + gap + (artSize - size) / 2, size);
                float labelWidth = width - gap;
                float labelY = bounds.MinY + artSize + 2 * gap;
                Func<string, float> measure = text => ui.MeasureText(text).Width;
                var (first, rest) = PartyText.TakeLine(title, labelWidth, measure);
                DrawLabel(first, labelY);
                if (rest.Length > 0)
                    DrawLabel(PartyText.Fit(rest, labelWidth, measure), labelY + ui.Cursor.LineHeight);

                void DrawLabel(string label, float y) =>
                    ui.DrawText(UiLayer.Window, center - measure(label) / 2, y, label, ui.Palette.Text);
            }

            foreach (var icon in PartyIcons.Choices)
                Cell(icon, null, icon == PartyIcon.None ? "Default" : icon.ToString());
            foreach (var portrait in _portraits.Entries)
                Cell(PartyIcon.None, portrait.Id, portrait.Name);
        }
        finally
        {
            ui.EndChild();
        }
    }

    private void DrawAvatarArt(UiDraw ui, PartyIcon icon, string? portrait, float x, float y, float size)
    {
        if (portrait is not null)
            icon = PartyIcon.None;
        if ((portrait is null ? PartyIcons.Image(icon) : _portraits.Image(portrait)) is { } image)
        {
#pragma warning disable KILNX033 // Draw the asset in the grid's clipped window layer.
            var (width, height) = SurvivorPortraits.Fit(image, size);
            float left = x + (size - width) / 2;
            float top = y + (size - height) / 2;
            if (ui.NineSliceImage(image, left, top, left + width, top + height,
                new UiNineSliceOptions { Stretch = true }, layer: UiLayer.Window))
                return;
#pragma warning restore KILNX033
        }

        if (icon != PartyIcon.None)
        {
            string symbol = PartyIcons.Symbol(icon);
            var measure = ui.MeasureText(symbol, size);
            ui.DrawText(UiLayer.Window, x + (size - measure.Width) / 2, y, symbol, ui.Palette.Text, size);
            return;
        }

        ui.DrawRect(UiLayer.Window, x + size * .38f, y + size * .16f, x + size * .62f, y + size * .4f,
            ui.Palette.Text, rounding: size * .12f);
        ui.DrawRect(UiLayer.Window, x + size * .25f, y + size * .48f, x + size * .75f, y + size * .8f,
            ui.Palette.Text, rounding: size * .12f);
    }

    private void DrawPerson(UiDraw ui, PartyPerson person, string prefix = "")
    {
        float size = Math.Min(ui.Cursor.LineHeight, ui.Cursor.AvailWidth / 4);
        if (size > 0)
        {
            var cursor = ui.Cursor;
            DrawAvatarArt(ui, person.Icon, person.Portrait, cursor.ScreenX, cursor.ScreenY, size);
            ui.Space(size, size);
            ui.SameLine(spacing: 6 * ui.Scale);
        }
        ui.TextWrapped(prefix + PersonLabel(person));
    }

    private static bool TryNormalizeProfile(PartyIcon icon, string? name, string? portrait, out PlayerProfile profile)
    {
        profile = DefaultProfile;
        if (!Enum.IsDefined(icon) || name is null || name.Length > 120 || name.Any(char.IsControl))
            return false;

        string trimmed = name.Trim();
        if (trimmed.Length > 30)
            return false;
        // The server forwards stable IDs. Each client resolves art using its own catalog.
        if (SurvivorPortraits.IsValidId(portrait))
            profile = new PlayerProfile(PartyIcon.None, trimmed, portrait);
        else
            profile = new PlayerProfile(icon, trimmed);
        return true;
    }

    private void LoadPersonalProfile()
    {
        try
        {
            if (File.Exists(_profileFile)
                && System.Text.Json.JsonSerializer.Deserialize<PlayerProfile>(File.ReadAllText(_profileFile)) is { } saved
                && TryNormalizeProfile(saved.Icon, saved.Name, saved.Portrait, out var profile))
                _personalProfile = profile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Log.Info($"Could not read personal profile: {ex.Message}");
        }
        _displayNameInput = _personalProfile.Name;
    }

    private void SavePersonalProfile(PartyIcon icon, string name, string? portrait = null)
    {
        if (!TryNormalizeProfile(icon, name, portrait, out var profile))
        {
            Hud.Toast("Use a display name of up to 30 characters with no control characters.");
            return;
        }
        try
        {
            Directory.CreateDirectory(Context.DataDirectory);
            string temporary = _profileFile + ".tmp";
            File.WriteAllText(temporary, System.Text.Json.JsonSerializer.Serialize(profile));
            File.Move(temporary, _profileFile, overwrite: true);
            if (profile.Name != _personalProfile.Name || name != _personalProfile.Name)
                _displayNameInput = profile.Name;
            _personalProfile = profile;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Hud.Toast("Couldn't save your profile.");
        }
    }

    private static string PersonLabel(PartyPerson person)
    {
        string level = person.Level is int value ? $" · Lv {value}" : "";
        string leader = person.Leader ? " · Leader" : "";
        string status = person.Online ? " · Online" : " · Offline";
        return $"{person.Name}{level}{leader}{status}";
    }

    [Subscribe]
    private void DrawParty(RenderFrameEvent frame)
    {
        bool inWorld = Network.ServerHasKiln && Volatile.Read(ref _viewSession) == Client.ClientWorldSession;
        _placement?.Draw(frame, inWorld ? Volatile.Read(ref _view) : null);
    }
}
