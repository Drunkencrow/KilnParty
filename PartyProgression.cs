using Kiln;

namespace KilnParty;

public sealed record PartyProgressionSettings
{
    public bool ShareQuests { get; set; } = true;
    public bool ShareLore { get; set; } = true;
    public bool ShareDiscoveries { get; set; } = true;
    public bool ShareExperience { get; set; } = true;
    public float Multiplier { get; set; } = 1;
    public bool DoubleQuestXp { get; set; }
    public bool ShareQuestXp { get; set; } = true;
    public bool ShareCombatXp { get; set; } = true;
    public bool AnnounceInChat { get; set; } = true;
    public bool Log { get; set; } = true;
    public bool LogEveryShare { get; set; }
    public bool TestSelfShare { get; set; }
    public bool LogAllXp { get; set; }

    internal bool IsValid => float.IsFinite(Multiplier) && Multiplier is >= 0 and <= 10;
}

internal sealed class PartyProgression(PartyRoster roster, Action<string> log)
{
    private sealed record Audience(Guid Party, ulong Sender, ulong Recipient, EntityId Entity);
    private sealed record KnowledgeBatch(Audience Audience, KnowledgeValue Value, bool Quest, bool Lore, bool Discovery);
    private sealed record ActiveGrant(Audience Audience, KnowledgeCatchUp Grant, bool Quest, bool Lore, bool Discovery);
    private sealed record XpKey(Guid Party, ulong Step, ExperienceSource Source, uint Amount, uint Quest);
    private sealed class XpBatch
    {
        internal long ReadyAt { get; set; }
        internal Dictionary<ulong, int> Counts { get; } = new();
        internal Dictionary<ulong, EntityId> Recipients { get; } = new();
    }
    private readonly List<KnowledgeBatch> _pending = [];
    private readonly List<ActiveGrant> _active = [];
    private readonly Dictionary<XpKey, XpBatch> _experience = [];
    private sealed record Payment(Guid Party, ulong Account, EntityId Entity, ExperienceSource Source,
        uint Amount, int Attempt, Task<ProgressionResult> Result);
    private readonly List<Payment> _payments = [];
    private readonly Dictionary<uint, KnowledgeObjectInfo> _objects = [];
    private readonly Dictionary<uint, List<JournalQuest>> _quests = [];
    private bool _catalogReady;
    private ulong _lastStep;

    internal void ObserveKnowledge(KnowledgeChangedEvent change)
    {
        if (!Capabilities.Is("quests.changes") || change.IsWorld || change.ByKiln || change.NewValue == 0 || change.NewValue == change.OldValue
            || change.Player is not { State: PlayerState.InGame } source || roster.Find(source.AccountId) is not { } party
            || party.Members.Count < 2 || !Knowledge.Available
            || Knowledge.ShareStatus is not { Objects: true, CatchUps: true })
            return;

        if (!_catalogReady)
            ReadCatalog();
        if (!_objects.TryGetValue(change.Id, out var info) || info.Is(KnowledgeCategory.QuestReward))
            return;
        if (change.Type is not (KnowledgeType.Bool or KnowledgeType.Counter or KnowledgeType.Flags))
            return;
        if (change.Type != KnowledgeType.Flags && change.NewValue < change.OldValue)
            return;
        if (change.Type == KnowledgeType.Flags && (change.NewValue & ~change.OldValue) == 0)
            return;

        var settings = party.Sharing;
        bool quest = settings.ShareQuests && _quests.ContainsKey(change.Id);
        bool lore = settings.ShareLore && info.Is(KnowledgeCategory.Lore);
        bool discovery = settings.ShareDiscoveries && info.Is(KnowledgeCategory.Discovery | KnowledgeCategory.Obelisk | KnowledgeCategory.ShroudRoot | KnowledgeCategory.ElixirWell | KnowledgeCategory.Spire | KnowledgeCategory.FlameShrine);
        if (!quest && !lore && !discovery)
            return;

        foreach (var recipient in OnlineMembers(party))
        {
            if (recipient.AccountId == source.AccountId)
                continue;
            bool eligibleQuest = quest && HasActiveQuest(recipient, change.Id);
            if (!eligibleQuest && !lore && !discovery)
                continue;

            uint value = change.Type == KnowledgeType.Flags ? change.NewValue & ~change.OldValue : change.NewValue;
            var audience = new Audience(party.Id, source.AccountId, recipient.AccountId, recipient.Entity);
            _pending.Add(new(audience, new KnowledgeValue(change.Id, value), eligibleQuest, lore, discovery));
        }
    }

