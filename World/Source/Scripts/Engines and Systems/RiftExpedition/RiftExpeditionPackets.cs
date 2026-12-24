using System;
using System.Text;
using Server;
using Server.Mobiles;
using Server.Network;

namespace Server.Engines.RiftExpedition
{
	public static class RiftExpeditionPackets
	{
		public const byte EnhancedPacketId = 0xCE;
		public const ushort SubcommandRiftExpedition = 9;
		public const ushort Version = 1;

		private const byte KindExpeditionState = 1;
		private const byte KindBossHud = 2;
		private const byte KindEntityTraits = 3;
		private const byte KindWorldTelegraph = 4;
		private const byte KindWorldTether = 5;
		private const byte KindFogGateState = 6;
		private const byte KindLootBeam = 7;
		private const byte KindAutomapPoi = 8;

		public const byte ClientActionCheer = 1;
		public const byte ClientActionRequestJoin = 2;
		public const byte ClientActionWarpFreeSlice = 3;

		public static void ReceiveClientAction( NetState state, PacketReader reader )
		{
			if ( state == null || reader == null || reader.Size < 12 )
				return;

			PlayerMobile pm = state.Mobile as PlayerMobile;
			if ( !GameplayFeatures.CanUseRift( pm ) )
				return;

			ushort version = reader.ReadUInt16();
			if ( version != Version )
				return;

			byte action = reader.ReadByte();
			uint gateSerialVal = reader.ReadUInt32();
			Serial gateSerial = (Serial)(int)gateSerialVal;

			RiftExpeditionManager.HandleClientAction( pm, action, gateSerial );
		}

		public static void SendExpeditionState(
			Mobile to,
			bool active,
			byte depth,
			byte maxDepth,
			RiftMutationFlags mutations,
			byte objDone,
			byte objTotal,
			ushort wagerBonusPct,
			string sliceName,
			string objectiveText,
			Rectangle2D bounds )
		{
			if ( !GameplayFeatures.CanUseRift( to ) || to.NetState == null )
				return;

			to.NetState.Send( new ExpeditionStatePacket(
				active, depth, maxDepth, (ushort)mutations, objDone, objTotal, wagerBonusPct,
				sliceName ?? String.Empty, objectiveText ?? String.Empty, bounds ) );
		}

		public static void SendBossHud(
			Mobile to,
			bool active,
			Serial bossSerial,
			byte hpPct,
			RiftTraitFlags traits,
			RiftBossWeakness allWeaknesses,
			RiftBossWeakness unlockedWeaknesses,
			ushort castRemainMs,
			ushort castTotalMs,
			bool interruptible,
			string bossName,
			string castName )
		{
			if ( !GameplayFeatures.CanUseRift( to ) || to.NetState == null )
				return;

			to.NetState.Send( new BossHudPacket(
				active, (uint)(int)bossSerial, hpPct, (ushort)traits, (ushort)allWeaknesses, (ushort)unlockedWeaknesses,
				castRemainMs, castTotalMs, interruptible, bossName ?? String.Empty, castName ?? String.Empty ) );
		}

		public static void SendEntityTraits(
			Mobile to,
			Serial mobileSerial,
			RiftRank rank,
			RiftTraitFlags traits,
			Serial ownerSerial,
			bool lockedToOther,
			string customTitle )
		{
			if ( !GameplayFeatures.CanUseRift( to ) || to.NetState == null )
				return;

			to.NetState.Send( new EntityTraitsPacket(
				(uint)(int)mobileSerial, (byte)rank, (ushort)traits, (uint)(int)ownerSerial,
				lockedToOther, customTitle ?? String.Empty ) );
		}

		public static void BroadcastWorldTelegraph(
			Map map,
			Point3D loc,
			RiftTelegraphKind kind,
			byte radiusTiles,
			ushort durationMs,
			string label )
		{
			if ( map == null || map == Map.Internal )
				return;

			Packet pkt = new WorldTelegraphPacket( (byte)kind, loc, radiusTiles, durationMs, label ?? String.Empty );
			BroadcastInRange( map, loc, 26, pkt );
		}

		public static void BroadcastWorldTether(
			Map map,
			Point3D src,
			Point3D dst,
			RiftTetherKind kind,
			ushort durationMs,
			string hint )
		{
			if ( map == null || map == Map.Internal )
				return;

			Packet pkt = new WorldTetherPacket( (byte)kind, src, dst, durationMs, hint ?? String.Empty );
			BroadcastInRange( map, src, 26, pkt );
		}

