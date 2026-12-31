using Kiln;

namespace KilnParty;

public sealed record PartyRow(int Slot, string Name, int? Level, int? Health, int? HealthMax, bool Leader, bool Online,
    PartyIcon PersonalIcon = PartyIcon.None, string? Portrait = null);
public sealed record PartyUpdate(Guid Id, string Name, bool Full, PartyRow[] Rows);

public sealed record PartyRequest(string Action, int Target = 0, string Name = "",
    PartyIcon Icon = PartyIcon.None, string? Portrait = null, Guid PartyId = default, int SharingRevision = 0,
    PartyProgressionSettings? Sharing = null, Guid InviteQuery = default);
public sealed record PartyPerson(int Token, string Name, int? Level, bool Online, bool Leader, bool IsYou,
    PartyIcon Icon = PartyIcon.None, string? Portrait = null);
public sealed record PartyInvitation(PartyPerson Other, bool Incoming);
public sealed record PartyInviteNotice(Guid Id, string Inviter, long RemainingMs);
public sealed record PartyInviteSnapshot(Guid Query, PartyInviteNotice[] Invitations);
public sealed record PartyManagement(string? Name, bool CanLead, PartyPerson[] Members,
    PartyPerson[] Available, PartyInvitation[] Invitations, string YourLabel, string? Result = null, bool Open = false,
    PartyIcon PersonalIcon = PartyIcon.None,
    string PersonalName = "", string? PersonalPortrait = null, string? SteamName = null, int? Level = null,
    int? Health = null, int? HealthMax = null, Guid PartyId = default, int SharingRevision = 0,
    PartyProgressionSettings? Sharing = null);

public sealed class KilnPartyMod : Mod
{
    private readonly PartyRoster _roster = new();
    private PartyProgression? _progression;
    private ModConfig<PartyProgressionSettings>? _sharingDefaults;
    private PartyProgressionSettings? _sharingDraft;
    private Guid _sharingParty;
    private int _sharingRevision = -1;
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
    private UiScreen? _screen;
    private PartyManagement? _management;
    private readonly Dictionary<ulong, int> _tokens = new();
    private readonly Dictionary<(NetPeer Peer, string Group), long> _requestTime = new();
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
    private SurvivorPortraits.AvatarFolder _survivorFolder = null!;
    private enum SettingsSection { Accessibility, Party, Picture, Profile }
    private SettingsSection _section = SettingsSection.Party;
    private static readonly string[] SectionNames =
        ["Accessibility", "Party Controls", "Personal Picture", "Your Profile"];
    private bool _openSelectedAvatarFolder = true;
    private HealthBarSettings? _healthBars;
    private string? _customFolderError;
    private readonly PartyInviteToasts _inviteToasts = new();

    public override void OnLoad()
    {
        _portraits = new SurvivorPortraits(Context.Files.ReadAllBytes, Context.Files.Enumerate, message => Log.Info(message));
        if (!Network.Available)
        {
            Log.Info("KilnParty needs the Kiln network capability.");
            return;
        }

        _channel = Network.Channel("kiln-party:roster", version: "5")
            .RegisterJson<PartyUpdate>(Receive, NetDirection.ToClient)
            .RegisterJson<PartyRequest>(HandleRequest, NetDirection.ToServer)
            .RegisterJson<PartyManagement>(ReceiveManagement, NetDirection.ToClient)
            .RegisterJson<PartyInviteSnapshot>(ReceiveInviteSnapshot, NetDirection.ToClient);
        if (!Client.IsClient)
        {
            _sharingDefaults = Config.Register<PartyProgressionSettings>(ConfigKind.Server);
            _progression = new PartyProgression(_roster, message => Log.Info(message));
            if (_sharingDefaults.Value.Log)
                Log.Info("Party progression sharing initialized.");
            Context.Tick.Pre += Publish;
        }
        else
        {
            _profileFile = Path.Combine(Context.DataDirectory, "personal-profile.json");
            LoadPersonalProfile();
            _survivorFolder = _portraits.CreateFolders();
            _portraits.Custom = new CustomAvatars(Context.DataDirectory, message => Log.Info(message));
            _ = _portraits.Custom.Refresh();
            _healthBars = new HealthBarSettings(Context.DataDirectory);
            Client.Tick += ClearDisconnectedView;
            if (Ui.Available)
            {
                _placement = new PartyPlacement(Context.DataDirectory, _portraits);
#pragma warning disable KILNX033 // The current SDK exposes the game-look selection.
                _screen = Ui.Screen(UiText.Of(("en", "KilnParty")), DrawSettings,
                    new UiScreenOptions
                    {
                        Width = PartySettingsLayout.WindowWidth, Height = PartySettingsLayout.WindowHeight,
                        Resizable = true, TitleBar = false, CloseOnEscape = true, Style = UiStyle.Game, ClassicLook = false
                    });
#pragma warning restore KILNX033
                KeyBindings.Register("kiln-party.gui", "F9", ToggleManagement, "Open party management", "KilnParty");
                KeyBindings.Register("kiln-party.hud.toggle", "Ctrl+F9", TogglePartyHud, "Hide/show party HUD", "KilnParty");
                Ui.Screens.Changed += OnScreenChanged;
            }
        }
    }

