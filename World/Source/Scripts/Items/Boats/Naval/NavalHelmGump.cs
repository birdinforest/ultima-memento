using System;
using Server;
using Server.Items;
using Server.Localization;
using Server.Multis;
using Server.Network;

namespace Server.Gumps
{
	public class NavalHelmGump : Gump
	{
		private readonly Mobile m_From;
		private readonly BaseBoat m_Boat;

		public NavalHelmGump( Mobile from, BaseBoat boat ) : base( 40, 40 )
		{
			m_From = from;
			m_Boat = boat;

			Closable = true;
			Disposable = true;
			Dragable = true;
			Resizable = false;

			boat.EnsureStarterAmmo();
			if ( boat.ShowRangeOverlay )
				NavalCombat.SendShipRangeOverlay( from, boat, true, false );

			AddPage( 0 );
			AddBackground( 0, 0, 420, 446, 9270 );
			AddAlphaRegion( 10, 10, 400, 426 );

			string shipTitle = !string.IsNullOrEmpty( boat.ShipName )
				? boat.ShipName
				: StringCatalog.ResolveByKey( from.Account, "naval.helm.title" );
			AddHtml( 16, 14, 388, 22, "<CENTER><BASEFONT COLOR=#FFD27D><B>" + shipTitle + "</B></BASEFONT></CENTER>", false, false );

			// Free Deck Mode banner + one-click switch back to Sailing Mode
			AddHtml( 16, 36, 388, 18, "<CENTER><BASEFONT COLOR=#B8DCE8>" + StringCatalog.ResolveByKey( from.Account, "naval.helm.free_mode_hint" ) + "</BASEFONT></CENTER>", false, false );
			AddButton( 18, 56, 4005, 4007, 50, GumpButtonType.Reply, 0 );
			AddLabel( 54, 58, 68, StringCatalog.ResolveByKey( from.Account, "naval.helm.switch_sailing" ) );

			// Hull HP bar
			int hull = boat.HullHits;
			int maxHull = boat.MaxHullHits;
			int pct = maxHull > 0 ? (int)( ( hull * 100.0 ) / maxHull ) : 100;
			int barW = Math.Max( 0, Math.Min( 260, (int)( 260 * ( pct / 100.0 ) ) ) );

			AddLabel( 18, 86, 1152, StringCatalog.ResolveByKey( from.Account, "naval.helm.hull" ) );
			AddImageTiled( 95, 88, 260, 14, 2624 );
			if ( barW > 0 )
				AddImageTiled( 95, 88, barW, 14, pct < 35 ? 2054 : ( pct < 65 ? 2056 : 2053 ) );
			AddLabel( 362, 86, pct < 35 ? 38 : 1152, pct + "%" );

			// Ship Quality & Dispersion line
			int tier = NavalCombat.GetShipQualityTier( boat );
			double autoSc = NavalCombat.GetCannonDispersion( boat, false );
			double manSc = NavalCombat.GetCannonDispersion( boat, true );
			AddLabel(
				18,
				108,
				53,
				StringCatalog.ResolveFormatByKey( from.Account, "naval.helm.quality_line", tier, autoSc.ToString( "0.0" ), manSc.ToString( "0.0" ) )
			);

			// Left Column: Smooth 8-Way Helm Rose + Turn + Anchor
			AddLabel( 34, 132, 2213, StringCatalog.ResolveByKey( from.Account, "naval.helm.steering" ) );

			AddButton( 22, 158, 4500, 4500, 8, GumpButtonType.Reply, 0 );   // NW
			AddButton( 68, 158, 4501, 4501, 1, GumpButtonType.Reply, 0 );   // N
			AddButton( 114, 158, 4502, 4502, 2, GumpButtonType.Reply, 0 );  // NE

			AddButton( 22, 202, 4507, 4507, 7, GumpButtonType.Reply, 0 );  // W
			AddButton( 70, 204, 5830, 5830, 100, GumpButtonType.Reply, 0 );// STOP
			AddButton( 114, 202, 4503, 4503, 3, GumpButtonType.Reply, 0 ); // E

			AddButton( 22, 246, 4506, 4506, 6, GumpButtonType.Reply, 0 );  // SW
			AddButton( 68, 246, 4505, 4505, 5, GumpButtonType.Reply, 0 );  // S
			AddButton( 114, 246, 4504, 4504, 4, GumpButtonType.Reply, 0 ); // SE

			// Turn Left / Turn Right / Anchor
			AddButton( 18, 296, 4014, 4016, 11, GumpButtonType.Reply, 0 );
			AddLabel( 52, 298, 1152, StringCatalog.ResolveByKey( from.Account, "naval.helm.turn_l" ) );

			AddButton( 92, 296, 4005, 4007, 12, GumpButtonType.Reply, 0 );
			AddLabel( 126, 298, 1152, StringCatalog.ResolveByKey( from.Account, "naval.helm.turn_r" ) );

			AddButton( 18, 326, 4017, 4019, 10, GumpButtonType.Reply, 0 );
			AddLabel( 52, 328, boat.Anchored ? 38 : 68, StringCatalog.ResolveByKey( from.Account, boat.Anchored ? "naval.helm.raise_anchor" : "naval.helm.drop_anchor" ) );

			// Range Overlay Toggle
			AddButton( 18, 358, boat.ShowRangeOverlay ? 2154 : 2151, 2154, 45, GumpButtonType.Reply, 0 );
			AddLabel( 52, 362, boat.ShowRangeOverlay ? 68 : 1152, StringCatalog.ResolveByKey( from.Account, "naval.helm.show_range" ) );

			// Repair Hull button
			AddButton( 18, 396, 4011, 4013, 24, GumpButtonType.Reply, 0 );
			AddLabel( 54, 398, 68, StringCatalog.ResolveByKey( from.Account, "naval.helm.repair" ) );

			// Right Column: Broadside Gunnery, Auto-Fire Range & Magazine
			AddLabel( 184, 132, 2213, StringCatalog.ResolveByKey( from.Account, "naval.helm.cannons" ) );

			bool hasCannons = NavalCombat.HasNavalCannons( boat );
			if ( !hasCannons )
			{
				AddButton( 180, 158, 4005, 4007, 25, GumpButtonType.Reply, 0 );
				AddLabel( 216, 160, 68, StringCatalog.ResolveByKey( from.Account, "naval.helm.mount_cannons" ) );
			}
			else
			{
				double portCd = NavalCombat.GetRemainingCooldownSeconds( boat, false );
				double starCd = NavalCombat.GetRemainingCooldownSeconds( boat, true );

				AddButton( 180, 156, 4005, 4007, 20, GumpButtonType.Reply, 0 );
				AddLabel( 216, 158, portCd > 0 ? 38 : 68, StringCatalog.ResolveByKey( from.Account, "naval.helm.fire_port" ) );

				AddButton( 180, 184, 4005, 4007, 21, GumpButtonType.Reply, 0 );
				AddLabel( 216, 186, starCd > 0 ? 38 : 68, StringCatalog.ResolveByKey( from.Account, "naval.helm.fire_starboard" ) );

				AddButton( 180, 212, 4023, 4025, 22, GumpButtonType.Reply, 0 );
				AddLabel( 216, 214, 53, StringCatalog.ResolveByKey( from.Account, "naval.helm.aimed_shot" ) );
			}

			// Auto-Fire Range Control (Min..Max)
			AddLabel(
				184,
				242,
				2213,
				StringCatalog.ResolveFormatByKey( from.Account, "naval.helm.auto_range", boat.AutoFireRange, NavalCombat.MinShipCannonRange, NavalCombat.MaxShipCannonRange )
			);
			AddButton( 184, 266, 4014, 4016, 40, GumpButtonType.Reply, 0 ); // -2
			AddLabel( 218, 268, 1152, "-2" );
			AddButton( 242, 266, 4014, 4016, 41, GumpButtonType.Reply, 0 ); // -1
			AddLabel( 276, 268, 1152, "-1" );
			AddButton( 300, 266, 4005, 4007, 42, GumpButtonType.Reply, 0 ); // +1
			AddLabel( 334, 268, 1152, "+1" );
			AddButton( 358, 266, 4005, 4007, 43, GumpButtonType.Reply, 0 ); // +2
			AddLabel( 392, 268, 1152, "+2" );

			// Ammo Magazine & Selector
			NavalAmmoType ammo = NavalCombat.GetPreferredAmmo( from );
			int cap = boat.MaxAmmoCapacityPerType;
			AddLabel( 184, 298, 2213, StringCatalog.ResolveByKey( from.Account, "naval.helm.ammo_magazine" ) );

			AddButton( 180, 320, ammo == NavalAmmoType.Cannonball ? 2154 : 2151, 2154, 30, GumpButtonType.Reply, 0 );
			AddLabel( 214, 324, boat.AmmoIron <= 0 ? 38 : ( ammo == NavalAmmoType.Cannonball ? 53 : 1152 ),
				string.Format( "{0} ({1}/{2})", StringCatalog.ResolveByKey( from.Account, "naval.ammo.cannonball" ), boat.AmmoIron, cap ) );

			AddButton( 180, 346, ammo == NavalAmmoType.Grapeshot ? 2154 : 2151, 2154, 31, GumpButtonType.Reply, 0 );
			AddLabel( 214, 350, boat.AmmoGrape <= 0 ? 38 : ( ammo == NavalAmmoType.Grapeshot ? 53 : 1152 ),
				string.Format( "{0} ({1}/{2})", StringCatalog.ResolveByKey( from.Account, "naval.ammo.grapeshot" ), boat.AmmoGrape, cap ) );

			AddButton( 180, 372, ammo == NavalAmmoType.FireChainshot ? 2154 : 2151, 2154, 32, GumpButtonType.Reply, 0 );
			AddLabel( 214, 376, boat.AmmoFire <= 0 ? 38 : ( ammo == NavalAmmoType.FireChainshot ? 53 : 1152 ),
				string.Format( "{0} ({1}/{2})", StringCatalog.ResolveByKey( from.Account, "naval.ammo.firechain" ), boat.AmmoFire, cap ) );

			// Load Ammo button
			AddButton( 180, 400, 4005, 4007, 46, GumpButtonType.Reply, 0 );
			AddLabel( 216, 402, 68, StringCatalog.ResolveByKey( from.Account, "naval.helm.load_ammo" ) );
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( m_From == null || m_From.Deleted || m_Boat == null || m_Boat.Deleted )
				return;

			if ( info.ButtonID == 0 )
			{
				if ( !m_Boat.ShowRangeOverlay )
					NavalCombat.SendShipRangeOverlay( m_From, null, false, false );
				return;
			}

			if ( !m_Boat.Contains( m_From ) )
			{
				NavalCombat.SendShipRangeOverlay( m_From, null, false, false );
				m_From.SendMessage( 0x22, StringCatalog.ResolveByKey( m_From.Account, "naval.msg.must_be_aboard" ) );
				return;
			}

			int fastMs = m_Boat.GetEffectiveMoveIntervalMs( m_From, true );

			switch ( info.ButtonID )
			{
				case 100: m_Boat.StopMove( true ); break;
				case 10:
					if ( m_Boat.Anchored ) m_Boat.RaiseAnchor( true );
					else m_Boat.LowerAnchor( true );
					break;
				case 11: m_Boat.StartTurn( -2, true ); break;
				case 12: m_Boat.StartTurn( 2, true ); break;

				case 1: m_Boat.StartSmoothWorldMove( Direction.North, fastMs, true ); break;
				case 2: m_Boat.StartSmoothWorldMove( Direction.Right, fastMs, false ); break;
				case 3: m_Boat.StartSmoothWorldMove( Direction.East, fastMs, true ); break;
				case 4: m_Boat.StartSmoothWorldMove( Direction.Down, fastMs, false ); break;
				case 5: m_Boat.StartSmoothWorldMove( Direction.South, fastMs, true ); break;
				case 6: m_Boat.StartSmoothWorldMove( Direction.Left, fastMs, false ); break;
				case 7: m_Boat.StartSmoothWorldMove( Direction.West, fastMs, true ); break;
				case 8: m_Boat.StartSmoothWorldMove( Direction.Up, fastMs, false ); break;

				case 20: NavalCombat.FireBroadside( m_From, m_Boat, false, NavalCombat.GetPreferredAmmo( m_From ) ); break;
				case 21: NavalCombat.FireBroadside( m_From, m_Boat, true, NavalCombat.GetPreferredAmmo( m_From ) ); break;
				case 22:
					NavalCombat.BeginAimedShot( m_From, m_Boat, m_Boat.Location, m_Boat.Map, NavalCombat.GetPreferredAmmo( m_From ), false );
					break;
				case 24: NavalCombat.RepairShip( m_From, m_Boat ); break;
				case 25:
				{
					int placed = NavalCombat.EquipNavalCannons( m_Boat );
					m_From.PlaySound( 0x23D );
					m_From.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( m_From.Account, "naval.msg.mounted_cannons", placed ) );
					break;
				}
				case 30: NavalCombat.SetPreferredAmmo( m_From, NavalAmmoType.Cannonball ); break;
				case 31: NavalCombat.SetPreferredAmmo( m_From, NavalAmmoType.Grapeshot ); break;
				case 32: NavalCombat.SetPreferredAmmo( m_From, NavalAmmoType.FireChainshot ); break;

				case 40: m_Boat.AutoFireRange -= 2; m_Boat.ShowRangeOverlay = true; break;
				case 41: m_Boat.AutoFireRange -= 1; m_Boat.ShowRangeOverlay = true; break;
				case 42: m_Boat.AutoFireRange += 1; m_Boat.ShowRangeOverlay = true; break;
				case 43: m_Boat.AutoFireRange += 2; m_Boat.ShowRangeOverlay = true; break;
				case 45:
					m_Boat.ShowRangeOverlay = !m_Boat.ShowRangeOverlay;
					NavalCombat.SendShipRangeOverlay( m_From, m_Boat, m_Boat.ShowRangeOverlay, false );
					break;
				case 46:
					NavalCombat.LoadAmmoFromPlayer( m_From, m_Boat );
					break;
				case 50:
					NavalCombat.EnterHelmMode( m_From, m_Boat );
					return;
			}

			if ( info.ButtonID != 22 )
			{
				NavalCombat.SendShipRangeOverlay( m_From, m_Boat, m_Boat.ShowRangeOverlay, false );
			}

			m_From.CloseGump( typeof( NavalHelmGump ) );
			m_From.SendGump( new NavalHelmGump( m_From, m_Boat ) );
		}
	}
}
