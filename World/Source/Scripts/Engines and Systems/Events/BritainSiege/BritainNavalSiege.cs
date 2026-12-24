using System;
using System.Collections.Generic;
using Server;
using Server.Commands;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Multis;
using Server.Network;

namespace Server.Events
{
	public enum SiegeShipRole
	{
		Bombardment,
		LandingCraft,
		Flagship
	}

	public static partial class BritainNavalSiege
	{
		public static readonly Map SiegeMap = Map.Sosaria;

		// Verified Britain Castle eastern sea-wall targets & waterfront positions on Map.Sosaria (map1)
		private static readonly Point3D[] CastleTargets = new Point3D[]
		{
			new Point3D( 3018, 934, 16 ),
			new Point3D( 3018, 950, 16 ),
			new Point3D( 3018, 962, 16 )
		};

		private static readonly Point3D CastleGateSpot = new Point3D( 3025, 950, 0 );
		private static readonly Point3D QuartermasterSpot = new Point3D( 3035, 992, 1 );

		private static readonly Point3D[] ShoreBatterySpots = new Point3D[]
		{
			new Point3D( 3032, 932, 0 ),
			new Point3D( 3034, 945, 0 ),
			new Point3D( 3036, 962, 0 ),
			new Point3D( 3038, 996, 1 )
		};

		private static readonly Point3D[] PlayerLaunchSpots = new Point3D[]
		{
			new Point3D( 3052, 937, -5 ),
			new Point3D( 3052, 929, -5 ),
			new Point3D( 3058, 921, -5 ),
			new Point3D( 3050, 945, -5 )
		};

		private static readonly Point3D[] SupplySpawnSpots = new Point3D[]
		{
			new Point3D( 3030, 976, 0 ),
			new Point3D( 3033, 986, 0 ),
			new Point3D( 3028, 994, 0 ),
			new Point3D( 3024, 968, 0 ),
			new Point3D( 3027, 948, 0 ),
			new Point3D( 3029, 938, 0 )
		};

		private const int MaxCastleIntegrity = 1000;
		internal const int RequiredWood = 4;
		internal const int RequiredIron = 2;
		internal const int RequiredCloth = 2;
		internal const int WoodPerSupply = 20;
		internal const int IronPerSupply = 15;
		internal const int ClothPerSupply = 15;
		private const int MaxLogisticsScorePerMatch = 300;
		private const int MinRewardScore = 50;

		private static bool m_Active;
		private static int m_Wave;
		private static int m_CastleIntegrity = MaxCastleIntegrity;
		private static int m_ShipsSunk;
		private static int m_RaidersSlain;
		private static DateTime m_WaveNextCheck;
		private static DateTime m_NextSupplyRespawn;
		private static Timer m_TickTimer;
		private static BritainHarborQuartermaster m_Quartermaster;

		private static readonly List<EnemySiegeVessel> m_Vessels = new List<EnemySiegeVessel>();
		private static readonly List<ShoreBatteryCannon> m_ShoreCannons = new List<ShoreBatteryCannon>();
		private static readonly List<Item> m_SupplyNodes = new List<Item>();
		private static readonly List<BaseCreature> m_LandedRaiders = new List<BaseCreature>();
		private static readonly List<BaseBoat> m_EventPlayerShips = new List<BaseBoat>();
		private static readonly Dictionary<Serial, PlayerSiegeProgress> m_Players = new Dictionary<Serial, PlayerSiegeProgress>();

		public static bool IsActive { get { return m_Active; } }
		public static int CurrentWave { get { return m_Wave; } }
		public static int CastleIntegrity { get { return m_CastleIntegrity; } }
		public static int CastleIntegrityMax { get { return MaxCastleIntegrity; } }
		public static int ShipsSunk { get { return m_ShipsSunk; } }
		public static int RaidersSlain { get { return m_RaidersSlain; } }
		public static int ActiveEnemyShips { get { return m_Vessels.Count; } }

		public static void Initialize()
		{
			if ( !GameplayFeatures.BritainNavalSiege )
				return;

			CommandSystem.Register( "BritainSiege", AccessLevel.GameMaster, new CommandEventHandler( OnCommand ) );
			NavalCombat.OnShipDamaged += HandleShipDamaged;
			Timer.DelayCall( TimeSpan.FromSeconds( 1.0 ), new TimerCallback( EnsureQuartermaster ) );
		}

