using System;
using Server.Network;

namespace Server.Events
{
	public static partial class BritainNavalSiege
	{
		// Sosaria, including the streets west of the gate and the eastern approach.
		private static readonly Rectangle2D ChartArea = new Rectangle2D( 2900, 860, 260, 190 );
		private static int m_ChartGeneration;
		private static int m_ChartJump;
		private static int m_ChartWave = -1;
		private static DateTime m_ChartSince;
		private static byte[] m_Coast;

		private static void SendSiegeChart()
		{
			if ( m_Active && ( m_ChartWave < 0 || m_ChartJump != DebugGeneration ) )
			{
				m_ChartJump = DebugGeneration;
				++m_ChartGeneration;
				m_ChartWave = -1;
			}

			int phase = m_Active ? m_Wave : -1;
			DateTime now = DateTime.UtcNow;
			if ( phase != m_ChartWave )
			{
				m_ChartWave = phase;
				m_ChartSince = now;
			}

			// Leaving the area is handled immediately from the client's own map and position.
			// Only players present at settlement should get a storm fade-out.
			IPooledEnumerable clients = SiegeMap.GetClientsInBounds( ChartArea );
			Packet packet = null;
			try
			{
				foreach ( NetState state in clients )
				{
					if ( state == null || !state.Running || !GameplayFeatures.CanUseBritainSiege( state.Mobile ) || !state.Mobile.Player )
						continue;
					if ( packet == null )
					{
						packet = new SiegeChartPacket( now );
						packet.Acquire();
					}
					state.Send( packet );
				}
			}
			finally
			{
				clients.Free();
				if ( packet != null )
					packet.Release();
			}
		}

		// Cache a north-up survey of the western bank from the actual Sosaria land tiles.
		// One sample every two tiles, encoded relative to x=2990. Not a navigation mesh.
		private static byte[] SurveyCoast()
		{
			byte[] coast = new byte[54];
			for ( int i = 0; i < coast.Length; ++i )
			{
				int x = 3060;
				while ( x >= 2990 && Server.Misc.Worlds.IsWaterTile( SiegeMap.Tiles.GetLandTile( x, 902 + 2 * i ).ID, 0 ) )
					--x;
				coast[i] = (byte)( x + 1 - 2990 );
			}
			return coast;
		}

		private static bool VisibleOnChart( EnemySiegeVessel vessel )
		{
			return vessel.Boat != null && !vessel.Boat.Deleted && vessel.Boat.Map == SiegeMap && vessel.Boat.HullHits > 0;
		}

		// Enhanced NavalEffect v1, kind 7. Full snapshots, no deltas or client requests.
		// Only hostile ships are disclosed. High bit in the role byte indicates hostility.
		private sealed class SiegeChartPacket : Packet
		{
			public SiegeChartPacket( DateTime now ) : base( 0xCE )
			{
				EnsureCapacity( 76 + m_Vessels.Count * 14 );
				m_Stream.Write( (ushort)8 );
				m_Stream.Write( (ushort)1 );
				m_Stream.Write( (byte)7 );
				m_Stream.Write( m_ChartGeneration );
				m_Stream.Write( m_Active ? (byte)m_Wave : (byte)255 );
				if ( !m_Active )
					return;
				m_Stream.Write( (int)Math.Max( 0, Math.Min( Int32.MaxValue, ( now - m_ChartSince ).TotalMilliseconds ) ) );
				m_Stream.Write( (ushort)Math.Max( 0, m_CastleIntegrity ) );
				m_Stream.Write( (ushort)MaxCastleIntegrity );
				if ( m_Coast == null )
					m_Coast = SurveyCoast();
				foreach ( byte sample in m_Coast )
					m_Stream.Write( sample );

				int count = 0;
				foreach ( EnemySiegeVessel vessel in m_Vessels )
					if ( VisibleOnChart( vessel ) )
						++count;
				m_Stream.Write( (byte)count );
				foreach ( EnemySiegeVessel vessel in m_Vessels )
				{
					if ( !VisibleOnChart( vessel ) )
						continue;
					var boat = vessel.Boat;
					m_Stream.Write( (int)boat.Serial );
					m_Stream.Write( (byte)( 0x80 | (int)vessel.Role ) );
					m_Stream.Write( (ushort)boat.X );
					m_Stream.Write( (ushort)boat.Y );
					m_Stream.Write( (byte)( (int)boat.SailHeading8 & 7 ) );
					m_Stream.Write( (ushort)boat.HullHits );
					m_Stream.Write( (ushort)Math.Max( 1, boat.MaxHullHits ) );
				}
			}
		}
	}
}
