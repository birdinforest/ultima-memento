using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server.ContextMenus;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    public static class FrostAndEmberCoast
    {
        public static readonly Point3D CranePost = new Point3D(1610, 2656, 0);
        public static readonly Point3D CaveLanding = new Point3D(7107, 3653, 0);
        public static readonly Point3D ShoreLanding = new Point3D(1610, 2646, 0);
        public static readonly Point3D DoorPost = new Point3D(7107, 3649, 0);
        public static readonly Point3D WorksLanding = new Point3D(6738, 3030, 0);
        private const int OldShoreEntranceY = 2644;
        private const int ShoreEntranceY = 2645;
        private static readonly Rectangle2D WorksA = new Rectangle2D(6704, 2952, 72, 84);
        private static readonly Rectangle2D WorksB = new Rectangle2D(6724, 2874, 32, 48);

        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(TileMatrixPatch.FrostAndEmberDirectory) ||
                !File.Exists(Path.Combine(TileMatrixPatch.FrostAndEmberDirectory, "fe-mapdifl1.mul"))) return;
            WorldLayoutSetupState.EnsureOnce("fe-coast-crane-v1",
                () => World.Items.Values.OfType<PremiumSpawner>().Any(s => !s.Deleted &&
                    s.CreaturesName != null && s.CreaturesName.Contains("FrostAndEmberCrane")),
                () =>
                {
                    var spawner = new PremiumSpawner();
                    spawner.Name = "Hidden dock overseer spawner";
                    spawner.CreaturesName = new List<string> { "FrostAndEmberCrane" };
                    spawner.Count = 1; spawner.HomeRange = 5; spawner.WalkingRange = 5;
                    spawner.MinDelay = TimeSpan.FromMinutes(30); spawner.MaxDelay = TimeSpan.FromMinutes(45);
                    spawner.MoveToWorld(CranePost, Map.Sosaria);
                    spawner.Respawn();
                });
            WorldLayoutSetupState.EnsureOnce("fe-coast-sentries-v1",
                () => World.Items.Values.OfType<FrostAndEmberCoastSpawner>().Any(s => !s.Deleted),
                () =>
                {
                    var posts = new[] { new Point3D(1610, 2669, 1), new Point3D(1610, 2678, 1),
                        new Point3D(1607, 2648, 0), new Point3D(1613, 2648, 0), new Point3D(1612, 2658, 0) };
                    for (int i = 0; i < posts.Length; i++)
                    {
                        var s = new FrostAndEmberCoastSpawner(i == 4);
                        s.MoveToWorld(posts[i], Map.Sosaria);
                        s.Respawn();
                    }
                });
            WorldLayoutSetupState.EnsureOnce("fe-coast-passage-v1",
                () => World.Items.Values.OfType<FrostAndEmberCoastPassage>().Any(i => !i.Deleted),
                () =>
                {
                    new FrostAndEmberCoastPassage(ShoreLanding).MoveToWorld(new Point3D(7107, 3655, 0), Map.Sosaria);
                    new FrostAndEmberCoastPassage(ShoreLanding).MoveToWorld(new Point3D(7108, 3655, 0), Map.Sosaria);
                    new FrostAndEmberWorksDoor().MoveToWorld(DoorPost, Map.Sosaria);
                });

            EnsureShoreEntrances();
        }

        private static void EnsureShoreEntrances()
        {
            // The original trigger row is ignored land at Z20 in the FE map. Put the
            // entrance on the adjacent walkable road without moving the return landing.
            var existing = World.Items.Values.OfType<FrostAndEmberCoastPassage>()
                .Where(p => !p.Deleted && p.Parent == null && p.Map == Map.Sosaria &&
                    p.MapDest == Map.Sosaria && p.PointDest == CaveLanding &&
                    p.Z == 0 && p.X >= 1609 && p.X <= 1611 &&
                    (p.Y == ShoreEntranceY || p.Y == OldShoreEntranceY))
                .OrderBy(p => p.Y != ShoreEntranceY).ThenBy(p => (int)p.Serial)
                .ToArray();

            for (int x = 1609; x <= 1611; x++)
            {
                var post = new Point3D(x, ShoreEntranceY, 0);
                var entrance = existing.FirstOrDefault(p => p.X == x) ?? new FrostAndEmberCoastPassage(CaveLanding);
                if (entrance.Map != Map.Sosaria || entrance.Location != post)
                    entrance.MoveToWorld(post, Map.Sosaria);

                foreach (var duplicate in existing)
                    if (duplicate != entrance && duplicate.X == x)
                        duplicate.Delete();
            }
        }

        public static bool InWorks(Map map, Point3D p)
        { return map == Map.Sosaria && (WorksA.Contains(p) || WorksB.Contains(p)); }

        internal static bool CheckClientAccess(PlayerMobile player)
        {
            return FrostAndEmberLegacyAccess.CheckEntry(player, Map.Sosaria, CaveLanding);
        }

        public static FrostAndEmberMeridianSeal CarriedSeal(PlayerMobile player)
        {
            return player == null || player.Backpack == null ? null :
                player.Backpack.FindItemsByType<FrostAndEmberMeridianSeal>(true)
                    .FirstOrDefault(i => !i.Deleted && i.Owner == player);
        }
        public static bool HasSeal(PlayerMobile player)
        {
            if (player == null) return false;
            var held = player.Holding as FrostAndEmberMeridianSeal;
            if (held != null && !held.Deleted && held.Owner == player) return true;
            if (CarriedSeal(player) != null) return true;
            Container bank = player.FindBankNoCreate();
            return bank != null && bank.FindItemsByType<FrostAndEmberMeridianSeal>(true)
                .Any(i => !i.Deleted && i.Owner == player);
        }
        public static void GiveSeal(PlayerMobile player)
        {
            if (player == null || player.Deleted || HasSeal(player) || !CheckClientAccess(player)) return;
            Container bank = player.FindBankNoCreate();
            foreach (var stray in World.Items.Values.OfType<FrostAndEmberMeridianSeal>().Where(i =>
                !i.Deleted && i.Owner == player && i != player.Holding &&
                (player.Backpack == null || !i.IsChildOf(player.Backpack)) &&
                (bank == null || !i.IsChildOf(bank))).ToList()) stray.Delete();
            var seal = new FrostAndEmberMeridianSeal { Owner = player };
            if (player.Backpack == null || !player.Backpack.TryDropItem(player, seal, false))
                seal.MoveToWorld(player.Location, player.Map);
            if (player.Quests.FrostAndEmberStage == FrostAndEmber.CutterIdentified && !player.Quests.FrostAndEmberSocietyRoute)
                player.Quests.RecordFrostAndEmberDiscovery(FrostAndEmberDiscovery.SealAwarded);
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.coast.seal.received"));
            player.SendSound(0x2E6);
        }

        public static List<PlayerMobile> Contributors(Mobile target)
        {
            var list = new List<PlayerMobile>();
            if (target == null) return list;
            foreach (DamageEntry hit in target.DamageEntries.ToList())
            {
                if (hit == null || hit.HasExpired || hit.DamageGiven <= 0) continue;
                var direct = hit.Damager as PlayerMobile;
                if (direct != null && !list.Contains(direct)) list.Add(direct);
                if (hit.Responsible == null) continue;
                foreach (DamageEntry owner in hit.Responsible.ToList())
                {
                    if (owner == null || owner.HasExpired || owner.DamageGiven <= 0) continue;
                    var player = owner.Damager as PlayerMobile;
                    if (player != null && !list.Contains(player)) list.Add(player);
                }
            }
            return list;
        }
        public static List<PlayerMobile> AwardSeals(FrostAndEmberCrane crane)
        {
            var awarded = new List<PlayerMobile>();
            if (crane == null || crane.Map == null || crane.Map == Map.Internal) return awarded;
            foreach (PlayerMobile player in Contributors(crane))
            {
                if (player == null || player.Deleted || player.AccessLevel > AccessLevel.Player ||
                    player.Map != crane.Map || !player.InRange(crane.Location, 20) || player.Quests == null ||
                    FrostAndEmberLegacyAccess.NeedsMapAccess(player, Map.Sosaria) ||
                    player.Quests.FrostAndEmberStage < FrostAndEmber.CutterIdentified ||
                    player.Quests.FrostAndEmberStage > FrostAndEmber.MeridianSealRead ||
                    (player.Quests.FrostAndEmberSocietyRoute && player.Quests.FrostAndEmberStage == FrostAndEmber.CutterIdentified) ||
                    HasSeal(player)) continue;
                GiveSeal(player);
                awarded.Add(player);
            }
            return awarded;
        }
        public static bool CanTalk(FrostAndEmberCrane crane, PlayerMobile player)
        { return FrostAndEmber.Enabled && CheckClientAccess(player) && FrostAndEmberStageThree.CanTalk(crane, player); }
        public static bool HasDockTruce(Mobile creature, Mobile target)
        {
            if (creature == null || target == null || creature.Map != Map.Sosaria) return false;
            PlayerMobile player = MobileUtilities.TryGetMasterPlayer(target);
            // FE dock encounters must not spill into the old client's public beach route.
            if (FrostAndEmberLegacyAccess.NeedsMapAccess(player, Map.Sosaria))
            {
                var spawned = creature as BaseCreature;
                if (creature is FrostAndEmberCrane || spawned != null && spawned.SpawnerID > 0 &&
                    World.FindItem((Serial)spawned.SpawnerID) is FrostAndEmberCoastSpawner)
                    return true;
            }
            if (!new Rectangle2D(1604, 2644, 15, 37).Contains(creature.Location)) return false;
            if (player == null || player.Quests == null || !player.Quests.FrostAndEmberSocietyRoute ||
                player.Quests.FrostAndEmberStage < FrostAndEmber.CutterIdentified ||
                player.Quests.FrostAndEmberStage > FrostAndEmber.MeridianSealRead) return false;
            foreach (AggressorInfo info in creature.Aggressors)
                if (info != null && MobileUtilities.TryGetMasterPlayer(info.Attacker) == player) return false;
            foreach (AggressorInfo info in creature.Aggressed)
                if (info != null && MobileUtilities.TryGetMasterPlayer(info.Defender) == player) return false;
            return true;
        }
        public static bool RespondCrane(Mobile sender, FrostAndEmberCraneGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 || sender == null ||
                !Object.ReferenceEquals(sender, gump.Listener) || !CanTalk(gump.Actor, gump.Listener) ||
                gump.Listener.Quests == null || !gump.Listener.Quests.FrostAndEmberSocietyRoute ||
                gump.Listener.Quests.FrostAndEmberStage != FrostAndEmber.CutterIdentified ||
                FrostAndEmberExcavation.CarriedCrate(gump.Listener) == null) return false;
            gump.Answered = true;
            foreach (var crate in World.Items.Values.OfType<FrostAndEmberSallowCrate>()
                .Where(i => !i.Deleted && i.Owner == gump.Listener).ToList()) crate.Delete();
            gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.MeridianSealRead;
            GiveSeal(gump.Listener);
            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account, "fe.coast.crane.recorded"));
            return true;
        }
        public static bool RespondSeal(Mobile sender, FrostAndEmberSealGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 || sender == null ||
                !Object.ReferenceEquals(sender, gump.Reader) || !FrostAndEmber.Enabled ||
                gump.Reader == null || !gump.Reader.Alive || gump.Reader.Quests == null ||
                gump.Reader.Quests.FrostAndEmberSocietyRoute ||
                gump.Reader.Quests.FrostAndEmberStage != FrostAndEmber.CutterIdentified ||
                gump.Seal == null || gump.Seal.Deleted || gump.Seal.Owner != gump.Reader ||
                gump.Reader.Backpack == null || !gump.Seal.IsChildOf(gump.Reader.Backpack) ||
                !CheckClientAccess(gump.Reader)) return false;
            gump.Answered = true;
            gump.Reader.Quests.FrostAndEmberStage = FrostAndEmber.MeridianSealRead;
            gump.Reader.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Reader.Account, "fe.coast.seal.recorded"));
            return true;
        }
        public static bool MayEnterWorks(Mobile mobile)
        {
            if (mobile == null || mobile.Deleted) return false;
            var player = mobile as PlayerMobile;
            if (FrostAndEmberLegacyAccess.NeedsMapAccess(player, Map.Sosaria)) return false;
            if (mobile.AccessLevel >= AccessLevel.GameMaster) return true;
            if (player == null) return true;
            if (!player.Alive || player.Quests == null) return false;
            int stage = player.Quests.FrostAndEmberStage;
            if (stage >= FrostAndEmber.Completed) return true;
            if (stage == FrostAndEmber.JarthisDefeated) return false;
            return stage >= FrostAndEmber.MeridianSealRead && CarriedSeal(player) != null;
        }
        public static bool MayUse(Teleporter passage, Mobile mobile)
        {
            if (passage == null || mobile == null || !(mobile is PlayerMobile)) return true;
            Map dest = passage.MapDest == null || passage.MapDest == Map.Internal ? mobile.Map : passage.MapDest;
            Point3D point = passage.PointDest == Point3D.Zero ? mobile.Location : passage.PointDest;
            return !InWorks(dest, point) || InWorks(mobile.Map, mobile.Location) || MayEnterWorks(mobile);
        }
        public static void Deny(Mobile mobile)
        { if (mobile != null) mobile.SendMessage(StringCatalog.ResolveByKey(mobile.Account, "fe.coast.door.denied")); }
        public static bool UseDoor(FrostAndEmberWorksDoor door, Mobile mobile)
        {
            if (door == null || door.Deleted || mobile == null) return false;
            if (!CheckClientAccess(mobile as PlayerMobile)) return true;
            if (mobile.AccessLevel >= AccessLevel.GameMaster) return false;
            if (!mobile.Alive || mobile.Map != door.Map || !mobile.InRange(door.GetWorldLocation(), 2) ||
                Math.Abs(mobile.Z - door.Z) > 12 || !MayEnterWorks(mobile)) { Deny(mobile); return true; }
            mobile.SendMessage(0x53D, StringCatalog.ResolveByKey(mobile.Account, "fe.coast.door.opens"));
            mobile.PlaySound(0x1F5);
            BaseCreature.TeleportPets(mobile, WorksLanding, Map.Sosaria);
            mobile.MoveToWorld(WorksLanding, Map.Sosaria);
            return true;
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberMeridianSeal : Item
    {
        public Mobile Owner { get; set; }
        [Constructable] public FrostAndEmberMeridianSeal() : base(0x1F14)
        { Hue = 0x455; Weight = 1.0; LootType = LootType.Blessed; }
        public FrostAndEmberMeridianSeal(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.coast.seal.name";
        public override void OnDoubleClick(Mobile from)
        {
            var reader = from as PlayerMobile;
            if (reader == null || !reader.Alive || reader.Backpack == null || !IsChildOf(reader.Backpack) ||
                !Server.Misc.FrostAndEmberCoast.CheckClientAccess(reader)) return;
            reader.CloseGump(typeof(FrostAndEmberSealGump));
            reader.SendGump(new FrostAndEmberSealGump(this, reader));
        }
        public override void Serialize(GenericWriter writer)
        { base.Serialize(writer); writer.Write(0); writer.Write(Owner); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Owner = reader.ReadMobile(); LootType = LootType.Blessed; }
    }
    public class FrostAndEmberCoastSpawner : PremiumSpawner
    {
        [Constructable] public FrostAndEmberCoastSpawner() : this(false) { }
        public FrostAndEmberCoastSpawner(bool adept) : base(adept ? "ProgressCultAdept" : "ProgressCultSentry")
        { HomeRange = 0; WalkingRange = 3; Count = 1; Team = 0;
            MinDelay = TimeSpan.FromMinutes(10); MaxDelay = TimeSpan.FromMinutes(15); }
        public FrostAndEmberCoastSpawner(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Team = 0; }
    }
    public class FrostAndEmberCoastPassage : Teleporter
    {
        [Constructable] public FrostAndEmberCoastPassage() : this(Point3D.Zero) { }
        public FrostAndEmberCoastPassage(Point3D destination) : base(destination, Map.Sosaria)
        { Visible = false; Movable = false; }
        public FrostAndEmberCoastPassage(Serial serial) : base(serial) { }
        public override bool OnMoveOver(Mobile mobile)
        { return mobile != null && Math.Abs(mobile.Z - Z) <= 6 ? base.OnMoveOver(mobile) : true; }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
    public class FrostAndEmberWorksDoor : MetalDoor2
    {
        [Constructable] public FrostAndEmberWorksDoor() : base(DoorFacing.WestCW)
        { Locked = true; KeyValue = 0x4A435732; Movable = false; }
        public FrostAndEmberWorksDoor(Serial serial) : base(serial) { }
        public override void Use(Mobile from)
        { if (!Server.Misc.FrostAndEmberCoast.UseDoor(this, from)) base.Use(from); }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
}

namespace Server.Mobiles
{
    public class FrostAndEmberCrane : BaseCreature
    {
        private DateTime _nextFlare = DateTime.UtcNow + TimeSpan.FromSeconds(8);
        [Constructable] public FrostAndEmberCrane() : base(AIType.AI_Melee, FightMode.Closest, 10, 1, 0.2, 0.4)
        {
            Name = "Overseer Hollin Crane"; Body = 400; Hue = 0x83EA;
            SetStr(450, 500); SetDex(100, 115); SetInt(80, 95);
            SetHits(1800, 2200); SetDamage(24, 32);
            SetDamageType(ResistanceType.Physical, 70); SetDamageType(ResistanceType.Energy, 30);
            SetResistance(ResistanceType.Physical, 50, 55); SetResistance(ResistanceType.Fire, 40, 45);
            SetResistance(ResistanceType.Cold, 40, 45); SetResistance(ResistanceType.Poison, 45, 50);
            SetResistance(ResistanceType.Energy, 60, 65);
            SetSkill(SkillName.Swords, 105); SetSkill(SkillName.Tactics, 105);
            SetSkill(SkillName.MagicResist, 95); SetSkill(SkillName.Anatomy, 90);
            SetSkill(SkillName.Parry, 90); Fame = 16000; Karma = -16000; VirtualArmor = 45;
            Team = 0; Tamable = false;
            AddItem(new ChainChest { Hue = 0x455 }); AddItem(new LeatherLegs { Hue = 0x455 });
            AddItem(new BodySash { Hue = 0x497 }); AddItem(new Cloak { Hue = 0x497 });
            AddItem(new Broadsword { Hue = 0x455 });
        }
        public FrostAndEmberCrane(Serial serial) : base(serial) { }
        public override bool AlwaysMurderer => true;
        public override bool AlwaysAttackable => true;
        public override bool BardImmune => true;
        public override bool IsEnemy(Mobile mobile)
        { return MobileUtilities.TryGetMasterPlayer(mobile) != null && !Server.Misc.FrostAndEmberCoast.HasDockTruce(this, mobile) && base.IsEnemy(mobile); }
        private static bool IsWild(Mobile mobile)
        { return mobile is BaseCreature && MobileUtilities.TryGetMasterPlayer(mobile) == null; }
        public override void AggressiveAction(Mobile aggressor, bool criminal)
        { if (!IsWild(aggressor)) base.AggressiveAction(aggressor, criminal); }
        public override void Damage(int amount, Mobile from)
        { if (!IsWild(from)) base.Damage(amount, from); }
        public override void Damage(int amount, Mobile from, bool informMount)
        { if (!IsWild(from)) base.Damage(amount, from, informMount); }
        public override bool TryTalk(PlayerMobile from)
        {
            if (!Server.Misc.FrostAndEmberCoast.CanTalk(this, from) || from.Quests == null ||
                !from.Quests.FrostAndEmberSocietyRoute ||
                from.Quests.FrostAndEmberStage < Server.Misc.FrostAndEmber.CutterIdentified) return false;
            if (from.Quests.FrostAndEmberStage >= Server.Misc.FrostAndEmber.MeridianSealRead)
                Server.Misc.FrostAndEmberCoast.GiveSeal(from);
            from.CloseGump(typeof(FrostAndEmberCraneGump));
            from.SendGump(new FrostAndEmberCraneGump(this, from));
            return true;
        }
        public override void GetContextMenuEntries(Mobile from, List<ContextMenuEntry> list)
        { base.GetContextMenuEntries(from, list); list.Add(new CraneTalkEntry(from as PlayerMobile, this)); }
        private sealed class CraneTalkEntry : ContextMenuEntry
        {
            private readonly PlayerMobile _player; private readonly FrostAndEmberCrane _crane;
            public CraneTalkEntry(PlayerMobile player, FrostAndEmberCrane crane) : base(6146, 3)
            { _player = player; _crane = crane; }
            public override void OnClick() { if (_player != null) _crane.TryTalk(_player); }
        }
        public override void OnDeath(Container corpse)
        { Server.Misc.FrostAndEmberCoast.AwardSeals(this); base.OnDeath(corpse); }
        public override void OnThink()
        {
            base.OnThink();
            if (IsWild(Combatant as Mobile) || Server.Misc.FrostAndEmberCoast.HasDockTruce(this, Combatant as Mobile))
            { Combatant = null; Warmode = false; }
            Mobile target = Combatant as Mobile;
            if (!Alive || Deleted || target == null || Map == null || Map == Map.Internal ||
                DateTime.UtcNow < _nextFlare || !InRange(target, 6)) return;
            _nextFlare = DateTime.UtcNow + TimeSpan.FromSeconds(Utility.RandomMinMax(12, 16));
            Emote("*the runes on his seal flare*"); PlaySound(0x1F1);
            Map map = Map;
            Timer.DelayCall(TimeSpan.FromSeconds(1.5), () => Flare(map));
        }
        private void Flare(Map map)
        {
            if (Deleted || !Alive || Map != map || map == null || map == Map.Internal) return;
            Point3D centre = Location;
            Effects.SendLocationEffect(centre, map, 0x376A, 30, 10, 0x481, 0);
            var victims = new List<Mobile>();
            IPooledEnumerable nearby = map.GetMobilesInRange(centre, 3);
            foreach (Mobile mobile in nearby)
            {
                if (mobile == this || mobile.Deleted || !mobile.Alive || mobile.Blessed ||
                    Math.Abs(mobile.Z - centre.Z) > 12 || !InLOS(mobile) || !CanBeHarmful(mobile) ||
                    mobile.AccessLevel > AccessLevel.Player || Server.Misc.FrostAndEmberCoast.HasDockTruce(this, mobile)) continue;
                var pet = mobile as BaseCreature;
                Mobile master = pet == null ? null : pet.Controlled ? pet.ControlMaster : pet.Summoned ? pet.SummonMaster : null;
                if (mobile.Player || (master != null && master.Player && master.AccessLevel == AccessLevel.Player)) victims.Add(mobile);
            }
            nearby.Free();
            foreach (Mobile victim in victims)
            { DoHarmful(victim, true); AOS.Damage(victim, this, Utility.RandomMinMax(25, 35), 0, 0, 0, 0, 100); }
        }
        public override void GenerateLoot() { AddLoot(LootPack.FilthyRich); AddLoot(LootPack.Rich); }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}

namespace Server.Gumps
{
    using Server.Misc;
    public class FrostAndEmberCraneGump : Gump
    {
        public readonly FrostAndEmberCrane Actor;
        public readonly PlayerMobile Listener;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberCraneGump(FrostAndEmberCrane actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener;
            OffersChoice = listener.Quests.FrostAndEmberStage == FrostAndEmber.CutterIdentified &&
                FrostAndEmberExcavation.CarriedCrate(listener) != null;
            string body = listener.Quests.FrostAndEmberStage == FrostAndEmber.CutterIdentified ?
                (OffersChoice ? "fe.coast.crane.crate" : "fe.coast.crane.empty") : "fe.coast.crane.after";
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.coast.crane.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.coast.crane.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberCoast.RespondCrane(sender.Mobile, this, info.ButtonID); }
    }
    public class FrostAndEmberSealGump : Gump
    {
        public readonly FrostAndEmberMeridianSeal Seal;
        public readonly PlayerMobile Reader;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberSealGump(FrostAndEmberMeridianSeal seal, PlayerMobile reader) : base(100, 80)
        {
            Seal = seal; Reader = reader;
            OffersChoice = seal.Owner == reader && reader.Quests != null &&
                !reader.Quests.FrostAndEmberSocietyRoute &&
                reader.Quests.FrostAndEmberStage == FrostAndEmber.CutterIdentified;
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.coast.seal.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.coast.seal.text")), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.coast.seal.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberCoast.RespondSeal(sender.Mobile, this, info.ButtonID); }
    }
}
