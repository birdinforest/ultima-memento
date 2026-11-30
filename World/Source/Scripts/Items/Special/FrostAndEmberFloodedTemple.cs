using System;
using System.Collections.Generic;
using System.Linq;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    public static class FrostAndEmberFloodedTemple
    {
        public static readonly Point3D StrongboxPost = new Point3D(2473, 859, 0);
        public static readonly Point3D GuardianPost = new Point3D(2477, 866, 0);
        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled) return;
            WorldLayoutSetupState.EnsureOnce("fe-flooded-temple-strongbox-v1",
                () => World.Items.Values.OfType<FrostAndEmberStrongbox>().Any(i => !i.Deleted),
                () => new FrostAndEmberStrongbox().MoveToWorld(StrongboxPost, Map.SerpentIsland));
            WorldLayoutSetupState.EnsureOnce("fe-flooded-temple-guardian-v1",
                () => World.Items.Values.OfType<PremiumSpawner>().Any(s => !s.Deleted &&
                    s.CreaturesName != null && s.CreaturesName.Contains("FrostAndEmberDrownedAbomination")),
                () =>
                {
                    var spawner = new PremiumSpawner();
                    spawner.Name = "Flooded Temple guardian spawner";
                    spawner.CreaturesName = new List<string> { "FrostAndEmberDrownedAbomination" };
                    spawner.Count = 1; spawner.HomeRange = 4; spawner.WalkingRange = 4;
                    spawner.MinDelay = TimeSpan.FromMinutes(30);
                    spawner.MaxDelay = TimeSpan.FromMinutes(45);
                    spawner.MoveToWorld(GuardianPost, Map.SerpentIsland);
                    spawner.Respawn();
                });
        }
        public static bool CanRead(FrostAndEmberStrongbox box, PlayerMobile reader)
        {
            return FrostAndEmber.Enabled && box != null && !box.Deleted && box.Parent == null &&
                reader != null && !reader.Deleted && reader.Alive && reader.Quests != null &&
                reader.Map == box.Map && reader.InRange(box.Location, 3) &&
                Math.Abs(reader.Z - box.Z) <= 12 && reader.CanSee(box) && reader.InLOS(box);
        }
        public static bool Respond(Mobile sender, FrostAndEmberStrongboxGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 ||
                sender == null || !Object.ReferenceEquals(sender, gump.Reader) ||
                !CanRead(gump.Box, gump.Reader) ||
                gump.Reader.Quests.FrostAndEmberStage != FrostAndEmber.TravellerMet ||
                gump.Reader.Quests.FrostAndEmberSocietyRoute != gump.Society) return false;
            gump.Answered = true;
            gump.Reader.Quests.FrostAndEmberStage = FrostAndEmber.WorkshopRemainsFound;
            gump.Reader.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Reader.Account, "fe.temple.strongbox.recorded"));
            gump.Reader.PlaySound(0x3D);
            return true;
        }
    }
}

