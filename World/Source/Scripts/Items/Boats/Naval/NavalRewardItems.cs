using System;
using Server;
using Server.Localization;
using Server.Mobiles;
using Server.Multis;
using Server.Network;
using Server.Targeting;

namespace Server.Multis
{
	public class PlayerWarGalleon : BaseBoat
	{
		protected override int DefaultBoatSpeedIncrease { get { return 3; } }

		public override int NorthID { get { return 0x24; } }
		public override int EastID  { get { return 0x25; } }
		public override int SouthID { get { return 0x26; } }
		public override int WestID  { get { return 0x27; } }

		public override int HoldDistance      { get { return 8; } }
		public override int TillerManDistance { get { return -8; } }

		public override Point2D StarboardOffset { get { return new Point2D( 4, -1 ); } }
		public override Point2D PortOffset      { get { return new Point2D( -4, -1 ); } }
		public override Point3D MarkOffset      { get { return new Point3D( 0, 0, 11 ); } }

		public override BaseDockedBoat DockedBoat { get { return new WarGalleonDockedBoat( this ); } }

		public override int ComputeDefaultMaxHull()
		{
			return 1150;
		}

		[Constructable]
		public PlayerWarGalleon()
		{
			Hue = 0x8A5;
			MaxHullHits = 1150;
			HullHits = 1150;
			HasCannonRefit = true;
		}

		public PlayerWarGalleon( Serial serial ) : base( serial )
		{
		}

