using System;
using System.Collections.Generic;
using Server.Localization;
using Server.Mobiles;

namespace Server.Misc
{
    [Flags]
    internal enum FrostAndEmberDiscovery
    {
        None = 0,
        Memorial = 1,
        Lynel = 2,
        Nellie = 4,
        Takilis = 8,
        Ciaphas = 16,
        SallowNote = 32,
        SealAwarded = 64
    }

    internal static class FrostAndEmberJournal
    {
        // The stage stored in the save is the result of the interaction. A null
        // route means that route skips the stage, even after its number is passed.
        private static readonly Chapter[] Chapters =
        {
            new Chapter(FrostAndEmber.OrdersDiscovered,
                new Milestone("fe.journal.orders", "fe.orders", "fe.orders.title", "questjournal.fe.orders.place", "fe.orders.body"),
                null, shared: true),
            new Chapter(FrostAndEmber.GuideAccountHeard,
                new Milestone("fe.journal.crown", "fe.guide", "fe.guide.title", "questjournal.fe.guide.place", "fe.guide.account", "fe.guide.crown"),
                new Milestone("fe.journal.society", "fe.guide", "fe.guide.title", "questjournal.fe.guide.place", "fe.guide.account", "fe.guide.society")),
            new Chapter(FrostAndEmber.PrisonerAgreed,
                new Milestone("fe.journal.prisoner", "fe.prisoner", "fe.journal.title.prisoner", "questjournal.fe.britain.place", "fe.british.reminder"),
                null),
            new Chapter(FrostAndEmber.MeetingPlaceNoted,
                new Milestone("fe.journal.stockade", "fe.stockade.lead", "fe.courier.title", "questjournal.fe.stockade.courier.place", "fe.courier.account"),
                new Milestone("fe.journal.sallow.hired", "fe.stockade.lead", "questjournal.fe.stockade.sallow", "questjournal.fe.stockade.sallow.place", "fe.sallow.hire")),
            new Chapter(FrostAndEmber.ShipmentDestinationNoted,
                new Milestone("fe.journal.shipment", "fe.stockade.papers", "fe.papers.title", "questjournal.fe.stockade.papers.place", "fe.papers.body"),
                new Milestone("fe.journal.shipment", "fe.stockade.papers", "fe.papers.title", "questjournal.fe.stockade.papers.place", "fe.papers.body", "fe.papers.society")),
            new Chapter(FrostAndEmber.ForemanDirected,
                new Milestone("fe.journal.foreman", "fe.excavation.bram", "fe.excavation.quartermaster.title", "questjournal.fe.freight.place", "fe.excavation.quartermaster.reminder"),
                null, shared: true),
            new Chapter(FrostAndEmber.FreightRecordsOffered,
                new Milestone("fe.journal.ledger", "fe.excavation.harlan", "fe.excavation.foreman.title", "questjournal.fe.freight.place", "fe.excavation.foreman.reminder"),
                null, shared: true),
            new Chapter(FrostAndEmber.FreightEntryCopied,
                new Milestone("fe.journal.ledger.copied", "fe.freight", "fe.ledger.title", "questjournal.fe.freight.place", "fe.ledger.body"),
                new Milestone("fe.journal.ledger.burned", "fe.freight", "fe.ledger.title", "questjournal.fe.freight.place", "fe.ledger.choice.society")),
            new Chapter(FrostAndEmber.CouncilAudienceInvited,
                new Milestone("fe.journal.council.invited", "fe.council.invitation", "fe.journal.title.invitation", "questjournal.fe.headquarters.place", "fe.council.elira.reminder"),
                null),
            new Chapter(FrostAndEmber.CouncilAudienceHeld,
                new Milestone("fe.journal.council.held", "fe.council.workshop", "fe.journal.title.workshop", "questjournal.fe.headquarters.place", "fe.council.vale.reminder"),
                new Milestone("fe.journal.sallow.paid", "fe.sallow.payment", "fe.journal.title.payment", "questjournal.fe.stockade.sallow.place", "fe.sallow.report")),
            new Chapter(FrostAndEmber.LornmereLeadNoted,
                new Milestone("fe.journal.lornmere.crown", "fe.lornmere.lead", "fe.journal.title.lornmere", "questjournal.fe.headquarters.place", "fe.workshop.nell.account"),
                new Milestone("fe.journal.lornmere.society", "fe.lornmere.lead", "fe.journal.title.lornmere", "questjournal.fe.stockade.sallow.place", "fe.sallow.lornmere")),
            new Chapter(FrostAndEmber.TravellerMet,
                new Milestone("fe.journal.temple", "fe.temple.lead", "fe.lornmere.traveller.name", "questjournal.fe.lornmere.place", "fe.lornmere.crown.meeting"),
                new Milestone("fe.journal.temple", "fe.temple.lead", "fe.lornmere.traveller.name", "questjournal.fe.lornmere.place", "fe.lornmere.society.meeting")),
            new Chapter(FrostAndEmber.WorkshopRemainsFound,
                new Milestone("fe.journal.temple.found", "fe.temple.strongbox", "fe.temple.strongbox.title", "questjournal.fe.temple.place", "fe.temple.strongbox.crown"),
                new Milestone("fe.journal.temple.found", "fe.temple.strongbox", "fe.temple.strongbox.title", "questjournal.fe.temple.place", "fe.temple.strongbox.society")),
            new Chapter(FrostAndEmber.VanguardRevealed,
                new Milestone("fe.journal.glenn", "fe.glenn", "fe.journal.title.glenn", "questjournal.fe.lornmere.place", "fe.lornmere.crown.reveal"),
                new Milestone("fe.journal.glenn.society", "fe.glenn", "fe.journal.title.glenn", "questjournal.fe.lornmere.place", "fe.lornmere.society.reveal")),
            new Chapter(FrostAndEmber.FoundingAccountHeard,
                new Milestone("fe.journal.founding", "fe.founding.account", "fe.journal.title.founding", "questjournal.fe.headquarters.place", "fe.council.elira.founding"),
                null),
            new Chapter(FrostAndEmber.FoundingRecordsExamined,
                new Milestone("fe.journal.study", "fe.founding.records", "fe.journal.title.study", "questjournal.fe.headquarters.place", "fe.workshop.nell.founding"),
                null),
            new Chapter(FrostAndEmber.DirectorRecognised,
                new Milestone("fe.journal.jarthis", "fe.glenn.recognition", "fe.journal.title.recognition", "questjournal.fe.lornmere.place", "fe.lornmere.crown.recognition"),
                null),
            new Chapter(FrostAndEmber.MeridianLeadNoted,
                new Milestone("fe.journal.meridian.lead", "fe.meridian.lead", "fe.journal.title.meridian", "questjournal.fe.headquarters.place", "fe.workshop.nell.meridian"),
                null),
            new Chapter(FrostAndEmber.MeridianFolioCopied,
                new Milestone("fe.journal.meridian.folio", "fe.meridian.folio", "fe.journal.title.folio", "questjournal.fe.headquarters.place", "fe.meridian.desk.folio"),
                new Milestone("fe.journal.sallow.glenn", "fe.sallow.glenn", "fe.journal.title.crate", "questjournal.fe.stockade.sallow.place", "fe.journal.sallow.crate.assignment")),
            new Chapter(FrostAndEmber.CutterIdentified,
                new Milestone("fe.journal.heron", "fe.coast.heron", "fe.journal.title.heron", "questjournal.fe.freight.place", "fe.excavation.quartermaster.heron"),
                new Milestone("fe.journal.sallow.crate", "fe.coast.crate", "fe.sallow.crate.name", "questjournal.fe.freight.place", "fe.excavation.quartermaster.crate")),
            new Chapter(FrostAndEmber.MeridianSealRead,
                new Milestone("fe.journal.meridian.seal", "fe.coast.seal", "fe.coast.seal.name", "questjournal.fe.coast.place", "fe.coast.seal.text"),
                new Milestone("fe.journal.sallow.seal", "fe.coast.seal", "fe.coast.seal.name", "questjournal.fe.coast.place", "fe.coast.crane.crate")),
            new Chapter(FrostAndEmber.SubjectsLedgerRead,
                new Milestone("fe.journal.works.ledger", "fe.works.ledger", "fe.works.ledger.name", "questjournal.fe.works.place", "fe.works.ledger.text"),
                null, shared: true),
            new Chapter(FrostAndEmber.EddaFound,
                new Milestone("fe.journal.works.edda", "fe.works.edda", "fe.works.edda.name", "questjournal.fe.works.place", "fe.journal.works.edda.clue"),
                null, shared: true),
            new Chapter(FrostAndEmber.JarthisJournalTaken,
                new Milestone("fe.journal.works.jarthis", "fe.works.jarthis", "fe.works.journal.name", "questjournal.fe.works.place", "fe.works.journal.text"),
                null, shared: true),
            new Chapter(FrostAndEmber.JarthisDefeated,
                new Milestone("fe.journal.jarthis.defeated"),
                new Milestone("fe.journal.jarthis.defeated.society")),
            new Chapter(FrostAndEmber.Completed,
                new Milestone("fe.journal.completed.crown", "fe.epilogue", "fe.journal.title.epilogue", "questjournal.fe.britain.place", "fe.epilogue.crown.body"),
                new Milestone("fe.journal.completed.society", "fe.epilogue", "fe.journal.title.epilogue", "questjournal.fe.guild.place", "fe.epilogue.society.body")),
        };

