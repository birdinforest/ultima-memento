using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;
using Server.Spells;
using Server.Spells.Fourth;
using Server.Spells.Sixth;
using Server.Targeting;

namespace Server.Misc
{
    public static class FrostAndEmberAscension
    {
        public static readonly Point3D JarthisPost = new Point3D(6739, 2885, 20);
        public static readonly Point3D ExitPost = new Point3D(6739, 2896, 0);
        public static readonly Point3D BritainLanding = new Point3D(2991, 971, 0);
        private static FrostAndEmberJarthis _boss;
        private static readonly HashSet<PlayerMobile> Fighters = new HashSet<PlayerMobile>();
        private static DateTime _sealAt, _fightAt, _lastDamage, _emptyAt, _victoryUntil;
        private static PlayerMobile _engager;
        private static Timer _ticker;
        private static readonly Dictionary<PlayerMobile, Timer> IntroTimers = new Dictionary<PlayerMobile, Timer>();
        private static readonly Dictionary<PlayerMobile, DateTime> IntroSince = new Dictionary<PlayerMobile, DateTime>();
        private static bool _fightMusic;
        private static readonly TimeSpan IntroLength = TimeSpan.FromSeconds(106.311);

        public static bool Warning => _sealAt != DateTime.MinValue;
        private static readonly Dictionary<PlayerMobile,HashSet<PlayerMobile>> Helpers = new Dictionary<PlayerMobile,HashSet<PlayerMobile>>();
        public static void Support(PlayerMobile healer,PlayerMobile ally)
        {
            if (!Active || !Fighters.Contains(healer) || !Fighters.Contains(ally) ||
                !FrostAndEmberWorks.InSanctum(healer.Map,healer.Location)) return;
            if(!Helpers.ContainsKey(ally)) Helpers[ally]=new HashSet<PlayerMobile>();
            Helpers[ally].Add(healer);
        }
        public static bool Active => _fightAt != DateTime.MinValue;
        public static bool Victory => _victoryUntil != DateTime.MinValue;
        public static bool Sealed => Active || Victory;
        public static bool SendMusic(PlayerMobile player)
        {
            if (player == null || player.Deleted || player.NetState == null || player.Map != Map.Sosaria) return false;
            bool sanctum = FrostAndEmberWorks.InSanctum(player.Map, player.Location);
            if (!sanctum)
            {
                Point3D p = player.Location;
                if (p.X < 6704 || p.X >= 6776 || p.Y < 2952 || p.Y >= 3036) return false;
                Play(player, (MusicName)88);
                return true;
            }
            if (!_fightMusic) Play(player, (MusicName)89);
            else
            {
                DateTime since;
                if (IntroSince.TryGetValue(player, out since) && DateTime.UtcNow - since <= TimeSpan.FromSeconds(20))
                    PlayIntro(player);
                else { CancelIntro(player); Play(player, (MusicName)91); }
            }
            return true;
        }
        private static void Play(PlayerMobile player, MusicName music)
        { if (player != null && player.NetState != null) player.Send(PlayMusic.GetInstance(music)); }
        private static void CancelIntro(PlayerMobile player)
        {
            Timer timer;
            if (player != null && IntroTimers.TryGetValue(player, out timer)) timer.Stop();
            if (player != null) { IntroTimers.Remove(player); IntroSince.Remove(player); }
        }
        private static void StopIntroTimers()
        {
            foreach (var timer in IntroTimers.Values) timer.Stop();
            IntroTimers.Clear(); IntroSince.Clear();
        }
        private static void PlayIntro(PlayerMobile player)
        {
            DateTime since;
            bool replay = IntroSince.TryGetValue(player, out since);
            CancelIntro(player);
            Play(player, (MusicName)90);
            IntroSince[player] = replay ? since : DateTime.UtcNow;
            Timer timer = null;
            timer = Timer.DelayCall(IntroLength, () =>
            {
                Timer current;
                if (!IntroTimers.TryGetValue(player, out current) || !Object.ReferenceEquals(current, timer)) return;
                IntroTimers.Remove(player); IntroSince.Remove(player);
                if (_fightMusic && player.Alive && SendMusic(player)) return;
            });
            timer.Priority = TimerPriority.TenMS;
            IntroTimers[player] = timer;
        }
        private static void StartFightMusic()
        {
            StopIntroTimers(); _fightMusic = true;
            foreach (var player in World.Mobiles.Values.OfType<PlayerMobile>().Where(p =>
                !p.Deleted && p.NetState != null && FrostAndEmberWorks.InSanctum(p.Map, p.Location))) PlayIntro(player);
        }
        private static void StopFightMusic()
        {
            bool wasPlaying = _fightMusic || IntroTimers.Count != 0;
            _fightMusic = false; StopIntroTimers();
            if (!wasPlaying) return;
            foreach (var player in World.Mobiles.Values.OfType<PlayerMobile>().Where(p =>
                !p.Deleted && p.NetState != null && FrostAndEmberWorks.InSanctum(p.Map, p.Location)))
                Play(player, (MusicName)89);
        }
        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(TileMatrixPatch.FrostAndEmberDirectory) ||
                !File.Exists(Path.Combine(TileMatrixPatch.FrostAndEmberDirectory, "fe-mapdifl1.mul"))) return;
            StopFightMusic();
            _sealAt = _fightAt = _emptyAt = _victoryUntil = DateTime.MinValue;
            _engager = null; Fighters.Clear();
            var bosses = World.Mobiles.Values.OfType<FrostAndEmberJarthis>()
                .Where(m => !m.Deleted && m.Map == Map.Sosaria && FrostAndEmberWorks.InSanctum(m.Map, m.Location))
                .OrderBy(m => m.GetDistanceToSqrt(JarthisPost)).ToList();
            _boss = bosses.FirstOrDefault();
            foreach (var duplicate in bosses.Skip(1)) duplicate.Delete();
            if (_boss == null) SpawnBoss();
            else ResetBoss();
            foreach (var gate in World.Items.Values.OfType<FrostAndEmberVictoryGate>().Where(i => !i.Deleted).ToList()) gate.Delete();
            if (_ticker != null) _ticker.Stop();
            _ticker = Timer.DelayCall(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), Tick);
        }
        private static void SpawnBoss()
        {
            _boss = new FrostAndEmberJarthis();
            _boss.MoveToWorld(JarthisPost, Map.Sosaria);
            _boss.Home = JarthisPost;
            ResetBoss();
        }
        private static void ResetBoss()
        {
            if (_boss == null || _boss.Deleted || !_boss.Alive) return;
            _boss.Dormant = true;
            _boss.Hits = _boss.HitsMax; _boss.Mana = _boss.ManaMax; _boss.Stam = _boss.StamMax;
            _boss.Aggressors.Clear(); _boss.Aggressed.Clear(); _boss.DamageEntries.Clear();
            if (_boss.Map != Map.Sosaria || _boss.Location != JarthisPost) _boss.MoveToWorld(JarthisPost, Map.Sosaria);
            _boss.Home = JarthisPost;
        }
        public static bool CanConfront(PlayerMobile player, FrostAndEmberJarthis boss)
        {
            return FrostAndEmber.Enabled && player != null && !player.Deleted && player.Alive &&
                player.Quests != null && player.Quests.FrostAndEmberStage == FrostAndEmber.JarthisJournalTaken &&
                !player.Quests.FrostAndEmberShardAwarded && boss != null && boss == _boss &&
                !boss.Deleted && boss.Alive && boss.Dormant && !Warning && !Sealed &&
                FrostAndEmberWorks.InSanctum(player.Map, player.Location) &&
                player.Map == boss.Map && player.InRange(boss, 14);
        }
        public static bool Offer(PlayerMobile player, FrostAndEmberJarthis boss)
        {
            if (!CanConfront(player, boss)) return false;
            player.CloseGump(typeof(FrostAndEmberConfrontGump));
            player.SendGump(new FrostAndEmberConfrontGump(boss, player));
            return true;
        }
        public static bool Respond(Mobile sender, FrostAndEmberConfrontGump gump, int button)
        {
            if (gump == null || gump.Answered || button != 1 && !(button == 2 && gump.Society) ||
                sender == null || !Object.ReferenceEquals(sender, gump.Listener) ||
                !CanConfront(gump.Listener, gump.Actor) ||
                gump.Society != gump.Listener.Quests.FrostAndEmberSocietyRoute) return false;
            gump.Answered = true;
            _engager = gump.Listener;
            _sealAt = DateTime.UtcNow + TimeSpan.FromSeconds(10);
            SayToSanctum("fe.ascension.warning");
            return true;
        }
        private static void SayToSanctum(string key)
        {
            foreach (var player in World.Mobiles.Values.OfType<PlayerMobile>().Where(p => !p.Deleted &&
                FrostAndEmberWorks.InSanctum(p.Map, p.Location)))
                player.SendMessage(0x481, StringCatalog.ResolveByKey(player.Account, key));
        }
        private static void Tick()
        {
            DateTime now = DateTime.UtcNow;
            if (Victory)
            {
                if (now >= _victoryUntil || !World.Mobiles.Values.OfType<PlayerMobile>().Any(p =>
                    !p.Deleted && FrostAndEmberWorks.InSanctum(p.Map, p.Location))) EndVictory();
                return;
            }
            if (_boss == null || _boss.Deleted || !_boss.Alive)
            {
                if (Active || Warning) Reset();
                else SpawnBoss();
                return;
            }
            if (Warning && now >= _sealAt)
            {
                _sealAt = DateTime.MinValue;
                Fighters.Clear();
                foreach (var player in World.Mobiles.Values.OfType<PlayerMobile>().Where(p =>
                    !p.Deleted && p.Alive && p.AccessLevel == AccessLevel.Player &&
                    FrostAndEmberWorks.InSanctum(p.Map, p.Location))) Fighters.Add(player);
                if (Fighters.Count == 0) { _engager = null; return; }
                _fightAt = _lastDamage = now;
                _emptyAt = DateTime.MinValue;
                Helpers.Clear();
            _boss.Dormant = false;
                if (_engager != null && Fighters.Contains(_engager)) _boss.Combatant = _engager;
                _engager = null;
                StartFightMusic();
                SayToSanctum("fe.ascension.sealed");
            }
            if (!Active) return;
            bool anyone = Fighters.Any(p => p != null && !p.Deleted && p.Alive &&
                p.NetState != null && FrostAndEmberWorks.InSanctum(p.Map, p.Location));
            if (anyone) _emptyAt = DateTime.MinValue;
            else if (_emptyAt == DateTime.MinValue) _emptyAt = now;
            if (now - _fightAt >= TimeSpan.FromMinutes(30) ||
                now - _lastDamage >= TimeSpan.FromMinutes(5) ||
                _emptyAt != DateTime.MinValue && now - _emptyAt >= TimeSpan.FromMinutes(1)) Reset();
        }
        private static void Reset()
        {
            StopFightMusic();
            _sealAt = _fightAt = _emptyAt = DateTime.MinValue;
            _engager = null; Fighters.Clear();
            ResetBoss();
            SayToSanctum("fe.ascension.reset");
        }
        public static void NoteDamage(FrostAndEmberJarthis boss)
        { if (Active && boss == _boss) _lastDamage = DateTime.UtcNow; }
        public static bool MayUse(Teleporter passage, Mobile mobile)
        {
            if (passage == null || mobile == null || !(mobile is PlayerMobile) ||
                mobile.AccessLevel >= AccessLevel.GameMaster) return true;
            Map dest = passage.MapDest == null || passage.MapDest == Map.Internal ? mobile.Map : passage.MapDest;
            Point3D target = passage.PointDest == Point3D.Zero ? mobile.Location : passage.PointDest;
            bool fromSanctum = FrostAndEmberWorks.InSanctum(mobile.Map, mobile.Location);
            bool toSanctum = FrostAndEmberWorks.InSanctum(dest, target);
            if (fromSanctum && !toSanctum && Sealed && mobile.Alive) return false;
            if (!fromSanctum && toSanctum && Sealed)
                return !mobile.Alive && Fighters.Contains((PlayerMobile)mobile);
            return true;
        }
        public static void Deny(Mobile mobile)
        { if (mobile != null) mobile.SendMessage(StringCatalog.ResolveByKey(mobile.Account, "fe.ascension.gate.denied")); }
        public static List<PlayerMobile> Award(FrostAndEmberJarthis boss)
        {
            var awarded = new List<PlayerMobile>();
            if (!Active || boss == null || boss != _boss) return awarded;
            var contributors = FrostAndEmberCoast.Contributors(boss);
            foreach (var ally in contributors.ToArray())
                if(Helpers.ContainsKey(ally)) contributors.AddRange(Helpers[ally]);
            Helpers.Clear();
            foreach (var player in contributors.Distinct())
            {
                if (player == null || player.Deleted || player.AccessLevel > AccessLevel.Player ||
                    player.Quests == null || player.Quests.FrostAndEmberStage != FrostAndEmber.JarthisJournalTaken ||
                    player.Quests.FrostAndEmberShardAwarded || player.Map != boss.Map ||
                    !(FrostAndEmberWorks.InSanctum(player.Map, player.Location) || player.InRange(boss.Location, 30))) continue;
                GiveShard(player);
                player.Quests.FrostAndEmberShardAwarded = true;
                if (!player.Quests.FrostAndEmberOathsunderClaimed)
                {
                    var blade = new FrostAndEmberOathsunder();
                    if (player.Backpack != null && player.Backpack.TryDropItem(player, blade, false))
                    {
                        player.Quests.FrostAndEmberOathsunderClaimed = true;
                        Stillheart.BladeReceived(player);
                        player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.reward.oathsunder.received"));
                    }
                    else { blade.Delete(); player.SendMessage(Stillheart.Text(player,"bladeFull")); }
                }
                awarded.Add(player);
            }
            _fightAt = _sealAt = DateTime.MinValue;
            StopFightMusic();
            _boss = null;
            _victoryUntil = DateTime.UtcNow + TimeSpan.FromMinutes(10);
            new FrostAndEmberVictoryGate().MoveToWorld(ExitPost, Map.Sosaria);
            SayToSanctum("fe.ascension.victory");
            return awarded;
        }
        private static void EndVictory()
        {
            StopFightMusic();
            _victoryUntil = DateTime.MinValue;
            foreach (var gate in World.Items.Values.OfType<FrostAndEmberVictoryGate>().Where(i => !i.Deleted).ToList()) gate.Delete();
            foreach (var player in World.Mobiles.Values.OfType<PlayerMobile>().Where(p =>
                !p.Deleted && FrostAndEmberWorks.InSanctum(p.Map, p.Location)).ToList())
                player.MoveToWorld(BritainLanding, Map.Sosaria);
            Fighters.Clear();
            SpawnBoss();
        }
        public static FrostAndEmberStillheartShard CarriedShard(PlayerMobile player)
        {
            return player == null || player.Backpack == null ? null :
                player.Backpack.FindItemsByType<FrostAndEmberStillheartShard>(true)
                    .FirstOrDefault(i => !i.Deleted && i.Owner == player);
        }
        public static bool RecoverLostShard(PlayerMobile player)
        {
            if (player == null || player.Quests == null || !player.Quests.FrostAndEmberShardAwarded ||
                player.Quests.FrostAndEmberStage < FrostAndEmber.JarthisJournalTaken ||
                player.Quests.FrostAndEmberStage >= FrostAndEmber.Completed ||
                CarriedShard(player) != null || player.Holding != null || player.Backpack == null) return false;
            var shard = new FrostAndEmberStillheartShard { Owner = player };
            if (!player.Backpack.TryDropItem(player, shard, false)) { shard.Delete(); return false; }
            foreach (var old in World.Items.Values.OfType<FrostAndEmberStillheartShard>().Where(i =>
                !i.Deleted && i != shard && i.Owner == player).ToList()) old.Delete();
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.ascension.shard.recovered"));
            return true;
        }
        public static void GiveShard(PlayerMobile player)
        {
            var shard = new FrostAndEmberStillheartShard { Owner = player };
            if (player.Backpack == null || !player.Backpack.TryDropItem(player, shard, false))
                shard.MoveToWorld(player.Location, player.Map);
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.ascension.shard.received"));
            player.SendSound(0x2E6);
        }
        public static bool RespondShard(Mobile sender, FrostAndEmberShardGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 || sender == null ||
                !Object.ReferenceEquals(sender, gump.Reader) || gump.Reader == null || !gump.Reader.Alive ||
                gump.Reader.Quests == null || gump.Reader.Quests.FrostAndEmberStage != FrostAndEmber.JarthisJournalTaken ||
                gump.Shard == null || gump.Shard.Deleted || gump.Shard.Owner != gump.Reader ||
                gump.Reader.Backpack == null || !gump.Shard.IsChildOf(gump.Reader.Backpack) ||
                FrostAndEmberWorks.CarriedJournal(gump.Reader) == null) return false;
            gump.Answered = true;
            gump.Reader.Quests.FrostAndEmberStage = FrostAndEmber.JarthisDefeated;
            gump.Reader.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Reader.Account, "fe.ascension.shard.recorded"));
            return true;
        }
    }
}

