using System;
using System.Collections.Generic;
using System.IO;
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
    public static class FrostAndEmberLornmere
    {
        public static readonly Point2D MemorialCentre = new Point2D(1204, 1159);
        public static readonly Point2D TravellerPost = new Point2D(1206, 1160);
        private static readonly int[] MemorialArt = { 0x0C45, 0x0C37, 0x0C37, 0x0C45, 0x0C45, 0x3205, 0x0A26, 0x0A26, 0x0A26 };
        private static readonly int[] MemorialDX = { -1, -1, 0, -1, 1, 0, 1, 0, 1 };
        private static readonly int[] MemorialDY = { -1, 0, -1, 1, -1, 0, 0, 1, 1 };

        public static void PlaceEncounter()
        {
            string directory = TileMatrixPatch.FrostAndEmberDirectory;
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(directory) ||
                !File.Exists(Path.Combine(directory, "fe-mapdifl3.mul"))) return;
            WorldLayoutSetupState.EnsureOnce("fe-lornmere-traveller-v1",
                () => World.Mobiles.Values.OfType<FrostAndEmberTraveller>().Any(m => !m.Deleted),
                () =>
                {
                    var actor = new FrostAndEmberTraveller();
                    actor.Home = Ground(TravellerPost);
                    actor.MoveToWorld(actor.Home, Map.SerpentIsland);
                    actor.Direction = Direction.West;
                });
            WorldLayoutSetupState.EnsureOnce("fe-lornmere-memorial-v1",
                () => World.Items.Values.OfType<FrostAndEmberMemorialPiece>().Any(i => !i.Deleted),
                () =>
                {
                    for (int i = 0; i < MemorialArt.Length; i++)
                    {
                        var spot = new Point2D(MemorialCentre.X + MemorialDX[i], MemorialCentre.Y + MemorialDY[i]);
                        new FrostAndEmberMemorialPiece(MemorialArt[i], i == 5).MoveToWorld(Ground(spot), Map.SerpentIsland);
                    }
                });
        }
        private static Point3D Ground(Point2D point)
        { return new Point3D(point.X, point.Y, Map.SerpentIsland.GetAverageZ(point.X, point.Y)); }

        public static bool Respond(Mobile sender, FrostAndEmberTravellerGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 ||
                !FrostAndEmber.Enabled || sender == null || !Object.ReferenceEquals(sender, gump.Listener) ||
                gump.Listener.Quests == null || gump.Listener.Quests.FrostAndEmberStage != gump.Stage ||
                gump.Listener.Quests.FrostAndEmberSocietyRoute != gump.Society ||
                !FrostAndEmberStageThree.CanTalk(gump.Actor, gump.Listener)) return false;
            if (gump.Stage != FrostAndEmber.LornmereLeadNoted &&
                gump.Stage != FrostAndEmber.WorkshopRemainsFound &&
                gump.Stage != FrostAndEmber.FoundingRecordsExamined)
                return false;
            FrostAndEmberValeStudy study = null;
            if (gump.Stage == FrostAndEmber.FoundingRecordsExamined)
            {
                if (gump.Society) return false;
                study = FrostAndEmberWorkshop.CarriedStudy(gump.Listener);
                if (study == null) return false;
            }
            gump.Answered = true;
            gump.Listener.Quests.FrostAndEmberStage = gump.Stage == FrostAndEmber.LornmereLeadNoted ?
                FrostAndEmber.TravellerMet : gump.Stage == FrostAndEmber.WorkshopRemainsFound ?
                FrostAndEmber.VanguardRevealed : FrostAndEmber.DirectorRecognised;
            if (study != null) study.Delete();
            string key = gump.Stage == FrostAndEmber.LornmereLeadNoted ? "fe.lornmere.traveller.recorded" :
                gump.Stage == FrostAndEmber.WorkshopRemainsFound ? "fe.lornmere.traveller.revealed" :
                "fe.lornmere.traveller.recognised";
            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account, key));
            gump.Listener.PlaySound(0x3D);
            return true;
        }
    }
}

