using System;
using System.Collections.Generic;
using Server;
using Server.Gumps;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Engines.RiftExpedition
{
	public sealed class RiftExpeditionEntryGump : Gump
	{
		private readonly PlayerMobile m_Player;

		public RiftExpeditionEntryGump( PlayerMobile player ) : base( 120, 90 )
		{
			m_Player = player;
			Closable = true;
			Disposable = true;
			Dragable = true;
			Resizable = false;

			AddPage( 0 );
			AddBackground( 0, 0, 440, 230, 9270 );
			AddAlphaRegion( 12, 12, 416, 206 );

			AddHtml( 24, 20, 392, 26, "<BASEFONT COLOR=#EDCF89><CENTER><BIG>" + StringCatalog.ResolveByKey( player.Account, "rift.gump.title" ) + "</BIG></CENTER></BASEFONT>", false, false );
			AddHtml( 24, 52, 392, 42, "<BASEFONT COLOR=#D2D8DC>" + StringCatalog.ResolveByKey( player.Account, "rift.gump.subtitle" ) + "</BASEFONT>", false, false );

			AddButton( 28, 108, 4005, 4007, 1, GumpButtonType.Reply, 0 );
			AddHtml( 66, 110, 345, 24, "<BASEFONT COLOR=#A8E6CF>" + StringCatalog.ResolveByKey( player.Account, "rift.gump.coop_open" ) + "</BASEFONT>", false, false );

			AddButton( 28, 144, 4005, 4007, 2, GumpButtonType.Reply, 0 );
			AddHtml( 66, 146, 345, 24, "<BASEFONT COLOR=#FFD180>" + StringCatalog.ResolveByKey( player.Account, "rift.gump.solo_trial" ) + "</BASEFONT>", false, false );

			AddButton( 170, 184, 4017, 4019, 0, GumpButtonType.Reply, 0 );
			AddHtml( 208, 186, 100, 22, "<BASEFONT COLOR=#CCCCCC>" + StringCatalog.ResolveByKey( player.Account, "rift.gump.cancel_btn" ) + "</BASEFONT>", false, false );
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( m_Player == null || m_Player.Deleted )
				return;

			if ( info.ButtonID == 1 )
				RiftExpeditionManager.StartRun( m_Player, false, null, 1 );
			else if ( info.ButtonID == 2 )
				RiftExpeditionManager.StartRun( m_Player, true, null, 1 );
		}
	}

	public sealed class RiftFogGateGump : Gump
	{
		private readonly PlayerMobile m_Viewer;
		private readonly RiftFogGate m_Gate;

		public RiftFogGateGump( PlayerMobile viewer, RiftExpeditionRun run, RiftFogGate gate ) : base( 150, 120 )
		{
			m_Viewer = viewer;
			m_Gate = gate;

			Closable = true;
			Disposable = true;
			Dragable = true;
			Resizable = false;

			int hp = run.Boss != null ? run.Boss.HpPercent : 100;
			string body = run.CanRequestJoin
				? StringCatalog.ResolveFormatByKey( viewer.Account, "rift.msg.foggate_open_hint", hp )
				: StringCatalog.ResolveFormatByKey( viewer.Account, "rift.msg.foggate_locked", hp );

			AddPage( 0 );
			AddBackground( 0, 0, 390, 210, 9270 );
			AddAlphaRegion( 12, 12, 366, 186 );

			AddHtml( 22, 18, 346, 26, "<BASEFONT COLOR=#EDCF89><CENTER>" + StringCatalog.ResolveByKey( viewer.Account, "rift.foggate.name" ) + "</CENTER></BASEFONT>", false, false );
			AddHtml( 22, 48, 346, 52, "<BASEFONT COLOR=#D2D8DC>" + body + "</BASEFONT>", false, false );

			int y = 108;
			if ( run.CanRequestJoin )
			{
				AddButton( 26, y, 4005, 4007, 2, GumpButtonType.Reply, 0 );
				AddHtml( 64, y + 2, 290, 22, "<BASEFONT COLOR=#A8E6CF>" + StringCatalog.ResolveByKey( viewer.Account, "rift.gump.request_join" ) + "</BASEFONT>", false, false );
				y += 30;
			}

			AddButton( 26, y, 4005, 4007, 1, GumpButtonType.Reply, 0 );
			AddHtml( 64, y + 2, 290, 22, "<BASEFONT COLOR=#FFD180>" + StringCatalog.ResolveByKey( viewer.Account, "rift.gump.cheer" ) + "</BASEFONT>", false, false );
			y += 30;

			AddButton( 26, y, 4005, 4007, 3, GumpButtonType.Reply, 0 );
			AddHtml( 64, y + 2, 290, 22, "<BASEFONT COLOR=#80D8FF>" + StringCatalog.ResolveByKey( viewer.Account, "rift.gump.warp_free" ) + "</BASEFONT>", false, false );
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( m_Viewer == null || m_Viewer.Deleted || m_Gate == null || m_Gate.Deleted )
				return;

			if ( info.ButtonID == 1 )
				RiftExpeditionManager.HandleClientAction( m_Viewer, RiftExpeditionPackets.ClientActionCheer, m_Gate.Serial );
			else if ( info.ButtonID == 2 )
				RiftExpeditionManager.HandleClientAction( m_Viewer, RiftExpeditionPackets.ClientActionRequestJoin, m_Gate.Serial );
			else if ( info.ButtonID == 3 )
				RiftExpeditionManager.HandleClientAction( m_Viewer, RiftExpeditionPackets.ClientActionWarpFreeSlice, m_Gate.Serial );
		}
	}

	public sealed class RiftJoinApprovalGump : Gump
	{
		private readonly PlayerMobile m_Leader;
		private readonly PlayerMobile m_Joiner;
		private readonly RiftExpeditionRun m_Run;

		public RiftJoinApprovalGump( PlayerMobile leader, PlayerMobile joiner, RiftExpeditionRun run ) : base( 160, 140 )
		{
			m_Leader = leader;
			m_Joiner = joiner;
			m_Run = run;

			Closable = true;
			Disposable = true;
			Dragable = true;
			Resizable = false;

			AddPage( 0 );
			AddBackground( 0, 0, 420, 185, 9270 );
			AddAlphaRegion( 12, 12, 396, 161 );

			AddHtml( 22, 18, 376, 24, "<BASEFONT COLOR=#EDCF89><CENTER>" + StringCatalog.ResolveByKey( leader.Account, "rift.gump.join_title" ) + "</CENTER></BASEFONT>", false, false );
			AddHtml( 22, 48, 376, 72, "<BASEFONT COLOR=#D2D8DC>" + StringCatalog.ResolveFormatByKey( leader.Account, "rift.gump.join_body", joiner.Name ) + "</BASEFONT>", false, false );

			AddButton( 42, 134, 4005, 4007, 1, GumpButtonType.Reply, 0 );
			AddHtml( 80, 136, 120, 22, "<BASEFONT COLOR=#A8E6CF>" + StringCatalog.ResolveByKey( leader.Account, "rift.gump.accept" ) + "</BASEFONT>", false, false );

			AddButton( 230, 134, 4017, 4019, 2, GumpButtonType.Reply, 0 );
			AddHtml( 268, 136, 120, 22, "<BASEFONT COLOR=#FF8A80>" + StringCatalog.ResolveByKey( leader.Account, "rift.gump.decline" ) + "</BASEFONT>", false, false );
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( m_Run == null || !m_Run.Active || m_Joiner == null || m_Joiner.Deleted )
				return;

			if ( info.ButtonID == 1 )
				m_Run.AcceptCoopJoin( m_Joiner );
			else
				m_Joiner.SendMessage( 0x22, StringCatalog.ResolveFormatByKey( m_Joiner.Account, "rift.msg.foggate_join_declined", m_Leader.Name ) );
		}
	}

	public sealed class RiftDebugGump : Gump
	{
		public static readonly string[] Families = new string[] { "balgrath", "malakor", "ignis", "vexis", "kazar" };
		public static readonly string[] FamilyLabels = new string[] { "熔岩", "死灵", "巨龙", "血魔", "奥术" };
		public static readonly string[] SoundKinds = new string[]
		{
			"entrance", "ambient", "voice", "cast", "impact", "phase", "phase2",
			"doom", "death", "shield", "enrage", "weak", "interrupt"
		};
		public static readonly string[] SoundLabels = new string[]
		{
			"入场", "环境", "叫声", "施法", "命中", "66%", "33%",
			"10%", "死亡", "破盾", "狂暴", "虚弱", "打断"
		};

		private readonly PlayerMobile m_Player;
		private readonly int m_Family;

		public RiftDebugGump( PlayerMobile player, int family ) : base( 40, 40 )
		{
			m_Player = player;
			m_Family = family < 0 || family >= Families.Length ? 0 : family;
			Closable = true;
			Disposable = true;
			Dragable = true;
			Resizable = false;

			AddPage( 0 );
			AddBackground( 0, 0, 640, 460, 9270 );
			AddAlphaRegion( 12, 12, 616, 436 );
			AddHtml( 24, 18, 590, 22, "<BASEFONT COLOR=#EDCF89><CENTER>裂隙调试 · 地城 / 首领 / 阶段 / 音效</CENTER></BASEFONT>", false, false );

			List<RiftSliceDefinition> slices = RiftSliceCatalog.Slices;
			for ( int i = 0; i < slices.Count && i < 8; ++i )
			{
				int y = 48 + i * 24;
				AddButton( 24, y, 4005, 4007, 10 + i, GumpButtonType.Reply, 0 );
				AddHtml( 58, y, 180, 20, "<BASEFONT COLOR=#E5D7B8>" + RiftSliceCatalog.LocalizeName( player.Account, slices[i] ) + "</BASEFONT>", false, false );
			}

			for ( int i = 0; i < Families.Length; ++i )
			{
				int x = 250 + ( i % 3 ) * 70;
				int y = 48 + ( i / 3 ) * 24;
				AddButton( x, y, 4005, 4007, 50 + i, GumpButtonType.Reply, 0 );
				string mark = i == m_Family ? "*" : "";
				AddHtml( x + 32, y, 40, 20, "<BASEFONT COLOR=#FFC66A>" + mark + FamilyLabels[i] + "</BASEFONT>", false, false );
			}

			AddButton( 250, 110, 4005, 4007, 80, GumpButtonType.Reply, 0 );
			AddHtml( 284, 110, 160, 20, "<BASEFONT COLOR=#A8E6CF>召唤所选首领</BASEFONT>", false, false );
			AddButton( 250, 134, 4005, 4007, 81, GumpButtonType.Reply, 0 );
			AddHtml( 284, 134, 160, 20, "<BASEFONT COLOR=#E5D7B8>传到首领旁</BASEFONT>", false, false );

			int[] phases = new int[] { 100, 66, 33, 10 };
			for ( int i = 0; i < phases.Length; ++i )
			{
				AddButton( 250 + i * 70, 168, 4005, 4007, 90 + i, GumpButtonType.Reply, 0 );
				AddHtml( 284 + i * 70, 168, 40, 20, "<BASEFONT COLOR=#FFC66A>" + phases[i] + "%</BASEFONT>", false, false );
			}

			AddButton( 250, 198, 4005, 4007, 70, GumpButtonType.Reply, 0 );
			AddHtml( 284, 198, 80, 20, "<BASEFONT COLOR=#E5D7B8>施法</BASEFONT>", false, false );
			AddButton( 360, 198, 4005, 4007, 71, GumpButtonType.Reply, 0 );
			AddHtml( 394, 198, 80, 20, "<BASEFONT COLOR=#E5D7B8>打断</BASEFONT>", false, false );
			AddButton( 470, 198, 4005, 4007, 72, GumpButtonType.Reply, 0 );
			AddHtml( 504, 198, 80, 20, "<BASEFONT COLOR=#E5D7B8>狂暴</BASEFONT>", false, false );

			AddHtml( 24, 250, 580, 20, "<BASEFONT COLOR=#EDCF89>播放 " + FamilyLabels[m_Family] + " 音效</BASEFONT>", false, false );
			for ( int i = 0; i < SoundKinds.Length; ++i )
			{
				int col = i % 7;
				int row = i / 7;
				int x = 24 + col * 86;
				int y = 276 + row * 28;
				AddButton( x, y, 4005, 4007, 200 + i, GumpButtonType.Reply, 0 );
				AddHtml( x + 32, y, 52, 20, "<BASEFONT COLOR=#E5D7B8>" + SoundLabels[i] + "</BASEFONT>", false, false );
			}

			AddHtml( 24, 400, 590, 40, "<BASEFONT COLOR=#B4C5C6>点地城名会结束当前远征、传到入口并开启该地城。召唤会生成所选首领。阶段按钮只改当前首领血量并播放对应提示。</BASEFONT>", false, false );
		}

		public override void OnResponse( NetState sender, RelayInfo info )
		{
			if ( !GameplayFeatures.CanUseRift( m_Player ) || m_Player.AccessLevel < AccessLevel.GameMaster || sender == null || sender.Mobile != m_Player )
				return;

			int id = info.ButtonID;
			if ( id == 0 )
				return;

			int family = m_Family;
			if ( id >= 50 && id < 50 + Families.Length )
			{
				m_Player.SendGump( new RiftDebugGump( m_Player, id - 50 ) );
				return;
			}

			if ( id >= 10 && id < 18 )
			{
				List<RiftSliceDefinition> slices = RiftSliceCatalog.Slices;
				int index = id - 10;
				if ( index >= 0 && index < slices.Count )
					RiftExpeditionManager.DebugEnterSlice( m_Player, slices[index].Id );
			}
			else if ( id == 80 )
				RiftExpeditionManager.DebugSpawnBoss( m_Player, Families[family] );
			else if ( id == 81 )
				RiftExpeditionManager.DebugGotoBoss( m_Player );
			else if ( id >= 90 && id <= 93 )
			{
				int[] phases = new int[] { 100, 66, 33, 10 };
				RiftExpeditionManager.DebugSetPhase( m_Player, phases[id - 90] );
			}
			else if ( id == 70 )
				RiftExpeditionManager.DebugBossAction( m_Player, "cast" );
			else if ( id == 71 )
				RiftExpeditionManager.DebugBossAction( m_Player, "interrupt" );
			else if ( id == 72 )
				RiftExpeditionManager.DebugBossAction( m_Player, "enrage" );
			else if ( id >= 200 && id < 200 + SoundKinds.Length )
				RiftExpeditionManager.DebugPlaySound( m_Player, Families[family], SoundKinds[id - 200] );

			m_Player.SendGump( new RiftDebugGump( m_Player, family ) );
		}
	}
}
