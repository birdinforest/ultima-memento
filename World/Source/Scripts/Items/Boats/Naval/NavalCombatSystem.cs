using System;
using System.Collections.Generic;
using Server;
using Server.Gumps;
using Server.Events;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Multis;
using Server.Network;
using Server.Targeting;

namespace Server.Items
{
	public delegate void NavalShipDamagedHandler( BaseBoat victim, Mobile attacker, int damage, bool sunk );

	public static class NavalCombat
	{
		public const int MinShipCannonRange = 4;
		public const int MaxShipCannonRange = 20;
		public const int DefaultAutoFireRange = 12;
		public const int MinShoreCannonRange = 5;
		public const int MaxShoreCannonRange = 26;
		public const int MinCannonRange = MinShipCannonRange;

		public static event NavalShipDamagedHandler OnShipDamaged;

		private static readonly Dictionary<Serial, NavalAmmoType> m_PreferredAmmo = new Dictionary<Serial, NavalAmmoType>();
		private static readonly Dictionary<Serial, DateTime> m_BoatPortCooldown = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, DateTime> m_BoatStarboardCooldown = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, double> m_BoatPortTotalCd = new Dictionary<Serial, double>();
		private static readonly Dictionary<Serial, double> m_BoatStarboardTotalCd = new Dictionary<Serial, double>();
		private static readonly Dictionary<Serial, bool> m_BoatPortPerfectReady = new Dictionary<Serial, bool>();
		private static readonly Dictionary<Serial, bool> m_BoatStarboardPerfectReady = new Dictionary<Serial, bool>();
		private static readonly Dictionary<Serial, bool> m_BoatPortReloadAttempted = new Dictionary<Serial, bool>();
		private static readonly Dictionary<Serial, bool> m_BoatStarboardReloadAttempted = new Dictionary<Serial, bool>();
		private static readonly Dictionary<Serial, DateTime> m_BoatBowChaserCooldown = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, DateTime> m_BoatSternMineCooldown = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, Timer> m_HelmSyncTimers = new Dictionary<Serial, Timer>();
		private static readonly Dictionary<Serial, BaseBoat> m_HelmBoats = new Dictionary<Serial, BaseBoat>();
		private static readonly Dictionary<Serial, DateTime> m_BoatRepairCooldown = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, DateTime> m_BoatKitRepairCooldown = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, DateTime> m_OrdnanceBuffUntil = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, DateTime> m_SpeedBuffUntil = new Dictionary<Serial, DateTime>();
		private static readonly Dictionary<Serial, Timer> m_ActiveFireTimers = new Dictionary<Serial, Timer>();

		public static void ApplyOrdnanceBuff( Mobile from, TimeSpan duration )
		{
			if ( from != null )
				m_OrdnanceBuffUntil[from.Serial] = DateTime.UtcNow + duration;
		}

		public static bool HasOrdnanceBuff( Mobile from )
		{
			DateTime until;
			return from != null && m_OrdnanceBuffUntil.TryGetValue( from.Serial, out until ) && DateTime.UtcNow < until;
		}

		public static void ApplySpeedBuff( Mobile from, TimeSpan duration )
		{
			if ( from != null )
				m_SpeedBuffUntil[from.Serial] = DateTime.UtcNow + duration;
		}

		public static bool HasSpeedBuff( Mobile from )
		{
			DateTime until;
			return from != null && m_SpeedBuffUntil.TryGetValue( from.Serial, out until ) && DateTime.UtcNow < until;
		}

		public static void Initialize()
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			// Register High Seas smooth mouse/HUD boat steering packet (0xBF subcommand 0x33)
			PacketHandlers.RegisterExtended( 0x33, true, new OnPacketReceive( OnBoatMoveRequest ) );
			// Register Panel-Free Naval Helm Mode commands (0xBF subcommand 0x34)
			PacketHandlers.RegisterExtended( 0x34, true, new OnPacketReceive( OnNavalHelmCommand ) );
		}

		public static NavalAmmoType GetPreferredAmmo( Mobile from )
		{
			if ( from == null )
				return NavalAmmoType.Cannonball;

			NavalAmmoType ammo;
			if ( m_PreferredAmmo.TryGetValue( from.Serial, out ammo ) )
				return ammo;

			return NavalAmmoType.Cannonball;
		}

		public static void SetPreferredAmmo( Mobile from, NavalAmmoType ammo )
		{
			if ( from != null )
				m_PreferredAmmo[from.Serial] = ammo;
		}

		public static double GetReloadSeconds( Mobile gunner, bool shoreBattery )
		{
			return GetReloadSeconds( gunner, null, shoreBattery );
		}

		public static double GetReloadSeconds( Mobile gunner, BaseBoat boat, bool shoreBattery )
		{
			double baseSec = shoreBattery ? 3.2 : 3.4;
			if ( gunner != null )
			{
				double seafaring = gunner.Skills[SkillName.Seafaring].Value;
				double tinkering = gunner.Skills[SkillName.Tinkering].Value;
				double skill = Math.Max( seafaring, tinkering );
				baseSec -= Math.Min( 1.25, skill * 0.01 );
				if ( HasSpeedBuff( gunner ) )
					baseSec -= 0.4;
			}
			if ( boat != null && boat.HasCannonRefit )
				baseSec -= 0.35;
			return Math.Max( 1.4, baseSec );
		}

		public static double GetRemainingCooldownSeconds( BaseBoat boat, bool starboard )
		{
			if ( boat == null )
				return 0.0;

			Dictionary<Serial, DateTime> map = starboard ? m_BoatStarboardCooldown : m_BoatPortCooldown;
			DateTime readyAt;
			if ( map.TryGetValue( boat.Serial, out readyAt ) )
			{
				double rem = ( readyAt - DateTime.UtcNow ).TotalSeconds;
				return rem > 0.0 ? rem : 0.0;
			}
			return 0.0;
		}

		public static bool HasNavalCannons( BaseBoat boat )
		{
			if ( boat == null || boat.AttachedNavalItems == null )
				return false;

			for ( int i = 0; i < boat.AttachedNavalItems.Count; i++ )
			{
				ShipCannon c = boat.AttachedNavalItems[i] as ShipCannon;
				if ( c != null && !c.Deleted )
					return true;
			}
			return false;
		}

		public static int EquipNavalCannons( BaseBoat boat )
		{
			if ( !GameplayFeatures.NavalCombat )
				return 0;

			if ( boat == null || boat.Deleted || boat.Map == null || boat.Map == Map.Internal || BaseBoat.isCarpet( boat ) )
				return 0;

			if ( HasNavalCannons( boat ) )
				return CountCannons( boat );

			int deckZ = BaseBoat.BoatDeckZ( boat );
			if ( deckZ < boat.Z + 2 )
				deckZ = boat.Z + 3;

			bool isGalleon = ( boat is GalleonBarbarian || boat is GalleonRoyal || boat is GalleonExotic || boat is GalleonLarge || boat is PlayerWarGalleon );
			bool isLarge = ( boat is LargeBoat || boat is LargeDragonBoat );
			int beam = isGalleon ? 3 : 2;
			int[] foreAftOffsets = isGalleon ? new int[] { -3, 0, 3 } : ( isLarge ? new int[] { -2, 1 } : new int[] { -1, 1 } );

			int placed = 0;
			int rotCount = ( (int)boat.Facing & 0x7 ) / 2;

			for ( int i = 0; i < foreAftOffsets.Length; i++ )
			{
				int dy = foreAftOffsets[i];
				// Port (West when facing North) & Starboard (East when facing North)
				for ( int side = 0; side < 2; side++ )
				{
					bool starboard = ( side == 1 );
					int dx = starboard ? beam : -beam;

					Point3D basePos = new Point3D( boat.X + dx, boat.Y + dy, deckZ );
					Point3D worldPos = boat.Rotate( basePos, rotCount );

					ShipCannon cannon = new ShipCannon( boat, starboard );
					cannon.UpdateFacingFromBoat( boat.Facing );
					cannon.MoveToWorld( worldPos, boat.Map );
					boat.AttachNavalItem( cannon );
					placed++;
				}
			}

			return placed;
		}

		public static int CountCannons( BaseBoat boat )
		{
			if ( boat == null || boat.AttachedNavalItems == null )
				return 0;
			int count = 0;
			for ( int i = 0; i < boat.AttachedNavalItems.Count; i++ )
			{
				ShipCannon c = boat.AttachedNavalItems[i] as ShipCannon;
				if ( c != null && !c.Deleted )
					count++;
			}
			return count;
		}

		public static Direction GetSideDirection( Direction boatFacing, bool starboard )
		{
			int f = (int)boatFacing & 0x7;
			int offset = starboard ? 2 : 6;
			return (Direction)( ( f + offset ) & 0x7 );
		}

		public static double Distance2D( Point3D a, Point3D b )
		{
			double dx = a.X - b.X;
			double dy = a.Y - b.Y;
			return Math.Sqrt( dx * dx + dy * dy );
		}

		public static int GetShipQualityTier( BaseBoat boat )
		{
			if ( boat == null )
				return 1;

			int tier = 1;
			if ( boat is PlayerWarGalleon || boat is GalleonRoyal || boat is GalleonLarge )
				tier = 4;
			else if ( boat is LargeBoat || boat is LargeDragonBoat || boat is GalleonBarbarian || boat is GalleonExotic )
				tier = 3;
			else if ( boat is MediumBoat || boat is MediumDragonBoat )
				tier = 2;

			if ( boat.HasCannonRefit && tier < 4 )
				tier++;

			return tier;
		}

		public static double GetCannonDispersion( BaseBoat boat, bool manual )
		{
			if ( boat == null )
				return manual ? 0.9 : 2.0;

			int tier = GetShipQualityTier( boat );
			if ( manual )
			{
				switch ( tier )
				{
					case 4: return 0.35;
					case 3: return 0.75;
					case 2: return 1.10;
					default: return 1.55;
				}
			}
			else
			{
				switch ( tier )
				{
					case 4: return 1.00;
					case 3: return 1.60;
					case 2: return 2.25;
					default: return 3.00;
				}
			}
		}

