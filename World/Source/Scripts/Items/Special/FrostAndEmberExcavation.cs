using System;
using System.Collections.Generic;
using System.Linq;
using Server.ContextMenus;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Misc;
using Server.Network;

namespace Server.Misc
{
    public static class FrostAndEmberExcavation
    {
        public static readonly Point3D QuartermasterPosition = new Point3D(997, 2626, 3);
        public static readonly Point3D ForemanPosition = new Point3D(7037, 3492, 0);
        public static readonly Point3D LedgerPosition = new Point3D(7038, 3491, 6);

        public static void PlaceEncounter()
        {
            WorldLayoutSetupState.EnsureOnce("frost-and-ember-excavation-quartermaster-v1",
                () => World.Mobiles.Values.OfType<FrostAndEmberQuartermaster>().Any(m => !m.Deleted),
                () => Place(new FrostAndEmberQuartermaster(), QuartermasterPosition, Direction.South));
            WorldLayoutSetupState.EnsureOnce("frost-and-ember-excavation-foreman-v1",
                () => World.Mobiles.Values.OfType<FrostAndEmberForeman>().Any(m => !m.Deleted),
                () => Place(new FrostAndEmberForeman(), ForemanPosition, Direction.North));
            WorldLayoutSetupState.EnsureOnce("frost-and-ember-excavation-ledger-v1",
                () => World.Items.Values.OfType<FrostAndEmberFreightLedger>().Any(i => !i.Deleted),
                () => new FrostAndEmberFreightLedger().MoveToWorld(LedgerPosition, Map.Sosaria));
        }

        private static void Place(BaseCreature worker, Point3D point, Direction direction)
        {
            worker.Home = point;
            worker.MoveToWorld(point, Map.Sosaria);
            worker.Direction = direction;
        }

        public static bool Respond(Mobile sender, FrostAndEmberExcavationGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 ||
                sender == null || !Object.ReferenceEquals(sender, gump.Listener) ||
                gump.Listener.Quests == null || gump.Listener.Quests.FrostAndEmberStage != gump.Stage ||
                !FrostAndEmber.Enabled || !FrostAndEmberStageThree.CanTalk(gump.Actor, gump.Listener))
                return false;

            int next;
            string message;
            if (gump.Actor is FrostAndEmberQuartermaster && gump.Stage == FrostAndEmber.ShipmentDestinationNoted)
            {
                next = FrostAndEmber.ForemanDirected;
                message = "fe.excavation.quartermaster.recorded";
            }
            else if (gump.Actor is FrostAndEmberForeman && gump.Stage == FrostAndEmber.ForemanDirected)
            {
                next = FrostAndEmber.FreightRecordsOffered;
                message = "fe.excavation.foreman.recorded";
            }
            else if (gump.Actor is FrostAndEmberQuartermaster && gump.Stage == FrostAndEmber.MeridianFolioCopied)
            {
                next = FrostAndEmber.CutterIdentified;
                message = gump.Listener.Quests.FrostAndEmberSocietyRoute ?
                    "fe.excavation.quartermaster.crate.recorded" : "fe.excavation.quartermaster.heron.recorded";
            }
            else return false;

            gump.Answered = true;
            gump.Listener.Quests.FrostAndEmberStage = next;
            if (next == FrostAndEmber.CutterIdentified && gump.Listener.Quests.FrostAndEmberSocietyRoute)
                GiveCrate(gump.Listener);
            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account, message));
            gump.Listener.PlaySound(0x3D);
            return true;
        }

        public static FrostAndEmberSallowCrate CarriedCrate(PlayerMobile player)
        {
            if (player == null || player.Backpack == null) return null;
            return player.Backpack.FindItemsByType<FrostAndEmberSallowCrate>(true)
                .FirstOrDefault(i => !i.Deleted && i.Owner == player);
        }

        public static bool HasCrate(PlayerMobile player)
        {
            if (CarriedCrate(player) != null) return true;
            if (player == null) return false;
            var held = player.Holding as FrostAndEmberSallowCrate;
            if (held != null && !held.Deleted && held.Owner == player) return true;
            Container bank = player.FindBankNoCreate();
            return bank != null && bank.FindItemsByType<FrostAndEmberSallowCrate>(true)
                .Any(i => !i.Deleted && i.Owner == player);
        }

        public static void GiveCrate(PlayerMobile player)
        {
            if (player == null || player.Deleted || HasCrate(player)) return;
            foreach (var stray in World.Items.Values.OfType<FrostAndEmberSallowCrate>().Where(i =>
                !i.Deleted && i.Owner == player && i != player.Holding &&
                (player.Backpack == null || !i.IsChildOf(player.Backpack)) &&
                (player.FindBankNoCreate() == null || !i.IsChildOf(player.FindBankNoCreate()))).ToList()) stray.Delete();
            var crate = new FrostAndEmberSallowCrate { Owner = player };
            if (player.Backpack == null || !player.Backpack.TryDropItem(player, crate, false))
                crate.MoveToWorld(player.Location, player.Map);
            player.SendMessage(StringCatalog.ResolveByKey(player.Account, "fe.excavation.quartermaster.crate.received"));
        }
    }
}