namespace Server.Mobiles
{
    public class FrostAndEmberJarthis : BaseCreature
    {
        private DateTime _nextSpecial = DateTime.UtcNow + TimeSpan.FromSeconds(8);
        private bool _casting, _secondPhase, _frostNext;
        private int _castVersion, _specialCount;
        private DateTime _nextSpell, _nextCurse;
        private Spell _pendingSpell;
        private Mobile _spellTarget;
        private bool _lightningNext;
        private bool _dormant;
        public bool Dormant
        {
            get { return _dormant; }
            set
            {
                _dormant = value;
                Blessed = value; FightMode = value ? FightMode.None : FightMode.Closest;
                if (value)
                {
                    Combatant = null; Warmode = false; CancelSpecial();
                    _secondPhase = false; _frostNext = false; _lightningNext = false; _specialCount = 0;
                }
                else
                {
                    _nextSpecial = DateTime.UtcNow + TimeSpan.FromSeconds(6);
                    _nextSpell = DateTime.UtcNow + TimeSpan.FromSeconds(3);
                    _nextCurse = DateTime.MinValue;
                }
            }
        }
        [Constructable] public FrostAndEmberJarthis() : base(AIType.AI_Melee, FightMode.Closest, 12, 1, 0.2, 0.4)
        {
            Name = "Jarthis"; Body = 400; Hue = 0x3EA; SpeechHue = 0x481;
            SetStr(350); SetDex(125); SetInt(200); SetHits(6500); SetMana(2000);
            SetDamage(65, 85); SetDamageType(ResistanceType.Physical, 70); SetDamageType(ResistanceType.Cold, 30);
            SetResistance(ResistanceType.Physical, 55); SetResistance(ResistanceType.Fire, 40);
            SetResistance(ResistanceType.Cold, 65); SetResistance(ResistanceType.Poison, 45);
            SetResistance(ResistanceType.Energy, 50);
            SetSkill(SkillName.Swords, 115); SetSkill(SkillName.Tactics, 110);
            SetSkill(SkillName.Magery, 130); SetSkill(SkillName.MagicResist, 110);
            Fame = 24000; Karma = -24000; VirtualArmor = 45; Team = 6740; Tamable = false;
            AddItem(new PlateChest { Hue = 0x455 }); AddItem(new PlateLegs { Hue = 0x455 });
            AddItem(new Cloak { Hue = 0x497 }); AddItem(new NoDachi { Hue = 0x455, LootType = LootType.Blessed, Movable = false });
            Dormant = true;
        }
        public FrostAndEmberJarthis(Serial serial) : base(serial) { }
        public override bool CanBeDamaged() { return !Dormant && base.CanBeDamaged(); }
        public override bool BardImmune => true;
        public override void AlterSpellDamageTo(Mobile target, ref int damage)
        { base.AlterSpellDamageTo(target, ref damage); damage *= 2; }
        public override void OnDoubleClick(Mobile from)
        { if (!Server.Misc.FrostAndEmberAscension.Offer(from as PlayerMobile, this)) base.OnDoubleClick(from); }
        public override void OnDamage(int amount, Mobile from, bool willKill)
        { base.OnDamage(amount, from, willKill); Server.Misc.FrostAndEmberAscension.NoteDamage(this); }
        public override bool OnBeforeDeath()
        { CancelSpecial(); return base.OnBeforeDeath(); }
        public override void OnDeath(Container corpse)
        {
            var awarded = Server.Misc.FrostAndEmberAscension.Award(this);
            if (corpse != null && !NoKillAwards && awarded.Count > 0)
            {
                corpse.DropItem(PowerScroll.CreateRandom(10, 20));
                corpse.DropItem(new HoardMinionFamiliarItem());
                corpse.DropItem(new Sapphire(Utility.RandomMinMax(3, 5)));
                corpse.DropItem(new BlackPearl(Utility.RandomMinMax(15, 25)));
            }
            base.OnDeath(corpse);
        }
        public override void OnThink()
        {
            base.OnThink();
            Mobile target = Combatant as Mobile;
            if (Dormant) { Blessed = true; Combatant = null; Warmode = false; FightMode = FightMode.None; return; }
            if (!Alive || Deleted) return;
            if (!Server.Misc.FrostAndEmberWorks.InSanctum(Map, Location))
            { CancelSpecial(); MoveToWorld(Server.Misc.FrostAndEmberAscension.JarthisPost, Server.Map.Sosaria); return; }
            ProcessSpellTarget();
            if (!ValidTarget(target) || _casting || !InRange(target, 12)) return;
            if (!_secondPhase && Hits <= HitsMax / 2)
            { _secondPhase = true; Say("Lornmere was only the beginning. Witness what I have learned."); }
            if (Spell != null || Target != null) return;
            if (DateTime.UtcNow >= _nextSpecial)
            {
                if (++_specialCount % 3 == 0) BeginFrostwall(target);
                else BeginSpecial(target, _frostNext || !InRange(target, 2));
                _frostNext = !_frostNext;
            }
            else if (DateTime.UtcNow >= _nextSpell && InRange(target, 10)) TryCastSpell(target);
        }
        private bool ValidTarget(Mobile mobile)
        {
            if (mobile == null || mobile.Map != Map || mobile.Deleted || !mobile.Alive || mobile.Blessed ||
                mobile.AccessLevel != AccessLevel.Player || !Server.Misc.FrostAndEmberWorks.InSanctum(mobile.Map, mobile.Location)) return false;
            if (mobile.Player) return CanBeHarmful(mobile, false);
            var pet = mobile as BaseCreature;
            Mobile master = pet == null ? null : pet.Controlled ? pet.ControlMaster : pet.Summoned ? pet.SummonMaster : null;
            return master != null && master.Player && CanBeHarmful(mobile, false);
        }
        private void CancelSpecial()
        {
            _castVersion++; _casting = false; CantWalk = false;
            if (_pendingSpell != null)
            {
                if (Target != null) Target.Cancel(this, TargetCancelType.Canceled);
                _pendingSpell.FinishSequence();
                _pendingSpell = null; _spellTarget = null;
            }
        }
        private void TryCastSpell(Mobile target)
        {
            if (!ValidTarget(target) || !InLOS(target) || !InRange(target, 10)) return;
            Spell spell;
            if (DateTime.UtcNow >= _nextCurse && !CurseSpell.UnderEffect(target))
            { spell = new CurseSpell(this, null); _nextCurse = DateTime.UtcNow + TimeSpan.FromSeconds(25); }
            else
            { spell = _lightningNext ? (Spell)new LightningSpell(this, null) : new EnergyBoltSpell(this, null); _lightningNext = !_lightningNext; }
            if (spell.Cast()) { _pendingSpell = spell; _spellTarget = target; }
            _nextSpell = DateTime.UtcNow + TimeSpan.FromSeconds(_secondPhase ? 4 : 5);
        }
        private void ProcessSpellTarget()
        {
            if (_pendingSpell == null) return;
            if (Spell != _pendingSpell) { _pendingSpell = null; _spellTarget = null; return; }
            if (Target == null) return;
            var cursor = Target; Mobile target = _spellTarget;
            _pendingSpell = null; _spellTarget = null;
            if (ValidTarget(target) && InRange(target, 10) && InLOS(target)) cursor.Invoke(this, target);
            else cursor.Cancel(this, TargetCancelType.Canceled);
        }
        private void BeginSpecial(Mobile target, bool frost)
        {
            var map = Map;
            var center = frost ? target.Location : Location;
            int version = ++_castVersion;
            _casting = true; CantWalk = true;
            NextCombatTime = DateTime.Now + TimeSpan.FromSeconds(frost ? 3.75 : 3.25);
            Emote(frost ? "*Jarthis raises his hand and the air shrieks with cold*" :
                "*Jarthis draws back Oathsunder for a sweeping strike*");
            Mark(center, map, 2);
            Timer.DelayCall(TimeSpan.FromSeconds(frost ? 3.0 : 2.5), () =>
            {
                if (version != _castVersion) return;
                _casting = false; CantWalk = false;
                _nextSpecial = DateTime.UtcNow + TimeSpan.FromSeconds(_secondPhase ? 8 : 12);
                if (Dormant || Deleted || !Alive || Map != map || !InRange(center, 14)) return;
                PlaySound(frost ? 0x208 : 0x23B);
                DamageAt(map, center, 2, frost ? 300 : 140, frost);
            });
        }
        private void BeginFrostwall(Mobile target)
        {
            var map = Map; var center = target.Location;
            bool alongX = Math.Abs(target.Y - Y) >= Math.Abs(target.X - X);
            int version = ++_castVersion;
            _casting = true;
            NextCombatTime = DateTime.Now + TimeSpan.FromSeconds(1.75);
            Emote("*Jarthis sweeps his hand, and frost races across the floor*");
            for (int i = -2; i <= 2; i++)
                Effects.SendLocationEffect(new Point3D(center.X + (alongX ? i : 0), center.Y + (alongX ? 0 : i), center.Z),
                    map, 0x376A, 20, 10, 0x481, 0);
            Timer.DelayCall(TimeSpan.FromSeconds(1), () =>
            {
                if (version != _castVersion) return;
                _casting = false;
                _nextSpecial = DateTime.UtcNow + TimeSpan.FromSeconds(_secondPhase ? 8 : 12);
                int pulses = 0;
                Timer field = null;
                field = Timer.DelayCall(TimeSpan.Zero, TimeSpan.FromSeconds(1), () =>
                {
                    if (++pulses > 10 || version != _castVersion || Dormant || Deleted || !Alive || Map != map)
                    { if (field != null) field.Stop(); return; }
                    for (int i = -2; i <= 2; i++)
                    {
                        var point = new Point3D(center.X + (alongX ? i : 0), center.Y + (alongX ? 0 : i), center.Z);
                        Effects.SendLocationEffect(point, map, 0x376A, 20, 10, 0x481, 0);
                        DamageAt(map, point, 0, 60, true);
                    }
                });
            });
        }
        private static void Mark(Point3D center, Map map, int radius)
        {
            for (int x = -radius; x <= radius; x++)
                for (int y = -radius; y <= radius; y++)
                    if (Math.Abs(x) == radius || Math.Abs(y) == radius || x == 0 && y == 0)
                        Effects.SendLocationEffect(new Point3D(center.X + x, center.Y + y, center.Z), map, 0x376A, 30, 10, 0x481, 0);
        }
        private void DamageAt(Map map, Point3D center, int radius, int amount, bool frost)
        {
            var victims = new List<Mobile>();
            IPooledEnumerable nearby = map.GetMobilesInRange(center, radius);
            foreach (Mobile mobile in nearby)
            {
                if (ValidTarget(mobile) && Math.Abs(mobile.Z - center.Z) <= 8 &&
                    Math.Abs(mobile.X - center.X) <= radius && Math.Abs(mobile.Y - center.Y) <= radius && InLOS(mobile))
                    victims.Add(mobile);
            }
            nearby.Free();
            foreach (Mobile victim in victims)
            { DoHarmful(victim, true); AOS.Damage(victim, this, amount, frost ? 0 : 70, 0, frost ? 100 : 30, 0, 0); }
        }
        public override void GenerateLoot() { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Dormant = true; }
    }
}

