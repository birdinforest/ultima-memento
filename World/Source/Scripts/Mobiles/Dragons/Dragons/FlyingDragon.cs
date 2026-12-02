using System;
using System.Collections.Generic;
using Server.Localization;
using Server.Network;
using Server.Regions;

namespace Server.Mobiles
{
	[CorpseName( "a dragon corpse" )]
	public sealed class FlyingDragon : BaseMount
	{
		private const int Ceiling = 120;
		private const int Clearance = 16;
		private const int TakeoffHeight = 10;
		private const int AltitudeStep = 5;
		private const int DescentStepsPerTick = 2;
		private const int LowestMapZ = sbyte.MinValue;
		internal const int TickMilliseconds = 120;

		internal enum Phase : byte { Ground, TakingOff, Hovering, Flying, Ascending, Descending, Landing }
		internal enum Command : byte { Subscribe, Takeoff, Ascend, Descend, Land, FlyTo, Steer, Perform }
		internal enum Gesture : byte { None, Roar, LookAround, Stretch, WingShake, FirePose }

		private Phase m_Phase;
		private DateTime m_PhaseStarted;
		private Map m_RecoveryMap;
		private Point3D m_RecoveryPoint;
		private int m_TargetZ;
		private int m_PathX, m_PathY, m_PathError, m_PathDX, m_PathDY, m_PathSX, m_PathSY;
		private DateTime m_NextHorizontalStep;
		private DateTime m_SteeringUntil;
		private Direction m_SteeringDirection;
		private Gesture m_Gesture;
		private DateTime m_GestureStarted, m_GestureEnds;
		private Point3D m_GesturePosition;
		private Direction m_GestureDirection;
		internal bool ApplyingFlightStep { get; private set; }
		internal bool Airborne { get { return m_Phase != Phase.Ground; } }
		internal Phase FlightPhase { get { return m_Phase; } }
		internal ushort PhaseAge { get { return (ushort)Math.Min( ushort.MaxValue, Math.Max( 0, (DateTime.UtcNow - m_PhaseStarted).TotalMilliseconds ) ); } }
		internal Gesture CurrentGesture
		{
			get
			{
				Mobile rider = Rider;
				return rider != null && DateTime.UtcNow < m_GestureEnds &&
					rider.Location == m_GesturePosition && rider.Direction == m_GestureDirection
					? m_Gesture : Gesture.None;
			}
		}

		internal ushort GestureAge
		{
			get { return (ushort)Math.Min( ushort.MaxValue, Math.Max( 0, (DateTime.UtcNow - m_GestureStarted).TotalMilliseconds ) ); }
		}

		internal uint MountSerial { get { return InternalItem == null ? 0u : (uint)(int)InternalItem.Serial; } }
		public override bool HasBreath { get { return true; } }

		[Constructable]
		public FlyingDragon() : base( "a flying dragon", 0x003D, 585, AIType.AI_Mage, FightMode.Closest, 10, 1, 0.2, 0.4 )
		{
			BaseSoundID = 362;
			Tamable = true;
			ControlSlots = 3;
			MinTameSkill = 93.9;
			SetStr( 796, 825 );
			SetDex( 86, 105 );
			SetInt( 436, 475 );
			SetHits( 478, 495 );
			SetDamage( 16, 22 );
			SetSkill( SkillName.Psychology, 40.1, 50.0 );
			SetSkill( SkillName.Magery, 40.1, 50.0 );
			SetSkill( SkillName.MagicResist, 99.1, 100.0 );
			SetSkill( SkillName.Tactics, 97.6, 100.0 );
			SetSkill( SkillName.FistFighting, 90.1, 92.5 );
			VirtualArmor = 60;
			Fame = 15000;
			Karma = -15000;
			FlyingDragonPackets.Track( this );
		}

		public FlyingDragon( Serial serial ) : base( serial ) { }

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( 0 );
			writer.Write( m_RecoveryMap );
			writer.Write( m_RecoveryPoint );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			reader.ReadInt();
			m_RecoveryMap = reader.ReadMap();
			m_RecoveryPoint = reader.ReadPoint3D();
			FlyingDragonPackets.Track( this );
		}

		public override void OnAfterDelete()
		{
			FlyingDragonPackets.Untrack( this );
			base.OnAfterDelete();
		}

