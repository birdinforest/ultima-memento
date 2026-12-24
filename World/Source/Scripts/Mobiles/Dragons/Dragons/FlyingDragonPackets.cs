using System;
using System.Collections.Generic;
using Server.Network;

namespace Server.Mobiles
{
	internal static class FlyingDragonPackets
	{
		private const byte PacketId = 0xCE;
		private const ushort Subcommand = 4;
		private const ushort LegacyVersion = 1;
		private const ushort ActionVersion = 2;
		private const int MaxVisibleDragons = 64;
		private static readonly HashSet<FlyingDragon> Dragons = new HashSet<FlyingDragon>();
		private static readonly Dictionary<NetState, Subscriber> Subscribers = new Dictionary<NetState, Subscriber>();
		private static readonly List<NetState> Expired = new List<NetState>();
		private static readonly List<FlyingDragon> TickDragons = new List<FlyingDragon>();
		private static readonly List<FlyingDragon> Visible = new List<FlyingDragon>();
		private static uint m_SnapshotSequence;

		private sealed class Subscriber
		{
			internal ushort Version;
			internal DateTime LastAction;
			internal DateTime LastSteering;
		}

		public static void Initialize()
		{
			PacketHandlers.Register( PacketId, 0, true, Receive );
			EventSink.Disconnected += OnDisconnected;
			if ( Dragons.Count > 0 )
			{
				foreach ( FlyingDragon dragon in new List<FlyingDragon>( Dragons ) )
					dragon.EndFlight( true );
			}
			TimeSpan interval = TimeSpan.FromMilliseconds( FlyingDragon.TickMilliseconds );
			Timer.DelayCall( interval, interval, Tick );
		}

		internal static void Track( FlyingDragon dragon ) { Dragons.Add( dragon ); }
		internal static void Untrack( FlyingDragon dragon ) { Dragons.Remove( dragon ); }

		private static void OnDisconnected( DisconnectedEventArgs args )
		{
			FlyingDragon dragon = args.Mobile.Mount as FlyingDragon;
			if ( dragon != null )
				dragon.EndFlight( true );
		}

		private static void Receive( NetState state, PacketReader reader )
		{
			if ( reader.Size < 5 )
				return;

			ushort subcommand = reader.ReadUInt16();
			if ( subcommand == Server.Misc.FrostAndEmberLegacyAccess.ClientSubcommand )
			{
				Server.Misc.FrostAndEmberLegacyAccess.ReceiveCapability( state, reader );
				return;
			}
			if ( subcommand == Server.Engines.RiftExpedition.RiftExpeditionPackets.SubcommandRiftExpedition )
			{
				Server.Engines.RiftExpedition.RiftExpeditionPackets.ReceiveClientAction( state, reader );
				return;
			}

			if ( reader.Size < 8 || subcommand != Subcommand )
				return;

			ushort version = reader.ReadUInt16();
			if ( version != LegacyVersion && version != ActionVersion )
				return;

			FlyingDragon.Command command = (FlyingDragon.Command)reader.ReadByte();
			if ( command == FlyingDragon.Command.Subscribe && reader.Size == 8 )
			{
				Subscriber existing;
				if ( Subscribers.TryGetValue( state, out existing ) )
					existing.Version = Math.Max( existing.Version, version );
				else
					Subscribers.Add( state, new Subscriber { Version = version } );
				return;
			}

			bool destination = command == FlyingDragon.Command.FlyTo;
			bool steering = command == FlyingDragon.Command.Steer;
			bool perform = command == FlyingDragon.Command.Perform;
			if ( reader.Size != (destination ? 16 : (steering || perform) ? 13 : 12) || command < FlyingDragon.Command.Takeoff ||
				command > FlyingDragon.Command.Perform )
				return;

			Subscriber subscriber;
			PlayerMobile rider = state.Mobile as PlayerMobile;
			FlyingDragon dragon = rider == null ? null : rider.Mount as FlyingDragon;
			if ( dragon == null || (uint)(int)dragon.Serial != reader.ReadUInt32() ||
				!Subscribers.TryGetValue( state, out subscriber ) || (perform && subscriber.Version < ActionVersion) )
				return;

			int x = destination ? reader.ReadUInt16() : (steering || perform) ? reader.ReadByte() : 0;
			int y = destination ? reader.ReadUInt16() : 0;
			bool stopSteering = steering && x == byte.MaxValue;
			if ( !stopSteering )
			{
				DateTime now = DateTime.UtcNow;
				DateTime last = steering ? subscriber.LastSteering : subscriber.LastAction;
				if ( (now - last).TotalMilliseconds < 100 )
					return;
				if ( steering ) subscriber.LastSteering = now;
				else subscriber.LastAction = now;
			}
			dragon.Handle( rider, command, x, y );
		}

		private static void Tick()
		{
			TickDragons.Clear();
			TickDragons.AddRange( Dragons );
			foreach ( FlyingDragon dragon in TickDragons )
				if ( !dragon.Deleted )
					dragon.Tick();

			m_SnapshotSequence++;
			foreach ( KeyValuePair<NetState, Subscriber> entry in Subscribers )
			{
				NetState state = entry.Key;
				Mobile observer = state.Mobile;
				if ( !state.Running || observer == null || observer.NetState != state )
				{
					Expired.Add( state );
					continue;
				}
				if ( observer.Map == null || observer.Map == Map.Internal )
					continue;

				Visible.Clear();
				foreach ( FlyingDragon dragon in Dragons )
				{
					Mobile subject = dragon.Rider ?? dragon;
					if ( subject.Map == observer.Map && Utility.InUpdateRange( observer, subject ) && observer.CanSee( subject ) )
					{
						Visible.Add( dragon );
						if ( Visible.Count == MaxVisibleDragons )
							break;
					}
				}
				state.Send( new Snapshot( observer.Map, Visible, m_SnapshotSequence, entry.Value.Version ) );
			}

			foreach ( NetState state in Expired )
				Subscribers.Remove( state );
			Expired.Clear();
		}

		private sealed class Snapshot : Packet
		{
			internal Snapshot( Map map, List<FlyingDragon> dragons, uint sequence, ushort version ) : base( PacketId )
			{
				bool hasGestures = version >= ActionVersion;
				EnsureCapacity( 13 + dragons.Count * (hasGestures ? 24 : 21) );
				m_Stream.Write( Subcommand );
				m_Stream.Write( version );
				m_Stream.Write( (byte)map.MapID );
				m_Stream.Write( sequence );
				m_Stream.Write( (byte)dragons.Count );

				foreach ( FlyingDragon dragon in dragons )
				{
					Mobile rider = dragon.Rider;
					Mobile subject = rider ?? dragon;
					m_Stream.Write( (uint)(int)dragon.Serial );
					m_Stream.Write( rider == null ? 0u : (uint)(int)rider.Serial );
					m_Stream.Write( dragon.MountSerial );
					m_Stream.Write( (ushort)subject.X );
					m_Stream.Write( (ushort)subject.Y );
					m_Stream.Write( (sbyte)subject.Z );
					m_Stream.Write( (byte)(subject.Direction & Direction.Mask) );
					m_Stream.Write( (byte)dragon.FlightPhase );
					m_Stream.Write( dragon.PhaseAge );
					if ( hasGestures )
					{
						var gesture = dragon.CurrentGesture;
						m_Stream.Write( (byte)gesture );
						m_Stream.Write( gesture == FlyingDragon.Gesture.None ? (ushort)0 : dragon.GestureAge );
					}
				}
			}
		}
	}
}