		private static void OnCommand( CommandEventArgs e )
		{
			Mobile from = e.Mobile;
			if ( !GameplayFeatures.CanUseBritainSiege( from ) )
				return;

			string sub = e.Arguments.Length > 0 ? e.Arguments[0].ToLowerInvariant() : "status";
			if ( sub == "start" )
			{
				if ( StartSiege( from ) )
					from.SendMessage( 0x44, StringCatalog.ResolveByKey( from.Account, "siege.cmd.started" ) );
				else
					from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "siege.cmd.already_running" ) );
			}
			else if ( sub == "stop" )
			{
				StopSiege( false, "stopped" );
				from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "siege.cmd.stopped" ) );
			}
			else if ( sub == "join" || sub == "go" )
			{
				from.MoveToWorld( new Point3D( 3036, 990, 0 ), SiegeMap );
				from.CloseGump( typeof( BritainSiegeGump ) );
				from.SendGump( new BritainSiegeGump( from ) );
			}
			else if ( sub == "shop" )
			{
				from.CloseGump( typeof( NavalRewardShopGump ) );
				from.SendGump( new NavalRewardShopGump( from, 0 ) );
			}
			else if ( sub == "quartermaster" || sub == "npc" )
			{
				EnsureQuartermaster();
				from.SendMessage( 0x44, "Harbor Quartermaster stationed at Britain Docks (3035, 992, 0)." );
			}
			else
			{
				from.CloseGump( typeof( BritainSiegeGump ) );
				from.SendGump( new BritainSiegeGump( from ) );
			}
		}

		public static void EnsureQuartermaster()
		{
			if ( !GameplayFeatures.BritainNavalSiege )
				return;

			if ( m_Quartermaster != null && !m_Quartermaster.Deleted )
			{
				if ( m_Quartermaster.Map != SiegeMap || m_Quartermaster.Location != QuartermasterSpot )
					m_Quartermaster.MoveToWorld( QuartermasterSpot, SiegeMap );
				return;
			}

			foreach ( Mobile m in World.Mobiles.Values )
			{
				BritainHarborQuartermaster existing = m as BritainHarborQuartermaster;
				if ( existing != null && !existing.Deleted )
				{
					m_Quartermaster = existing;
					if ( m_Quartermaster.Map != SiegeMap || m_Quartermaster.Location != QuartermasterSpot )
						m_Quartermaster.MoveToWorld( QuartermasterSpot, SiegeMap );
					return;
				}
			}

			m_Quartermaster = new BritainHarborQuartermaster();
			m_Quartermaster.MoveToWorld( QuartermasterSpot, SiegeMap );
		}

		// A sinking ship leaves m_Vessels before the 5.5s animation and salvage callbacks finish.
		// Retain only objects explicitly created by this encounter, never sweep the harbour.
		private static readonly HashSet<Item> m_WaveObjects = new HashSet<Item>();
		internal static int DebugGeneration { get; private set; }

		internal static bool TracksShip( BaseBoat boat )
		{
			return boat != null && m_WaveObjects.Contains( boat );
		}

		internal static void TrackWreckage( BaseBoat boat, Item item )
		{
			if ( TracksShip( boat ) )
				m_WaveObjects.Add( item );
		}

		public static bool DebugJumpToWave( Mobile from, int wave )
		{
			if ( !GameplayFeatures.CanUseBritainSiege( from ) || from.AccessLevel < AccessLevel.GameMaster || wave < 0 || wave > 3 )
				return false;

			// Refuse before mutating anything if an enemy hull has changed hands or holds cargo.
			foreach ( Item item in m_WaveObjects )
			{
				BaseBoat boat = item as BaseBoat;
				if ( boat != null && !boat.Deleted && ( !boat.IsManagedWarship || boat.Owner != null ||
					( boat.Hold != null && boat.Hold.Items.Count > 0 ) ) )
					return false;
			}

			++DebugGeneration;
			foreach ( Item item in m_WaveObjects )
			{
				if ( item.Deleted || item.Parent != null )
					continue;

				BaseBoat boat = item as BaseBoat;
				if ( boat != null )
				{
					// Cancel the client-side sinking pose before removing the old hull.
					NavalEffectPackets.SendShipDamageState( boat, 0 );
					foreach ( IEntity aboard in boat.GetMovingEntities() )
					{
						PlayerMobile player = aboard as PlayerMobile;
						if ( player != null && !player.Deleted )
							player.MoveToWorld( new Point3D( 3036, 990, 0 ), SiegeMap );
					}
				}
				item.Delete();
			}
			m_WaveObjects.Clear();

			// Never call StopSiege here: no settlement or duplicate tick timer.
			// A live match retains its participants, their ships and their progress.
			if ( !m_Active )
				StartSiegeCore( false );
			else
			{
				CleanupAllEntities();
				SpawnShoreBatteries();
				SpawnSupplyNodes();
				m_NextSupplyRespawn = DateTime.UtcNow + TimeSpan.FromSeconds( 25.0 );
			}

			m_CastleIntegrity = MaxCastleIntegrity;
			m_Wave = wave;
			if ( wave > 0 )
				SpawnWave( wave );
			m_WaveNextCheck = DateTime.UtcNow + TimeSpan.FromSeconds( wave == 0 ? PreparationSeconds : 10.0 );
			MobilizeCity();
			return true;
		}

		public static bool StartSiege( Mobile starter )
		{
			return GameplayFeatures.CanUseBritainSiege( starter ) && StartSiegeCore( true );
		}

		private const double PreparationSeconds = 45.0;

		private static bool StartSiegeCore( bool mobilize )
		{
			if ( m_Active )
				return false;

			CleanupAllEntities();

			m_Active = true;
			m_Wave = 0;
			m_CastleIntegrity = MaxCastleIntegrity;
			m_ShipsSunk = 0;
			m_RaidersSlain = 0;
			m_Players.Clear();
			m_EventPlayerShips.Clear();

			EnsureQuartermaster();
			SpawnShoreBatteries();
			SpawnSupplyNodes();

			BroadcastLocalized( "siege.announce.start" );

			m_WaveNextCheck = DateTime.UtcNow + TimeSpan.FromSeconds( PreparationSeconds );
			m_NextSupplyRespawn = DateTime.UtcNow + TimeSpan.FromSeconds( 25.0 );

			if ( m_TickTimer != null )
				m_TickTimer.Stop();

			m_TickTimer = Timer.DelayCall( TimeSpan.FromMilliseconds( 350 ), TimeSpan.FromMilliseconds( 350 ), new TimerCallback( OnTick ) );
			if ( mobilize )
				MobilizeCity();
			return true;
		}

		public static void StopSiege( bool victory, string reasonKey )
		{
			if ( !m_Active )
				return;

			m_Active = false;
			++DebugGeneration;
			RecallCity( reasonKey == "defeat" );
			if ( m_TickTimer != null )
			{
				m_TickTimer.Stop();
				m_TickTimer = null;
			}

			if ( victory )
			{
				BroadcastLocalized( "siege.announce.victory" );
				DistributeRewards( true );
			}
			else if ( reasonKey == "defeat" )
			{
				BroadcastLocalized( "siege.announce.defeat" );
				DistributeRewards( false );
			}

			CleanupAllEntities();
		}

		public static PlayerSiegeProgress GetProgress( Mobile from )
		{
			if ( from == null )
				return null;

			PlayerSiegeProgress prog;
			if ( !m_Players.TryGetValue( from.Serial, out prog ) )
			{
				prog = new PlayerSiegeProgress();
				m_Players[from.Serial] = prog;
			}
			return prog;
		}

		private static int AddLogisticsScore( Mobile from, PlayerSiegeProgress prog, int rawPoints )
		{
			if ( prog == null || rawPoints <= 0 )
				return 0;

			int room = MaxLogisticsScorePerMatch - prog.LogisticsScore;
			if ( room <= 0 )
			{
				if ( from != null && !prog.NotifiedLogisticsCap )
				{
					prog.NotifiedLogisticsCap = true;
					from.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( from.Account, "siege.msg.logistics_cap", MaxLogisticsScorePerMatch ) );
				}
				return 0;
			}

			int granted = Math.Min( room, rawPoints );
			prog.LogisticsScore += granted;
			prog.Score += granted;
			return granted;
		}

		public static void RecordSupplyGathered( Mobile from, SiegeSupplyKind kind, int amount )
		{
			if ( !m_Active || !GameplayFeatures.CanUseBritainSiege( from ) || amount <= 0 )
				return;

			PlayerSiegeProgress prog = GetProgress( from );
			if ( kind == SiegeSupplyKind.Timber ) prog.Wood += amount;
			else if ( kind == SiegeSupplyKind.Iron ) prog.Iron += amount;
			else if ( kind == SiegeSupplyKind.Sailcloth ) prog.Cloth += amount;

			AddLogisticsScore( from, prog, amount * 15 );
			from.PlaySound( 0x23D );
			from.SendMessage(
				0x44,
				StringCatalog.ResolveFormatByKey(
					from.Account,
					"siege.msg.supply_progress",
					prog.Wood, RequiredWood,
					prog.Iron, RequiredIron,
					prog.Cloth, RequiredCloth
				)
			);
		}

		public static bool TryTurnInBackpackResources( Mobile from )
		{
			if ( !m_Active || !GameplayFeatures.CanUseBritainSiege( from ) || from.Backpack == null )
				return false;

			PlayerSiegeProgress prog = GetProgress( from );
			int added = 0;

			if ( prog.Wood < RequiredWood && ( from.Backpack.ConsumeTotal( typeof( BaseWoodBoard ), WoodPerSupply ) || from.Backpack.ConsumeTotal( typeof( BaseLog ), WoodPerSupply ) ) )
			{
				prog.Wood++;
				added++;
			}
			if ( prog.Iron < RequiredIron && from.Backpack.ConsumeTotal( typeof( BaseIngot ), IronPerSupply ) )
			{
				prog.Iron++;
				added++;
			}
			if ( prog.Cloth < RequiredCloth && from.Backpack.ConsumeTotal( typeof( BaseFabric ), ClothPerSupply ) )
			{
				prog.Cloth++;
				added++;
			}

			if ( added > 0 )
			{
				AddLogisticsScore( from, prog, added * 20 );
				from.PlaySound( 0x23D );
				from.SendMessage(
					0x44,
					StringCatalog.ResolveFormatByKey(
						from.Account,
						"siege.msg.supply_progress",
						prog.Wood, RequiredWood,
						prog.Iron, RequiredIron,
						prog.Cloth, RequiredCloth
					)
				);
				return true;
			}

			from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "siege.msg.no_pack_supplies" ) );
			return false;
		}

		public static bool TryBuildAndLaunchWarship( Mobile from )
		{
			if ( !m_Active || !GameplayFeatures.CanUseBritainSiege( from ) || !from.Alive )
				return false;

			PlayerSiegeProgress prog = GetProgress( from );
			if ( prog.Wood < RequiredWood || prog.Iron < RequiredIron || prog.Cloth < RequiredCloth )
			{
				from.SendMessage(
					0x22,
					StringCatalog.ResolveFormatByKey(
						from.Account,
						"siege.msg.need_more_supplies",
						Math.Max( 0, RequiredWood - prog.Wood ),
						Math.Max( 0, RequiredIron - prog.Iron ),
						Math.Max( 0, RequiredCloth - prog.Cloth )
					)
				);
				return false;
			}

			Point3D launchLoc = Point3D.Zero;
			for ( int i = 0; i < PlayerLaunchSpots.Length; i++ )
			{
				Point3D p = PlayerLaunchSpots[i];
				SmallBoat probe = new SmallBoat();
				bool fits = probe.CanFit( p, SiegeMap, probe.EastID );
				probe.Delete();
				if ( fits )
				{
					launchLoc = p;
					break;
				}
			}

			if ( launchLoc == Point3D.Zero )
				launchLoc = PlayerLaunchSpots[0];

			prog.Wood -= RequiredWood;
			prog.Iron -= RequiredIron;
			prog.Cloth -= RequiredCloth;
			AddLogisticsScore( from, prog, 120 );

			SmallDragonBoat warship = new SmallDragonBoat();
			warship.Owner = from;
			warship.ShipName = from.Name + "'s War Sloop";
			warship.MaxHullHits = 420;
			warship.HullHits = 420;
			warship.MoveToWorld( launchLoc, SiegeMap );
			warship.SetFacing( Direction.East );
			warship.Anchored = false;
			NavalCombat.EquipNavalCannons( warship );
			m_EventPlayerShips.RemoveAll( delegate( BaseBoat ship ) { return ship.Deleted; } );
			m_EventPlayerShips.Add( warship );

			// Board the captain directly at the helm!
			from.MoveToWorld( new Point3D( warship.X, warship.Y, warship.Z + 3 ), SiegeMap );
			from.PlaySound( 0x026 );
			from.SendMessage( 0x44, StringCatalog.ResolveByKey( from.Account, "siege.msg.warship_launched" ) );

			from.CloseGump( typeof( NavalHelmGump ) );
			from.SendGump( new NavalHelmGump( from, warship ) );
			return true;
		}

		private static void OnTick()
		{
			if ( !m_Active )
				return;

			DateTime now = DateTime.UtcNow;

			if ( now >= m_NextChart )
				UpdateChart( now );

			// Maintain coastal resource piles so players always have supplies to build warships
			if ( now >= m_NextSupplyRespawn )
			{
				m_NextSupplyRespawn = now + TimeSpan.FromSeconds( 22.0 );
				SpawnSupplyNodes();
			}

			// Update all enemy warships (smooth sailing, castle shelling, counter-battery & landings)
			for ( int i = m_Vessels.Count - 1; i >= 0; --i )
			{
				EnemySiegeVessel v = m_Vessels[i];
				if ( v.Boat == null || v.Boat.Deleted || v.Boat.HullHits <= 0 || v.Boat.IsSinking )
				{
					CleanupVesselDeckCrew( v );
					m_Vessels.RemoveAt( i );
					continue;
				}

				TickVessel( v, now );
			}

			// Cleanup dead landed raiders & check Sapper detonations at Castle Gate
			for ( int i = m_LandedRaiders.Count - 1; i >= 0; --i )
			{
				BaseCreature bc = m_LandedRaiders[i];
				if ( bc == null || bc.Deleted || !bc.Alive )
				{
					m_LandedRaiders.RemoveAt( i );
					continue;
				}

				SiegePowderSapper sapper = bc as SiegePowderSapper;
				if ( sapper != null && sapper.InRange( CastleGateSpot, 3 ) )
				{
					NavalEffectPackets.SendImpactBurst( SiegeMap, CastleGateSpot, NavalImpactType.StoneCastleHit, 160 );
					DamageCastle( 90 );
					sapper.Delete();
					m_LandedRaiders.RemoveAt( i );
				}
			}

			if ( m_CastleIntegrity <= 0 )
			{
				StopSiege( false, "defeat" );
				return;
			}

			// Advance waves when current wave ships are cleared
			if ( m_Vessels.Count == 0 && now >= m_WaveNextCheck )
			{
				if ( m_Wave < 3 )
				{
					m_Wave++;
					SpawnWave( m_Wave );
					UpdateChart( now );
					m_WaveNextCheck = now + TimeSpan.FromSeconds( 10.0 );
				}
				else if ( m_LandedRaiders.Count == 0 )
				{
					StopSiege( true, "victory" );
				}
			}
		}

		private static void SpawnWave( int wave )
		{
			m_WaveObjects.RemoveWhere( delegate( Item item ) { return item.Deleted || item.Parent != null; } );
			if ( wave == 1 )
			{
				BroadcastLocalized( "siege.announce.wave1" );
				SpawnEnemyVessel( SiegeShipRole.Bombardment, new Point3D( 3106, 921, -5 ), new Point3D( 3070, 929, -5 ), 420 );
				SpawnEnemyVessel( SiegeShipRole.LandingCraft, new Point3D( 3108, 937, -5 ), new Point3D( 3046, 933, -5 ), 280 );
			}
			else if ( wave == 2 )
			{
				BroadcastLocalized( "siege.announce.wave2" );
				SpawnEnemyVessel( SiegeShipRole.Bombardment, new Point3D( 3112, 913, -5 ), new Point3D( 3068, 921, -5 ), 620 );
				SpawnEnemyVessel( SiegeShipRole.Bombardment, new Point3D( 3114, 945, -5 ), new Point3D( 3074, 945, -5 ), 620 );
				SpawnEnemyVessel( SiegeShipRole.LandingCraft, new Point3D( 3106, 929, -5 ), new Point3D( 3046, 935, -5 ), 340 );
			}
			else
			{
				BroadcastLocalized( "siege.announce.wave3" );
				SpawnEnemyVessel( SiegeShipRole.Flagship, new Point3D( 3116, 929, -5 ), new Point3D( 3072, 932, -5 ), 1450 );
				SpawnEnemyVessel( SiegeShipRole.Bombardment, new Point3D( 3110, 913, -5 ), new Point3D( 3066, 918, -5 ), 520 );
				SpawnEnemyVessel( SiegeShipRole.LandingCraft, new Point3D( 3110, 953, -5 ), new Point3D( 3048, 937, -5 ), 360 );
			}
		}

		private static void SpawnEnemyVessel( SiegeShipRole role, Point3D spawnLoc, Point3D targetStation, int hullHp )
		{
			BaseBoat boat;
			if ( role == SiegeShipRole.Flagship )
			{
				boat = new GalleonLarge();
				boat.Hue = 0x455;
				boat.ShipName = "The Black Sovereign";
			}
			else if ( role == SiegeShipRole.Bombardment )
			{
				boat = new GalleonBarbarian();
				boat.Hue = 0x485;
				boat.ShipName = "Corsair Bombardment Galleon";
			}
			else
			{
				boat = new SmallBoat();
				boat.Hue = 0x497;
				boat.ShipName = "Corsair Landing Cutter";
			}

			boat.IsManagedWarship = true;
			boat.MaxHullHits = hullHp;
			boat.HullHits = hullHp;
			boat.Anchored = false;
			boat.MoveToWorld( spawnLoc, SiegeMap );
			boat.SetFacing( Direction.West );
			NavalCombat.EquipNavalCannons( boat );

			EnemySiegeVessel vessel = new EnemySiegeVessel();
			vessel.Role = role;
			vessel.Boat = boat;
			vessel.Station = targetStation;
			vessel.PatrolDir = 1;
			vessel.NextMove = DateTime.UtcNow + TimeSpan.FromMilliseconds( 450 );
			vessel.NextFire = DateTime.UtcNow + TimeSpan.FromSeconds( 4.0 );
			SpawnDeckCrew( vessel );
			m_Vessels.Add( vessel );
			m_WaveObjects.Add( boat );
		}

		private static void SpawnDeckCrew( EnemySiegeVessel v )
		{
			if ( v == null || v.Boat == null || v.Boat.Deleted )
				return;

			BaseBoat boat = v.Boat;
			if ( v.Role == SiegeShipRole.Flagship )
			{
				AddDeckCrewMember( v, new SiegeDeckGunner(), 0 );
				AddDeckCrewMember( v, new SiegeDeckGunner(), 1 );
				AddDeckCrewMember( v, new SiegeDeckArcher(), -1 );
				v.InitialGunners = 2;
			}
			else if ( v.Role == SiegeShipRole.Bombardment )
			{
				AddDeckCrewMember( v, new SiegeDeckGunner(), 0 );
				AddDeckCrewMember( v, new SiegeDeckGunner(), 1 );
				v.InitialGunners = 2;
			}
			else
			{
				AddDeckCrewMember( v, new SiegeDeckArcher(), 0 );
				AddDeckCrewMember( v, new SiegeDeckArcher(), -1 );
				v.InitialGunners = 0;
			}
		}

		private static void AddDeckCrewMember( EnemySiegeVessel v, BaseCreature crew, int forwardSlot )
		{
			BaseBoat boat = v.Boat;
			int fx = 0, fy = 0;
			Movement.Movement.Offset( boat.Facing, ref fx, ref fy );
			Point3D loc = new Point3D( boat.X + fx * forwardSlot, boat.Y + fy * forwardSlot, boat.Z + 3 );
			crew.Home = loc;
			crew.RangeHome = 1;
			crew.MoveToWorld( loc, SiegeMap );
			v.DeckCrew.Add( crew );
			v.DeckCrewSlots.Add( forwardSlot );
		}

		private static void SyncVesselDeckCrew( EnemySiegeVessel v )
		{
			BaseBoat boat = v.Boat;
			if ( boat == null || boat.Deleted )
				return;

			int fx = 0, fy = 0;
			Movement.Movement.Offset( boat.Facing, ref fx, ref fy );
			for ( int i = v.DeckCrew.Count - 1; i >= 0; --i )
			{
				BaseCreature crew = v.DeckCrew[i];
				if ( crew == null || crew.Deleted || !crew.Alive )
					continue;

				int slot = i < v.DeckCrewSlots.Count ? v.DeckCrewSlots[i] : 0;
				Point3D target = new Point3D( boat.X + fx * slot, boat.Y + fy * slot, boat.Z + 3 );
				crew.Home = target;
				if ( !boat.Contains( crew ) || crew.Map != SiegeMap || NavalCombat.Distance2D( crew.Location, target ) > 2.5 )
				{
					crew.MoveToWorld( target, SiegeMap );
				}
			}
		}

		private static int CountLivingDeckGunners( EnemySiegeVessel v )
		{
			int alive = 0;
			for ( int i = 0; i < v.DeckCrew.Count; i++ )
			{
				BaseCreature crew = v.DeckCrew[i];
				if ( crew is SiegeDeckGunner && !crew.Deleted && crew.Alive )
					alive++;
			}
			return alive;
		}

		private static void CleanupVesselDeckCrew( EnemySiegeVessel v )
		{
			if ( v == null )
				return;

			for ( int i = v.DeckCrew.Count - 1; i >= 0; --i )
			{
				BaseCreature crew = v.DeckCrew[i];
				if ( crew != null && !crew.Deleted )
					crew.Delete();
			}
			v.DeckCrew.Clear();
			v.DeckCrewSlots.Clear();
		}

		private static void TickVessel( EnemySiegeVessel v, DateTime now )
		{
			BaseBoat boat = v.Boat;
			if ( boat == null || boat.Deleted || boat.IsSinking )
				return;

			// 1. Smooth sailing movement
			if ( now >= v.NextMove )
			{
				int moveIntervalMs = v.Role == SiegeShipRole.LandingCraft ? 360 : ( v.Role == SiegeShipRole.Flagship ? 520 : 440 );
				v.NextMove = now + TimeSpan.FromMilliseconds( moveIntervalMs );

				if ( !v.ReachedStation )
				{
					int dx = v.Station.X - boat.X;
					int dy = v.Station.Y - boat.Y;

					if ( Math.Abs( dx ) <= 2 && Math.Abs( dy ) <= 2 )
					{
						v.ReachedStation = true;
						if ( v.Role == SiegeShipRole.LandingCraft && !v.DeployedTroops )
						{
							DeployLandingParty( v );
						}
					}
					else
					{
						Direction stepDir = ComputeStepDirection( dx, dy );
						if ( !boat.StepSmoothWorld( stepDir, moveIntervalMs ) )
						{
							// If blocked near shore on a landing craft, deploy troops immediately!
							if ( v.Role == SiegeShipRole.LandingCraft && boat.X <= 3056 && !v.DeployedTroops )
							{
								v.ReachedStation = true;
								DeployLandingParty( v );
							}
							else
							{
								// Try slight north/south sidestep around obstacles
								boat.StepSmoothWorld( v.PatrolDir > 0 ? Direction.South : Direction.North, moveIntervalMs );
							}
						}
					}
				}
				else if ( v.Role != SiegeShipRole.LandingCraft )
				{
					// Bombardment galleons & Flagship gracefully cruise north-south broadside to Britain Castle!
					if ( boat.Facing != Direction.North && boat.Facing != Direction.South )
						boat.SetFacing( Direction.South );

					if ( boat.Y <= 913 ) v.PatrolDir = 1;
					else if ( boat.Y >= 948 ) v.PatrolDir = -1;

					Direction patrol = v.PatrolDir > 0 ? Direction.South : Direction.North;
					if ( !boat.StepSmoothWorld( patrol, moveIntervalMs ) )
						v.PatrolDir = -v.PatrolDir;
				}
			}

			// Keep enemy deck gunners & archers anchored on deck as the warship moves
			SyncVesselDeckCrew( v );

			// 2. Cannon bombardment & ship-to-ship dueling
			if ( now >= v.NextFire && v.Role != SiegeShipRole.LandingCraft )
			{
				double fireCd = v.Role == SiegeShipRole.Flagship ? 3.8 : 5.2;
				if ( v.InitialGunners > 0 )
				{
					int livingGunners = CountLivingDeckGunners( v );
					if ( livingGunners <= 0 )
						fireCd *= 1.95;
					else if ( livingGunners < v.InitialGunners )
						fireCd *= 1.40;
				}
				v.NextFire = now + TimeSpan.FromSeconds( fireCd );

				// Check if a player warship is dueling nearby first!
				BaseBoat playerShip = FindNearestPlayerShip( boat, NavalCombat.MaxShipCannonRange );
				if ( playerShip != null && Utility.RandomDouble() < 0.65 )
				{
					int shots = v.Role == SiegeShipRole.Flagship ? 2 : 1;
					for ( int s = 0; s < shots; s++ )
					{
						Point3D aim = new Point3D(
							playerShip.X + Utility.RandomMinMax( -2, 2 ),
							playerShip.Y + Utility.RandomMinMax( -2, 2 ),
							playerShip.Z + 3
						);
						Timer.DelayCall( TimeSpan.FromMilliseconds( s * 220 ), delegate
						{
							if ( !boat.Deleted )
								NavalCombat.LaunchCannonShot( null, boat, new Point3D( boat.X, boat.Y, boat.Z + 8 ), SiegeMap, aim, NavalAmmoType.Cannonball, false );
						} );
					}
				}
				else if ( boat.X <= 3088 )
				{
					// Shell Britain Castle walls with dramatic parabolic fire!
					Point3D wallTarget = CastleTargets[Utility.Random( CastleTargets.Length )];
					Point3D aim = new Point3D( wallTarget.X + Utility.RandomMinMax( -1, 1 ), wallTarget.Y + Utility.RandomMinMax( -2, 2 ), wallTarget.Z );
					int castleDmg = v.Role == SiegeShipRole.Flagship ? 42 : 26;
					NavalAmmoType ammo = v.Role == SiegeShipRole.Flagship ? NavalAmmoType.FireChainshot : NavalAmmoType.Cannonball;

					double dist = NavalCombat.Distance2D( boat.Location, aim );
					int flightMs = (int)Math.Max( 450, Math.Min( 1300, 280 + dist * 46.0 ) );
					int peakPx = (int)Math.Max( 48, Math.Min( 145, 34 + dist * 5.2 ) );
					NavalEffectPackets.SendCannonVolley( SiegeMap, new Point3D( boat.X, boat.Y, boat.Z + 9 ), aim, ammo, NavalImpactType.StoneCastleHit, flightMs, peakPx );

					int generation = DebugGeneration;
					Timer.DelayCall( TimeSpan.FromMilliseconds( flightMs ), delegate
					{
						if ( m_Active && generation == DebugGeneration )
							DamageCastle( castleDmg );
					} );
				}
			}
		}

		private static void DeployLandingParty( EnemySiegeVessel v )
		{
			v.DeployedTroops = true;
			BroadcastLocalized( "siege.announce.landing" );

			Point3D beach = new Point3D( 3032, Math.Max( 930, Math.Min( 964, v.Boat.Y ) ), 0 );
			int raiderCount = m_Wave >= 2 ? 4 : 3;

			for ( int i = 0; i < raiderCount; i++ )
			{
				BaseCreature mob = ( i == 0 ) ? (BaseCreature)new SiegePowderSapper() : (BaseCreature)new SiegeCorsairRaider();
				Point3D spawn = new Point3D( beach.X + Utility.RandomMinMax( -2, 2 ), beach.Y + Utility.RandomMinMax( -2, 2 ), 0 );
				mob.Home = CastleGateSpot;
				mob.RangeHome = 4;
				mob.MoveToWorld( spawn, SiegeMap );
				m_LandedRaiders.Add( mob );
			}
		}

		private static void DamageCastle( int amount )
		{
			if ( !m_Active || amount <= 0 )
				return;

			int prevPct = ( m_CastleIntegrity * 100 ) / MaxCastleIntegrity;
			m_CastleIntegrity = Math.Max( 0, m_CastleIntegrity - amount );
			int curPct = ( m_CastleIntegrity * 100 ) / MaxCastleIntegrity;

			if ( ( prevPct > 75 && curPct <= 75 ) || ( prevPct > 50 && curPct <= 50 ) || ( prevPct > 25 && curPct <= 25 ) )
			{
				BroadcastLocalizedFormat( "siege.announce.castle_hp", curPct );
			}
		}

		private static void HandleShipDamaged( BaseBoat victim, Mobile attacker, int damage, bool sunk )
		{
			if ( !m_Active || victim == null || !victim.IsManagedWarship )
				return;

			EnemySiegeVessel vessel = null;
			for ( int i = 0; i < m_Vessels.Count; i++ )
			{
				if ( m_Vessels[i].Boat == victim )
				{
					vessel = m_Vessels[i];
					break;
				}
			}

			PlayerMobile pm = attacker as PlayerMobile;
			if ( !GameplayFeatures.CanUseBritainSiege( pm ) )
				pm = null;
			if ( pm != null )
			{
				PlayerSiegeProgress prog = GetProgress( pm );
				prog.Score += Math.Max( 1, damage / 4 );
				if ( vessel != null )
				{
					int prev;
					vessel.DamageByPlayer.TryGetValue( pm.Serial, out prev );
					vessel.DamageByPlayer[pm.Serial] = prev + damage;
				}
			}

			if ( sunk )
			{
				if ( vessel != null )
					CleanupVesselDeckCrew( vessel );

				m_ShipsSunk++;
				int totalBounty = 250;

				if ( vessel != null )
				{
					if ( vessel.Role == SiegeShipRole.LandingCraft && !vessel.DeployedTroops )
					{
						BroadcastLocalized( "siege.announce.landing_sunk" );
						totalBounty += 180;
					}
					else if ( vessel.Role == SiegeShipRole.Flagship )
					{
						BroadcastLocalized( "siege.announce.flagship_sunk" );
						totalBounty += 500;
					}
				}

				// 50% last-hit killer bonus + 50% proportional damage-share split across all attackers!
				int lastHitPool = totalBounty / 2;
				int sharePool = totalBounty - lastHitPool;

				if ( pm != null )
				{
					PlayerSiegeProgress killerProg = GetProgress( pm );
					killerProg.ShipsSunk++;
					killerProg.Score += lastHitPool;
				}

				if ( vessel != null && vessel.DamageByPlayer.Count > 0 )
				{
					int totalDmg = 0;
					foreach ( int dmg in vessel.DamageByPlayer.Values )
						totalDmg += dmg;

					if ( totalDmg > 0 )
					{
						foreach ( KeyValuePair<Serial, int> kv in vessel.DamageByPlayer )
						{
							PlayerMobile contributor = World.FindMobile( kv.Key ) as PlayerMobile;
							if ( !GameplayFeatures.CanUseBritainSiege( contributor ) )
								continue;

							int share = (int)Math.Round( sharePool * ( kv.Value / (double)totalDmg ) );
							if ( share < 1 ) share = 1;
							GetProgress( contributor ).Score += share;
						}
					}
				}
				else if ( pm != null )
				{
					GetProgress( pm ).Score += sharePool;
				}
			}
		}

		// The controller never resumes a saved wave. Enemy AI must not survive a disabled restart.
		internal static void RetireDisabledEnemy( BaseCreature enemy )
		{
			if ( !GameplayFeatures.BritainNavalSiege )
				Timer.DelayCall( TimeSpan.Zero, delegate
				{
					if ( !enemy.Deleted && !enemy.Controlled && enemy.ControlMaster == null && !enemy.Summoned )
						enemy.Delete();
				} );
		}

		public static void RecordRaiderSlain( BaseCreature raider, Mobile killer, Container corpse = null )
		{
			if ( !m_Active || raider == null )
				return;

			if ( corpse != null && ( m_LandedRaiders.Contains( raider ) ||
				m_Vessels.Exists( delegate( EnemySiegeVessel v ) { return v.DeckCrew.Contains( raider ); } ) ) )
				m_WaveObjects.Add( corpse );

			m_RaidersSlain++;
			PlayerMobile pm = killer as PlayerMobile;
			if ( pm == null && killer is BaseCreature )
				pm = ( (BaseCreature)killer ).ControlMaster as PlayerMobile;

			if ( GameplayFeatures.CanUseBritainSiege( pm ) )
			{
				PlayerSiegeProgress prog = GetProgress( pm );
				prog.RaidersSlain++;
				if ( raider is SiegePowderSapper )
					prog.Score += 90;
				else if ( raider is SiegeDeckGunner || raider is SiegeDeckArcher )
				{
					prog.Score += 55;
					if ( raider is SiegeDeckGunner )
						pm.SendMessage( 0x59, StringCatalog.ResolveByKey( pm.Account, "naval.msg.deck_gunner_down" ) );
				}
				else
					prog.Score += 45;
			}
		}

		private static void DistributeRewards( bool victory )
		{
			bool castleBonus = victory && ( m_CastleIntegrity * 100 ) >= ( MaxCastleIntegrity * 80 );
			if ( castleBonus )
				BroadcastLocalized( "siege.announce.castle_bonus" );

			foreach ( KeyValuePair<Serial, PlayerSiegeProgress> kv in m_Players )
			{
				PlayerMobile pm = World.FindMobile( kv.Key ) as PlayerMobile;
				PlayerSiegeProgress prog = kv.Value;
				if ( !GameplayFeatures.CanUseBritainSiege( pm ) || prog.Score < MinRewardScore )
					continue;

				int score = prog.Score;
				int goldAmount;
				int medallions;
				string tierKey;

				if ( victory )
				{
					medallions = score;
					if ( castleBonus )
						medallions = (int)Math.Round( medallions * 1.20 );

					if ( score >= 1600 )
					{
						tierKey = "siege.tier.admiral";
						goldAmount = 20000;
						medallions += 250;
						if ( pm.Backpack != null )
							pm.AddToBackpack( new NavalSpoilsChest( true ) );
						BroadcastLocalizedFormat( "siege.announce.mvp", pm.Name, score );
					}
					else if ( score >= 1000 )
					{
						tierKey = "siege.tier.gold";
						goldAmount = 12000;
						if ( pm.Backpack != null )
							pm.AddToBackpack( new NavalSpoilsChest( false ) );
					}
					else if ( score >= 500 )
					{
						tierKey = "siege.tier.silver";
						goldAmount = 6000;
						if ( pm.Backpack != null )
						{
							pm.AddToBackpack( new NavalOrdnanceCrate( 2 ) );
							pm.AddToBackpack( new HighSeasRelic() );
						}
					}
					else if ( score >= 150 )
					{
						tierKey = "siege.tier.bronze";
						goldAmount = 2000;
						if ( pm.Backpack != null )
							pm.AddToBackpack( new ShipEmergencyRepairKit( 2 ) );
					}
					else
					{
						tierKey = "siege.tier.participant";
						goldAmount = 1000;
					}
				}
				else
				{
					if ( score >= 1000 )
					{
						tierKey = "siege.tier.gold";
						goldAmount = 5000;
						medallions = (int)Math.Round( score * 0.60 );
					}
					else if ( score >= 500 )
					{
						tierKey = "siege.tier.silver";
						goldAmount = 2500;
						medallions = (int)Math.Round( score * 0.50 );
					}
					else if ( score >= 150 )
					{
						tierKey = "siege.tier.bronze";
						goldAmount = 1000;
						medallions = (int)Math.Round( score * 0.50 );
					}
					else
					{
						tierKey = "siege.tier.participant";
						goldAmount = 500;
						medallions = (int)Math.Round( score * 0.50 );
					}
				}

				medallions = Math.Max( 1, medallions );
				if ( pm.Backpack != null )
				{
					pm.AddToBackpack( new Gold( goldAmount ) );
					pm.AddToBackpack( new RoyalNavalMedallion( medallions ) );
				}

				string tierName = StringCatalog.ResolveByKey( pm.Account, tierKey );
				pm.SendMessage(
					victory ? 0x44 : 0x35,
					StringCatalog.ResolveFormatByKey(
						pm.Account,
						victory ? "siege.reward.victory_tiered" : "siege.reward.consolation_tiered",
						tierName,
						score,
						goldAmount,
						medallions
					)
				);
			}
		}

		private static void SpawnShoreBatteries()
		{
			for ( int i = 0; i < ShoreBatterySpots.Length; i++ )
			{
				ShoreBatteryCannon cannon = new ShoreBatteryCannon( Direction.East );
				cannon.MoveToWorld( ShoreBatterySpots[i], SiegeMap );
				m_ShoreCannons.Add( cannon );
			}
		}

		private static void SpawnSupplyNodes()
		{
			// Cleanup deleted items first
			for ( int i = m_SupplyNodes.Count - 1; i >= 0; --i )
			{
				if ( m_SupplyNodes[i] == null || m_SupplyNodes[i].Deleted )
					m_SupplyNodes.RemoveAt( i );
			}

			if ( m_SupplyNodes.Count >= SupplySpawnSpots.Length )
				return;

			for ( int i = 0; i < SupplySpawnSpots.Length; i++ )
			{
				Point3D p = SupplySpawnSpots[i];
				bool occupied = false;
				for ( int j = 0; j < m_SupplyNodes.Count; j++ )
				{
					if ( m_SupplyNodes[j].Location == p )
					{
						occupied = true;
						break;
					}
				}
				if ( occupied ) continue;

				SiegeSupplyKind kind = (SiegeSupplyKind)( i % 3 );
				SiegeSupplyPile pile = new SiegeSupplyPile( kind );
				pile.MoveToWorld( p, SiegeMap );
				m_SupplyNodes.Add( pile );
			}
		}

		private static void CleanupAllEntities()
		{
			for ( int i = m_Vessels.Count - 1; i >= 0; --i )
			{
				CleanupVesselDeckCrew( m_Vessels[i] );
				if ( m_Vessels[i].Boat != null && !m_Vessels[i].Boat.Deleted )
					m_Vessels[i].Boat.Delete();
			}
			m_Vessels.Clear();

			for ( int i = m_ShoreCannons.Count - 1; i >= 0; --i )
			{
				if ( m_ShoreCannons[i] != null && !m_ShoreCannons[i].Deleted )
					m_ShoreCannons[i].Delete();
			}
			m_ShoreCannons.Clear();

			for ( int i = m_SupplyNodes.Count - 1; i >= 0; --i )
			{
				if ( m_SupplyNodes[i] != null && !m_SupplyNodes[i].Deleted )
					m_SupplyNodes[i].Delete();
			}
			m_SupplyNodes.Clear();

			for ( int i = m_LandedRaiders.Count - 1; i >= 0; --i )
			{
				if ( m_LandedRaiders[i] != null && !m_LandedRaiders[i].Deleted )
					m_LandedRaiders[i].Delete();
			}
			m_LandedRaiders.Clear();
		}

		private static BaseBoat FindNearestPlayerShip( BaseBoat from, int range )
		{
			BaseBoat best = null;
			double bestDist = double.MaxValue;
			List<BaseBoat> boats = BaseBoat.Boats;
			for ( int i = 0; i < boats.Count; i++ )
			{
				BaseBoat b = boats[i];
				if ( b == null || b.Deleted || b == from || b.Map != from.Map || b.IsManagedWarship || BaseBoat.isCarpet( b ) )
					continue;
				if ( GameplayFeatures.BritainSiegeGMOnly && !GameplayFeatures.CanUseBritainSiege( b.Owner ) )
					continue;
				double d = NavalCombat.Distance2D( from.Location, b.Location );
				if ( d <= range && d < bestDist )
				{
					bestDist = d;
					best = b;
				}
			}
			return best;
		}

		private static Direction ComputeStepDirection( int dx, int dy )
		{
			if ( dx < 0 && dy < 0 ) return Direction.Up;
			if ( dx > 0 && dy < 0 ) return Direction.Right;
			if ( dx > 0 && dy > 0 ) return Direction.Down;
			if ( dx < 0 && dy > 0 ) return Direction.Left;
			if ( dx < 0 ) return Direction.West;
			if ( dx > 0 ) return Direction.East;
			if ( dy < 0 ) return Direction.North;
			return Direction.South;
		}

		private static void BroadcastLocalized( string key )
		{
			List<NetState> states = NetState.Instances;
			for ( int i = 0; i < states.Count; i++ )
			{
				Mobile m = states[i].Mobile;
				if ( GameplayFeatures.CanUseBritainSiege( m ) )
					m.SendMessage( 0x35, StringCatalog.ResolveByKey( m.Account, key ) );
			}
		}

		private static void BroadcastLocalizedFormat( string key, params object[] args )
		{
			List<NetState> states = NetState.Instances;
			for ( int i = 0; i < states.Count; i++ )
			{
				Mobile m = states[i].Mobile;
				if ( GameplayFeatures.CanUseBritainSiege( m ) )
					m.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( m.Account, key, args ) );
			}
		}

		private sealed class EnemySiegeVessel
		{
			public SiegeShipRole Role;
			public BaseBoat Boat;
			public Point3D Station;
			public bool ReachedStation;
			public bool DeployedTroops;
			public int PatrolDir;
			public int InitialGunners;
			public DateTime NextMove;
			public DateTime NextFire;
			public readonly List<BaseCreature> DeckCrew = new List<BaseCreature>();
			public readonly List<int> DeckCrewSlots = new List<int>();
			public readonly Dictionary<Serial, int> DamageByPlayer = new Dictionary<Serial, int>();
		}

		public sealed class PlayerSiegeProgress
		{
			public int Wood;
			public int Iron;
			public int Cloth;
			public int ShipsSunk;
			public int RaidersSlain;
			public int LogisticsScore;
			public bool NotifiedLogisticsCap;
			public int Score;
		}
	}

	public enum SiegeSupplyKind
	{
		Timber = 0,
		Iron = 1,
		Sailcloth = 2
	}

	public class SiegeSupplyPile : Item
	{
		private SiegeSupplyKind m_Kind;

		public SiegeSupplyPile( SiegeSupplyKind kind ) : base( GetGraphicForKind( kind ) )
		{
			m_Kind = kind;
			Movable = false;
			if ( kind == SiegeSupplyKind.Timber ) { Name = "Shipyard Timber Pile"; Hue = 0x467; }
			else if ( kind == SiegeSupplyKind.Iron ) { Name = "Naval Iron Ingots"; Hue = 0x973; }
			else { Name = "Warship Sailcloth Bale"; Hue = 0x481; }
		}

		public SiegeSupplyPile( Serial serial ) : base( serial )
		{
		}

		private static int GetGraphicForKind( SiegeSupplyKind kind )
		{
			if ( kind == SiegeSupplyKind.Timber ) return 0x1BD7;
			if ( kind == SiegeSupplyKind.Iron ) return 0x1BF2;
			return 0x1766;
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !BritainNavalSiege.IsActive || !GameplayFeatures.CanUseBritainSiege( from ) || !from.Alive )
				return;

			if ( !from.InRange( GetWorldLocation(), 3 ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "siege.msg.too_far_supply" ) );
				return;
			}

			BritainNavalSiege.RecordSupplyGathered( from, m_Kind, 1 );
			Delete();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( (int)m_Kind );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_Kind = (SiegeSupplyKind)reader.ReadInt();
			if ( !GameplayFeatures.BritainNavalSiege )
				Timer.DelayCall( TimeSpan.Zero, delegate { if ( !Deleted && Parent == null ) Delete(); } );
		}
	}

	public class BritainHarborQuartermaster : BasePerson
	{
		[Constructable]
		public BritainHarborQuartermaster() : base()
		{
			Name = "Admiral Vance";
			Title = "the Britain Harbor Quartermaster";
			Body = 0x190;
			Hue = Utility.RandomSkinColor();
			NameHue = 0x59;
			Blessed = true;
			CantWalk = true;
			AI = AIType.AI_Citizen;
			Direction = Direction.East;

			AddItem( new TricorneHat( 0x9C4 ) );
			AddItem( new Doublet( 0x845 ) );
			AddItem( new LongPants( 0x9C4 ) );
			AddItem( new Boots( 0x497 ) );
		}

		public BritainHarborQuartermaster( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.CanUseBritainSiege( from ) )
				return;

			from.CloseGump( typeof( BritainSiegeGump ) );
			from.SendGump( new BritainSiegeGump( from ) );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			// Keep the existing NPC for EnsureQuartermaster when the feature is re-enabled.
			if ( !GameplayFeatures.BritainNavalSiege )
				Timer.DelayCall( TimeSpan.Zero, delegate { if ( !Deleted ) Internalize(); } );
		}
	}

	public class SiegeCorsairRaider : BaseCreature
	{
		[Constructable]
		public SiegeCorsairRaider() : base( AIType.AI_Melee, FightMode.Closest, 12, 1, 0.2, 0.4 )
		{
			Name = "Corsair Marine";
			Body = 0x190;
			Hue = Utility.RandomSkinHue();

			SetStr( 125, 165 );
			SetDex( 95, 120 );
			SetInt( 40, 65 );
			SetHits( 210, 270 );
			SetDamage( 12, 20 );

			SetSkill( SkillName.Swords, 75.0, 90.0 );
			SetSkill( SkillName.Tactics, 75.0, 90.0 );
			SetSkill( SkillName.MagicResist, 55.0, 75.0 );

			Fame = 2500;
			Karma = -2500;
			VirtualArmor = 32;

			AddItem( new Bandana( 0x26 ) );
			AddItem( new StuddedChest() );
			AddItem( new ShortPants( 0x497 ) );
			AddItem( new Boots() );
			AddItem( new Cutlass() );
		}

		public SiegeCorsairRaider( Serial serial ) : base( serial )
		{
		}

		public override bool AlwaysMurderer { get { return true; } }

		public override void OnDeath( Container c )
		{
			BritainNavalSiege.RecordRaiderSlain( this, LastKiller, c );
			base.OnDeath( c );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			BritainNavalSiege.RetireDisabledEnemy( this );
		}
	}

	public class SiegePowderSapper : BaseCreature
	{
		[Constructable]
		public SiegePowderSapper() : base( AIType.AI_Melee, FightMode.Closest, 12, 1, 0.18, 0.35 )
		{
			Name = "Corsair Powder Sapper";
			Body = 0x190;
			Hue = Utility.RandomSkinHue();

			SetStr( 100, 130 );
			SetDex( 110, 135 );
			SetInt( 45, 65 );
			SetHits( 160, 210 );
			SetDamage( 10, 16 );

			Fame = 3000;
			Karma = -3000;
			VirtualArmor = 24;

			AddItem( new SkullCap( 0x22 ) );
			AddItem( new Shirt( 0x22 ) );
			AddItem( new LongPants( 0x497 ) );
			AddItem( new Boots() );
		}

		public SiegePowderSapper( Serial serial ) : base( serial )
		{
		}

		public override bool AlwaysMurderer { get { return true; } }

		public override void OnDeath( Container c )
		{
			BritainNavalSiege.RecordRaiderSlain( this, LastKiller, c );
			base.OnDeath( c );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			BritainNavalSiege.RetireDisabledEnemy( this );
		}
	}

	/// <summary>
	/// Attackable enemy cannon crew stationed on hostile warship decks.
	/// Players in Free Deck Mode can cast spells, fire bows, or send pets against them
	/// (consuming real character mana/reagents/arrows) to sharply slow enemy cannon fire.
	/// </summary>
	public class SiegeDeckGunner : BaseCreature
	{
		[Constructable]
		public SiegeDeckGunner() : base( AIType.AI_Melee, FightMode.Closest, 10, 1, 0.25, 0.45 )
		{
			Name = "Corsair Deck Gunner";
			Body = 0x190;
			Hue = Utility.RandomSkinHue();
			CantWalk = true;

			SetStr( 110, 135 );
			SetDex( 80, 100 );
			SetInt( 45, 65 );
			SetHits( 135, 165 );
			SetDamage( 9, 15 );

			SetSkill( SkillName.Swords, 65.0, 80.0 );
			SetSkill( SkillName.Tactics, 65.0, 80.0 );
			SetSkill( SkillName.MagicResist, 45.0, 60.0 );

			Fame = 1800;
			Karma = -1800;
			VirtualArmor = 22;

			AddItem( new Bandana( 0x22 ) );
			AddItem( new StuddedChest() );
			AddItem( new ShortPants( 0x455 ) );
			AddItem( new Boots() );
			AddItem( new Cutlass() );
		}

		public SiegeDeckGunner( Serial serial ) : base( serial )
		{
		}

		public override bool AlwaysMurderer { get { return true; } }

		public override void OnDeath( Container c )
		{
			BritainNavalSiege.RecordRaiderSlain( this, LastKiller, c );
			base.OnDeath( c );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			BritainNavalSiege.RetireDisabledEnemy( this );
		}
	}

	/// <summary>
	/// Attackable enemy deck sharpshooter riding enemy landing cutters & the flagship.
	/// Fires arrows at nearby player decks and can be targeted directly by Free Deck Mode characters.
	/// </summary>
	public class SiegeDeckArcher : BaseCreature
	{
		[Constructable]
		public SiegeDeckArcher() : base( AIType.AI_Archer, FightMode.Closest, 12, 1, 0.25, 0.45 )
		{
			Name = "Corsair Deck Marksman";
			Body = 0x190;
			Hue = Utility.RandomSkinHue();
			CantWalk = true;

			SetStr( 95, 120 );
			SetDex( 105, 125 );
			SetInt( 45, 65 );
			SetHits( 110, 140 );
			SetDamage( 10, 16 );

			SetSkill( SkillName.Marksmanship, 75.0, 90.0 );
			SetSkill( SkillName.Tactics, 70.0, 85.0 );
			SetSkill( SkillName.MagicResist, 45.0, 60.0 );

			Fame = 1800;
			Karma = -1800;
			VirtualArmor = 18;

			AddItem( new TricorneHat( 0x497 ) );
			AddItem( new LeatherChest() );
			AddItem( new LongPants( 0x497 ) );
			AddItem( new Boots() );
			AddItem( new Bow() );
			PackItem( new Arrow( 60 ) );
		}

		public SiegeDeckArcher( Serial serial ) : base( serial )
		{
		}

		public override bool AlwaysMurderer { get { return true; } }

		public override void OnDeath( Container c )
		{
			BritainNavalSiege.RecordRaiderSlain( this, LastKiller, c );
			base.OnDeath( c );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			BritainNavalSiege.RetireDisabledEnemy( this );
		}
	}

	public class BritainNavalCommendation : Item
	{
		private int m_Score;

		[Constructable]
		public BritainNavalCommendation( int score ) : base( 0x14F0 )
		{
			m_Score = score;
			Name = "Royal Britain Naval Commendation";
			Hue = 0x8A5;
			Weight = 1.0;
		}

		public BritainNavalCommendation( Serial serial ) : base( serial )
		{
		}

		public override void GetProperties( ObjectPropertyList list )
		{
			base.GetProperties( list );
			list.Add( 1060658, "Siege Valor Score\t{0}", m_Score );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_Score );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_Score = reader.ReadInt();
		}
	}

	public class BritainSiegeGump : Gump
	{
		private readonly Mobile m_From;

		public BritainSiegeGump( Mobile from ) : base( 80, 60 )
		{
			m_From = from;
			Closable = true;
			Disposable = true;
			Dragable = true;
			Resizable = false;

			AddPage( 0 );
			AddBackground( 0, 0, 420, 382, 9270 );
			AddAlphaRegion( 12, 12, 396, 358 );

			AddHtml( 18, 18, 384, 24, "<CENTER><BASEFONT COLOR=#FFD27D><B>" + StringCatalog.ResolveByKey( from.Account, "siege.gump.title" ) + "</B></BASEFONT></CENTER>", false, false );

			bool active = BritainNavalSiege.IsActive;
			int pct = BritainNavalSiege.CastleIntegrityMax > 0
				? ( BritainNavalSiege.CastleIntegrity * 100 ) / BritainNavalSiege.CastleIntegrityMax
				: 100;

			AddLabel( 24, 52, active ? 68 : 38, StringCatalog.ResolveFormatByKey( from.Account, active ? "siege.gump.status_active" : "siege.gump.status_idle", BritainNavalSiege.CurrentWave, BritainNavalSiege.ActiveEnemyShips ) );

			AddLabel( 24, 78, 1152, StringCatalog.ResolveByKey( from.Account, "siege.gump.castle_hp" ) );
			AddImageTiled( 140, 80, 210, 14, 2624 );
			int barW = Math.Max( 0, Math.Min( 210, (int)( 210 * ( pct / 100.0 ) ) ) );
			if ( barW > 0 )
				AddImageTiled( 140, 80, barW, 14, pct < 35 ? 2054 : ( pct < 65 ? 2056 : 2053 ) );
			AddLabel( 356, 78, pct < 35 ? 38 : 1152, pct + "%" );

			BritainNavalSiege.PlayerSiegeProgress prog = BritainNavalSiege.GetProgress( from );
			AddLabel( 24, 108, 2213, StringCatalog.ResolveFormatByKey( from.Account, "siege.gump.your_supplies", prog.Wood, 4, prog.Iron, 2, prog.Cloth, 2 ) );
			AddLabel( 24, 132, 53, StringCatalog.ResolveFormatByKey( from.Account, "siege.gump.your_score", prog.Score, prog.ShipsSunk, prog.RaidersSlain ) );

			AddHtml( 24, 160, 372, 66, "<BASEFONT COLOR=#E0E0E0>" + StringCatalog.ResolveByKey( from.Account, "siege.gump.brief" ) + "</BASEFONT>", false, false );

			if ( !active )
			{
				AddButton( 24, 236, 4005, 4007, 1, GumpButtonType.Reply, 0 );
				AddLabel( 60, 238, 68, StringCatalog.ResolveByKey( from.Account, "siege.gump.btn_start" ) );
			}
			else
			{
				AddButton( 24, 236, 4005, 4007, 2, GumpButtonType.Reply, 0 );
				AddLabel( 60, 238, 68, StringCatalog.ResolveByKey( from.Account, "siege.gump.btn_build_ship" ) );

				AddButton( 24, 266, 4011, 4013, 3, GumpButtonType.Reply, 0 );
				AddLabel( 60, 268, 53, StringCatalog.ResolveByKey( from.Account, "siege.gump.btn_turnin_pack" ) );

				AddButton( 24, 296, 4023, 4025, 4, GumpButtonType.Reply, 0 );
				AddLabel( 60, 298, 1152, StringCatalog.ResolveByKey( from.Account, "siege.gump.btn_shore_battery" ) );
			}

			int medallions = NavalRewardShopGump.CountMedallions( from );
			AddButton( 24, 334, 4008, 4010, 5, GumpButtonType.Reply, 0 );
			AddLabel( 60, 336, 53, StringCatalog.ResolveFormatByKey( from.Account, "siege.gump.btn_reward_shop", medallions ) );
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( !GameplayFeatures.CanUseBritainSiege( m_From ) || sender == null || sender.Mobile != m_From || info == null || info.ButtonID == 0 )
				return;

			if ( !BritainNavalSiege.IsActive && info.ButtonID >= 2 && info.ButtonID <= 4 )
				return;

			if ( info.ButtonID == 1 )
			{
				BritainNavalSiege.StartSiege( m_From );
			}
			else if ( info.ButtonID == 2 )
			{
				if ( BritainNavalSiege.TryBuildAndLaunchWarship( m_From ) )
					return;
			}
			else if ( info.ButtonID == 3 )
			{
				BritainNavalSiege.TryTurnInBackpackResources( m_From );
			}
			else if ( info.ButtonID == 4 )
			{
				m_From.MoveToWorld( new Point3D( 3035, 945, 0 ), BritainNavalSiege.SiegeMap );
				m_From.SendMessage( 0x59, StringCatalog.ResolveByKey( m_From.Account, "siege.msg.at_batteries" ) );
				return;
			}
			else if ( info.ButtonID == 5 )
			{
				m_From.CloseGump( typeof( NavalRewardShopGump ) );
				m_From.SendGump( new NavalRewardShopGump( m_From, 0 ) );
				return;
			}

			m_From.CloseGump( typeof( BritainSiegeGump ) );
			m_From.SendGump( new BritainSiegeGump( m_From ) );
		}
	}
}
