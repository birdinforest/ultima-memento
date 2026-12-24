using System;
using Server;
using Server.Multis;
using Server.Network;

namespace Server.Items
{
	public enum NavalAmmoType : byte
	{
		Cannonball = 0,
		Grapeshot = 1,
		FireChainshot = 2,
		ShoreHeavyShell = 3
	}

	public enum NavalImpactType : byte
	{
		WaterSplash = 0,
		WoodHullHit = 1,
		StoneCastleHit = 2,
		ShipSink = 3
	}

	public static class NavalEffectPackets
	{
		private const byte EnhancedPacketId = 0xCE;
		private const ushort SubcommandNavalEffect = 8;
		private const ushort Version = 1;

		private const byte KindCannonVolley = 1;
		private const byte KindImpactBurst = 2;
		private const byte KindShipDamageState = 3;
		private const byte KindRangeOverlay = 4;
		private const byte KindHelmState = 5;
		private const byte KindShipSink = 6;

		public static void SendCannonVolley( Map map, Point3D from, Point3D to, NavalAmmoType ammo, NavalImpactType impact, int flightMs, int peakHeightPx )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( map == null || map == Map.Internal )
				return;

			if ( flightMs < 240 ) flightMs = 240;
			if ( flightMs > 2200 ) flightMs = 2200;
			if ( peakHeightPx < 28 ) peakHeightPx = 28;
			if ( peakHeightPx > 180 ) peakHeightPx = 180;

			// Audible cannon boom at muzzle
			Effects.PlaySound( from, map, ammo == NavalAmmoType.ShoreHeavyShell ? 0x11D : 0x207 );

			Packet pkt = new CannonVolleyPacket( ammo, impact, (ushort)flightMs, (ushort)peakHeightPx, from, to );
			BroadcastInRange( map, from, to, 30, pkt );

			// Schedule matching impact audio when the shell arrives
			Timer.DelayCall( TimeSpan.FromMilliseconds( flightMs ), delegate
			{
				if ( map == null || map == Map.Internal )
					return;

				if ( impact == NavalImpactType.WaterSplash )
					Effects.PlaySound( to, map, 0x026 );
				else if ( impact == NavalImpactType.StoneCastleHit )
					Effects.PlaySound( to, map, 0x307 );
				else
					Effects.PlaySound( to, map, 0x11D );
			} );
		}

		public static void SendImpactBurst( Map map, Point3D loc, NavalImpactType impact, int intensity )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( map == null || map == Map.Internal )
				return;

			if ( intensity < 25 ) intensity = 25;
			if ( intensity > 250 ) intensity = 250;

			if ( impact == NavalImpactType.WaterSplash )
				Effects.PlaySound( loc, map, 0x026 );
			else
				Effects.PlaySound( loc, map, 0x307 );

