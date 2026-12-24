using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Engines.RiftExpedition
{
	public class RiftMonster : BaseCreature
	{
		private RiftExpeditionRun m_Run;
		private RiftRank m_Rank;
		private RiftTraitFlags m_Traits;
		private Mobile m_PrimaryOwner;
		private RiftMonster m_SoulLinkPartner;
		private Point3D m_TerrainAnchor;
		private bool m_SpellEaterReady;
		private DateTime m_NextSpellEaterUtc;
		private DateTime m_NextTraitPulseUtc;
		private bool m_Enraged;
		private readonly HashSet<Mobile> m_GoodwillAwarded = new HashSet<Mobile>();

		public RiftExpeditionRun Run { get { return m_Run; } }
		public RiftRank Rank { get { return m_Rank; } }
		public RiftTraitFlags RiftTraits { get { return m_Traits; } }
		public Mobile PrimaryOwner { get { return m_PrimaryOwner; } set { m_PrimaryOwner = value; } }
		public RiftMonster SoulLinkPartner { get { return m_SoulLinkPartner; } set { m_SoulLinkPartner = value; } }
		public Point3D TerrainAnchor { get { return m_TerrainAnchor; } set { m_TerrainAnchor = value; } }
		public bool SpellEaterShieldActive { get { return m_SpellEaterReady && ( m_Traits & RiftTraitFlags.SpellEater ) != 0; } }

		protected void PlayFamilyCue( string kind, int fallback )
		{
			if ( Deleted || Map == null || Map == Map.Internal )
				return;
			RiftTheme theme = m_Run != null && m_Run.CurrentSlice != null ? m_Run.CurrentSlice.Theme : RiftTheme.LavaHoard;
			Effects.PlaySound( Location, Map, RiftSliceCatalog.BossSound( theme, Name, kind, fallback ) );
		}

		public override bool Unprovokable { get { return ( m_Traits & RiftTraitFlags.IronWilled ) != 0 || base.Unprovokable; } }
		public override bool DeleteCorpseOnDeath { get { return false; } }

		public RiftMonster( RiftExpeditionRun run, RiftRank rank, RiftTraitFlags traits, int body, int hue, string name, int baseHits, int dmgMin, int dmgMax )
			: base( AIType.AI_Mage, FightMode.Closest, 10, 1, 0.2, 0.4 )
		{
			m_Run = run;
			m_Rank = rank;
			m_Traits = traits;
			m_PrimaryOwner = run != null ? run.Leader : null;
			m_TerrainAnchor = run != null ? run.CurrentSlice.TerrainAnchor : Point3D.Zero;
			m_SpellEaterReady = ( traits & RiftTraitFlags.SpellEater ) != 0;
			m_NextSpellEaterUtc = DateTime.UtcNow;
			m_NextTraitPulseUtc = DateTime.UtcNow.AddSeconds( 2 );

			Name = name;
			Body = body;
			Hue = hue;
			BaseSoundID = 0x165;

			double depthScale = run != null ? ( 1.0 + ( run.Depth - 1 ) * 0.40 ) : 1.0;
			int scaledHits = Math.Max( 120, (int)( baseHits * depthScale ) );
			SetStr( (int)( 180 * depthScale ), (int)( 240 * depthScale ) );
			SetDex( 95, 130 );
			SetInt( (int)( 160 * depthScale ), (int)( 220 * depthScale ) );
			SetHits( scaledHits );
			SetDamage( (int)( dmgMin * depthScale ), (int)( dmgMax * depthScale ) );

			SetDamageType( ResistanceType.Physical, 50 );
			SetDamageType( ResistanceType.Fire, 25 );
			SetDamageType( ResistanceType.Cold, 25 );

			SetResistance( ResistanceType.Physical, 40, 55 );
			SetResistance( ResistanceType.Fire, 35, 50 );
			SetResistance( ResistanceType.Cold, 35, 50 );
			SetResistance( ResistanceType.Poison, 35, 50 );
			SetResistance( ResistanceType.Energy, 35, 50 );

			SetSkill( SkillName.Psychology, 85.0, 105.0 );
			SetSkill( SkillName.Magery, 85.0, 105.0 );
			SetSkill( SkillName.MagicResist, 80.0, 100.0 );
			SetSkill( SkillName.Tactics, 85.0, 105.0 );
			SetSkill( SkillName.FistFighting, 85.0, 105.0 );

			Fame = rank == RiftRank.Boss ? 24000 : ( rank == RiftRank.Rare ? 12000 : 6000 );
			Karma = -Fame;
			VirtualArmor = rank == RiftRank.Boss ? 64 : 46;
		}

		public RiftMonster( Serial serial ) : base( serial )
		{
		}

		protected bool IsAuthorizedParticipant( Mobile m )
		{
			if ( m == null || m.Deleted )
				return false;
			Mobile root = m;
			BaseCreature bc = m as BaseCreature;
			if ( bc != null && bc.Controlled && bc.ControlMaster != null )
				root = bc.ControlMaster;

			if ( m_Run != null )
				return m_Run.IsParticipant( root );
			return m_PrimaryOwner == null || m_PrimaryOwner == root;
		}

		public bool IsTerrainAnchored()
		{
			return ( m_Traits & RiftTraitFlags.TerrainBound ) != 0
				&& m_TerrainAnchor != Point3D.Zero
				&& Map != null
				&& Utility.InRange( Location, m_TerrainAnchor, 5 );
		}

		public override bool CanBeHarmful( Mobile target, bool message, bool ignoreOurBlessedness )
		{
			// Rift mobs only aggressively engage their run participants unless provoked by an outsider allowed to assist.
			if ( target != null && m_Run != null && target is PlayerMobile && !m_Run.IsParticipant( target ) )
				return false;
			return base.CanBeHarmful( target, message, ignoreOurBlessedness );
		}

		public override void AlterMeleeDamageFrom( Mobile from, ref int damage )
		{
			base.AlterMeleeDamageFrom( from, ref damage );
			ApplyRiftIncomingModifiers( from, false, ref damage );
		}

		public override void AlterSpellDamageFrom( Mobile from, ref int damage )
		{
			base.AlterSpellDamageFrom( from, ref damage );
			ApplyRiftIncomingModifiers( from, true, ref damage );
		}

		protected virtual void ApplyRiftIncomingModifiers( Mobile from, bool isSpell, ref int damage )
		{
			if ( from == null || damage <= 0 )
				return;

			Mobile actor = from;
			BaseCreature pet = from as BaseCreature;
			if ( pet != null && pet.Controlled && pet.ControlMaster != null )
				actor = pet.ControlMaster;

			// Anti-KS / Solo-Trial ownership protection on open-corridor elites
			if ( actor is PlayerMobile && !IsAuthorizedParticipant( actor ) )
			{
				int hpPct = HitsMax > 0 ? ( Hits * 100 ) / HitsMax : 100;
				bool soloLocked = m_Run != null && m_Run.SoloTrialLocked;
				bool ownerInDanger = m_PrimaryOwner != null && !m_PrimaryOwner.Deleted && m_PrimaryOwner.Alive
					&& m_PrimaryOwner.HitsMax > 0 && ( m_PrimaryOwner.Hits * 100 ) / m_PrimaryOwner.HitsMax < 30;

				if ( soloLocked || ( hpPct < 65 && !ownerInDanger ) )
				{
					damage = 0;
					actor.SendMessage( 0x22, StringCatalog.ResolveByKey( actor.Account, "rift.msg.owner_locked_ks" ) );
					return;
				}

				if ( ownerInDanger && !m_GoodwillAwarded.Contains( actor ) )
				{
					m_GoodwillAwarded.Add( actor );
					actor.SendMessage( 0x59, StringCatalog.ResolveByKey( actor.Account, "rift.msg.goodwill_rescue" ) );
					if ( actor.Backpack != null )
						actor.AddToBackpack( new Gold( 500 ) );
				}
			}

			// Spell-Eater trait: absorbs spell into shield; broken by melee
			if ( ( m_Traits & RiftTraitFlags.SpellEater ) != 0 )
			{
				if ( isSpell && m_SpellEaterReady && damage >= 18 )
				{
					damage = 1;
					Hits = Math.Min( HitsMax, Hits + 35 );
					FixedParticles( 0x375A, 10, 15, 5037, 0x497, 0, EffectLayer.Waist );
					if ( actor is PlayerMobile )
						actor.SendMessage( 0x35, StringCatalog.ResolveFormatByKey( actor.Account, "rift.msg.spell_eater_absorb", Name ) );
				}
				else if ( !isSpell && m_SpellEaterReady )
				{
					m_SpellEaterReady = false;
					m_NextSpellEaterUtc = DateTime.UtcNow.AddSeconds( 14 );
					FixedParticles( 0x374A, 10, 15, 5021, 0x489, 0, EffectLayer.Waist );
					PlayFamilyCue( "shield", 0x299 );
					if ( actor is PlayerMobile )
						actor.SendMessage( 0x44, StringCatalog.ResolveFormatByKey( actor.Account, "rift.msg.spell_eater_broken", Name ) );
				}
			}

			// Terrain-Bound trait: 40% damage reduction while anchored to lava/shrine
			if ( IsTerrainAnchored() )
			{
				damage = Math.Max( 1, (int)( damage * 0.60 ) );
			}

			// Silver Resonance mutation bonus
			if ( m_Run != null && ( m_Run.Mutations & RiftMutationFlags.SilverResonance ) != 0 && !isSpell )
			{
				BaseWeapon wep = from.Weapon as BaseWeapon;
				if ( wep != null && ( wep.Slayer == SlayerName.Silver || wep.Slayer != SlayerName.None ) )
					damage = (int)( damage * 1.40 );
			}

			// Enrage if Soul-Linked partner died
			if ( m_Enraged )
				damage = (int)( damage * 1.15 );

			// Soul-Linked shared damage split
			if ( ( m_Traits & RiftTraitFlags.SoulLinked ) != 0 && m_SoulLinkPartner != null && !m_SoulLinkPartner.Deleted && m_SoulLinkPartner.Alive && damage > 4 )
			{
				int shared = damage / 3;
				damage -= shared;
				m_SoulLinkPartner.Hits = Math.Max( 1, m_SoulLinkPartner.Hits - shared );
			}
		}

		public override void OnThink()
		{
			base.OnThink();
			if ( Deleted || !Alive || Map == null || Map == Map.Internal )
				return;

			DateTime now = DateTime.UtcNow;
			if ( ( m_Traits & RiftTraitFlags.SpellEater ) != 0 && !m_SpellEaterReady && now >= m_NextSpellEaterUtc )
				m_SpellEaterReady = true;

			if ( now < m_NextTraitPulseUtc )
				return;
			m_NextTraitPulseUtc = now.AddSeconds( 2.8 );

			if ( ( m_Traits & RiftTraitFlags.SoulLinked ) != 0 && m_SoulLinkPartner != null )
			{
				if ( m_SoulLinkPartner.Deleted || !m_SoulLinkPartner.Alive )
				{
					if ( !m_Enraged )
					{
						m_Enraged = true;
						DamageMin += 6;
						DamageMax += 8;
						Hue = 0x21;
						PlayFamilyCue( "enrage", 0x572 );
					}
				}
				else if ( m_SoulLinkPartner.Map == Map )
				{
					RiftExpeditionPackets.BroadcastWorldTether( Map, Location, m_SoulLinkPartner.Location, RiftTetherKind.SoulLink, 2600, String.Empty );
				}
			}

			if ( IsTerrainAnchored() )
			{
				Hits = Math.Min( HitsMax, Hits + Math.Max( 12, HitsMax / 50 ) );
				RiftTheme theme = Run != null && Run.CurrentSlice != null ? Run.CurrentSlice.Theme : RiftTheme.LavaHoard;
				RiftExpeditionPackets.BroadcastWorldTether( Map, m_TerrainAnchor, Location, RiftSliceCatalog.AnchorTether( theme, Name ), 2600, String.Empty );
			}

			if ( ( m_Traits & RiftTraitFlags.Banishing ) != 0 && Combatant != null )
			{
				IPooledEnumerable eable = GetMobilesInRange( 6 );
				foreach ( Mobile m in eable )
				{
					BaseCreature bc = m as BaseCreature;
					if ( bc != null && bc.Summoned && bc.Alive )
					{
						RiftExpeditionPackets.BroadcastWorldTether( Map, Location, bc.Location, RiftTetherKind.DispelBeam, 1200, String.Empty );
						bc.Damage( Math.Max( 25, bc.HitsMax / 3 ), this );
						break;
					}
				}
				eable.Free();
			}

			BroadcastTraitsNearby();
		}

		public void BroadcastTraitsNearby()
		{
			if ( Deleted || Map == null || Map == Map.Internal )
				return;

			Serial ownerSer = m_PrimaryOwner != null ? m_PrimaryOwner.Serial : Serial.Zero;
			IPooledEnumerable eable = Map.GetClientsInRange( Location, 20 );
			foreach ( NetState ns in eable )
			{
				PlayerMobile pm = ns != null ? ns.Mobile as PlayerMobile : null;
				if ( pm == null || pm.Deleted )
					continue;
				bool lockedOther = !IsAuthorizedParticipant( pm );
				RiftExpeditionPackets.SendEntityTraits( pm, Serial, m_Rank, m_Traits, ownerSer, lockedOther, Name );
			}
			eable.Free();
		}

		public override void OnDeath( Container c )
		{
			base.OnDeath( c );

			if ( m_Run != null )
			{
				m_Run.OnMonsterSlain( this );

				if ( m_Rank != RiftRank.Boss && ( m_Run.Mutations & RiftMutationFlags.RestlessDead ) != 0 && Map != null && Map != Map.Internal )
				{
					RiftRestlessCorpse marker = new RiftRestlessCorpse( m_Run, Location, Map );
					marker.MoveToWorld( Location, Map );
					m_Run.TrackTransientItem( marker );
				}
			}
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
			// Runtime-only expedition entity; clean up automatically after server restart.
			Timer.DelayCall( TimeSpan.Zero, new TimerCallback( Delete ) );
		}
	}

	public sealed class RiftBoss : RiftMonster
	{
		private RiftBossWeakness m_AllWeaknesses;
		private RiftBossWeakness m_UnlockedWeaknesses;
		private DateTime m_CombatStartedUtc;
		private DateTime m_LastDamagedUtc;
		private DateTime m_CastEndsUtc;
		private int m_CastTotalMs;
		private string m_CastName;
		private Point3D m_CastTarget;
		private DateTime m_NextCastAllowedUtc;
		private DateTime m_VulnerableUntilUtc;
		private DateTime m_NextHudSyncUtc;
		private DateTime m_NextAmbientSoundUtc;
		private byte m_PhaseMark;
		private bool m_AnchoredHintSent;

		public RiftBossWeakness AllWeaknesses { get { return m_AllWeaknesses; } }
		public RiftBossWeakness UnlockedWeaknesses { get { return m_UnlockedWeaknesses; } }
		public DateTime CombatStartedUtc { get { return m_CombatStartedUtc; } }
		public DateTime LastDamagedUtc { get { return m_LastDamagedUtc; } }
		public bool IsCasting { get { return m_CastTotalMs > 0 && DateTime.UtcNow < m_CastEndsUtc; } }

		public int HpPercent
		{
			get { return HitsMax > 0 ? Math.Max( 0, Math.Min( 100, ( Hits * 100 ) / HitsMax ) ) : 0; }
		}

		public RiftBoss(
			RiftExpeditionRun run,
			int body,
			int hue,
			string title,
			RiftTraitFlags traits,
			RiftBossWeakness weaknesses )
			: base( run, RiftRank.Boss, traits, body, hue, title, 1800, 18, 28 )
		{
			m_AllWeaknesses = weaknesses;
			m_UnlockedWeaknesses = RiftBossWeakness.None;
			m_CombatStartedUtc = DateTime.MinValue;
			m_LastDamagedUtc = DateTime.UtcNow;
			m_NextCastAllowedUtc = DateTime.UtcNow.AddSeconds( 6 );
			m_NextHudSyncUtc = DateTime.UtcNow;
			m_CastName = String.Empty;
			m_NextAmbientSoundUtc = DateTime.UtcNow.AddSeconds( 2 );
			BaseSoundID = FamilySound( "voice", BaseSoundID );
		}

		public RiftBoss( Serial serial ) : base( serial )
		{
		}

		public void UnlockWeakness( RiftBossWeakness w, bool announce )
		{
			RiftBossWeakness newly = ( w & m_AllWeaknesses ) & ~m_UnlockedWeaknesses;
			if ( newly == RiftBossWeakness.None )
				return;

			m_UnlockedWeaknesses |= newly;
			if ( announce && Run != null )
			{
				RiftBossWeakness found = newly;
				Run.NotifyEach( 0x35, "rift.msg.boss_weakness_unlocked", delegate( PlayerMobile who )
				{
					return new object[] { RiftSliceCatalog.FormatWeakness( who.Account, found ) };
				} );
			}
			if ( announce && ( newly & ~RiftBossWeakness.InterruptibleCast ) != RiftBossWeakness.None )
				PlayFamilyCue( "weak", 0x1F9 );
			SyncBossHud();
		}

		public void ScaleForAdditionalPlayer()
		{
			int addMax = (int)( HitsMax * 0.55 );
			int cur = Hits;
			HitsMaxSeed = HitsMax + addMax;
			Hits = Math.Min( HitsMax, cur + addMax );
			SyncBossHud();
		}

		protected override void ApplyRiftIncomingModifiers( Mobile from, bool isSpell, ref int damage )
		{
			base.ApplyRiftIncomingModifiers( from, isSpell, ref damage );
			if ( damage <= 0 )
				return;

			if ( m_CombatStartedUtc == DateTime.MinValue )
				m_CombatStartedUtc = DateTime.UtcNow;
			m_LastDamagedUtc = DateTime.UtcNow;

			// Pull-from-anchor unlock detection
			if ( ( m_AllWeaknesses & RiftBossWeakness.PullFromAnchor ) != 0 && !IsTerrainAnchored() )
			{
				UnlockWeakness( RiftBossWeakness.PullFromAnchor, true );
				damage = (int)( damage * 1.25 );
			}
			else if ( IsTerrainAnchored() && !m_AnchoredHintSent && Run != null )
			{
				m_AnchoredHintSent = true;
				Run.NotifyParticipants( 0x26, "rift.msg.boss_lava_siphon", Name );
			}

			// Silver weakness detection
			if ( !isSpell && ( m_AllWeaknesses & RiftBossWeakness.SilverBane ) != 0 && from != null )
			{
				BaseWeapon wep = from.Weapon as BaseWeapon;
				if ( wep != null && ( wep.Slayer == SlayerName.Silver || wep.Slayer == SlayerName.Exorcism ) )
				{
					UnlockWeakness( RiftBossWeakness.SilverBane, true );
					damage = (int)( damage * 1.45 );
				}
			}

			// Interruptible cast counterplay
			if ( IsCasting && damage >= 28 )
			{
				m_CastTotalMs = 0;
				m_CastName = String.Empty;
				m_VulnerableUntilUtc = DateTime.UtcNow.AddSeconds( 5 );
				PlayFamilyCue( "interrupt", 0x20A );
				PlayFamilyCue( "weak", 0x1F9 );
				UnlockWeakness( RiftBossWeakness.InterruptibleCast, true );
				if ( Run != null )
					Run.NotifyParticipants( 0x44, "rift.msg.boss_interrupted", Name );
				FixedParticles( 0x376A, 10, 15, 5042, 0x35, 0, EffectLayer.Head );
				SyncBossHud();
			}

			if ( DateTime.UtcNow < m_VulnerableUntilUtc )
				damage = (int)( damage * 1.50 );
		}

		public override void OnThink()
		{
			base.OnThink();
			if ( Deleted || !Alive || Map == null || Map == Map.Internal )
				return;

			DateTime now = DateTime.UtcNow;

			// Keep unengaged Boss anchored inside its Boss Arena so it cannot drift off-slice
			if ( Combatant == null && Home != Point3D.Zero && Run != null && Run.CurrentSlice != null && !Run.CurrentSlice.BossArena.Contains( Location ) )
			{
				MoveToWorld( Home, Map );
			}

			// Idle 90s reset protection so arena never deadlocks
			if ( m_CombatStartedUtc != DateTime.MinValue && ( now - m_LastDamagedUtc ).TotalSeconds > 90 && Combatant == null )
			{
				Hits = HitsMax;
				m_CombatStartedUtc = DateTime.MinValue;
				m_CastTotalMs = 0;
				if ( Run != null )
					Run.SyncFogGate();
			}

			// Resolve finishing boss telegraph cast
			if ( m_CastTotalMs > 0 && now >= m_CastEndsUtc )
			{
				FinishBossCast();
			}
			else if ( m_CastTotalMs == 0 && Combatant != null && now >= m_NextCastAllowedUtc )
			{
				BeginBossCast( Combatant.Location );
			}

			PlayPhaseCue( HpPercent );

			if ( now >= m_NextAmbientSoundUtc )
			{
				m_NextAmbientSoundUtc = now.AddSeconds( 9 );
				Effects.PlaySound( Location, Map, FamilySound( "ambient", BaseSoundID ) );
			}

			if ( now >= m_NextHudSyncUtc )
			{
				m_NextHudSyncUtc = now.AddMilliseconds( 500 );
				SyncBossHud();
				if ( Run != null )
					Run.SyncFogGate();
			}
		}

		private void BeginBossCast( Point3D target )
		{
			m_CastTotalMs = 1800;
			m_CastEndsUtc = DateTime.UtcNow.AddMilliseconds( m_CastTotalMs );
			m_NextCastAllowedUtc = DateTime.UtcNow.AddSeconds( 11 );
			m_CastTarget = target;
			m_CastName = PickCastToken();
			Effects.PlaySound( Location, Map, FamilySound( "cast", 0x1D6 ) );

			RiftTelegraphKind kind = RiftSliceCatalog.TelegraphForCast( m_CastName );
			RiftExpeditionPackets.BroadcastWorldTelegraph(
				Map, target, kind, 3, (ushort)m_CastTotalMs, String.Empty );
			if ( kind == RiftTelegraphKind.BreathFan )
				RiftExpeditionPackets.BroadcastWorldTether( Map, Location, target, RiftTetherKind.BreathAim, (ushort)m_CastTotalMs, String.Empty );
			SyncBossHud();
		}

		private void PlayPhaseCue( int hp )
		{
			if ( hp <= 0 || Deleted )
				return;

			if ( hp > 66 )
				m_PhaseMark = 0;
			else if ( m_PhaseMark < 1 )
			{
				m_PhaseMark = 1;
				Effects.PlaySound( Location, Map, FamilySound( "phase", 0x1D6 ) );
			}

			if ( hp > 33 )
			{
				if ( m_PhaseMark > 1 )
					m_PhaseMark = 1;
			}
			else if ( m_PhaseMark < 2 )
			{
				m_PhaseMark = 2;
				Effects.PlaySound( Location, Map, FamilySound( "phase2", 0x1D6 ) );
				TriggerBerserk();
			}

			if ( hp > 10 )
			{
				if ( m_PhaseMark > 2 )
					m_PhaseMark = 2;
			}
			else if ( m_PhaseMark < 3 )
			{
				m_PhaseMark = 3;
				Effects.PlaySound( Location, Map, FamilySound( "doom", 0x1D6 ) );
			}
		}

		public void PlayEntrance()
		{
			PlayDebugCue( "entrance", 0x1FE );
		}

		public void PlayDebugCue( string kind, int fallback )
		{
			if ( Deleted || Map == null || Map == Map.Internal )
				return;
			Effects.PlaySound( Location, Map, FamilySound( kind, fallback ) );
		}

		public void DebugSetPhase( int pct )
		{
			if ( Deleted || !Alive || HitsMax <= 0 )
				return;
			pct = Math.Max( 1, Math.Min( 100, pct ) );
			Hits = Math.Max( 1, HitsMax * pct / 100 );
			if ( pct > 66 )
				m_PhaseMark = 0;
			else if ( pct > 33 )
			{
				m_PhaseMark = 1;
				Effects.PlaySound( Location, Map, FamilySound( "phase", 0x1D6 ) );
			}
			else if ( pct > 10 )
			{
				m_PhaseMark = 2;
				Effects.PlaySound( Location, Map, FamilySound( "phase2", 0x1D6 ) );
				TriggerBerserk();
			}
			else
			{
				m_PhaseMark = 3;
				Effects.PlaySound( Location, Map, FamilySound( "doom", 0x1D6 ) );
			}
			SyncBossHud();
		}

		public void DebugBeginCast()
		{
			if ( Deleted || !Alive || Map == null )
				return;
			Point3D target = Combatant != null ? Combatant.Location : Location;
			BeginBossCast( target );
		}

		public void DebugInterrupt()
		{
			if ( Deleted || !Alive )
				return;
			if ( !IsCasting )
				DebugBeginCast();
			m_CastTotalMs = 0;
			m_CastName = String.Empty;
			m_VulnerableUntilUtc = DateTime.UtcNow.AddSeconds( 5 );
			PlayFamilyCue( "interrupt", 0x20A );
			PlayFamilyCue( "weak", 0x1F9 );
			SyncBossHud();
		}

		private bool m_Berserk;

		private void TriggerBerserk()
		{
			if ( m_Berserk || Deleted || !Alive )
				return;
			m_Berserk = true;
			DamageMin += 8;
			DamageMax += 12;
			Effects.PlaySound( Location, Map, FamilySound( "enrage", 0x572 ) );
		}

		private int FamilySound( string kind, int fallback )
		{
			RiftTheme theme = Run != null && Run.CurrentSlice != null ? Run.CurrentSlice.Theme : RiftTheme.LavaHoard;
			return RiftSliceCatalog.BossSound( theme, Name, kind, fallback );
		}

		private string PickCastToken()
		{
			RiftTheme theme = Run != null && Run.CurrentSlice != null ? Run.CurrentSlice.Theme : RiftTheme.LavaHoard;
			if ( theme == RiftTheme.Crypt )
				return "soul";
			if ( theme == RiftTheme.Shrine )
				return "blood";
			if ( theme == RiftTheme.LavaHoard )
				return "breath";
			if ( theme == RiftTheme.Pyramid )
				return "rune";
			if ( theme == RiftTheme.FrozenDepths )
				return "frost";
			if ( theme == RiftTheme.SeaCavern )
				return "tide";
			return "magma";
		}

		private void FinishBossCast()
		{
			Point3D target = m_CastTarget;
			m_CastTotalMs = 0;
			m_CastName = String.Empty;

			Effects.SendLocationParticles( EffectItem.Create( target, Map, EffectItem.DefaultDuration ), 0x3709, 10, 30, 5052 );
			Effects.PlaySound( target, Map, FamilySound( "impact", 0x208 ) );
			RiftExpeditionPackets.BroadcastWorldTelegraph( Map, target, RiftTelegraphKind.BossShockwave, 3, 600, String.Empty );

			IPooledEnumerable eable = Map.GetMobilesInRange( target, 3 );
			List<Mobile> victims = new List<Mobile>();
			foreach ( Mobile m in eable )
			{
				if ( m != null && m != this && m.Alive && IsAuthorizedParticipant( m ) )
					victims.Add( m );
			}
			eable.Free();

			for ( int i = 0; i < victims.Count; ++i )
				victims[i].Damage( Utility.RandomMinMax( 26, 42 ), this );

			SyncBossHud();
		}

		public void SyncBossHud()
		{
			if ( Deleted || Map == null || Map == Map.Internal )
				return;

			ushort remainMs = 0;
			if ( m_CastTotalMs > 0 )
			{
				double left = ( m_CastEndsUtc - DateTime.UtcNow ).TotalMilliseconds;
				remainMs = left > 0 ? (ushort)Math.Min( 60000, (int)left ) : (ushort)0;
			}

			IPooledEnumerable eable = Map.GetClientsInRange( Location, 24 );
			foreach ( NetState ns in eable )
			{
				PlayerMobile pm = ns != null ? ns.Mobile as PlayerMobile : null;
				if ( pm == null || pm.Deleted )
					continue;
				bool participant = Run != null && Run.IsParticipant( pm );
				string castName = participant ? RiftSliceCatalog.LocalizeCast( pm.Account, m_CastName ) : String.Empty;
				RiftExpeditionPackets.SendBossHud(
					pm, Alive, Serial, (byte)HpPercent, RiftTraits, m_AllWeaknesses, m_UnlockedWeaknesses,
					participant ? remainMs : (ushort)0, participant ? (ushort)m_CastTotalMs : (ushort)0,
					participant && m_CastTotalMs > 0, RiftSliceCatalog.LocalizeBossName( pm.Account, Name ), castName );
			}
			eable.Free();
		}

		public override int GetDeathSound()
		{
			return FamilySound( "death", base.GetDeathSound() );
		}

		public override void OnDeath( Container c )
		{
			if ( Map != null && Map != Map.Internal )
			{
				IPooledEnumerable eable = Map.GetClientsInRange( Location, 28 );
				foreach ( NetState ns in eable )
				{
					PlayerMobile pm = ns != null ? ns.Mobile as PlayerMobile : null;
					if ( pm != null && !pm.Deleted )
						RiftExpeditionPackets.SendBossHud( pm, false, Serial, 0, RiftTraitFlags.None, RiftBossWeakness.None, RiftBossWeakness.None, 0, 0, false, String.Empty, String.Empty );
				}
				eable.Free();
			}
			base.OnDeath( c );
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

	public sealed class RiftRestlessCorpse : Item
	{
		private RiftExpeditionRun m_Run;
		private Timer m_RiseTimer;
		private bool m_Purified;

		public override bool IsContentLocalized { get { return true; } }
		public override string DisplayNameLocalizationKey { get { return "rift.corpse.name"; } }

		public RiftRestlessCorpse( RiftExpeditionRun run, Point3D loc, Map map ) : base( 0x1B17 )
		{
			m_Run = run;
			Movable = false;
			Hue = 0x558;
			Name = "Restless Remains";

			RiftExpeditionPackets.BroadcastWorldTelegraph( map, loc, RiftTelegraphKind.CorpseRise, 2, 12000, String.Empty );
			if ( run != null )
				run.NotifyParticipants( 0x42, "rift.msg.corpse_rising" );

			m_RiseTimer = Timer.DelayCall( TimeSpan.FromSeconds( 12.0 ), new TimerCallback( OnRiseElapsed ) );
		}

		public RiftRestlessCorpse( Serial serial ) : base( serial )
		{
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( Deleted || m_Purified || from == null || !from.Alive )
				return;

			if ( !from.InRange( GetWorldLocation(), 3 ) )
			{
				from.SendLocalizedMessage( 500446 );
				return;
			}

			m_Purified = true;
			if ( m_RiseTimer != null )
				m_RiseTimer.Stop();

			Effects.SendLocationParticles( EffectItem.Create( Location, Map, EffectItem.DefaultDuration ), 0x376A, 9, 20, 0x489, 0, 5029, 0 );
			Effects.PlaySound( Location, Map, 0x1F2 );
			from.SendMessage( 0x59, StringCatalog.ResolveByKey( from.Account, "rift.msg.corpse_purified" ) );
			Delete();
		}

		private void OnRiseElapsed()
		{
			if ( Deleted || m_Purified || Map == null || Map == Map.Internal )
				return;

			if ( m_Run != null && m_Run.Active )
			{
				RiftMonster wraith = new RiftMonster( m_Run, RiftRank.Normal, RiftTraitFlags.ShadowVeiled, 26, 0x497, "Vengeful Rift Wraith", 260, 10, 16 );
				wraith.MoveToWorld( Location, Map );
				m_Run.TrackMonster( wraith );
				m_Run.NotifyParticipants( 0x22, "rift.msg.corpse_risen" );
			}
			Delete();
		}

		public override void OnDelete()
		{
			if ( m_RiseTimer != null )
				m_RiseTimer.Stop();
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
}
