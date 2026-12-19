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
    // The Crown's ledger report and audience are private to each character.
    public static class FrostAndEmberCouncil
    {
        public static readonly Point3D EliraPost = FrostAndEmberBritainOverlay.HeadquartersPoint(3016, 1074, 45);
        public static readonly Point3D ValePost = new Point3D(7045, 3660, 0);
        public static readonly Point3D CouncilDoorPost = new Point3D(6976, 3648, 0);
        public static readonly Point3D CouncilArrival = new Point3D(7051, 3665, 0);
        public static readonly Point3D CouncilExitPost = new Point3D(7052, 3665, 0);
        public static readonly Point3D CouncilReturn = new Point3D(6977, 3648, 0);
        public static readonly Point3D StoreroomArrival = new Point3D(6978, 3655, 0);
        public static readonly Point3D HqReturn = FrostAndEmberBritainOverlay.HeadquartersPoint(3021, 1081, 45);

        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled) return;
            string directory = TileMatrixPatch.FrostAndEmberDirectory;
            if (String.IsNullOrEmpty(directory) ||
                !File.Exists(Path.Combine(directory, "fe-mapdifl1.mul"))) return;
            WorldLayoutSetupState.EnsureOnce("fe-council-vale-v1",
                () => World.Mobiles.Values.OfType<FrostAndEmberVale>().Any(m => !m.Deleted),
                () => Place(new FrostAndEmberVale(), ValePost, Direction.South));
            WorldLayoutSetupState.EnsureOnce("fe-council-entry-v1",
                () => World.Items.Values.OfType<FrostAndEmberCouncilDoor>().Any(i => !i.Deleted && i.Entry),
                () => new FrostAndEmberCouncilDoor(true).MoveToWorld(CouncilDoorPost, Map.Sosaria));
            WorldLayoutSetupState.EnsureOnce("fe-council-exit-v1",
                () => World.Items.Values.OfType<FrostAndEmberCouncilDoor>().Any(i => !i.Deleted && !i.Entry),
                () => new FrostAndEmberCouncilDoor(false).MoveToWorld(CouncilExitPost, Map.Sosaria));
            if (!FrostAndEmberBritainOverlay.HeadquartersLoaded) return;

            Point3D originalPost = new Point3D(3016, 1074, 45);
            Point3D previousWestPost = FrostAndEmberBritainOverlay.FirstWestPoint(3016, 1074, 45);
            WorldLayoutSetupState.EnsureOnce("fe-council-elira-west-v2",
                () => World.Mobiles.Values.OfType<FrostAndEmberElira>().Any(m => IsAtPost(m, EliraPost)),
                () =>
                {
                    var elira = World.Mobiles.Values.OfType<FrostAndEmberElira>().FirstOrDefault(m =>
                        IsAtPost(m, originalPost) || IsAtPost(m, previousWestPost));
                    Place(elira ?? new FrostAndEmberElira(), EliraPost, Direction.East);
                });
            PlaceHeadquartersStair(3026, 1081, 65);
            PlaceHeadquartersStair(3026, 1082, 65);
            PlaceStair(new Point3D(6977, 3655, 0), HqReturn);
            PlaceStair(new Point3D(6977, 3656, 0), HqReturn);
        }

        private static bool IsAtPost(FrostAndEmberElira elira, Point3D post)
        {
            return !elira.Deleted && elira.Map == Map.Sosaria && (elira.Location == post || elira.Home == post);
        }

        private static void PlaceHeadquartersStair(int x, int y, int z)
        {
            PlaceStair(FrostAndEmberBritainOverlay.HeadquartersPoint(x, y, z), StoreroomArrival,
                FrostAndEmberBritainOverlay.FirstWestPoint(x, y, z), new Point3D(x, y, z));
        }

        private static void PlaceStair(Point3D source, Point3D target, params Point3D[] previousSources)
        {
            var stairs = World.Items.Values.OfType<FrostAndEmberCouncilStair>().Where(t =>
                !t.Deleted && t.Parent == null && t.Map == Map.Sosaria &&
                (t.Location == source || previousSources.Contains(t.Location))).ToList();
            var stair = stairs.FirstOrDefault(t => t.Location == source) ?? stairs.FirstOrDefault()
                ?? new FrostAndEmberCouncilStair(target);
            stair.PointDest = target;
            if (stair.Map != Map.Sosaria || stair.Location != source)
                stair.MoveToWorld(source, Map.Sosaria);
            foreach (var duplicate in stairs.Where(t => t != stair))
                duplicate.Delete();
        }

        private static void Place(BaseCreature actor, Point3D point, Direction facing)
        {
            actor.Home = point;
            actor.MoveToWorld(point, Map.Sosaria);
            actor.Direction = facing;
        }

        public static bool MayEnter(Mobile mobile)
        {
            if (mobile == null || mobile.Deleted) return false;
            if (mobile.AccessLevel >= AccessLevel.GameMaster) return true;
            var player = mobile as PlayerMobile;
            return player == null || (player.Quests != null &&
                !player.Quests.FrostAndEmberSocietyRoute &&
                player.Quests.FrostAndEmberStage >= FrostAndEmber.CouncilAudienceInvited);
        }

        public static bool HiddenFrom(PlayerMobile viewer, Mobile actor)
        {
            return FrostAndEmber.Enabled && actor is FrostAndEmberVale && viewer != null &&
                viewer.AccessLevel == AccessLevel.Player && viewer.Quests != null &&
                !viewer.Quests.FrostAndEmberSocietyRoute &&
                viewer.Quests.FrostAndEmberStage >= FrostAndEmber.DirectorRecognised;
        }

        public static bool MayUse(Teleporter teleporter, Mobile mobile)
        {
            if (mobile == null || !(mobile is PlayerMobile) || teleporter == null || teleporter.Deleted ||
                teleporter.Parent != null) return true;
            Map destination = teleporter.MapDest;
            if (destination == null || destination == Map.Internal) destination = mobile.Map;
            Point3D target = teleporter.PointDest;
            if (target == Point3D.Zero) target = mobile.Location;
            bool inside = mobile.Map == Map.Sosaria && InCouncilComplex(mobile.Location);
            if (destination == Map.Sosaria && InResearchAnnex(target) &&
                !(mobile.Map == Map.Sosaria && InResearchAnnex(mobile.Location)) &&
                !MayEnterWorkshop(mobile)) return false;
            return destination != Map.Sosaria || !InCouncilComplex(target) || inside || MayEnter(mobile);
        }

        public static bool MayEnterWorkshop(Mobile mobile)
        {
            if (!MayEnter(mobile)) return false;
            var player = mobile as PlayerMobile;
            return player == null || player.AccessLevel >= AccessLevel.GameMaster ||
                player.Quests.FrostAndEmberStage >= FrostAndEmber.CouncilAudienceHeld;
        }

        public static bool InResearchAnnex(Point3D point)
        { return point.X >= 7040 && point.X <= 7073 && point.Y >= 3576 && point.Y <= 3603; }

        public static bool InCouncilComplex(Point3D point)
        {
            return point.X >= 6976 && point.X <= 6985 && point.Y >= 3644 && point.Y <= 3657 ||
                point.X >= 7040 && point.X <= 7052 && point.Y >= 3648 && point.Y <= 3669 ||
                InResearchAnnex(point);
        }

        public static void Deny(Mobile mobile)
        {
            if (mobile != null)
                mobile.SendMessage(StringCatalog.ResolveByKey(mobile.Account, "fe.council.entry.denied"));
        }

        public static bool Respond(Mobile sender, FrostAndEmberCouncilGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 ||
                !FrostAndEmber.Enabled || sender == null || !Object.ReferenceEquals(sender, gump.Listener) ||
                gump.Listener.Quests == null || gump.Listener.Quests.FrostAndEmberSocietyRoute ||
                gump.Listener.Quests.FrostAndEmberStage != gump.Stage ||
                !FrostAndEmberStageThree.CanTalk(gump.Actor, gump.Listener)) return false;
            int next;
            string notice;
            if (gump.Actor is FrostAndEmberElira && gump.Stage == FrostAndEmber.FreightEntryCopied)
            {
                next = FrostAndEmber.CouncilAudienceInvited;
                notice = "fe.council.elira.recorded";
            }
            else if (gump.Actor is FrostAndEmberElira && gump.Stage == FrostAndEmber.VanguardRevealed)
            {
                next = FrostAndEmber.FoundingAccountHeard;
                notice = "fe.council.elira.founding.recorded";
            }
            else if (gump.Actor is FrostAndEmberVale && gump.Stage == FrostAndEmber.CouncilAudienceInvited)
            {
                next = FrostAndEmber.CouncilAudienceHeld;
                notice = "fe.council.vale.recorded";
            }
            else return false;
            gump.Answered = true;
            gump.Listener.Quests.FrostAndEmberStage = next;
            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account, notice));
            gump.Listener.PlaySound(0x3D);
            return true;
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberCouncilStair : Teleporter
    {
        public FrostAndEmberCouncilStair(Point3D target) : base(target, Map.Sosaria)
        { Movable = false; Visible = false; }
        public FrostAndEmberCouncilStair(Serial serial) : base(serial) { }
        public override bool OnMoveOver(Mobile mobile)
        {
            if (Math.Abs(mobile.Z - Z) > 6) return true;
            return base.OnMoveOver(mobile);
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Movable = false; Visible = false; }
    }

    public class FrostAndEmberCouncilDoor : Item
    {
        public bool Entry { get; private set; }
        public FrostAndEmberCouncilDoor(bool entry) : base(0x1BC3)
        { Entry = entry; Movable = false; Visible = false; }
        public FrostAndEmberCouncilDoor(Serial serial) : base(serial) { }
        public override bool Decays => false;
        public override void OnDoubleClick(Mobile from)
        {
            if (from != null && from.Alive && from.Map == Map && from.InRange(Location, 2) &&
                Math.Abs(from.Z - Z) <= 6) OnMoveOver(from);
        }
        public override bool OnMoveOver(Mobile mobile)
        {
            if (mobile == null || !(mobile is PlayerMobile)) return true;
            if (!mobile.Alive || Math.Abs(mobile.Z - Z) > 6) return true;
            Point3D target = Entry ? FrostAndEmberCouncil.CouncilArrival : FrostAndEmberCouncil.CouncilReturn;
            if (!FrostAndEmberLegacyAccess.CheckEntry((PlayerMobile)mobile, Map.Sosaria, target))
                return false;
            if (Entry && !Server.Misc.FrostAndEmberCouncil.MayEnter(mobile))
            {
                Server.Misc.FrostAndEmberCouncil.Deny(mobile);
                return false;
            }
            Timer.DelayCall(TimeSpan.Zero, () =>
            {
                if (mobile.Deleted || !mobile.Alive || mobile.Map != Map.Sosaria ||
                    !mobile.InRange(Location, 2) || Math.Abs(mobile.Z - Z) > 6) return;
                if (Entry && !Server.Misc.FrostAndEmberCouncil.MayEnter(mobile)) return;
                if (!FrostAndEmberLegacyAccess.CheckEntry((PlayerMobile)mobile, Map.Sosaria, target)) return;
                BaseCreature.TeleportPets(mobile, target, Map.Sosaria);
                mobile.MoveToWorld(target, Map.Sosaria);
                mobile.PlaySound(0xEA);
            });
            return false;
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); writer.Write(Entry); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Entry = reader.ReadBool(); Movable = false; Visible = false; }
    }
}