		private static Point3D ApplyBallisticScatter( Point3D aim, Direction fireDir, double scatterRadius, Map map )
		{
			if ( scatterRadius <= 0.05 )
				return aim;

			int fx = 0, fy = 0;
			Movement.Movement.Offset( fireDir, ref fx, ref fy );
			if ( fx == 0 && fy == 0 ) { fx = 1; }
			int rx = -fy;
			int ry = fx;

			// Symmetric triangular distribution in [-1, 1] along fore/aft and left/right axes
			double along = ( Utility.RandomDouble() + Utility.RandomDouble() - 1.0 ) * scatterRadius;
			double cross = ( Utility.RandomDouble() + Utility.RandomDouble() - 1.0 ) * scatterRadius;

			int ox = (int)Math.Round( fx * along + rx * cross );
			int oy = (int)Math.Round( fy * along + ry * cross );

			int nx = aim.X + ox;
			int ny = aim.Y + oy;
			if ( map != null && map != Map.Internal )
			{
				if ( nx < 8 ) nx = 8;
				if ( ny < 8 ) ny = 8;
				if ( nx >= map.Width - 8 ) nx = map.Width - 9;
				if ( ny >= map.Height - 8 ) ny = map.Height - 9;
			}
			return new Point3D( nx, ny, aim.Z );
		}

		public static void SendShipRangeOverlay( Mobile to, BaseBoat boat, bool active, bool manualMode )
		{
			if ( to == null || to.Deleted || to.NetState == null )
				return;

			if ( !active || boat == null || boat.Deleted )
			{
				NavalEffectPackets.SendRangeOverlay( to, false, false, 0, Point3D.Zero, MinShipCannonRange, MaxShipCannonRange, DefaultAutoFireRange, Direction.North, 0.0, 0.0 );
				return;
			}

			double autoSc = GetCannonDispersion( boat, false );
			double manSc = GetCannonDispersion( boat, true );
			NavalEffectPackets.SendRangeOverlay(
				to,
				true,
				manualMode,
				(uint)(int)boat.Serial,
				boat.Location,
				MinShipCannonRange,
				MaxShipCannonRange,
				boat.AutoFireRange,
				boat.Facing,
				autoSc,
				manSc
			);
		}

		public static void SendShoreRangeOverlay( Mobile to, Point3D origin, bool active )
		{
			if ( to == null || to.Deleted || to.NetState == null )
				return;

			NavalEffectPackets.SendRangeOverlay(
				to,
				active,
				true,
				0,
				origin,
				MinShoreCannonRange,
				MaxShoreCannonRange,
				14,
				Direction.East,
				2.0,
				0.9
			);
		}

		public static int LoadAmmoFromPlayer( Mobile from, BaseBoat boat )
		{
			if ( !GameplayFeatures.NavalCombat )
				return 0;

			if ( from == null || boat == null || boat.Deleted )
				return 0;

			boat.EnsureStarterAmmo();
			int loadedIron = 0;
			int loadedGrape = 0;
			int loadedFire = 0;

			LoadAmmoPacksFromContainer( from.Backpack, boat, ref loadedIron, ref loadedGrape, ref loadedFire );
			if ( boat.Hold != null && !boat.Hold.Deleted )
				LoadAmmoPacksFromContainer( boat.Hold, boat, ref loadedIron, ref loadedGrape, ref loadedFire );

			int total = loadedIron + loadedGrape + loadedFire;
			if ( total > 0 )
			{
				from.PlaySound( 0x042 );
				from.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.ammo_loaded", loadedIron, loadedGrape, loadedFire ) );
				return total;
			}

			// Fallback 1: craft ammo directly from backpack materials (Iron Ingots + Sulfurous Ash)
			Container pack = from.Backpack;
			NavalAmmoType pref = GetPreferredAmmo( from );
			if ( pack != null )
			{
				int space = boat.MaxAmmoCapacityPerType - boat.GetAmmoCount( pref );
				if ( space <= 0 )
				{
					from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.magazine_full" ) );
					return 0;
				}

				if ( pack.GetAmount( typeof( IronIngot ) ) >= 5 && pack.GetAmount( typeof( SulfurousAsh ) ) >= 2 )
				{
					if ( pack.ConsumeTotal( typeof( IronIngot ), 5 ) && pack.ConsumeTotal( typeof( SulfurousAsh ), 2 ) )
					{
						int yield = pref == NavalAmmoType.FireChainshot ? 6 : ( pref == NavalAmmoType.Grapeshot ? 8 : 10 );
						int added = boat.AddAmmo( pref, yield );
						from.PlaySound( 0x02A );
						from.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.ammo_crafted", added, GetAmmoLabel( from, pref ) ) );
						return added;
					}
				}
			}

			// Fallback 2: Dockside quick-resupply for gold when in port or near Britain Harbor
			bool nearPort = BaseBoat.IsInPortTown( from ) || ( from.Map == Map.Sosaria && Distance2D( from.Location, new Point3D( 3035, 992, 0 ) ) <= 32.0 );
			if ( nearPort )
			{
				int goldCost = 150;
				bool paid = ( pack != null && pack.ConsumeTotal( typeof( Gold ), goldCost ) )
					|| ( from.BankBox != null && from.BankBox.ConsumeTotal( typeof( Gold ), goldCost ) );
				if ( paid )
				{
					int a1 = boat.AddAmmo( NavalAmmoType.Cannonball, 20 );
					int a2 = boat.AddAmmo( NavalAmmoType.Grapeshot, 10 );
					int a3 = boat.AddAmmo( NavalAmmoType.FireChainshot, 8 );
					int sum = a1 + a2 + a3;
					if ( sum > 0 )
					{
						from.PlaySound( 0x042 );
						from.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.ammo_bought", a1, a2, a3, goldCost ) );
						return sum;
					}
					else
					{
						from.AddToBackpack( new Gold( goldCost ) );
						from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.magazine_full" ) );
						return 0;
					}
				}
			}

			from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.no_ammo_supplies" ) );
			return 0;
		}

		private static void LoadAmmoPacksFromContainer( Container cont, BaseBoat boat, ref int iron, ref int grape, ref int fire )
		{
			if ( cont == null || cont.Deleted )
				return;

			List<Item> packs = new List<Item>();
			for ( int i = 0; i < cont.Items.Count; i++ )
			{
				Item it = cont.Items[i];
				if ( it is NavalAmmoPack )
					packs.Add( it );
			}

			for ( int i = 0; i < packs.Count; i++ )
			{
				NavalAmmoPack p = packs[i] as NavalAmmoPack;
				if ( p == null || p.Deleted )
					continue;
				int added = boat.AddAmmo( p.AmmoKind, p.Rounds );
				if ( added > 0 )
				{
					if ( p.AmmoKind == NavalAmmoType.Grapeshot ) grape += added;
					else if ( p.AmmoKind == NavalAmmoType.FireChainshot ) fire += added;
					else iron += added;

					if ( added >= p.Rounds )
						p.Delete();
					else
						p.Rounds -= added;
				}
			}
		}

		public static string GetAmmoLabel( Mobile from, NavalAmmoType ammo )
		{
			string key = ammo == NavalAmmoType.Grapeshot ? "naval.ammo.grapeshot"
				: ( ammo == NavalAmmoType.FireChainshot ? "naval.ammo.firechain" : "naval.ammo.cannonball" );
			return StringCatalog.ResolveByKey( from != null ? from.Account : null, key );
		}

		public static bool FireBestBroadside( Mobile gunner, BaseBoat boat, NavalAmmoType ammo )
		{
			if ( !GameplayFeatures.NavalCombat )
				return false;

			if ( boat == null || boat.Deleted )
				return false;

			BaseBoat portTarget = FindBestTargetInArc( boat, false, MaxShipCannonRange );
			BaseBoat starTarget = FindBestTargetInArc( boat, true, MaxShipCannonRange );

			if ( starTarget != null && portTarget == null )
				return FireBroadside( gunner, boat, true, ammo );
			if ( portTarget != null && starTarget == null )
				return FireBroadside( gunner, boat, false, ammo );

			if ( portTarget != null && starTarget != null )
			{
				double dPort = Distance2D( boat.Location, portTarget.Location );
				double dStar = Distance2D( boat.Location, starTarget.Location );
				return FireBroadside( gunner, boat, dStar < dPort, ammo );
			}

			// Neither side has a locked enemy; fire starboard if ready, else port.
			bool starReady = GetRemainingCooldownSeconds( boat, true ) <= 0.0;
			return FireBroadside( gunner, boat, starReady, ammo );
		}