namespace Server.Mobiles
{
    public abstract class FrostAndEmberExcavationWorker : BasePerson
    {
        protected FrostAndEmberExcavationWorker(string nameKey) : base()
        {
            Name = StringCatalog.TryResolveByKey("en", nameKey) ?? nameKey;
            Female = false; Body = 0x190; Hue = Utility.RandomSkinColor();
            AI = AIType.AI_Citizen;
            HairItemID = 0x203B; HairHue = Utility.RandomHairHue();
            SetStr(60); SetDex(60); SetInt(60); SetHits(60);
            AddItem(new Shirt { Hue = Utility.RandomNeutralHue() });
            AddItem(new LongPants { Hue = Utility.RandomNeutralHue() });
            AddItem(new Boots { Hue = 0x497 });
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }

        protected FrostAndEmberExcavationWorker(Serial serial) : base(serial) { }
        public override bool InitialInnocent => true;
        public override bool IsInvulnerable => true;
        public override bool OnBeforeDeath() { Hits = HitsMax; return false; }
        public override void GenerateLoot() { }
        public override void GenerateLoot(bool spawning) { }

        public override bool TryTalk(PlayerMobile from)
        {
            if (!FrostAndEmber.Enabled || !FrostAndEmberStageThree.CanTalk(this, from))
                return false;
            from.CloseGump(typeof(FrostAndEmberExcavationGump));
            from.SendGump(new FrostAndEmberExcavationGump(this, from));
            return true;
        }

        public override void GetContextMenuEntries(Mobile from, List<ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            list.Add(new TalkEntry(from as PlayerMobile, this));
        }

        private sealed class TalkEntry : ContextMenuEntry
        {
            private readonly PlayerMobile _player;
            private readonly FrostAndEmberExcavationWorker _actor;
            public TalkEntry(PlayerMobile player, FrostAndEmberExcavationWorker actor) : base(6146, 3)
            { _player = player; _actor = actor; }
            public override void OnClick() { if (_player != null) _actor.TryTalk(_player); }
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Blessed = true; CantWalk = true; FightMode = FightMode.None; }
    }

    public class FrostAndEmberQuartermaster : FrostAndEmberExcavationWorker
    {
        [Constructable] public FrostAndEmberQuartermaster() : base("fe.excavation.quartermaster.name") { AddItem(new HalfApron()); }
        public FrostAndEmberQuartermaster(Serial serial) : base(serial) { }
        public override bool TryTalk(PlayerMobile from)
        {
            if (from != null && from.Quests != null && from.Quests.FrostAndEmberSocietyRoute &&
                from.Quests.FrostAndEmberStage == FrostAndEmber.CutterIdentified &&
                FrostAndEmberStageThree.CanTalk(this, from))
                FrostAndEmberExcavation.GiveCrate(from);
            return base.TryTalk(from);
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }

    public class FrostAndEmberForeman : FrostAndEmberExcavationWorker
    {
        [Constructable] public FrostAndEmberForeman() : base("fe.excavation.foreman.name") { AddItem(new LeatherGloves()); }
        public FrostAndEmberForeman(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}

namespace Server.Items
{
    public class FrostAndEmberSallowCrate : Item
    {
        public Mobile Owner { get; set; }
        [Constructable] public FrostAndEmberSallowCrate() : base(0x0E7E)
        { Name = "a sealed crate"; Weight = 10.0; LootType = LootType.Blessed; }
        public FrostAndEmberSallowCrate(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.sallow.crate.name";
        public override void OnDoubleClick(Mobile from)
        {
            if (from != null && from.Backpack != null && IsChildOf(from.Backpack))
                from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.sallow.crate.manifest"));
        }
        public override void Serialize(GenericWriter writer)
        { base.Serialize(writer); writer.Write(0); writer.Write(Owner); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Owner = reader.ReadMobile(); LootType = LootType.Blessed; }
    }

    public class FrostAndEmberFreightLedger : Item
    {
        [Constructable]
        public FrostAndEmberFreightLedger() : base(0x6575)
        {
            Name = StringCatalog.TryResolveByKey("en", "fe.ledger.name") ?? "Excavation Freight Register";
            Movable = false;
        }
        public FrostAndEmberFreightLedger(Serial serial) : base(serial) { }
        public override bool Decays { get { return false; } }
        public override bool OnDragLift(Mobile from) { return false; }

