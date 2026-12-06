using System;
using System.IO;
using System.Linq;
using Server.ContextMenus;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    public static class FrostAndEmberWorks
    {
        public static readonly Point3D LedgerPost = new Point3D(6733, 3029, 0);
        public static readonly Point3D EddaPost = new Point3D(6714, 3005, 0);
        public static readonly Point3D JournalPost = new Point3D(6734, 2969, 0);
        public static readonly Rectangle2D Sanctum = new Rectangle2D(6724, 2874, 32, 48);

        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(TileMatrixPatch.FrostAndEmberDirectory) ||
                !File.Exists(Path.Combine(TileMatrixPatch.FrostAndEmberDirectory, "fe-mapdifl1.mul"))) return;
            FrostAndEmberWorksLayout.PlaceDoors();
            FrostAndEmberWorksLayout.PlaceSpawners();
            WorldLayoutSetupState.EnsureOnce("fe-works-ledger-v1",
                () => World.Items.Values.OfType<FrostAndEmberReceivingLedger>().Any(i => !i.Deleted),
                () => new FrostAndEmberReceivingLedger().MoveToWorld(LedgerPost, Map.Sosaria));
            WorldLayoutSetupState.EnsureOnce("fe-works-edda-v1",
                () => World.Mobiles.Values.OfType<FrostAndEmberEdda>().Any(m => !m.Deleted),
                () =>
                {
                    var edda = new FrostAndEmberEdda();
                    edda.MoveToWorld(EddaPost, Map.Sosaria);
                    edda.Home = EddaPost; edda.Direction = Direction.South;
                });
            foreach (var edda in World.Mobiles.Values.OfType<FrostAndEmberEdda>().Where(m => !m.Deleted && m.Map == Map.Sosaria))
                edda.Hidden = false;
            WorldLayoutSetupState.EnsureOnce("fe-works-journal-v1",
                () => World.Items.Values.OfType<FrostAndEmberJournalDesk>().Any(i => !i.Deleted),
                () => new FrostAndEmberJournalDesk().MoveToWorld(JournalPost, Map.Sosaria));
            WorldLayoutSetupState.EnsureOnce("fe-works-cell-gates-v1",
                () => World.Items.Values.OfType<FrostAndEmberCellGate>().Count(i => !i.Deleted) >= 2,
                () =>
                {
                    var west = new FrostAndEmberCellGate(DoorFacing.WestCW);
                    var east = new FrostAndEmberCellGate(DoorFacing.EastCCW);
                    west.Link = east; east.Link = west;
                    west.MoveToWorld(new Point3D(6713, 3007, 0), Map.Sosaria);
                    east.MoveToWorld(new Point3D(6714, 3007, 0), Map.Sosaria);
                });
            WorldLayoutSetupState.EnsureOnce("fe-works-passages-v1",
                () => World.Items.Values.OfType<FrostAndEmberWorksPassage>().Count(i => !i.Deleted) >= 4,
                () =>
                {
                    Passage(new Point3D(6739, 2963, 0), new Point3D(6739, 2916, 0));
                    Passage(new Point3D(6739, 2915, 0), new Point3D(6739, 2965, 0));
                    Passage(new Point3D(6738, 3034, 0), new Point3D(7107, 3651, 0));
                    Passage(new Point3D(6739, 3034, 0), new Point3D(7107, 3651, 0));
                });
        }
        private static void Passage(Point3D start, Point3D destination)
        { new FrostAndEmberWorksPassage(destination).MoveToWorld(start, Map.Sosaria); }

        public static bool CanRead(Item item, PlayerMobile player)
        {
            return FrostAndEmber.Enabled && item != null && !item.Deleted && item.Parent == null &&
                player != null && !player.Deleted && player.Alive && player.Quests != null &&
                player.Map == item.Map && player.InRange(item.GetWorldLocation(), 2) &&
                Math.Abs(player.Z - item.Z) <= 16 && player.CanSee(item) && player.InLOS(item) &&
                FrostAndEmberLegacyAccess.CheckEntry(player, item.Map, item.Location);
        }

        public static bool RespondEvidence(Mobile sender, FrostAndEmberWorksEvidenceGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 || sender == null ||
                !Object.ReferenceEquals(sender, gump.Reader) || !CanRead(gump.Evidence, gump.Reader)) return false;
            var player = gump.Reader;
            if (gump.Evidence is FrostAndEmberReceivingLedger &&
                player.Quests.FrostAndEmberStage == FrostAndEmber.MeridianSealRead)
            {
                gump.Answered = true;
                player.Quests.FrostAndEmberStage = FrostAndEmber.SubjectsLedgerRead;
                player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.works.ledger.recorded"));
                return true;
            }
            if (!(gump.Evidence is FrostAndEmberJournalDesk) ||
                player.Quests.FrostAndEmberStage != FrostAndEmber.EddaFound) return false;
            // Do not advance if the personal evidence cannot fit in the pack.
            if (CarriedJournal(player) == null && GiveJournal(player) == null) return false;
            gump.Answered = true;
            player.Quests.FrostAndEmberStage = FrostAndEmber.JarthisJournalTaken;
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.works.journal.recorded"));
            return true;
        }

        public static bool CanSpeak(FrostAndEmberEdda edda, PlayerMobile player)
        {
            if (!FrostAndEmber.Enabled || edda == null || edda.Deleted || !edda.Alive ||
                player == null || player.Deleted || !player.Alive || player.Quests == null ||
                player.Map != edda.Map || Math.Abs(player.Z - edda.Z) > 12 || !player.CanSee(edda) ||
                !FrostAndEmberLegacyAccess.CheckEntry(player, edda.Map, edda.Location)) return false;
            if (player.InRange(edda, 3) && player.InLOS(edda)) return true;
            Point3D p = player.Location;
            return p.X >= 6711 && p.X <= 6717 && p.Y >= 3008 && p.Y <= 3009 && player.InRange(edda, 4);
        }
        public static bool RespondEdda(Mobile sender, FrostAndEmberEddaGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 || sender == null ||
                !Object.ReferenceEquals(sender, gump.Listener) || !CanSpeak(gump.Actor, gump.Listener) ||
                gump.Listener.Quests.FrostAndEmberStage != FrostAndEmber.SubjectsLedgerRead) return false;
            gump.Answered = true;
            gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.EddaFound;
            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account, "fe.works.edda.recorded"));
            return true;
        }

        public static FrostAndEmberJarthisJournal CarriedJournal(PlayerMobile player)
        {
            return player == null || player.Backpack == null ? null :
                player.Backpack.FindItemsByType<FrostAndEmberJarthisJournal>(true)
                    .FirstOrDefault(i => !i.Deleted && i.Owner == player);
        }
        public static bool HasJournal(PlayerMobile player)
        {
            if (player == null) return false;
            var held = player.Holding as FrostAndEmberJarthisJournal;
            if (held != null && !held.Deleted && held.Owner == player) return true;
            if (CarriedJournal(player) != null) return true;
            Container bank = player.FindBankNoCreate();
            return bank != null && bank.FindItemsByType<FrostAndEmberJarthisJournal>(true)
                .Any(i => !i.Deleted && i.Owner == player);
        }
        public static FrostAndEmberJarthisJournal GiveJournal(PlayerMobile player)
        {
            if (player == null || player.Deleted) return null;
            var journal = new FrostAndEmberJarthisJournal { Owner = player };
            if (player.Backpack == null || !player.Backpack.TryDropItem(player, journal, false))
            {
                journal.Delete();
                player.SendMessage(StringCatalog.ResolveByKey(player.Account, "fe.works.journal.full"));
                return null;
            }
            foreach (var stray in World.Items.Values.OfType<FrostAndEmberJarthisJournal>().Where(i =>
                !i.Deleted && i.Owner == player && i != journal).ToList()) stray.Delete();
            return journal;
        }

        public static bool MayMoveEvidence(Mobile from, Container target)
        {
            var player = from as PlayerMobile;
            return player != null && target != null && player.Backpack != null &&
                Object.ReferenceEquals(target, player.Backpack);
        }

        public static bool InSanctum(Map map, Point3D p)
        { return map == Map.Sosaria && Sanctum.Contains(p); }
        public static bool MayUse(Teleporter passage, Mobile mobile)
        {
            if (passage == null || mobile == null || !(mobile is PlayerMobile)) return true;
            Map dest = passage.MapDest == null || passage.MapDest == Map.Internal ? mobile.Map : passage.MapDest;
            Point3D p = passage.PointDest == Point3D.Zero ? mobile.Location : passage.PointDest;
            if (!InSanctum(dest, p) || InSanctum(mobile.Map, mobile.Location)) return true;
            if (mobile.AccessLevel >= AccessLevel.GameMaster) return true;
            var player = (PlayerMobile)mobile;
            int stage = player.Quests == null ? 0 : player.Quests.FrostAndEmberStage;
            return player.Alive ? stage == FrostAndEmber.JarthisJournalTaken || stage >= FrostAndEmber.Completed :
                stage >= FrostAndEmber.JarthisJournalTaken;
        }
        public static void Deny(Mobile mobile)
        { if (mobile != null) mobile.SendMessage(StringCatalog.ResolveByKey(mobile.Account, "fe.works.portal.denied")); }
    }
}

