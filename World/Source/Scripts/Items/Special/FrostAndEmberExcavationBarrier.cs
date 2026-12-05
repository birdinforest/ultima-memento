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
    internal static class FrostAndEmberExcavationBarrier
    {
        internal const ushort ClientSubcommand = 6;
        private const ushort MapCapabilityVersion = 1;
        private const string UpdateMessage = "fe.excavation.legacy.update";
        private const int FenceGraphic = 0x0837;
        private const int SignPostGraphic = 0x0B9A;
        private static readonly Rectangle2D ClosedMouth = new Rectangle2D(966, 2649, 4, 4);
        private static readonly Point3D Outside = new Point3D(971, 2652, 0);
        private static readonly Point3D SignLocation = new Point3D(970, 2652, 0);
        private static readonly ConditionalWeakTable<NetState, ClientStatus> Clients =
            new ConditionalWeakTable<NetState, ClientStatus>();
        private static readonly List<FrostAndEmberExcavationMarker> Markers =
            new List<FrostAndEmberExcavationMarker>();
        private static bool Active;

        private sealed class ClientStatus
        {
            public bool MapReady;
            public bool ShowMarkers;
        }

        public static void Initialize()
        {
            EventSink.ServerStarted += PlaceMarkers;
            EventSink.Login += CheckLogin;
        }

        private static void PlaceMarkers()
        {
            if (FrostAndEmber.Enabled)
            {
                TileMatrixPatch patch = Map.Sosaria.Tiles.Patch;
                Active = patch.LandBlocks > 0 && patch.StaticBlocks > 0;
            }
            foreach (var marker in World.Items.Values.OfType<FrostAndEmberExcavationMarker>().ToArray())
            {
                if (Active && IsMarkerLocation(marker))
                    Markers.Add(marker);
                else
                    marker.Delete();
            }

            if (!Active)
                return;

            for (int y = 2649; y <= 2652; ++y)
                PlaceMarker(FenceGraphic, new Point3D(969, y, 0));
            PlaceMarker(SignPostGraphic, SignLocation);
            PlaceMarker(FrostAndEmberExcavationMarker.SignGraphic, SignLocation);
        }

        private static bool IsMarkerLocation(FrostAndEmberExcavationMarker marker)
        {
            if (marker.Parent != null || marker.Map != Map.Sosaria)
                return false;

            if (marker.ItemID == FenceGraphic)
                return marker.X == 969 && marker.Y >= 2649 && marker.Y <= 2652 && marker.Z == 0;

            return marker.Location == SignLocation &&
                (marker.ItemID == SignPostGraphic || marker.ItemID == FrostAndEmberExcavationMarker.SignGraphic);
        }

        private static void PlaceMarker(int graphic, Point3D location)
        {
            if (Markers.Any(marker => !marker.Deleted && marker.Parent == null &&
                marker.Map == Map.Sosaria && marker.Location == location && marker.ItemID == graphic))
                return;

            var item = new FrostAndEmberExcavationMarker(graphic);
            item.MoveToWorld(location, Map.Sosaria);
            Markers.Add(item);
        }

        internal static void ReceiveCapability(NetState state, PacketReader reader)
        {
            var player = state.Mobile as PlayerMobile;
            if (!Active || player == null || player.NetState != state || reader.Size != 7 ||
                reader.ReadUInt16() != MapCapabilityVersion)
                return;

            ClientStatus status = Clients.GetValue(state, key => new ClientStatus());
            status.MapReady = true;
            if (!status.ShowMarkers)
                return;

            status.ShowMarkers = false;
            foreach (var marker in Markers)
            {
                if (!marker.Deleted && player.Map == marker.Map &&
                    player.InRange(marker.Location, marker.GetUpdateRange(player)))
                    state.Send(marker.RemovePacket);
            }
        }

        internal static bool IsLegacy(PlayerMobile player)
        {
            ClientStatus status;
            return Active && player != null && player.NetState != null &&
                (!Clients.TryGetValue(player.NetState, out status) || !status.MapReady);
        }

        internal static bool ShowsMarkers(PlayerMobile player)
        {
            ClientStatus status;
            return Active && player.NetState != null &&
                Clients.TryGetValue(player.NetState, out status) && status.ShowMarkers;
        }

        internal static bool Blocks(PlayerMobile player, Map map, Point3D destination)
        {
            return map == Map.Sosaria && IsLegacy(player) &&
                (ClosedMouth.Contains(destination) || JarthisCave.ExcavationArea.Contains(destination));
        }

        internal static void SendUpdateMessage(Mobile mobile)
        {
            if (!mobile.BeginAction(typeof(FrostAndEmberExcavationBarrier)))
                return;

            mobile.SendMessage(StringCatalog.ResolveByKey(mobile.Account, UpdateMessage));
            Timer.DelayCall(TimeSpan.FromSeconds(2), () => mobile.EndAction(typeof(FrostAndEmberExcavationBarrier)));
        }

        private static void CheckLogin(LoginEventArgs args)
        {
            var player = args.Mobile as PlayerMobile;
            if (!IsLegacy(player))
                return;

            // LoginComplete precedes the client's map capability declaration.
            NetState state = player.NetState;
            Timer.DelayCall(TimeSpan.FromSeconds(1), () =>
            {
                if (state != player.NetState || !IsLegacy(player))
                    return;

                Clients.GetValue(state, key => new ClientStatus()).ShowMarkers = true;
                if (Blocks(player, player.Map, player.Location))
                {
                    // Relocation also refreshes nearby items.
                    player.MoveToWorld(Outside, Map.Sosaria);
                    SendUpdateMessage(player);
                }
                else
                {
                    foreach (var marker in Markers)
                    {
                        if (!marker.Deleted && player.Map == marker.Map &&
                            player.InRange(marker.Location, marker.GetUpdateRange(player)) && player.CanSee(marker))
                            marker.SendInfoTo(state);
                    }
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
        public override string DisplayNameLocalizationKey => IsSign ? "fe.excavation.legacy.sign" : null;

        // Fence art is decorative; the excavation gate enforces movement by client capability.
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
                Server.Misc.FrostAndEmberExcavationBarrier.SendUpdateMessage(from);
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