        private static readonly Discovery[] OptionalDiscoveries =
        {
            new Discovery(FrostAndEmberDiscovery.Memorial, FrostAndEmber.LornmereLeadNoted, "fe.lornmere.memorial",
                "fe.journal.title.memorial", "questjournal.fe.lornmere.place", "fe.lornmere.memorial.inscription"),
            new Discovery(FrostAndEmberDiscovery.Lynel, FrostAndEmber.JarthisJournalTaken, "fe.fallen.lynel",
                "fe.journal.title.lynel", "questjournal.fe.sanctum.place", "fe.fallen.lynel"),
            new Discovery(FrostAndEmberDiscovery.Nellie, FrostAndEmber.JarthisJournalTaken, "fe.fallen.nellie",
                "fe.journal.title.nellie", "questjournal.fe.sanctum.place", "fe.fallen.nellie"),
            new Discovery(FrostAndEmberDiscovery.Takilis, FrostAndEmber.JarthisJournalTaken, "fe.fallen.takilis",
                "fe.journal.title.takilis", "questjournal.fe.sanctum.place", "fe.fallen.takilis"),
            new Discovery(FrostAndEmberDiscovery.Ciaphas, FrostAndEmber.JarthisJournalTaken, "fe.fallen.ciaphas",
                "fe.journal.title.ciaphas", "questjournal.fe.sanctum.place", "fe.fallen.ciaphas"),
            new Discovery(FrostAndEmberDiscovery.SallowNote, FrostAndEmber.JarthisDefeated, "fe.sallow.note",
                "fe.epilogue.society.note.name", "questjournal.fe.stockade.sallow.place", "fe.epilogue.society.note.body")
        };

