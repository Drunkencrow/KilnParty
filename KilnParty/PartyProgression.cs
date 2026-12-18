using Kiln;

namespace KilnParty;

public sealed class PartyProgressionSettings
{
    public bool ShareQuests { get; set; } = true;
    public bool ShareLore { get; set; } = true;
    public bool ShareDiscoveries { get; set; } = true;
    public bool ShareExperience { get; set; } = true;
}

internal sealed class PartyProgression(PartyRoster roster, ModConfig<PartyProgressionSettings> config, Action<string> log)
{
    private sealed record Audience(Guid Party, ulong Sender, ulong Recipient, EntityId Entity);
    private sealed record KnowledgeBatch(Audience Audience, KnowledgeValue Value, bool Quest, bool Lore, bool Discovery);
    private sealed record ActiveGrant(Audience Audience, KnowledgeCatchUp Grant, bool Quest, bool Lore, bool Discovery);
    private sealed record XpKey(Guid Party, ulong Step, ExperienceSource Source, uint Amount);
    private sealed class XpBatch
    {
        internal Dictionary<ulong, int> Counts { get; } = new();
        internal Dictionary<ulong, EntityId> Recipients { get; } = new();
    }
    private readonly List<KnowledgeBatch> _pending = [];
    private readonly List<ActiveGrant> _active = [];
    private readonly Dictionary<XpKey, XpBatch> _experience = [];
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

        var settings = config.Value;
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
        if (!config.Value.ShareExperience || gain.Withheld || gain.Amount == 0
            || gain.Source is not (ExperienceSource.Combat or ExperienceSource.Mining or ExperienceSource.ItemSetCompleted)
            || gain.Player is not { State: PlayerState.InGame } source || roster.Find(source.AccountId) is not { } party
            || party.Members.Count < 2)
            return;

        var key = new XpKey(party.Id, gain.Step, gain.Source, gain.Amount);
        if (!_experience.TryGetValue(key, out var batch))
            _experience.Add(key, batch = new XpBatch());
        batch.Counts[source.AccountId] = batch.Counts.GetValueOrDefault(source.AccountId) + 1;
        foreach (var member in OnlineMembers(party))
            batch.Recipients.TryAdd(member.AccountId, member.Entity);
    }

    internal void Tick(ulong step)
    {
        if (step < _lastStep)
            Reset();
        _lastStep = step;
        if (!Players.Available)
            return;

        var online = Players.All.Where(player => player.State == PlayerState.InGame && player.AccountId != 0)
            .ToDictionary(player => player.AccountId);
        var settings = config.Value;
        foreach (var entry in _active.ToArray())
        {
            if (!StillTogether(entry.Audience, online) || !Enabled(entry.Quest, entry.Lore, entry.Discovery, settings))
            {
                if (!entry.Grant.Progress.IsFinal)
                    entry.Grant.Cancel();
                _active.Remove(entry);
            }
            else if (entry.Grant.Progress.IsFinal)
            {
                var result = entry.Grant.Progress;
                if (result.State == KnowledgeCatchUpState.Failed || result.Failed > 0)
                    log($"Party knowledge sharing failed: {result.Reason}");
                _active.Remove(entry);
            }
        }

        foreach (var group in _pending.GroupBy(entry => (entry.Audience, entry.Quest, entry.Lore, entry.Discovery)))
        {
            var key = group.Key;
            if (!StillTogether(key.Audience, online) || !Enabled(key.Quest, key.Lore, key.Discovery, settings)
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
                var grant = Knowledge.CatchUp(key.Audience.Entity, values, new KnowledgeCatchUpOptions { StartNow = true });
                _active.Add(new(key.Audience, grant, key.Quest, key.Lore, key.Discovery));
            }
            catch (NotSupportedException ex)
            {
                log($"Party knowledge sharing unavailable: {ex.Message}");
            }
        }
        _pending.Clear();

        foreach (var (key, batch) in _experience.Where(pair => pair.Key.Step < step).ToArray())
        {
            _experience.Remove(key);
            if (!settings.ShareExperience || !Progression.Available || Progression.Status is not { Program: true })
                continue;
            int total = SharedCount(key.Source, batch.Counts.Where(pair => roster.Find(pair.Key)?.Id == key.Party)
                .Select(pair => pair.Value));
            foreach (var (account, entity) in batch.Recipients)
            {
                if (roster.Find(account)?.Id != key.Party || !online.TryGetValue(account, out var player)
                    || player.Entity != entity)
                    continue;
                int missing = total - batch.Counts.GetValueOrDefault(account);
                if (missing > 0)
                    _ = PayExperience(entity, (uint)Math.Min(uint.MaxValue, (ulong)key.Amount * (uint)missing), key.Source);
            }
        }
    }

    // Vanilla combat XP can already be awarded to several party members in one step.
    // The event exposes no kill identifier, so use the largest observed count for equal awards.
    internal static int SharedCount(ExperienceSource source, IEnumerable<int> counts) =>
        source == ExperienceSource.Combat ? counts.DefaultIfEmpty().Max() : counts.Sum();

    private async Task PayExperience(EntityId entity, uint amount, ExperienceSource source)
    {
        try
        {
            var result = await Progression.AddExperience(entity, amount, source, sendEvent: false);
            if (!result.Ok)
                log($"Party experience sharing refused: {result.Reason}");
        }
        catch (NotSupportedException ex)
        {
            log($"Party experience sharing unavailable: {ex.Message}");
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

    internal void MembershipChanged()
    {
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
        _objects.Clear();
        _quests.Clear();
        _catalogReady = false;
    }
}
