using System;
using System.Collections.Generic;
using Server.Items;
using Server.Mobiles;
using Server.Localization;
using Server.Network;
using Server.Targeting;
using Server.Spells.Third;
using Walk = Server.Movement.Movement;

namespace Server.Events
{
	public static partial class BritainNavalSiege
	{
		private static DateTime m_NextChart;
		private static Timer m_CityTimer;
		private static bool m_GateCall;
		private static readonly List<SiegeVolunteer> m_City = new List<SiegeVolunteer>();

		private static void UpdateChart( DateTime now )
		{
			m_NextChart = now.AddMilliseconds( 600 );
			SendSiegeChart();
			if ( m_Wave != 3 || now <= m_ChartSince )
				m_GateCall = false;
			else if ( !m_GateCall && (now - m_ChartSince).TotalSeconds >= 8 )
			{
				foreach ( SiegeVolunteer soldier in m_City )
				{
					if ( soldier.Deleted || soldier.Slot < 8 || soldier.Map != SiegeMap )
						continue;
					soldier.CallOut( "siege.city.hold" );
					m_GateCall = true;
					break;
				}
			}
		}

		private static void MobilizeCity()
		{
			UpdateChart( DateTime.UtcNow );
			// A jump changes orders in place, even if a previous recall is still underway.
			for ( int i = 0; i < SiegeVolunteer.RosterSize; ++i )
			{
				int slot = i;
				SiegeVolunteer actor = m_City.Find( delegate( SiegeVolunteer v ) { return !v.Deleted && v.Slot == slot; } );
				if ( actor == null )
				{
					actor = new SiegeVolunteer( i );
					m_City.Add( actor );
				}
				actor.Order( false, false );
			}
			if ( m_CityTimer == null )
				m_CityTimer = Timer.DelayCall( TimeSpan.Zero, TimeSpan.FromMilliseconds( 200 ), new TimerCallback( CityTick ) );
		}

		private static void RecallCity( bool defeat )
		{
			SendSiegeChart();
			foreach ( SiegeVolunteer v in m_City )
				if ( !v.Deleted )
					v.Order( true, defeat );
		}

		private static void CityTick()
		{
			DateTime now = DateTime.UtcNow;
			int pathBudget = 2;
			for ( int i = m_City.Count - 1; i >= 0; --i )
			{
				SiegeVolunteer v = m_City[i];
				if ( !v.Deleted )
					v.Step( now, ref pathBudget );
				if ( v.Deleted )
					m_City.RemoveAt( i );
			}
			if ( m_City.Count == 0 && m_CityTimer != null )
			{
				m_CityTimer.Stop();
				m_CityTimer = null;
			}
		}

		internal static Mobile FindInvader( SiegeVolunteer v, int range )
		{
			foreach ( EnemySiegeVessel ship in m_Vessels )
				if ( VisibleOnChart( ship ) && !ship.Boat.IsSinking )
					foreach ( BaseCreature crew in ship.DeckCrew )
						if ( v.CanEngage( crew, range ) )
							return crew;
			foreach ( BaseCreature enemy in m_LandedRaiders )
				if ( v.CanEngage( enemy, range ) )
					return enemy;
			return null;
		}
	}

