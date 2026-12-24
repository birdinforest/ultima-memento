using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Engines.RiftExpedition
{
	public sealed class RiftExpeditionRun
	{
		private static int m_NextRunId = 1;

		public readonly int RunId;
		public readonly PlayerMobile Leader;
		public readonly bool SoloTrialLocked;
		public readonly Point3D ReturnLocation;
		public readonly Map ReturnMap;

		private readonly List<PlayerMobile> m_Participants = new List<PlayerMobile>();
		private readonly HashSet<string> m_VisitedSliceIds = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		private readonly List<RiftMonster> m_Monsters = new List<RiftMonster>();
		private readonly List<Item> m_TransientItems = new List<Item>();
		private readonly Dictionary<Mobile, DateTime> m_CheerCooldowns = new Dictionary<Mobile, DateTime>();

		private RiftSliceDefinition m_Slice;
		private RiftMutationFlags m_Mutations;
		private RiftBossWeakness m_PlannedBossWeakness;
		private RiftBossWeakness m_DiscoveredWeakness;
		private RiftBoss m_Boss;
		private RiftFogGate m_FogGate;
		private RiftBossArenaRegion m_BossRegion;
		private Timer m_MaintenanceTimer;
		private DateTime m_LastParticipantSeenUtc;

		private int m_Depth;
		private const int MaxDepth = 3;
		private int m_WagerBonusPct;
		private int m_ObjDone;
		private int m_ObjTotal;
		private string m_ObjLabel;
		private bool m_Active;
		private bool m_SliceCleared;

		public bool Active { get { return m_Active; } }
		public int Depth { get { return m_Depth; } }
		public int WagerBonusPct { get { return m_WagerBonusPct; } }
		public RiftSliceDefinition CurrentSlice { get { return m_Slice; } }
		public RiftMutationFlags Mutations { get { return m_Mutations; } }
		public RiftBoss Boss { get { return m_Boss; } }
		public RiftFogGate FogGate { get { return m_FogGate; } }
		public List<PlayerMobile> Participants { get { return m_Participants; } }

		public bool IsFogGateLocked
		{
			get
			{
				if ( m_Boss == null || m_Boss.Deleted || !m_Boss.Alive )
					return false;
				if ( SoloTrialLocked )
					return true;
				if ( m_Boss.HpPercent < 80 )
					return true;
				if ( m_Boss.CombatStartedUtc != DateTime.MinValue && ( DateTime.UtcNow - m_Boss.CombatStartedUtc ).TotalSeconds > 20.0 )
					return true;
				return false;
			}
		}

		public bool CanRequestJoin
		{
			get
			{
				return m_Active && m_Boss != null && !m_Boss.Deleted && m_Boss.Alive && !SoloTrialLocked && !IsFogGateLocked;
			}
		}

		public RiftExpeditionRun( PlayerMobile leader, bool soloTrialLocked, RiftSliceDefinition startSlice, int startDepth )
		{
			RunId = m_NextRunId++;
			Leader = leader;
			SoloTrialLocked = soloTrialLocked;
			ReturnLocation = leader.Location;
			ReturnMap = leader.Map != null && leader.Map != Map.Internal ? leader.Map : Map.Sosaria;
			m_Depth = Math.Max( 1, Math.Min( MaxDepth, startDepth ) );
			m_WagerBonusPct = ( m_Depth - 1 ) * 35;
			m_Active = true;
			m_LastParticipantSeenUtc = DateTime.UtcNow;
			m_Participants.Add( leader );

			m_Mutations = PickInitialMutation();
			m_PlannedBossWeakness = PickRandomWeaknesses();
			m_DiscoveredWeakness = RiftBossWeakness.None;

			EnterSlice( startSlice );
			m_MaintenanceTimer = Timer.DelayCall( TimeSpan.FromSeconds( 4.0 ), TimeSpan.FromSeconds( 4.0 ), new TimerCallback( OnMaintenanceTick ) );
		}

		public bool IsParticipant( Mobile m )
		{
			PlayerMobile pm = m as PlayerMobile;
			if ( pm == null )
				return false;
			return m_Participants.Contains( pm );
		}

		public void TrackMonster( RiftMonster mob )
		{
			if ( mob != null && !mob.Deleted && !m_Monsters.Contains( mob ) )
				m_Monsters.Add( mob );
		}

		public void TrackTransientItem( Item item )
		{
			if ( item != null && !item.Deleted && !m_TransientItems.Contains( item ) )
				m_TransientItems.Add( item );
		}

		public void NotifyParticipants( int hue, string key, params object[] args )
		{
			for ( int i = 0; i < m_Participants.Count; ++i )
			{
				PlayerMobile pm = m_Participants[i];
				if ( pm == null || pm.Deleted )
					continue;
				string text = args != null && args.Length > 0
					? StringCatalog.ResolveFormatByKey( pm.Account, key, args )
					: StringCatalog.ResolveByKey( pm.Account, key );
				pm.SendMessage( hue, text );
			}
		}

		public void NotifyEach( int hue, string key, Func<PlayerMobile, object[]> argsFor )
		{
			for ( int i = 0; i < m_Participants.Count; ++i )
			{
				PlayerMobile pm = m_Participants[i];
				if ( pm == null || pm.Deleted )
					continue;
				object[] args = argsFor != null ? argsFor( pm ) : null;
				string text = args != null && args.Length > 0
					? StringCatalog.ResolveFormatByKey( pm.Account, key, args )
					: StringCatalog.ResolveByKey( pm.Account, key );
				pm.SendMessage( hue, text );
			}
		}

		private RiftMutationFlags PickInitialMutation()
		{
			RiftMutationFlags[] pool = new RiftMutationFlags[]
			{
				RiftMutationFlags.RestlessDead | RiftMutationFlags.SilverResonance,
				RiftMutationFlags.RestlessDead,
				RiftMutationFlags.SilverResonance,
				RiftMutationFlags.DeepDark,
				RiftMutationFlags.ArcaneSurge
			};
			return pool[Utility.Random( pool.Length )];
		}

		private RiftMutationFlags AddNextMutation( RiftMutationFlags current )
		{
			RiftMutationFlags[] candidates = new RiftMutationFlags[]
			{
				RiftMutationFlags.DeepDark,
				RiftMutationFlags.RestlessDead,
				RiftMutationFlags.SilverResonance,
				RiftMutationFlags.ArcaneSurge
			};
			for ( int i = 0; i < candidates.Length; ++i )
			{
				if ( ( current & candidates[i] ) == 0 )
					return current | candidates[i];
			}
			return current;
		}

		private RiftBossWeakness PickRandomWeaknesses()
		{
			RiftBossWeakness[] pool = new RiftBossWeakness[]
			{
				RiftBossWeakness.PullFromAnchor | RiftBossWeakness.SilverBane,
				RiftBossWeakness.PullFromAnchor | RiftBossWeakness.InterruptibleCast,
				RiftBossWeakness.SilverBane | RiftBossWeakness.InterruptibleCast,
				RiftBossWeakness.InterruptibleCast | RiftBossWeakness.DiscordVulnerable
			};
			return pool[Utility.Random( pool.Length )];
		}

		private void CleanupSliceEntities()
		{
			if ( m_BossRegion != null )
			{
				m_BossRegion.Unregister();
				m_BossRegion = null;
			}

			if ( m_FogGate != null && !m_FogGate.Deleted )
			{
				BroadcastFogGate( false );
				m_FogGate.Delete();
			}
			m_FogGate = null;

			if ( m_Boss != null && !m_Boss.Deleted )
				m_Boss.Delete();
			m_Boss = null;

			List<RiftMonster> mobs = new List<RiftMonster>( m_Monsters );
			m_Monsters.Clear();
			for ( int i = 0; i < mobs.Count; ++i )
			{
				if ( mobs[i] != null && !mobs[i].Deleted )
					mobs[i].Delete();
			}

			List<Item> items = new List<Item>( m_TransientItems );
			m_TransientItems.Clear();
			for ( int i = 0; i < items.Count; ++i )
			{
				if ( items[i] != null && !items[i].Deleted )
					items[i].Delete();
			}
		}

		private Point3D ResolveWalkablePoint( Map map, Point3D desired )
		{
			if ( map == null )
				return desired;

			if ( map.CanFit( desired.X, desired.Y, desired.Z, 16, false, false ) )
				return desired;

			for ( int r = 1; r <= 4; ++r )
			{
				for ( int dx = -r; dx <= r; ++dx )
				{
					for ( int dy = -r; dy <= r; ++dy )
					{
						int tx = desired.X + dx;
						int ty = desired.Y + dy;
						int tz = map.GetAverageZ( tx, ty );
						if ( map.CanFit( tx, ty, tz, 16, false, false ) )
							return new Point3D( tx, ty, tz );
					}
				}
			}
			return desired;
		}

		private void EnterSlice( RiftSliceDefinition slice )
		{
			CleanupSliceEntities();
			m_Slice = slice;
			m_VisitedSliceIds.Add( slice.Id );
			m_SliceCleared = false;

			Point3D entry = ResolveWalkablePoint( slice.Map, slice.EntryPoint );
			for ( int i = 0; i < m_Participants.Count; ++i )
			{
				PlayerMobile pm = m_Participants[i];
				if ( pm == null || pm.Deleted )
					continue;
				BaseCreature.TeleportPets( pm, entry, slice.Map );
				pm.MoveToWorld( entry, slice.Map );
				pm.PlaySound( 0x1FE );
				pm.SendMessage( 0x59, StringCatalog.ResolveFormatByKey(
					pm.Account, "rift.msg.entered_slice", RiftSliceCatalog.LocalizeName( pm.Account, slice ), m_Depth, MaxDepth, RiftSliceCatalog.FormatMutations( pm.Account, m_Mutations ) ) );
			}

			SpawnSliceContent();
			SyncAllClients();
		}

		private void SpawnSliceContent()
		{
			Map map = m_Slice.Map;
			if ( map == null )
				return;

			// 1. Spawn random Shrine
			string[] shrineKinds = new string[] { "Frenzy", "Restoration", "Arcane", "Fortune" };
			RiftShrine shrine = new RiftShrine( this, shrineKinds[Utility.Random( shrineKinds.Length )] );
			shrine.MoveToWorld( ResolveWalkablePoint( map, m_Slice.ShrinePoint ), map );
			TrackTransientItem( shrine );

			// 2. Spawn Secret Clue Scroll (unlocks 1 Boss weakness early)
			RiftSecretClue clue = new RiftSecretClue( this );
			clue.MoveToWorld( ResolveWalkablePoint( map, m_Slice.SecretCluePoint ), map );
			TrackTransientItem( clue );

			// 3. Spawn 3 Sealed Expedition Runes (objective)
			m_ObjDone = 0;
			m_ObjTotal = m_Slice.RunePoints.Length;
			m_ObjLabel = "UNSEAL RUNES";
			for ( int i = 0; i < m_Slice.RunePoints.Length; ++i )
			{
				RiftRuneSeal rune = new RiftRuneSeal( this );
				rune.MoveToWorld( ResolveWalkablePoint( map, m_Slice.RunePoints[i] ), map );
				TrackTransientItem( rune );
			}

			// 4. Spawn theme-matched UO Elite Pack (Rare Leader + Soul-Linked Champion Minion)
			SpawnElitePack( map );

			// If already at max depth, also awaken Boss right away or after runes
			if ( m_Depth >= MaxDepth )
				SpawnFinalBoss();
		}

		private void SpawnElitePack( Map map )
		{
			int leaderBody = 24; // UO Lich
			int minionBody = 56; // UO Bone Knight
			string leaderName = "Elder Lich · Malakor";
			string minionName = "Oathbound Bone Knight";

			switch ( m_Slice.Theme )
			{
				case RiftTheme.Shrine:
					leaderBody = 4; minionBody = 15;
					leaderName = "Blood-Sworn Gargoyle"; minionName = "Sanctum Flame Spirit";
					break;
				case RiftTheme.BrassCitadel:
				case RiftTheme.LavaHoard:
					leaderBody = 10; minionBody = 16;
					leaderName = "Ashen Fiend Captain"; minionName = "Molten Blood Elemental";
					break;
				case RiftTheme.FrozenDepths:
					leaderBody = 15; minionBody = 50;
					leaderName = "Frostbound Elemental"; minionName = "Rime Skeleton";
					break;
				case RiftTheme.Pyramid:
				case RiftTheme.SeaCavern:
					leaderBody = 1; minionBody = 57;
					leaderName = "Tomb Warden Ogre"; minionName = "Sunken Bone Mage";
					break;
			}

			Point3D p1 = ResolveWalkablePoint( map, m_Slice.ElitePoints[0] );
			Point3D p2 = ResolveWalkablePoint( map, m_Slice.ElitePoints.Length > 1 ? m_Slice.ElitePoints[1] : p1 );

			RiftMonster leader = new RiftMonster( this, RiftRank.Rare, RiftTraitFlags.SpellEater | RiftTraitFlags.SoulLinked, leaderBody, 0x489, leaderName, 520, 12, 18 );
			RiftMonster minion = new RiftMonster( this, RiftRank.Champion, RiftTraitFlags.SoulLinked | RiftTraitFlags.IronWilled, minionBody, 0x481, minionName, 340, 9, 14 );
			leader.SoulLinkPartner = minion;
			minion.SoulLinkPartner = leader;

			leader.Home = p1;
			leader.RangeHome = 5;
			minion.Home = p2;
			minion.RangeHome = 5;
			leader.MoveToWorld( p1, map );
			minion.MoveToWorld( p2, map );
			TrackMonster( leader );
			TrackMonster( minion );
			leader.BroadcastTraitsNearby();
			minion.BroadcastTraitsNearby();
		}

		public void SpawnFinalBoss()
		{
			SpawnFinalBoss( null );
		}

		public void SpawnFinalBoss( string family )
		{
			if ( !m_Active || m_Slice == null || ( m_Boss != null && !m_Boss.Deleted && m_Boss.Alive ) )
				return;

			Map map = m_Slice.Map;
			int[] bodies = new int[] { 9, 78, 12, 159, 4 };
			string[] names = new string[]
			{
				"巴尔格拉斯 · 灰烬魔神",
				"马拉科尔 · 巫妖君王",
				"伊格尼斯 · 深渊炎龙",
				"维克西斯 · 鲜血泰坦",
				"卡扎尔 · 符文石像鬼"
			};
			string[] families = new string[] { "balgrath", "malakor", "ignis", "vexis", "kazar" };
			int pick = -1;
			if ( !String.IsNullOrEmpty( family ) )
			{
				for ( int i = 0; i < families.Length; ++i )
				{
					if ( String.Equals( families[i], family, StringComparison.OrdinalIgnoreCase ) )
					{
						pick = i;
						break;
					}
				}
			}
			if ( pick < 0 )
			{
				pick = Utility.Random( bodies.Length );
				if ( m_Slice.Theme == RiftTheme.BrassCitadel ) pick = 0;
				else if ( m_Slice.Theme == RiftTheme.Crypt ) pick = 1;
				else if ( m_Slice.Theme == RiftTheme.LavaHoard ) pick = 2;
				else if ( m_Slice.Theme == RiftTheme.Shrine ) pick = 3;
				else if ( m_Slice.Theme == RiftTheme.Pyramid ) pick = 4;
			}

			RiftTraitFlags bossTraits = RiftTraitFlags.TerrainBound | RiftTraitFlags.Banishing;
			if ( Utility.RandomBool() )
				bossTraits |= RiftTraitFlags.SpellEater;

			m_Boss = new RiftBoss( this, bodies[pick], 0x485, names[pick], bossTraits, m_PlannedBossWeakness );
			m_Boss.TerrainAnchor = m_Slice.TerrainAnchor;
			if ( m_DiscoveredWeakness != RiftBossWeakness.None )
				m_Boss.UnlockWeakness( m_DiscoveredWeakness, false );

			Point3D bossLoc = ResolveWalkablePoint( map, m_Slice.BossAnchor );
			m_Boss.Home = bossLoc;
			m_Boss.RangeHome = 4;
			m_Boss.MoveToWorld( bossLoc, map );
			m_Boss.PlayEntrance();
			TrackMonster( m_Boss );

			// Activate Fog Gate & Boss Arena Region (non-isolated shared world)
			m_FogGate = new RiftFogGate( this, m_Slice.FogGateA, m_Slice.FogGateB );
			Point3D midGate = new Point3D( ( m_Slice.FogGateA.X + m_Slice.FogGateB.X ) / 2, ( m_Slice.FogGateA.Y + m_Slice.FogGateB.Y ) / 2, m_Slice.FogGateA.Z );
			m_FogGate.MoveToWorld( midGate, map );
			TrackTransientItem( m_FogGate );

			m_BossRegion = new RiftBossArenaRegion( this, map, m_Slice.BossArena );
			m_BossRegion.Register();

			NotifyParticipants( 0x26, "rift.msg.boss_awakened", m_Boss.Name );
			m_Boss.SyncBossHud();
			SyncFogGate();
			SyncAutomapPois();
		}

		public void OnRuneUnsealed( Mobile by )
		{
			if ( !m_Active )
				return;

			m_ObjDone = Math.Min( m_ObjTotal, m_ObjDone + 1 );
			NotifyParticipants( 0x59, "rift.msg.rune_unsealed", m_ObjDone, m_ObjTotal );
			SyncExpeditionHud();

			if ( m_ObjDone >= m_ObjTotal )
			{
				if ( m_Depth >= MaxDepth )
					SpawnFinalBoss();
				else
					CompleteCurrentSlice( by != null ? by.Location : m_Slice.EntryPoint );
			}
		}

		public void OnSecretClueFound( Mobile by )
		{
			if ( !m_Active )
				return;

			RiftBossWeakness reveal = RiftBossWeakness.None;
			RiftBossWeakness[] all = new RiftBossWeakness[]
			{
				RiftBossWeakness.PullFromAnchor,
				RiftBossWeakness.SilverBane,
				RiftBossWeakness.InterruptibleCast,
				RiftBossWeakness.DiscordVulnerable
			};
			for ( int i = 0; i < all.Length; ++i )
			{
				if ( ( m_PlannedBossWeakness & all[i] ) != 0 && ( m_DiscoveredWeakness & all[i] ) == 0 )
				{
					reveal = all[i];
					break;
				}
			}

			if ( reveal == RiftBossWeakness.None )
				reveal = RiftBossWeakness.SilverBane;

			m_DiscoveredWeakness |= reveal;
			if ( m_Boss != null && !m_Boss.Deleted && m_Boss.Alive )
				m_Boss.UnlockWeakness( reveal, false );

			RiftBossWeakness found = reveal;
			NotifyEach( 0x35, "rift.msg.secret_clue_found", delegate( PlayerMobile who )
			{
				return new object[] { RiftSliceCatalog.FormatWeakness( who.Account, found ) };
			} );
			SyncAutomapPois();
		}

		public void OnMonsterSlain( RiftMonster mob )
		{
			if ( !m_Active || mob == null )
				return;

			if ( mob == m_Boss )
			{
				if ( m_BossRegion != null )
				{
					m_BossRegion.Unregister();
					m_BossRegion = null;
				}
				if ( m_FogGate != null && !m_FogGate.Deleted )
				{
					BroadcastFogGate( false );
					m_FogGate.Delete();
					m_FogGate = null;
				}

				NotifyParticipants( 0x35, "rift.msg.boss_defeated", mob.Name );
				CompleteCurrentSlice( mob.Location );
			}
			else if ( mob.Rank == RiftRank.Rare )
			{
				SpawnPersonalLootBeacons( mob.Location, false );
			}
		}

		public void CompleteCurrentSlice( Point3D rewardAnchor )
		{
			if ( !m_Active || m_SliceCleared || m_Slice == null )
				return;

			m_SliceCleared = true;
			SpawnPersonalLootBeacons( rewardAnchor, m_Depth >= MaxDepth );

			Map map = m_Slice.Map;
			Point3D baseLoc = ResolveWalkablePoint( map, rewardAnchor );
			Point3D safeLoc = ResolveWalkablePoint( map, new Point3D( baseLoc.X - 2, baseLoc.Y + 1, baseLoc.Z ) );
			Point3D wagerLoc = ResolveWalkablePoint( map, new Point3D( baseLoc.X + 2, baseLoc.Y + 1, baseLoc.Z ) );

			RiftChoicePortal safePortal = new RiftChoicePortal( this, false );
			safePortal.MoveToWorld( safeLoc, map );
			TrackTransientItem( safePortal );

			if ( m_Depth < MaxDepth )
			{
				RiftChoicePortal wagerPortal = new RiftChoicePortal( this, true );
				wagerPortal.MoveToWorld( wagerLoc, map );
				TrackTransientItem( wagerPortal );
			}

			NotifyParticipants( 0x59, "rift.msg.slice_cleared" );
			SyncAllClients();
		}

		private void SpawnPersonalLootBeacons( Point3D center, bool isBoss )
		{
			if ( m_Slice == null || m_Slice.Map == null )
				return;

			Map map = m_Slice.Map;
			string[] relicKeys = new string[]
			{
				"rift.loot.silverblade",
				"rift.loot.signet",
				"rift.loot.aegis",
				"rift.loot.chest"
			};

			for ( int i = 0; i < m_Participants.Count; ++i )
			{
				PlayerMobile pm = m_Participants[i];
				if ( pm == null || pm.Deleted )
					continue;

				Point3D dropA = ResolveWalkablePoint( map, new Point3D( center.X - 1 + ( i % 3 ), center.Y + ( i / 3 ), center.Z ) );
				RiftLootRarity rarA = isBoss ? RiftLootRarity.Relic : RiftLootRarity.Epic;
				string lang = AccountLang.GetLanguageCode( pm.Account );
				string lootKey = isBoss ? relicKeys[Utility.Random( relicKeys.Length )] : "rift.loot.spoils";
				string lblA = StringCatalog.TryResolveByKey( lang, lootKey );
				if ( String.IsNullOrEmpty( lblA ) )
					lblA = isBoss ? "Relic" : "Spoils";
				RiftPersonalLootBeacon beaconA = new RiftPersonalLootBeacon( pm, rarA, lblA, m_Depth, m_WagerBonusPct );
				beaconA.MoveToWorld( dropA, map );
				beaconA.NotifyOwnerBeam( true );
				TrackTransientItem( beaconA );

				Point3D dropB = ResolveWalkablePoint( map, new Point3D( dropA.X + 1, dropA.Y, dropA.Z ) );
				string keyTpl = StringCatalog.TryResolveByKey( lang, "rift.loot.key" );
				if ( String.IsNullOrEmpty( keyTpl ) )
					keyTpl = "Rift key · {0}";
				RiftPersonalLootBeacon beaconB = new RiftPersonalLootBeacon( pm, RiftLootRarity.Rune, String.Format( keyTpl, TierWord( lang, m_Depth + 1 ) ), m_Depth, m_WagerBonusPct );
				beaconB.MoveToWorld( dropB, map );
				beaconB.NotifyOwnerBeam( true );
				TrackTransientItem( beaconB );
			}
		}

		public void DescendWager( PlayerMobile initiator )
		{
			if ( !m_Active || m_Depth >= MaxDepth )
				return;

			m_Depth++;
			m_WagerBonusPct += 60;
			m_Mutations = AddNextMutation( m_Mutations );

			RiftSliceDefinition nextSlice = RiftExpeditionManager.PickColdestSlice( m_VisitedSliceIds );
			RiftSliceDefinition named = nextSlice;
			int depthNow = m_Depth;
			int bonusNow = m_WagerBonusPct;
			NotifyEach( 0x35, "rift.msg.wager_descend", delegate( PlayerMobile who )
			{
				return new object[] { depthNow, RiftSliceCatalog.LocalizeName( who.Account, named ), bonusNow };
			} );
			EnterSlice( nextSlice );
		}

		public void ExtractSafely( PlayerMobile initiator )
		{
			if ( !m_Active )
				return;

			NotifyParticipants( 0x59, "rift.msg.safe_extract" );
			EndRun( true );
		}

		public void HandleCheer( PlayerMobile outsider )
		{
			if ( !m_Active || outsider == null || outsider.Deleted )
				return;

			DateTime nextAllowed;
			if ( m_CheerCooldowns.TryGetValue( outsider, out nextAllowed ) && DateTime.UtcNow < nextAllowed )
			{
				outsider.SendMessage( 0x3B2, StringCatalog.ResolveByKey( outsider.Account, "rift.msg.foggate_cheer_cd" ) );
				return;
			}
			m_CheerCooldowns[outsider] = DateTime.UtcNow.AddSeconds( 10 );

			outsider.SendMessage( 0x59, StringCatalog.ResolveFormatByKey( outsider.Account, "rift.msg.foggate_cheer_sent", Leader.Name ) );
			NotifyParticipants( 0x35, "rift.msg.foggate_cheer_recv", outsider.Name );
			if ( m_FogGate != null && !m_FogGate.Deleted )
				Effects.SendLocationParticles( EffectItem.Create( m_FogGate.Location, m_FogGate.Map, EffectItem.DefaultDuration ), 0x373A, 10, 15, 0x489, 0, 5018, 0 );
		}

		public void HandleRequestJoin( PlayerMobile outsider )
		{
			if ( !m_Active || outsider == null || outsider.Deleted )
				return;

			if ( IsParticipant( outsider ) )
				return;

			if ( !CanRequestJoin )
			{
				outsider.SendMessage( 0x22, StringCatalog.ResolveByKey( outsider.Account, "rift.msg.foggate_join_closed" ) );
				return;
			}

			outsider.SendMessage( 0x59, StringCatalog.ResolveFormatByKey( outsider.Account, "rift.msg.foggate_join_sent", Leader.Name ) );
			Leader.CloseGump( typeof( RiftJoinApprovalGump ) );
			Leader.SendGump( new RiftJoinApprovalGump( Leader, outsider, this ) );
		}

		public void AcceptCoopJoin( PlayerMobile joiner )
		{
			if ( !m_Active || !GameplayFeatures.CanUseRift( joiner ) || IsParticipant( joiner ) )
				return;

			if ( !CanRequestJoin )
			{
				joiner.SendMessage( 0x22, StringCatalog.ResolveByKey( joiner.Account, "rift.msg.foggate_join_closed" ) );
				return;
			}

			m_Participants.Add( joiner );
			m_WagerBonusPct += 15;
			if ( m_Boss != null && !m_Boss.Deleted && m_Boss.Alive )
				m_Boss.ScaleForAdditionalPlayer();

			Point3D inside = ResolveWalkablePoint( m_Slice.Map, m_Slice.BossAnchor );
			BaseCreature.TeleportPets( joiner, inside, m_Slice.Map );
			joiner.MoveToWorld( inside, m_Slice.Map );
			joiner.PlaySound( 0x1FE );

			NotifyParticipants( 0x59, "rift.msg.foggate_join_accepted", joiner.Name );
			SyncAllClients();
		}

		public void SyncAllClients()
		{
			SyncExpeditionHud();
			SyncAutomapPois();
			SyncFogGate();
			if ( m_Boss != null && !m_Boss.Deleted && m_Boss.Alive )
				m_Boss.SyncBossHud();
		}

		public void SyncExpeditionHud()
		{
			if ( m_Slice == null )
				return;

			for ( int i = 0; i < m_Participants.Count; ++i )
			{
				PlayerMobile pm = m_Participants[i];
				if ( pm == null || pm.Deleted )
					continue;
				RiftExpeditionPackets.SendExpeditionState(
					pm, m_Active, (byte)m_Depth, (byte)MaxDepth, m_Mutations,
					(byte)m_ObjDone, (byte)m_ObjTotal, (ushort)m_WagerBonusPct,
					RiftSliceCatalog.LocalizeName( pm.Account, m_Slice ), RiftSliceCatalog.LocalizeObjective( pm.Account ), m_Slice.Bounds );
			}
		}

		public void SyncAutomapPois()
		{
			if ( !m_Active || m_Slice == null )
				return;

			for ( int p = 0; p < m_Participants.Count; ++p )
			{
				PlayerMobile pm = m_Participants[p];
				if ( pm == null || pm.Deleted )
					continue;

				RiftExpeditionPackets.SendAutomapPoi( pm, true, 0, RiftAutomapPoiKind.Elite, Point3D.Zero, false );
				ushort id = 1;

				for ( int i = 0; i < m_Monsters.Count; ++i )
				{
					RiftMonster mob = m_Monsters[i];
					if ( mob == null || mob.Deleted || !mob.Alive )
						continue;
					RiftAutomapPoiKind k = mob.Rank == RiftRank.Boss ? RiftAutomapPoiKind.Boss : RiftAutomapPoiKind.Elite;
					RiftExpeditionPackets.SendAutomapPoi( pm, false, id++, k, mob.Location, true );
				}

				for ( int i = 0; i < m_TransientItems.Count; ++i )
				{
					Item it = m_TransientItems[i];
					if ( it == null || it.Deleted )
						continue;
					if ( it is RiftShrine )
						RiftExpeditionPackets.SendAutomapPoi( pm, false, id++, RiftAutomapPoiKind.Shrine, it.Location, true );
					else if ( it is RiftSecretClue )
						RiftExpeditionPackets.SendAutomapPoi( pm, false, id++, RiftAutomapPoiKind.SecretDoor, it.Location, true );
					else if ( it is RiftFogGate )
						RiftExpeditionPackets.SendAutomapPoi( pm, false, id++, RiftAutomapPoiKind.FogGate, it.Location, true );
					else if ( it is RiftChoicePortal )
					{
						RiftChoicePortal cp = (RiftChoicePortal)it;
						RiftExpeditionPackets.SendAutomapPoi( pm, false, id++, cp.IsWager ? RiftAutomapPoiKind.WagerRift : RiftAutomapPoiKind.SafeRift, it.Location, true );
					}
				}
			}
		}

		public void SyncFogGate()
		{
			if ( m_FogGate == null || m_FogGate.Deleted )
				return;
			BroadcastFogGate( true );
		}

		private void BroadcastFogGate( bool active )
		{
			if ( m_FogGate == null || m_FogGate.Map == null || m_FogGate.Map == Map.Internal )
				return;

			byte hp = m_Boss != null && !m_Boss.Deleted ? (byte)m_Boss.HpPercent : (byte)0;
			bool locked = IsFogGateLocked;
			bool canJoin = CanRequestJoin;
			string ownerName = Leader != null ? Leader.Name : "Challenger";

			IPooledEnumerable eable = m_FogGate.Map.GetClientsInRange( m_FogGate.Location, 24 );
			foreach ( NetState ns in eable )
			{
				PlayerMobile pm = ns != null ? ns.Mobile as PlayerMobile : null;
				if ( pm == null || pm.Deleted )
					continue;
				RiftExpeditionPackets.SendFogGateState(
					pm, active, m_FogGate.Serial, m_FogGate.EndpointA, m_FogGate.EndpointB,
					locked, canJoin && !IsParticipant( pm ), hp, ownerName );
			}
			eable.Free();
		}

		private void OnMaintenanceTick()
		{
			if ( !m_Active )
			{
				if ( m_MaintenanceTimer != null )
					m_MaintenanceTimer.Stop();
				return;
			}

			bool anyInside = false;
			if ( m_Slice != null )
			{
				for ( int i = 0; i < m_Participants.Count; ++i )
				{
					PlayerMobile pm = m_Participants[i];
					if ( pm != null && !pm.Deleted && pm.NetState != null && pm.Map == m_Slice.Map && m_Slice.Bounds.Contains( pm.Location ) )
					{
						anyInside = true;
						break;
					}
				}
			}

			if ( anyInside )
			{
				m_LastParticipantSeenUtc = DateTime.UtcNow;
				SyncAutomapPois();
				SyncFogGate();
			}
			else if ( ( DateTime.UtcNow - m_LastParticipantSeenUtc ).TotalSeconds > 180.0 )
			{
				EndRun( false );
			}
		}

		public void EndRun( bool teleportBack )
		{
			if ( !m_Active )
				return;

			m_Active = false;
			if ( m_MaintenanceTimer != null )
				m_MaintenanceTimer.Stop();

			for ( int i = 0; i < m_Participants.Count; ++i )
			{
				PlayerMobile pm = m_Participants[i];
				if ( pm == null || pm.Deleted )
					continue;

				RiftExpeditionPackets.SendExpeditionState( pm, false, 0, 0, RiftMutationFlags.None, 0, 0, 0, String.Empty, String.Empty, new Rectangle2D() );
				RiftExpeditionPackets.SendBossHud( pm, false, Serial.Zero, 0, RiftTraitFlags.None, RiftBossWeakness.None, RiftBossWeakness.None, 0, 0, false, String.Empty, String.Empty );
				RiftExpeditionPackets.SendAutomapPoi( pm, true, 0, RiftAutomapPoiKind.Elite, Point3D.Zero, false );

				if ( teleportBack && ReturnMap != null && ReturnMap != Map.Internal )
				{
					BaseCreature.TeleportPets( pm, ReturnLocation, ReturnMap );
					pm.MoveToWorld( ReturnLocation, ReturnMap );
					pm.PlaySound( 0x1FE );
				}
			}

			CleanupSliceEntities();
			RiftExpeditionManager.UnregisterRun( this );
		}

		private static string TierWord( string lang, int tier )
		{
			if ( !AccountLang.IsChinese( lang ) )
				return tier.ToString();
			string[] words = new string[] { "零", "一", "二", "三", "四", "五", "六" };
			return tier >= 0 && tier < words.Length ? words[tier] : tier.ToString();
		}
	}
}
