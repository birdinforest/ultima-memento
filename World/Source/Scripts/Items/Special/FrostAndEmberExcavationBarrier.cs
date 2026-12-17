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
        // The original 1/2 declarations predate the second HQ move and Stillheart patch.
        // Each new declaration covers just one verified map plus the shared TileData.
        private const ushort SosariaCapability = 4;
        private const ushort SerpentIslandCapability = 8;
        private const int FenceGraphic = 0x0837;
        private const int SignPostGraphic = 0x0B9A;
        private const string UpdateKey = "fe.legacy.client.update";
        private const string CoastUpdateKey = "fe.coast.legacy.update";
        private const string SallowUpdateKey = "fe.sallow.legacy.update";
        // Offsets from the first west-gate layout follow the same move as HQ doors and Elira.
        private const int HqWest = FrostAndEmberBritainOverlay.WestwardMove;
        private static readonly Point3D BritainOutside = new Point3D(2902 - HqWest, 1058, 0);
        private static readonly Point3D ShoreOutside = new Point3D(1614, 2646, 0);

        private static readonly Zone[] Zones =
        {
            new Zone(1, "fe.excavation.legacy.sign", "fe.excavation.legacy.update",
                new Point3D(971, 2652, 0), new Point3D(970, 2652, 0), 969, 2649, 2652,
                new Rectangle2D(966, 2649, 4, 4), JarthisCave.ExcavationArea),
            // Exact envelope of the relocated headquarters, clear of the east and south corridors.
            new Zone(1, "fe.hq.legacy.sign", UpdateKey,
                BritainOutside, new Point2D(2899 - HqWest, 1057),
                new Rectangle2D(2871 - HqWest, 1048, 29, 27), new Rectangle2D(2871 - HqWest, 1075, 25, 4)),
            // Match the village contour without enclosing the original beach to the south or east.
            new Zone(3, "fe.lornmere.legacy.sign", UpdateKey,
                new Point3D(1239, 1173, 0), new Point2D(1237, 1171),
                new Rectangle2D(1214, 1133, 14, 6),
                new Rectangle2D(1182, 1139, 45, 16),
                new Rectangle2D(1192, 1155, 37, 4),
                new Rectangle2D(1178, 1159, 60, 16),
                new Rectangle2D(1183, 1175, 43, 10),
                new Rectangle2D(1183, 1185, 28, 6),
                new Rectangle2D(1201, 1191, 10, 4)),
            // Fence the reshaped land strip only. Leave the old beach on both sides and
            // the east-west crossover at Y 2664-2665 open.
            new Zone(1, "fe.coast.legacy.sign", CoastUpdateKey, ShoreOutside, new Point2D(1612, 2655),
                new Rectangle2D(1609, 2644, 3, 8), new Rectangle2D(1609, 2652, 4, 8),
                new Rectangle2D(1609, 2660, 3, 4)),
            // Guard the new dock beyond the original waterline without putting rails in the sea.
            new Zone(1, CoastUpdateKey, ShoreOutside,
                new Rectangle2D(1608, 2642, 5, 2), new Rectangle2D(1608, 2644, 1, 1),
                new Rectangle2D(1612, 2644, 1, 1), new Rectangle2D(1608, 2667, 5, 9),
                new Rectangle2D(1606, 2676, 14, 5), new Rectangle2D(1616, 2681, 3, 3)),
            // The original map has no walkable land in these FE interiors.
            new Zone(1, CoastUpdateKey, ShoreOutside,
                new Rectangle2D(7104, 3648, 8, 16), new Rectangle2D(6696, 2944, 80, 96),
                new Rectangle2D(6720, 2872, 40, 56)),
            new Zone(1, SallowUpdateKey, FrostAndEmberStageThree.TentArrival,
                new Rectangle2D(6880, 3488, 16, 16)),
            new Zone(1, UpdateKey, BritainOutside,
                new Rectangle2D(6976, 3640, 16, 24), new Rectangle2D(7040, 3576, 40, 32),
                new Rectangle2D(7040, 3648, 24, 24))
        };

        private static readonly ConditionalWeakTable<NetState, ClientStatus> Clients =
            new ConditionalWeakTable<NetState, ClientStatus>();
        private static readonly List<FrostAndEmberExcavationMarker> Markers =
            new List<FrostAndEmberExcavationMarker>();
        private static readonly Dictionary<Tuple<Map, Point3D>, Zone> NoticeZones =
            new Dictionary<Tuple<Map, Point3D>, Zone>();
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
            public readonly Point2D? FirstContourNotice;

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

            public Zone(int mapIndex, string signKey, string denialKey, Point3D outside, Point2D firstContourNotice,
                params Rectangle2D[] areas) : this(mapIndex, signKey, denialKey, outside, Point3D.Zero, 0, 0, 0, areas)
            {
                FirstContourNotice = firstContourNotice;
            }

            public Zone(int mapIndex, string denialKey, Point3D outside, params Rectangle2D[] areas)
                : this(mapIndex, null, denialKey, outside, Point3D.Zero, 0, 0, 0, areas)
            {
            }

            public Map Map => Server.Map.Maps[MapIndex];

            public bool Contains(Point3D location)
            {
                foreach (Rectangle2D area in Areas)
                    if (area.Contains(location))
                        return true;

                return false;
            }

            public IEnumerable<FrostAndEmberLegacyFenceLayout.Marker> BuildMarkers()
            {
                if (SignKey == null)
                    yield break;

                if (FirstContourNotice.HasValue)
                {
                    // A separate reader on the game engine's original MUL leaves the live FE tile matrix untouched.
                    foreach (var marker in FrostAndEmberLegacyFenceLayout.Build(Areas, FirstContourNotice.Value,
                        Map.Tiles.MapStream.Name, Map.Tiles.IndexStream.Name, Map.Tiles.DataStream.Name, Map.Width, Map.Height))
                        yield return marker;
                    yield break;
                }

                for (int y = FenceFirstY; y <= FenceLastY; ++y)
                    yield return new FrostAndEmberLegacyFenceLayout.Marker(FenceGraphic, new Point3D(FenceX, y, 0));
                yield return new FrostAndEmberLegacyFenceLayout.Marker(SignPostGraphic, SignLocation);
                yield return new FrostAndEmberLegacyFenceLayout.Marker(FrostAndEmberLegacyFenceLayout.NoticeY, SignLocation);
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

            var pending = new HashSet<Tuple<Map, Point3D, int>>();
            foreach (Zone zone in Zones)
            {
                if (ActiveCapability(zone.Map) == 0)
                    continue;

                foreach (var marker in zone.BuildMarkers())
                {
                    pending.Add(Tuple.Create(zone.Map, marker.Location, marker.Graphic));
                    if (FrostAndEmberLegacyFenceLayout.IsNotice(marker.Graphic))
                        NoticeZones.Add(Tuple.Create(zone.Map, marker.Location), zone);
                }
            }

            foreach (var marker in World.Items.Values.OfType<FrostAndEmberExcavationMarker>().ToArray())
            {
                if (!marker.Deleted && marker.Parent == null &&
                    pending.Remove(Tuple.Create(marker.Map, marker.Location, marker.ItemID)))
                    Markers.Add(marker);
                else
                    marker.Delete();
            }

            foreach (var entry in pending)
            {
                var item = new FrostAndEmberExcavationMarker(entry.Item3);
                item.MoveToWorld(entry.Item2, entry.Item1);
                Markers.Add(item);
            }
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
            Zone zone;
            return NoticeZones.TryGetValue(Tuple.Create(marker.Map, marker.Location), out zone) ? zone.SignKey : null;
        }

        internal static void SendSignUpdate(Mobile mobile, Item marker)
        {
            Zone zone;
            if (NoticeZones.TryGetValue(Tuple.Create(marker.Map, marker.Location), out zone))
                SendUpdateMessage(mobile, zone.DenialKey);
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
                    // A short move refreshes only newly visible items. Markers in both
                    // ranges were withheld at login and must also be sent below.
                    player.MoveToWorld(zone.Outside, zone.Map);
                    SendUpdateMessage(player, zone.DenialKey);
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
        private bool IsSign => Server.Misc.FrostAndEmberLegacyFenceLayout.IsNotice(ItemID);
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
            string signKey = DisplayNameLocalizationKey;
            if (signKey != null)
                list.Add(ResolvePropertyText(signKey));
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