        public bool CanRead(Mobile from)
        {
            if (from == null || from.Deleted || !from.Alive || Deleted || Parent != null || Map == null || Map == Map.Internal || from.Map != Map)
                return false;
            Point3D point = GetWorldLocation();
            return from.InRange(point, 2) && Math.Abs(from.Z - point.Z) <= 12 && from.CanSee(this) && from.InLOS(this);
        }

        public override void OnDoubleClick(Mobile from)
        {
            if (!CanRead(from))
            {
                if (from != null) from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.ledger.range"));
                return;
            }
            from.CloseGump(typeof(FrostAndEmberFreightLedgerGump));
            from.SendGump(new FrostAndEmberFreightLedgerGump(this, from as PlayerMobile));
        }

        public static bool Confirm(Mobile sender, FrostAndEmberFreightLedgerGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersConfirm || button != 1 || sender == null ||
                !Object.ReferenceEquals(sender, gump.Reader) || gump.Reader.Quests == null ||
                gump.Reader.Quests.FrostAndEmberStage != FrostAndEmber.FreightRecordsOffered ||
                gump.Reader.Quests.FrostAndEmberSocietyRoute != gump.Society ||
                !FrostAndEmber.Enabled || gump.Ledger == null || !gump.Ledger.CanRead(gump.Reader))
                return false;
            gump.Answered = true;
            gump.Reader.Quests.FrostAndEmberStage = FrostAndEmber.FreightEntryCopied;
            gump.Reader.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Reader.Account,
                gump.Society ? "fe.ledger.burned" : "fe.ledger.copied"));
            gump.Reader.PlaySound(gump.Society ? 0x208 : 0x3D);
            return true;
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberExcavationGump : Gump
    {
        public readonly FrostAndEmberExcavationWorker Actor;
        public readonly PlayerMobile Listener;
        public readonly int Stage;
        public readonly bool OffersChoice;
        public bool Answered;

        public FrostAndEmberExcavationGump(FrostAndEmberExcavationWorker actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener; Stage = listener.Quests.FrostAndEmberStage;
            bool quartermaster = actor is FrostAndEmberQuartermaster;
            int choiceStage = quartermaster ? FrostAndEmber.ShipmentDestinationNoted : FrostAndEmber.ForemanDirected;
            OffersChoice = Stage == choiceStage || quartermaster && Stage == FrostAndEmber.MeridianFolioCopied;
            string prefix = quartermaster ? "fe.excavation.quartermaster." : "fe.excavation.foreman.";
            string body = quartermaster && Stage >= FrostAndEmber.MeridianFolioCopied ?
                prefix + (Stage == FrostAndEmber.MeridianFolioCopied ?
                    (listener.Quests.FrostAndEmberSocietyRoute ? "crate" : "heron") :
                    (listener.Quests.FrostAndEmberSocietyRoute ? "crate.reminder" : "heron.reminder")) :
                prefix + (Stage < choiceStage ? "early" : Stage == choiceStage ?
                (listener.Quests.FrostAndEmberSocietyRoute ? "society" : "account") : "reminder");
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, prefix + "title")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                    quartermaster && Stage == FrostAndEmber.MeridianFolioCopied ?
                    prefix + (listener.Quests.FrostAndEmberSocietyRoute ? "crate.choice" : "heron.choice") :
                    prefix + "choice")), false, false);
            }
        }

        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberExcavation.Respond(sender.Mobile, this, info.ButtonID);
        }
    }

    public class FrostAndEmberFreightLedgerGump : Gump
    {
        public readonly FrostAndEmberFreightLedger Ledger;
        public readonly PlayerMobile Reader;
        public readonly bool Society;
        public readonly bool OffersConfirm;
        public bool Answered;

        public FrostAndEmberFreightLedgerGump(FrostAndEmberFreightLedger ledger, PlayerMobile reader) : base(100, 80)
        {
            Ledger = ledger; Reader = reader;
            Society = reader != null && reader.Quests != null && reader.Quests.FrostAndEmberSocietyRoute;
            OffersConfirm = reader != null && reader.Quests != null && reader.Quests.FrostAndEmberStage == FrostAndEmber.FreightRecordsOffered;
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader == null ? null : reader.Account, "fe.ledger.title")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader == null ? null : reader.Account, "fe.ledger.body")), true, true);
            if (OffersConfirm)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account,
                    Society ? "fe.ledger.choice.society" : "fe.ledger.choice.crown")), false, false);
            }
        }

        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberFreightLedger.Confirm(sender.Mobile, this, info.ButtonID);
        }
    }
}