		public static void SendFogGateState(
			Mobile to,
			bool active,
			Serial gateSerial,
			Point3D a,
			Point3D b,
			bool locked,
			bool canRequestJoin,
			byte bossHpPct,
			string ownerName )
		{
			if ( !GameplayFeatures.CanUseRift( to ) || to.NetState == null )
				return;

			to.NetState.Send( new FogGateStatePacket(
				active, (uint)(int)gateSerial, a, b, locked, canRequestJoin, bossHpPct, ownerName ?? String.Empty ) );
		}

		public static void SendLootBeam(
			Mobile to,
			bool active,
			Serial itemSerial,
			RiftLootRarity rarity,
			Point3D loc,
			string label )
		{
			if ( !GameplayFeatures.CanUseRift( to ) || to.NetState == null )
				return;

			to.NetState.Send( new LootBeamPacket( active, (uint)(int)itemSerial, (byte)rarity, loc, label ?? String.Empty ) );
		}

		public static void SendAutomapPoi(
			Mobile to,
			bool clearAll,
			ushort poiId,
			RiftAutomapPoiKind poiType,
			Point3D loc,
			bool active )
		{
			if ( !GameplayFeatures.CanUseRift( to ) || to.NetState == null )
				return;

			to.NetState.Send( new AutomapPoiPacket( clearAll, poiId, (byte)poiType, loc, active ) );
		}

		private static void BroadcastInRange( Map map, Point3D center, int range, Packet packet )
		{
			packet.Acquire();
			try
			{
				IPooledEnumerable eable = map.GetClientsInRange( center, range );
				foreach ( NetState ns in eable )
				{
					if ( ns != null && GameplayFeatures.CanUseRift( ns.Mobile ) )
						ns.Send( packet );
				}
				eable.Free();
			}
			finally
			{
				packet.Release();
			}
		}

		private static void WriteUtf8( PacketWriter stream, string text )
		{
			byte[] bytes = String.IsNullOrEmpty( text ) ? new byte[0] : Encoding.UTF8.GetBytes( text );
			int len = Math.Min( bytes.Length, 240 );
			stream.Write( (ushort)len );
			if ( len > 0 )
				stream.Write( bytes, 0, len );
		}

		private sealed class ExpeditionStatePacket : Packet
		{
			public ExpeditionStatePacket(
				bool active, byte depth, byte maxDepth, ushort mutations, byte objDone, byte objTotal,
				ushort wagerBonusPct, string sliceName, string objectiveText, Rectangle2D bounds )
				: base( EnhancedPacketId )
			{
				byte[] sBytes = Encoding.UTF8.GetBytes( sliceName );
				byte[] oBytes = Encoding.UTF8.GetBytes( objectiveText );
				EnsureCapacity( 32 + sBytes.Length + oBytes.Length );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindExpeditionState );
				m_Stream.Write( (byte)( active ? 1 : 0 ) );
				m_Stream.Write( depth );
				m_Stream.Write( maxDepth );
				m_Stream.Write( mutations );
				m_Stream.Write( objDone );
				m_Stream.Write( objTotal );
				m_Stream.Write( wagerBonusPct );
				m_Stream.Write( (ushort)Math.Max( 0, bounds.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, bounds.Y ) );
				m_Stream.Write( (ushort)Math.Max( 0, bounds.X + bounds.Width ) );
				m_Stream.Write( (ushort)Math.Max( 0, bounds.Y + bounds.Height ) );
				WriteUtf8( m_Stream, sliceName );
				WriteUtf8( m_Stream, objectiveText );
			}
		}

