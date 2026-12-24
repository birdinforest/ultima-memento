using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;
using Server.Regions;

namespace Server.Engines.RiftExpedition
{
	public sealed class RiftBossArenaRegion : BaseRegion
	{
		private readonly RiftExpeditionRun m_Run;

		public RiftBossArenaRegion( RiftExpeditionRun run, Map map, Rectangle2D area )
			: base( "Rift Boss Arena #" + run.RunId, map, Region.DefaultPriority + 40, area )
		{
			m_Run = run;
		}

		private bool IsAllowed( Mobile m )
		{
			if ( m == null || m.Deleted )
				return true;
			if ( m.AccessLevel >= AccessLevel.GameMaster )
				return true;
			if ( m_Run == null || !m_Run.Active || !m_Run.IsFogGateLocked )
				return true;

			Mobile root = m;
			BaseCreature bc = m as BaseCreature;
			if ( bc != null )
			{
				if ( bc is RiftMonster && ( (RiftMonster)bc ).Run == m_Run )
					return true;
				if ( bc.Controlled && bc.ControlMaster != null )
					root = bc.ControlMaster;
				else
					return false; // Block dragged outside monsters from crossing Fog Gate
			}

			return m_Run.IsParticipant( root );
		}

		public override bool OnMoveInto( Mobile m, Direction d, Point3D newLocation, Point3D oldLocation )
		{
			if ( !IsAllowed( m ) )
			{
				if ( m is PlayerMobile )
					m.SendMessage( 0x22, StringCatalog.ResolveByKey( m.Account, "rift.msg.foggate_no_external" ) );
				return false;
			}
			return base.OnMoveInto( m, d, newLocation, oldLocation );
		}

