using System;
using System.IO;
using System.Linq;
using Server.Items;
using Server.Mobiles;

namespace Server.Misc
{
    // FE's Britain headquarters replaces the old music and fishing work sites.
    // Retire only the exact legacy positions after the FE map patch is enabled.
    public static class FrostAndEmberBritainOverlay
    {
        private static readonly Point3D Music = new Point3D(3026, 1081, 0);
        private static readonly Point3D Bard = new Point3D(3025, 1081, 0);
        private static readonly Point3D FisherSouth = new Point3D(3012, 1100, 0);
        private static readonly Point3D WaterSouth = new Point3D(3014, 1098, -5);
        private static readonly Point3D WaterNorth = new Point3D(3033, 1079, -5);
        private static readonly Point3D FisherNorth = new Point3D(3036, 1079, 0);
        private static readonly Point3D Pets = new Point3D(3021, 1071, 0);

        public static void RetireLegacySpots()
        {
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(TileMatrixPatch.FrostAndEmberDirectory) ||
                !File.Exists(Path.Combine(TileMatrixPatch.FrostAndEmberDirectory, "fe-mapdifl1.mul"))) return;

            RemoveWorkingSpot(Music, "music");
            RemoveWorkingSpot(Bard, "bard");
            RemoveWorkingSpot(FisherSouth, "fisherman");
            RemoveWorkingSpot(WaterSouth, "water");
            RemoveWorkingSpot(WaterNorth, "water");
            RemoveWorkingSpot(FisherNorth, "fisherman");
            foreach (var spot in World.Items.Values.OfType<MeetingPets>()
                .Where(i => !i.Deleted && i.Map == Map.Sosaria && i.Location == Pets && i.Name == "west")
                .ToList()) spot.Delete();

            RemoveItem<BardHit>(Music);
            RemoveItem<WaterHit>(WaterSouth);
            RemoveItem<WaterHit>(WaterNorth);
            RemoveWorker<TradesmanBard>(Bard);
            RemoveWorker<TrainingFishing>(FisherSouth);
            RemoveWorker<TrainingFishing>(FisherNorth);
        }

        private static void RemoveWorkingSpot(Point3D position, string name)
        {
            foreach (var spot in World.Items.Values.OfType<WorkingSpots>()
                .Where(i => !i.Deleted && i.Map == Map.Sosaria && i.Location == position && i.Name == name).ToList())
                spot.Delete();
        }

        private static void RemoveItem<T>(Point3D position) where T : Item
        {
            foreach (var item in World.Items.Values.OfType<T>()
                .Where(i => !i.Deleted && i.Map == Map.Sosaria && i.Location == position).ToList()) item.Delete();
        }

        private static void RemoveWorker<T>(Point3D position) where T : BaseCreature
        {
            foreach (var mobile in World.Mobiles.Values.OfType<T>()
                .Where(m => !m.Deleted && m.Map == Map.Sosaria && m.Location == position &&
                    m.Home == position && m.RangeHome == 0 && m.ControlMaster == null).ToList()) mobile.Delete();
        }
    }
}
