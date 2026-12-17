using System;
using System.IO;
using System.Linq;
using Server.ContextMenus;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    // First Crown and Society contacts after the wounded guide. Stage 3 is
    // reserved for the Crown's prisoner; Sallow sends Society players to 4.
    public static class FrostAndEmberStageThree
    {
        public static readonly Point3D Trapdoor = new Point3D(1814, 750, 0);
        public static readonly Point3D CellarArrival = new Point3D(6889, 3494, 0);
        public static readonly Point3D Ladder = new Point3D(6886, 3492, 0);
        public static readonly Point3D TentArrival = new Point3D(1814, 752, 0);
        public static readonly Point3D SallowPosition = new Point3D(6892, 3493, 0);

        public static void PlaceEncounters()
        {
            string directory = TileMatrixPatch.FrostAndEmberDirectory;
            if (String.IsNullOrEmpty(directory) ||
                !File.Exists(Path.Combine(directory, "fe-mapdifl1.mul")) ||
                !File.Exists(Path.Combine(directory, "fe-stadifl1.mul")))
                return;

            // Some worlds have the legacy king spawner and others only have saved
            // mobiles. Keep the stage-three contact available in either case.
            if (!World.Mobiles.Values.OfType<EpicCharacter>().Any(m => !m.Deleted &&
                m.Map == Map.Sosaria && m.X == 2990 && m.Y == 902))
            {
                var british = new EpicCharacter();
                british.MoveToWorld(new Point3D(2990, 902, 0), Map.Sosaria);
                british.OnAfterSpawn();
            }

            if (!World.Mobiles.Values.OfType<CorwinSallow>().Any(m => !m.Deleted))
            {
                var sallow = new CorwinSallow();
                sallow.Home = SallowPosition;
                sallow.MoveToWorld(SallowPosition, Map.Sosaria);
                sallow.Direction = Direction.West;
            }
            if (!World.Items.Values.OfType<SallowTrapDoor>().Any(i => !i.Deleted))
                new SallowTrapDoor().MoveToWorld(Trapdoor, Map.Sosaria);
            if (!World.Items.Values.OfType<SallowCellarLadder>().Any(i => !i.Deleted))
                new SallowCellarLadder().MoveToWorld(Ladder, Map.Sosaria);
        }

        public static bool IsLordBritish(EpicCharacter actor)
        {
            return FrostAndEmber.Enabled && actor != null && !actor.Deleted &&
                actor.Name == "Lord British" && actor.Map == Map.Sosaria;
        }

        public static bool QuestTalkApplies(EpicCharacter actor, PlayerMobile player)
        {
            return IsLordBritish(actor) && player != null && !player.Deleted &&
                player.Quests != null && !player.Quests.FrostAndEmberSocietyRoute &&
                (player.Quests.FrostAndEmberStage == FrostAndEmber.GuideAccountHeard ||
                 player.Quests.FrostAndEmberStage == FrostAndEmber.PrisonerAgreed);
        }

        public static bool CanTalk(Mobile actor, PlayerMobile player)
        {
            return actor != null && !actor.Deleted && actor.Alive && player != null &&
                !player.Deleted && player.Alive && actor.Map == player.Map &&
                player.InRange(actor, 3) && Math.Abs(player.Z - actor.Z) <= 12 &&
                !FrostAndEmberLegacyAccess.Blocks(player, actor.Map, actor.Location) &&
                player.CanSee(actor) && player.InLOS(actor);
        }

        public static bool OpenBritish(EpicCharacter actor, PlayerMobile player)
        {
            if (!QuestTalkApplies(actor, player) || !CanTalk(actor, player))
                return false;
            player.CloseGump(typeof(FrostAndEmberContactGump));
            player.SendGump(new FrostAndEmberContactGump(actor, player));
            return true;
        }

        public static bool Respond(Mobile sender, FrostAndEmberContactGump gump, int button)
        {
            if (gump == null || gump.Answered || sender == null ||
                !Object.ReferenceEquals(sender, gump.Listener) ||
                gump.Listener.Quests == null ||
                gump.Listener.Quests.FrostAndEmberStage != gump.Stage ||
                !CanTalk(gump.Actor, gump.Listener))
                return false;

            var british = gump.Actor as EpicCharacter;
            var sallow = gump.Actor as CorwinSallow;
            if (british != null && !QuestTalkApplies(british, gump.Listener))
                return false;
            if (sallow != null && (!FrostAndEmber.Enabled ||
                !gump.Listener.Quests.FrostAndEmberSocietyRoute))
                return false;

            if (button == 2 && british != null)
            {
                gump.Answered = true;
                new EpicCharacter.SpeechGumpEntry(gump.Listener, british).OnClick();
                return true;
            }
            if ((button != 1 && !(button == 2 && sallow != null &&
                gump.Stage == FrostAndEmber.VanguardRevealed)) || !gump.OffersChoice)
                return false;

            gump.Answered = true;
            if (british != null && gump.Stage == FrostAndEmber.GuideAccountHeard)
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.PrisonerAgreed;
            else if (sallow != null && gump.Stage == FrostAndEmber.GuideAccountHeard)
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.MeetingPlaceNoted;
            else if (sallow != null && gump.Stage == FrostAndEmber.FreightEntryCopied)
            {
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.CouncilAudienceHeld;
                gump.Listener.AddToBackpack(new Gold(1000));
            }
            else if (sallow != null && gump.Stage == FrostAndEmber.CouncilAudienceHeld)
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.LornmereLeadNoted;
            else if (sallow != null && gump.Stage == FrostAndEmber.VanguardRevealed)
            {
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.MeridianFolioCopied;
                gump.Listener.Quests.FrostAndEmberSocietyNamedGlenn = button == 1;
                if (button == 1) gump.Listener.AddToBackpack(new Gold(500));
            }
            else
                return false;

            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account,
                british != null ? "fe.british.recorded" :
                gump.Stage == FrostAndEmber.FreightEntryCopied ? "fe.sallow.paid" :
                gump.Stage == FrostAndEmber.CouncilAudienceHeld ? "fe.sallow.lornmere.recorded" :
                gump.Stage == FrostAndEmber.VanguardRevealed ?
                    (button == 1 ? "fe.sallow.glenn.named" : "fe.sallow.glenn.withheld") : "fe.sallow.recorded"));
            gump.Listener.PlaySound(0x3D);
            return true;
        }
    }
}

