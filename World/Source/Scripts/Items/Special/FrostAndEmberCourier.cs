using System;
using System.Linq;
using Server.ContextMenus;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Network;

namespace Server.Mobiles
{
    // The Crown route's prisoner in Lord British's castle. Each player has
    // their own quest stage; the courier never holds shared progression state.
    public class FrostAndEmberCourier : BasePerson
    {
        public static readonly Point3D CellPosition = new Point3D(3001, 944, 0);

        public static void PlaceEncounter()
        {
            if (!World.Mobiles.Values.OfType<FrostAndEmberCourier>().Any(m => !m.Deleted))
            {
                var courier = new FrostAndEmberCourier();
                courier.Home = CellPosition;
                courier.MoveToWorld(CellPosition, Map.Sosaria);
                courier.Direction = Direction.East;
            }
        }

        [Constructable]
        public FrostAndEmberCourier() : base()
        {
            Name = StringCatalog.TryResolveByKey("en", "fe.courier.name") ?? "a captured cult courier";
            Female = false; Body = 0x190; Hue = Utility.RandomSkinColor();
            AI = AIType.AI_Citizen;
            HairItemID = 0x203B; HairHue = Utility.RandomHairHue();
            FacialHairItemID = 0x204B; FacialHairHue = HairHue;
            SetStr(60); SetDex(60); SetInt(50); SetHits(60);
            AddItem(new Robe() { Hue = 0x455 });
            AddItem(new Shirt() { Hue = Utility.RandomNeutralHue() });
            AddItem(new LongPants() { Hue = Utility.RandomNeutralHue() });
            AddItem(new Sandals() { Hue = Utility.RandomNeutralHue() });
            foreach (var gear in Items) { gear.Movable = false; gear.LootType = LootType.Blessed; }
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }

        public FrostAndEmberCourier(Serial serial) : base(serial) { }
        public override bool InitialInnocent => true;
        public override bool IsInvulnerable => true;
        public override bool OnBeforeDeath() { Hits = HitsMax; return false; }
        public override void GenerateLoot() { }
        public override void GenerateLoot(bool spawning) { }

        public override bool TryTalk(PlayerMobile from)
        {
            if (!FrostAndEmber.Enabled || !FrostAndEmberStageThree.CanTalk(this, from))
                return false;
            from.CloseGump(typeof(FrostAndEmberCourierGump));
            from.SendGump(new FrostAndEmberCourierGump(this, from));
            return true;
        }

        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            list.Add(new CourierTalkEntry(from as PlayerMobile, this));
        }

        private sealed class CourierTalkEntry : ContextMenuEntry
        {
            private readonly PlayerMobile _player;
            private readonly FrostAndEmberCourier _actor;
            public CourierTalkEntry(PlayerMobile player, FrostAndEmberCourier actor) : base(6146, 3)
            {
                _player = player; _actor = actor;
            }
            public override void OnClick() { if (_player != null) _actor.TryTalk(_player); }
        }

        internal static bool Respond(Mobile sender, FrostAndEmberCourierGump gump, int button)
        {
            if (gump == null || gump.Answered || button != 1 || !gump.OffersChoice ||
                sender == null || !Object.ReferenceEquals(sender, gump.Listener) ||
                gump.Listener.Quests == null || gump.Listener.Quests.FrostAndEmberSocietyRoute ||
                gump.Listener.Quests.FrostAndEmberStage != FrostAndEmber.PrisonerAgreed ||
                !FrostAndEmber.Enabled || !FrostAndEmberStageThree.CanTalk(gump.Actor, gump.Listener))
                return false;

            gump.Answered = true;
            gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.MeetingPlaceNoted;
            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account, "fe.courier.recorded"));
            gump.Listener.PlaySound(0x3D);
            return true;
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            reader.ReadInt();
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberCourierGump : Gump
    {
        public readonly FrostAndEmberCourier Actor;
        public readonly PlayerMobile Listener;
        public readonly bool OffersChoice;
        public bool Answered;

        public FrostAndEmberCourierGump(FrostAndEmberCourier actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener;
            int stage = listener.Quests.FrostAndEmberStage;
            OffersChoice = !listener.Quests.FrostAndEmberSocietyRoute && stage == FrostAndEmber.PrisonerAgreed;
            string body = stage < FrostAndEmber.PrisonerAgreed || listener.Quests.FrostAndEmberSocietyRoute
                ? "fe.courier.rebuff" : stage == FrostAndEmber.PrisonerAgreed
                    ? "fe.courier.account" : "fe.courier.reminder";
            AddPage(0);
            AddBackground(0, 0, 480, 370, 9200);
            AddHtml(25, 18, 430, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.courier.title")), false, false);
            AddHtml(25, 55, 430, 245, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 307, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 308, 390, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.courier.choice")), false, false);
            }
        }

        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberCourier.Respond(sender.Mobile, this, info.ButtonID);
        }
    }
}