    public override void OnUnload()
    {
        if (Client.IsClient)
            Client.Tick -= ClearDisconnectedView;
        if (_screen is not null)
            Ui.Screens.Changed -= OnScreenChanged;
        _screen?.Dispose();
        _placement?.Dispose();
        _portraits?.Custom?.Dispose();
        _progression?.Reset();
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
        var bucket = (context.Sender, request.Action is "view" or "sharing" or "invite-notices" ? request.Action : "party");
        if (_requestTime.TryGetValue(bucket, out long last) && now - last < (bucket.Item2 is "view" or "invite-notices" ? 500 : 125))
            return;
        _requestTime[bucket] = now;
        if (request.Action == "invite-notices")
        {
            if (request.InviteQuery != Guid.Empty)
            {
                var notices = _roster.InvitationsFor(player.AccountId, now)
                    .Where(i => i.Recipient == player.AccountId)
                    .Select(i => new PartyInviteNotice(i.Id,
                        DisplayName(i.Sender, Players.All.FirstOrDefault(p => p.AccountId == i.Sender)),
                        i.Expires - now)).ToArray();
                _channel.SendTo(context.Sender, new PartyInviteSnapshot(request.InviteQuery, notices));
            }
            return;
        }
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
            "remove" or "disband" when !MatchesParty(request, _roster.Find(player.AccountId)?.Id)
                => "Party changed. Please try again.",
            "sharing" => UpdateSharing(player.AccountId, request),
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
        var local = online.FirstOrDefault(p => p.AccountId == viewer);
        var vitals = local?.Snapshot();
        return new PartyManagement(party?.Name, party?.Leader == viewer, members, available, invitations,
            DisplayName(viewer, online.FirstOrDefault(p => p.AccountId == viewer)),
            PersonalIcon: profile.Icon, PersonalName: profile.Name, PersonalPortrait: profile.Portrait,
            SteamName: PlatformName(viewer, local), Level: vitals?.Level, Health: vitals?.Health, HealthMax: vitals?.HealthMax,
            PartyId: party?.Id ?? Guid.Empty, SharingRevision: party?.SharingRevision ?? 0, Sharing: party?.Sharing);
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
        if (_confirmation is { } pending && !IsCurrent(pending, state))
            _confirmation = null;
        Volatile.Write(ref _management, state);
        if (state.Open)
            ShowManagement();
    }

    internal static bool MatchesParty(PartyRequest request, Guid? partyId) =>
        request.PartyId != Guid.Empty && request.PartyId == partyId;