        internal static string Progress(PlayerMobile player)
        {
            if (!FrostAndEmber.Enabled)
                return String.Empty;

            var quest = player.Quests;
            int stage = quest.FrostAndEmberStage;
            if (stage == FrostAndEmber.CutterIdentified && !quest.FrostAndEmberSocietyRoute &&
                (quest.HasFrostAndEmberDiscovery(FrostAndEmberDiscovery.SealAwarded) || FrostAndEmberCoast.HasSeal(player)))
                return Local(player, "fe.journal.seal.won");
            if (stage == FrostAndEmber.JarthisJournalTaken && quest.FrostAndEmberShardAwarded)
                return Local(player, quest.FrostAndEmberSocietyRoute ? "fe.journal.shard.won" : "fe.journal.shard.won.crown");
            if (stage == FrostAndEmber.JarthisDefeated && quest.FrostAndEmberSocietyRoute &&
                quest.HasFrostAndEmberDiscovery(FrostAndEmberDiscovery.SallowNote))
                return Local(player, "fe.journal.sallow.note");

            foreach (var chapter in Chapters)
            {
                if (chapter.Stage != stage)
                    continue;

                var milestone = chapter.ForRoute(quest.FrostAndEmberSocietyRoute);
                return milestone == null ? String.Empty : Local(player, milestone.Objective);
            }
            return String.Empty;
        }