    internal void ObserveExperience(PlayerExperienceGainedEvent gain)
    {
        if (gain.Player is not { State: PlayerState.InGame } source || roster.Find(source.AccountId) is not { } party)
            return;

        var settings = party.Sharing;
        if (settings.Log && settings.LogAllXp)
            log($"Party XP observed: {source.AccountId} received {gain.Amount} {gain.Source}.");
        if (gain.Withheld || gain.Amount == 0 || !CanShareSource(settings, gain.Source)
            || (party.Members.Count < 2 && !SelfTest(settings, gain.Source, party.Members.Count)))
            return;
        if (settings.Log && settings.LogEveryShare)
            log($"Party XP gain: {source.AccountId}, {gain.Amount} {gain.Source}.");
        var key = new XpKey(party.Id, gain.Step, gain.Source, gain.Amount, gain.QuestEntryId);
        if (gain.Source == ExperienceSource.Quest && gain.QuestEntryId != 0 && !settings.DoubleQuestXp)
        {
            long now = Environment.TickCount64;
            var existing = _experience.FirstOrDefault(pair => pair.Key.Party == party.Id && pair.Key.Source == gain.Source
                && pair.Key.Quest == gain.QuestEntryId && pair.Key.Amount == gain.Amount && pair.Value.ReadyAt > now);
            if (existing.Key is not null)
                key = existing.Key;
        }
        if (!_experience.TryGetValue(key, out var batch))
        {
            batch = new XpBatch
            {
                ReadyAt = Environment.TickCount64 + (gain.Source == ExperienceSource.Quest ? 5000 : 0)
            };
            _experience.Add(key, batch);
            // A delayed quest batch must not grow to include late joiners.
            foreach (var member in OnlineMembers(party))
                batch.Recipients.TryAdd(member.AccountId, member.Entity);
        }
        batch.Counts[source.AccountId] = batch.Counts.GetValueOrDefault(source.AccountId) + 1;
    }

    internal static bool SelfTest(PartyProgressionSettings settings, ExperienceSource source, int members) =>
        settings.TestSelfShare && members == 1 && source != ExperienceSource.Combat && SharesSource(settings, source);

    internal static bool SharesSource(PartyProgressionSettings settings, ExperienceSource source) =>
        settings.ShareExperience && source switch
        {
            ExperienceSource.Combat => settings.ShareCombatXp,
            ExperienceSource.Quest => settings.ShareQuestXp,
            ExperienceSource.Mining or ExperienceSource.ItemSetCompleted => true,
            ExperienceSource.Lore or ExperienceSource.Exploration => true,
            _ => false
        };
    private static bool CanShareSource(PartyProgressionSettings settings, ExperienceSource source)
    {
        if (!SharesSource(settings, source))
            return false;
        bool mirrorPaysXp = source == ExperienceSource.Lore && settings.ShareLore
            || source == ExperienceSource.Exploration && settings.ShareDiscoveries;
        return !mirrorPaysXp || Knowledge.ShareStatus is { GrantWithoutExperience: true };
    }

    internal static bool HasWork(int payments, int grants, int knowledge, int experience) =>
        payments != 0 || grants != 0 || knowledge != 0 || experience != 0;

    internal void Tick(ulong step)
    {
        if (step < _lastStep)
            Reset();
        _lastStep = step;
        if (!HasWork(_payments.Count, _active.Count, _pending.Count, _experience.Count))
            return;
        if (Players.Available)
            ProcessPending(step);
    }