		public static bool FireBroadside( Mobile gunner, BaseBoat boat, bool starboard, NavalAmmoType ammo )
		{
			if ( !GameplayFeatures.NavalCombat )
				return false;

			if ( boat == null || boat.Deleted || boat.Map == null || boat.Map == Map.Internal )
				return false;

			if ( !HasNavalCannons( boat ) )
			{
				if ( gunner != null )
					gunner.SendMessage( 0x22, StringCatalog.ResolveByKey( gunner.Account, "naval.msg.no_cannons" ) );
				return false;
			}

			double rem = GetRemainingCooldownSeconds( boat, starboard );
			if ( rem > 0.05 )
			{
				if ( gunner != null )
					gunner.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.reloading", rem.ToString( "0.0" ) ) );
				return false;
			}

			List<ShipCannon> sideCannons = new List<ShipCannon>();
			for ( int i = 0; i < boat.AttachedNavalItems.Count; i++ )
			{
				ShipCannon c = boat.AttachedNavalItems[i] as ShipCannon;
				if ( c != null && !c.Deleted && c.Starboard == starboard )
					sideCannons.Add( c );
			}

			if ( sideCannons.Count == 0 )
				return false;

			bool consumeShipAmmo = !boat.IsManagedWarship;
			int shotsToFire = sideCannons.Count;
			if ( consumeShipAmmo )
			{
				int available = boat.GetAmmoCount( ammo );
				if ( available <= 0 )
				{
					if ( gunner != null )
						gunner.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.out_of_ammo", GetAmmoLabel( gunner, ammo ) ) );
					return false;
				}
				if ( available < shotsToFire )
					shotsToFire = available;
			}

			double reloadSec = GetReloadSeconds( gunner, boat, false );
			Dictionary<Serial, DateTime> cdMap = starboard ? m_BoatStarboardCooldown : m_BoatPortCooldown;
			Dictionary<Serial, double> totMap = starboard ? m_BoatStarboardTotalCd : m_BoatPortTotalCd;
			Dictionary<Serial, bool> attMap = starboard ? m_BoatStarboardReloadAttempted : m_BoatPortReloadAttempted;
			Dictionary<Serial, bool> perfMap = starboard ? m_BoatStarboardPerfectReady : m_BoatPortPerfectReady;
			cdMap[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( reloadSec );
			totMap[boat.Serial] = reloadSec;
			attMap[boat.Serial] = false;

			double damageScale = 1.0;
			bool hadPerfect;
			if ( perfMap.TryGetValue( boat.Serial, out hadPerfect ) && hadPerfect )
			{
				perfMap[boat.Serial] = false;
				damageScale = 1.15;
			}

			BaseBoat lockedShip = FindBestTargetInArc( boat, starboard, MaxShipCannonRange );
			Direction sideDir = GetSideDirection( boat.SailHeading8, starboard );
			int vx = 0, vy = 0;
			Movement.Movement.Offset( sideDir, ref vx, ref vy );

			int autoRange = boat.AutoFireRange;
			double autoScatter = GetCannonDispersion( boat, false );

			// If player configured an auto-fire range, lock onto enemy ship only when inside valid [Min, Max]
			// and within ±5 tiles of the configured auto-fire range (enemy AI warships lock anywhere in [Min, Max]).
			bool useLockedShip = false;
			if ( lockedShip != null && !lockedShip.Deleted )
			{
				double targetDist = Distance2D( boat.Location, lockedShip.Location );
				if ( targetDist >= MinShipCannonRange && targetDist <= MaxShipCannonRange )
				{
					useLockedShip = boat.IsManagedWarship || Math.Abs( targetDist - autoRange ) <= 5.5;
				}
			}

			if ( gunner != null )
			{
				string key = starboard ? "naval.msg.fire_starboard" : "naval.msg.fire_port";
				gunner.SendMessage( 0x48, StringCatalog.ResolveByKey( gunner.Account, key ) );
			}

			int generation = BritainNavalSiege.DebugGeneration;
			bool siegeTarget = useLockedShip && BritainNavalSiege.TracksShip( lockedShip );
			for ( int i = 0; i < shotsToFire; i++ )
			{
				if ( consumeShipAmmo && !boat.ConsumeAmmo( ammo, 1 ) )
					break;

				ShipCannon cannon = sideCannons[i];
				int staggerMs = i * 115;
				Point3D baseAim;

				if ( useLockedShip && lockedShip != null && !lockedShip.Deleted )
				{
					baseAim = new Point3D( lockedShip.X, lockedShip.Y, lockedShip.Z + 4 );
				}
				else
				{
					baseAim = new Point3D( cannon.X + vx * autoRange, cannon.Y + vy * autoRange, boat.Z );
				}

				Point3D scatteredAim = ApplyBallisticScatter( baseAim, sideDir, autoScatter, boat.Map );
				Point3D targetCapture = scatteredAim;
				double dmgScaleCapture = damageScale;
				Timer.DelayCall( TimeSpan.FromMilliseconds( staggerMs ), delegate
				{
					if ( boat.Deleted || cannon.Deleted || ( siegeTarget && generation != BritainNavalSiege.DebugGeneration ) )
						return;
					LaunchCannonShot( gunner, boat, cannon.Location, boat.Map, targetCapture, ammo, false, dmgScaleCapture );
				} );
			}

			if ( gunner != null )
				PushHelmState( gunner, boat );

			return true;
		}

		public static BaseBoat FindBestTargetInArc( BaseBoat shooter, bool starboard, int maxRange )
		{
			if ( shooter == null || shooter.Map == null || shooter.Map == Map.Internal )
				return null;

			Direction sideDir = GetSideDirection( shooter.Facing, starboard );
			int vx = 0, vy = 0;
			Movement.Movement.Offset( sideDir, ref vx, ref vy );

			BaseBoat best = null;
			double bestDist = double.MaxValue;

			List<BaseBoat> boats = BaseBoat.Boats;
			for ( int i = 0; i < boats.Count; i++ )
			{
				BaseBoat candidate = boats[i];
				if ( candidate == null || candidate.Deleted || candidate == shooter || candidate.Map != shooter.Map )
					continue;
				if ( BaseBoat.isCarpet( candidate ) )
					continue;

				// Only auto-lock onto hostile vessels (enemy warships vs player ships, or vice versa).
				bool shooterIsEnemy = shooter.IsManagedWarship;
				bool candIsEnemy = candidate.IsManagedWarship;
				if ( shooterIsEnemy == candIsEnemy )
					continue;
				if ( GameplayFeatures.BritainSiegeGMOnly && !GameplayFeatures.CanUseBritainSiege( shooterIsEnemy ? candidate.Owner : shooter.Owner ) )
					continue;

				int dx = candidate.X - shooter.X;
				int dy = candidate.Y - shooter.Y;
				int forwardProj = dx * vx + dy * vy;
				int lateralProj = Math.Abs( dx * vy - dy * vx );

				if ( forwardProj < MinCannonRange || forwardProj > maxRange )
					continue;
				if ( lateralProj > Math.Max( 5, forwardProj / 2 + 2 ) )
					continue;

				double dist = Math.Sqrt( dx * dx + dy * dy );
				if ( dist < bestDist )
				{
					bestDist = dist;
					best = candidate;
				}
			}

			return best;
		}

		public static void BeginAimedShot( Mobile gunner, BaseBoat sourceBoat, Point3D muzzle, Map map, NavalAmmoType ammo, bool shoreBattery )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( gunner == null || map == null || map == Map.Internal )
				return;

			if ( sourceBoat != null && !sourceBoat.Deleted )
				SendShipRangeOverlay( gunner, sourceBoat, true, true );
			else if ( shoreBattery )
				SendShoreRangeOverlay( gunner, muzzle, true );

			int minR = shoreBattery ? MinShoreCannonRange : MinShipCannonRange;
			int maxR = shoreBattery ? MaxShoreCannonRange : MaxShipCannonRange;
			gunner.SendMessage( 0x59, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.target_cannon_range", minR, maxR ) );
			gunner.Target = new CannonAimTarget( sourceBoat, muzzle, map, ammo, shoreBattery );
		}

		public static void LaunchCannonShot( Mobile attacker, BaseBoat sourceBoat, Point3D muzzle, Map map, Point3D targetLoc, NavalAmmoType ammo, bool shoreBattery )
		{
			LaunchCannonShot( attacker, sourceBoat, muzzle, map, targetLoc, ammo, shoreBattery, 1.0 );
		}

		public static void LaunchCannonShot( Mobile attacker, BaseBoat sourceBoat, Point3D muzzle, Map map, Point3D targetLoc, NavalAmmoType ammo, bool shoreBattery, double damageScale )
		{
			if ( !GameplayFeatures.NavalCombat || ( shoreBattery && !GameplayFeatures.CanUseBritainSiege( attacker ) ) )
				return;

			// A saved enemy hull is not part of a new encounter after restart.
			if ( sourceBoat != null && sourceBoat.IsManagedWarship &&
				( !BritainNavalSiege.IsActive || !BritainNavalSiege.TracksShip( sourceBoat ) ) )
				return;

			if ( map == null || map == Map.Internal )
				return;

			double dist = Distance2D( muzzle, targetLoc );
			int maxRange = shoreBattery ? MaxShoreCannonRange : ( MaxShipCannonRange + 4 );
			if ( dist > maxRange + 4 )
			{
				if ( attacker != null )
					attacker.SendMessage( 0x22, StringCatalog.ResolveByKey( attacker.Account, "naval.msg.out_of_range" ) );
				return;
			}

			// Predict what the shot will strike to pick the right impact animation.
			BaseBoat hitBoat = FindBoatNearImpact( targetLoc, map, sourceBoat, 3 );
			bool isWater = IsWaterPoint( targetLoc, map );

			NavalImpactType impactType;
			if ( hitBoat != null )
				impactType = NavalImpactType.WoodHullHit;
			else if ( isWater )
				impactType = NavalImpactType.WaterSplash;
			else
				impactType = NavalImpactType.StoneCastleHit;

			// Punchy high-velocity naval artillery ballistics (flatter broadside arc vs steeper shore mortar arc)
			int flightMs = shoreBattery
				? (int)Math.Max( 280, Math.Min( 1150, 240 + dist * 36.0 ) )
				: (int)Math.Max( 240, Math.Min( 980, 190 + dist * 33.0 ) );
			int peakPx = shoreBattery
				? (int)Math.Max( 42, Math.Min( 145, 36 + dist * 4.4 ) )
				: (int)Math.Max( 24, Math.Min( 96, 18 + dist * 3.1 ) );

			NavalEffectPackets.SendCannonVolley( map, muzzle, targetLoc, ammo, impactType, flightMs, peakPx );

			double dmgCapture = damageScale <= 0.1 ? 1.0 : damageScale;
			int generation = BritainNavalSiege.DebugGeneration;
			bool siegeShot = BritainNavalSiege.TracksShip( sourceBoat ) || BritainNavalSiege.TracksShip( hitBoat );
			Timer.DelayCall( TimeSpan.FromMilliseconds( flightMs ), delegate
			{
				if ( siegeShot && generation != BritainNavalSiege.DebugGeneration )
					return;
				ResolveCannonImpact( attacker, sourceBoat, map, targetLoc, ammo, shoreBattery, dmgCapture );
			} );
		}

		private static void ResolveCannonImpact( Mobile attacker, BaseBoat sourceBoat, Map map, Point3D targetLoc, NavalAmmoType ammo, bool shoreBattery, double damageScale )
		{
			if ( map == null || map == Map.Internal )
				return;

			int splashRadius = ( ammo == NavalAmmoType.ShoreHeavyShell || shoreBattery ) ? 4 : ( ammo == NavalAmmoType.Grapeshot ? 4 : 3 );
			BaseBoat victimBoat = FindBoatNearImpact( targetLoc, map, sourceBoat, splashRadius );

			// Resolve permissions at impact too, since a different ship may move into the shot.
			bool siegeFire = shoreBattery || ( sourceBoat != null && sourceBoat.IsManagedWarship );
			if ( victimBoat != null && GameplayFeatures.BritainSiegeGMOnly )
			{
				if ( siegeFire && !victimBoat.IsManagedWarship && !GameplayFeatures.CanUseBritainSiege( victimBoat.Owner ) )
					victimBoat = null;
				else if ( victimBoat.IsManagedWarship && sourceBoat != null && !sourceBoat.IsManagedWarship && !GameplayFeatures.CanUseBritainSiege( sourceBoat.Owner ) )
					victimBoat = null;
			}

			if ( victimBoat != null && !victimBoat.Deleted )
			{
				int hullDamage;
				if ( ammo == NavalAmmoType.ShoreHeavyShell || shoreBattery )
					hullDamage = Utility.RandomMinMax( 85, 125 );
				else if ( ammo == NavalAmmoType.Cannonball )
					hullDamage = Utility.RandomMinMax( 55, 85 );
				else if ( ammo == NavalAmmoType.FireChainshot )
					hullDamage = Utility.RandomMinMax( 38, 58 );
				else // Grapeshot: light hull damage, brutal anti-crew
					hullDamage = Utility.RandomMinMax( 18, 30 );

				// Direct center hit bonus
				double centerDist = Distance2D( targetLoc, victimBoat.Location );
				if ( centerDist <= 2.5 )
					hullDamage = (int)( hullDamage * 1.25 );

				if ( HasOrdnanceBuff( attacker ) )
					hullDamage = (int)( hullDamage * 1.15 );

				if ( damageScale != 1.0 )
					hullDamage = (int)Math.Round( hullDamage * damageScale );

				ApplyHullDamage( victimBoat, hullDamage, attacker, ammo, targetLoc );
			}

			// Crew / ground splash damage
			int crewDamageMin = ammo == NavalAmmoType.Grapeshot ? 45 : ( shoreBattery ? 35 : 22 );
			int crewDamageMax = ammo == NavalAmmoType.Grapeshot ? 75 : ( shoreBattery ? 58 : 38 );

			List<Mobile> targets = new List<Mobile>();
			IPooledEnumerable eable = map.GetMobilesInRange( targetLoc, splashRadius );
			foreach ( Mobile m in eable )
			{
				if ( m == null || m.Deleted || !m.Alive || m == attacker )
					continue;
				if ( m is BaseVendor || m.Blessed )
					continue;
				if ( GameplayFeatures.BritainSiegeGMOnly )
				{
					BaseCreature creature = m as BaseCreature;
					Mobile player = creature != null ? creature.GetMaster() : m;
					if ( siegeFire && player is PlayerMobile && !GameplayFeatures.CanUseBritainSiege( player ) )
						continue;
					if ( !GameplayFeatures.CanUseBritainSiege( attacker ) &&
						( m is SiegeDeckGunner || m is SiegeDeckArcher || m is SiegeCorsairRaider || m is SiegePowderSapper ) )
						continue;
				}
				// Friendly fire protection: players' cannons don't hurt other players or town guards
				if ( attacker is PlayerMobile && ( m is PlayerMobile || ( m is BaseCreature && ( (BaseCreature)m ).Karma > 0 && !( (BaseCreature)m ).AlwaysAttackable ) ) )
					continue;
				// Enemy warships don't blast fellow enemy raiders
				if ( sourceBoat != null && sourceBoat.IsManagedWarship && m is BaseCreature && !( (BaseCreature)m ).Controlled )
					continue;

				targets.Add( m );
			}
			eable.Free();

			for ( int i = 0; i < targets.Count; i++ )
			{
				Mobile m = targets[i];
				int dmg = Utility.RandomMinMax( crewDamageMin, crewDamageMax );
				if ( m is PlayerMobile )
					dmg = Math.Min( dmg, 32 ); // Keep naval combat thrilling without unfair one-shots
				m.Damage( dmg, attacker );
			}
		}

		public static void ApplyHullDamage( BaseBoat victim, int damage, Mobile attacker, NavalAmmoType ammo, Point3D hitLoc )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( victim == null || victim.Deleted || victim.IsSinking || damage <= 0 )
				return;

			// Shared by direct impacts, mines, fire damage and secondary explosions.
			if ( victim.IsManagedWarship && GameplayFeatures.BritainSiegeGMOnly && !GameplayFeatures.CanUseBritainSiege( attacker ) )
				return;

			int oldHull = victim.HullHits;
			victim.HullHits = Math.Max( 0, oldHull - damage );
			int newHull = victim.HullHits;
			int maxHull = victim.MaxHullHits;
			bool sunk = ( newHull <= 0 );

			byte stage = ComputeDamageStage( newHull, maxHull );
			NavalEffectPackets.SendShipDamageState( victim, stage );

			if ( ammo == NavalAmmoType.FireChainshot && !sunk )
			{
				victim.ApplyChainSlow( TimeSpan.FromSeconds( 8.0 ) );
				StartHullFireDoT( victim, attacker );
			}

			if ( attacker != null && attacker is PlayerMobile )
			{
				attacker.SendMessage(
					sunk ? 0x35 : 0x59,
					StringCatalog.ResolveFormatByKey(
						attacker.Account,
						sunk ? "naval.msg.ship_sunk" : "naval.msg.ship_hit",
						damage,
						newHull,
						maxHull
					)
				);
			}

			if ( victim.TillerMan != null && !victim.TillerMan.Deleted && !victim.IsManagedWarship )
			{
				victim.TillerMan.PublicOverheadMessage(
					MessageType.Regular,
					0x22,
					false,
					string.Format( "Hull {0}/{1} (-{2})", newHull, maxHull, damage )
				);
			}

			if ( OnShipDamaged != null )
				OnShipDamaged( victim, attacker, damage, sunk );

			if ( sunk )
			{
				SinkCombatShip( victim, attacker );
			}
		}

