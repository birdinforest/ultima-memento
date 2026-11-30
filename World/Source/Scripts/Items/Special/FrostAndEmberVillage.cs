using System;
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
        public static void PlaceVillage()
        {
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(TileMatrixPatch.FrostAndEmberDirectory) ||
                !File.Exists(Path.Combine(TileMatrixPatch.FrostAndEmberDirectory, "fe-mapdifl3.mul"))) return;
            string blueprint = Path.Combine(Core.BaseDirectory, "Data/Lornmere/layout.xml");
            var doc = new XmlDocument();
            doc.Load(blueprint);
            if (doc.DocumentElement == null || doc.DocumentElement.GetAttribute("version") != LayoutVersion.ToString())
                throw new InvalidDataException("Lornmere layout version does not match FE scripts");
            WorldLayoutSetupState.EnsureOnce("fe-lornmere-village-layout-v6",
                () => World.Items.Values.OfType<FrostAndEmberFrozenFigure>().Count(i => !i.Deleted) ==
                    doc.SelectNodes("/lornmere/figure").Count,
                () => PlaceBlueprint(doc));
        }
        private static int Number(XmlElement node, string attribute)
        { return Int32.Parse(node.GetAttribute(attribute)); }
        private static void PlaceBlueprint(XmlDocument doc)
        {
            BaseDoor previous = null;
            foreach (XmlElement node in doc.SelectNodes("/lornmere/building/door"))
            {
                int x = Number(node, "x"), y = Number(node, "y"), z = Number(node, "z");
                var door = new StrongWoodDoor((DoorFacing)Number(node, "facing")) { Locked = false };
                door.Movable = false;
                door.MoveToWorld(new Point3D(x, y, z), Map.SerpentIsland);
                if (Number(node, "facing") == 1 && previous != null &&
                    previous.X == x - 1 && previous.Y == y && previous.Z == z)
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