    private void ProcessPending(ulong step)
    {
        var online = Players.All.Where(player => player.State == PlayerState.InGame && player.AccountId != 0)
            .ToDictionary(player => player.AccountId);
        FinishPayments(online);
        foreach (var entry in _active.ToArray())
        {
            if (!StillTogether(entry.Audience, online) || !Enabled(entry.Quest, entry.Lore, entry.Discovery, roster.Find(entry.Audience.Recipient)!.Sharing))
            {
                if (!entry.Grant.Progress.IsFinal)
                    entry.Grant.Cancel();
                _active.Remove(entry);
            }
            else if (entry.Grant.Progress.IsFinal)
            {
                var result = entry.Grant.Progress;
                if (roster.Find(entry.Audience.Recipient)!.Sharing.Log && (result.State == KnowledgeCatchUpState.Failed || result.Failed > 0))
                    log($"Party knowledge sharing failed: {result.Reason}");
                _active.Remove(entry);
            }
        }

        foreach (var group in _pending.GroupBy(entry => (entry.Audience, entry.Quest, entry.Lore, entry.Discovery)))
        {
            var key = group.Key;
            var settings = roster.Find(key.Audience.Recipient)?.Sharing;
            if (settings is null || !StillTogether(key.Audience, online) || !Enabled(key.Quest, key.Lore, key.Discovery, settings)
                || Knowledge.ShareStatus is not { CatchUps: true })
                continue;
            var values = group.Where(entry => entry.Lore && settings.ShareLore || entry.Discovery && settings.ShareDiscoveries
                    || entry.Quest && settings.ShareQuests && HasActiveQuest(online[key.Audience.Recipient], entry.Value.Id))
                .GroupBy(entry => entry.Value.Id)
                .Select(entries => new KnowledgeValue(entries.Key, _objects[entries.Key].Type == KnowledgeType.Flags
                    ? entries.Aggregate(0u, (mask, entry) => mask | entry.Value.Value)
                    : entries.Max(entry => entry.Value.Value)))
                .ToArray();
            if (values.Length == 0)
                continue;
            try
            {
                var grant = Knowledge.CatchUp(key.Audience.Entity, values, new KnowledgeCatchUpOptions
                {
                    StartNow = true,
                    // Mirror progress only. Shared XP has its own switches and multiplier.
                    SuppressExperience = Knowledge.ShareStatus is { GrantWithoutExperience: true }
                });
                _active.Add(new(key.Audience, grant, key.Quest, key.Lore, key.Discovery));
            }
            catch (NotSupportedException ex)
            {
                if (settings.Log) log($"Party knowledge sharing unavailable: {ex.Message}");
            }
        }
        _pending.Clear();

        foreach (var (key, batch) in _experience.Where(pair => pair.Key.Step < step).ToArray())
        {
            var party = batch.Recipients.Keys.Select(roster.Find).FirstOrDefault(candidate => candidate?.Id == key.Party);
            if (party is null || !CanShareSource(party.Sharing, key.Source))
            {
                _experience.Remove(key);
                continue;
            }
            var settings = party.Sharing;
            if (key.Source == ExperienceSource.Quest && !settings.DoubleQuestXp && Environment.TickCount64 < batch.ReadyAt)
                continue;

            if (!Progression.Available || Progression.Status is not { Program: true })
            {
                if (Environment.TickCount64 - batch.ReadyAt < 2000)
                    continue;
                _experience.Remove(key);
                if (settings.Log) log($"Party {key.Source} XP expired after waiting for Kiln progression ({key.Amount}, step {key.Step}).");
                continue;
            }
            _experience.Remove(key);
            var counts = batch.Counts.Where(pair => roster.Find(pair.Key)?.Id == key.Party).Select(pair => pair.Value);
            int total = key.Source == ExperienceSource.Quest && !settings.DoubleQuestXp
                ? counts.DefaultIfEmpty().Max() : SharedCount(key.Source, counts);
            foreach (var (account, entity) in batch.Recipients)
            {
                if (roster.Find(account)?.Id != key.Party || !online.TryGetValue(account, out var player)
                    || player.Entity != entity)
                    continue;
                int own = batch.Counts.GetValueOrDefault(account);
                int missing = total - own;
                if (key.Source == ExperienceSource.Quest && !settings.DoubleQuestXp
                    && HasQuestReward(player, key.Quest))
                    missing = 0;
                if (SelfTest(settings, key.Source, party.Members.Count))
                    missing += own;

                uint amount = SharedAmount(key.Amount, Math.Max(0, missing), settings.Multiplier);
                if (amount > 0)
                    PayExperience(key.Party, account, entity, amount, key.Source, settings, 1);
            }
        }
    }