    internal static bool IsCurrent(PartyRequest request, PartyManagement state) =>
        state.CanLead && MatchesParty(request, state.PartyId)
        && (request.Action == "disband" || state.Members.Any(m => !m.IsYou && m.Token == request.Target));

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
            "create" => name.Length is >= 1 and <= 30 && !name.Any(char.IsControl) && _roster.Create(actor, name, _sharingDefaults?.Value),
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
        _progression?.MembershipChanged();
        if (action is "create" or "accept")
            AnnounceSharing(actor);
        else if (action == "direct-add")
            AnnounceSharing(target);
        PruneMemberState();
        return $"Party action complete ({action}).";
    }

    private string UpdateSharing(ulong actor, PartyRequest request)
    {
        if (request.Sharing is null || !_roster.UpdateSharing(actor, request.PartyId, request.SharingRevision, request.Sharing))
            return "Sharing settings refused. Only the current party leader can update the latest settings.";

        _progression?.SettingsChanged(request.PartyId);
        if (request.Sharing.Log)
            Log.Info($"Party sharing settings updated by {actor}.");
        return "Party sharing settings applied.";
    }

    [Subscribe]
    private void OnSharingPlayerJoined(PlayerJoinedEvent joined)
    {
        if (!Client.IsClient)
            AnnounceSharing(joined.Player.AccountId);
    }

    private void AnnounceSharing(ulong account)
    {
        if (_roster.Find(account) is not { } party || !party.Sharing.AnnounceInChat || !Chat.Available || !Players.Available)
            return;
        string status = party.Sharing.ShareExperience && Progression.Status is { Program: true, ExperienceGains: true }
            ? "Party XP sharing is active." : "Party XP sharing is inactive.";
        foreach (var member in Players.All.Where(player => player.State == PlayerState.InGame
            && party.Members.Contains(player.AccountId)))
            _ = Chat.Tell(member.Entity, $"KilnParty: {status}");
    }

    private void PollInviteNotices(GameScreen screen, long now)
    {
        if (!Ui.Available || !Network.ServerHasKiln || !PartyUiVisibility.AllowsUi(screen, Client.State))
        {
            _inviteToasts.Suspend();
            return;
        }

        // The server roster is the queue: query only when the answer can be shown.
        if (_inviteToasts.BeginPoll(Client.ClientWorldSession, now) is { } query)
            _channel?.SendToServer(new PartyRequest("invite-notices", InviteQuery: query));
    }

    private void ReceiveInviteSnapshot(PartyInviteSnapshot snapshot, NetContext context)
    {
        if (!context.Sender.IsServer || !Ui.Available)
            return;
        if (!Network.ServerHasKiln || !PartyUiVisibility.AllowsUi(Ui.Screens.Current, Client.State))
        {
            _inviteToasts.Suspend();
            return;
        }
        foreach (var toast in _inviteToasts.Receive(snapshot, Client.ClientWorldSession, Environment.TickCount64))
            Hud.Toast(toast.Text, ToastKind.Info, seconds: toast.Seconds);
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

    [Subscribe]
    private void ShareKnowledge(KnowledgeChangedEvent change) => _progression?.ObserveKnowledge(change);

    [Subscribe]
    private void ShareExperience(PlayerExperienceGainedEvent gain) => _progression?.ObserveExperience(gain);

    private void Publish(in TickInfo tick)
    {
        _progression?.Tick(tick.Step);
        long now = Environment.TickCount64;
        if (now < _nextUpdate || !Players.Available || _channel is null)
            return;
        _nextUpdate = now + 250;

        var knownPlayers = Players.All.Where(p => p.AccountId != 0).ToArray();
        var players = knownPlayers.Where(p => p.State == PlayerState.InGame).ToArray();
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

            var viewer = knownPlayers.FirstOrDefault(p => p.Entity == peer.Player);
            if (viewer is null)
                continue;

            _sent.TryGetValue(peer, out var previous);
            var party = _roster.Find(viewer.AccountId);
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
        var screen = Ui.Available ? Ui.Screens.Current : GameScreen.None;
        PollInviteNotices(screen, Environment.TickCount64);
        if (screen is { State: GameUiState.Load } or { Kind: ScreenKind.Loading }
            or { State: GameUiState.Play, Hud: HudScreen.NoUi })
            return;

        if (!Network.ServerHasKiln)
        {
            // A temporary network gap in the same world can be followed by roster deltas.
            if (screen.Kind is ScreenKind.MainMenu or ScreenKind.Title
                || Volatile.Read(ref _viewSession) != Client.ClientWorldSession)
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

        if (_screen?.IsOpen == true && now >= _nextRefresh)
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
        if (_screen is not { } screen || !PartyUiVisibility.AllowsUi(Ui.Screens.Current, Client.State))
            return;

        var origin = ui.Cursor;
        var layout = PartySettingsLayout.Create(origin.AvailWidth, origin.AvailHeight, ui.Scale);
        if (layout.Scale <= 0)
            return;

        float scale = layout.Scale;
        using var text = ui.PushColor(UiColorSlot.Text, new(235, 221, 194));
        using var panel = ui.PushColor(UiColorSlot.ChildBg, new(0, 0, 0, 0));
        using var button = ui.PushColor(UiColorSlot.Button, new(69, 54, 43));
        using var hovered = ui.PushColor(UiColorSlot.ButtonHovered, new(93, 73, 51));
        using var active = ui.PushColor(UiColorSlot.ButtonActive, new(114, 85, 52));
        using var border = ui.PushColor(UiColorSlot.Border, new(136, 105, 67));
        using var track = ui.PushColor(UiColorSlot.ScrollbarBg, new(36, 30, 28));
        using var thumb = ui.PushColor(UiColorSlot.ScrollbarGrab, new(127, 104, 74));
        using var face = ui.Font(UiFont.Game);
        using var font = ui.FontSize(20 * scale / ui.Scale);
        using var padding = ui.PushVar(UiStyleVar.WindowPadding, 14 * scale, 12 * scale);
        using var spacing = ui.PushVar(UiStyleVar.ItemSpacing, 10 * scale, 8 * scale);

        ui.DrawRect(UiLayer.Window, origin.WindowX, origin.WindowY,
            origin.WindowX + origin.WindowWidth, origin.WindowY + origin.WindowHeight, new(58, 50, 46, 245));
        DrawTitle();
        Frame(layout.Navigation, "panel_large", new Color(178, 157, 138));
        Frame(layout.Content, "panel_large", new Color(208, 186, 161));
        Frame(layout.Profile, "panel_large", null);

        Place(layout.Navigation);
        DrawPanel(ui, "party-navigation", layout.Navigation.Width, layout.Navigation.Height, clip =>
        {
            for (int index = 0; index < SectionNames.Length; index++)
            {
                var section = (SettingsSection)index;
                if (ArtButton(ui, clip, SectionNames[index], $"section-{index}",
                    _section == section ? "button_selected" : "button_normal", ui.Cursor.AvailWidth, 48 * scale, scale))
                {
                    if (_section != section)
                    {
                        _confirmation = null;
                        _result = null;
                    }
                    _section = section;
                }
            }
        });

        Place(layout.Content);
        var contentId = _section == SettingsSection.Party && Volatile.Read(ref _management)?.Invitations.Any(invitation => invitation.Incoming) == true
            ? "party-content-incoming" : "party-content-" + _section;
        DrawPanel(ui, contentId, layout.Content.Width, layout.Content.Height, clip =>
        {
            using (ui.FontSize(29 * scale / ui.Scale))
                ui.TextWrapped(SectionNames[(int)_section]);
            Divider();
            switch (_section)
            {
                case SettingsSection.Profile: DrawProfile(ui, clip, scale); break;
                case SettingsSection.Accessibility: _healthBars?.Draw(ui, clip); break;
                case SettingsSection.Party:
                    DrawIncomingInvitations(ui, clip);
                    _placement?.Controls(ui, screen);
                    DrawPartyControls(ui, clip);
                    break;
                case SettingsSection.Picture: DrawAvatarBrowser(ui, clip, scale); break;
            }
        });

        var profile = layout.Profile;
        Place(new UiRect(profile.X + 8 * scale, profile.Y + 8 * scale,
            profile.Width - 16 * scale, profile.Height - 104 * scale));
        DrawPanel(ui, "party-profile-scroll", profile.Width - 16 * scale, profile.Height - 104 * scale, clip =>
        {
            ui.TextWrapped($"KilnParty v{Context.Info.Version}");
            Divider();
            if (_section != SettingsSection.Profile)
            {
                ui.TextWrapped("Your Profile");
                DrawProfile(ui, clip, scale);
                Divider();
            }
            DrawSelectedAvatar(ui, clip, scale);
        });

        Place(new UiRect(profile.X + 8 * scale, profile.Y + profile.Height - 94 * scale,
            profile.Width - 16 * scale, 88 * scale));
        DrawPanel(ui, "party-preview", profile.Width - 16 * scale, 88 * scale,
            clip => DrawLivePreview(ui, clip, scale));

        DrawActionHints(ui, screen, origin, layout);
        void Place(UiRect rect) => ui.SetCursor(origin.X + rect.X, origin.Y + rect.Y);
        void Frame(UiRect rect, string asset, Color? tint) =>
            DrawChrome(ui, asset, origin.ScreenX + rect.X, origin.ScreenY + rect.Y,
                rect.Width, rect.Height, scale, tint);
        void DrawTitle()
        {
            ui.DrawText(UiLayer.Window, origin.ScreenX + layout.Navigation.X, origin.ScreenY + layout.TitleY,
                $"KilnParty v{Context.Info.Version}", ui.Palette.Text, Math.Min(38 * scale, layout.DividerY - layout.TitleY));
            DrawChrome(ui, "divider", origin.ScreenX + layout.Navigation.X, origin.ScreenY + layout.DividerY,
                layout.Profile.X + layout.Profile.Width - layout.Navigation.X, 16 * scale, scale);
        }
        void Divider()
        {
            var cursor = ui.Cursor;
            DrawChrome(ui, "divider_ornate", cursor.ScreenX, cursor.ScreenY, cursor.AvailWidth, 12 * scale, scale);
            ui.Space(1, 12 * scale);
        }
    }
#pragma warning disable KILNX033 // The pinned game-look widgets draw the native keycaps and actions.
    private static readonly UiHint[] SettingsHints =
        [new(UiHintAction.Confirm, "Save/Close", "F9"), new(UiHintAction.Back, "Close", "Esc")];

    private void DrawActionHints(UiDraw ui, UiScreen screen, UiCursor origin, PartySettingsLayout layout)
    {
        float right = layout.Profile.X + layout.Profile.Width;
        float width = right - layout.Navigation.X;
        float height = 36 * layout.Scale;
        ui.SetCursor(origin.X + layout.Navigation.X, origin.Y + layout.FooterY);
        ui.PlaceNextWidget(origin.ScreenX + layout.Navigation.X, origin.ScreenY + layout.FooterY,
            origin.ScreenX + layout.Navigation.X + width, origin.ScreenY + layout.FooterY + height);
        int action = ui.HintBar(SettingsHints);
        if (action == 0)
            SavePersonalProfile(_personalProfile.Icon, _displayNameInput, _personalProfile.Portrait);
        if (action is 0 or 1)
            screen.Close();
    }
#pragma warning restore KILNX033

    private static void DrawPanel(UiDraw ui, string id, float width, float height, Action<PartyContentClip> draw)
    {
        bool visible = ui.BeginChild(id, width, height, UiChildFlags.Padding);
        try
        {
            if (visible)
                draw(PartyContentClip.FromChild(ui.Cursor));
        }
        finally
        {
            ui.EndChild();
        }
    }

    private void DrawLivePreview(UiDraw ui, PartyContentClip clip, float scale)
    {

        if (_healthBars is null)
            return;
        var state = Volatile.Read(ref _management);
        var player = Players.Available ? Players.Find(Client.LocalPlayer) : null;
        var vitals = player?.Snapshot();
        string name = _displayNameInput.Trim();
        if (name.Length == 0)
            name = state?.SteamName ?? player?.Name ?? state?.YourLabel ?? "You";

        var row = new PartyRow(0, name, vitals?.Level ?? state?.Level ?? 12, vitals?.Health ?? state?.Health ?? 212,
            vitals?.HealthMax ?? state?.HealthMax ?? 250, state?.CanLead ?? (player is null), true,
            _personalProfile.Icon, _personalProfile.Portrait);
        var cursor = ui.Cursor;
        float width = Math.Min(cursor.AvailWidth, 300 * scale);
        scale = Math.Min(scale, width / 236);
        float height = 44 * scale;
        if (width <= 0)
            return;
        float x = cursor.ScreenX + cursor.AvailWidth - width;
        float y = Math.Max(cursor.ScreenY, clip.Bottom - height - 2 * scale);
        if (!clip.Contains(x, y, x + width, y + height))
            return;
        PartyHud.DrawRow(row, x, y, width, scale, _portraits, _healthBars.Colors,
            (x0, y0, x1, y1, color, radius) => ui.DrawRect(UiLayer.Window, x0, y0, x1, y1, color, rounding: radius),
            (image, x0, y0, x1, y1, tint) =>
            {
#pragma warning disable KILNX033 // Use Kiln's clipped window-layer image primitive.
                ui.NineSliceImage(image, x0, y0, x1, y1, new UiNineSliceOptions { Stretch = true }, tint, UiLayer.Window);
#pragma warning restore KILNX033
            },
            ui.MeasureText, (x, y, value, color, font) => ui.DrawText(UiLayer.Window, x, y, value, color, font));
    }

    private void DrawProfile(UiDraw ui, PartyContentClip clip, float scale)
    {
        ui.TextWrapped("Display name");
        ui.NextItemWidth(-1);
        ui.InputText("##display-name", ref _displayNameInput, 120);
        float gap = 10 * scale;
        float available = ui.Cursor.AvailWidth;
        bool sideBySide = ui.MeasureText("Save display name").Width + ui.MeasureText("Use Steam name").Width
            + 6 * gap <= available;
        float buttonWidth = sideBySide ? (available - gap) / 2 : available;
        if (ArtButton(ui, clip, "Save display name", "save-display-name", "button_small", buttonWidth, 42 * scale, scale))
            SavePersonalProfile(_personalProfile.Icon, _displayNameInput, _personalProfile.Portrait);
        if (sideBySide)
            ui.SameLine(spacing: gap);
        if (ArtButton(ui, clip, "Use Steam name", "use-steam-name", "button_small", buttonWidth, 42 * scale, scale))
        {
            SavePersonalProfile(_personalProfile.Icon, "", _personalProfile.Portrait);
            _displayNameInput = _personalProfile.Name;
        }
    }
    private void DrawPartyControls(UiDraw ui, PartyContentClip clip)
    {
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
            if (!IsCurrent(pending, state))
            {
                _confirmation = null;
                return;
            }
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
                _confirmation = new PartyRequest("disband", PartyId: state.PartyId);
        }
        else if (SettingsButton(ui, "Leave Party"))
        {
            Send(new PartyRequest("leave"));
        }

        DrawSharingSettings(ui, state);
        DrawSection(ui, "Current Party");
        if (state.Name is not null)
            ui.TextWrapped(state.Name);
        foreach (var member in state.Members)
        {
            DrawPerson(ui, clip, member);
            if (state.CanLead && !member.IsYou)
            {
                bool actionsFit = ButtonsFit(ui, "Remove", "Transfer leadership");
                if (SettingsButton(ui, $"Remove##{member.Token}"))
                    _confirmation = new PartyRequest("remove", member.Token, PartyId: state.PartyId);
                if (actionsFit)
                    ui.SameLine(spacing: MathF.Ceiling(8 * ui.Scale));
                if (SettingsButton(ui, $"Transfer leadership##{member.Token}"))
                    Send(new PartyRequest("transfer", member.Token));
            }
        }

        DrawSection(ui, "Available Players");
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
            DrawPerson(ui, clip, person);
            if (SettingsButton(ui, $"Invite##{person.Token}"))
                Send(new PartyRequest("invite", person.Token));
        }

        DrawSection(ui, "Outgoing Invitations");
        foreach (var invitation in state.Invitations.Where(invitation => !invitation.Incoming))
        {
            var person = invitation.Other;
            DrawPerson(ui, clip, person, "Pending for ");
            if (SettingsButton(ui, $"Cancel invitation##{person.Token}"))
                Send(new PartyRequest("cancel", person.Token));
        }
    }

    private void DrawSharingSettings(UiDraw ui, PartyManagement state)
    {
        if (state.Sharing is not { } saved)
        {
            _sharingDraft = null;
            return;
        }

        if (_sharingParty != state.PartyId || _sharingRevision != state.SharingRevision || _sharingDraft is null
            || !state.CanLead)
        {
            _sharingParty = state.PartyId;
            _sharingRevision = state.SharingRevision;
            _sharingDraft = saved with { };
        }

        var draft = _sharingDraft;
        DrawSection(ui, "Sharing Settings");
        ui.TextWrapped(state.CanLead ? "Select Apply Sharing Settings below to update this party immediately."
            : "The party leader manages these settings.");

        draft.ShareExperience = Toggle("Share XP", draft.ShareExperience);
        draft.ShareQuests = Toggle("Share quest progress", draft.ShareQuests);
        draft.ShareLore = Toggle("Share books and lore", draft.ShareLore);
        draft.ShareDiscoveries = Toggle("Share discoveries", draft.ShareDiscoveries);

        DrawSection(ui, "XP Settings");
        float multiplier = draft.Multiplier;
        if (state.CanLead)
        {
            ui.TextWrapped($"XP Multiplier: {multiplier:F2}");
            ui.NextItemWidth(-1);
            if (ui.Slider("##sharing-multiplier", ref multiplier, 0, 10))
                draft.Multiplier = MathF.Round(multiplier, 2);
        }
        else
            ui.TextWrapped($"XP Multiplier: {multiplier:F2}");

        draft.DoubleQuestXp = Toggle("Double quest XP", draft.DoubleQuestXp);
        draft.ShareQuestXp = Toggle("Share quest XP", draft.ShareQuestXp);
        draft.ShareCombatXp = Toggle("Share combat XP", draft.ShareCombatXp);
        draft.AnnounceInChat = Toggle("Announce in chat", draft.AnnounceInChat);
        draft.Log = Toggle("Enable logging", draft.Log);
        draft.LogEveryShare = Toggle("Log every share", draft.LogEveryShare);
        draft.TestSelfShare = Toggle("Test self-share (solo only)", draft.TestSelfShare);
        draft.LogAllXp = Toggle("Log all XP", draft.LogAllXp);
        if (state.CanLead && draft != saved)
        {
            if (SettingsButton(ui, "Apply Sharing Settings"))
            {
                _result = null;
                Send(new PartyRequest("sharing", PartyId: state.PartyId, SharingRevision: state.SharingRevision, Sharing: draft with { }));
            }
            if (SettingsButton(ui, "Discard Changes"))
                _sharingDraft = null;
        }
        bool Toggle(string label, bool value)
        {
            if (state.CanLead)
                ui.Checkbox(label, ref value);
            else
                ui.TextWrapped($"{label}: {(value ? "On" : "Off")}");
            return value;
        }
    }

    private void DrawIncomingInvitations(UiDraw ui, PartyContentClip clip)
    {
        var invitations = Volatile.Read(ref _management)?.Invitations;
        if (invitations is null || !invitations.Any(invitation => invitation.Incoming))
            return;

        DrawSection(ui, "Party Invitation");
        foreach (var invitation in invitations.Where(invitation => invitation.Incoming))
        {
            var inviter = invitation.Other;
            DrawPerson(ui, clip, inviter, "Invited by ");
            ui.TextWrapped("Accept this party invitation?");
            bool actionsFit = ButtonsFit(ui, "Accept", "Cancel");
            if (SettingsButton(ui, $"Accept##invite-{inviter.Token}"))
                Send(new PartyRequest("accept", inviter.Token));
            if (actionsFit)
                ui.SameLine(spacing: MathF.Ceiling(8 * ui.Scale));
            if (SettingsButton(ui, $"Cancel##invite-{inviter.Token}"))
                Send(new PartyRequest("decline", inviter.Token));
        }
        ui.Separator();
    }

    internal static void DrawSection(UiDraw ui, string title)
    {
        ui.Separator();
        ui.TextWrapped(title);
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

    private void DrawAvatarBrowser(UiDraw ui, PartyContentClip clip, float scale)
    {
        var custom = _portraits.Custom;
        if (_openSelectedAvatarFolder)
        {
            string? selected = _personalProfile.Portrait;
            bool localSelected = _survivorFolder.OpenSelection(selected);
            bool customSelected = custom?.Folder.OpenSelection(selected) == true;
            if (!localSelected && !customSelected)
                _survivorFolder.Children["Default Icons"].Open = true;
            _openSelectedAvatarFolder = false;
        }

        ui.TextWrapped("Choose an avatar for your party profile and HUD.");
        float left = ui.Cursor.X;
        float width = Math.Max(0, Math.Min(ui.Cursor.AvailWidth, clip.Right - clip.Left));
        float gap = 10 * scale;
        IEnumerable<SurvivorPortraits.AvatarFolder> folders = _survivorFolder.Children.Values;
        if (custom is not null)
            folders = folders.Append(custom.Folder);
        foreach (var folder in folders.OrderBy(folder => folder.Name, StringComparer.OrdinalIgnoreCase))
            DrawFolder(folder, folder.Name, 0);
        void DrawFolder(SurvivorPortraits.AvatarFolder folder, string key, int depth)
        {
            float indent = Math.Min(depth * 18 * scale, width / 8);
            ui.SetCursor(left + indent, ui.Cursor.Y);
            folder.Open = DrawFolderHeader(ui, clip, $"{folder.Name} ({folder.Count})",
                key, folder.Open, width - indent, scale);
            if (!folder.Open)
                return;

            if (key == "Custom Avatars" && custom is not null)
            {
                ui.TextWrapped("Custom avatars stay on this computer. Party members who have the same image can see it.");
                if (SettingsButton(ui, "Open Custom Avatar Folder"))
                    _customFolderError = custom.OpenDirectory();
                if (SettingsButton(ui, "Refresh Custom Avatars"))
                {
                    _customFolderError = null;
                    _ = custom.Refresh();
                }
                if ((_customFolderError ?? custom.Status) is { } status)
                    ui.TextWrapped(status);
            }
            DrawAvatarGrid(ui, clip, folder.Entries, left + indent, width - indent, gap, scale);
            foreach (var child in folder.Children.Values)
                DrawFolder(child, key + "/" + child.Name, depth + 1);
        }
    }

    private bool DrawFolderHeader(UiDraw ui, PartyContentClip clip, string title, string key, bool open,
        float width, float scale)
    {
        string id = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(key));
        return ArtButton(ui, clip, title, $"folder-{id}", open ? "folder_expanded" : "folder_collapsed",
            width, 43 * scale, scale, Math.Min(104 * scale, width * .26f)) ? !open : open;
    }

    private void DrawAvatarGrid(UiDraw ui, PartyContentClip clip, IEnumerable<SurvivorPortraits.Entry> choices,
        float left, float contentWidth, float gap, float scale)
    {
        var (columns, size) = PartySettingsLayout.AvatarGrid(contentWidth, gap, scale);
        if (size <= 0)
            return;

        using var spacing = ui.PushVar(UiStyleVar.ItemSpacing, gap, gap);
        int index = 0;
        foreach (var entry in choices)
        {
            if (index++ % columns == 0)
                ui.SetCursor(left, ui.Cursor.Y);
            else
                ui.SameLine(spacing: gap);

            bool selected = _personalProfile.Portrait == entry.Id;
            if (ArtButton(ui, clip, "", $"avatar-{entry.Id}", selected ? "slot_selected" : "slot_normal", size, size, scale)
                && !selected)
                SavePersonalProfile(PartyIcon.None, _personalProfile.Name, entry.Id);

            var bounds = ui.LastItem;
            ui.Tooltip(_personalProfile.Portrait == entry.Id ? $"{entry.Name} (selected)" : entry.Name);
            if (!bounds.Visible || !clip.Contains(bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY))
                continue;

            DrawAvatarArt(ui, PartyIcon.None, entry.Id, bounds.MinX, bounds.MinY, size);
        }
    }

    private void DrawSelectedAvatar(UiDraw ui, PartyContentClip clip, float scale)
    {
        ui.TextWrapped("Selected Avatar");
        string? id = _personalProfile.Portrait;
        var entry = _portraits.Find(id);
        var icon = _personalProfile.Icon;
        string title = entry?.Name ?? (id is null && icon != PartyIcon.None ? icon.ToString() : "Default silhouette");
        var cursor = ui.Cursor;
        float size = Math.Min(110 * scale, cursor.AvailWidth * .4f);
        if (size <= 0)
            return;

        ui.Space(size, size);
        if (clip.Contains(cursor.ScreenX, cursor.ScreenY, cursor.ScreenX + size, cursor.ScreenY + size))
        {
            DrawChrome(ui, "slot_normal", cursor.ScreenX, cursor.ScreenY, size, size, scale);
            DrawAvatarArt(ui, icon, id, cursor.ScreenX, cursor.ScreenY, size);
        }
        // Keep the text in its own bounded column alongside the selected portrait.
        ui.SameLine(spacing: 14 * scale);
        float details = ui.Cursor.AvailWidth;
        if (details >= 55 * scale)
        {
            DrawPanel(ui, "avatar-details", details, size, _ =>
            {
                ui.TextWrapped(title);
                ui.Tooltip(title);
                if (entry is not null)
                    ui.TextWrapped(_portraits.IsDefault(id) ? "Default Icons"
                        : CustomAvatars.IsId(id) ? "Custom Avatars" : entry.Folder ?? "Survivors");
            });
        }

        if ((id is not null || icon != PartyIcon.None) && SettingsButton(ui, "Use default silhouette"))
            SavePersonalProfile(PartyIcon.None, _personalProfile.Name, null);
    }

    private bool ArtButton(UiDraw ui, PartyContentClip clip, string title, string id, string asset,
        float width, float height, float scale, float captionInset = 0)
    {
        if (width <= 0 || height <= 0)
            return false;

        using var normal = ui.PushColor(UiColorSlot.Button, new(0, 0, 0, 0));
        using var hover = ui.PushColor(UiColorSlot.ButtonHovered, new(0, 0, 0, 0));
        using var active = ui.PushColor(UiColorSlot.ButtonActive, new(0, 0, 0, 0));
        bool clicked = ui.Button($"##{id}", width, height);
        var bounds = ui.LastItem;
        if (!bounds.Visible)
            return false;

        bool contained = clip.Contains(bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY);
        if (!contained)
            return false;

        var tint = ui.ItemHovered ? new Color(255, 239, 215) : (Color?)null;
        DrawChrome(ui, asset, bounds.MinX, bounds.MinY, width, height, scale, tint);
        if (title.Length > 0)
        {
            float inset = Math.Max(8, captionInset);
            string caption = PartyText.Fit(title, width - inset - 8, value => ui.MeasureText(value).Width);
            var measured = ui.MeasureText(caption);
            ui.DrawText(UiLayer.Window, bounds.MinX + (captionInset > 0 ? inset : (width - measured.Width) / 2), bounds.MinY + (height - measured.Height) / 2,
                caption, ui.Palette.Text);
            ui.Tooltip(title);
        }
        return clicked;
    }