		public override void OnMapChange()
		{
			base.OnMapChange();

			if ( GameplayFeatures.NavalCombat && Map != null && Map != Map.Internal && !Deleted )
			{
				Timer.DelayCall( TimeSpan.FromMilliseconds( 60 ), delegate
				{
					if ( !Deleted && Map != null && Map != Map.Internal && !Server.Items.NavalCombat.HasNavalCannons( this ) )
					{
						Server.Items.NavalCombat.EquipNavalCannons( this );
					}
				} );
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

	public class WarGalleonDeed : BaseBoatDeed
	{
		public override BaseBoat Boat { get { return new PlayerWarGalleon(); } }

		public override void OnDoubleClick( Mobile from )
		{
			if ( GameplayFeatures.NavalCombat )
				base.OnDoubleClick( from );
		}

		[Constructable]
		public WarGalleonDeed() : base( 0x24, Point3D.Zero )
		{
			Name = "Royal Armed War Galleon Deed";
			Hue = 0x8A5;
		}

		public WarGalleonDeed( Serial serial ) : base( serial )
		{
		}

		public override void GetProperties( ObjectPropertyList list )
		{
			base.GetProperties( list );
			list.Add( 1060658, "Armament\t6 Mounted Naval Cannons" );
			list.Add( 1060659, "Hull Integrity\t1150 HP (Refitted)" );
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

	public class WarGalleonDockedBoat : BaseDockedBoat
	{
		public override BaseBoat Boat { get { return new PlayerWarGalleon(); } }

		public override void OnDoubleClick( Mobile from )
		{
			if ( GameplayFeatures.NavalCombat )
				base.OnDoubleClick( from );
		}

		public WarGalleonDockedBoat( BaseBoat boat ) : base( 0x24, Point3D.Zero, boat )
		{
			Name = "docked royal war galleon";
		}

		public WarGalleonDockedBoat( Serial serial ) : base( serial )
		{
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
}

namespace Server.Items
{
	public class RoyalNavalMedallion : Item
	{
		[Constructable]
		public RoyalNavalMedallion() : this( 1 )
		{
		}

		[Constructable]
		public RoyalNavalMedallion( int amount ) : base( 0x0EF0 )
		{
			Name = "Royal Naval Medallion";
			Hue = 0x8A5;
			Stackable = true;
			Weight = 0.01;
			Amount = Math.Max( 1, amount );
		}

		public RoyalNavalMedallion( Serial serial ) : base( serial )
		{
		}

		public override void GetProperties( ObjectPropertyList list )
		{
			base.GetProperties( list );
			list.Add( 1070722, "Redeemable with Admiral Vance at Britain Docks" );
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
			Stackable = true;
		}
	}

	public class ShipEmergencyRepairKit : Item
	{
		private int m_UsesRemaining;

		[CommandProperty( AccessLevel.GameMaster )]
		public int UsesRemaining
		{
			get { return m_UsesRemaining; }
			set { m_UsesRemaining = value; InvalidateProperties(); }
		}

		[Constructable]
		public ShipEmergencyRepairKit() : this( 5 )
		{
		}

		[Constructable]
		public ShipEmergencyRepairKit( int uses ) : base( 0x1EBA )
		{
			Name = "Ship Emergency Repair Kit";
			Hue = 0x467;
			Weight = 2.0;
			m_UsesRemaining = Math.Max( 1, uses );
		}

		public ShipEmergencyRepairKit( Serial serial ) : base( serial )
		{
		}

		public override void GetProperties( ObjectPropertyList list )
		{
			base.GetProperties( list );
			list.Add( 1060584, m_UsesRemaining.ToString() ); // uses remaining: ~1_val~
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || !from.Alive )
				return;

			if ( !IsChildOf( from.Backpack ) )
			{
				from.SendLocalizedMessage( 1042001 );
				return;
			}

			BaseBoat boat = BaseBoat.FindBoatAt( from.Location, from.Map );
			if ( boat == null || boat.Deleted )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.must_be_aboard" ) );
				return;
			}

			if ( NavalCombat.RepairShipWithKit( from, boat ) )
			{
				m_UsesRemaining--;
				if ( m_UsesRemaining <= 0 )
					Delete();
				else
					InvalidateProperties();
			}
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_UsesRemaining );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_UsesRemaining = reader.ReadInt();
		}
	}

	public class NavalOrdnanceCrate : Item
	{
		private int m_Charges;

		[CommandProperty( AccessLevel.GameMaster )]
		public int Charges
		{
			get { return m_Charges; }
			set { m_Charges = value; InvalidateProperties(); }
		}

		[Constructable]
		public NavalOrdnanceCrate() : this( 3 )
		{
		}

		[Constructable]
		public NavalOrdnanceCrate( int charges ) : base( 0x0E74 )
		{
			Name = "Naval Ordnance Crate (+15% Cannon Damage)";
			Hue = 0x26;
			Weight = 3.0;
			m_Charges = Math.Max( 1, charges );
		}

		public NavalOrdnanceCrate( Serial serial ) : base( serial )
		{
		}

		public override void GetProperties( ObjectPropertyList list )
		{
			base.GetProperties( list );
			list.Add( 1060584, m_Charges.ToString() );
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || !from.Alive )
				return;

			if ( !IsChildOf( from.Backpack ) )
			{
				from.SendLocalizedMessage( 1042001 );
				return;
			}

			NavalCombat.ApplyOrdnanceBuff( from, TimeSpan.FromMinutes( 15.0 ) );
			from.PlaySound( 0x207 );
			from.SendMessage( 0x44, StringCatalog.ResolveByKey( from.Account, "naval.reward.ordnance_active" ) );

			m_Charges--;
			if ( m_Charges <= 0 )
				Delete();
			else
				InvalidateProperties();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_Charges );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_Charges = reader.ReadInt();
		}
	}

	public class MarinersSpeedInsignia : Item
	{
		private int m_Charges;

		[CommandProperty( AccessLevel.GameMaster )]
		public int Charges
		{
			get { return m_Charges; }
			set { m_Charges = value; InvalidateProperties(); }
		}

		[Constructable]
		public MarinersSpeedInsignia() : this( 3 )
		{
		}

		[Constructable]
		public MarinersSpeedInsignia( int charges ) : base( 0x1058 )
		{
			Name = "Mariner's Speed & Reload Insignia";
			Hue = 0x489;
			Weight = 1.0;
			m_Charges = Math.Max( 1, charges );
		}

		public MarinersSpeedInsignia( Serial serial ) : base( serial )
		{
		}

		public override void GetProperties( ObjectPropertyList list )
		{
			base.GetProperties( list );
			list.Add( 1060584, m_Charges.ToString() );
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || !from.Alive )
				return;

			if ( !IsChildOf( from.Backpack ) )
			{
				from.SendLocalizedMessage( 1042001 );
				return;
			}

			NavalCombat.ApplySpeedBuff( from, TimeSpan.FromMinutes( 60.0 ) );
			from.PlaySound( 0x1F7 );
			from.SendMessage( 0x44, StringCatalog.ResolveByKey( from.Account, "naval.reward.speed_active" ) );

			m_Charges--;
			if ( m_Charges <= 0 )
				Delete();
			else
				InvalidateProperties();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_Charges );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_Charges = reader.ReadInt();
		}
	}