        internal static IEnumerable<Clue> Clues(PlayerMobile player)
        {
            var quest = player.Quests;
            int stage = quest.FrostAndEmberStage;
            bool society = quest.FrostAndEmberSocietyRoute;
            foreach (var chapter in Chapters)
            {
                if (chapter.Stage > stage)
                    break;

                var milestone = chapter.ForRoute(society);
                if (milestone != null && milestone.Id != null)
                {
                    string body = Local(player, milestone.Body);
                    if (milestone.Extra != null)
                        body += "\n\n" + Local(player, milestone.Extra);
                    if (society && chapter.Stage == FrostAndEmber.MeridianFolioCopied)
                        body = Local(player, quest.FrostAndEmberSocietyNamedGlenn
                            ? "fe.journal.sallow.named" : "fe.journal.sallow.withheld") + "\n\n" + body;
                    yield return new Clue(milestone.Id, Local(player, milestone.Title), Local(player, milestone.Place), body);
                }

                foreach (var discovery in OptionalDiscoveries)
                {
                    if (discovery.Stage == chapter.Stage &&
                        (discovery.Flag != FrostAndEmberDiscovery.SallowNote || society) &&
                        quest.HasFrostAndEmberDiscovery(discovery.Flag))
                        yield return new Clue(discovery.Id, Local(player, discovery.Title),
                            Local(player, discovery.Place), Local(player, discovery.Body));
                }

                if (chapter.Stage == FrostAndEmber.CutterIdentified && stage == chapter.Stage && !society &&
                    (quest.HasFrostAndEmberDiscovery(FrostAndEmberDiscovery.SealAwarded) || FrostAndEmberCoast.HasSeal(player)))
                    yield return new Clue("fe.coast.seal", Local(player, "fe.coast.seal.name"),
                        Local(player, "questjournal.fe.coast.place"), Local(player, "fe.journal.seal.won.clue"));

                if (chapter.Stage == FrostAndEmber.JarthisJournalTaken &&
                    (quest.FrostAndEmberShardAwarded || stage >= FrostAndEmber.JarthisDefeated))
                    yield return new Clue("fe.ascension.shard", Local(player, "fe.ascension.shard.name"),
                        Local(player, "questjournal.fe.sanctum.place"), Local(player, "fe.ascension.shard.text"));
            }
        }

        internal static void Record(PlayerMobile player, FrostAndEmberDiscovery flag)
        {
            if (!FrostAndEmber.Enabled || player == null)
                return;

            foreach (var discovery in OptionalDiscoveries)
            {
                if (discovery.Flag == flag && player.Quests.FrostAndEmberStage >= discovery.Stage)
                {
                    player.Quests.RecordFrostAndEmberDiscovery(flag);
                    return;
                }
            }
        }

        private static string Local(PlayerMobile player, string key)
        {
            return StringCatalog.ResolveByKey(player.Account, key);
        }

        private sealed class Chapter
        {
            public readonly int Stage;
            private readonly Milestone _crown, _society;

            public Chapter(int stage, Milestone crown, Milestone society, bool shared = false)
            {
                Stage = stage;
                _crown = crown;
                _society = shared ? crown : society;
            }

            public Milestone ForRoute(bool society) { return society ? _society : _crown; }
        }

        private sealed class Milestone
        {
            public readonly string Objective, Id, Title, Place, Body, Extra;

            public Milestone(string objective, string id = null, string title = null, string place = null,
                string body = null, string extra = null)
            {
                Objective = objective;
                Id = id;
                Title = title;
                Place = place;
                Body = body;
                Extra = extra;
            }
        }

        private sealed class Discovery
        {
            public readonly FrostAndEmberDiscovery Flag;
            public readonly int Stage;
            public readonly string Id, Title, Place, Body;

            public Discovery(FrostAndEmberDiscovery flag, int stage, string id, string title, string place, string body)
            {
                Flag = flag;
                Stage = stage;
                Id = id;
                Title = title;
                Place = place;
                Body = body;
            }
        }

        internal sealed class Clue
        {
            public readonly string Id, Title, Place, Body;

            public Clue(string id, string title, string place, string body)
            {
                Id = id;
                Title = title;
                Place = place;
                Body = body;
            }
        }
    }
}