		private sealed class BossHudPacket : Packet
		{
			public BossHudPacket(
				bool active, uint bossSerial, byte hpPct, ushort traits, ushort allWeak, ushort unlockedWeak,
				ushort castRemainMs, ushort castTotalMs, bool interruptible, string bossName, string castName )
				: base( EnhancedPacketId )
			{
				byte[] bBytes = Encoding.UTF8.GetBytes( bossName );
				byte[] cBytes = Encoding.UTF8.GetBytes( castName );
				EnsureCapacity( 32 + bBytes.Length + cBytes.Length );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindBossHud );
				m_Stream.Write( (byte)( active ? 1 : 0 ) );
				m_Stream.Write( bossSerial );
				m_Stream.Write( hpPct );
				m_Stream.Write( traits );
				m_Stream.Write( allWeak );
				m_Stream.Write( unlockedWeak );
				m_Stream.Write( castRemainMs );
				m_Stream.Write( castTotalMs );
				m_Stream.Write( (byte)( interruptible ? 1 : 0 ) );
				WriteUtf8( m_Stream, bossName );
				WriteUtf8( m_Stream, castName );
			}
		}

		private sealed class EntityTraitsPacket : Packet
		{
			public EntityTraitsPacket( uint serial, byte rank, ushort traits, uint ownerSerial, bool lockedToOther, string title )
				: base( EnhancedPacketId )
			{
				byte[] tBytes = Encoding.UTF8.GetBytes( title );
				EnsureCapacity( 24 + tBytes.Length );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindEntityTraits );
				m_Stream.Write( serial );
				m_Stream.Write( rank );
				m_Stream.Write( traits );
				m_Stream.Write( ownerSerial );
				m_Stream.Write( (byte)( lockedToOther ? 1 : 0 ) );
				WriteUtf8( m_Stream, title );
			}
		}

		private sealed class WorldTelegraphPacket : Packet
		{
			public WorldTelegraphPacket( byte kind, Point3D loc, byte radiusTiles, ushort durationMs, string label )
				: base( EnhancedPacketId )
			{
				byte[] lBytes = Encoding.UTF8.GetBytes( label );
				EnsureCapacity( 20 + lBytes.Length );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindWorldTelegraph );
				m_Stream.Write( kind );
				m_Stream.Write( (ushort)Math.Max( 0, loc.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, loc.Y ) );
				m_Stream.Write( (sbyte)loc.Z );
				m_Stream.Write( radiusTiles );
				m_Stream.Write( durationMs );
				WriteUtf8( m_Stream, label );
			}
		}

		private sealed class WorldTetherPacket : Packet
		{
			public WorldTetherPacket( byte kind, Point3D src, Point3D dst, ushort durationMs, string hint )
				: base( EnhancedPacketId )
			{
				byte[] hBytes = Encoding.UTF8.GetBytes( hint );
				EnsureCapacity( 26 + hBytes.Length );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindWorldTether );
				m_Stream.Write( kind );
				m_Stream.Write( (ushort)Math.Max( 0, src.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, src.Y ) );
				m_Stream.Write( (sbyte)src.Z );
				m_Stream.Write( (ushort)Math.Max( 0, dst.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, dst.Y ) );
				m_Stream.Write( (sbyte)dst.Z );
				m_Stream.Write( durationMs );
				WriteUtf8( m_Stream, hint );
			}
		}

		private sealed class FogGateStatePacket : Packet
		{
			public FogGateStatePacket(
				bool active, uint gateSerial, Point3D a, Point3D b, bool locked, bool canRequestJoin, byte bossHpPct, string ownerName )
				: base( EnhancedPacketId )
			{
				byte[] oBytes = Encoding.UTF8.GetBytes( ownerName );
				EnsureCapacity( 30 + oBytes.Length );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindFogGateState );
				m_Stream.Write( (byte)( active ? 1 : 0 ) );
				m_Stream.Write( gateSerial );
				m_Stream.Write( (ushort)Math.Max( 0, a.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, a.Y ) );
				m_Stream.Write( (ushort)Math.Max( 0, b.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, b.Y ) );
				m_Stream.Write( (sbyte)a.Z );
				m_Stream.Write( (byte)( locked ? 1 : 0 ) );
				m_Stream.Write( (byte)( canRequestJoin ? 1 : 0 ) );
				m_Stream.Write( bossHpPct );
				WriteUtf8( m_Stream, ownerName );
			}
		}

		private sealed class LootBeamPacket : Packet
		{
			public LootBeamPacket( bool active, uint itemSerial, byte rarity, Point3D loc, string label )
				: base( EnhancedPacketId )
			{
				byte[] lBytes = Encoding.UTF8.GetBytes( label );
				EnsureCapacity( 24 + lBytes.Length );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindLootBeam );
				m_Stream.Write( (byte)( active ? 1 : 0 ) );
				m_Stream.Write( itemSerial );
				m_Stream.Write( rarity );
				m_Stream.Write( (ushort)Math.Max( 0, loc.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, loc.Y ) );
				m_Stream.Write( (sbyte)loc.Z );
				WriteUtf8( m_Stream, label );
			}
		}

		private sealed class AutomapPoiPacket : Packet
		{
			public AutomapPoiPacket( bool clearAll, ushort poiId, byte poiType, Point3D loc, bool active )
				: base( EnhancedPacketId )
			{
				EnsureCapacity( 18 );
				m_Stream.Write( (ushort)SubcommandRiftExpedition );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindAutomapPoi );
				m_Stream.Write( (byte)( clearAll ? 1 : 0 ) );
				m_Stream.Write( poiId );
				m_Stream.Write( poiType );
				m_Stream.Write( (ushort)Math.Max( 0, loc.X ) );
				m_Stream.Write( (ushort)Math.Max( 0, loc.Y ) );
				m_Stream.Write( (byte)( active ? 1 : 0 ) );
			}
		}
	}
}