	public class RoyalNavalShipDye : Item
	{
		private static readonly int[] FleetHues = new int[] { 0x8A5, 0x455, 0x26, 0x48F };
		private static readonly string[] FleetNames = new string[]
		{
			"Royal Navy Blue-Gold Ship Dye",
			"Obsidian Dreadnought Ship Dye",
			"Crimson Privateer Ship Dye",
			"Phantom Sea-Mist Ship Dye"
		};

		[Constructable]
		public RoyalNavalShipDye() : this( Utility.Random( FleetHues.Length ) )
		{
		}

		[Constructable]
		public RoyalNavalShipDye( int variant ) : base( 0x14E0 )
		{
			int idx = Math.Max( 0, Math.Min( FleetHues.Length - 1, variant ) );
			Hue = FleetHues[idx];
			Name = FleetNames[idx];
			Weight = 2.0;
		}

		public RoyalNavalShipDye( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted )
				return;

			if ( !IsChildOf( from.Backpack ) )
			{
				from.SendLocalizedMessage( 1060640 );
				return;
			}

			from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.reward.dye_target" ) );
			from.Target = new ShipDyeTarget( this );
		}

		private sealed class ShipDyeTarget : Target
		{
			private readonly RoyalNavalShipDye m_Dye;

			public ShipDyeTarget( RoyalNavalShipDye dye ) : base( 1, false, TargetFlags.None )
			{
				m_Dye = dye;
			}

			protected override void OnTarget( Mobile from, object targeted )
			{
				if ( m_Dye == null || m_Dye.Deleted || from == null )
					return;

				Item target = targeted as Item;
				if ( target == null || !target.IsChildOf( from.Backpack ) )
				{
					from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.reward.dye_pack_only" ) );
					return;
				}

				if ( target is BaseBoatDeed || target is BaseDockedBoat )
				{
					target.Hue = m_Dye.Hue;
					from.PlaySound( 0x23E );
					from.SendMessage( 0x44, StringCatalog.ResolveByKey( from.Account, "naval.reward.dye_applied" ) );
					m_Dye.Delete();
				}
				else
				{
					from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.reward.dye_invalid" ) );
				}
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

	public class ShipCannonRefitContract : Item
	{
		[Constructable]
		public ShipCannonRefitContract() : base( 0x14F0 )
		{
			Name = "Ship Cannon Refit Contract";
			Hue = 0x501;
			Weight = 1.0;
		}

		public ShipCannonRefitContract( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || !from.Alive )
				return;

			if ( !IsChildOf( from.Backpack ) )
			{
				from.SendLocalizedMessage( 1042001 );
				return;
			}

			BaseBoat boat = BaseBoat.FindBoatAt( from.Location, from.Map );
			if ( boat == null || boat.Deleted || BaseBoat.isCarpet( boat ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.must_be_aboard" ) );
				return;
			}

			if ( boat.Owner != from && from.AccessLevel < AccessLevel.GameMaster )
			{
				from.SendLocalizedMessage( 501023 );
				return;
			}

			if ( boat.HasCannonRefit )
			{
				from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "naval.reward.already_refit" ) );
				return;
			}

			boat.HasCannonRefit = true;
			boat.MaxHullHits = boat.MaxHullHits + 150;
			boat.HullHits = boat.MaxHullHits;
			NavalCombat.EquipNavalCannons( boat );
			from.PlaySound( 0x23D );
			from.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( from.Account, "naval.reward.refit_done", boat.MaxHullHits ) );
			Delete();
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

