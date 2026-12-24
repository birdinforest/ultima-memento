using System;
using System.Collections.Generic;
using Server;
using Server.Accounting;
using Server.Localization;
using Server.RateConfig;

namespace Server.Engines.RiftExpedition
{
	public enum RiftTheme : byte
	{
		Crypt = 1,
		Shrine = 2,
		LavaHoard = 3,
		BrassCitadel = 4,
		FrozenDepths = 5,
		Pyramid = 6,
		SeaCavern = 7,
		ClassicPrison = 8
	}

	public enum RiftRank : byte
	{
		Normal = 0,
		Champion = 1,
		Rare = 2,
		Boss = 3
	}

	[Flags]
	public enum RiftTraitFlags : ushort
	{
		None = 0,
		SpellEater = 1 << 0,
		SoulLinked = 1 << 1,
		TerrainBound = 1 << 2,
		Banishing = 1 << 3,
		IronWilled = 1 << 4,
		ShadowVeiled = 1 << 5
	}

	[Flags]
	public enum RiftMutationFlags : ushort
	{
		None = 0,
		RestlessDead = 1 << 0,
		SilverResonance = 1 << 1,
		DeepDark = 1 << 2,
		ArcaneSurge = 1 << 3
	}

	[Flags]
	public enum RiftBossWeakness : ushort
	{
		None = 0,
		PullFromAnchor = 1 << 0,
		SilverBane = 1 << 1,
		InterruptibleCast = 1 << 2,
		DiscordVulnerable = 1 << 3
	}

	public enum RiftObjectiveKind : byte
	{
		UnsealRunes = 1,
		SlayElites = 2,
		FindSecretClue = 3
	}

	public enum RiftLootRarity : byte
	{
		Rune = 1,
		Epic = 2,
		Relic = 3
	}

	public enum RiftTelegraphKind : byte
	{
		FireRing = 1,
		FrostNova = 2,
		CorpseRise = 3,
		BrazierZone = 4,
		BossShockwave = 5,
		BreathFan = 6,
		BloodPool = 7,
		RuneFissure = 8,
		SoulFissure = 9
	}

	public enum RiftTetherKind : byte
	{
		SoulLink = 1,
		LavaSiphon = 2,
		DispelBeam = 3,
		BloodVein = 4,
		ArcaneBeam = 5,
		SoulSiphon = 6,
		BreathAim = 7
	}

	public enum RiftAutomapPoiKind : byte
	{
		Elite = 1,
		Boss = 2,
		SecretDoor = 3,
		SafeRift = 4,
		WagerRift = 5,
		Shrine = 6,
		FogGate = 7
	}

	public sealed class RiftSliceDefinition
	{
		public readonly string Id;
		public readonly string DisplayName;
		public readonly RiftTheme Theme;
		public readonly Map Map;
		public readonly Point3D EntryPoint;
		public readonly Rectangle2D Bounds;
		public readonly Point3D BossAnchor;
		public readonly Point3D TerrainAnchor;
		public readonly Point3D FogGateA;
		public readonly Point3D FogGateB;
		public readonly Rectangle2D BossArena;
		public readonly Point3D[] ElitePoints;
		public readonly Point3D[] RunePoints;
		public readonly Point3D SecretCluePoint;
		public readonly Point3D ShrinePoint;

		public RiftSliceDefinition(
			string id,
			string displayName,
			RiftTheme theme,
			Map map,
			Point3D entryPoint,
			Rectangle2D bounds,
			Point3D bossAnchor,
			Point3D terrainAnchor,
			Point3D fogGateA,
			Point3D fogGateB,
			Rectangle2D bossArena,
			Point3D[] elitePoints,
			Point3D[] runePoints,
			Point3D secretCluePoint,
			Point3D shrinePoint )
		{
			Id = id;
			DisplayName = displayName;
			Theme = theme;
			Map = map;
			EntryPoint = entryPoint;
			Bounds = bounds;
			BossAnchor = bossAnchor;
			TerrainAnchor = terrainAnchor;
			FogGateA = fogGateA;
			FogGateB = fogGateB;
			BossArena = bossArena;
			ElitePoints = elitePoints;
			RunePoints = runePoints;
			SecretCluePoint = secretCluePoint;
			ShrinePoint = shrinePoint;
		}
	}

	public static class RiftSliceCatalog
	{
		private static List<RiftSliceDefinition> m_Slices;