	// Event actors never take over vendors or pets. All coordinates are Sosaria tiles.
	public sealed class SiegeVolunteer : Mobile
	{
		private static Point3D P( int x, int y, int z = 0 ) { return new Point3D( x, y, z ); }
		private static readonly Point3D[] Homes = {
			P(3032,1003), P(3029,1001), P(3026,1004),
			P(2995,1001), P(2998,1003), P(3000,1002),
			P(2996,1005), P(2999,1004),
			P(3026,954), P(3027,951), P(3029,956), P(3030,949), P(3025,947), P(3028,952)
		};
		private static readonly Point3D[] Posts = {
			P(3025,1010,5), P(3026,1012,5), P(3028,1013,5),
			P(2978,995,5), P(2980,994,5), P(2983,994,5),
			P(2976,1012), P(2980,1011),
			P(3033,933), P(3034,936), P(3035,938), P(3036,940), P(3032,935), P(3033,939)
		};
		private static readonly Point3D[] Doors = { P(3030,1010,5), P(3030,1011,5), P(2982,998,5), P(2985,1013) };
		internal static int RosterSize { get { return Homes.Length; } }
		internal int Slot;
		private bool Civilian { get { return Slot < 8; } }
		private bool Mage { get { return Slot >= 12; } }
		private bool m_Return, m_Started;
		private int m_Stage, m_Stalls, m_Door, m_EntranceFailures;
		private bool m_Alternate;
		// Each alternate seat is distinct from all primary seats and other alternates.
		private static readonly Point3D[] Reserve = {
			P(2981,1012), P(2977,1014), P(2974,1013),
			P(2975,1010), P(2978,1012), P(2979,1011),
			P(2977,994,5), P(2982,995,5)
		};
		private DateTime m_Next, m_End;
		private Stack<Point3D> m_Path;
		private Mobile m_CastingAt;
		private int m_Arrows = 80;

		internal SiegeVolunteer( int slot )
		{
			Slot = slot;
			Female = slot % 2 == 1;
			Body = Female ? 401 : 400;
			Hue = Utility.RandomSkinHue();
			Name = Server.NameList.RandomName( Female ? "female" : "male" );
			HairItemID = Female ? 0x203D : 0x203B;
			HairHue = Utility.RandomHairHue();
			RawStr = 120;
			RawDex = 95;
			RawInt = Mage ? 160 : 50;
			Hits = HitsMax;
			Stam = StamMax;
			Mana = ManaMax;
			Blessed = Civilian;
			NoAutoAttack = true;
			Wear( new Boots() );
			Wear( new LongPants( Utility.RandomNeutralHue() ) );
			Wear( new Shirt( Civilian ? Utility.RandomNeutralHue() : 0x53D ) );
			if ( Mage )
			{
				Wear( new Robe( 0x53D ) );
				Skills[SkillName.Magery].Base = Skills[SkillName.Psychology].Base = 95;
			}
			else if ( !Civilian )
			{
				Wear( new Bow() );
				Wear( new LeatherChest() );
				Skills[SkillName.Marksmanship].Base = Skills[SkillName.Tactics].Base = 95;
			}
		}

		private void Wear( Item item )
		{
			item.Movable = false;
			AddItem( item );
		}