namespace Server.Mobiles
{
    public class FrostAndEmberTraveller : BasePerson
    {
        [Constructable] public FrostAndEmberTraveller() : base()
        {
            Name = StringCatalog.TryResolveByKey("en", "fe.lornmere.traveller.name") ?? "a lone traveller";
            Female = false; Body = 0x190; Hue = 0x3EA;
            AI = AIType.AI_Citizen; HairItemID = 0x203B; HairHue = 0x497;
            SetStr(70); SetDex(70); SetInt(70); SetHits(70);
            AddItem(new Cloak { Hue = 0x455 });
            AddItem(new Shirt { Hue = 0x497 });
            AddItem(new LongPants { Hue = 0x455 });
            AddItem(new Boots { Hue = 0x455 });
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }
        public FrostAndEmberTraveller(Serial serial) : base(serial) { }
        public override bool InitialInnocent => true;
        public override bool IsInvulnerable => true;
        public override bool OnBeforeDeath() { Hits = HitsMax; return false; }
        public override void GenerateLoot() { }
        public override void GenerateLoot(bool spawning) { }
        public override bool TryTalk(PlayerMobile from)
        {
            if (!Server.Misc.FrostAndEmber.Enabled || !Server.Misc.FrostAndEmberStageThree.CanTalk(this, from)) return false;
            from.CloseGump(typeof(FrostAndEmberTravellerGump));
            from.SendGump(new FrostAndEmberTravellerGump(this, from));
            return true;
        }
        public override void GetContextMenuEntries(Mobile from, List<ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            list.Add(new TravellerTalkEntry(from as PlayerMobile, this));
        }
        private sealed class TravellerTalkEntry : ContextMenuEntry
        {
            private readonly PlayerMobile _player;
            private readonly FrostAndEmberTraveller _actor;
            public TravellerTalkEntry(PlayerMobile player, FrostAndEmberTraveller actor) : base(6146, 3)
            { _player = player; _actor = actor; }
            public override void OnClick() { if (_player != null) _actor.TryTalk(_player); }
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Blessed = true; CantWalk = true; FightMode = FightMode.None; }
    }
}

namespace Server.Items
{
    public class FrostAndEmberMemorialPiece : Item
    {
        private bool _inscription;
        public FrostAndEmberMemorialPiece(int art, bool inscription) : base(art)
        { Movable = false; _inscription = inscription; }
        public FrostAndEmberMemorialPiece(Serial serial) : base(serial) { }
        public override bool Decays => false;
        public override void OnDoubleClick(Mobile from)
        {
            if (_inscription && from != null && from.Map == Map && from.InRange(Location, 3) &&
                FrostAndEmberLegacyAccess.CheckEntry(from as PlayerMobile, Map, Location))
            {
                FrostAndEmberJournal.Record(from as PlayerMobile, FrostAndEmberDiscovery.Memorial);
                from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.lornmere.memorial.inscription"));
            }
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); writer.Write(_inscription); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); _inscription = reader.ReadBool(); Movable = false; }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberTravellerGump : Gump
    {
        public readonly FrostAndEmberTraveller Actor;
        public readonly PlayerMobile Listener;
        public readonly int Stage;
        public readonly bool Society;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberTravellerGump(FrostAndEmberTraveller actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener; Stage = listener.Quests.FrostAndEmberStage;
            Society = listener.Quests.FrostAndEmberSocietyRoute;
            OffersChoice = Stage == FrostAndEmber.LornmereLeadNoted || Stage == FrostAndEmber.WorkshopRemainsFound ||
                (!Society && Stage == FrostAndEmber.FoundingRecordsExamined &&
                FrostAndEmberWorkshop.CarriedStudy(listener) != null);
            string prefix = Society ? "fe.lornmere.society." : "fe.lornmere.crown.";
            string body = !Society && Stage >= FrostAndEmber.Completed ? "fe.epilogue.glenn.closing" :
                !Society && Stage == FrostAndEmber.FoundingRecordsExamined ?
                (OffersChoice ? "fe.lornmere.crown.recognition" : "fe.lornmere.crown.no.study") :
                prefix + (Stage < FrostAndEmber.LornmereLeadNoted ? "early" :
                Stage == FrostAndEmber.LornmereLeadNoted ? "meeting" :
                Stage == FrostAndEmber.WorkshopRemainsFound ? "reveal" : "reminder");
            string choice = Stage == FrostAndEmber.FoundingRecordsExamined ? "fe.lornmere.traveller.recognition.choice" :
                Stage == FrostAndEmber.WorkshopRemainsFound ? "fe.lornmere.traveller.reveal.choice" :
                "fe.lornmere.traveller.meeting.choice";
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.lornmere.traveller.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, choice)), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberLornmere.Respond(sender.Mobile, this, info.ButtonID);
        }
    }
}