		public static byte ComputeDamageStage( int hull, int maxHull )
		{
			if ( maxHull <= 0 ) return 0;
			double ratio = (double)hull / maxHull;
			if ( ratio <= 0.0 ) return 3;
			if ( ratio < 0.35 ) return 2;
			if ( ratio < 0.65 ) return 1;
			return 0;
		}

		private static void StartHullFireDoT( BaseBoat victim, Mobile attacker )
		{
			if ( victim == null || victim.Deleted )
				return;

			Timer existing;
			if ( m_ActiveFireTimers.TryGetValue( victim.Serial, out existing ) && existing != null )
				existing.Stop();

			int ticksRemaining = 4;
			Timer t = null;
			t = Timer.DelayCall( TimeSpan.FromSeconds( 2.0 ), TimeSpan.FromSeconds( 2.0 ), delegate
			{
				if ( victim.Deleted || victim.HullHits <= 0 || ticksRemaining <= 0 )
				{
					if ( t != null ) t.Stop();
					m_ActiveFireTimers.Remove( victim.Serial );
					return;
				}
				ticksRemaining--;
				NavalEffectPackets.SendImpactBurst( victim.Map, new Point3D( victim.X, victim.Y, victim.Z + 6 ), NavalImpactType.WoodHullHit, 70 );
				ApplyHullDamage( victim, 18, attacker, NavalAmmoType.Cannonball, victim.Location );
			} );
			m_ActiveFireTimers[victim.Serial] = t;
		}

		public static void SinkCombatShip( BaseBoat boat )
		{
			SinkCombatShip( boat, null );
		}

		public static void SinkCombatShip( BaseBoat boat, Mobile killer )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( boat == null || boat.Deleted || boat.IsSinking )
				return;

			boat.IsSinking = true;
			Map map = boat.Map;
			Point3D loc = boat.Location;
			bool isEnemyWarship = boat.IsManagedWarship;
			bool isFlagship = ( boat is GalleonLarge );
			boat.StopMove( false );

			Timer fireTimer;
			if ( m_ActiveFireTimers.TryGetValue( boat.Serial, out fireTimer ) && fireTimer != null )
			{
				fireTimer.Stop();
				m_ActiveFireTimers.Remove( boat.Serial );
			}

			// Pick dramatic capsize/plunge style: Flagship magazine blowout, cutters bow-plunge, galleons capsize
			byte sinkStyle = isFlagship ? (byte)3 : ( ( boat is SmallBoat || boat is SmallDragonBoat ) ? (byte)2 : (byte)Utility.Random( 2 ) );
			const int SinkDurationMs = 5500;

			// Remove 2D deck cannon items immediately on sink so no static 2D cannons float in mid-air over the capsizing 3D hull
			if ( boat.AttachedNavalItems != null )
			{
				for ( int i = boat.AttachedNavalItems.Count - 1; i >= 0; --i )
				{
					Item att = boat.AttachedNavalItems[i];
					if ( att != null && !att.Deleted )
						att.Delete();
				}
				boat.AttachedNavalItems.Clear();
			}

			// Keep heavy battle-damaged stage active and broadcast 4-phase 3D sinking animation!
			NavalEffectPackets.SendShipDamageState( boat, 3 );
			NavalEffectPackets.SendShipSink( boat, SinkDurationMs, sinkStyle );
			NavalEffectPackets.SendImpactBurst( map, loc, NavalImpactType.ShipSink, isFlagship ? 220 : 185 );

			// Rescue players aboard a sinking player boat to Britain Dock so naval combat is exciting without harsh griefing
			if ( !isEnemyWarship && map != null && map != Map.Internal )
			{
				List<IEntity> aboard = boat.GetMovingEntities();
				for ( int i = 0; i < aboard.Count; i++ )
				{
					PlayerMobile pm = aboard[i] as PlayerMobile;
					if ( pm != null && !pm.Deleted )
					{
						pm.SendMessage( 0x22, StringCatalog.ResolveByKey( pm.Account, "naval.msg.abandon_ship" ) );
						pm.MoveToWorld( new Point3D( 3038, 996, 0 ), Map.Sosaria );
					}
				}
			}

			// Suppress only old encounter callbacks after a GM jump. Ordinary cleanup
			// may remove a hull before its last salvage callback and must not cancel it.
			int generation = BritainNavalSiege.DebugGeneration;
			bool siegeSink = BritainNavalSiege.TracksShip( boat );

			// Phase 2 (1.55s): Secondary powder-magazine detonation + chain splash damage to nearby enemy vessels/raiders!
			Timer.DelayCall( TimeSpan.FromMilliseconds( 1550 ), delegate
			{
				if ( map == null || map == Map.Internal || ( siegeSink && generation != BritainNavalSiege.DebugGeneration ) )
					return;

				Point3D midBlast = new Point3D( loc.X + Utility.RandomMinMax( -1, 1 ), loc.Y + Utility.RandomMinMax( -1, 1 ), loc.Z + 6 );
				NavalEffectPackets.SendImpactBurst( map, midBlast, NavalImpactType.WoodHullHit, isFlagship ? 200 : 165 );

				if ( isEnemyWarship )
				{
					// Chain blast damages other tightly grouped enemy warships within 6 tiles!
					List<BaseBoat> boats = BaseBoat.Boats;
					List<BaseBoat> hitPeers = new List<BaseBoat>();
					for ( int i = 0; i < boats.Count; i++ )
					{
						BaseBoat other = boats[i];
						if ( other == null || other.Deleted || other == boat || other.IsSinking || !other.IsManagedWarship || other.Map != map )
							continue;
						if ( Distance2D( loc, other.Location ) <= 6.5 )
							hitPeers.Add( other );
					}
					for ( int i = 0; i < hitPeers.Count; i++ )
					{
						int chainDmg = isFlagship ? Utility.RandomMinMax( 45, 70 ) : Utility.RandomMinMax( 28, 46 );
						ApplyHullDamage( hitPeers[i], chainDmg, killer, NavalAmmoType.FireChainshot, hitPeers[i].Location );
					}
					if ( hitPeers.Count > 0 && killer is PlayerMobile )
					{
						killer.SendMessage( 0x35, StringCatalog.ResolveByKey( killer.Account, "naval.msg.magazine_chain" ) );
					}
				}
			} );