		public static List<RiftSliceDefinition> Slices
		{
			get
			{
				if ( m_Slices == null )
					Build();
				return m_Slices;
			}
		}

		public static RiftSliceDefinition Find( string id )
		{
			if ( String.IsNullOrWhiteSpace( id ) )
				return null;

			string needle = id.Trim();
			List<RiftSliceDefinition> list = Slices;
			for ( int i = 0; i < list.Count; ++i )
			{
				if ( String.Equals( list[i].Id, needle, StringComparison.OrdinalIgnoreCase ) )
					return list[i];
			}
			return null;
		}

		private static void Build()
		{
			m_Slices = new List<RiftSliceDefinition>
			{
				// 1. Vordo's Dungeon (Sosaria Map 1) — verified 4x HD dark stone crypt
				new RiftSliceDefinition(
					"vordo_crypt",
					"Vordo's Crypt",
					RiftTheme.Crypt,
					Map.Sosaria,
					new Point3D( 6388, 294, 0 ),
					new Rectangle2D( 6368, 272, 48, 48 ),
					new Point3D( 6396, 298, 0 ),
					new Point3D( 6394, 296, 0 ),
					new Point3D( 6390, 294, 0 ),
					new Point3D( 6390, 298, 0 ),
					new Rectangle2D( 6391, 286, 16, 24 ),
					new Point3D[] { new Point3D( 6392, 296, 0 ), new Point3D( 6386, 298, 0 ) },
					new Point3D[] { new Point3D( 6389, 290, 0 ), new Point3D( 6395, 294, 0 ), new Point3D( 6393, 300, 0 ) },
					new Point3D( 6385, 292, 0 ),
					new Point3D( 6387, 300, 0 )
				),

				// 2. Dungeon Clues West (Sosaria Map 1) — verified 4x HD blood-ankh sanctum & cavern
				new RiftSliceDefinition(
					"clues_shrine",
					"Clues Blood Sanctum",
					RiftTheme.Shrine,
					Map.Sosaria,
					new Point3D( 5395, 2272, 0 ),
					new Rectangle2D( 5370, 2254, 48, 44 ),
					new Point3D( 5390, 2278, 0 ),
					new Point3D( 5391, 2279, 0 ),
					new Point3D( 5393, 2275, 0 ),
					new Point3D( 5393, 2277, 0 ),
					new Rectangle2D( 5382, 2271, 12, 16 ),
					new Point3D[] { new Point3D( 5396, 2276, 0 ), new Point3D( 5389, 2277, 0 ) },
					new Point3D[] { new Point3D( 5398, 2271, 0 ), new Point3D( 5395, 2280, 0 ), new Point3D( 5388, 2276, 0 ) },
					new Point3D( 5400, 2275, 0 ),
					new Point3D( 5392, 2270, 0 )
				),

				// 3. the Tower of Brass (Sosaria Map 1) — verified 4x HD sandstone/brass lava hall
				new RiftSliceDefinition(
					"tower_brass",
					"Tower of Brass",
					RiftTheme.BrassCitadel,
					Map.Sosaria,
					new Point3D( 6596, 3364, 0 ),
					new Rectangle2D( 6578, 3346, 46, 46 ),
					new Point3D( 6602, 3370, 0 ),
					new Point3D( 6600, 3372, 0 ),
					new Point3D( 6598, 3366, 0 ),
					new Point3D( 6598, 3370, 0 ),
					new Rectangle2D( 6599, 3362, 14, 18 ),
					new Point3D[] { new Point3D( 6600, 3368, 0 ), new Point3D( 6594, 3370, 0 ) },
					new Point3D[] { new Point3D( 6595, 3362, 0 ), new Point3D( 6603, 3366, 0 ), new Point3D( 6599, 3374, 0 ) },
					new Point3D( 6592, 3366, 0 ),
					new Point3D( 6597, 3361, 0 )
				),

				// 4. Dungeon Clues East (Sosaria Map 1) — verified 4x HD lava hoard cavern
				new RiftSliceDefinition(
					"clues_lava",
					"Clues Lava Hoard",
					RiftTheme.LavaHoard,
					Map.Sosaria,
					new Point3D( 5872, 2172, 0 ),
					new Rectangle2D( 5852, 2152, 48, 44 ),
					new Point3D( 5880, 2174, 0 ),
					new Point3D( 5876, 2173, 0 ),
					new Point3D( 5875, 2170, 0 ),
					new Point3D( 5875, 2175, 0 ),
					new Rectangle2D( 5876, 2164, 18, 22 ),
					new Point3D[] { new Point3D( 5870, 2169, 0 ), new Point3D( 5873, 2176, 0 ) },
					new Point3D[] { new Point3D( 5868, 2172, 0 ), new Point3D( 5871, 2177, 0 ), new Point3D( 5874, 2167, 0 ) },
					new Point3D( 5869, 2166, 0 ),
					new Point3D( 5872, 2168, 0 )
				),

				// 5. the Frozen Dungeon (Sosaria Map 1) — verified 4x HD ice cavern
				new RiftSliceDefinition(
					"frozen_depths",
					"Frozen Depths",
					RiftTheme.FrozenDepths,
					Map.Sosaria,
					new Point3D( 4374, 3446, 0 ),
					new Rectangle2D( 4356, 3428, 44, 44 ),
					new Point3D( 4380, 3450, 0 ),
					new Point3D( 4379, 3451, 0 ),
					new Point3D( 4376, 3447, 0 ),
					new Point3D( 4376, 3451, 0 ),
					new Rectangle2D( 4377, 3440, 16, 20 ),
					new Point3D[] { new Point3D( 4376, 3448, 0 ), new Point3D( 4372, 3451, 0 ) },
					new Point3D[] { new Point3D( 4371, 3445, 0 ), new Point3D( 4378, 3444, 0 ), new Point3D( 4375, 3453, 0 ) },
					new Point3D( 4370, 3449, 0 ),
					new Point3D( 4375, 3443, 0 )
				),

				// 6. the Ancient Pyramid (Sosaria Map 1) — verified 4x HD sandstone pyramid
				new RiftSliceDefinition(
					"ancient_pyramid",
					"Ancient Pyramid",
					RiftTheme.Pyramid,
					Map.Sosaria,
					new Point3D( 5334, 486, 0 ),
					new Rectangle2D( 5316, 468, 44, 44 ),
					new Point3D( 5340, 490, 0 ),
					new Point3D( 5339, 490, 0 ),
					new Point3D( 5337, 487, 0 ),
					new Point3D( 5337, 491, 0 ),
					new Rectangle2D( 5338, 480, 14, 20 ),
					new Point3D[] { new Point3D( 5336, 488, 0 ), new Point3D( 5332, 490, 0 ) },
					new Point3D[] { new Point3D( 5332, 484, 0 ), new Point3D( 5338, 485, 0 ), new Point3D( 5335, 492, 0 ) },
					new Point3D( 5331, 488, 0 ),
					new Point3D( 5335, 483, 0 )
				),

				// 7. the Caverns of Poseidon (Sosaria Map 1) — verified 4x HD sea cavern
				new RiftSliceDefinition(
					"poseidon_cavern",
					"Caverns of Poseidon",
					RiftTheme.SeaCavern,
					Map.Sosaria,
					new Point3D( 5854, 1756, 0 ),
					new Rectangle2D( 5834, 1736, 44, 44 ),
					new Point3D( 5860, 1760, 0 ),
					new Point3D( 5859, 1761, 0 ),
					new Point3D( 5857, 1757, 0 ),
					new Point3D( 5857, 1761, 0 ),
					new Rectangle2D( 5858, 1750, 14, 20 ),
					new Point3D[] { new Point3D( 5856, 1758, 0 ), new Point3D( 5852, 1760, 0 ) },
					new Point3D[] { new Point3D( 5851, 1754, 0 ), new Point3D( 5858, 1754, 0 ), new Point3D( 5855, 1762, 0 ) },
					new Point3D( 5850, 1758, 0 ),
					new Point3D( 5855, 1753, 0 )
				),

				// 8. Dungeon Wrong (Lodor Map 0) — verified 4x HD classic stone dungeon
				new RiftSliceDefinition(
					"dungeon_wrong",
					"Dungeon Wrong",
					RiftTheme.ClassicPrison,
					Map.Lodor,
					new Point3D( 5443, 1398, 0 ),
					new Rectangle2D( 5422, 1378, 44, 44 ),
					new Point3D( 5449, 1402, 0 ),
					new Point3D( 5448, 1402, 0 ),
					new Point3D( 5446, 1399, 0 ),
					new Point3D( 5446, 1403, 0 ),
					new Rectangle2D( 5447, 1392, 14, 20 ),
					new Point3D[] { new Point3D( 5445, 1400, 0 ), new Point3D( 5441, 1401, 0 ) },
					new Point3D[] { new Point3D( 5440, 1396, 0 ), new Point3D( 5446, 1396, 0 ), new Point3D( 5444, 1404, 0 ) },
					new Point3D( 5440, 1401, 0 ),
					new Point3D( 5444, 1395, 0 )
				)
			};
		}