    private static bool HasQuestReward(Player player, uint id)
    {
        if (id == 0 || !Capabilities.Is("quests.journal") || !Capabilities.Is("kiln.knowledge"))
            return false;
        var quest = Journal.Find(id);
        if (quest is null)
            return false;
        var state = Journal.State(player, quest);
        return state.Rewarded == true || state.Completed == true;
    }

    internal static uint SharedAmount(uint amount, int count, float multiplier) =>
        (uint)Math.Clamp(Math.Round((double)amount * count * multiplier), 0, uint.MaxValue);
    // Vanilla combat XP can already be awarded to several party members in one step.
    // The event exposes no kill identifier, so use the largest observed count for equal awards.
    internal static int SharedCount(ExperienceSource source, IEnumerable<int> counts) =>
        source is ExperienceSource.Combat or ExperienceSource.Lore or ExperienceSource.Exploration
            ? counts.DefaultIfEmpty().Max() : counts.Sum();

    // Kiln reports its own grants back as gains. None is reserved here for
    // display-only feedback and is never eligible for another share.
    internal static ExperienceSource GrantSource(ExperienceSource source) =>
        source == ExperienceSource.Combat ? ExperienceSource.None : source;

    internal static bool RetryPayment(bool ok, string status, int attempt) =>
        !ok && status == "busy" && attempt < 4;

    private void PayExperience(Guid party, ulong account, EntityId entity, uint amount, ExperienceSource source,
        PartyProgressionSettings settings, int attempt)
    {
        try
        {
            bool announce = source == ExperienceSource.Combat && Progression.Status is { ExperienceEvents: true };
            var result = Progression.AddExperience(entity, amount, GrantSource(source), sendEvent: announce);
            _payments.Add(new(party, account, entity, source, amount, attempt, result));
        }
        catch (NotSupportedException ex)
        {
            if (settings.Log) log($"Party experience sharing unavailable: {ex.Message}");
        }
    }

    private void FinishPayments(Dictionary<ulong, Player> online)
    {
        for (int i = _payments.Count - 1; i >= 0; i--)
        {
            var payment = _payments[i];
            if (!payment.Result.IsCompleted) continue;
            _payments.RemoveAt(i);
            if (roster.Find(payment.Account) is not { } party || party.Id != payment.Party) continue;
            var settings = party.Sharing;
            if (!payment.Result.IsCompletedSuccessfully)
            {
                var error = payment.Result.Exception?.GetBaseException().Message ?? "canceled";
                if (settings.Log) log($"Party XP request for {payment.Account} failed: {error}");
                continue;
            }
            var result = payment.Result.GetAwaiter().GetResult();
            if (RetryPayment(result.Ok, result.Status, payment.Attempt)
                && CanShareSource(settings, payment.Source) && settings.Multiplier > 0
                && online.TryGetValue(payment.Account, out var player) && player.Entity == payment.Entity)
            {
                PayExperience(payment.Party, payment.Account, payment.Entity, payment.Amount,
                    payment.Source, settings, payment.Attempt + 1);
                continue;
            }
            if (settings.Log && (!result.Ok || settings.LogEveryShare || settings.LogAllXp))
                log($"Party XP {payment.Account}: {payment.Amount} {payment.Source}, attempt {payment.Attempt}, {result.Status} {result.Reason}");
        }
    }