namespace Server.Items
{
    using Server.Misc;
    public class FrostAndEmberWorksPassage : Teleporter
    {
        [Constructable] public FrostAndEmberWorksPassage() : this(Point3D.Zero) { }
        public FrostAndEmberWorksPassage(Point3D destination) : base(destination, Map.Sosaria)
        { Visible = false; Movable = false; }
        public FrostAndEmberWorksPassage(Serial serial) : base(serial) { }
        public override bool OnMoveOver(Mobile mobile)
        { return mobile != null && Math.Abs(mobile.Z - Z) <= 6 ? base.OnMoveOver(mobile) : true; }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
    public class FrostAndEmberReceivingLedger : Item
    {
        [Constructable] public FrostAndEmberReceivingLedger() : base(0x0FBD) { Movable = false; }
        public FrostAndEmberReceivingLedger(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.works.ledger.name";
        public override bool Decays => false;
        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (!FrostAndEmberWorks.CanRead(this, player)) return;
            player.CloseGump(typeof(FrostAndEmberWorksEvidenceGump));
            player.SendGump(new FrostAndEmberWorksEvidenceGump(this, player));
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
    public class FrostAndEmberJournalDesk : Item
    {
        [Constructable] public FrostAndEmberJournalDesk() : base(0x0FBD) { Movable = false; }
        public FrostAndEmberJournalDesk(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.works.journal.desk";
        public override bool Decays => false;
        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (!FrostAndEmberWorks.CanRead(this, player)) return;
            if (player.Quests.FrostAndEmberStage >= FrostAndEmber.JarthisJournalTaken)
            {
                if (player.Quests.FrostAndEmberStage == FrostAndEmber.JarthisJournalTaken &&
                    FrostAndEmberWorks.CarriedJournal(player) == null) FrostAndEmberWorks.GiveJournal(player);
                else player.SendMessage(StringCatalog.ResolveByKey(player.Account,
                    player.Quests.FrostAndEmberStage >= FrostAndEmber.Completed ? "fe.works.journal.closed" : "fe.works.journal.taken"));
                return;
            }
            player.CloseGump(typeof(FrostAndEmberWorksEvidenceGump));
            player.SendGump(new FrostAndEmberWorksEvidenceGump(this, player));
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
    public class FrostAndEmberJarthisJournal : Item
    {
        public Mobile Owner { get; set; }
        [Constructable] public FrostAndEmberJarthisJournal() : base(0x0FF0)
        { Weight = 1.0; LootType = LootType.Blessed; }
        public FrostAndEmberJarthisJournal(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.works.journal.name";
        public override bool OnDroppedToWorld(Mobile from, Point3D point)
        { if (from != null) from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.works.evidence.keep")); return false; }
        public override bool OnDroppedToMobile(Mobile from, Mobile target)
        { if (from != null) from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.works.evidence.keep")); return false; }
        public override bool OnDroppedInto(Mobile from, Container target, Point3D point)
        {
            if (!FrostAndEmberWorks.MayMoveEvidence(from, target))
            { if (from != null) from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.works.evidence.keep")); return false; }
            return base.OnDroppedInto(from, target, point);
        }
        public override bool OnDroppedOnto(Mobile from, Item target)
        {
            if (!FrostAndEmberWorks.MayMoveEvidence(from, target as Container))
            { if (from != null) from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.works.evidence.keep")); return false; }
            return base.OnDroppedOnto(from, target);
        }
        public override void Serialize(GenericWriter writer)
        { base.Serialize(writer); writer.Write(0); writer.Write(Owner); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Owner = reader.ReadMobile(); LootType = LootType.Blessed; }
    }
    public class FrostAndEmberCellGate : IronGate
    {
        [Constructable] public FrostAndEmberCellGate() : this(DoorFacing.WestCW) { }
        public FrostAndEmberCellGate(DoorFacing facing) : base(facing)
        { Locked = true; KeyValue = 0x45444441; Movable = false; }
        public FrostAndEmberCellGate(Serial serial) : base(serial) { }
        public override void Use(Mobile from)
        { if (from != null && from.AccessLevel >= AccessLevel.GameMaster) base.Use(from);
          else FrostAndEmberWorks.Deny(from); }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Movable = false; Locked = true; }
    }
}

namespace Server.Mobiles
{
    using Server.Misc;
    public class FrostAndEmberEdda : BaseCreature
    {
        [Constructable] public FrostAndEmberEdda() : base(AIType.AI_Melee, FightMode.None, 10, 1, 0.4, 2.0)
        {
            Name = "Edda Pike"; Female = true; Body = 401; Hue = 0x83EA;
            SetStr(60); SetDex(50); SetInt(80); SetHits(80);
            AddItem(new FancyShirt { Hue = 0x455 }); AddItem(new LongPants { Hue = 0x455 });
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }
        public FrostAndEmberEdda(Serial serial) : base(serial) { }
        public override bool OnBeforeDeath() { Hits = HitsMax; return false; }
        public override bool TryTalk(PlayerMobile from)
        {
            if (!FrostAndEmberWorks.CanSpeak(this, from)) return false;
            if (from.Quests.FrostAndEmberStage < FrostAndEmber.SubjectsLedgerRead) return true;
            from.CloseGump(typeof(FrostAndEmberEddaGump));
            from.SendGump(new FrostAndEmberEddaGump(this, from));
            return true;
        }
        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<ContextMenuEntry> list)
        { base.GetContextMenuEntries(from, list); list.Add(new EddaTalkEntry(from as PlayerMobile, this)); }
        private sealed class EddaTalkEntry : ContextMenuEntry
        {
            private readonly PlayerMobile _player; private readonly FrostAndEmberEdda _edda;
            public EddaTalkEntry(PlayerMobile player, FrostAndEmberEdda edda) : base(6146, 4)
            { _player = player; _edda = edda; }
            public override void OnClick() { if (_player != null) _edda.TryTalk(_player); }
        }
        public override void GenerateLoot() { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Blessed = true; CantWalk = true; FightMode = FightMode.None; Hidden = false; }
    }
}

namespace Server.Gumps
{
    using Server.Misc;
    public class FrostAndEmberWorksEvidenceGump : Gump
    {
        public readonly Item Evidence;
        public readonly PlayerMobile Reader;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberWorksEvidenceGump(Item evidence, PlayerMobile reader) : base(100, 80)
        {
            Evidence = evidence; Reader = reader;
            bool ledger = evidence is FrostAndEmberReceivingLedger;
            OffersChoice = reader.Quests != null && reader.Quests.FrostAndEmberStage ==
                (ledger ? FrostAndEmber.MeridianSealRead : FrostAndEmber.EddaFound);
            string prefix = ledger ? "fe.works.ledger" : "fe.works.journal";
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, prefix + ".name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, prefix + ".text")), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, prefix + ".choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberWorks.RespondEvidence(sender.Mobile, this, info.ButtonID); }
    }
    public class FrostAndEmberEddaGump : Gump
    {
        public readonly FrostAndEmberEdda Actor;
        public readonly PlayerMobile Listener;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberEddaGump(FrostAndEmberEdda actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener;
            OffersChoice = listener.Quests != null && listener.Quests.FrostAndEmberStage == FrostAndEmber.SubjectsLedgerRead;
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.works.edda.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                OffersChoice ? "fe.works.edda.text" : "fe.works.edda.reminder")), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.works.edda.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberWorks.RespondEdda(sender.Mobile, this, info.ButtonID); }
    }
}
