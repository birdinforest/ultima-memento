using Server.Items;

namespace Server.Mobiles
{
    public static class FrostAndEmberWorksCreatureState
    {
        public static void Normalize(BaseCreature creature)
        {
            creature.WhisperHue = 0;
            creature.CanHearGhosts = false;
            creature.CanSwim = false;
            creature.CantWalk = false;
            creature.Hidden = false;
        }
    }

    public class FrostAndEmberWorksWarrior : Brigand
    {
        [Constructable] public FrostAndEmberWorksWarrior() : base()
        {
            SetStr(180); SetDex(120); SetInt(75); SetHits(240); SetDamage(14, 21);
            SetSkill(SkillName.Swords, 95, 105); SetSkill(SkillName.Tactics, 95, 105);
            SetSkill(SkillName.MagicResist, 85, 95);
            FrostAndEmberWorksCreatureState.Normalize(this);
        }
        public FrostAndEmberWorksWarrior(Serial serial) : base(serial) { }
        public override void OnAfterSpawn()
        {
            base.OnAfterSpawn(); Name = "a cultist warrior"; Title = null;
            FrostAndEmberWorksCreatureState.Normalize(this);
            foreach (Layer layer in new[] { Layer.OneHanded, Layer.TwoHanded, Layer.OuterTorso, Layer.Helm })
            { Item old = FindItemOnLayer(layer); if (old != null) old.Delete(); }
            AddItem(new Broadsword()); AddItem(new MetalKiteShield());
            AddItem(new Robe { Hue = 1157 }); AddItem(new PlateHelm { Hue = 1109 });
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); FrostAndEmberWorksCreatureState.Normalize(this); }
    }

    public class FrostAndEmberWorksWizard : EvilMageLord
    {
        [Constructable] public FrostAndEmberWorksWizard() : base()
        { FrostAndEmberWorksCreatureState.Normalize(this); }
        public FrostAndEmberWorksWizard(Serial serial) : base(serial) { }
        public override void OnAfterSpawn()
        {
            base.OnAfterSpawn(); Name = "a cultist arcanist"; Title = null;
            FrostAndEmberWorksCreatureState.Normalize(this);
            Item old = FindItemOnLayer(Layer.OuterTorso);
            if (old != null) old.Delete();
            AddItem(new Robe { Hue = 1157 });
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); FrostAndEmberWorksCreatureState.Normalize(this); }
    }

    public class FrostAndEmberWorksDaemon : Daemon
    {
        [Constructable] public FrostAndEmberWorksDaemon() : base()
        { FrostAndEmberWorksCreatureState.Normalize(this); }
        public FrostAndEmberWorksDaemon(Serial serial) : base(serial) { }
        public override void OnAfterSpawn()
        { base.OnAfterSpawn(); Name = "a transfigured captive"; Title = null;
          FrostAndEmberWorksCreatureState.Normalize(this); }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); FrostAndEmberWorksCreatureState.Normalize(this); }
    }

    public class FrostAndEmberWorksBalron : Balron
    {
        [Constructable] public FrostAndEmberWorksBalron() : base()
        { FrostAndEmberWorksCreatureState.Normalize(this); }
        public FrostAndEmberWorksBalron(Serial serial) : base(serial) { }
        public override void OnAfterSpawn()
        { base.OnAfterSpawn(); Name = "a perfected transfiguration"; Title = null;
          FrostAndEmberWorksCreatureState.Normalize(this); }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); FrostAndEmberWorksCreatureState.Normalize(this); }
    }

    public class FrostAndEmberWorksBloodSubject : BloodElemental
    {
        [Constructable] public FrostAndEmberWorksBloodSubject() : base()
        { FrostAndEmberWorksCreatureState.Normalize(this); }
        public FrostAndEmberWorksBloodSubject(Serial serial) : base(serial) { }
        public override void OnAfterSpawn()
        { base.OnAfterSpawn(); Name = "an unstable blood subject"; Title = null;
          FrostAndEmberWorksCreatureState.Normalize(this); }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); FrostAndEmberWorksCreatureState.Normalize(this); }
    }
}
