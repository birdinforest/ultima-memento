using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using Server.Items;

namespace Server.Misc
{
    // Building shells are in the map3 patch; this blueprint supplies the saved doors and frozen residents.
    public static class FrostAndEmberVillage
    {
        public const int LayoutVersion = 6;
        private const string DoorXPath = "/lornmere/building/door";
        private static readonly HashSet<Point3D> DoorPosts = new HashSet<Point3D>();
        private static XmlDocument Blueprint;

        public static void Initialize()
        {
            // Existing saved doors also need their visibility rule before clients enter the world.
            EventSink.ServerStarted += LoadBlueprint;
        }

        private static void LoadBlueprint()
        {
            string directory = TileMatrixPatch.FrostAndEmberDirectory;
            if (Blueprint != null || !FrostAndEmber.Enabled || String.IsNullOrEmpty(directory) ||
                !File.Exists(Path.Combine(directory, "fe-mapdifl3.mul")))
                return;

            string path = Path.Combine(Core.BaseDirectory, "Data/Lornmere/layout.xml");
            var doc = new XmlDocument();
            doc.Load(path);
            if (doc.DocumentElement == null || doc.DocumentElement.GetAttribute("version") != LayoutVersion.ToString())
                throw new InvalidDataException("Lornmere layout version does not match FE scripts");

            foreach (XmlElement node in doc.SelectNodes(DoorXPath))
                DoorPosts.Add(DoorPost(node));
            Blueprint = doc;
        }

        internal static bool IsVillageDoorPost(Point3D post)
        {
            return DoorPosts.Contains(post);
        }

        public static void PlaceVillage()
        {
            LoadBlueprint();
            XmlDocument doc = Blueprint;
            if (doc == null)
                return;

            WorldLayoutSetupState.EnsureOnce("fe-lornmere-village-layout-v6",
                () => World.Items.Values.OfType<FrostAndEmberFrozenFigure>().Count(i => !i.Deleted) ==
                    doc.SelectNodes("/lornmere/figure").Count,
                () => PlaceBlueprint(doc));
        }
        private static int Number(XmlElement node, string attribute)
        { return Int32.Parse(node.GetAttribute(attribute)); }

        private static Point3D DoorPost(XmlElement node)
        {
            return new Point3D(Number(node, "x"), Number(node, "y"), Number(node, "z"));
        }

        private static void PlaceBlueprint(XmlDocument doc)
        {
            BaseDoor previous = null;
            foreach (XmlElement node in doc.SelectNodes(DoorXPath))
            {
                Point3D post = DoorPost(node);
                int facing = Number(node, "facing");
                var door = new StrongWoodDoor((DoorFacing)facing) { Locked = false };
                door.Movable = false;
                door.MoveToWorld(post, Map.SerpentIsland);
                if (facing == 1 && previous != null &&
                    previous.X == post.X - 1 && previous.Y == post.Y && previous.Z == post.Z)
                { previous.Link = door; door.Link = previous; }
                previous = door;
            }
            foreach (XmlElement node in doc.SelectNodes("/lornmere/figure"))
            {
                int x = Number(node, "x"), y = Number(node, "y"), z = Number(node, "z");
                if (z < 0) z = Map.SerpentIsland.GetAverageZ(x, y);
                new FrostAndEmberFrozenFigure(Number(node, "art")).MoveToWorld(new Point3D(x, y, z), Map.SerpentIsland);
            }
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberFrozenFigure : Item
    {
        public FrostAndEmberFrozenFigure(int art) : base(art)
        { Name = "a frozen villager"; Movable = false; }
        public FrostAndEmberFrozenFigure(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.lornmere.figure.name";
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
}