		public static string FormatMutations( RiftMutationFlags flags )
		{
			return FormatMutations( null, flags );
		}

		public static string FormatMutations( IAccount acct, RiftMutationFlags flags )
		{
			if ( flags == RiftMutationFlags.None )
				return Text( acct, "rift.mut.none", "None" );
			List<string> parts = new List<string>();
			if ( ( flags & RiftMutationFlags.RestlessDead ) != 0 ) parts.Add( Text( acct, "rift.mut.restless", "Restless Dead" ) );
			if ( ( flags & RiftMutationFlags.SilverResonance ) != 0 ) parts.Add( Text( acct, "rift.mut.silver", "Silver Resonance" ) );
			if ( ( flags & RiftMutationFlags.DeepDark ) != 0 ) parts.Add( Text( acct, "rift.mut.deep", "Deep Dark" ) );
			if ( ( flags & RiftMutationFlags.ArcaneSurge ) != 0 ) parts.Add( Text( acct, "rift.mut.arcane", "Arcane Surge" ) );
			return String.Join( " · ", parts.ToArray() );
		}

		public static string FormatWeakness( RiftBossWeakness w )
		{
			return FormatWeakness( null, w );
		}

		public static string FormatWeakness( IAccount acct, RiftBossWeakness w )
		{
			if ( w == RiftBossWeakness.None )
				return Text( acct, "rift.weak.unknown", "Unknown" );
			List<string> parts = new List<string>();
			if ( ( w & RiftBossWeakness.PullFromAnchor ) != 0 ) parts.Add( Text( acct, "rift.weak.pull", "Pull from anchor" ) );
			if ( ( w & RiftBossWeakness.SilverBane ) != 0 ) parts.Add( Text( acct, "rift.weak.silver", "Silver weapons" ) );
			if ( ( w & RiftBossWeakness.InterruptibleCast ) != 0 ) parts.Add( Text( acct, "rift.weak.interrupt", "Interrupt the cast" ) );
			if ( ( w & RiftBossWeakness.DiscordVulnerable ) != 0 ) parts.Add( Text( acct, "rift.weak.discord", "Discordance" ) );
			return String.Join( " · ", parts.ToArray() );
		}

