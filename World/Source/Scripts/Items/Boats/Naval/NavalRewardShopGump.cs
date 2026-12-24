using System;
using Server;
using Server.Items;
using Server.Localization;
using Server.Multis;
using Server.Network;

namespace Server.Gumps
{
	public class NavalRewardShopGump : Gump
	{
		private sealed class ShopEntry
		{
			public readonly int Id;
			public readonly int Cost;
			public readonly int IconId;
			public readonly int IconHue;
			public readonly string NameKey;
			public readonly string DescKey;

			public ShopEntry( int id, int cost, int iconId, int iconHue, string nameKey, string descKey )
			{
				Id = id;
				Cost = cost;
				IconId = iconId;
				IconHue = iconHue;
				NameKey = nameKey;
				DescKey = descKey;
			}
		}

		internal const int WarGalleonCost = 3500;

		private static readonly ShopEntry[] Catalog = new ShopEntry[]
		{
			new ShopEntry( 14, 50,   0x0E73, 0x455, "naval.shop.item.ammo_bundle",   "naval.shop.desc.ammo_bundle" ),
			new ShopEntry( 1,  150,  0x1EBA, 0x467, "naval.shop.item.repair_kit",    "naval.shop.desc.repair_kit" ),
			new ShopEntry( 2,  200,  0x0E74, 0x26,  "naval.shop.item.ordnance",      "naval.shop.desc.ordnance" ),
			new ShopEntry( 3,  300,  0x1058, 0x489, "naval.shop.item.speed",         "naval.shop.desc.speed" ),
			new ShopEntry( 4,  600,  0x14E0, 0x8A5, "naval.shop.item.ship_dye",      "naval.shop.desc.ship_dye" ),
			new ShopEntry( 5,  800,  0x14F0, 0x501, "naval.shop.item.refit",         "naval.shop.desc.refit" ),
			new ShopEntry( 6,  900,  0x0DCA, 0x489, "naval.shop.item.neptune_net",   "naval.shop.desc.neptune_net" ),
			new ShopEntry( 7,  900,  0x40FF, 0,     "naval.shop.item.dock_lantern",  "naval.shop.desc.dock_lantern" ),
			new ShopEntry( 8,  1500, 0x4217, 0x8A5, "naval.shop.item.salute_cannon", "naval.shop.desc.salute_cannon" ),
			new ShopEntry( 9,  1500, 0x1B4A, 0,     "naval.shop.item.boat_model",    "naval.shop.desc.boat_model" ),
			new ShopEntry( 10, 2200, 0x14F0, 0x481, "naval.shop.item.lighthouse",    "naval.shop.desc.lighthouse" ),
			new ShopEntry( 11, 2200, 0x14F0, 0x48F, "naval.shop.item.aquarium",      "naval.shop.desc.aquarium" ),
			new ShopEntry( 12, WarGalleonCost, 0x14F2, 0x8A5, "naval.shop.item.war_galleon",   "naval.shop.desc.war_galleon" ),
			new ShopEntry( 13, 5000, 0x15F6, 0x455, "naval.shop.item.admiral_set",   "naval.shop.desc.admiral_set" )
		};

		private const int ItemsPerPage = 7;
		private readonly Mobile m_From;
		private readonly int m_Page;

		public NavalRewardShopGump( Mobile from, int page ) : base( 60, 45 )
		{
			m_From = from;
			int maxPage = ( Catalog.Length - 1 ) / ItemsPerPage;
			m_Page = Math.Max( 0, Math.Min( maxPage, page ) );

			Closable = true;
			Disposable = true;
			Dragable = true;
			Resizable = false;

			AddPage( 0 );
			AddBackground( 0, 0, 560, 460, 9270 );
			AddAlphaRegion( 12, 12, 536, 436 );

			AddHtml( 20, 16, 520, 24, "<CENTER><BASEFONT COLOR=#FFD27D><B>" + StringCatalog.ResolveByKey( from.Account, "naval.shop.title" ) + "</B></BASEFONT></CENTER>", false, false );

			int balance = CountMedallions( from );
			AddLabel( 24, 44, 53, StringCatalog.ResolveFormatByKey( from.Account, "naval.shop.balance", balance ) );
			AddLabel( 390, 44, 1152, string.Format( "{0} / {1}", m_Page + 1, maxPage + 1 ) );

			int start = m_Page * ItemsPerPage;
			int end = Math.Min( Catalog.Length, start + ItemsPerPage );
			int y = 74;

			for ( int i = start; i < end; i++ )
			{
				ShopEntry e = Catalog[i];
				bool canAfford = balance >= e.Cost;

				AddBackground( 20, y, 520, 48, 3000 );
				AddItem( 26, y + 6, e.IconId, e.IconHue );

				AddLabel( 76, y + 5, 0, StringCatalog.ResolveByKey( from.Account, e.NameKey ) );
				AddLabel( 76, y + 24, 902, StringCatalog.ResolveByKey( from.Account, e.DescKey ) );

				AddLabel( 406, y + 14, canAfford ? 68 : 38, e.Cost + " pts" );
				AddButton( 496, y + 12, 4005, 4007, 100 + e.Id, GumpButtonType.Reply, 0 );

				y += 50;
			}

			if ( m_Page > 0 )
			{
				AddButton( 24, 424, 4014, 4016, 1, GumpButtonType.Reply, 0 );
				AddLabel( 60, 426, 1152, StringCatalog.ResolveByKey( from.Account, "naval.shop.prev" ) );
			}
			if ( m_Page < maxPage )
			{
				AddButton( 426, 424, 4005, 4007, 2, GumpButtonType.Reply, 0 );
				AddLabel( 462, 426, 1152, StringCatalog.ResolveByKey( from.Account, "naval.shop.next" ) );
			}
		}

