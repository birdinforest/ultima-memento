using System;
using System.Linq;
using Server.Commands;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    public static class FrostAndEmber
    {
        public const int OrdersDiscovered = 1;
        public const int GuideAccountHeard = 2;
        public const int PrisonerAgreed = 3;
        public const int MeetingPlaceNoted = 4;
        public const int ShipmentDestinationNoted = 5;
        public const int ForemanDirected = 6;
        public const int FreightRecordsOffered = 7;
        public const int FreightEntryCopied = 8;
        public const int CouncilAudienceInvited = 9;
        public const int CouncilAudienceHeld = 10;
        public const int LornmereLeadNoted = 11;
        public const int TravellerMet = 12;
        public const int WorkshopRemainsFound = 13;
        public const int VanguardRevealed = 14;
        public const int FoundingAccountHeard = 15;
        public const int FoundingRecordsExamined = 16;
        public const int DirectorRecognised = 17;
        public const int MeridianLeadNoted = 18;
        public const int MeridianFolioCopied = 19;
        public const int CutterIdentified = 20;
        public const int MeridianSealRead = 21;
        public const int SubjectsLedgerRead = 22;
        public const int EddaFound = 23;
        public const int JarthisJournalTaken = 24;
        public const int JarthisDefeated = 25;
        public const int Completed = 26;

        public static bool Enabled { get; private set; }

        public static void Initialize()
        {
            Enabled = Environment.GetEnvironmentVariable("UO_FE_QUEST_ENABLED") == "1";
            if (!Enabled)
                return;

            CommandSystem.Register("FaEStage", AccessLevel.GameMaster, OnStageCommand);
            EventSink.Login += e => Timer.DelayCall(TimeSpan.FromSeconds(1), () =>
            {
                var player = e.Mobile as PlayerMobile;
                FrostAndEmberAscension.SendMusic(player);
                FrostAndEmberAchievements.Sync(player);
            });
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(8), FrostAndEmberBritainOverlay.RetireLegacySpots);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(9), PlaceEncounters);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberStockade.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberExcavation.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), JarthisCave.PlacePassages);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberCouncil.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberWorkshop.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberLornmere.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberFloodedTemple.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberVillage.PlaceVillage);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberMeridian.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberCoast.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(13), FrostAndEmberWorks.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(14), FrostAndEmberAscension.PlaceEncounter);
            EventSink.ServerStarted += () => Timer.DelayCall(TimeSpan.FromSeconds(15), FrostAndEmberEpilogue.PlaceEncounter);
        }

        private static void PlaceEncounters()
        {
            var slots = World.Items.Values.OfType<FrostAndEmberCampSpawner>().Select(s => s.Slot).ToList();
            var posts = new[] { new Point3D(2580, 1470, 0), new Point3D(2586, 1471, 0), new Point3D(2583, 1473, 0) };
            for (int slot = 0; slot < posts.Length; slot++)
            {
                if (slots.Contains(slot))
                    continue;

                var spawner = new FrostAndEmberCampSpawner(slot);
                spawner.MoveToWorld(posts[slot], Map.Sosaria);
                spawner.Spawn();
            }

            if (!World.Items.Values.OfType<MortallyWoundedAdventurer>().Any())
                new MortallyWoundedAdventurer().MoveToWorld(new Point3D(5886, 2165, 0), Map.Sosaria);

            FrostAndEmberStageThree.PlaceEncounters();
            FrostAndEmberCourier.PlaceEncounter();
        }

        // BuildWorld removes all PremiumSpawner instances and many NPCs. Run this
        // after its final rebuild step so FE contacts and spawns survive startup.
        public static void RestoreAfterWorldBuild()
        {
            if (!Enabled)
                return;

            WorldLayoutSetupState.RestoreAfterWorldBuild(() =>
            {
                FrostAndEmberBritainOverlay.RetireLegacySpots();
                PlaceEncounters();
                FrostAndEmberStockade.PlaceEncounter();
                FrostAndEmberStockade.ConvertCampSpawners();
                FrostAndEmberStockade.RestoreDockSpawnersAfterBuild();
                FrostAndEmberExcavation.PlaceEncounter();
                JarthisCave.PlacePassages();
                FrostAndEmberCouncil.PlaceEncounter();
                FrostAndEmberWorkshop.PlaceEncounter();
                FrostAndEmberLornmere.PlaceEncounter();
                FrostAndEmberFloodedTemple.PlaceEncounter();
                FrostAndEmberVillage.PlaceVillage();
                FrostAndEmberMeridian.PlaceEncounter();
                FrostAndEmberCoast.PlaceEncounter();
                FrostAndEmberWorks.PlaceEncounter();
                FrostAndEmberAscension.PlaceEncounter();
                FrostAndEmberEpilogue.PlaceEncounter();
            });
        }

        private static void OnStageCommand(CommandEventArgs e)
        {
            var player = e.Mobile as PlayerMobile;
            if (player == null)
                return;

            if (e.Length == 0)
            {
                player.SendMessage(StringCatalog.ResolveFormatByKey(player.Account, "fe.gm.stage", player.Quests.FrostAndEmberStage));
                return;
            }

            int stage;
            if (e.Length != 1 || !Int32.TryParse(e.GetString(0), out stage) || stage < 0 || stage > Completed)
            {
                player.SendMessage(StringCatalog.ResolveByKey(player.Account, "fe.gm.usage"));
                return;
            }

            player.Quests.FrostAndEmberStage = stage;
            player.Quests.FrostAndEmberSocietyRoute = stage >= GuideAccountHeard && IsWantedForRoute(player);
            if (stage < VanguardRevealed) player.Quests.FrostAndEmberSocietyNamedGlenn = false;
            player.SendMessage(StringCatalog.ResolveFormatByKey(player.Account, "fe.gm.stage", stage));
        }

        public static bool IsWantedForRoute(PlayerMobile player)
        {
            return player.Fugitive == 1 || player.Kills > 0 ||
                ((player.Karma < 2500 || player.Fame < 2500) && BaseRace.IsEvil(player)) ||
                GetPlayerInfo.isDeathKnight(player) || GetPlayerInfo.isSyth(player, false);
        }

        public static string JournalEntry(PlayerMobile player)
        {
            if (!Enabled)
                return String.Empty;

            string key;
            switch (player.Quests.FrostAndEmberStage)
            {
                case OrdersDiscovered:
                    key = "fe.journal.orders";
                    break;
                case GuideAccountHeard:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.society" : "fe.journal.crown";
                    break;
                case PrisonerAgreed:
                    key = "fe.journal.prisoner";
                    break;
                case MeetingPlaceNoted:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.sallow.hired" : "fe.journal.stockade";
                    break;
                case ShipmentDestinationNoted:
                    key = "fe.journal.shipment";
                    break;
                case ForemanDirected:
                    key = "fe.journal.foreman";
                    break;
                case FreightRecordsOffered:
                    key = "fe.journal.ledger";
                    break;
                case FreightEntryCopied:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.ledger.burned" : "fe.journal.ledger.copied";
                    break;
                case CouncilAudienceInvited:
                    key = "fe.journal.council.invited";
                    break;
                case CouncilAudienceHeld:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.sallow.paid" : "fe.journal.council.held";
                    break;
                case LornmereLeadNoted:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.lornmere.society" : "fe.journal.lornmere.crown";
                    break;
                case TravellerMet:
                    key = "fe.journal.temple";
                    break;
                case WorkshopRemainsFound:
                    key = "fe.journal.temple.found";
                    break;
                case VanguardRevealed:
                    key = "fe.journal.glenn";
                    break;
                case FoundingAccountHeard:
                    key = "fe.journal.founding";
                    break;
                case FoundingRecordsExamined:
                    key = "fe.journal.study";
                    break;
                case DirectorRecognised:
                    key = "fe.journal.jarthis";
                    break;
                case MeridianLeadNoted:
                    key = "fe.journal.meridian.lead";
                    break;
                case MeridianFolioCopied:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.sallow.glenn" : "fe.journal.meridian.folio";
                    break;
                case CutterIdentified:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.sallow.crate" : "fe.journal.heron";
                    break;
                case MeridianSealRead:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.sallow.seal" : "fe.journal.meridian.seal";
                    break;
                case SubjectsLedgerRead:
                    key = "fe.journal.works.ledger";
                    break;
                case EddaFound:
                    key = "fe.journal.works.edda";
                    break;
                case JarthisJournalTaken:
                    key = "fe.journal.works.jarthis";
                    break;
                case JarthisDefeated:
                    key = player.Quests.FrostAndEmberSocietyRoute ? "fe.journal.jarthis.defeated.society" : "fe.journal.jarthis.defeated";
                    break;
                case Completed:
                    key = "fe.journal.completed";
                    break;
                default:
                    return String.Empty;
            }

            return FormatHtml(StringCatalog.ResolveByKey(player.Account, key)) + "<br><br>";
        }

        internal static string FormatHtml(string text)
        {
            // UO gump HTML does not decode every numeric entity emitted by
            // HttpUtility.HtmlEncode (for example the middle dot in Chinese names).
            return text.Replace("&", "&amp;").Replace("<", "&lt;")
                .Replace(">", "&gt;").Replace("\"", "&quot;")
                .Replace("\n", "<br>");
        }
    }
}