		public override bool AllowHarmful( Mobile from, Mobile target )
		{
			if ( m_Run != null && m_Run.Active && m_Run.IsFogGateLocked )
			{
				if ( !IsAllowed( from ) || !IsAllowed( target ) )
				{
					if ( from is PlayerMobile )
						from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "rift.msg.foggate_no_external" ) );
					return false;
				}
			}
			return base.AllowHarmful( from, target );
		}

		public override bool AllowBeneficial( Mobile from, Mobile target )
		{
			if ( m_Run != null && m_Run.Active && m_Run.IsFogGateLocked )
			{
				if ( !IsAllowed( from ) )
				{
					if ( from is PlayerMobile )
						from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "rift.msg.foggate_no_external" ) );
					return false;
				}
			}
			return base.AllowBeneficial( from, target );
		}
	}

	public sealed class RiftFogGate : Item
	{
		private RiftExpeditionRun m_Run;
		private Point3D m_EndpointA;
		private Point3D m_EndpointB;

		public RiftExpeditionRun Run { get { return m_Run; } }
		public Point3D EndpointA { get { return m_EndpointA; } }
		public Point3D EndpointB { get { return m_EndpointB; } }

		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return "rift.foggate.name"; } }

		public RiftFogGate( RiftExpeditionRun run, Point3D a, Point3D b ) : base( 0x1FD4 )
		{
			m_Run = run;
			m_EndpointA = a;
			m_EndpointB = b;
			Movable = false;
			Hue = 0x497;
			Light = LightType.Circle225;
			Name = "Rune Fog Gate";
		}

		public RiftFogGate( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			PlayerMobile pm = from as PlayerMobile;
			if ( !GameplayFeatures.CanUseRift( pm ) || m_Run == null || !m_Run.Active )
				return;

			if ( !pm.InRange( GetWorldLocation(), 8 ) )
			{
				pm.SendLocalizedMessage( 500446 );
				return;
			}

			int hp = m_Run.Boss != null ? m_Run.Boss.HpPercent : 100;
			if ( m_Run.IsParticipant( pm ) )
			{
				pm.SendMessage( 0x59, StringCatalog.ResolveFormatByKey( pm.Account, "rift.msg.foggate_open_hint", hp ) );
				return;
			}

			pm.CloseGump( typeof( RiftFogGateGump ) );
			pm.SendGump( new RiftFogGateGump( pm, m_Run, this ) );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	public sealed class RiftPersonalLootBeacon : Item
	{
		private Mobile m_Owner;
		private RiftLootRarity m_Rarity;
		private string m_DisplayLabel;
		private int m_Depth;
		private int m_BonusPct;
		private bool m_Claimed;

		public Mobile Owner { get { return m_Owner; } }
		public RiftLootRarity Rarity { get { return m_Rarity; } }
		public string DisplayLabel { get { return m_DisplayLabel; } }

		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return "rift.loot.beacon_name"; } }

		public RiftPersonalLootBeacon( Mobile owner, RiftLootRarity rarity, string displayLabel, int depth, int bonusPct )
			: base( rarity == RiftLootRarity.Relic ? 0x13B9 : ( rarity == RiftLootRarity.Epic ? 0x0E76 : 0x1F14 ) )
		{
			m_Owner = owner;
			m_Rarity = rarity;
			m_DisplayLabel = displayLabel;
			m_Depth = depth;
			m_BonusPct = bonusPct;
			Movable = false;
			Hue = rarity == RiftLootRarity.Relic ? 0x0489 : ( rarity == RiftLootRarity.Epic ? 0x0497 : 0x0481 );
			Light = LightType.Circle150;
			Name = displayLabel;
		}

		public RiftPersonalLootBeacon( Serial serial ) : base( serial )
		{
		}

		public void NotifyOwnerBeam( bool active )
		{
			if ( m_Owner != null && !m_Owner.Deleted )
				RiftExpeditionPackets.SendLootBeam( m_Owner, active, Serial, m_Rarity, Location, m_DisplayLabel );
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( Deleted || m_Claimed || from == null )
				return;

			if ( from != m_Owner && from.AccessLevel < AccessLevel.GameMaster )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "rift.msg.loot_not_yours" ) );
				return;
			}

			if ( !from.InRange( GetWorldLocation(), 4 ) )
			{
				from.SendLocalizedMessage( 500446 );
				return;
			}

			m_Claimed = true;
			NotifyOwnerBeam( false );

			int goldAmt = ( 1200 + m_Depth * 900 ) * ( 100 + m_BonusPct ) / 100;
			if ( from.Backpack != null )
			{
				from.AddToBackpack( new Gold( goldAmt ) );
				if ( m_Rarity == RiftLootRarity.Relic )
				{
					Item arty = Loot.RandomArty();
					if ( arty != null )
						from.AddToBackpack( arty );
				}
				else
				{
					Item gem = Loot.RandomGem();
					if ( gem != null )
					{
						gem.Amount = 3 + m_Depth * 2;
						from.AddToBackpack( gem );
					}
				}
			}

			from.PlaySound( 0x2E6 );
			from.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( from.Account, "rift.msg.loot_claimed", m_DisplayLabel + " (+" + goldAmt + " gp)" ) );
			Delete();
		}

		public override void OnDelete()
		{
			NotifyOwnerBeam( false );
			base.OnDelete();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	public sealed class RiftChoicePortal : Item
	{
		private RiftExpeditionRun m_Run;
		private bool m_IsWager;

		public bool IsWager { get { return m_IsWager; } }
		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return m_IsWager ? "rift.portal.wager_name" : "rift.portal.safe_name"; } }

		public RiftChoicePortal( RiftExpeditionRun run, bool isWager ) : base( 0x1FD4 )
		{
			m_Run = run;
			m_IsWager = isWager;
			Movable = false;
			Light = LightType.Circle300;
			Hue = isWager ? 0x497 : 0x481;
			Name = isWager ? "Abyssal Wager Rift" : "Safe Extraction Rift";
		}

		public RiftChoicePortal( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			UsePortal( from );
		}

		public override bool OnMoveOver( Mobile m )
		{
			UsePortal( m );
			return true;
		}

		private void UsePortal( Mobile from )
		{
			PlayerMobile pm = from as PlayerMobile;
			if ( !GameplayFeatures.CanUseRift( pm ) || m_Run == null || !m_Run.Active )
				return;

			if ( !m_Run.IsParticipant( pm ) )
			{
				pm.SendMessage( 0x22, StringCatalog.ResolveByKey( pm.Account, "rift.msg.portal_not_yours" ) );
				return;
			}

			if ( m_IsWager )
				m_Run.DescendWager( pm );
			else
				m_Run.ExtractSafely( pm );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	public sealed class RiftRuneSeal : Item
	{
		private RiftExpeditionRun m_Run;
		private bool m_Unsealed;

		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return "rift.rune.name"; } }

		public RiftRuneSeal( RiftExpeditionRun run ) : base( 0x1F18 )
		{
			m_Run = run;
			Movable = false;
			Hue = 0x0489;
			Light = LightType.Circle150;
			Name = "Sealed Expedition Rune";
		}

		public RiftRuneSeal( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( Deleted || m_Unsealed || from == null || m_Run == null || !m_Run.Active )
				return;

			if ( !m_Run.IsParticipant( from ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "rift.msg.shrine_not_yours" ) );
				return;
			}

			if ( !from.InRange( GetWorldLocation(), 3 ) )
			{
				from.SendLocalizedMessage( 500446 );
				return;
			}

			m_Unsealed = true;
			Effects.SendLocationParticles( EffectItem.Create( Location, Map, EffectItem.DefaultDuration ), 0x373A, 10, 20, 0x489, 0, 5018, 0 );
			Effects.PlaySound( Location, Map, 0x1F5 );
			m_Run.OnRuneUnsealed( from );
			Delete();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	public sealed class RiftSecretClue : Item
	{
		private RiftExpeditionRun m_Run;
		private bool m_Used;

		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return "rift.clue.name"; } }

		public RiftSecretClue( RiftExpeditionRun run ) : base( 0x14F0 )
		{
			m_Run = run;
			Movable = false;
			Hue = 0x0481;
			Light = LightType.Circle150;
			Name = "Cryptic Expedition Scroll";
		}

		public RiftSecretClue( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( Deleted || m_Used || from == null || m_Run == null || !m_Run.Active )
				return;

			if ( !m_Run.IsParticipant( from ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "rift.msg.shrine_not_yours" ) );
				return;
			}

			if ( !from.InRange( GetWorldLocation(), 3 ) )
			{
				from.SendLocalizedMessage( 500446 );
				return;
			}

			m_Used = true;
			from.PlaySound( 0x249 );
			m_Run.OnSecretClueFound( from );
			Delete();
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	public sealed class RiftShrine : Item
	{
		private RiftExpeditionRun m_Run;
		private string m_Kind;
		private bool m_Used;

		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return "rift.shrine.name"; } }

		public RiftShrine( RiftExpeditionRun run, string kind ) : base( 0x1183 )
		{
			m_Run = run;
			m_Kind = kind;
			Movable = false;
			Hue = 0x0489;
			Light = LightType.Circle225;
			Name = kind + " Shrine";
		}

		public RiftShrine( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( Deleted || from == null || m_Run == null || !m_Run.Active )
				return;

			if ( !m_Run.IsParticipant( from ) )
			{
				from.SendMessage( 0x22, StringCatalog.ResolveByKey( from.Account, "rift.msg.shrine_not_yours" ) );
				return;
			}

			if ( m_Used )
			{
				from.SendMessage( 0x3B2, StringCatalog.ResolveByKey( from.Account, "rift.msg.shrine_already_used" ) );
				return;
			}

			if ( !from.InRange( GetWorldLocation(), 3 ) )
			{
				from.SendLocalizedMessage( 500446 );
				return;
			}

			m_Used = true;
			Hue = 0x3B2;
			from.Hits = from.HitsMax;
			from.Mana = from.ManaMax;
			from.Stam = from.StamMax;
			from.FixedParticles( 0x376A, 9, 32, 5030, 0x489, 0, EffectLayer.Waist );
			from.PlaySound( 0x202 );
			from.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( from.Account, "rift.msg.shrine_used", m_Kind ) );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	public sealed class RiftObelisk : Item
	{
		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return "rift.obelisk.name"; } }

		[Constructable]
		public RiftObelisk() : base( 0x1184 )
		{
			Movable = false;
			Hue = 0x497;
			Light = LightType.Circle300;
			Name = "Rift Expedition Obelisk";
		}

		public RiftObelisk( Serial serial ) : base( serial )
		{
		}

		public override void AddNameProperties( ObjectPropertyList list )
		{
			base.AddNameProperties( list );
			if ( GameplayFeatures.RiftExpedition && BuildingPropertyListLocale != null )
				AddLocalizedProperty( list, "rift.obelisk.hint" );
		}

		public override void OnDoubleClick( Mobile from )
		{
			PlayerMobile pm = from as PlayerMobile;
			if ( !GameplayFeatures.CanUseRift( pm ) )
				return;

			if ( !pm.InRange( GetWorldLocation(), 4 ) )
			{
				pm.SendLocalizedMessage( 500446 );
				return;
			}

			pm.CloseGump( typeof( RiftExpeditionEntryGump ) );
			pm.SendGump( new RiftExpeditionEntryGump( pm ) );
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int)0 );
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
		}
	}
}