namespace Server.Items
{
    using Server.Misc;
    public class FrostAndEmberStillheartShard : Item
    {
        public Mobile Owner { get; set; }
        [Constructable] public FrostAndEmberStillheartShard() : base(0x1958)
        { Weight = 1.0; LootType = LootType.Blessed; }
        public FrostAndEmberStillheartShard(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.ascension.shard.name";
        public override void OnDoubleClick(Mobile from)
        {
            var reader = from as PlayerMobile;
            if (reader == null || reader.Backpack == null || !IsChildOf(reader.Backpack)) return;
            reader.CloseGump(typeof(FrostAndEmberShardGump));
            reader.SendGump(new FrostAndEmberShardGump(this, reader));
        }
        public override bool OnDroppedToWorld(Mobile from, Point3D point)
        { if (from != null) from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.works.evidence.keep")); return false; }
        public override bool OnDroppedToMobile(Mobile from, Mobile target)
        { if (from != null) from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.works.evidence.keep")); return false; }
        public override bool OnDroppedInto(Mobile from, Container target, Point3D point)
        { return FrostAndEmberWorks.MayMoveEvidence(from, target) && base.OnDroppedInto(from, target, point); }
        public override bool OnDroppedOnto(Mobile from, Item target)
        { return FrostAndEmberWorks.MayMoveEvidence(from, target as Container) && base.OnDroppedOnto(from, target); }
        public override void Serialize(GenericWriter writer)
        { base.Serialize(writer); writer.Write(0); writer.Write(Owner); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Owner = reader.ReadMobile(); LootType = LootType.Blessed; }
    }
    public class FrostAndEmberVictoryGate : Item
    {
        [Constructable] public FrostAndEmberVictoryGate() : base(0xF6C)
        { Movable = false; Hue = 0x481; }
        public FrostAndEmberVictoryGate(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.ascension.exit.name";
        public override bool Decays => false;
        public override void OnDoubleClick(Mobile from)
        {
            if (from == null || from.Deleted || from.Map != Map || !from.InRange(Location, 2) ||
                !Server.Misc.FrostAndEmberAscension.Victory) return;
            BaseCreature.TeleportPets(from, Server.Misc.FrostAndEmberAscension.BritainLanding, Map.Sosaria);
            from.MoveToWorld(Server.Misc.FrostAndEmberAscension.BritainLanding, Map.Sosaria);
        }
        public override bool OnMoveOver(Mobile from)
        { OnDoubleClick(from); return false; }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
}

namespace Server.Gumps
{
    using Server.Misc;
    public class FrostAndEmberConfrontGump : Gump
    {
        public readonly FrostAndEmberJarthis Actor;
        public readonly PlayerMobile Listener;
        public readonly bool Society;
        public bool Answered;
        public FrostAndEmberConfrontGump(FrostAndEmberJarthis actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener; Society = listener.Quests.FrostAndEmberSocietyRoute;
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.ascension.jarthis.name")), false, false);
            AddHtml(25, 55, 440, 245, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                Society ? "fe.ascension.jarthis.society" : "fe.ascension.jarthis.crown")), true, true);
            AddButton(25, 310, 4005, 4007, 1, GumpButtonType.Reply, 0);
            AddHtml(65, 311, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.ascension.jarthis.choice")), false, false);
            if (Society)
            {
                AddButton(25, 342, 4005, 4007, 2, GumpButtonType.Reply, 0);
                AddHtml(65, 343, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.ascension.jarthis.choice2")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberAscension.Respond(sender.Mobile, this, info.ButtonID); }
    }
    public class FrostAndEmberShardGump : Gump
    {
        public readonly FrostAndEmberStillheartShard Shard;
        public readonly PlayerMobile Reader;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberShardGump(FrostAndEmberStillheartShard shard, PlayerMobile reader) : base(100, 80)
        {
            Shard = shard; Reader = reader;
            OffersChoice = shard.Owner == reader && reader.Quests != null &&
                reader.Quests.FrostAndEmberStage == FrostAndEmber.JarthisJournalTaken;
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.ascension.shard.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.ascension.shard.text")), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.ascension.shard.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberAscension.RespondShard(sender.Mobile, this, info.ButtonID); }
    }
}
