using System.Xml;
using Server.Misc;
using Server.Mobiles;

namespace Server.Regions
{
    // Memento's DungeonRegion exit handler unlocks every BaseDoor in the world.
    // FE needs dungeon lighting and music without that global door side effect.
    public class FrostAndEmberRegion : BaseRegion
    {
        public override bool YoungProtected { get { return false; } }

        public FrostAndEmberRegion(XmlElement xml, Map map, Region parent) : base(xml, map, parent) { }

        public override bool AllowHousing(Mobile from, Point3D point) { return false; }

        public override void AlterLightLevel(Mobile mobile, ref int global, ref int personal)
        {
            global = LightCycle.DungeonLevel;
        }

        public override void OnEnter(Mobile mobile)
        {
            base.OnEnter(mobile);
            if (mobile is PlayerMobile)
                Server.Misc.RegionMusic.MusicRegion(mobile, this);
        }
    }
}
