using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Server.Engines.MLQuests;
using Server.Engines.MLQuests.Objectives;
using Server.Engines.MLQuests.Gumps;
using Server.Gumps;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Network;

namespace Server.Engines.QuestJournal
{
    public static class QuestJournal
    {
        // Standard gumps carry the snapshot so older clients can use the same entry point.
        // A reply to the hidden button opts this connection into story updates.
        internal const int SubscribeButton = 27101;
        private const string SnapshotMarker = "EXPEDITION-QUEST-JOURNAL:2:";
        private const string UpdateMarker = "EXPEDITION-QUEST-STORY:2:";
        private const string CompressedSnapshotMarker = "EXPEDITION-QUEST-JOURNAL:2Z:";
        private const string CompressedUpdateMarker = "EXPEDITION-QUEST-STORY:2Z:";
        private const int MaxWireBytes = 12000;
        private const int MaxPayloadBytes = 65536;
        private static readonly ConditionalWeakTable<NetState, Subscription> Subscribers =
            new ConditionalWeakTable<NetState, Subscription>();

        private sealed class Subscription
        {
            public readonly PlayerMobile Player;
            public bool Pending;

            public Subscription(PlayerMobile player) { Player = player; }
        }

        internal static void AddSnapshot(Gump gump, PlayerMobile player, string leads, string discoveries)
        {
            var rows = new List<Entry>();
            Entry story = Story(player);
            if (story != null)
                rows.Add(story);

            if (Server.Items.Stillheart.HasRecord(player))
                rows.Insert(0, new Entry("stillheart", Server.Items.Stillheart.Text(player, "rewards"),
                    Server.Items.Stillheart.Summary(player), Server.Items.Stillheart.Text(player, "rules")));

            var questContext = MLQuestSystem.GetContext(player);
            if (questContext != null)
            {
                int index = 0;
                foreach (var instance in questContext.QuestInstances)
                {
                    var title = QuestsGump.QuestText(player, instance.Quest.Title);
                    var summary = QuestsGump.QuestText(player, instance.Quest.InProgressMessage);
                    var description = QuestsGump.QuestText(player, instance.Quest.Description);
                    if (instance.Failed)
                        summary = StringCatalog.ResolveByKey(player.Account, "questjournal.failed") + "\n" + summary;
                    rows.Add(new Entry("ml." + index++ + "." + instance.Quest.GetType().FullName,
                        title, summary, description)
                    {
                        CanCancelChain = instance.Quest.IsChainTriggered || instance.Quest.NextQuest != null ||
                            instance.Quest.MustQuitQuestChain,
                        CanCancelSingle = !instance.Quest.MustQuitQuestChain,
                        CanToggleQuestItems = !instance.IsCompleted() && !instance.Failed &&
                            instance.Objectives.Any(objective => objective is CollectObjectiveInstance ||
                                objective is CraftObjectiveInstance)
                    });
                }
            }

            AddContract(rows, player, "StandardQuest", "Seeking Brave Adventurers", StandardQuestFunctions.QuestStatus);
            AddContract(rows, player, "FishingQuest", "Fishing Delivery", FishingQuestFunctions.QuestStatus);
            AddContract(rows, player, "AssassinQuest", "Assassination Contract", AssassinFunctions.QuestStatus);
            bool canManage = rows.Exists(r => r.Id != "fe" && r.Id != "stillheart");
            AddRecord(rows, player, "leads", leads);
            AddRecord(rows, player, "discoveries", discoveries);

            if (AddPayload(gump, SnapshotMarker, player, rows, canManage))
                gump.AddButton(-1000, -1000, 4005, 4007, SubscribeButton, GumpButtonType.Reply, 0);
        }

        internal static void Subscribe(NetState state, PlayerMobile player)
        {
            if (!FrostAndEmber.Enabled)
                return;

            Subscription current;
            if (Subscribers.TryGetValue(state, out current) && current.Player == player)
                return;

            Subscribers.Remove(state);
            Subscribers.Add(state, new Subscription(player));
            // Catch a change between building the first snapshot and its acknowledgement.
            StoryChanged(player);
        }

        internal static void StoryChanged(PlayerMobile player)
        {
            var state = player.NetState;
            Subscription subscription;
            if (state == null || !Subscribers.TryGetValue(state, out subscription) ||
                subscription.Player != player || subscription.Pending)
                return;

            // A reply can set several journal fields. Publish their final values together.
            subscription.Pending = true;
            Timer.DelayCall(TimeSpan.Zero, () =>
            {
                subscription.Pending = false;
                if (player.Deleted || player.NetState != state)
                    return;

                var rows = new List<Entry>();
                var story = Story(player);
                if (story != null)
                    rows.Add(story);
                var update = new StoryUpdateGump();
                update.AddPage(0);
                if (AddPayload(update, UpdateMarker, player, rows, false))
                    player.SendGump(update);
            });
        }