		public static string LocalizeName( IAccount acct, RiftSliceDefinition slice )
		{
			if ( slice == null )
				return String.Empty;
			return Text( acct, "rift.slice." + slice.Id, slice.DisplayName );
		}

		public static string LocalizeBossName( IAccount acct, string name )
		{
			if ( String.IsNullOrEmpty( name ) )
				return Text( acct, "rift.boss.unknown", "Trial lord" );
			string key = name.ToUpperInvariant();
			if ( key.IndexOf( "BALGRATH" ) >= 0 || name.IndexOf( "巴尔格拉斯" ) >= 0 )
				return Text( acct, "rift.boss.balgrath", name );
			if ( key.IndexOf( "MALAKOR" ) >= 0 || name.IndexOf( "马拉科尔" ) >= 0 )
				return Text( acct, "rift.boss.malakor", name );
			if ( key.IndexOf( "IGNIS" ) >= 0 || name.IndexOf( "伊格尼斯" ) >= 0 )
				return Text( acct, "rift.boss.ignis", name );
			if ( key.IndexOf( "VEXIS" ) >= 0 || name.IndexOf( "维克西斯" ) >= 0 )
				return Text( acct, "rift.boss.vexis", name );
			if ( key.IndexOf( "KAZAR" ) >= 0 || name.IndexOf( "卡扎尔" ) >= 0 )
				return Text( acct, "rift.boss.kazar", name );
			return name;
		}