		internal void Handle( PlayerMobile rider, Command command, int x, int y )
		{
			if ( rider != Rider || !CanPilot( rider ) || m_Phase == Phase.Landing )
				return;

			switch ( command )
			{
				case Command.Takeoff:
					if ( Airborne ) return;
					m_TargetZ = Math.Min( rider.Z + TakeoffHeight, Ceiling );
					if ( m_TargetZ <= rider.Z || !CanStand( rider, rider.Location ) )
					{
						Message( rider, "flight.dragon.takeoff_blocked" );
						return;
					}
					for ( int z = rider.Z + 1; z <= m_TargetZ; z++ )
					{
						if ( !CanTraverse( rider, new Point3D( rider.X, rider.Y, z ) ) )
						{
							Message( rider, "flight.dragon.takeoff_blocked" );
							return;
						}
					}
					m_RecoveryPoint = rider.Location;
					m_RecoveryMap = rider.Map;
					SetPhase( Phase.TakingOff );
					break;
				case Command.Ascend:
					if ( !Airborne || rider.Z >= Ceiling ) return;
					m_TargetZ = Math.Min( rider.Z + AltitudeStep, Ceiling );
					SetPhase( Phase.Ascending );
					break;
				case Command.Descend:
				case Command.Land:
					if ( !Airborne ) return;
					m_TargetZ = command == Command.Land ? LowestMapZ : Math.Max( LowestMapZ, rider.Z - AltitudeStep );
					SetPhase( Phase.Descending );
					break;
				case Command.FlyTo:
					Map map = rider.Map;
					if ( !Airborne || x < 0 || y < 0 || x >= map.Width || y >= map.Height ||
						!Utility.InUpdateRange( rider.Location, new Point3D( x, y, rider.Z ) ) )
						return;
					m_SteeringUntil = DateTime.MinValue;
					m_PathX = x;
					m_PathY = y;
					m_PathDX = Math.Abs( x - rider.X );
					m_PathDY = -Math.Abs( y - rider.Y );
					m_PathSX = Math.Sign( x - rider.X );
					m_PathSY = Math.Sign( y - rider.Y );
					m_PathError = m_PathDX + m_PathDY;
					m_NextHorizontalStep = DateTime.UtcNow;
					SetPhase( Phase.Flying );
					break;
				case Command.Perform:
					Perform( rider, (Gesture)x );
					break;
				case Command.Steer:
					if ( x == byte.MaxValue )
					{
						if ( m_SteeringUntil != DateTime.MinValue )
							SetPhase( Phase.Hovering );
					}
					else if ( x >= 0 && x <= (int)Direction.Mask &&
						(m_Phase == Phase.Hovering || m_Phase == Phase.Flying) )
					{
						m_SteeringDirection = (Direction)x;
						m_SteeringUntil = DateTime.UtcNow.AddMilliseconds( 550 );
						SetPhase( Phase.Flying );
					}
					break;
			}
		}

		private void Perform( PlayerMobile rider, Gesture gesture )
		{
			if ( CurrentGesture != Gesture.None || (m_Phase != Phase.Ground && m_Phase != Phase.Hovering) ||
				(m_Phase == Phase.Hovering && gesture != Gesture.FirePose) )
				return;

			// Clip durations from the paired world-model manifest.
			int milliseconds;
			switch ( gesture )
			{
				case Gesture.Roar: milliseconds = 2800; break;
				case Gesture.LookAround: milliseconds = 2880; break;
				case Gesture.Stretch: milliseconds = 3600; break;
				case Gesture.WingShake: milliseconds = 2000; break;
				case Gesture.FirePose: milliseconds = Airborne ? 2000 : 1600; break;
				default: return;
			}

			m_Gesture = gesture;
			m_GesturePosition = rider.Location;
			m_GestureDirection = rider.Direction;
			m_GestureStarted = DateTime.UtcNow;
			m_GestureEnds = m_GestureStarted.AddMilliseconds( milliseconds );
		}

		internal void Tick()
		{
			if ( !Airborne )
				return;

			PlayerMobile rider = Rider as PlayerMobile;
			if ( !CanPilot( rider ) || rider.Map != m_RecoveryMap )
			{
				EndFlight( rider != null && (rider.Map == m_RecoveryMap || rider.Map == Map.Internal) );
				return;
			}

			switch ( m_Phase )
			{
				case Phase.TakingOff:
				case Phase.Ascending:
					if ( rider.Z >= m_TargetZ )
					{
						if ( m_Phase != Phase.TakingOff || PhaseAge >= 1200 )
							SetPhase( Phase.Hovering );
						return;
					}
					Point3D above = new Point3D( rider.X, rider.Y, rider.Z + 1 );
					if ( !TryStep( rider, above ) )
						StopBlocked( rider );
					break;
				case Phase.Flying:
					TickHorizontal( rider );
					break;
				case Phase.Descending:
					for ( int step = 0; step < DescentStepsPerTick && m_Phase == Phase.Descending; step++ )
					{
						if ( rider.Z <= m_TargetZ )
						{
							SetPhase( Phase.Hovering );
							break;
						}
						Point3D below = new Point3D( rider.X, rider.Y, rider.Z - 1 );
						if ( CanStand( rider, below ) )
						{
							if ( !CanEnter( rider, below ) )
								StopBlocked( rider );
							else if ( ApplyStep( rider, below ) )
							{
								m_RecoveryPoint = below;
								SetPhase( Phase.Landing );
							}
							else
								StopBlocked( rider );
						}
						else if ( IsWetSurface( rider.Map, below ) || !TryStep( rider, below ) )
							StopBlocked( rider );
					}
					break;
				case Phase.Landing:
					if ( PhaseAge >= 1800 )
						EndFlight( false );
					break;
			}
		}

