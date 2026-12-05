using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    internal static class FrostAndEmberLegacyAccess
    {
        internal const ushort ClientSubcommand = 6;
        private const ushort SosariaCapability = 1;
        private const ushort SerpentIslandCapability = 2;
        private const int FenceGraphic = 0x0837;
        private const int SignPostGraphic = 0x0B9A;
        private const string UpdateKey = "fe.legacy.client.update";

        private static readonly Zone[] Zones =
        {
            new Zone(1, "fe.excavation.legacy.sign", "fe.excavation.legacy.update",
                new Point3D(971, 2652, 0), new Point3D(970, 2652, 0), 969, 2649, 2652,
                new Rectangle2D(966, 2649, 4, 4), JarthisCave.ExcavationArea),
            // Exact envelope of the relocated headquarters, clear of the east and south corridors.
            new Zone(1, "fe.hq.legacy.sign", UpdateKey,
                new Point3D(2902, 1058, 0), new Point3D(2900, 1057, 0), 2899, 1057, 1062,
                new Rectangle2D(2871, 1048, 29, 27), new Rectangle2D(2871, 1075, 25, 4)),
            // Match the village contour without enclosing the original beach to the south or east.
            new Zone(3, "fe.lornmere.legacy.sign", UpdateKey,
                new Point3D(1239, 1173, 0), new Point3D(1238, 1172, 0), 1237, 1169, 1174,
                new Rectangle2D(1214, 1133, 14, 6),
                new Rectangle2D(1182, 1139, 45, 16),
                new Rectangle2D(1192, 1155, 37, 4),
                new Rectangle2D(1178, 1159, 60, 16),
                new Rectangle2D(1183, 1175, 43, 10),
                new Rectangle2D(1183, 1185, 28, 6),
                new Rectangle2D(1201, 1191, 10, 4))
        };

        private static readonly ConditionalWeakTable<NetState, ClientStatus> Clients =
            new ConditionalWeakTable<NetState, ClientStatus>();
        private static readonly List<FrostAndEmberExcavationMarker> Markers =
            new List<FrostAndEmberExcavationMarker>();
        private static ushort ActiveMaps;

        private sealed class ClientStatus
        {
            public ushort ReadyMaps;
            public bool ShowMarkers;
        }

        private sealed class Zone
        {
            public readonly int MapIndex;
            public readonly string SignKey;
            public readonly string DenialKey;
            public readonly Point3D Outside;
            public readonly Point3D SignLocation;
            public readonly int FenceX;
            public readonly int FenceFirstY;
            public readonly int FenceLastY;
            public readonly Rectangle2D[] Areas;

            public Zone(int mapIndex, string signKey, string denialKey, Point3D outside, Point3D signLocation,
                int fenceX, int fenceFirstY, int fenceLastY, params Rectangle2D[] areas)
            {
                MapIndex = mapIndex;
                SignKey = signKey;
                DenialKey = denialKey;
                Outside = outside;
                SignLocation = signLocation;
                FenceX = fenceX;
                FenceFirstY = fenceFirstY;
                FenceLastY = fenceLastY;
                Areas = areas;
            }

            public Map Map => Server.Map.Maps[MapIndex];

            public bool Contains(Point3D location)
            {
                foreach (Rectangle2D area in Areas)
                    if (area.Contains(location))
                        return true;

                return false;
            }

            public bool AcceptsMarker(FrostAndEmberExcavationMarker marker)
            {
                if (marker.Parent != null || marker.Map != Map)
                    return false;

                if (marker.ItemID == FenceGraphic)
                    return marker.X == FenceX && marker.Y >= FenceFirstY &&
                        marker.Y <= FenceLastY && marker.Z == 0;

                return marker.Location == SignLocation &&
                    (marker.ItemID == SignPostGraphic || marker.ItemID == FrostAndEmberExcavationMarker.SignGraphic);
            }
        }

        public static void Initialize()
        {
            EventSink.ServerStarted += PlaceMarkers;
            EventSink.Login += CheckLogin;
        }

        private static ushort CapabilityFor(Map map)
        {
            if (map == Map.Sosaria)
                return SosariaCapability;
            if (map == Map.SerpentIsland)
                return SerpentIslandCapability;
            return 0;
        }

        private static ushort ActiveCapability(Map map)
        {
            return (ushort)(ActiveMaps & CapabilityFor(map));
        }

        private static bool HasPatch(Map map)
        {
            TileMatrixPatch patch = map.Tiles.Patch;
            return patch.LandBlocks > 0 && patch.StaticBlocks > 0;
        }

        private static void PlaceMarkers()
        {
            if (FrostAndEmber.Enabled)
            {
                if (HasPatch(Map.Sosaria))
                    ActiveMaps |= SosariaCapability;
                if (HasPatch(Map.SerpentIsland))
                    ActiveMaps |= SerpentIslandCapability;
            }

            foreach (var marker in World.Items.Values.OfType<FrostAndEmberExcavationMarker>().ToArray())
            {
                if (ActiveCapability(marker.Map) != 0 && Zones.Any(zone => zone.AcceptsMarker(marker)))
                    Markers.Add(marker);
                else
                    marker.Delete();
            }

            foreach (Zone zone in Zones)
            {
                if (ActiveCapability(zone.Map) == 0)
                    continue;

                for (int y = zone.FenceFirstY; y <= zone.FenceLastY; ++y)
                    PlaceMarker(zone.Map, FenceGraphic, new Point3D(zone.FenceX, y, 0));
                PlaceMarker(zone.Map, SignPostGraphic, zone.SignLocation);
                PlaceMarker(zone.Map, FrostAndEmberExcavationMarker.SignGraphic, zone.SignLocation);
            }
        }

        private static void PlaceMarker(Map map, int graphic, Point3D location)
        {
            if (Markers.Any(marker => !marker.Deleted && marker.Map == map &&
                marker.Location == location && marker.ItemID == graphic))
                return;

            var item = new FrostAndEmberExcavationMarker(graphic);
            item.MoveToWorld(location, map);
            Markers.Add(item);
        }

        internal static void ReceiveCapability(NetState state, PacketReader reader)
        {
            var player = state.Mobile as PlayerMobile;
            if (ActiveMaps == 0 || player == null || player.NetState != state || reader.Size != 7)
                return;

            ushort capability = reader.ReadUInt16();
            if (capability != SosariaCapability && capability != SerpentIslandCapability)
                return;

            ClientStatus status = Clients.GetValue(state, key => new ClientStatus());
            if ((status.ReadyMaps & capability) != 0)
                return;

            status.ReadyMaps |= capability;
            if (CapabilityFor(player.Map) != capability)
                return;

            if (status.ShowMarkers)
            {
                foreach (var marker in Markers)
                {
                    if (!marker.Deleted && player.Map == marker.Map &&
                        player.InRange(marker.Location, marker.GetUpdateRange(player)))
                        state.Send(marker.RemovePacket);
                }
            }

            // The initial drawing pass withheld nearby FE actors and props until readiness.
            player.SendEverything();
        }

        internal static bool NeedsMapAccess(PlayerMobile player, Map map)
        {
            ushort capability = ActiveCapability(map);
            ClientStatus status;
            return capability != 0 && player != null && player.NetState != null &&
                (!Clients.TryGetValue(player.NetState, out status) || (status.ReadyMaps & capability) == 0);
        }

        internal static bool ShowsMarker(PlayerMobile player, Item marker)
        {
            ClientStatus status;
            return NeedsMapAccess(player, marker.Map) &&
                Clients.TryGetValue(player.NetState, out status) && status.ShowMarkers;
        }

        internal static bool HidesDoor(PlayerMobile player, StrongWoodDoor door)
        {
            if (door == null || door.Parent != null || !NeedsMapAccess(player, door.Map))
                return false;

            Point3D post = door.Location;
            if (door.Open)
            {
                Point3D offset = door.Offset;
                post = new Point3D(post.X - offset.X, post.Y - offset.Y, post.Z - offset.Z);
            }

            if (door.Map == Map.Sosaria)
                return FrostAndEmberBritainOverlay.IsHeadquartersDoorPost(post);

            return door.Map == Map.SerpentIsland && FrostAndEmberVillage.IsVillageDoorPost(post);
        }

        private static Zone FindBlockedZone(PlayerMobile player, Map map, Point3D destination)
        {
            if (!NeedsMapAccess(player, map))
                return null;

            foreach (Zone zone in Zones)
                if (zone.Map == map && zone.Contains(destination))
                    return zone;

            return null;
        }

        internal static bool Blocks(PlayerMobile player, Map map, Point3D destination)
        {
            return FindBlockedZone(player, map, destination) != null;
        }

        internal static bool CheckEntry(PlayerMobile player, Map map, Point3D destination)
        {
            Zone zone = FindBlockedZone(player, map, destination);
            if (zone == null)
                return true;

            SendUpdateMessage(player, zone.DenialKey);
            return false;
        }

        internal static string SignKey(Item marker)
        {
            foreach (Zone zone in Zones)
                if (zone.Map == marker.Map && zone.SignLocation == marker.Location)
                    return zone.SignKey;

            return null;
        }

        internal static void SendSignUpdate(Mobile mobile, Item marker)
        {
            foreach (Zone zone in Zones)
                if (zone.Map == marker.Map && zone.SignLocation == marker.Location)
                {
                    SendUpdateMessage(mobile, zone.DenialKey);
                    return;
                }
        }

        internal static void SendExcavationUpdate(Mobile mobile)
        {
            SendUpdateMessage(mobile, "fe.excavation.legacy.update");
        }

        private static void SendUpdateMessage(Mobile mobile, string key)
        {
            if (!mobile.BeginAction(typeof(FrostAndEmberLegacyAccess)))
                return;

            mobile.SendMessage(StringCatalog.ResolveByKey(mobile.Account, key));
            Timer.DelayCall(TimeSpan.FromSeconds(2), () => mobile.EndAction(typeof(FrostAndEmberLegacyAccess)));
        }

        private static void CheckLogin(LoginEventArgs args)
        {
            var player = args.Mobile as PlayerMobile;
            if (ActiveMaps == 0 || player == null || player.NetState == null)
                return;

            // LoginComplete precedes the client's map capability declarations.
            NetState state = player.NetState;
            Timer.DelayCall(TimeSpan.FromSeconds(1), () =>
            {
                if (state != player.NetState)
                    return;

                Clients.GetValue(state, key => new ClientStatus()).ShowMarkers = true;
                Zone zone = FindBlockedZone(player, player.Map, player.Location);
                if (zone != null)
                {
                    // Relocation also refreshes nearby items.
                    player.MoveToWorld(zone.Outside, zone.Map);
                    SendUpdateMessage(player, zone.DenialKey);
                    return;
                }

                if (!NeedsMapAccess(player, player.Map))
                    return;

                foreach (var marker in Markers)
                {
                    if (!marker.Deleted && player.Map == marker.Map &&
                        player.InRange(marker.Location, marker.GetUpdateRange(player)) && player.CanSee(marker))
                        marker.SendInfoTo(state);
                }
            });
        }
    }
}

