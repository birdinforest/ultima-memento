using Server.Spells;

namespace Server.Misc
{
    // Magical travel must not bypass per-character quest entrances.
    public static class FrostAndEmberTravel
    {
        public enum Area { None, Excavation, Council, Works, CoastalApproach, SallowCellar }
        private static readonly Rectangle2D Approach = new Rectangle2D(7104, 3648, 8, 9);
        private static readonly Rectangle2D Cellar = new Rectangle2D(6885, 3491, 10, 8);

        public static Area AreaAt(Map map, Point3D point)
        {
            if (!FrostAndEmber.Enabled || map != Map.Sosaria) return Area.None;
            if (JarthisCave.ExcavationArea.Contains(point)) return Area.Excavation;
            if (FrostAndEmberCouncil.InCouncilComplex(point)) return Area.Council;
            if (FrostAndEmberCoast.InWorks(map, point)) return Area.Works;
            if (Approach.Contains(point)) return Area.CoastalApproach;
            if (Cellar.Contains(point)) return Area.SallowCellar;
            return Area.None;
        }
        public static bool IsRestricted(Map map, Point3D point)
        { return AreaAt(map, point) != Area.None; }
        public static bool Blocks(Mobile caster, Map map, Point3D destination, TravelCheckType type)
        {
            if (type != TravelCheckType.RecallTo && type != TravelCheckType.GateTo &&
                type != TravelCheckType.TeleportTo && type != TravelCheckType.Mark) return false;
            if (FrostAndEmberLegacyAccess.Blocks(caster as Server.Mobiles.PlayerMobile, map, destination))
                return true;

            Area area = AreaAt(map, destination);
            if (area == Area.None || caster != null && caster.AccessLevel >= AccessLevel.GameMaster) return false;
            return type != TravelCheckType.TeleportTo || caster == null || caster.Map != map ||
                AreaAt(caster.Map, caster.Location) != area;
        }
        public static bool MayUseLink(Mobile traveller, Map destinationMap, Point3D destination)
        {
            if (!FrostAndEmber.Enabled || !(traveller is Server.Mobiles.PlayerMobile)) return true;
            if (!FrostAndEmberLegacyAccess.CheckEntry((Server.Mobiles.PlayerMobile)traveller, destinationMap, destination))
                return false;
            if (traveller.AccessLevel >= AccessLevel.GameMaster) return true;
            Area area = AreaAt(destinationMap, destination);
            if (area == Area.None) return true;
            if (area == Area.Council && FrostAndEmberCouncil.InResearchAnnex(destination) &&
                !(traveller.Map == destinationMap && FrostAndEmberCouncil.InResearchAnnex(traveller.Location)) &&
                !FrostAndEmberCouncil.MayEnterWorkshop(traveller)) return false;
            // Existing physical links within a room, and exits from it, remain usable.
            if (traveller.Map == destinationMap && AreaAt(traveller.Map, traveller.Location) == area) return true;
            if (area == Area.Excavation)
                return traveller is Server.Mobiles.PlayerMobile &&
                    ((Server.Mobiles.PlayerMobile)traveller).Quests != null &&
                    ((Server.Mobiles.PlayerMobile)traveller).Quests.FrostAndEmberStage >= FrostAndEmber.ForemanDirected;
            if (area == Area.Council)
                return FrostAndEmberCouncil.InResearchAnnex(destination) ?
                    FrostAndEmberCouncil.MayEnterWorkshop(traveller) : FrostAndEmberCouncil.MayEnter(traveller);
            // Works must be entered through the coastal cave's physical door.
            return false;
        }
    }
}