			// Phase 3 (3.25s): Deck floods beneath churning sea geysers
			Timer.DelayCall( TimeSpan.FromMilliseconds( 3250 ), delegate
			{
				if ( map != null && map != Map.Internal && ( !siegeSink || generation == BritainNavalSiege.DebugGeneration ) )
					NavalEffectPackets.SendImpactBurst( map, new Point3D( loc.X + 1, loc.Y - 1, loc.Z ), NavalImpactType.WaterSplash, 160 );
			} );

			// Phase 4 (4.90s): Final vortex splash + spawn salvageable floating naval flotsam crate for enemy warships!
			Timer.DelayCall( TimeSpan.FromMilliseconds( 4900 ), delegate
			{
				if ( map == null || map == Map.Internal || ( siegeSink && generation != BritainNavalSiege.DebugGeneration ) )
					return;

				NavalEffectPackets.SendImpactBurst( map, loc, NavalImpactType.WaterSplash, isFlagship ? 190 : 150 );

				if ( isEnemyWarship )
				{
					NavalWreckageFlotsam flotsam = new NavalWreckageFlotsam( isFlagship );
					flotsam.MoveToWorld( new Point3D( loc.X, loc.Y, loc.Z ), map );
					BritainNavalSiege.TrackWreckage( boat, flotsam );

					// Decorative floating broken hull timbers that fade away in 22 seconds
					for ( int d = 0; d < 2; d++ )
					{
						Static plank = new Static( d == 0 ? 0x1BD7 : 0x0DE1 );
						plank.Name = "floating wreckage timber";
						plank.Hue = 0x455;
						plank.MoveToWorld( new Point3D( loc.X + ( d == 0 ? -1 : 1 ), loc.Y + ( d == 0 ? 1 : -1 ), loc.Z ), map );
						BritainNavalSiege.TrackWreckage( boat, plank );
						Static capturePlank = plank;
						Timer.DelayCall( TimeSpan.FromSeconds( 22.0 ), delegate
						{
							if ( capturePlank != null && !capturePlank.Deleted )
								capturePlank.Delete();
						} );
					}
				}
			} );