		private void TickHorizontal( PlayerMobile rider )
		{
			DateTime now = DateTime.UtcNow;
			bool steering = m_SteeringUntil != DateTime.MinValue;
			if ( (steering && now >= m_SteeringUntil) || (!steering && rider.X == m_PathX && rider.Y == m_PathY) )
			{
				SetPhase( Phase.Hovering );
				return;
			}
			if ( now < m_NextHorizontalStep )
				return;
			m_NextHorizontalStep = now.AddMilliseconds( 240 );

			int x = rider.X, y = rider.Y;
			if ( steering )
				Server.Movement.Movement.Offset( m_SteeringDirection, ref x, ref y );
			else
			{
				int twiceError = 2 * m_PathError;
				if ( twiceError >= m_PathDY ) { m_PathError += m_PathDY; x += m_PathSX; }
				if ( twiceError <= m_PathDX ) { m_PathError += m_PathDX; y += m_PathSY; }
			}

			if ( (x != rider.X && y != rider.Y &&
					(!CanTraverse( rider, new Point3D( x, rider.Y, rider.Z ) ) ||
					 !CanTraverse( rider, new Point3D( rider.X, y, rider.Z ) ))) ||
				!TryStep( rider, new Point3D( x, y, rider.Z ) ) )
			{
				if ( steering )
				{
					if ( Airborne )
						SetPhase( Phase.Hovering );
				}
				else
					StopBlocked( rider );
			}
		}

		private bool CanPilot( PlayerMobile rider )
		{
			return rider != null && rider.Alive && !rider.Deleted && rider.NetState != null &&
				!rider.Frozen && !rider.Paralyzed && !rider.CantWalk && rider.Map != null && rider.Map != Map.Internal &&
				rider.Mount == this && Controlled && ControlMaster == rider && !IsDeadPet;
		}

		private static bool HasClearance( PlayerMobile rider, Point3D point )
		{
			Map map = rider.Map;
			if ( point.Z < LowestMapZ || point.Z > Ceiling || point.X < 0 || point.Y < 0 ||
				point.X >= map.Width || point.Y >= map.Height ||
				!map.CanFit( point.X, point.Y, point.Z, Clearance, true, false, false ) )
				return false;

			int low = 0, average = 0, top = 0;
			map.GetAverageZ( point.X, point.Y, ref low, ref average, ref top );
			if ( point.Z < average )
				return false;

			foreach ( StaticTile tile in map.Tiles.GetStaticTiles( point.X, point.Y, true ) )
			{
				ItemData data = TileData.ItemTable[tile.ID & TileData.MaxItemValue];
				int topZ = tile.Z + Math.Max( 1, (int)data.CalcHeight );
				if ( topZ > point.Z &&
					((data.Flags & TileFlag.Roof) != 0 ||
					 ((data.Flags & TileFlag.Wall) != 0 && point.Z + Clearance > tile.Z)) )
					return false;
			}

			foreach ( Mobile other in map.GetSector( point ).Mobiles )
				if ( other != rider && other.X == point.X && other.Y == point.Y &&
					(other.AccessLevel == AccessLevel.Player || !other.Hidden) &&
					other.Z + Clearance > point.Z && point.Z + Clearance > other.Z )
					return false;

			return true;
		}

		private static bool CanStand( PlayerMobile rider, Point3D point )
		{
			Map map = rider.Map;
			if ( !HasClearance( rider, point ) || IsWetSurface( map, point ) )
				return false;

			if ( map.CanFit( point.X, point.Y, point.Z, Clearance, true, false, true ) )
				return true;

			foreach ( StaticTile tile in map.Tiles.GetStaticTiles( point.X, point.Y, true ) )
			{
				ItemData data = TileData.ItemTable[tile.ID & TileData.MaxItemValue];
				if ( (data.Flags & TileFlag.Roof) != 0 && point.Z == tile.Z + Math.Max( 1, (int)data.CalcHeight ) )
					return true;
			}

			return false;
		}