namespace Server.Mobiles
{
    public abstract class FrostAndEmberCouncilActor : BasePerson
    {
        protected FrostAndEmberCouncilActor(string nameKey, bool female) : base()
        {
            Name = StringCatalog.TryResolveByKey("en", nameKey) ?? nameKey;
            Female = female; Body = female ? 0x191 : 0x190; Hue = 0x3EA;
            AI = AIType.AI_Citizen; HairItemID = female ? 0x203C : 0x203B; HairHue = 0x474;
            SetStr(60); SetDex(60); SetInt(80); SetHits(60);
            AddItem(new FancyShirt { Hue = 0x47E });
            AddItem(new LongPants { Hue = 0x388 });
            AddItem(new Boots { Hue = 0x45D });
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }
        public FrostAndEmberCouncilActor(Serial serial) : base(serial) { }
        public override bool InitialInnocent => true;
        public override bool IsInvulnerable => true;
        public override bool OnBeforeDeath() { Hits = HitsMax; return false; }
        public override void GenerateLoot() { }
        public override void GenerateLoot(bool spawning) { }
        public override bool TryTalk(PlayerMobile from)
        {
            if (!Server.Misc.FrostAndEmber.Enabled || !Server.Misc.FrostAndEmberStageThree.CanTalk(this, from)) return false;
            from.CloseGump(typeof(FrostAndEmberCouncilGump));
            from.SendGump(new FrostAndEmberCouncilGump(this, from));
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
            private readonly FrostAndEmberCouncilActor _actor;
            public TalkEntry(PlayerMobile player, FrostAndEmberCouncilActor actor) : base(6146, 3)
            { _player = player; _actor = actor; }
            public override void OnClick() { if (_player != null) _actor.TryTalk(_player); }
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Blessed = true; CantWalk = true; FightMode = FightMode.None; }
    }