			// Cleanly remove server boat entity right as the 3D topmasts disappear beneath the waves
			Timer.DelayCall( TimeSpan.FromMilliseconds( SinkDurationMs - 100 ), delegate
			{
				if ( !boat.Deleted )
					boat.Delete();
			} );
		}

		public static bool RepairShipWithKit( Mobile from, BaseBoat boat )
		{
			if ( !GameplayFeatures.NavalCombat )
				return false;

			if ( from == null || boat == null || boat.Deleted )
				return false;

			if ( boat.HullHits >= boat.MaxHullHits )
			{
				from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.hull_full" ) );
				return false;
			}

			DateTime nextRepair;
			if ( m_BoatKitRepairCooldown.TryGetValue( boat.Serial, out nextRepair ) && DateTime.UtcNow < nextRepair )
			{
				double rem = ( nextRepair - DateTime.UtcNow ).TotalSeconds;
				from.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.repair_cooldown", rem.ToString( "0.0" ) ) );
				return false;
			}

			int heal = 200;
			boat.HullHits = Math.Min( boat.MaxHullHits, boat.HullHits + heal );
			m_BoatKitRepairCooldown[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( 4.0 );
			from.PlaySound( 0x23D );

			Timer fireTimer;
			if ( m_ActiveFireTimers.TryGetValue( boat.Serial, out fireTimer ) && fireTimer != null )
			{
				fireTimer.Stop();
				m_ActiveFireTimers.Remove( boat.Serial );
			}

			NavalEffectPackets.SendShipDamageState( boat, ComputeDamageStage( boat.HullHits, boat.MaxHullHits ) );
			from.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.repaired", heal, boat.HullHits, boat.MaxHullHits ) );
			return true;
		}

		public static bool RepairShip( Mobile from, BaseBoat boat )
		{
			if ( !GameplayFeatures.NavalCombat )
				return false;

			if ( from == null || boat == null || boat.Deleted )
				return false;

			if ( boat.HullHits >= boat.MaxHullHits )
			{
				from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.hull_full" ) );
				return false;
			}

			DateTime nextRepair;
			if ( m_BoatRepairCooldown.TryGetValue( boat.Serial, out nextRepair ) && DateTime.UtcNow < nextRepair )
			{
				double rem = ( nextRepair - DateTime.UtcNow ).TotalSeconds;
				from.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.repair_cooldown", rem.ToString( "0.0" ) ) );
				return false;
			}

			int heal = 95 + (int)( from.Skills[SkillName.Carpentry].Value * 0.8 );
			Container pack = from.Backpack;
			if ( pack != null && pack.ConsumeTotal( typeof( Board ), 10 ) )
			{
				heal += 75;
			}

			boat.HullHits = Math.Min( boat.MaxHullHits, boat.HullHits + heal );
			m_BoatRepairCooldown[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( 8.0 );
			from.PlaySound( 0x23D );

			// Extinguish active hull fire
			Timer fireTimer;
			if ( m_ActiveFireTimers.TryGetValue( boat.Serial, out fireTimer ) && fireTimer != null )
			{
				fireTimer.Stop();
				m_ActiveFireTimers.Remove( boat.Serial );
			}

			NavalEffectPackets.SendShipDamageState( boat, ComputeDamageStage( boat.HullHits, boat.MaxHullHits ) );
			from.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.repaired", heal, boat.HullHits, boat.MaxHullHits ) );
			return true;
		}

		public static BaseBoat FindBoatNearImpact( Point3D impact, Map map, BaseBoat exclude, int radius )
		{
			if ( map == null || map == Map.Internal )
				return null;

			BaseBoat best = null;
			double bestDist = double.MaxValue;
			List<BaseBoat> boats = BaseBoat.Boats;

			for ( int i = 0; i < boats.Count; i++ )
			{
				BaseBoat b = boats[i];
				if ( b == null || b.Deleted || b == exclude || b.IsSinking || b.Map != map || BaseBoat.isCarpet( b ) )
					continue;

				if ( b.Contains( impact.X, impact.Y ) )
					return b;

				double d = Distance2D( impact, b.Location );
				if ( d <= radius + 2.5 && d < bestDist )
				{
					bestDist = d;
					best = b;
				}
			}

			return best;
		}

		public static bool IsWaterPoint( Point3D loc, Map map )
		{
			if ( map == null || map == Map.Internal )
				return false;

			LandTile land = map.Tiles.GetLandTile( loc.X, loc.Y );
			if ( Worlds.IsWaterTile( land.ID, 0 ) )
				return true;

			StaticTile[] statics = map.Tiles.GetStaticTiles( loc.X, loc.Y, true );
			for ( int i = 0; i < statics.Length; i++ )
			{
				if ( Worlds.IsWaterTile( statics[i].ID, 0 ) )
					return true;
			}
			return false;
		}

		// High Seas 0xBF subcommand 0x33: smooth mouse/key/BoatControl steering
		private static void OnBoatMoveRequest( NetState state, PacketReader pvSrc )
		{
			Mobile from = state.Mobile;
			if ( from == null || from.Deleted || !from.Alive )
				return;

			// Packet payload after 0xBF + len + subcmd(0x33): serial(4), dir(1), speed(1)
			if ( pvSrc.Size < 11 )
				return;

			pvSrc.ReadInt32(); // player/boat serial
			Direction worldDir = (Direction)( pvSrc.ReadByte() & 0x7 );
			byte speed = pvSrc.ReadByte();

			BaseBoat boat = BaseBoat.FindBoatAt( from.Location, from.Map );
			if ( boat == null || !boat.CanCommand( from ) )
				return;

			if ( speed == 0 )
			{
				boat.StopMove( false );
				return;
			}

			if ( boat.Anchored )
				boat.RaiseAnchor( false );

			int intervalMs = boat.GetEffectiveMoveIntervalMs( from, speed >= 2 );
			boat.StartSmoothWorldMove( worldDir, intervalMs, true );
		}

		public static bool IsInHelmMode( Mobile from )
		{
			return from != null && m_HelmBoats.ContainsKey( from.Serial );
		}

		public static void EnterHelmMode( Mobile from, BaseBoat boat )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || boat == null || boat.Deleted || BaseBoat.isCarpet( boat ) )
				return;

			from.CloseGump( typeof( NavalHelmGump ) );

			if ( !HasNavalCannons( boat ) )
				EquipNavalCannons( boat );

			boat.ShowRangeOverlay = true;
			m_HelmBoats[from.Serial] = boat;

			Timer old;
			if ( m_HelmSyncTimers.TryGetValue( from.Serial, out old ) && old != null )
				old.Stop();

			PushHelmState( from, boat );
			SendShipRangeOverlay( from, boat, true, false );
			from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.helm_entered" ) );

			Mobile mCapture = from;
			BaseBoat bCapture = boat;
			Timer sync = Timer.DelayCall( TimeSpan.FromMilliseconds( 450 ), TimeSpan.FromMilliseconds( 450 ), delegate
			{
				if ( mCapture == null || mCapture.Deleted || mCapture.NetState == null || bCapture == null || bCapture.Deleted || !bCapture.Contains( mCapture ) )
				{
					ExitHelmMode( mCapture, bCapture );
					return;
				}
				PushHelmState( mCapture, bCapture );
			} );
			m_HelmSyncTimers[from.Serial] = sync;
		}

		public static void EnterFreeDeckMode( Mobile from, BaseBoat boat )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || boat == null || boat.Deleted || BaseBoat.isCarpet( boat ) )
				return;

			ExitHelmMode( from, boat, true );

			if ( boat.ShowRangeOverlay )
				SendShipRangeOverlay( from, boat, true, false );

			from.CloseGump( typeof( NavalHelmGump ) );
			from.SendGump( new NavalHelmGump( from, boat ) );
			from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.free_mode_entered" ) );
		}

		public static void ExitHelmMode( Mobile from, BaseBoat boat )
		{
			ExitHelmMode( from, boat, false );
		}

		public static void ExitHelmMode( Mobile from, BaseBoat boat, bool silent )
		{
			if ( from == null )
				return;

			Timer old;
			if ( m_HelmSyncTimers.TryGetValue( from.Serial, out old ) )
			{
				if ( old != null ) old.Stop();
				m_HelmSyncTimers.Remove( from.Serial );
			}
			m_HelmBoats.Remove( from.Serial );

			if ( !from.Deleted && from.NetState != null )
			{
				NavalEffectPackets.SendHelmState( from, null, false, GetPreferredAmmo( from ), 0.0, 0.0, 0.0, 0.0, false, false, BaseBoat.GetGlobalWindDirection(), BaseBoat.GetGlobalWindStrengthPct() );
				SendShipRangeOverlay( from, null, false, false );
				if ( !silent )
					from.SendMessage( 0x3B2, StringCatalog.ResolveByKey( from.Account, "naval.msg.helm_exited" ) );
			}
		}

		public static void PushHelmState( Mobile from, BaseBoat boat )
		{
			if ( from == null || from.Deleted || from.NetState == null || boat == null || boat.Deleted )
				return;

			if ( !m_HelmBoats.ContainsKey( from.Serial ) )
				return;

			double portCd = GetRemainingCooldownSeconds( boat, false );
			double starCd = GetRemainingCooldownSeconds( boat, true );
			double portTot = 0.0;
			double starTot = 0.0;
			m_BoatPortTotalCd.TryGetValue( boat.Serial, out portTot );
			m_BoatStarboardTotalCd.TryGetValue( boat.Serial, out starTot );
			if ( portCd <= 0.05 ) portTot = 0.0;
			if ( starCd <= 0.05 ) starTot = 0.0;

			bool portPerf = false;
			bool starPerf = false;
			m_BoatPortPerfectReady.TryGetValue( boat.Serial, out portPerf );
			m_BoatStarboardPerfectReady.TryGetValue( boat.Serial, out starPerf );

			NavalEffectPackets.SendHelmState(
				from,
				boat,
				true,
				GetPreferredAmmo( from ),
				portCd,
				portTot,
				starCd,
				starTot,
				portPerf,
				starPerf,
				BaseBoat.GetGlobalWindDirection(),
				BaseBoat.GetGlobalWindStrengthPct()
			);
		}

		public static void ApplyActiveReload( Mobile from, BaseBoat boat, bool starboard, int result )
		{
			if ( from == null || boat == null || boat.Deleted )
				return;

			double rem = GetRemainingCooldownSeconds( boat, starboard );
			if ( rem <= 0.08 )
				return;

			Dictionary<Serial, bool> attMap = starboard ? m_BoatStarboardReloadAttempted : m_BoatPortReloadAttempted;
			bool already;
			if ( attMap.TryGetValue( boat.Serial, out already ) && already )
				return;
			attMap[boat.Serial] = true;

			Dictionary<Serial, DateTime> cdMap = starboard ? m_BoatStarboardCooldown : m_BoatPortCooldown;
			Dictionary<Serial, bool> perfMap = starboard ? m_BoatStarboardPerfectReady : m_BoatPortPerfectReady;

			if ( result == 2 )
			{
				// Perfect Reload: instant ready + 15% damage buff on next salvo
				cdMap[boat.Serial] = DateTime.UtcNow;
				perfMap[boat.Serial] = true;
				Effects.PlaySound( from.Location, from.Map, 0x5B5 );
				from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "naval.msg.reload_perfect" ) );
			}
			else if ( result == 1 )
			{
				// Good Reload: -25% remaining reload time
				cdMap[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( rem * 0.75 );
				Effects.PlaySound( from.Location, from.Map, 0x04A );
				from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.reload_good" ) );
			}
			else
			{
				// Miss/Jam: +35% remaining reload penalty
				double newRem = Math.Min( 10.0, rem * 1.35 );
				cdMap[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( newRem );
				Effects.PlaySound( from.Location, from.Map, 0x040 );
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.reload_jam" ) );
			}

			PushHelmState( from, boat );
		}

		public static bool FireManualAimedFromHelm( Mobile gunner, BaseBoat boat, Point3D dst, int sideHint, int convergencePct )
		{
			if ( !GameplayFeatures.NavalCombat )
				return false;

			if ( gunner == null || boat == null || boat.Deleted || boat.IsManagedWarship || boat.Map == null || boat.Map == Map.Internal )
				return false;

			double dist = Distance2D( boat.Location, dst );
			if ( dist < MinShipCannonRange )
			{
				gunner.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.too_close", MinShipCannonRange ) );
				return false;
			}
			if ( dist > MaxShipCannonRange )
			{
				gunner.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.out_of_range_max", MaxShipCannonRange ) );
				return false;
			}

			NavalAmmoType ammo = GetPreferredAmmo( gunner );
			if ( !boat.IsManagedWarship && boat.GetAmmoCount( ammo ) <= 0 )
			{
				gunner.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.out_of_ammo", GetAmmoLabel( gunner, ammo ) ) );
				return false;
			}

			bool useStarboard;
			if ( sideHint == 0 )
				useStarboard = false;
			else if ( sideHint == 1 )
				useStarboard = true;
			else
			{
				Direction sideStar = GetSideDirection( boat.SailHeading8, true );
				int vx = 0, vy = 0;
				Movement.Movement.Offset( sideStar, ref vx, ref vy );
				useStarboard = ( ( dst.X - boat.X ) * vx + ( dst.Y - boat.Y ) * vy ) >= 0;
			}

			double rem = GetRemainingCooldownSeconds( boat, useStarboard );
			if ( rem > 0.05 )
			{
				gunner.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.reloading", rem.ToString( "0.0" ) ) );
				return false;
			}

			if ( !boat.IsManagedWarship && !boat.ConsumeAmmo( ammo, 1 ) )
				return false;

			double reloadSec = GetReloadSeconds( gunner, boat, false ) * 0.78;
			Dictionary<Serial, DateTime> cdMap = useStarboard ? m_BoatStarboardCooldown : m_BoatPortCooldown;
			Dictionary<Serial, double> totMap = useStarboard ? m_BoatStarboardTotalCd : m_BoatPortTotalCd;
			Dictionary<Serial, bool> attMap = useStarboard ? m_BoatStarboardReloadAttempted : m_BoatPortReloadAttempted;
			Dictionary<Serial, bool> perfMap = useStarboard ? m_BoatStarboardPerfectReady : m_BoatPortPerfectReady;
			cdMap[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( reloadSec );
			totMap[boat.Serial] = reloadSec;
			attMap[boat.Serial] = false;

			double dmgScale = 1.0;
			bool hadPerf;
			if ( perfMap.TryGetValue( boat.Serial, out hadPerf ) && hadPerf )
			{
				perfMap[boat.Serial] = false;
				dmgScale = 1.15;
			}

			double conv = Math.Max( 0.0, Math.Min( 1.0, convergencePct / 100.0 ) );
			double autoSc = GetCannonDispersion( boat, false );
			double manSc = GetCannonDispersion( boat, true );
			double scatter = autoSc + ( manSc - autoSc ) * conv;

			Direction fireDir = Utility.GetDirection( boat.Location, dst );
			Point3D scatteredDst = ApplyBallisticScatter( dst, fireDir, scatter, boat.Map );
			LaunchCannonShot( gunner, boat, boat.Location, boat.Map, scatteredDst, ammo, false, dmgScale );
			PushHelmState( gunner, boat );
			return true;
		}

		public static bool FireBowChaser( Mobile gunner, BaseBoat boat, Point3D aimHint )
		{
			if ( !GameplayFeatures.NavalCombat )
				return false;

			if ( gunner == null || boat == null || boat.Deleted || boat.IsManagedWarship || boat.Map == null || boat.Map == Map.Internal )
				return false;

			DateTime readyAt;
			if ( m_BoatBowChaserCooldown.TryGetValue( boat.Serial, out readyAt ) && DateTime.UtcNow < readyAt )
			{
				double rem = ( readyAt - DateTime.UtcNow ).TotalSeconds;
				gunner.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.bow_chaser_cd", rem.ToString( "0.0" ) ) );
				return false;
			}

			NavalAmmoType ammo = GetPreferredAmmo( gunner );
			if ( !boat.IsManagedWarship && !boat.ConsumeAmmo( ammo, 1 ) )
			{
				gunner.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.out_of_ammo", GetAmmoLabel( gunner, ammo ) ) );
				return false;
			}

			m_BoatBowChaserCooldown[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( 1.8 );

			int fx = 0, fy = 0;
			Movement.Movement.Offset( boat.SailHeading8, ref fx, ref fy );
			double aimDist = Distance2D( boat.Location, aimHint );
			Point3D targetLoc = ( aimDist >= 5.0 && aimDist <= 24.0 )
				? aimHint
				: new Point3D( boat.X + fx * 15, boat.Y + fy * 15, boat.Z );

			Point3D scattered = ApplyBallisticScatter( targetLoc, boat.SailHeading8, 0.55, boat.Map );
			Point3D bowMuzzle = new Point3D( boat.X + fx * 3, boat.Y + fy * 3, boat.Z + 5 );
			gunner.SendMessage( 0x59, StringCatalog.ResolveByKey( gunner.Account, "naval.msg.fire_bow_chaser" ) );
			LaunchCannonShot( gunner, boat, bowMuzzle, boat.Map, scattered, ammo, false, 0.65 );
			PushHelmState( gunner, boat );
			return true;
		}

		public static bool DropSternMine( Mobile gunner, BaseBoat boat )
		{
			if ( !GameplayFeatures.NavalCombat )
				return false;

			if ( gunner == null || boat == null || boat.Deleted || boat.IsManagedWarship || boat.Map == null || boat.Map == Map.Internal )
				return false;

			DateTime readyAt;
			if ( m_BoatSternMineCooldown.TryGetValue( boat.Serial, out readyAt ) && DateTime.UtcNow < readyAt )
			{
				double rem = ( readyAt - DateTime.UtcNow ).TotalSeconds;
				gunner.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.stern_mine_cd", rem.ToString( "0.0" ) ) );
				return false;
			}

			NavalAmmoType ammo = GetPreferredAmmo( gunner );
			if ( !boat.IsManagedWarship && !boat.ConsumeAmmo( ammo, 1 ) )
			{
				gunner.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( gunner.Account, "naval.msg.out_of_ammo", GetAmmoLabel( gunner, ammo ) ) );
				return false;
			}

			m_BoatSternMineCooldown[boat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( 6.5 );

			int fx = 0, fy = 0;
			Movement.Movement.Offset( boat.SailHeading8, ref fx, ref fy );
			Point3D dropLoc = new Point3D( boat.X - fx * 4, boat.Y - fy * 4, boat.Z );
			NavalSeaMine mine = new NavalSeaMine( gunner, boat );
			mine.MoveToWorld( dropLoc, boat.Map );
			Effects.PlaySound( dropLoc, boat.Map, 0x026 );
			gunner.SendMessage( 0x48, StringCatalog.ResolveByKey( gunner.Account, "naval.msg.stern_mine_dropped" ) );
			PushHelmState( gunner, boat );
			return true;
		}

		// Panel-Free Naval Helm Mode commands (0xBF subcommand 0x34)
		private static void OnNavalHelmCommand( NetState state, PacketReader pvSrc )
		{
			Mobile from = state.Mobile;
			if ( from == null || from.Deleted )
				return;

			// Payload after 0xBF + len + subcmd(0x34): action(1), arg1(1), arg2(1), x(2), y(2), z(1), arg3(1)
			if ( pvSrc.Size < 14 )
				return;

			byte action = pvSrc.ReadByte();
			byte arg1 = pvSrc.ReadByte();
			byte arg2 = pvSrc.ReadByte();
			int tx = pvSrc.ReadUInt16();
			int ty = pvSrc.ReadUInt16();
			int tz = pvSrc.ReadSByte();
			byte arg3 = pvSrc.ReadByte();

			BaseBoat boat = BaseBoat.FindBoatAt( from.Location, from.Map );
			if ( action == 6 && arg1 == 0 )
			{
				ExitHelmMode( from, boat );
				return;
			}

			if ( boat == null || !boat.CanCommand( from ) || !boat.Contains( from ) )
			{
				ExitHelmMode( from, boat );
				return;
			}

			switch ( action )
			{
				case 1: // SteerThrottle: arg1 = heading8 (0..7), arg2 = throttle (0..3)
				{
					boat.ApplyHelmSteerThrottle( from, (Direction)( arg1 & 0x7 ), arg2 );
					PushHelmState( from, boat );
					if ( boat.ShowRangeOverlay )
						SendShipRangeOverlay( from, boat, true, false );
					break;
				}

				case 2: // Attack: arg1 = mode (0=Port, 1=Starboard, 2=Manual, 3=BowChaser, 4=SternMine)
				{
					if ( !from.Alive ) return;
					NavalAmmoType ammo = GetPreferredAmmo( from );
					Point3D aim = new Point3D( tx, ty, tz );
					if ( arg1 == 0 )
						FireBroadside( from, boat, false, ammo );
					else if ( arg1 == 1 )
						FireBroadside( from, boat, true, ammo );
					else if ( arg1 == 2 )
						FireManualAimedFromHelm( from, boat, aim, arg2, arg3 );
					else if ( arg1 == 3 )
						FireBowChaser( from, boat, aim );
					else if ( arg1 == 4 )
						DropSternMine( from, boat );
					break;
				}

				case 3: // ActiveReload: arg1 = side (0=Port, 1=Starboard), arg2 = result (0=Jam, 1=Good, 2=Perfect)
				{
					ApplyActiveReload( from, boat, arg1 != 0, arg2 );
					break;
				}

				case 4: // SetAmmo
				{
					if ( arg1 <= 2 )
					{
						SetPreferredAmmo( from, (NavalAmmoType)arg1 );
						PushHelmState( from, boat );
					}
					break;
				}

				case 5: // SetAutoRange
				{
					boat.AutoFireRange = arg1;
					PushHelmState( from, boat );
					if ( boat.ShowRangeOverlay )
						SendShipRangeOverlay( from, boat, true, false );
					break;
				}

				case 6: // Utility: 1=ToggleAnchor, 2=Repair, 3=LoadAmmo, 4=ToggleRangeOverlay, 5=OpenClassicGump, 6=EnterHelm
				{
					if ( arg1 == 1 )
					{
						if ( boat.Anchored ) boat.RaiseAnchor( true );
						else boat.LowerAnchor( true );
						if ( boat.Anchored ) boat.HelmThrottle = 0;
						PushHelmState( from, boat );
					}
					else if ( arg1 == 2 )
					{
						RepairShip( from, boat );
						PushHelmState( from, boat );
					}
					else if ( arg1 == 3 )
					{
						LoadAmmoFromPlayer( from, boat );
						PushHelmState( from, boat );
					}
					else if ( arg1 == 4 )
					{
						boat.ShowRangeOverlay = !boat.ShowRangeOverlay;
						SendShipRangeOverlay( from, boat, boat.ShowRangeOverlay, false );
						PushHelmState( from, boat );
					}
					else if ( arg1 == 5 )
					{
						EnterFreeDeckMode( from, boat );
					}
					else if ( arg1 == 6 )
					{
						EnterHelmMode( from, boat );
					}
					break;
				}
			}
		}

		private sealed class CannonAimTarget : Target
		{
			private readonly BaseBoat m_SourceBoat;
			private readonly Point3D m_Muzzle;
			private readonly Map m_Map;
			private readonly NavalAmmoType m_Ammo;
			private readonly bool m_ShoreBattery;

			public CannonAimTarget( BaseBoat sourceBoat, Point3D muzzle, Map map, NavalAmmoType ammo, bool shoreBattery )
				: base( shoreBattery ? MaxShoreCannonRange : MaxShipCannonRange, true, TargetFlags.None )
			{
				m_SourceBoat = sourceBoat;
				m_Muzzle = muzzle;
				m_Map = map;
				m_Ammo = ammo;
				m_ShoreBattery = shoreBattery;
			}

			protected override void OnTarget( Mobile from, object targeted )
			{
				if ( from == null || from.Deleted || !from.Alive )
					return;

				IPoint3D p = targeted as IPoint3D;
				if ( p == null )
					return;

				Point3D dst = new Point3D( p.X, p.Y, p.Z );
				Point3D origin = ( m_SourceBoat != null && !m_SourceBoat.Deleted ) ? m_SourceBoat.Location : m_Muzzle;
				int minR = m_ShoreBattery ? MinShoreCannonRange : MinShipCannonRange;
				int maxR = m_ShoreBattery ? MaxShoreCannonRange : MaxShipCannonRange;
				double dist = Distance2D( origin, dst );

				if ( dist < minR )
				{
					from.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.too_close", minR ) );
					return;
				}
				if ( dist > maxR )
				{
					from.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.out_of_range_max", maxR ) );
					return;
				}

				Direction fireDir = Utility.GetDirection( origin, dst );

				if ( m_SourceBoat != null && !m_SourceBoat.Deleted )
				{
					if ( !m_SourceBoat.Contains( from ) )
					{
						from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.must_be_aboard" ) );
						return;
					}

					if ( !m_SourceBoat.IsManagedWarship && m_SourceBoat.GetAmmoCount( m_Ammo ) <= 0 )
					{
						from.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.out_of_ammo", GetAmmoLabel( from, m_Ammo ) ) );
						return;
					}

					// Use starboard cooldown if target is on starboard side, else port.
					Direction sideStar = GetSideDirection( m_SourceBoat.Facing, true );
					int vx = 0, vy = 0;
					Movement.Movement.Offset( sideStar, ref vx, ref vy );
					bool useStarboard = ( ( dst.X - m_SourceBoat.X ) * vx + ( dst.Y - m_SourceBoat.Y ) * vy ) >= 0;

					double rem = GetRemainingCooldownSeconds( m_SourceBoat, useStarboard );
					if ( rem > 0.05 )
					{
						from.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.reloading", rem.ToString( "0.0" ) ) );
						return;
					}

					if ( !m_SourceBoat.IsManagedWarship && !m_SourceBoat.ConsumeAmmo( m_Ammo, 1 ) )
						return;

					Dictionary<Serial, DateTime> cdMap = useStarboard ? m_BoatStarboardCooldown : m_BoatPortCooldown;
					cdMap[m_SourceBoat.Serial] = DateTime.UtcNow + TimeSpan.FromSeconds( GetReloadSeconds( from, m_SourceBoat, false ) * 0.75 );
					double manualScatter = GetCannonDispersion( m_SourceBoat, true );
					Point3D scatteredDst = ApplyBallisticScatter( dst, fireDir, manualScatter, m_Map );
					LaunchCannonShot( from, m_SourceBoat, m_SourceBoat.Location, m_Map, scatteredDst, m_Ammo, false );
				}
				else
				{
					Point3D scatteredDst = ApplyBallisticScatter( dst, fireDir, 0.9, m_Map );
					LaunchCannonShot( from, null, m_Muzzle, m_Map, scatteredDst, m_Ammo, m_ShoreBattery );
				}
			}

			protected override void OnTargetFinish( Mobile from )
			{
				if ( from == null || from.Deleted )
					return;

				if ( m_SourceBoat != null && !m_SourceBoat.Deleted && m_SourceBoat.ShowRangeOverlay && m_SourceBoat.Contains( from ) )
					SendShipRangeOverlay( from, m_SourceBoat, true, false );
				else
					SendShipRangeOverlay( from, null, false, false );
			}
		}
	}

	public class ShipCannon : Item
	{
		private BaseBoat m_Boat;
		private bool m_Starboard;

		[CommandProperty( AccessLevel.GameMaster )]
		public BaseBoat Boat { get { return m_Boat; } set { m_Boat = value; } }

		[CommandProperty( AccessLevel.GameMaster )]
		public bool Starboard { get { return m_Starboard; } set { m_Starboard = value; } }

		public ShipCannon( BaseBoat boat, bool starboard ) : base( 0x4217 )
		{
			m_Boat = boat;
			m_Starboard = starboard;
			Movable = false;
			Name = starboard ? "starboard ship cannon" : "port ship cannon";
			Hue = 0x497;
		}

		public ShipCannon( Serial serial ) : base( serial )
		{
		}

		public void UpdateFacingFromBoat( Direction boatFacing )
		{
			Direction fireDir = NavalCombat.GetSideDirection( boatFacing, m_Starboard );
			switch ( fireDir )
			{
				case Direction.North: ItemID = 0x4216; break;
				case Direction.East:  ItemID = 0x4217; break;
				case Direction.South: ItemID = 0x4218; break;
				default:              ItemID = 0x4219; break;
			}
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( m_Boat == null || m_Boat.Deleted )
				return;

			if ( m_Boat.IsManagedWarship )
			{
				from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "naval.msg.cannot_attack_hull_directly" ) );
				return;
			}

			if ( !m_Boat.Contains( from ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.must_be_aboard" ) );
				return;
			}

			NavalCombat.BeginAimedShot( from, m_Boat, Location, Map, NavalCombat.GetPreferredAmmo( from ), false );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_Boat );
			writer.Write( m_Starboard );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_Boat = reader.ReadItem() as BaseBoat;
			m_Starboard = reader.ReadBool();
			if ( m_Boat != null && !m_Boat.Deleted )
				m_Boat.AttachNavalItem( this );
		}
	}

	public class ShoreBatteryCannon : Item
	{
		private DateTime m_NextFire;

		[Constructable]
		public ShoreBatteryCannon() : this( Direction.East )
		{
		}

		public ShoreBatteryCannon( Direction facing ) : base( 0x4217 )
		{
			Movable = false;
			Name = "Britain Coastal Battery Cannon";
			Hue = 0x973;
			SetFacing( facing );
		}

		public ShoreBatteryCannon( Serial serial ) : base( serial )
		{
		}

		public void SetFacing( Direction dir )
		{
			switch ( dir )
			{
				case Direction.North: ItemID = 0x4216; break;
				case Direction.East:  ItemID = 0x4217; break;
				case Direction.South: ItemID = 0x4218; break;
				default:              ItemID = 0x4219; break;
			}
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !BritainNavalSiege.IsActive || !GameplayFeatures.CanUseBritainSiege( from ) || !from.Alive )
				return;

			if ( !from.InRange( GetWorldLocation(), 3 ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.too_far_cannon" ) );
				return;
			}

			if ( DateTime.UtcNow < m_NextFire )
			{
				double rem = ( m_NextFire - DateTime.UtcNow ).TotalSeconds;
				from.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.reloading", rem.ToString( "0.0" ) ) );
				return;
			}

			NavalCombat.SendShoreRangeOverlay( from, Location, true );
			from.SendMessage( 0x59, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.shore_aim_range", NavalCombat.MinShoreCannonRange, NavalCombat.MaxShoreCannonRange ) );
			from.Target = new ShoreAimTarget( this );
		}

		private sealed class ShoreAimTarget : Target
		{
			private readonly ShoreBatteryCannon m_Cannon;

			public ShoreAimTarget( ShoreBatteryCannon cannon )
				: base( NavalCombat.MaxShoreCannonRange, true, TargetFlags.None )
			{
				m_Cannon = cannon;
			}

			protected override void OnTarget( Mobile from, object targeted )
			{
				if ( !BritainNavalSiege.IsActive || !GameplayFeatures.CanUseBritainSiege( from ) || m_Cannon == null || m_Cannon.Deleted || !from.Alive )
					return;

				if ( !from.InRange( m_Cannon.GetWorldLocation(), 3 ) )
				{
					from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.too_far_cannon" ) );
					return;
				}

				if ( DateTime.UtcNow < m_Cannon.m_NextFire )
					return;

				IPoint3D p = targeted as IPoint3D;
				if ( p == null )
					return;

				Point3D dst = new Point3D( p.X, p.Y, p.Z );
				double dist = NavalCombat.Distance2D( m_Cannon.Location, dst );
				if ( dist < NavalCombat.MinShoreCannonRange )
				{
					from.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.too_close", NavalCombat.MinShoreCannonRange ) );
					return;
				}
				if ( dist > NavalCombat.MaxShoreCannonRange )
				{
					from.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.out_of_range_max", NavalCombat.MaxShoreCannonRange ) );
					return;
				}

				m_Cannon.m_NextFire = DateTime.UtcNow + TimeSpan.FromSeconds( NavalCombat.GetReloadSeconds( from, true ) );
				NavalCombat.LaunchCannonShot( from, null, new Point3D( m_Cannon.X, m_Cannon.Y, m_Cannon.Z + 5 ), m_Cannon.Map, dst, NavalAmmoType.ShoreHeavyShell, true );
			}

			protected override void OnTargetFinish( Mobile from )
			{
				if ( from != null && !from.Deleted )
					NavalCombat.SendShoreRangeOverlay( from, Point3D.Zero, false );
			}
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
		}
	}

	/// <summary>
	/// Transient floating powder-keg sea mine deployed from a ship's stern during Naval Helm Mode.
	/// Detonates automatically on nearby hostile vessels within 3.2 tiles and self-cleans on expiration/load.
	/// </summary>
	public class NavalSeaMine : Item
	{
		private Mobile m_Owner;
		private BaseBoat m_SourceBoat;
		private Timer m_TickTimer;
		private DateTime m_ExpiresAt;

		public NavalSeaMine( Mobile owner, BaseBoat sourceBoat ) : base( 0x0E7F )
		{
			Name = "floating powder keg";
			Hue = 0x0026;
			Movable = false;
			m_Owner = owner;
			m_SourceBoat = sourceBoat;
			m_ExpiresAt = DateTime.UtcNow + TimeSpan.FromSeconds( 10.0 );

			m_TickTimer = Timer.DelayCall( TimeSpan.FromMilliseconds( 350 ), TimeSpan.FromMilliseconds( 350 ), new TimerCallback( OnMineTick ) );
		}

		public NavalSeaMine( Serial serial ) : base( serial )
		{
		}

		private void OnMineTick()
		{
			if ( !GameplayFeatures.NavalCombat || Deleted || Map == null || Map == Map.Internal )
			{
				StopMineTimer();
				return;
			}

			if ( DateTime.UtcNow >= m_ExpiresAt )
			{
				NavalEffectPackets.SendImpactBurst( Map, Location, NavalImpactType.WaterSplash, 65 );
				Delete();
				return;
			}

			BaseBoat victim = NavalCombat.FindBoatNearImpact( Location, Map, m_SourceBoat, 3 );
			if ( victim != null && !victim.Deleted )
			{
				bool sourceIsEnemy = m_SourceBoat != null && m_SourceBoat.IsManagedWarship;
				if ( GameplayFeatures.BritainSiegeGMOnly &&
					( ( sourceIsEnemy && !GameplayFeatures.CanUseBritainSiege( victim.Owner ) ) ||
					  ( victim.IsManagedWarship && ( m_SourceBoat == null || !GameplayFeatures.CanUseBritainSiege( m_SourceBoat.Owner ) ) ) ) )
					return;
				if ( victim.IsManagedWarship != sourceIsEnemy )
				{
					Point3D blastLoc = Location;
					Map blastMap = Map;
					int dmg = Utility.RandomMinMax( 95, 135 );
					NavalEffectPackets.SendImpactBurst( blastMap, blastLoc, NavalImpactType.WoodHullHit, 165 );
					NavalCombat.ApplyHullDamage( victim, dmg, m_Owner, NavalAmmoType.FireChainshot, blastLoc );
					if ( m_Owner != null && !m_Owner.Deleted )
						m_Owner.SendMessage( 0x35, StringCatalog.ResolveByKey( m_Owner.Account, "naval.msg.stern_mine_hit" ) );
					Delete();
				}
			}
		}

		private void StopMineTimer()
		{
			if ( m_TickTimer != null )
			{
				m_TickTimer.Stop();
				m_TickTimer = null;
			}
		}

		public override void OnAfterDelete()
		{
			StopMineTimer();
			base.OnAfterDelete();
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
			// Transient combat mine: always clean up on server reload
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	/// <summary>
	/// Floating salvage crate spawned when an enemy warship sinks. Players can double-click within 6 tiles
	/// (or sail over it in a warship) to claim Royal Naval Medallions, fresh cannon ammo, and emergency hull repair.
	/// </summary>
	public class NavalWreckageFlotsam : Item
	{
		private bool m_FromFlagship;
		private Timer m_DespawnTimer;

		public NavalWreckageFlotsam( bool fromFlagship ) : base( 0x0E7D )
		{
			m_FromFlagship = fromFlagship;
			Name = fromFlagship ? "Black Sovereign Salvage Crate" : "Sunken Warship Salvage Flotsam";
			Hue = fromFlagship ? 0x489 : 0x46E;
			Movable = false;

			m_DespawnTimer = Timer.DelayCall( TimeSpan.FromSeconds( 90.0 ), delegate
			{
				if ( !Deleted )
				{
					if ( Map != null && Map != Map.Internal )
						NavalEffectPackets.SendImpactBurst( Map, Location, NavalImpactType.WaterSplash, 60 );
					Delete();
				}
			} );
		}

		public NavalWreckageFlotsam( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || !from.Alive || Deleted )
				return;

			if ( from.Map != Map || NavalCombat.Distance2D( from.Location, Location ) > 6.5 )
			{
				from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "naval.msg.flotsam_too_far" ) );
				return;
			}

			int medallions = m_FromFlagship ? 65 : 25;
			int heal = 0;

			if ( from.Backpack != null )
			{
				from.AddToBackpack( new RoyalNavalMedallion( medallions ) );
				from.AddToBackpack( new Gold( m_FromFlagship ? 1500 : 500 ) );
			}

			BaseBoat boat = BaseBoat.FindBoatAt( from.Location, from.Map );
			if ( boat != null && !boat.Deleted && !boat.IsManagedWarship && !boat.IsSinking )
			{
				boat.AddAmmo( NavalAmmoType.Cannonball, m_FromFlagship ? 14 : 8 );
				boat.AddAmmo( NavalAmmoType.Grapeshot, m_FromFlagship ? 8 : 4 );
				boat.AddAmmo( NavalAmmoType.FireChainshot, m_FromFlagship ? 6 : 3 );

				int missing = boat.MaxHullHits - boat.HullHits;
				if ( missing > 0 )
				{
					heal = Math.Min( missing, m_FromFlagship ? 140 : 80 );
					boat.HullHits += heal;
					NavalEffectPackets.SendShipDamageState( boat, NavalCombat.ComputeDamageStage( boat.HullHits, boat.MaxHullHits ) );
				}
				NavalCombat.PushHelmState( from, boat );
			}

			from.PlaySound( 0x026 );
			from.PlaySound( 0x2E6 );
			from.SendMessage(
				0x44,
				StringCatalog.ResolveFormatByKey( from.Account, "naval.msg.flotsam_salvaged", medallions, heal )
			);
			Delete();
		}

		public override void OnAfterDelete()
		{
			if ( m_DespawnTimer != null )
			{
				m_DespawnTimer.Stop();
				m_DespawnTimer = null;
			}
			base.OnAfterDelete();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_FromFlagship );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_FromFlagship = reader.ReadBool();
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}
}