	public class SaluteBatteryCannon : Item
	{
		private DateTime m_NextSalute;

		[Constructable]
		public SaluteBatteryCannon() : base( 0x4217 )
		{
			Name = "Britain Ceremonial Salute Cannon";
			Hue = 0x8A5;
			Weight = 15.0;
			Movable = true;
		}

		public SaluteBatteryCannon( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || !from.Alive || Map == null || Map == Map.Internal )
				return;

			if ( Parent != null )
			{
				from.SendMessage( 0x35, StringCatalog.ResolveByKey( from.Account, "naval.reward.place_salute" ) );
				return;
			}

			if ( !from.InRange( GetWorldLocation(), 4 ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.too_far_cannon" ) );
				return;
			}

			if ( DateTime.UtcNow < m_NextSalute )
				return;

			m_NextSalute = DateTime.UtcNow + TimeSpan.FromSeconds( 5.0 );
			Point3D muzzle = new Point3D( X, Y, Z + 5 );
			Point3D skyDst = new Point3D( X + Utility.RandomMinMax( 4, 8 ), Y + Utility.RandomMinMax( -3, 3 ), Z + 18 );
			NavalEffectPackets.SendCannonVolley( Map, muzzle, skyDst, NavalAmmoType.FireChainshot, NavalImpactType.StoneCastleHit, 620, 95 );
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

	public class BlackSovereignBanner : Item
	{
		[Constructable]
		public BlackSovereignBanner() : base( 0x15F6 )
		{
			Name = "War Standard of The Black Sovereign";
			Hue = 0x455;
			Weight = 5.0;
		}

		public BlackSovereignBanner( Serial serial ) : base( serial )
		{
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

	public class NavalAdmiralTitleDeed : Item
	{
		[Constructable]
		public NavalAdmiralTitleDeed() : base( 0x14F0 )
		{
			Name = "Commission of the Admiral of Britain";
			Hue = 0x8A5;
			Weight = 1.0;
		}

		public NavalAdmiralTitleDeed( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted )
				return;

			if ( !IsChildOf( from.Backpack ) )
			{
				from.SendLocalizedMessage( 1042001 );
				return;
			}

			from.Title = "the Admiral of Britain";
			from.PlaySound( 0x5B5 );
			from.SendMessage( 0x44, StringCatalog.ResolveByKey( from.Account, "naval.reward.title_granted" ) );
			Delete();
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

	public class NavalSpoilsChest : Item
	{
		private bool m_IsMvp;

		[Constructable]
		public NavalSpoilsChest() : this( false )
		{
		}

		[Constructable]
		public NavalSpoilsChest( bool isMvp ) : base( 0x0E40 )
		{
			m_IsMvp = isMvp;
			Name = isMvp ? "Admiral's Naval Spoils Chest" : "Royal Naval Spoils Chest";
			Hue = isMvp ? 0x8A5 : 0x501;
			Weight = 4.0;
		}

		public NavalSpoilsChest( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || from.Backpack == null )
				return;

			if ( !IsChildOf( from.Backpack ) )
			{
				from.SendLocalizedMessage( 1042001 );
				return;
			}

			from.PlaySound( 0x04A );
			from.AddToBackpack( new PirateBounty() );
			from.AddToBackpack( new HighSeasRelic() );

			double roll = Utility.RandomDouble();
			if ( m_IsMvp || roll < 0.35 )
				from.AddToBackpack( new RoyalNavalShipDye() );
			else if ( roll < 0.70 )
				from.AddToBackpack( new ShipEmergencyRepairKit( 3 ) );
			else
				from.AddToBackpack( new FabledFishingNet() );

			from.AddToBackpack( new NavalCannonballPack( 20 ) );
			from.AddToBackpack( new NavalFireChainPack( 10 ) );

			from.SendMessage( 0x44, StringCatalog.ResolveByKey( from.Account, "naval.reward.chest_opened" ) );
			Delete();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_IsMvp );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_IsMvp = reader.ReadBool();
		}
	}

	public abstract class NavalAmmoPack : Item
	{
		private int m_Rounds;

		public abstract NavalAmmoType AmmoKind { get; }

		[CommandProperty( AccessLevel.GameMaster )]
		public int Rounds
		{
			get { return m_Rounds; }
			set
			{
				m_Rounds = Math.Max( 0, value );
				if ( m_Rounds <= 0 && !Deleted )
					Delete();
				else
					InvalidateProperties();
			}
		}

		protected NavalAmmoPack( int itemId, int hue, string name, int rounds ) : base( itemId )
		{
			Hue = hue;
			Name = name;
			Weight = 2.0;
			m_Rounds = Math.Max( 1, rounds );
		}

		protected NavalAmmoPack( Serial serial ) : base( serial )
		{
		}

		public override void GetProperties( ObjectPropertyList list )
		{
			base.GetProperties( list );
			list.Add( 1060584, m_Rounds.ToString() );
			list.Add( 1070722, "Double-click aboard a ship to load into its magazine" );
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( !GameplayFeatures.NavalCombat )
				return;

			if ( from == null || from.Deleted || !from.Alive )
				return;

			BaseBoat boat = BaseBoat.FindBoatAt( from.Location, from.Map );
			if ( boat == null || boat.Deleted )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "naval.msg.must_be_aboard" ) );
				return;
			}

			int added = boat.AddAmmo( AmmoKind, m_Rounds );
			if ( added <= 0 )
			{
				from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "naval.msg.magazine_full" ) );
				return;
			}