namespace Server.Mobiles
{
    public sealed class FrostAndEmberBritishTalkEntry : ContextMenuEntry
    {
        private readonly PlayerMobile _player;
        private readonly EpicCharacter _actor;
        public FrostAndEmberBritishTalkEntry(PlayerMobile player, EpicCharacter actor) : base(6146, 3)
        {
            _player = player; _actor = actor;
        }
        public override void OnClick() { if (_player != null) _actor.TryTalk(_player); }
    }

    public class CorwinSallow : BasePerson
    {
        [Constructable]
        public CorwinSallow() : base()
        {
            Name = StringCatalog.TryResolveByKey("en", "fe.sallow.actor.name") ?? "a quiet man";
            Female = false; Body = 0x190; Hue = 0x83EA;
            AI = AIType.AI_Citizen;
            SetStr(60); SetDex(60); SetInt(80); SetHits(60);
            HairItemID = 0x203B; HairHue = 0x47A;
            FacialHairItemID = 0x203F; FacialHairHue = 0x47A;
            AddItem(new FancyShirt() { Hue = 0x455 });
            AddItem(new Doublet() { Hue = 0x73C });
            AddItem(new LongPants() { Hue = 0x455 });
            AddItem(new Boots() { Hue = 0x455 });
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }

        public CorwinSallow(Serial serial) : base(serial) { }
        public override bool InitialInnocent { get { return true; } }
        public override bool IsInvulnerable { get { return true; } }
        public override bool OnBeforeDeath() { Hits = HitsMax; return false; }
        public override void GenerateLoot() { }
        public override void GenerateLoot(bool spawning) { }

        public override bool TryTalk(PlayerMobile from)
        {
            if (!Server.Misc.FrostAndEmber.Enabled || !Server.Misc.FrostAndEmberStageThree.CanTalk(this, from))
                return false;
            from.CloseGump(typeof(Server.Gumps.FrostAndEmberContactGump));
            from.SendGump(new Server.Gumps.FrostAndEmberContactGump(this, from));
            return true;
        }

        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            list.Add(new SallowTalkEntry(from as PlayerMobile, this));
        }