		public static int CountMedallions( Mobile from )
		{
			if ( from == null )
				return 0;

			int total = 0;
			if ( from.Backpack != null )
				total += from.Backpack.GetAmount( typeof( RoyalNavalMedallion ), true );
			if ( from.BankBox != null )
				total += from.BankBox.GetAmount( typeof( RoyalNavalMedallion ), true );
			return total;
		}

		public static bool ConsumeMedallions( Mobile from, int amount )
		{
			if ( from == null || amount <= 0 )
				return true;

			if ( CountMedallions( from ) < amount )
				return false;

			int remaining = amount;
			if ( from.Backpack != null && remaining > 0 )
			{
				int inPack = from.Backpack.GetAmount( typeof( RoyalNavalMedallion ), true );
				int take = Math.Min( inPack, remaining );
				if ( take > 0 && from.Backpack.ConsumeTotal( typeof( RoyalNavalMedallion ), take ) )
					remaining -= take;
			}

			if ( from.BankBox != null && remaining > 0 )
			{
				if ( from.BankBox.ConsumeTotal( typeof( RoyalNavalMedallion ), remaining ) )
					remaining = 0;
			}

			return remaining <= 0;
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( !GameplayFeatures.CanUseBritainSiege( m_From ) || sender == null || sender.Mobile != m_From || info == null || info.ButtonID == 0 )
				return;

			if ( info.ButtonID == 1 )
			{
				m_From.CloseGump( typeof( NavalRewardShopGump ) );
				m_From.SendGump( new NavalRewardShopGump( m_From, m_Page - 1 ) );
				return;
			}
			if ( info.ButtonID == 2 )
			{
				m_From.CloseGump( typeof( NavalRewardShopGump ) );
				m_From.SendGump( new NavalRewardShopGump( m_From, m_Page + 1 ) );
				return;
			}

			int itemId = info.ButtonID - 100;
			ShopEntry chosen = null;
			for ( int i = 0; i < Catalog.Length; i++ )
			{
				if ( Catalog[i].Id == itemId )
				{
					chosen = Catalog[i];
					break;
				}
			}

			if ( chosen == null )
				return;

			if ( !ConsumeMedallions( m_From, chosen.Cost ) )
			{
				m_From.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( m_From.Account, "naval.shop.insufficient", chosen.Cost ) );
			}
			else
			{
				GrantShopReward( m_From, chosen.Id );
				m_From.PlaySound( 0x2E6 );
				m_From.SendMessage(
					0x44,
					StringCatalog.ResolveFormatByKey(
						m_From.Account,
						"naval.shop.purchased",
						StringCatalog.ResolveByKey( m_From.Account, chosen.NameKey ),
						chosen.Cost
					)
				);
			}

			m_From.CloseGump( typeof( NavalRewardShopGump ) );
			m_From.SendGump( new NavalRewardShopGump( m_From, m_Page ) );
		}

		private static void GrantShopReward( Mobile from, int id )
		{
			switch ( id )
			{
				case 14:
				{
					from.AddToBackpack( new NavalCannonballPack( 40 ) );
					from.AddToBackpack( new NavalGrapeshotPack( 15 ) );
					from.AddToBackpack( new NavalFireChainPack( 10 ) );
					break;
				}
				case 1:  from.AddToBackpack( new ShipEmergencyRepairKit( 5 ) ); break;
				case 2:  from.AddToBackpack( new NavalOrdnanceCrate( 3 ) ); break;
				case 3:  from.AddToBackpack( new MarinersSpeedInsignia( 3 ) ); break;
				case 4:  from.AddToBackpack( new RoyalNavalShipDye() ); break;
				case 5:  from.AddToBackpack( new ShipCannonRefitContract() ); break;
				case 6:  from.AddToBackpack( new NeptunesFishingNet() ); break;
				case 7:  from.AddToBackpack( new DockingLantern() ); break;
				case 8:  from.AddToBackpack( new SaluteBatteryCannon() ); break;
				case 9:  from.AddToBackpack( new BoatModelDeed() ); break;
				case 10: from.AddToBackpack( new LightHouseAddonDeed() ); break;
				case 11: from.AddToBackpack( new AquariumEastAddonDeed() ); break;
				case 12: from.AddToBackpack( new WarGalleonDeed() ); break;
				case 13:
				{
					from.AddToBackpack( new BlackSovereignBanner() );
					from.AddToBackpack( new NavalAdmiralTitleDeed() );
					break;
				}
			}
		}
	}
}