namespace Server.Items
{
    using Server.Misc;

    public class CultistRouteOrders : Item
    {
        [Constructable]
        public CultistRouteOrders() : base(0x14ED)
        {
            Weight = 1.0;
            Hue = 0x47E;
        }

        public CultistRouteOrders(Serial serial) : base(serial) { }

        public override string DisplayNameLocalizationKey => "fe.orders.title";

        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (!FrostAndEmber.Enabled || player == null || player.Deleted || !player.Alive || Deleted)
                return;

            Point3D location = GetWorldLocation();
            bool inPack = player.Backpack != null && IsChildOf(player.Backpack);
            if (!inPack && (RootParent is Mobile || player.Map != Map || !player.InRange(location, 2) ||
                Math.Abs(player.Z - location.Z) > 12 || !player.CanSee(this) || !player.InLOS(this)))
            {
                player.SendMessage(StringCatalog.ResolveByKey(player.Account, "fe.orders.range"));
                return;
            }

            player.CloseGump(typeof(FrostAndEmberDialogueGump));
            player.SendGump(new FrostAndEmberDialogueGump(player, "fe.orders.title", "fe.orders.body"));

            if (player.Quests.FrostAndEmberStage == 0)
            {
                player.Quests.FrostAndEmberStage = FrostAndEmber.OrdersDiscovered;
                player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.orders.recorded"));
                player.PlaySound(0x3D);
            }
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }

    public class MortallyWoundedAdventurer : Item
    {
        [Constructable]
        public MortallyWoundedAdventurer() : base(0x4B73)
        {
            Movable = false;
        }

        public MortallyWoundedAdventurer(Serial serial) : base(serial) { }

        public override string DisplayNameLocalizationKey => "fe.guide.title";
        public override bool Decays => false;

        private bool CanSpeakWith(PlayerMobile player)
        {
            return FrostAndEmber.Enabled && player != null && !player.Deleted && player.Alive &&
                !Deleted && Parent == null && Map != null && Map != Map.Internal && player.Map == Map &&
                player.InRange(Location, 3) && Math.Abs(player.Z - Z) <= 12 && player.InLOS(this);
        }

        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (!CanSpeakWith(player))
                return;

            int stage = player.Quests.FrostAndEmberStage;
            bool society = stage == FrostAndEmber.OrdersDiscovered
                ? FrostAndEmber.IsWantedForRoute(player) : player.Quests.FrostAndEmberSocietyRoute;
            string body = stage < FrostAndEmber.OrdersDiscovered ? "fe.guide.weak"
                : (society ? "fe.guide.society" : "fe.guide.crown");

            player.CloseGump(typeof(FrostAndEmberDialogueGump));
            player.SendGump(new FrostAndEmberDialogueGump(player, "fe.guide.title", body,
                stage == FrostAndEmber.OrdersDiscovered ? this : null, society));
        }

        internal void RecordReport(PlayerMobile player, bool society)
        {
            if (!CanSpeakWith(player) || player.Quests.FrostAndEmberStage != FrostAndEmber.OrdersDiscovered ||
                FrostAndEmber.IsWantedForRoute(player) != society)
                return;

            player.Quests.FrostAndEmberSocietyRoute = society;
            player.Quests.FrostAndEmberStage = FrostAndEmber.GuideAccountHeard;
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.guide.recorded"));
            player.PlaySound(0x3D);
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }

    public class FrostAndEmberCampSpawner : PremiumSpawner
    {
        public int Slot { get; private set; }

        public FrostAndEmberCampSpawner(int slot)
            : base(slot == 2 ? "ProgressCultAdept" : "ProgressCultSentry")
        {
            Slot = slot;
            HomeRange = 0;
            WalkingRange = 3;
            MinDelay = TimeSpan.FromMinutes(10);
            MaxDelay = TimeSpan.FromMinutes(15);
            Count = 1;
        }