#pragma warning disable KILNX033 // The pinned UI exposes clipped mod textures and source-pixel nine-slice borders.
    private void DrawChrome(UiDraw ui, string name, float x, float y, float width, float height, float scale,
        Color? tint = null)
    {
        if (width <= 0 || height <= 0 || _portraits.Chrome(name) is not { } image)
            return;

        // Straight rules may fill the available width. The ornament is a separate, uniformly scaled image.
        if (name is "divider" or "divider_ornate")
        {
            float factor = Math.Min(width / image.Width, height / image.Height);
            float artWidth = image.Width * factor;
            float artHeight = image.Height * factor;
            float left = x + (width - artWidth) / 2;
            float top = y + (height - artHeight) / 2;
            var color = new Color(129, 104, 75, 153);
            float rule = y + height / 2;
            ui.DrawRect(UiLayer.Window, x, rule, left, rule + Math.Max(1, scale), color);
            ui.DrawRect(UiLayer.Window, left + artWidth, rule, x + width, rule + Math.Max(1, scale), color);
            ui.NineSliceImage(image, left, top, left + artWidth, top + artHeight,
                new UiNineSliceOptions { Stretch = true }, tint, UiLayer.Window);
            return;
        }

        // Keep corners, glyphs and slot flourishes at one uniform scale from their source pixels.
        var options = name switch
        {
            "panel_large" => Slice((0, 0, .975f, .975f), (.06f, .07f, .06f, .07f), .53f * scale),
            "folder_expanded" or "folder_collapsed" =>
                Slice((0, 0, .973f, name == "folder_expanded" ? .78f : .74f), (.25f, .13f, .03f, .13f),
                    Math.Min(height / 83, width / 430)),
            "button_normal" or "button_selected" or "button_small" =>
                Slice((0, 0, .92f, name == "button_selected" ? .72f : name == "button_small" ? .67f : .86f),
                    (.05f, .14f, .05f, .14f), height / 112),
            "slot_normal" => Slice((0, 0, .94f, .86f), (.12f, .12f, .12f, .12f), width / 240),
            "slot_selected" => Slice((.04f, 0, .88f, .89f), (.20f, .20f, .20f, .20f), width / 260),
            _ => new UiNineSliceOptions { Stretch = true }
        };

        UiNineSliceOptions Slice((float Left, float Top, float Right, float Bottom) source,
            (float Left, float Top, float Right, float Bottom) border, float factor)
        {
            float sx = image.Width * (source.Right - source.Left) * factor;
            float sy = image.Height * (source.Bottom - source.Top) * factor;
            return new UiNineSliceOptions
            {
                Source = source,
                Border = border,
                Edge = (sx * border.Left, sy * border.Top, sx * border.Right, sy * border.Bottom)
            };
        }
        ui.NineSliceImage(image, x, y, x + width, y + height, options, tint, UiLayer.Window);
        if (name == "slot_normal")
        {
            const float stripTop = .76f;
            const float stripBottom = .86f;
            float factor = width / 240;
            float cornerWidth = image.Width * .94f * .12f * factor;
            float stripHeight = image.Height * (stripBottom - stripTop) * factor;
            ui.NineSliceImage(image, x, y, x + width, y + stripHeight,
                new UiNineSliceOptions
                {
                    Source = (0, stripTop, .94f, stripBottom),
                    Border = (.12f, 0, .12f, 0),
                    Edge = (cornerWidth, 0, cornerWidth, 0),
                    FlipY = true
                }, tint, UiLayer.Window);
        }
    }