		public static string LocalizeCast( IAccount acct, string token )
		{
			if ( String.IsNullOrEmpty( token ) )
				return String.Empty;
			string key = token.ToLowerInvariant();
			if ( key == "breath" || key.IndexOf( "breath" ) >= 0 )
				return Text( acct, "rift.cast.breath", "Dragon breath" );
			if ( key == "blood" || key.IndexOf( "blood" ) >= 0 )
				return Text( acct, "rift.cast.blood", "Blood surge" );
			if ( key == "magma" || key.IndexOf( "magma" ) >= 0 )
				return Text( acct, "rift.cast.magma", "Magma eruption" );
			if ( key == "soul" || key.IndexOf( "soul" ) >= 0 )
				return Text( acct, "rift.cast.soul", "Soul burst" );
			if ( key == "frost" )
				return Text( acct, "rift.cast.frost", "Frost split" );
			if ( key == "tide" )
				return Text( acct, "rift.cast.tide", "Tide" );
			if ( key == "rune" )
				return Text( acct, "rift.cast.rune", "Rune shock" );
			if ( key.IndexOf( "abyssal" ) >= 0 )
				return Text( acct, "rift.cast.abyss", "Abyssal shockwave" );
			return token;
		}

		public static RiftTetherKind AnchorTether( RiftTheme theme, string name )
		{
			string key = name == null ? String.Empty : name.ToUpperInvariant();
			if ( key.IndexOf( "MALAKOR" ) >= 0 || ( name != null && name.IndexOf( "马拉科尔" ) >= 0 ) || theme == RiftTheme.Crypt )
				return RiftTetherKind.SoulSiphon;
			if ( key.IndexOf( "VEXIS" ) >= 0 || ( name != null && name.IndexOf( "维克西斯" ) >= 0 ) || theme == RiftTheme.Shrine )
				return RiftTetherKind.BloodVein;
			if ( key.IndexOf( "KAZAR" ) >= 0 || ( name != null && name.IndexOf( "卡扎尔" ) >= 0 ) || theme == RiftTheme.Pyramid )
				return RiftTetherKind.ArcaneBeam;
			if ( key.IndexOf( "IGNIS" ) >= 0 || ( name != null && name.IndexOf( "伊格尼斯" ) >= 0 ) || theme == RiftTheme.LavaHoard )
				return RiftTetherKind.LavaSiphon;
			return RiftTetherKind.LavaSiphon;
		}

		public static RiftTelegraphKind TelegraphForCast( string token )
		{
			string key = token == null ? String.Empty : token.ToLowerInvariant();
			if ( key == "breath" )
				return RiftTelegraphKind.BreathFan;
			if ( key == "blood" )
				return RiftTelegraphKind.BloodPool;
			if ( key == "soul" )
				return RiftTelegraphKind.SoulFissure;
			if ( key == "rune" )
				return RiftTelegraphKind.RuneFissure;
			if ( key == "frost" || key == "tide" )
				return RiftTelegraphKind.FrostNova;
			return RiftTelegraphKind.FireRing;
		}

		public static string BossFamilyId( RiftTheme theme, string name )
		{
			string key = name == null ? String.Empty : name.ToUpperInvariant();
			if ( key.IndexOf( "MALAKOR" ) >= 0 || ( name != null && name.IndexOf( "马拉科尔" ) >= 0 ) || theme == RiftTheme.Crypt )
				return "malakor";
			if ( key.IndexOf( "VEXIS" ) >= 0 || ( name != null && name.IndexOf( "维克西斯" ) >= 0 ) || theme == RiftTheme.Shrine )
				return "vexis";
			if ( key.IndexOf( "KAZAR" ) >= 0 || ( name != null && name.IndexOf( "卡扎尔" ) >= 0 ) || theme == RiftTheme.Pyramid )
				return "kazar";
			if ( key.IndexOf( "IGNIS" ) >= 0 || ( name != null && name.IndexOf( "伊格尼斯" ) >= 0 ) || theme == RiftTheme.LavaHoard )
				return "ignis";
			return "balgrath";
		}

		public static int BossSound( RiftTheme theme, string name, string kind, int fallback )
		{
			string family = BossFamilyId( theme, name );
			double raw = RateConfigEngine.GetDouble( "rift.sound." + family + "." + kind, fallback );
			int id = (int)raw;
			if ( id < 1 || id > 0xFFFF )
				return fallback;
			return id;
		}

		public static string LocalizeObjective( IAccount acct )
		{
			return Text( acct, "rift.obj.unseal", "Unseal runes" );
		}

		private static string Text( IAccount acct, string key, string fallback )
		{
			string lang = AccountLang.GetLanguageCode( acct );
			string resolved = StringCatalog.TryResolveByKey( lang, key );
			if ( !String.IsNullOrEmpty( resolved ) )
				return resolved;
			resolved = StringCatalog.TryResolveByKey( LangConfig.DefaultLanguage, key );
			return String.IsNullOrEmpty( resolved ) ? fallback : resolved;
		}
	}
}
