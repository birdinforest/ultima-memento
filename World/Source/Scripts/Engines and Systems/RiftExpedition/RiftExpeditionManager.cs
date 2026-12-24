using System;
using System.Collections.Generic;
using Server;
using Server.Commands;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Engines.RiftExpedition
{
	public static class RiftExpeditionManager
	{
		private static readonly List<RiftExpeditionRun> m_ActiveRuns = new List<RiftExpeditionRun>();

		public static void Initialize()
		{
			if ( !GameplayFeatures.RiftExpedition )
				return;

			CommandSystem.Register( "RiftStart", GameplayFeatures.RiftAccess, new CommandEventHandler( OnRiftStart ) );
			CommandSystem.Register( "RiftBoss", AccessLevel.GameMaster, new CommandEventHandler( OnRiftBoss ) );
			CommandSystem.Register( "RiftWager", AccessLevel.GameMaster, new CommandEventHandler( OnRiftWager ) );
			CommandSystem.Register( "RiftStatus", GameplayFeatures.RiftAccess, new CommandEventHandler( OnRiftStatus ) );
			CommandSystem.Register( "RiftStop", GameplayFeatures.RiftAccess, new CommandEventHandler( OnRiftStop ) );
			CommandSystem.Register( "RiftObelisk", AccessLevel.GameMaster, new CommandEventHandler( OnRiftObelisk ) );
			CommandSystem.Register( "RiftDebug", AccessLevel.GameMaster, new CommandEventHandler( OnRiftDebug ) );
			CommandSystem.Register( "RiftGo", AccessLevel.GameMaster, new CommandEventHandler( OnRiftGo ) );
			CommandSystem.Register( "RiftPhase", AccessLevel.GameMaster, new CommandEventHandler( OnRiftPhase ) );
			CommandSystem.Register( "RiftSound", AccessLevel.GameMaster, new CommandEventHandler( OnRiftSound ) );
		}

		public static RiftExpeditionRun FindRunFor( Mobile m )
		{
			for ( int i = 0; i < m_ActiveRuns.Count; ++i )
			{
				if ( m_ActiveRuns[i].Active && m_ActiveRuns[i].IsParticipant( m ) )
					return m_ActiveRuns[i];
			}
			return null;
		}

		public static RiftExpeditionRun FindRunByFogGate( Serial gateSerial )
		{
			for ( int i = 0; i < m_ActiveRuns.Count; ++i )
			{
				RiftExpeditionRun run = m_ActiveRuns[i];
				if ( run.Active && run.FogGate != null && !run.FogGate.Deleted && run.FogGate.Serial == gateSerial )
					return run;
			}
			return null;
		}

		public static void UnregisterRun( RiftExpeditionRun run )
		{
			m_ActiveRuns.Remove( run );
		}

		public static RiftSliceDefinition PickColdestSlice( HashSet<string> visitedIds )
		{
			List<RiftSliceDefinition> all = RiftSliceCatalog.Slices;
			RiftSliceDefinition best = all[0];
			int bestScore = Int32.MaxValue;

			for ( int i = 0; i < all.Count; ++i )
			{
				RiftSliceDefinition s = all[i];
				int score = 0;

				// Strongly penalize slices with an active Rift run
				for ( int r = 0; r < m_ActiveRuns.Count; ++r )
				{
					if ( m_ActiveRuns[r].Active && m_ActiveRuns[r].CurrentSlice != null && m_ActiveRuns[r].CurrentSlice.Id == s.Id )
						score += 1000;
				}

				// Penalize slices with nearby live players (heat-aware routing)
				if ( s.Map != null )
				{
					int nearby = 0;
					IPooledEnumerable eable = s.Map.GetClientsInRange( s.EntryPoint, 24 );
					foreach ( NetState ns in eable )
					{
						if ( ns != null && ns.Mobile != null )
							nearby++;
					}
					eable.Free();
					score += nearby * 100;
				}

				if ( visitedIds != null && visitedIds.Contains( s.Id ) )
					score += 50;

				score += Utility.Random( 15 ); // Tie-breaker randomization

				if ( score < bestScore )
				{
					bestScore = score;
					best = s;
				}
			}

			return best;
		}

		public static RiftExpeditionRun StartRun( PlayerMobile leader, bool soloTrialLocked, string requestedSliceId, int startDepth )
		{
			if ( !GameplayFeatures.CanUseRift( leader ) )
				return null;

			if ( !leader.Alive )
			{
				leader.SendMessage( 0x22, StringCatalog.ResolveByKey( leader.Account, "rift.msg.must_be_alive" ) );
				return null;
			}

			if ( FindRunFor( leader ) != null )
			{
				leader.SendMessage( 0x22, StringCatalog.ResolveByKey( leader.Account, "rift.msg.already_in_run" ) );
				return null;
			}

			RiftSliceDefinition slice = RiftSliceCatalog.Find( requestedSliceId ) ?? PickColdestSlice( null );
			RiftExpeditionRun run = new RiftExpeditionRun( leader, soloTrialLocked, slice, startDepth );
			m_ActiveRuns.Add( run );
			return run;
		}

		public static void HandleClientAction( PlayerMobile pm, byte action, Serial gateSerial )
		{
			if ( !GameplayFeatures.CanUseRift( pm ) )
				return;

			RiftExpeditionRun run = FindRunByFogGate( gateSerial );
			if ( run == null )
				return;

			if ( run.FogGate == null || run.FogGate.Deleted || !pm.InRange( run.FogGate.GetWorldLocation(), 16 ) )
				return;

			if ( action == RiftExpeditionPackets.ClientActionCheer )
			{
				run.HandleCheer( pm );
			}
			else if ( action == RiftExpeditionPackets.ClientActionRequestJoin )
			{
				run.HandleRequestJoin( pm );
			}
			else if ( action == RiftExpeditionPackets.ClientActionWarpFreeSlice )
			{
				if ( pm.Combatant != null )
					return;
				HashSet<string> exclude = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
				if ( run.CurrentSlice != null )
					exclude.Add( run.CurrentSlice.Id );
				RiftSliceDefinition freeSlice = PickColdestSlice( exclude );
				BaseCreature.TeleportPets( pm, freeSlice.EntryPoint, freeSlice.Map );
				pm.MoveToWorld( freeSlice.EntryPoint, freeSlice.Map );
				pm.PlaySound( 0x1FE );
				pm.SendMessage( 0x59, StringCatalog.ResolveFormatByKey( pm.Account, "rift.msg.foggate_warped_free", RiftSliceCatalog.LocalizeName( pm.Account, freeSlice ) ) );
			}
		}

		private static void OnRiftStart( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;

			int depth = 1;
			string sliceId = null;
			if ( e.Length >= 1 )
			{
				int parsed;
				if ( Int32.TryParse( e.GetString( 0 ), out parsed ) )
				{
					depth = parsed;
					if ( e.Length >= 2 )
						sliceId = e.GetString( 1 );
				}
				else
				{
					sliceId = e.GetString( 0 );
				}
			}

			StartRun( pm, false, sliceId, depth );
		}

		private static void OnRiftBoss( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;

			RiftExpeditionRun run = FindRunFor( pm );
			if ( run == null )
			{
				pm.SendMessage( 0x22, StringCatalog.ResolveByKey( pm.Account, "rift.cmd.no_run" ) );
				return;
			}
			run.SpawnFinalBoss();
		}

		private static void OnRiftWager( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;

			RiftExpeditionRun run = FindRunFor( pm );
			if ( run == null )
			{
				pm.SendMessage( 0x22, StringCatalog.ResolveByKey( pm.Account, "rift.cmd.no_run" ) );
				return;
			}
			run.CompleteCurrentSlice( pm.Location );
		}

		private static void OnRiftStatus( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;

			RiftExpeditionRun mine = FindRunFor( pm );
			string mineDesc = mine != null && mine.CurrentSlice != null
				? String.Format( "#{0} {1} (Depth {2}, Bonus +{3}%, FogLocked={4})", mine.RunId, mine.CurrentSlice.DisplayName, mine.Depth, mine.WagerBonusPct, mine.IsFogGateLocked )
				: StringCatalog.ResolveByKey( pm.Account, "rift.cmd.status_none" );
			pm.SendMessage( 0x59, StringCatalog.ResolveFormatByKey( pm.Account, "rift.cmd.status_fmt", m_ActiveRuns.Count, mineDesc ) );
		}

		private static void OnRiftDebug( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;
			pm.SendGump( new RiftDebugGump( pm, 0 ) );
		}

		private static void OnRiftGo( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;
			string sliceId = e.Length >= 1 ? e.GetString( 0 ) : null;
			string family = e.Length >= 2 ? e.GetString( 1 ) : null;
			DebugEnterSlice( pm, sliceId );
			if ( !String.IsNullOrEmpty( family ) )
				DebugSpawnBoss( pm, family );
		}

		private static void OnRiftPhase( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;
			int pct = 66;
			if ( e.Length >= 1 )
				Int32.TryParse( e.GetString( 0 ), out pct );
			DebugSetPhase( pm, pct );
		}

		private static void OnRiftSound( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;
			if ( e.Length < 2 )
			{
				pm.SendMessage( 0x59, "用法: [RiftSound 熔岩|死灵|巨龙|血魔|奥术 入场|环境|施法|66%|33%|10%|死亡|破盾|狂暴|虚弱|打断" );
				return;
			}
			DebugPlaySound( pm, FamilyId( e.GetString( 0 ) ), KindId( e.GetString( 1 ) ) );
		}

		public static void DebugEnterSlice( PlayerMobile pm, string sliceId )
		{
			if ( pm == null )
				return;
			RiftExpeditionRun existing = FindRunFor( pm );
			if ( existing != null )
				existing.EndRun( false );
			StartRun( pm, false, sliceId, 1 );
		}

		public static void DebugSpawnBoss( PlayerMobile pm, string family )
		{
			RiftExpeditionRun run = FindRunFor( pm );
			if ( run == null )
			{
				pm.SendMessage( 0x22, "请先点一个地城，或使用 [RiftGo 地城名 首领名" );
				return;
			}
			if ( run.Boss != null && !run.Boss.Deleted && run.Boss.Alive )
			{
				pm.SendMessage( 0x22, "当前已有首领。先 [RiftStop 再召唤，避免误触发击杀结算。" );
				return;
			}
			run.SpawnFinalBoss( family );
			DebugGotoBoss( pm );
		}

		public static void DebugGotoBoss( PlayerMobile pm )
		{
			RiftExpeditionRun run = FindRunFor( pm );
			if ( run == null || run.Boss == null || run.Boss.Deleted )
			{
				pm.SendMessage( 0x22, "还没有首领。" );
				return;
			}
			Point3D dest = new Point3D( run.Boss.X + 2, run.Boss.Y, run.Boss.Z );
			BaseCreature.TeleportPets( pm, dest, run.Boss.Map );
			pm.MoveToWorld( dest, run.Boss.Map );
		}

		public static void DebugSetPhase( PlayerMobile pm, int pct )
		{
			RiftExpeditionRun run = FindRunFor( pm );
			if ( run == null || run.Boss == null || run.Boss.Deleted || !run.Boss.Alive )
			{
				pm.SendMessage( 0x22, "还没有存活的首领。" );
				return;
			}
			run.Boss.DebugSetPhase( pct );
			pm.SendMessage( 0x59, "首领血量已设为 " + pct + "%" );
		}

		public static void DebugBossAction( PlayerMobile pm, string action )
		{
			RiftExpeditionRun run = FindRunFor( pm );
			if ( run == null || run.Boss == null || run.Boss.Deleted || !run.Boss.Alive )
			{
				pm.SendMessage( 0x22, "还没有存活的首领。" );
				return;
			}
			if ( action == "cast" )
				run.Boss.DebugBeginCast();
			else if ( action == "interrupt" )
				run.Boss.DebugInterrupt();
			else if ( action == "enrage" )
				run.Boss.DebugSetPhase( 33 );
		}

		public static void DebugPlaySound( PlayerMobile pm, string family, string kind )
		{
			if ( pm == null || String.IsNullOrEmpty( family ) || String.IsNullOrEmpty( kind ) )
				return;
			int id = RiftSliceCatalog.BossSound( FamilyTheme( family ), FamilyName( family ), kind, 0 );
			if ( id <= 0 )
			{
				pm.SendMessage( 0x22, "没有这个音效: " + family + " " + kind );
				return;
			}
			pm.PlaySound( id );
			pm.SendMessage( 0x59, family + " · " + kind + "  (#" + id + ")" );
		}

		private static string FamilyId( string text )
		{
			if ( text == null )
				return "balgrath";
			string key = text.ToLowerInvariant();
			if ( key.IndexOf( "死" ) >= 0 || key.IndexOf( "mala" ) >= 0 ) return "malakor";
			if ( key.IndexOf( "龙" ) >= 0 || key.IndexOf( "ign" ) >= 0 ) return "ignis";
			if ( key.IndexOf( "血" ) >= 0 || key.IndexOf( "vex" ) >= 0 ) return "vexis";
			if ( key.IndexOf( "奥" ) >= 0 || key.IndexOf( "kaz" ) >= 0 ) return "kazar";
			return "balgrath";
		}

		private static string KindId( string text )
		{
			if ( text == null )
				return "entrance";
			for ( int i = 0; i < RiftDebugGump.SoundLabels.Length; ++i )
			{
				if ( String.Equals( text, RiftDebugGump.SoundLabels[i], StringComparison.OrdinalIgnoreCase )
					|| String.Equals( text, RiftDebugGump.SoundKinds[i], StringComparison.OrdinalIgnoreCase ) )
					return RiftDebugGump.SoundKinds[i];
			}
			return text.ToLowerInvariant();
		}

		private static RiftTheme FamilyTheme( string family )
		{
			if ( family == "malakor" ) return RiftTheme.Crypt;
			if ( family == "vexis" ) return RiftTheme.Shrine;
			if ( family == "kazar" ) return RiftTheme.Pyramid;
			if ( family == "ignis" ) return RiftTheme.LavaHoard;
			return RiftTheme.BrassCitadel;
		}

		private static string FamilyName( string family )
		{
			if ( family == "malakor" ) return "马拉科尔";
			if ( family == "vexis" ) return "维克西斯";
			if ( family == "kazar" ) return "卡扎尔";
			if ( family == "ignis" ) return "伊格尼斯";
			return "巴尔格拉斯";
		}

		private static void OnRiftStop( CommandEventArgs e )
		{
			PlayerMobile pm = e.Mobile as PlayerMobile;
			if ( pm == null )
				return;

			RiftExpeditionRun run = FindRunFor( pm );
			if ( run == null )
			{
				pm.SendMessage( 0x22, StringCatalog.ResolveByKey( pm.Account, "rift.cmd.no_run" ) );
				return;
			}
			pm.SendMessage( 0x59, StringCatalog.ResolveByKey( pm.Account, "rift.msg.run_ended" ) );
			run.EndRun( true );
		}

		private static void OnRiftObelisk( CommandEventArgs e )
		{
			Mobile m = e.Mobile;
			if ( m == null || m.Map == null )
				return;
			RiftObelisk obelisk = new RiftObelisk();
			obelisk.MoveToWorld( m.Location, m.Map );
			m.SendMessage( 0x59, StringCatalog.ResolveByKey( m.Account, "rift.cmd.obelisk_placed" ) );
		}
	}
}