        public FrostAndEmberCampSpawner(Serial serial) : base(serial) { }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            writer.Write(0);
            writer.Write(Slot);
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            reader.ReadInt();
            Slot = reader.ReadInt();
        }
    }
}

namespace Server.Mobiles
{
    public class ProgressCultSentry : BaseCreature
    {
        [Constructable]
        public ProgressCultSentry() : this(false) { }

        protected ProgressCultSentry(bool adept)
            : base(adept ? AIType.AI_Mage : AIType.AI_Melee, FightMode.Closest, 8, 1, 0.25, 0.5)
        {
            string nameKey = adept ? "fe.camp.adept" : "fe.camp.sentry";
            Name = StringCatalog.TryResolveByKey("en", nameKey) ?? nameKey;
            Female = Utility.RandomBool();
            Body = Female ? 401 : 400;
            Hue = Utility.RandomSkinColor();
            SpeechHue = Utility.RandomTalkHue();
            Utility.AssignRandomHair(this);
            HairHue = Utility.RandomHairHue();
            SetStr(95, 110);
            SetDex(85, 100);
            SetInt(adept ? 110 : 65);
            SetHits(adept ? 150 : 180);
            SetDamage(8, 13);
            SetDamageType(ResistanceType.Physical, 100);
            SetResistance(ResistanceType.Physical, 25, 35);
            SetSkill(SkillName.Swords, 65, 75);
            SetSkill(SkillName.Tactics, 65, 75);
            if (adept)
            {
                SetMana(220);
                SetSkill(SkillName.Magery, 65, 75);
                SetSkill(SkillName.Psychology, 55, 65);
                SetSkill(SkillName.Meditation, 70);
                AddItem(new QuarterStaff());
            }
            else
            {
                AddItem(new Longsword());
                AddItem(new WoodenShield());
            }

            AddItem(new Robe { Hue = 0x455 });
            AddItem(new Cloak { Hue = 0x497 });
            AddItem(new HoodedMantle { Hue = 0x455 });
            AddItem(new Boots { Hue = 0x497 });
            Fame = 1500;
            Karma = -1500;
            VirtualArmor = 25;
            RangeHome = 3;
            Tamable = false;
        }

        public override bool IsEnemy(Mobile mobile)
        {
            return MobileUtilities.TryGetMasterPlayer(mobile) != null &&
                !Server.Misc.FrostAndEmberCoast.HasDockTruce(this, mobile) && base.IsEnemy(mobile);
        }

        public override bool AlwaysMurderer => true;
        public override bool AlwaysAttackable => true;

        public override void GenerateLoot()
        {
            if (!m_Spawning && this is ProgressCultAdept)
                PackItem(new CultistRouteOrders());
        }

        public ProgressCultSentry(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }

    public class ProgressCultAdept : ProgressCultSentry
    {
        [Constructable]
        public ProgressCultAdept() : base(true) { }

        public ProgressCultAdept(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}

namespace Server.Gumps
{
    using Server.Misc;

    public class FrostAndEmberDialogueGump : Gump
    {
        private readonly PlayerMobile _player;
        private readonly MortallyWoundedAdventurer _guide;
        private readonly bool _society;

        public FrostAndEmberDialogueGump(PlayerMobile player, string titleKey, string bodyKey,
            MortallyWoundedAdventurer guide = null, bool society = false) : base(100, 80)
        {
            _player = player;
            _guide = guide;
            _society = society;
            AddPage(0);
            AddBackground(0, 0, 460, 335, 9200);
            AddHtml(25, 18, 410, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(player.Account, titleKey)), false, false);
            string body = StringCatalog.ResolveByKey(player.Account, bodyKey);
            if (bodyKey == "fe.guide.crown" || bodyKey == "fe.guide.society")
                body = StringCatalog.ResolveByKey(player.Account, "fe.guide.account") + "\n\n" + body;
            AddHtml(25, 55, 410, 225, FrostAndEmber.FormatHtml(body), true, true);

            if (guide != null)
            {
                AddButton(25, 290, 4005, 4007, 1, GumpButtonType.Reply, 0);
                string choice = society ? "fe.guide.choice.society" : "fe.guide.choice.crown";
                AddHtml(65, 291, 370, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(player.Account, choice)), false, false);
            }
        }

        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (info.ButtonID == 1 && sender.Mobile == _player && _guide != null)
                _guide.RecordReport(_player, _society);
        }
    }
}