namespace Server.Mobiles
{
    // Malrec's failed experiment guards the laboratory; killing it is not required for the journal.
    public class FrostAndEmberDrownedAbomination : BaseCreature
    {
        private DateTime _nextPulse = DateTime.UtcNow + TimeSpan.FromSeconds(8);
        [Constructable]
        public FrostAndEmberDrownedAbomination() : base(AIType.AI_Melee, FightMode.Closest, 10, 1, 0.2, 0.4)
        { Configure(); }
        public FrostAndEmberDrownedAbomination(Serial serial) : base(serial) { }
        private void Configure()
        {
            Name = "the Drowned Abomination"; Body = 69; Hue = 0x42A; BaseSoundID = 684;
            SetStr(450, 500); SetDex(90, 110); SetInt(60, 80);
            SetHits(1800, 2200); SetDamage(24, 32);
            SetDamageType(ResistanceType.Physical, 60); SetDamageType(ResistanceType.Cold, 40);
            SetResistance(ResistanceType.Physical, 50, 55); SetResistance(ResistanceType.Fire, 30, 35);
            SetResistance(ResistanceType.Cold, 70, 75); SetResistance(ResistanceType.Poison, 60, 65);
            SetResistance(ResistanceType.Energy, 40, 45);
            SetSkill(SkillName.FistFighting, 105); SetSkill(SkillName.Tactics, 105);
            SetSkill(SkillName.MagicResist, 95); SetSkill(SkillName.Anatomy, 90);
            Fame = 16000; Karma = -16000; VirtualArmor = 45;
        }
        public override void OnBeforeSpawn(Point3D location, Map map)
        { base.OnBeforeSpawn(location, map); if (IsParagon) IsParagon = false; }
        public override void OnAfterSpawn()
        { base.OnAfterSpawn(); if (IsParagon) IsParagon = false; Configure(); }
        public override void GenerateLoot() { AddLoot(LootPack.FilthyRich); AddLoot(LootPack.Rich); }
        public override void OnThink()
        {
            base.OnThink();
            Mobile target = Combatant as Mobile;
            if (!Alive || Deleted || Map == null || Map == Map.Internal || target == null ||
                DateTime.UtcNow < _nextPulse || !InRange(target, 6)) return;
            _nextPulse = DateTime.UtcNow + TimeSpan.FromSeconds(Utility.RandomMinMax(12, 16));
            Emote("*frost crackles across its swollen flesh*");
            PlaySound(0x10B);
            Map map = Map;
            Timer.DelayCall(TimeSpan.FromSeconds(1.5), () => ColdPulse(map));
        }
        private void ColdPulse(Map map)
        {
            if (Deleted || !Alive || Map != map || map == null || map == Map.Internal) return;
            Point3D centre = Location;
            Effects.SendLocationEffect(centre, map, 0x3709, 30, 10, 0x480, 0);
            var victims = new List<Mobile>();
            IPooledEnumerable nearby = map.GetMobilesInRange(centre, 3);
            foreach (Mobile mobile in nearby)
            {
                if (mobile == this || mobile.Deleted || !mobile.Alive || mobile.Blessed || mobile.Map != map ||
                    Math.Abs(mobile.Z - centre.Z) > 12 || !InLOS(mobile) || !CanBeHarmful(mobile) ||
                    mobile.AccessLevel > AccessLevel.Player) continue;
                var creature = mobile as BaseCreature;
                Mobile master = creature == null ? null : creature.Controlled ? creature.ControlMaster :
                    creature.Summoned ? creature.SummonMaster : null;
                if (mobile.Player || (master != null && master.Player && master.AccessLevel == AccessLevel.Player))
                    victims.Add(mobile);
            }
            nearby.Free();
            foreach (Mobile mobile in victims)
            {
                DoHarmful(mobile, true);
                AOS.Damage(mobile, this, Utility.RandomMinMax(25, 35), 0, 0, 100, 0, 0);
            }
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}

namespace Server.Items
{
    public class FrostAndEmberStrongbox : Item
    {
        [Constructable] public FrostAndEmberStrongbox() : base(0x0E80)
        {
            Name = StringCatalog.TryResolveByKey("en", "fe.temple.strongbox.name") ?? "a forced strongbox";
            Hue = 0x454; Movable = false;
        }
        public FrostAndEmberStrongbox(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.temple.strongbox.name";
        public override bool Decays => false;
        public override bool OnDragLift(Mobile from) { return false; }
        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (!FrostAndEmberFloodedTemple.CanRead(this, player)) return;
            if (player.Quests.FrostAndEmberStage < FrostAndEmber.TravellerMet)
            {
                player.SendMessage(StringCatalog.ResolveByKey(player.Account, "fe.temple.strongbox.early"));
                return;
            }
            player.CloseGump(typeof(FrostAndEmberStrongboxGump));
            player.SendGump(new FrostAndEmberStrongboxGump(this, player));
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberStrongboxGump : Gump
    {
        public readonly FrostAndEmberStrongbox Box;
        public readonly PlayerMobile Reader;
        public readonly bool Society;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberStrongboxGump(FrostAndEmberStrongbox box, PlayerMobile reader) : base(100, 80)
        {
            Box = box; Reader = reader; Society = reader.Quests.FrostAndEmberSocietyRoute;
            OffersChoice = reader.Quests.FrostAndEmberStage == FrostAndEmber.TravellerMet;
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.temple.strongbox.title")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account,
                Society ? "fe.temple.strongbox.society" : "fe.temple.strongbox.crown")), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.temple.strongbox.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberFloodedTemple.Respond(sender.Mobile, this, info.ButtonID);
        }
    }
}
