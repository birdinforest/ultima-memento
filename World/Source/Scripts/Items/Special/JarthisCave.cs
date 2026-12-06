using System;
using System.Linq;
using Server.Items;
using Server.Localization;
using Server.Mobiles;

namespace Server.Misc
{
    public static class JarthisCave
    {
        public static readonly Rectangle2D ExteriorEntranceArea = new Rectangle2D(new Point2D(957, 2640), new Point2D(978, 2661));
        public static readonly Rectangle2D ExcavationArea = new Rectangle2D(new Point2D(7010, 3465), new Point2D(7065, 3520));

        public static void PlacePassages()
        {
            WorldLayoutSetupState.EnsureOnce("jarthis-expedition-cave",
                () => World.Items.Values.OfType<JarthisCavePassage>().Any(i => !i.Deleted), () =>
                {
                    Passage(new Point3D(967, 2650, 0), new Point3D(7044, 3508, 0));
                    Passage(new Point3D(967, 2651, 0), new Point3D(7044, 3508, 0));
                    Passage(new Point3D(7044, 3510, 0), new Point3D(970, 2650, 0));
                    Passage(new Point3D(7045, 3510, 0), new Point3D(970, 2650, 0));
                });
        }

        private static void Passage(Point3D from, Point3D to)
        {
            new JarthisCavePassage(to).MoveToWorld(from, Map.Sosaria);
        }

        public static bool MayUse(JarthisCavePassage passage, Mobile mobile)
        {
            if (passage == null || passage.Deleted || passage.Parent != null || passage.Map != Map.Sosaria ||
                !ExteriorEntranceArea.Contains(passage.Location) || !ExcavationArea.Contains(passage.Destination))
                return true;
            return CanEnter(mobile);
        }

        public static bool MayUse(Teleporter teleporter, Mobile mobile)
        {
            if (mobile == null || !(mobile is PlayerMobile) || teleporter == null || teleporter.Deleted ||
                teleporter.Parent != null || teleporter.Map != Map.Sosaria ||
                !ExteriorEntranceArea.Contains(teleporter.Location) || !ExcavationArea.Contains(teleporter.PointDest))
                return true;
            if (teleporter.MapDest != null && teleporter.MapDest != Map.Internal && teleporter.MapDest != Map.Sosaria)
                return true;
            return CanEnter(mobile);
        }

        private static bool CanEnter(Mobile mobile)
        {
            if (mobile == null || mobile.Deleted) return false;
            var player = mobile as PlayerMobile;
            if (FrostAndEmberLegacyAccess.NeedsMapAccess(player, Map.Sosaria)) return false;
            if (mobile.AccessLevel >= AccessLevel.GameMaster) return true;
            return player == null || (player.Quests != null &&
                player.Quests.FrostAndEmberStage >= FrostAndEmber.ForemanDirected);
        }

        public static void Deny(Mobile mobile)
        {
            if (FrostAndEmberLegacyAccess.NeedsMapAccess(mobile as PlayerMobile, Map.Sosaria))
                FrostAndEmberLegacyAccess.SendExcavationUpdate(mobile);
            else if (mobile != null)
                mobile.SendMessage(StringCatalog.ResolveByKey(mobile.Account, "fe.excavation.entry.denied"));
        }
    }
}

namespace Server.Items
{
    public class JarthisCavePassage : Item
    {
        public Point3D Destination { get; private set; }

        public JarthisCavePassage(Point3D destination) : base(0x1BC3)
        {
            Name = StringCatalog.TryResolveByKey("en", "fe.excavation.passage.name") ?? "a cave passage";
            Movable = false;
            Visible = false;
            Destination = destination;
        }

        public JarthisCavePassage(Serial serial) : base(serial) { }

        public override bool OnMoveOver(Mobile mobile)
        {
            if (mobile == null || !mobile.Player) return true;
            if (!Server.Misc.JarthisCave.MayUse(this, mobile))
            {
                Server.Misc.JarthisCave.Deny(mobile);
                return false;
            }
            Timer.DelayCall(TimeSpan.Zero, () =>
            {
                if (Deleted || mobile.Deleted || mobile.Map != Map || !mobile.InRange(Location, 1)) return;
                if (!Server.Misc.JarthisCave.MayUse(this, mobile))
                {
                    Server.Misc.JarthisCave.Deny(mobile);
                    return;
                }
                mobile.MoveToWorld(Destination, Map.Sosaria);
            });
            return false;
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            writer.Write(0);
            writer.Write(Destination);
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            reader.ReadInt();
            Destination = reader.ReadPoint3D();
        }
    }
}
