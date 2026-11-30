using System;
using Server;
using Server.Items;

namespace Server.Items
{
    public class FrostAndEmberOathsunder : GiftNoDachi
    {
        public override string DisplayNameLocalizationKey => "fe.reward.oathsunder.name";
        public override int InitMinHits => 80;
        public override int InitMaxHits => 160;

        [Constructable]
        public FrostAndEmberOathsunder()
        {
            Name = "Oathsunder";
            Hue = 0x497;
            Attributes.WeaponDamage = 40;
            Attributes.WeaponSpeed = 25;
            Attributes.AttackChance = 15;
            Attributes.SpellChanneling = 1;
            Attributes.BonusStr = 5;
            WeaponAttributes.HitColdArea = 40;
            WeaponAttributes.HitLeechHits = 20;
            WeaponAttributes.HitLowerDefend = 25;
            WeaponAttributes.SelfRepair = 3;
            WeaponAttributes.ResistColdBonus = 15;
            ArtifactLevel = ArtifactLevel.StandardArtefact;
            Server.Misc.Arty.ArtySetup(this, 15, "");
        }
        public FrostAndEmberOathsunder(Serial serial) : base(serial) { }
        public override void AddNameProperties(ObjectPropertyList list)
        {
            base.AddNameProperties(list);
            AddLocalizedProperty(list, "fe.reward.oathsunder.description");
        }
        public override void GetDamageTypes(Mobile wielder, out int phys, out int fire, out int cold,
            out int pois, out int nrgy, out int chaos, out int direct)
        { phys = 70; cold = 30; fire = pois = nrgy = chaos = direct = 0; }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}