			Packet pkt = new ImpactBurstPacket( impact, (byte)intensity, loc );
			BroadcastInRange( map, loc, loc, 30, pkt );
		}

		public static void SendShipDamageState( BaseBoat boat, byte stage )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( boat == null || boat.Deleted || boat.Map == null || boat.Map == Map.Internal )
				return;

			Packet pkt = new ShipDamageStatePacket( (uint)(int)boat.Serial, stage );
			BroadcastInRange( boat.Map, boat.Location, boat.Location, 34, pkt );
		}

		public static void SendShipSink( BaseBoat boat, int durationMs, byte sinkStyle )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( boat == null || boat.Deleted || boat.Map == null || boat.Map == Map.Internal )
				return;

			if ( durationMs < 2500 ) durationMs = 2500;
			if ( durationMs > 9000 ) durationMs = 9000;

			Packet pkt = new ShipSinkPacket(
				(uint)(int)boat.Serial,
				(ushort)( boat.ItemID & 0xFFFF ),
				boat.Location,
				(byte)( (int)boat.SailHeading8 & 0x7 ),
				(ushort)( boat.Hue & 0xFFFF ),
				(ushort)durationMs,
				sinkStyle
			);
			BroadcastInRange( boat.Map, boat.Location, boat.Location, 38, pkt );
		}

		public static void SendRangeOverlay( Mobile to, bool active, bool manualMode, uint boatSerial, Point3D origin, int minRange, int maxRange, int autoRange, Direction facing, double autoScatter, double manualScatter )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( to == null || to.Deleted || to.NetState == null )
				return;

			byte flags = (byte)( ( active ? 1 : 0 ) | ( manualMode ? 2 : 0 ) );
			byte minB = (byte)Math.Max( 0, Math.Min( 255, minRange ) );
			byte maxB = (byte)Math.Max( 0, Math.Min( 255, maxRange ) );
			byte autoB = (byte)Math.Max( 0, Math.Min( 255, autoRange ) );
			byte faceB = (byte)( (int)facing & 0x7 );
			byte autoScB = (byte)Math.Max( 0, Math.Min( 255, (int)Math.Round( autoScatter * 10.0 ) ) );
			byte manScB = (byte)Math.Max( 0, Math.Min( 255, (int)Math.Round( manualScatter * 10.0 ) ) );

			to.NetState.Send( new RangeOverlayPacket( flags, boatSerial, origin, minB, maxB, autoB, faceB, autoScB, manScB ) );
		}

		public static void SendHelmState(
			Mobile to,
			BaseBoat boat,
			bool active,
			NavalAmmoType selectedAmmo,
			double portCdSec,
			double portTotalCdSec,
			double starCdSec,
			double starTotalCdSec,
			bool portPerfectReady,
			bool starPerfectReady,
			Direction windDir,
			int windStrengthPct )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( to == null || to.Deleted || to.NetState == null )
				return;

			if ( !active || boat == null || boat.Deleted )
			{
				to.NetState.Send( new HelmStatePacket(
					0, 0, 1, 0, 0, (byte)selectedAmmo,
					(byte)NavalCombat.DefaultAutoFireRange, (byte)NavalCombat.MinShipCannonRange, (byte)NavalCombat.MaxShipCannonRange,
					0, 1, 0, 0, 0, 0, 0, 0, 0, 15, 10, (byte)( (int)windDir & 0x7 ), (byte)Math.Max( 15, Math.Min( 100, windStrengthPct ) ) ) );
				return;
			}

			byte flags = 0x01;
			if ( boat.Anchored ) flags |= 0x02;
			if ( NavalCombat.HasNavalCannons( boat ) ) flags |= 0x04;
			if ( boat.ShowRangeOverlay ) flags |= 0x08;
			if ( portPerfectReady ) flags |= 0x10;
			if ( starPerfectReady ) flags |= 0x20;

			byte tier = (byte)Math.Max( 1, Math.Min( 4, NavalCombat.GetShipQualityTier( boat ) ) );
			byte heading8 = (byte)( (int)boat.SailHeading8 & 0x7 );
			byte throttle = boat.HelmThrottle;
			byte ammoB = (byte)( (int)selectedAmmo & 0x3 );
			byte autoR = (byte)Math.Max( 4, Math.Min( 24, boat.AutoFireRange ) );
			byte minR = (byte)NavalCombat.MinShipCannonRange;
			byte maxR = (byte)NavalCombat.MaxShipCannonRange;
			ushort hull = (ushort)Math.Max( 0, Math.Min( 65535, boat.HullHits ) );
			ushort maxHull = (ushort)Math.Max( 1, Math.Min( 65535, boat.MaxHullHits ) );
			ushort iron = (ushort)Math.Max( 0, Math.Min( 65535, boat.GetAmmoCount( NavalAmmoType.Cannonball ) ) );
			ushort grape = (ushort)Math.Max( 0, Math.Min( 65535, boat.GetAmmoCount( NavalAmmoType.Grapeshot ) ) );
			ushort fire = (ushort)Math.Max( 0, Math.Min( 65535, boat.GetAmmoCount( NavalAmmoType.FireChainshot ) ) );
			ushort pCd = (ushort)Math.Max( 0, Math.Min( 60000, (int)Math.Round( portCdSec * 1000.0 ) ) );
			ushort pTot = (ushort)Math.Max( 0, Math.Min( 60000, (int)Math.Round( portTotalCdSec * 1000.0 ) ) );
			ushort sCd = (ushort)Math.Max( 0, Math.Min( 60000, (int)Math.Round( starCdSec * 1000.0 ) ) );
			ushort sTot = (ushort)Math.Max( 0, Math.Min( 60000, (int)Math.Round( starTotalCdSec * 1000.0 ) ) );
			byte autoSc = (byte)Math.Max( 1, Math.Min( 255, (int)Math.Round( NavalCombat.GetCannonDispersion( boat, false ) * 10.0 ) ) );
			byte manSc = (byte)Math.Max( 1, Math.Min( 255, (int)Math.Round( NavalCombat.GetCannonDispersion( boat, true ) * 10.0 ) ) );
			byte windB = (byte)( (int)windDir & 0x7 );
			byte windPctB = (byte)Math.Max( 15, Math.Min( 100, windStrengthPct ) );

			to.NetState.Send( new HelmStatePacket(
				flags, (uint)(int)boat.Serial, tier, heading8, throttle, ammoB,
				autoR, minR, maxR, hull, maxHull, iron, grape, fire,
				pCd, pTot, sCd, sTot, autoSc, manSc, windB, windPctB ) );
		}

		private static void BroadcastInRange( Map map, Point3D a, Point3D b, int range, Packet packet )
		{
			Point3D mid = new Point3D( ( a.X + b.X ) / 2, ( a.Y + b.Y ) / 2, a.Z );
			int dx = a.X - b.X;
			int dy = a.Y - b.Y;
			int radius = range + (int)Math.Ceiling( Math.Sqrt( dx * dx + dy * dy ) * 0.5 );

			packet.Acquire();
			try
			{
				IPooledEnumerable eable = map.GetClientsInRange( mid, radius );
				foreach ( NetState ns in eable )
				{
					if ( ns != null && ns.Mobile != null )
						ns.Send( packet );
				}
				eable.Free();
			}
			finally
			{
				packet.Release();
			}
		}

		private sealed class CannonVolleyPacket : Packet
		{
			public CannonVolleyPacket( NavalAmmoType ammo, NavalImpactType impact, ushort flightMs, ushort peakPx, Point3D src, Point3D dst )
				: base( EnhancedPacketId )
			{
				EnsureCapacity( 24 );
				m_Stream.Write( (ushort)SubcommandNavalEffect );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindCannonVolley );
				m_Stream.Write( (byte)ammo );
				m_Stream.Write( (byte)impact );
				m_Stream.Write( (ushort)flightMs );
				m_Stream.Write( (ushort)peakPx );
				m_Stream.Write( (ushort)src.X );
				m_Stream.Write( (ushort)src.Y );
				m_Stream.Write( (sbyte)src.Z );
				m_Stream.Write( (ushort)dst.X );
				m_Stream.Write( (ushort)dst.Y );
				m_Stream.Write( (sbyte)dst.Z );
			}
		}

		private sealed class ImpactBurstPacket : Packet
		{
			public ImpactBurstPacket( NavalImpactType impact, byte intensity, Point3D loc )
				: base( EnhancedPacketId )
			{
				EnsureCapacity( 15 );
				m_Stream.Write( (ushort)SubcommandNavalEffect );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindImpactBurst );
				m_Stream.Write( (byte)impact );
				m_Stream.Write( (byte)intensity );
				m_Stream.Write( (ushort)loc.X );
				m_Stream.Write( (ushort)loc.Y );
				m_Stream.Write( (sbyte)loc.Z );
			}
		}

		private sealed class ShipDamageStatePacket : Packet
		{
			public ShipDamageStatePacket( uint serial, byte stage )
				: base( EnhancedPacketId )
			{
				EnsureCapacity( 13 );
				m_Stream.Write( (ushort)SubcommandNavalEffect );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindShipDamageState );
				m_Stream.Write( (int)serial );
				m_Stream.Write( (byte)stage );
			}
		}

		private sealed class RangeOverlayPacket : Packet
		{
			public RangeOverlayPacket( byte flags, uint boatSerial, Point3D origin, byte minRange, byte maxRange, byte autoRange, byte facing, byte autoScatterTenths, byte manualScatterTenths )
				: base( EnhancedPacketId )
			{
				EnsureCapacity( 24 );
				m_Stream.Write( (ushort)SubcommandNavalEffect );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindRangeOverlay );
				m_Stream.Write( flags );
				m_Stream.Write( (int)boatSerial );
				m_Stream.Write( (ushort)origin.X );
				m_Stream.Write( (ushort)origin.Y );
				m_Stream.Write( (sbyte)origin.Z );
				m_Stream.Write( minRange );
				m_Stream.Write( maxRange );
				m_Stream.Write( autoRange );
				m_Stream.Write( facing );
				m_Stream.Write( autoScatterTenths );
				m_Stream.Write( manualScatterTenths );
			}
		}

		private sealed class HelmStatePacket : Packet
		{
			public HelmStatePacket(
				byte flags,
				uint boatSerial,
				byte qualityTier,
				byte heading8,
				byte throttle,
				byte selectedAmmo,
				byte autoRange,
				byte minRange,
				byte maxRange,
				ushort hull,
				ushort maxHull,
				ushort ammoIron,
				ushort ammoGrape,
				ushort ammoFire,
				ushort portCdMs,
				ushort portTotalCdMs,
				ushort starCdMs,
				ushort starTotalCdMs,
				byte autoScatterTenths,
				byte manualScatterTenths,
				byte windDir,
				byte windStrengthPct )
				: base( EnhancedPacketId )
			{
				EnsureCapacity( 44 );
				m_Stream.Write( (ushort)SubcommandNavalEffect );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindHelmState );
				m_Stream.Write( flags );
				m_Stream.Write( (int)boatSerial );
				m_Stream.Write( qualityTier );
				m_Stream.Write( heading8 );
				m_Stream.Write( throttle );
				m_Stream.Write( selectedAmmo );
				m_Stream.Write( autoRange );
				m_Stream.Write( minRange );
				m_Stream.Write( maxRange );
				m_Stream.Write( hull );
				m_Stream.Write( maxHull );
				m_Stream.Write( ammoIron );
				m_Stream.Write( ammoGrape );
				m_Stream.Write( ammoFire );
				m_Stream.Write( portCdMs );
				m_Stream.Write( portTotalCdMs );
				m_Stream.Write( starCdMs );
				m_Stream.Write( starTotalCdMs );
				m_Stream.Write( autoScatterTenths );
				m_Stream.Write( manualScatterTenths );
				m_Stream.Write( windDir );
				m_Stream.Write( windStrengthPct );
			}
		}

		private sealed class ShipSinkPacket : Packet
		{
			public ShipSinkPacket( uint serial, ushort multiGraphic, Point3D loc, byte heading8, ushort hue, ushort durationMs, byte sinkStyle )
				: base( EnhancedPacketId )
			{
				EnsureCapacity( 28 );
				m_Stream.Write( (ushort)SubcommandNavalEffect );
				m_Stream.Write( (ushort)Version );
				m_Stream.Write( (byte)KindShipSink );
				m_Stream.Write( (int)serial );
				m_Stream.Write( multiGraphic );
				m_Stream.Write( (ushort)loc.X );
				m_Stream.Write( (ushort)loc.Y );
				m_Stream.Write( (sbyte)loc.Z );
				m_Stream.Write( heading8 );
				m_Stream.Write( hue );
				m_Stream.Write( durationMs );
				m_Stream.Write( sinkStyle );
				m_Stream.Write( (byte)0 );
			}
		}
	}
}