			from.PlaySound( 0x042 );
			from.SendMessage(
				0x44,
				StringCatalog.ResolveFormatByKey(
					from.Account,
					"naval.msg.ammo_pack_loaded",
					added,
					NavalCombat.GetAmmoLabel( from, AmmoKind ),
					boat.GetAmmoCount( AmmoKind ),
					boat.MaxAmmoCapacityPerType
				)
			);

			Rounds -= added;
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
			writer.Write( m_Rounds );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			m_Rounds = reader.ReadInt();
		}
	}

	public class NavalCannonballPack : NavalAmmoPack
	{
		public override NavalAmmoType AmmoKind { get { return NavalAmmoType.Cannonball; } }

		[Constructable]
		public NavalCannonballPack() : this( 20 )
		{
		}

		[Constructable]
		public NavalCannonballPack( int rounds ) : base( 0x0E73, 0x455, "Iron Cannonball Supply Pack", rounds )
		{
		}

		public NavalCannonballPack( Serial serial ) : base( serial )
		{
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

	public class NavalGrapeshotPack : NavalAmmoPack
	{
		public override NavalAmmoType AmmoKind { get { return NavalAmmoType.Grapeshot; } }

		[Constructable]
		public NavalGrapeshotPack() : this( 15 )
		{
		}

		[Constructable]
		public NavalGrapeshotPack( int rounds ) : base( 0x0E74, 0x489, "Grapeshot Canister Pack", rounds )
		{
		}

		public NavalGrapeshotPack( Serial serial ) : base( serial )
		{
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

	public class NavalFireChainPack : NavalAmmoPack
	{
		public override NavalAmmoType AmmoKind { get { return NavalAmmoType.FireChainshot; } }

		[Constructable]
		public NavalFireChainPack() : this( 10 )
		{
		}

		[Constructable]
		public NavalFireChainPack( int rounds ) : base( 0x0E74, 0x26, "Fire Chainshot Pack", rounds )
		{
		}

		public NavalFireChainPack( Serial serial ) : base( serial )
		{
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
}