#pragma warning restore KILNX033
    private void DrawAvatarArt(UiDraw ui, PartyIcon icon, string? portrait, float x, float y, float size)
    {
        icon = PartyIcons.Fallback(icon, portrait);
        if ((portrait is null ? PartyIcons.Image(icon) : _portraits.Image(portrait)) is { } image)
        {
#pragma warning disable KILNX033 // Draw the asset in the grid's clipped window layer.
            var bounds = SurvivorPortraits.FitAvatar(image.Width, image.Height, size);
            float left = x + bounds.X;
            float top = y + bounds.Y;
            if (ui.NineSliceImage(image, left, top, left + bounds.Width, top + bounds.Height,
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

    private void DrawPerson(UiDraw ui, PartyContentClip clip, PartyPerson person, string prefix = "")
    {
        float size = Math.Min(ui.Cursor.LineHeight, ui.Cursor.AvailWidth / 4);
        if (size > 0)
        {
            var cursor = ui.Cursor;
            ui.Space(size, size);
            if (clip.Contains(cursor.ScreenX, cursor.ScreenY, cursor.ScreenX + size, cursor.ScreenY + size))
                DrawAvatarArt(ui, person.Icon, person.Portrait, cursor.ScreenX, cursor.ScreenY, size);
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
            if (Ui.Available) Hud.Toast("Use a display name of up to 30 characters with no control characters.", ToastKind.Warning);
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
            if (Ui.Available) Hud.Toast("Couldn't save your profile.", ToastKind.Error);
        }
    }

    private static string PersonLabel(PartyPerson person)
    {
        string level = person.Level is int value ? $" · Lv {value}" : "";
        string leader = person.Leader ? " · Leader" : "";
        string status = person.Online ? " · Online" : " · Offline";
        return $"{person.Name}{level}{leader}{status}";
    }

    private void TogglePartyHud()
    {
        if (Client.State is ClientState.Hosting or ClientState.Remote)
            _placement?.ToggleHud();
    }

    private void ToggleManagement()
    {
        if (_screen?.IsOpen == true)
        {
            SavePersonalProfile(_personalProfile.Icon, _displayNameInput, _personalProfile.Portrait);
            _screen.Close();
        }
        else
        {
            // Fetch the authoritative invitation list before accepting a response.
            Volatile.Write(ref _management, null);
            ShowManagement();
        }
    }

    private void ShowManagement()
    {
        if (_screen is null || _screen.IsOpen || !PartyUiVisibility.AllowsUi(Ui.Screens.Current, Client.State))
            return;
        _section = SettingsSection.Party;
        _sharingDraft = null;
        _result = null;
        _nextRefresh = 0;
        _openSelectedAvatarFolder = true;
        _displayNameInput = _personalProfile.Name;
        _screen.Open();
    }

    private void OnScreenChanged(GameScreen previous, GameScreen current)
    {
        if (!PartyUiVisibility.AllowsUi(current, Client.State))
            _inviteToasts.Suspend();
        if (!PartyUiVisibility.AllowsUi(current, Client.State))
            SuspendPartyUi();
    }

    private void SuspendPartyUi()
    {
        if (_screen?.IsOpen == true)
            _screen.Close();
        _placement?.Finish();
    }

    [Subscribe]
    private void DrawParty(RenderFrameEvent frame)
    {
        if (!PartyUiVisibility.AllowsUi(frame.Screen, Client.State))
        {
            SuspendPartyUi();
            return;
        }

        if (_portraits.Custom is { } custom && custom.ApplyRefresh()
            && custom.Contains(_personalProfile.Portrait ?? ""))
        {
            custom.Folder.OpenSelection(_personalProfile.Portrait);
        }

        bool inWorld = Network.ServerHasKiln && Volatile.Read(ref _viewSession) == Client.ClientWorldSession;
        if (_healthBars is not null && _screen?.IsOpen != true)
            _placement?.Draw(frame, inWorld ? Volatile.Read(ref _view) : null, _healthBars.Colors);
    }
}