        private sealed class SallowTalkEntry : ContextMenuEntry
        {
            private readonly PlayerMobile _player;
            private readonly CorwinSallow _actor;
            public SallowTalkEntry(PlayerMobile player, CorwinSallow actor) : base(6146, 3)
            {
                _player = player; _actor = actor;
            }
            public override void OnClick() { if (_player != null) _actor.TryTalk(_player); }
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}

namespace Server.Items
{
    public class SallowTrapDoor : Item
    {
        [Constructable]
        public SallowTrapDoor() : base(0x2C1) { Movable = false; }
        public SallowTrapDoor(Serial serial) : base(serial) { }
        public override bool Decays { get { return false; } }
        public override void OnDoubleClick(Mobile from)
        {
            if (from != null && from.Map == Map && from.InRange(GetWorldLocation(), 1) &&
                FrostAndEmberLegacyAccess.CheckEntry(from as PlayerMobile, Map.Sosaria, FrostAndEmberStageThree.CellarArrival))
                OnMoveOver(from);
        }
        public override bool OnMoveOver(Mobile from)
        {
            var player = from as PlayerMobile;
            if (player == null || player.Quests == null || !player.Quests.FrostAndEmberSocietyRoute)
                return true;

            int stage = player.Quests.FrostAndEmberStage;
            bool receivesNote = stage == FrostAndEmber.JarthisDefeated;
            bool entersCellar = FrostAndEmber.Enabled && player.Alive &&
                stage >= FrostAndEmber.GuideAccountHeard && stage <= 24;
            if (!receivesNote && !entersCellar)
                return true;

            // The camp is public. A legacy player can walk past the trapdoor without
            // being moved to the cellar or receiving the epilogue note.
            if (!FrostAndEmberLegacyAccess.CheckEntry(player, Map.Sosaria, FrostAndEmberStageThree.CellarArrival))
                return true;

            if (receivesNote)
            {
                Server.Misc.FrostAndEmberEpilogue.GiveSallowNote(player);
                return false;
            }

            BaseCreature.TeleportPets(player, FrostAndEmberStageThree.CellarArrival, Map.Sosaria);
            player.MoveToWorld(FrostAndEmberStageThree.CellarArrival, Map.Sosaria);
            player.PlaySound(0xEA);
            return false;
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }

    public class SallowCellarLadder : Item
    {
        [Constructable]
        public SallowCellarLadder() : base(0x8A0) { Movable = false; Visible = false; }
        public SallowCellarLadder(Serial serial) : base(serial) { }
        public override bool Decays { get { return false; } }
        public override bool OnMoveOver(Mobile from)
        {
            if (from == null || !from.Player) return true;
            BaseCreature.TeleportPets(from, FrostAndEmberStageThree.TentArrival, Map.Sosaria);
            from.MoveToWorld(FrostAndEmberStageThree.TentArrival, Map.Sosaria);
            from.PlaySound(0xEA);
            return false;
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Movable = false; Visible = false; }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberContactGump : Gump
    {
        public readonly Mobile Actor;
        public readonly PlayerMobile Listener;
        public readonly int Stage;
        public readonly bool OffersChoice;
        public bool Answered;

        public FrostAndEmberContactGump(Mobile actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener;
            Stage = listener.Quests.FrostAndEmberStage;
            bool british = actor is EpicCharacter;
            bool society = listener.Quests.FrostAndEmberSocietyRoute;
            OffersChoice = (Stage == FrostAndEmber.GuideAccountHeard && (british ? !society : society)) ||
                (!british && society && (Stage == FrostAndEmber.FreightEntryCopied ||
                Stage == FrostAndEmber.CouncilAudienceHeld || Stage == FrostAndEmber.VanguardRevealed));
            string title = british ? "fe.british.title" : (society && Stage > FrostAndEmber.GuideAccountHeard ? "fe.sallow.name" : "fe.sallow.title");
            string body = british ? (Stage == FrostAndEmber.GuideAccountHeard ? "fe.british.report" : "fe.british.reminder") :
                !society ? "fe.sallow.closed" : (Stage == FrostAndEmber.GuideAccountHeard ? "fe.sallow.hire" :
                Stage == FrostAndEmber.FreightEntryCopied ? "fe.sallow.report" :
                Stage == FrostAndEmber.CouncilAudienceHeld ? "fe.sallow.lornmere" :
                Stage == FrostAndEmber.VanguardRevealed ? "fe.sallow.glenn.report" : "fe.sallow.reminder");
            AddPage(0);
            AddBackground(0, 0, 480, 370, 9200);
            AddHtml(25, 18, 430, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, title)), false, false);
            AddHtml(25, 55, 430, 245, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 307, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 308, 390, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                    british ? "fe.british.choice" : Stage == FrostAndEmber.FreightEntryCopied ?
                    "fe.sallow.payment.choice" : Stage == FrostAndEmber.CouncilAudienceHeld ?
                    "fe.sallow.lornmere.choice" : Stage == FrostAndEmber.VanguardRevealed ?
                    "fe.sallow.glenn.name.choice" : "fe.sallow.choice")), false, false);
            }
            if (!british && society && Stage == FrostAndEmber.VanguardRevealed)
            {
                AddButton(25, 338, 4005, 4007, 2, GumpButtonType.Reply, 0);
                AddHtml(65, 339, 390, 28, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                    "fe.sallow.glenn.withhold.choice")), false, false);
            }
            if (british)
            {
                AddButton(25, 338, 4005, 4007, 2, GumpButtonType.Reply, 0);
                AddHtml(65, 339, 390, 28, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                    "fe.british.other")), false, false);
            }
        }

        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender == null || info == null) return;
            FrostAndEmberStageThree.Respond(sender.Mobile, this, info.ButtonID);
        }
    }
}