        private static Entry Story(PlayerMobile player)
        {
            var progress = FrostAndEmberJournal.Progress(player);
            if (String.IsNullOrEmpty(progress))
                return null;

            var story = new Entry("fe", Local(player, "questjournal.fe"), progress, String.Empty)
            {
                Completed = player.Quests.FrostAndEmberStage == FrostAndEmber.Completed
            };
            foreach (var clue in FrostAndEmberJournal.Clues(player))
                story.Clues.Add(new Entry(clue.Id, clue.Title, clue.Place, clue.Body));
            return story;
        }

        private static void AddContract(List<Entry> rows, PlayerMobile player, string key, string title, Func<Mobile, string> status)
        {
            if (!PlayerSettings.GetQuestState(player, key))
                return;
            string summary = status(player);
            rows.Add(new Entry(key, QuestsGump.Translate(player, title), summary, summary)
            {
                AbandonCost = ContractQuestAbandon.GetPenalty(player, key)
            });
        }

        private static void AddRecord(List<Entry> rows, PlayerMobile player, string key, string body)
        {
            if (!String.IsNullOrWhiteSpace(body))
                rows.Add(new Entry(key, Local(player, "questjournal." + key), String.Empty, body));
        }

        private static string Local(PlayerMobile player, string key)
        {
            return StringCatalog.ResolveByKey(player.Account, key);
        }

        private static bool AddPayload(Gump gump, string marker, PlayerMobile player, List<Entry> rows, bool canManage)
        {
            if (rows.Count > 128)
                return false;

            using (var buffer = new MemoryStream())
            using (var writer = new BinaryWriter(buffer, Encoding.UTF8))
            {
                writer.Write(AccountLang.IsChinese(AccountLang.GetLanguageCode(player.Account)));
                writer.Write(canManage);
                writer.Write(rows.Count);
                foreach (var row in rows)
                    row.Write(writer);
                if (buffer.Length > MaxPayloadBytes)
                    return false;

                // Keep the existing v2 wire representation for payloads that fit.
                // Larger journals can contain a full story plus several existing quests.
                byte[] payload = buffer.ToArray();
                if (payload.Length > MaxWireBytes)
                {
                    using (var encoded = new MemoryStream())
                    {
                        using (var compressor = new DeflateStream(encoded, CompressionMode.Compress, true))
                            compressor.Write(payload, 0, payload.Length);
                        if (encoded.Length > MaxWireBytes)
                            return false;
                        payload = encoded.ToArray();
                    }
                    marker = marker == SnapshotMarker ? CompressedSnapshotMarker : CompressedUpdateMarker;
                }

                // No layout command references this string, so legacy clients do not render it.
                gump.Intern(marker + Convert.ToBase64String(payload));
                return true;
            }
        }

        private static string Plain(string value)
        {
            string lines = Regex.Replace(value ?? String.Empty, @"<br\s*/?>|</p>", "\n", RegexOptions.IgnoreCase);
            return WebUtility.HtmlDecode(Regex.Replace(lines, "<[^>]+>", String.Empty)).Trim();
        }

        private sealed class StoryUpdateGump : Gump
        {
            public StoryUpdateGump() : base(0, 0) { }
        }

        private sealed class Entry
        {
            public readonly string Id;
            private readonly string _title, _summary, _body;
            public bool Completed;
            public int AbandonCost;
            public bool CanCancelChain;
            public bool CanCancelSingle;
            public bool CanToggleQuestItems;
            public readonly List<Entry> Clues = new List<Entry>();

            public Entry(string id, string title, string summary, string body)
            {
                Id = id;
                _title = Plain(title);
                _summary = Plain(summary);
                _body = Plain(body);
            }

            public void Write(BinaryWriter writer)
            {
                writer.Write(Id);
                writer.Write(_title);
                writer.Write(_summary);
                writer.Write(_body);
                writer.Write(Completed);
                writer.Write(AbandonCost);
                writer.Write(CanCancelChain);
                writer.Write(CanCancelSingle);
                writer.Write(CanToggleQuestItems);
                writer.Write(Clues.Count);
                foreach (var clue in Clues)
                    clue.Write(writer);
            }
        }
    }
}