    private void ReadCatalog()
    {
        if (!Capabilities.Is("quests.objects") || !Capabilities.Is("quests.journal"))
            return;
        _objects.Clear();
        _quests.Clear();
        foreach (var item in Knowledge.Objects(KnowledgeObjectKind.Player))
            _objects[item.Id] = item;
        foreach (var quest in Journal.Quests())
            foreach (var step in quest.Steps)
                foreach (var query in new[] { step.Visible, step.Done })
                {
                    if (query.IsEmpty || query.Type == KnowledgeQueryType.Extern || !_objects.ContainsKey(query.Id))
                        continue;
                    if (!_quests.TryGetValue(query.Id, out var quests))
                        _quests.Add(query.Id, quests = []);
                    if (!quests.Contains(quest))
                        quests.Add(quest);
                }

        _catalogReady = _objects.Count > 0 && _quests.Count > 0
            && Knowledge.Categories.State is KnowledgeCategoryState.Ready or KnowledgeCategoryState.Partial;
    }

    private bool HasActiveQuest(Player player, uint knowledgeId) =>
        Capabilities.Is("kiln.knowledge") && _quests.TryGetValue(knowledgeId, out var quests) && quests.Any(quest =>
        {
            var state = Journal.State(player, quest);
            return state.Started && state.Completed != true && state.Rewarded != true;
        });

    private static bool Enabled(bool quest, bool lore, bool discovery, PartyProgressionSettings settings) =>
        quest && settings.ShareQuests || lore && settings.ShareLore || discovery && settings.ShareDiscoveries;

    private static IEnumerable<Player> OnlineMembers(PartyRoster.Party party) =>
        Capabilities.Is("kiln.players") ? Players.All.Where(player => player.State == PlayerState.InGame && party.Members.Contains(player.AccountId)) : [];

    private bool StillTogether(Audience audience, Dictionary<ulong, Player> online) =>
        roster.Find(audience.Sender)?.Id == audience.Party && roster.Find(audience.Recipient)?.Id == audience.Party
        && online.ContainsKey(audience.Sender) && online.TryGetValue(audience.Recipient, out var recipient)
        && recipient.Entity == audience.Entity;

    internal void SettingsChanged(Guid partyId)
    {
        foreach (var entry in _active.Where(entry => entry.Audience.Party == partyId).ToArray())
        {
            var settings = roster.Find(entry.Audience.Recipient)?.Sharing;
            if (settings is not null && Enabled(entry.Quest, entry.Lore, entry.Discovery, settings))
                continue;
            if (!entry.Grant.Progress.IsFinal)
                entry.Grant.Cancel();
            _active.Remove(entry);
        }

        foreach (var key in _experience.Keys.Where(key => key.Party == partyId).ToArray())
        {
            var party = _experience[key].Recipients.Keys.Select(roster.Find).FirstOrDefault(p => p?.Id == partyId);
            if (party is null || !CanShareSource(party.Sharing, key.Source))
                _experience.Remove(key);
        }
    }

    internal void MembershipChanged()
    {
        _payments.RemoveAll(p => roster.Find(p.Account)?.Id != p.Party);
        // Remove queued work immediately, even if a member rejoins before the next tick.
        _pending.RemoveAll(entry => roster.Find(entry.Audience.Sender)?.Id != entry.Audience.Party
            || roster.Find(entry.Audience.Recipient)?.Id != entry.Audience.Party);
        foreach (var (key, batch) in _experience.ToArray())
        {
            foreach (var account in batch.Recipients.Keys.Where(id => roster.Find(id)?.Id != key.Party).ToArray())
                batch.Recipients.Remove(account);
            foreach (var account in batch.Counts.Keys.Where(id => roster.Find(id)?.Id != key.Party).ToArray())
                batch.Counts.Remove(account);
            if (batch.Counts.Count == 0 || batch.Recipients.Count == 0)
                _experience.Remove(key);
        }
        foreach (var entry in _active.ToArray())
        {
            if (roster.Find(entry.Audience.Sender)?.Id == entry.Audience.Party
                && roster.Find(entry.Audience.Recipient)?.Id == entry.Audience.Party)
                continue;
            if (!entry.Grant.Progress.IsFinal)
                entry.Grant.Cancel();
            _active.Remove(entry);
        }
    }

    internal void Reset()
    {
        foreach (var entry in _active)
            if (!entry.Grant.Progress.IsFinal)
                entry.Grant.Cancel();
        _active.Clear();
        _pending.Clear();
        _experience.Clear();
        _payments.Clear();
        _objects.Clear();
        _quests.Clear();
        _catalogReady = false;
    }
}
