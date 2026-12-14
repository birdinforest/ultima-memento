using System;
using Server;
using Server.Items;

namespace Server.Items
{
    public class FrostAndEmberOathsunder : GiftNoDachi
    {
        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            Stillheart.Menu(from, this, list);
        }
        public override string DisplayNameLocalizationKey => "fe.reward.oathsunder.name";
        public override int InitMinHits => 80;
        public override int InitMaxHits => 160;

        [Constructable]
        public FrostAndEmberOathsunder()
        {
            Name = "Oathsunder";
            Hue = 0;
            ItemID = Stillheart.Sword;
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
        {
            bool ember = Stillheart.Burning(wielder) && wielder.Weapon == this;
            phys = ember ? 30 : 70; cold = ember ? 0 : 30; fire = ember ? 70 : 0; pois = nrgy = chaos = direct = 0;
        }
        internal void RefreshResonance(Mobile wearer)
        {
            var p = wearer as Server.Mobiles.PlayerMobile;
            bool active = p != null && p.Quests != null && (p.Quests.FrostAndEmberVindicator || p.Quests.FrostAndEmberLedgerTitle) && Server.Misc.FrostAndEmber.Enabled;
            Attributes.WeaponSpeed = active ? 35 : 25;
            WeaponAttributes.HitLeechHits = active ? 30 : 20;
            WeaponAttributes.HitLeechMana = active ? 20 : 0;
            WeaponAttributes.UseBestSkill = active ? 1 : 0;
            InvalidateProperties();
        }
        public override void OnAdded(object parent)
        {
            base.OnAdded(parent);
            if (parent is Mobile) { Stillheart.BladeChanged((Mobile)parent); RefreshResonance((Mobile)parent); }
        }
        public override void OnRemoved(object parent)
        {
            base.OnRemoved(parent);
            if (parent is Mobile) { Stillheart.BladeChanged((Mobile)parent); RefreshResonance(null); }
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader); reader.ReadInt();
            if (ItemID == 0x27A2 || ItemID == 0x27ED) { ItemID = Stillheart.Sword; Hue = 0; }
        }
    }
}
