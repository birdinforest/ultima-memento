using System.Collections.Generic;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    internal static partial class FrostAndEmberLegacyAccess
    {
        // Entity supplies coordinates and a serial for OPL. Unlike Item it never registers in World.
        private sealed class Marker : Entity
        {
            public readonly int Graphic;
            public readonly Zone Notice;

            public Marker(Zone zone, Point3D location, int graphic)
                : base(Server.Serial.NewItem, location, zone.Map)
            {
                Graphic = graphic;
                if (FrostAndEmberLegacyFenceLayout.IsNotice(graphic))
                    Notice = zone;
            }

            public void SendProperties(PlayerMobile player)
            {
                var list = new ObjectPropertyList(this);
                list.Add(StringCatalog.ResolveByKey(player.Account, Notice.SignKey));
                list.Terminate();
                player.NetState.Send(list);
            }
        }

        private const int Range = 18;
        private const int CellShift = 5;
        private static readonly Dictionary<long, List<Marker>> Cells = new Dictionary<long, List<Marker>>();

        private static long Cell(Map map, int x, int y)
        {
            return ((long)map.MapIndex << 32) | ((long)(ushort)x << 16) | (ushort)y;
        }

        private static void IndexMarker(Marker marker)
        {
            long cell = Cell(marker.Map, marker.X >> CellShift, marker.Y >> CellShift);
            List<Marker> list;
            if (!Cells.TryGetValue(cell, out list))
                Cells.Add(cell, list = new List<Marker>());
            list.Add(marker);
        }

        internal static void Refresh(PlayerMobile player, bool resend)
        {
            NetState state = player.NetState;
            ClientStatus status;
            if (state == null || state.Mobile != player || !Clients.TryGetValue(state, out status) || !status.ShowMarkers)
                return;

            var previous = status.Visible;
            var next = status.Next;
            if (NeedsMapAccess(player, player.Map))
            {
                for (int x = (player.X - Range) >> CellShift; x <= (player.X + Range) >> CellShift; ++x)
                for (int y = (player.Y - Range) >> CellShift; y <= (player.Y + Range) >> CellShift; ++y)
                {
                    List<Marker> list;
                    if (!Cells.TryGetValue(Cell(player.Map, x, y), out list))
                        continue;
                    foreach (Marker marker in list)
                        if (player.InRange(marker.Location, Range))
                            next.Add(marker.Serial, marker);
                }
            }

            foreach (Serial serial in previous.Keys)
                if (!next.ContainsKey(serial))
                    state.Send(new LegacyRemove(serial));

            foreach (Marker marker in next.Values)
            {
                if (!resend && previous.ContainsKey(marker.Serial))
                    continue;
                state.Send(state.HighSeas || state.StygianAbyss
                    ? new LegacyWorldItem(marker, state.HighSeas) : new LegacyWorldItem(marker));
                if (marker.Notice != null && ObjectPropertyList.Enabled)
                    marker.SendProperties(player);
            }

            previous.Clear();
            status.Visible = next;
            status.Next = previous;
        }

        internal static void HandleRequest(PlayerMobile player, Serial serial, VirtualItemRequest request)
        {
            ClientStatus status;
            Marker marker;
            if (!NeedsMapAccess(player, player.Map) || !Clients.TryGetValue(player.NetState, out status) ||
                !status.Visible.TryGetValue(serial, out marker) || marker.Notice == null ||
                marker.Map != player.Map || !player.InRange(marker.Location, request == VirtualItemRequest.Use ? 3 : Range))
                return;

            if (request == VirtualItemRequest.Properties)
            {
                marker.SendProperties(player);
                return;
            }

            string text = StringCatalog.ResolveByKey(player.Account, marker.Notice.SignKey);
            player.Send(new UnicodeMessage(serial, marker.Graphic, MessageType.Label, 0x3B2, 3, "ENU", "", text));
            if (request == VirtualItemRequest.Use)
                SendUpdateMessage(player, marker.Notice.DenialKey);
        }

        private sealed class LegacyRemove : Packet
        {
            public LegacyRemove(Serial serial) : base(0x1D, 5)
            {
                m_Stream.Write(serial.Value);
            }
        }

        private sealed class LegacyWorldItem : Packet
        {
            // Classic item, implicit single quantity and no optional direction, hue or flag fields.
            public LegacyWorldItem(Marker marker) : base(0x1A)
            {
                EnsureCapacity(14);
                m_Stream.Write(marker.Serial.Value);
                m_Stream.Write((ushort)marker.Graphic);
                WriteLocation(marker);
            }

            public LegacyWorldItem(Marker marker, bool highSeas) : base(0xF3, highSeas ? 26 : 24)
            {
                m_Stream.Write((short)1);
                m_Stream.Write((byte)0);
                m_Stream.Write(marker.Serial.Value);
                m_Stream.Write((ushort)marker.Graphic);
                m_Stream.Write((byte)0);
                m_Stream.Write((short)1);
                m_Stream.Write((short)1);
                WriteLocation(marker);
                m_Stream.Write((byte)0);
                m_Stream.Write((short)0);
                m_Stream.Write((byte)0);
                if (highSeas)
                    m_Stream.Write((short)0);
            }

            private void WriteLocation(Marker marker)
            {
                m_Stream.Write((ushort)marker.X);
                m_Stream.Write((ushort)marker.Y);
                m_Stream.Write((sbyte)marker.Z);
            }
        }
    }
}