		private static bool IsWetSurface( Map map, Point3D point )
		{
			foreach ( StaticTile tile in map.Tiles.GetStaticTiles( point.X, point.Y, true ) )
			{
				ItemData data = TileData.ItemTable[tile.ID & TileData.MaxItemValue];
				if ( (data.Flags & TileFlag.Wet) != 0 && tile.Z + data.CalcHeight == point.Z )
					return true;
			}
			foreach ( Item item in map.GetSector( point ).Items )
				if ( item.AtWorldPoint( point.X, point.Y ) && item.ItemID <= TileData.MaxItemValue &&
					(item.ItemData.Flags & TileFlag.Wet) != 0 && item.Z + item.ItemData.CalcHeight == point.Z )
					return true;
			var land = map.Tiles.GetLandTile( point.X, point.Y );
			int low = 0, average = 0, top = 0;
			map.GetAverageZ( point.X, point.Y, ref low, ref average, ref top );
			return point.Z == average && (TileData.LandTable[land.ID & TileData.MaxLandValue].Flags & TileFlag.Wet) != 0;
		}

		private static bool CanEnter( PlayerMobile rider, Point3D point )
		{
			Region destination = Region.Find( point, rider.Map );
			if ( MySettings.S_NoMountsInCertainRegions && AnimalTrainer.IsNoMountRegion( rider, destination ) )
				return false;

			for ( Region region = destination; region != null; region = region.Parent )
			{
				HouseRegion house = region as HouseRegion;
				if ( house != null && !house.IsDragonFlightExterior( point ) )
					return false;
			}

			Direction direction = FlightDirection( rider, point );
			return Region.CanMove( rider, direction, point, rider.Location, rider.Map );
		}

		private static Direction FlightDirection( Mobile rider, Point3D point )
		{
			return point.X == rider.X && point.Y == rider.Y ? rider.Direction : Utility.GetDirection( rider.Location, point );
		}

		private static bool CanTraverse( PlayerMobile rider, Point3D point )
		{
			return HasClearance( rider, point ) && CanEnter( rider, point );
		}

		private bool TryStep( PlayerMobile rider, Point3D point )
		{
			return CanTraverse( rider, point ) && ApplyStep( rider, point );
		}

		private bool ApplyStep( PlayerMobile rider, Point3D point )
		{
			ApplyingFlightStep = true;
			try
			{
				rider.Direction = FlightDirection( rider, point );
				rider.SetLocation( point, true );
				if ( rider.Map == m_RecoveryMap && rider.Location == point && Airborne )
					return true;
			}
			finally { ApplyingFlightStep = false; }

			EndFlight( false );
			return false;
		}

		private void StopBlocked( Mobile rider )
		{
			if ( !Airborne )
				return;
			SetPhase( Phase.Hovering );
			Message( rider, "flight.dragon.path_blocked" );
		}

		private void SetPhase( Phase phase )
		{
			if ( phase != Phase.Flying )
				m_SteeringUntil = DateTime.MinValue;
			if ( m_Phase != phase )
			{
				m_Phase = phase;
				m_Gesture = Gesture.None;
				m_PhaseStarted = DateTime.UtcNow;
			}
		}

		internal void EndFlight( bool recover )
		{
			Map map = m_RecoveryMap;
			Point3D point = m_RecoveryPoint;
			bool alreadyOnSurface = m_Phase == Phase.Landing;
			m_RecoveryMap = null;
			m_RecoveryPoint = Point3D.Zero;
			SetPhase( Phase.Ground );
			m_Gesture = Gesture.None;
			if ( !recover || alreadyOnSurface || map == null || map == Map.Internal )
				return;

			Mobile rider = Rider;
			if ( rider != null && !rider.Deleted )
			{
				if ( rider.Map == map && rider.Location != point )
				{
					bool applying = ApplyingFlightStep;
					ApplyingFlightStep = true;
					try { rider.SetLocation( point, true ); }
					finally { ApplyingFlightStep = applying; }
				}
				else if ( rider.Map == Map.Internal && rider.LogoutMap == map )
					rider.LogoutLocation = point;
			}
			else if ( !Deleted && Map == map )
				SetLocation( point, true );
		}

		private static void Message( Mobile rider, string key )
		{
			rider.SendMessage( StringCatalog.ResolveByKey( rider.Account, key ) );
		}
	}
}
