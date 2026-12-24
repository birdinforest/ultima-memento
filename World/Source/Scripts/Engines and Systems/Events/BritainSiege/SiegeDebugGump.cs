using System;
using Server.Commands;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Network;

namespace Server.Events
{
	public sealed class SiegeDebugGump : Gump
	{
		private const int Grant = 10000;
		private const int Supplies = 1, AddMedals = 2, ClearMedals = 3, AddScore = 4, ClearScore = 5;
		private const int FirstStage = 10, Confirm = 20, Cancel = 21, Refresh = 22;
		private readonly Mobile m_From;
		private readonly int m_Pending;
		private readonly int m_Balance;

		public static void Initialize()
		{
			if ( !GameplayFeatures.BritainNavalSiege )
				return;

			CommandSystem.Register( "SiegeDebug", AccessLevel.GameMaster, delegate( CommandEventArgs e ) { Open( e.Mobile, 0 ); } );
		}

		private static bool Allowed( Mobile from )
		{
			return GameplayFeatures.CanUseBritainSiege( from ) && from.AccessLevel >= AccessLevel.GameMaster;
		}

		private static void Open( Mobile from, int pending )
		{
			if ( !Allowed( from ) )
				return;
			from.CloseGump( typeof( SiegeDebugGump ) );
			from.SendGump( new SiegeDebugGump( from, pending ) );
		}

		private string Text( string key, params object[] values )
		{
			return StringCatalog.ResolveFormatByKey( m_From.Account, "siege.debug." + key, values );
		}

		private void Action( int x, int y, int id, string label )
		{
			AddButton( x, y, 4005, 4007, id, GumpButtonType.Reply, 0 );
			AddLabel( x + 36, y + 1, 1152, label );
		}

		private SiegeDebugGump( Mobile from, int pending ) : base( 55, 50 )
		{
			m_From = from;
			m_Pending = pending;
			int medals = NavalRewardShopGump.CountMedallions( from );
			BritainNavalSiege.PlayerSiegeProgress p = BritainNavalSiege.GetProgress( from );
			m_Balance = pending == ClearMedals ? medals : p.Score;
			int height = pending == 0 ? 350 : 176;
			AddPage( 0 );
			AddBackground( 0, 0, 498, height, 9270 );
			AddAlphaRegion( 12, 12, 474, height - 24 );
			AddLabel( 24, 20, 2213, Text( "title" ) );

			if ( pending != 0 )
			{
				AddLabel( 24, 58, 38, Text( pending == ClearMedals ? "confirm_medals" : "confirm_score", m_Balance ) );
				Action( 24, 114, Confirm, Text( "confirm" ) );
				Action( 266, 114, Cancel, Text( "cancel" ) );
				return;
			}

			Action( 370, 20, Refresh, Text( "refresh" ) );
			Action( 24, 58, Supplies, Text( "kit", NavalRewardShopGump.WarGalleonCost ) );
			AddLabel( 24, 87, 1152, Text( "materials", BritainNavalSiege.RequiredWood * BritainNavalSiege.WoodPerSupply,
				BritainNavalSiege.RequiredIron * BritainNavalSiege.IronPerSupply, BritainNavalSiege.RequiredCloth * BritainNavalSiege.ClothPerSupply ) );
			AddLabel( 24, 128, 53, Text( "medals", medals ) );
			AddLabel( 24, 166, 53, Text( "score", p.Score ) );
			Action( 226, 126, AddMedals, Text( "add" ) );
			Action( 365, 126, ClearMedals, Text( "clear" ) );
			Action( 226, 164, AddScore, Text( "add" ) );
			Action( 365, 164, ClearScore, Text( "clear" ) );
			AddLabel( 24, 211, 2213, BritainNavalSiege.IsActive
				? Text( "wave", BritainNavalSiege.CurrentWave, BritainNavalSiege.ActiveEnemyShips ) : Text( "idle" ) );
			AddLabel( 24, 239, 53, Text( "reset" ) );
			for ( int i = 0; i <= 3; ++i )
				Action( 24 + 115 * i, 286, FirstStage + i, i == 0 ? Text( "prep" ) : Text( "stage", i ) );
		}

		private bool Give( Item item )
		{
			if ( m_From.Backpack != null && m_From.Backpack.TryDropItem( m_From, item, false ) )
				return true;
			item.Delete();
			m_From.SendMessage( 38, Text( "full" ) );
			return false;
		}

		private bool GiveKit()
		{
			// One container so a failed drop cannot deliver only part of the recipe.
			Bag kit = new Bag();
			kit.DropItem( new Board( BritainNavalSiege.RequiredWood * BritainNavalSiege.WoodPerSupply ) );
			kit.DropItem( new IronIngot( BritainNavalSiege.RequiredIron * BritainNavalSiege.IronPerSupply ) );
			kit.DropItem( new Fabric( BritainNavalSiege.RequiredCloth * BritainNavalSiege.ClothPerSupply ) );
			int deficit = NavalRewardShopGump.WarGalleonCost - NavalRewardShopGump.CountMedallions( m_From );
			if ( deficit > 0 )
				kit.DropItem( new RoyalNavalMedallion( deficit ) );
			return Give( kit );
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( !Allowed( m_From ) || sender == null || sender.Mobile != m_From || info == null || info.ButtonID == 0 )
				return;

			int id = info.ButtonID;
			BritainNavalSiege.PlayerSiegeProgress p = BritainNavalSiege.GetProgress( m_From );
			bool changed = false;
			if ( m_Pending != 0 )
			{
				if ( id == Confirm )
				{
					int current = m_Pending == ClearMedals ? NavalRewardShopGump.CountMedallions( m_From ) : p.Score;
					if ( current != m_Balance )
						m_From.SendMessage( 38, Text( "changed" ) );
					else if ( m_Pending == ClearMedals )
					{
						changed = NavalRewardShopGump.ConsumeMedallions( m_From, current );
						if ( !changed )
							m_From.SendMessage( 38, Text( "failed" ) );
					}
					else
					{
						p.Score = 0;
						changed = true;
					}
				}
			}
			else if ( id == ClearMedals || id == ClearScore )
			{
				Open( m_From, id );
				return;
			}
			else if ( id == Supplies )
			{
				changed = GiveKit();
				if ( changed )
					m_From.SendMessage( 68, Text( "delivered" ) );
			}
			else if ( id == AddMedals )
				changed = Give( new RoyalNavalMedallion( Grant ) );
			else if ( id == AddScore )
			{
				if ( !BritainNavalSiege.IsActive )
					m_From.SendMessage( 38, Text( "start_first" ) );
				else if ( p.Score > Int32.MaxValue - Grant )
					m_From.SendMessage( 38, Text( "failed" ) );
				else
				{
					p.Score += Grant;
					changed = true;
				}
			}
			else if ( id >= FirstStage && id <= FirstStage + 3 )
			{
				changed = BritainNavalSiege.DebugJumpToWave( m_From, id - FirstStage );
				if ( !changed )
					m_From.SendMessage( 38, Text( "blocked" ) );
			}

			if ( changed )
				CommandLogging.WriteLine( m_From, "{0} SiegeDebug action={1} medals={2} score={3} wave={4}",
					CommandLogging.Format( m_From ), m_Pending == 0 ? id : m_Pending,
					NavalRewardShopGump.CountMedallions( m_From ), BritainNavalSiege.GetProgress( m_From ).Score, BritainNavalSiege.CurrentWave );
			Open( m_From, 0 );
		}
	}
}
