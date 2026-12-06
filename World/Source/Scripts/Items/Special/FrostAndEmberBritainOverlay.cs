using System;
using System.Linq;
using Server.Items;
using Server.Localization;
using Server.Mobiles;

namespace Server.Misc
{
    public static class FrostAndEmberBritainOverlay
    {
        private static readonly Point3D WestPetPost = new Point3D(3021, 1071, 0);
        private static readonly Point3D[][] PairedDoorPosts =
        {
            new[] { HeadquartersPoint(3032, 1079, 5), HeadquartersPoint(3032, 1078, 5) },
            new[] { HeadquartersPoint(3012, 1082, 5), HeadquartersPoint(3012, 1081, 5) },
            new[] { HeadquartersPoint(3027, 1073, 45), HeadquartersPoint(3027, 1072, 45) }
        };
        private static readonly Point3D SingleDoorPost = HeadquartersPoint(3027, 1084, 45);

        public static Point3D HeadquartersPoint(int x, int y, int z)
        {
            return new Point3D(x - 137, y - 19, z);
        }

        public static bool HeadquartersLoaded
        {
            get
            {
                if (!FrostAndEmber.Enabled) return false;
                Point3D office = HeadquartersPoint(3016, 1074, 45);
                return Map.Sosaria.Tiles.GetStaticTiles(office.X, office.Y)
                    .Any(t => t.ID == 10629 && t.Z == office.Z);
            }
        }

        public static void PlaceHeadquarters()
        {
            if (!HeadquartersLoaded) return;
            WorldLayoutSetupState.EnsureOnce("fe-britain-hq-west-v1",
                () => World.Items.Values.OfType<FrostAndEmberHeadquartersSign>().Any(s => !s.Deleted),
                () =>
                {
                    foreach (Point3D[] posts in PairedDoorPosts)
                        Pair(posts[0], posts[1]);
                    Door(SingleDoorPost, DoorFacing.SouthCW);
                    new FrostAndEmberHeadquartersSign().MoveToWorld(
                        HeadquartersPoint(3033, 1077, 5), Map.Sosaria);
                });

            WorldLayoutSetupState.EnsureOnce("fe-britain-lakeside-restored-v1",
                () => false, RestoreLakeside);
        }

        internal static bool IsHeadquartersDoorPost(Point3D post)
        {
            return post == SingleDoorPost ||
                PairedDoorPosts.Any(posts => post == posts[0] || post == posts[1]);
        }

        private static void Pair(Point3D southPost, Point3D northPost)
        {
            BaseDoor south = Door(southPost, DoorFacing.SouthCW);
            BaseDoor north = Door(northPost, DoorFacing.NorthCCW);
            south.Link = north;
            north.Link = south;
        }

        private static BaseDoor Door(Point3D post, DoorFacing facing)
        {
            var door = new StrongWoodDoor(facing) { Locked = false };
            door.MoveToWorld(post, Map.Sosaria);
            return door;
        }

        private static void RestoreLakeside()
        {
            var music = new Point3D(3026, 1081, 0);
            var bard = new Point3D(3025, 1081, 0);
            var southWater = new Point3D(3014, 1098, -5);
            var northWater = new Point3D(3033, 1079, -5);
            var southFisher = new Point3D(3012, 1100, 0);
            var northFisher = new Point3D(3036, 1079, 0);

            RestoreSpot(music, "music");
            RestoreSpot(bard, "bard");
            RestoreSpot(southWater, "water");
            RestoreSpot(northWater, "water");
            RestoreSpot(southFisher, "fisherman");
            RestoreSpot(northFisher, "fisherman");
            RestoreWorker<TradesmanBard>(bard);
            RestoreWorker<TrainingFishing>(southFisher);
            RestoreWorker<TrainingFishing>(northFisher);
            RestoreItem<BardHit>(music, item => item.Weight = -2.0);
            RestoreItem<WaterHit>(southWater, SetUpWater);
            RestoreItem<WaterHit>(northWater, SetUpWater);

            var pets = World.Items.Values.OfType<MeetingPets>().FirstOrDefault(i =>
                At(i, WestPetPost) && i.Name == "west");
            if (pets == null)
            {
                pets = new MeetingPets { Name = "west" };
                pets.MoveToWorld(WestPetPost, Map.Sosaria);
            }
            if (MyServerSettings.Humanoid() &&
                !World.Mobiles.Values.OfType<Humanoid>().Any(m =>
                    !m.Deleted && m.Map == Map.Sosaria && m.Location == WestPetPost))
                Citizens.CreatePets(pets);
        }

        private static bool At(Item item, Point3D position)
        {
            return !item.Deleted && item.Parent == null && item.Map == Map.Sosaria &&
                item.Location == position;
        }

        private static void RestoreSpot(Point3D position, string name)
        {
            if (!World.Items.Values.OfType<WorkingSpots>().Any(i => At(i, position) && i.Name == name))
                new WorkingSpots { Name = name }.MoveToWorld(position, Map.Sosaria);
        }

        private static void RestoreWorker<T>(Point3D position) where T : BaseCreature, new()
        {
            if (World.Mobiles.Values.OfType<T>().Any(m => !m.Deleted && m.Map == Map.Sosaria &&
                (m.Location == position || m.Home == position))) return;
            var worker = new T { Home = position, RangeHome = 0 };
            worker.MoveToWorld(position, Map.Sosaria);
            worker.OnAfterSpawn();
        }

        private static void RestoreItem<T>(Point3D position, Action<T> setUp) where T : Item, new()
        {
            if (World.Items.Values.OfType<T>().Any(i => At(i, position))) return;
            var item = new T();
            setUp(item);
            item.MoveToWorld(position, Map.Sosaria);
        }

        private static void SetUpWater(WaterHit water)
        {
            water.Visible = false;
            water.Weight = -2.0;
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberHeadquartersSign : Sign
    {
        public FrostAndEmberHeadquartersSign() : base(SignType.Library, SignFacing.North) { }
        public FrostAndEmberHeadquartersSign(Serial serial) : base(serial) { }
        public override string DefaultName => "Royal Expeditionary Society Headquarters";
        public override string DisplayNameLocalizationKey => "fe.hq.sign.name";

        public override void GetProperties(ObjectPropertyList list)
        {
            list.Add(ResolvePropertyText(DisplayNameLocalizationKey));
        }

        public override void OnSingleClick(Mobile from)
        {
            if (from != null && !Deleted && from.CanSee(this))
                LabelTo(from, StringCatalog.ResolveByKey(from.Account, DisplayNameLocalizationKey));
        }

        public override void OnAosSingleClick(Mobile from)
        {
            OnSingleClick(from);
        }

        public override void OnDoubleClick(Mobile from)
        {
            if (from != null && from.Map == Map && from.InRange(GetWorldLocation(), 3) && from.CanSee(this))
                from.SendMessage(StringCatalog.ResolveByKey(from.Account, DisplayNameLocalizationKey));
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}