		public SiegeVolunteer( Serial serial ) : base( serial ) { }
		public override void Serialize( GenericWriter w ) { base.Serialize( w ); w.Write( 0 ); }
		public override void Deserialize( GenericReader r )
		{
			base.Deserialize( r );
			r.ReadInt();
			// The event controller does not persist a running siege.
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
		public override bool OnBeforeDeath() { Delete(); return false; }
		public override Mobile Combatant { get { return null; } set { } }

		internal void CallOut( string key )
		{
			IPooledEnumerable audience = Map.GetClientsInRange( Location, 15 );
			try
			{
				foreach ( NetState client in audience )
					if ( GameplayFeatures.CanUseBritainSiege( client.Mobile ) && client.Mobile.CanSee( this ) )
						PrivateOverheadMessage( MessageType.Regular, 0x3B2, false,
							StringCatalog.ResolveByKey( client.Mobile.Account, key ), client );
			}
			finally { audience.Free(); }
		}

		internal void Order( bool recall, bool defeat )
		{
			if ( Spell != null )
				Spell.OnCasterKilled();
			if ( Target != null )
				Target.Cancel( this, TargetCancelType.Canceled );
			m_CastingAt = null;
			Warmode = false;
			m_Return = recall;
			m_EntranceFailures = m_Stalls = 0;
			m_Path = null;
			if ( !m_Started )
				m_Door = Slot < 3 ? Slot % 2 : Slot < 6 ? 2 : 3;
			m_Stage = Civilian ? 0 : 2;
			// Never send an actor already inside back through a door on a debug jump.
			if ( Civilian && m_Started && Inside() == !recall )
				m_Stage = 2;
			m_Next = DateTime.UtcNow.AddSeconds( recall ? Slot * 0.3 + ( defeat && Civilian ? 12 : 0 ) :
				( Civilian ? Slot * 0.95 : 1.5 + (Slot - 8) * 0.6 ) );
			m_End = m_Next.AddMinutes( 2 );
		}

		private bool Inside()
		{
			if ( m_Door < 2 )
				return X < 3030 && X > 3020 && Y > 1006 && Y < 1019 && Z == 5;
			return m_Door == 2 ? Y < 998 && Y > 990 && X > 2970 && X < 2986 && Z == 5 :
				X < 2985 && X > 2970 && Y > 1007 && Y < 1018 && Z == 0;
		}

		private Point3D Goal()
		{
			if ( m_Stage == 2 )
				return m_Return ? Homes[Slot] : m_Alternate ? Reserve[Slot] : Posts[Slot];
			Point3D d = Doors[m_Door];
			if ( m_Stage == 1 )
				return d;
			int step = m_Return ? -1 : 1;
			return P( d.X + (m_Door == 2 ? 0 : step), d.Y + (m_Door == 2 ? step : 0),
				m_Return ? d.Z : m_Door == 3 ? 0 : 2 );
		}

		internal void Step( DateTime now, ref int budget )
		{
			if ( now < m_Next )
				return;
			if ( m_Return && (!m_Started || now >= m_End) )
			{
				Delete();
				return;
			}
			if ( !m_Started )
			{
				if ( !BritainNavalSiege.SiegeMap.CanFit( Homes[Slot], 16 ) )
				{
					m_Next = now.AddSeconds( 1 );
					return;
				}
				MoveToWorld( Homes[Slot], BritainNavalSiege.SiegeMap );
				m_Started = true;
				if ( Slot == 0 || Slot == 3 )
					CallOut( "siege.city.shelter" );
				else if ( Slot == 8 )
					CallOut( "siege.city.muster" );
				return;
			}
			if ( Map != BritainNavalSiege.SiegeMap )
				return;

			Point3D goal = Goal();
			while ( Location == goal && m_Stage < 2 )
			{
				++m_Stage;
				m_Path = null;
				goal = Goal();
			}
			if ( Location == goal )
			{
				if ( m_Return )
					Delete();
				else if ( !Civilian )
					Defend( now );
				return;
			}

			if ( m_Stage == 1 )
				OpenEntrance( goal );
			if ( m_Path == null || m_Path.Count == 0 )
			{
				if ( budget == 0 )
					return;
				--budget;
				m_Path = Route( goal );
			}
			if ( m_Path != null && m_Path.Count > 0 )
			{
				Point3D next = m_Path.Pop();
				Direction d = GetDirectionTo( next );
				int z;
				if ( !Occupied( next ) && CheckMovement( d, out z ) && z == next.Z )
				{
					Direction = d;
					if ( Move( d | Direction.Running ) && Location == next )
					{
						m_Stalls = 0;
						return;
					}
				}
			}
			m_Path = null;
			m_Next = now.AddMilliseconds( 400 + 100 * (Slot % 4) );
			if ( !Civilian || m_Stage >= 2 )
				return;
			// Keep a separate failure count across the walk between adjacent doors.
			if ( ++m_EntranceFailures >= 8 && !m_Return && !m_Alternate && !Inside() )
			{
				m_Alternate = true;
				m_Door = Slot < 6 ? 3 : 2;
				m_Stage = m_Stalls = 0;
			}
			else if ( ++m_Stalls >= 3 && m_Door < 2 )
			{
				m_Door ^= 1;
				m_Stage = m_Stalls = 0;
			}
		}

		private void OpenEntrance( Point3D p )
		{
			if ( !InRange( p, 1 ) )
				return;
			BaseDoor door = null;
			IPooledEnumerable items = Map.GetItemsInRange( p, 0 );
			foreach ( Item item in items )
				if ( item is BaseDoor && item.Location == p )
					door = (BaseDoor)item;
			items.Free();
			if ( door != null && !door.Open && !door.Locked )
				door.OnDoubleClick( this );
		}

		private bool Occupied( Point3D p )
		{
			bool blocked = false;
			IPooledEnumerable list = Map.GetMobilesInRange( p, 0 );
			foreach ( Mobile other in list )
				if ( other != this && other.Alive && Math.Abs( other.Z - p.Z ) < 16 )
					blocked = true;
			list.Free();
			return blocked;
		}

		// Short, bounded best-first search. Never set global ignore-door/ignore-obstacle flags.
		private Stack<Point3D> Route( Point3D goal )
		{
			if ( Occupied( goal ) )
				return null;
			var frontier = new SortedDictionary<int, Stack<Point3D>>();
			var parent = new Dictionary<Point3D, Point3D>();
			Point3D current = Location;
			parent[current] = current;
			for ( int n = 0; n < 128; ++n )
			{
				if ( current == goal )
				{
					var result = new Stack<Point3D>();
					while ( current != Location )
					{
						result.Push( current );
						current = parent[current];
					}
					return result;
				}
				for ( int i = 0; i < 8; i += 2 )
				{
					int x = current.X, y = current.Y, z;
					Walk.Offset( (Direction)i, ref x, ref y );
					if ( !Walk.CheckMovement( this, Map, current, (Direction)i, out z ) )
						continue;
					Point3D next = P( x, y, z );
					if ( parent.ContainsKey( next ) || Occupied( next ) )
						continue;
					parent[next] = current;
					int h = Math.Abs( goal.X - x ) + Math.Abs( goal.Y - y );
					Stack<Point3D> bucket;
					if ( !frontier.TryGetValue( h, out bucket ) )
						frontier[h] = bucket = new Stack<Point3D>();
					bucket.Push( next );
				}
				if ( frontier.Count == 0 )
					break;
				var first = frontier.GetEnumerator();
				first.MoveNext();
				current = first.Current.Value.Pop();
				if ( first.Current.Value.Count == 0 )
					frontier.Remove( first.Current.Key );
			}
			return null;
		}

		internal bool CanEngage( Mobile enemy, int range )
		{
			return enemy != null && !enemy.Deleted && enemy.Alive && enemy.Map == Map && InRange( enemy, range )
				&& CanSee( enemy ) && InLOS( enemy ) && CanBeHarmful( enemy, false );
		}

		private void Defend( DateTime now )
		{
			Warmode = true;
			int range = Mage ? ( Core.ML ? 10 : 12 ) : Weapon.MaxRange;
			Mobile enemy = BritainNavalSiege.FindInvader( this, range );
			if ( Target != null )
			{
				if ( enemy != null && enemy == m_CastingAt )
					Target.Invoke( this, enemy );
				else
					Target.Cancel( this, TargetCancelType.Canceled );
				m_CastingAt = null;
				m_Next = now.AddSeconds( 3 );
				return;
			}
			if ( Spell != null )
				return;
			Direction = enemy == null ? Direction.East : GetDirectionTo( enemy );
			if ( enemy == null )
			{
				m_Next = now.AddMilliseconds( 600 );
				return;
			}
			if ( Mage )
			{
				if ( new FireballSpell( this, null ).Cast() )
					m_CastingAt = enemy;
				else
					m_Next = now.AddSeconds( 2 );
			}
			else if ( Weapon is Bow && m_Arrows > 0 )
			{
				--m_Arrows;
				Weapon.OnBeforeSwing( this, enemy );
				m_Next = now + Weapon.OnSwing( this, enemy );
			}
		}
	}
}