namespace Server.Items
{
    public sealed class FrostAndEmberExcavationMarker : Item
    {
        internal const int SignGraphic = 0x0BD0;
        private bool IsSign => ItemID == SignGraphic;
        public override string DisplayNameLocalizationKey => IsSign ? Server.Misc.FrostAndEmberLegacyAccess.SignKey(this) : null;

        // Fence art is decorative; the map access gate enforces movement by client capability.
        public override ItemData ItemData => IsSign ? base.ItemData : default(ItemData);

        internal FrostAndEmberExcavationMarker(int graphic) : base(graphic)
        {
            Movable = false;
        }

        public FrostAndEmberExcavationMarker(Serial serial) : base(serial) { }

        public override void GetProperties(ObjectPropertyList list)
        {
            if (IsSign)
                list.Add(ResolvePropertyText(DisplayNameLocalizationKey));
            else
                base.GetProperties(list);
        }

        public override void OnSingleClick(Mobile from)
        {
            if (IsSign && from.CanSee(this))
                LabelTo(from, StringCatalog.ResolveByKey(from.Account, DisplayNameLocalizationKey));
            else
                base.OnSingleClick(from);
        }

        public override void OnAosSingleClick(Mobile from)
        {
            if (IsSign)
                OnSingleClick(from);
            else
                base.OnAosSingleClick(from);
        }

        public override void OnDoubleClick(Mobile from)
        {
            if (IsSign && from.Map == Map && from.InRange(Location, 3) && from.CanSee(this))
            {
                LabelTo(from, StringCatalog.ResolveByKey(from.Account, DisplayNameLocalizationKey));
                Server.Misc.FrostAndEmberLegacyAccess.SendSignUpdate(from, this);
            }
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            writer.Write(0);
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            reader.ReadInt();
        }
    }
}