    public class FrostAndEmberElira : FrostAndEmberCouncilActor
    {
        [Constructable] public FrostAndEmberElira() : base("fe.council.elira.name", true)
        { AddItem(new Cloak { Hue = 0x59B }); }
        public FrostAndEmberElira(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); }
    }

    public class FrostAndEmberVale : FrostAndEmberCouncilActor
    {
        [Constructable] public FrostAndEmberVale() : base("fe.council.vale.name", false)
        { FacialHairItemID = 0x204B; FacialHairHue = 0x497; AddItem(new BodySash { Hue = 0x482 }); }
        public FrostAndEmberVale(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberCouncilGump : Gump
    {
        public readonly FrostAndEmberCouncilActor Actor;
        public readonly PlayerMobile Listener;
        public readonly int Stage;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberCouncilGump(FrostAndEmberCouncilActor actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener; Stage = listener.Quests.FrostAndEmberStage;
            bool elira = actor is FrostAndEmberElira;
            OffersChoice = !listener.Quests.FrostAndEmberSocietyRoute &&
                (elira ? Stage == FrostAndEmber.FreightEntryCopied || Stage == FrostAndEmber.VanguardRevealed :
                Stage == FrostAndEmber.CouncilAudienceInvited);
            string prefix = elira ? "fe.council.elira." : "fe.council.vale.";
            string body = elira && Stage >= FrostAndEmber.Completed && !listener.Quests.FrostAndEmberSocietyRoute ?
                "fe.epilogue.elira.closing" : elira && Stage >= FrostAndEmber.VanguardRevealed &&
                !listener.Quests.FrostAndEmberSocietyRoute ?
                (Stage == FrostAndEmber.VanguardRevealed ? "fe.council.elira.founding" :
                "fe.council.elira.founding.reminder") : prefix + (listener.Quests.FrostAndEmberSocietyRoute ||
                Stage < (elira ? FrostAndEmber.FreightEntryCopied : FrostAndEmber.CouncilAudienceInvited) ?
                "early" : OffersChoice ? "account" : "reminder");
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, prefix + "name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                    elira && Stage == FrostAndEmber.VanguardRevealed ? "fe.council.elira.founding.choice" :
                    prefix + "choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberCouncil.Respond(sender.Mobile, this, info.ButtonID);
        }
    }
}
