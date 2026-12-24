using System;

namespace Server
{
	// Read once per process, before World.Load. Changing a running event or its
	// serialization policy mid-save is deliberately not supported.
	public static class GameplayFeatures
	{
		private enum Mode { Off, GM, On }

		private static readonly Mode Rift = Read( "UO_RIFT_EXPEDITION", true );
		private static readonly Mode Siege = Read( "UO_BRITAIN_NAVAL_SIEGE", true );
		public static readonly bool NavalCombat = Read( "UO_NAVAL_COMBAT", false ) == Mode.On;

		public static bool RiftExpedition { get { return Rift != Mode.Off; } }
		public static bool BritainNavalSiege { get { return NavalCombat && Siege != Mode.Off; } }
		public static bool BritainSiegeGMOnly { get { return BritainNavalSiege && Siege == Mode.GM; } }
		public static AccessLevel RiftAccess { get { return Rift == Mode.On ? AccessLevel.Player : AccessLevel.GameMaster; } }

		public static bool CanUseRift( Mobile from )
		{
			return RiftExpedition && from != null && !from.Deleted && from.AccessLevel >= RiftAccess;
		}

		public static bool CanUseBritainSiege( Mobile from )
		{
			return BritainNavalSiege && from != null && !from.Deleted
				&& ( Siege == Mode.On || from.AccessLevel >= AccessLevel.GameMaster );
		}

		private static Mode Read( string name, bool allowGM )
		{
			switch ( ( Environment.GetEnvironmentVariable( name ) ?? "" ).Trim().ToLowerInvariant() )
			{
				case "":
				case "off":
				case "false":
				case "0": return Mode.Off;
				case "on":
				case "true":
				case "1": return Mode.On;
				case "gm": if ( allowGM ) return Mode.GM; break;
			}
			Console.WriteLine( "GameplayFeatures: invalid {0}, using Off.", name );
			return Mode.Off;
		}

		public static void Configure()
		{
			if ( Siege != Mode.Off && !NavalCombat )
				Console.WriteLine( "GameplayFeatures: BritainNavalSiege requires NavalCombat, using Off." );
			Console.WriteLine( "GameplayFeatures: RiftExpedition={0} BritainNavalSiege={1} NavalCombat={2}",
				Rift, BritainNavalSiege ? Siege : Mode.Off, NavalCombat ? Mode.On : Mode.Off );
		}
	}
}
