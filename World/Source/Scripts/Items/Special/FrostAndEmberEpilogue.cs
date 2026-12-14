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
    public static class FrostAndEmberEpilogue
    {
        public const int CrownTitleChoice = 67;
        public const int SocietyTitleChoice = 68;
        public static readonly Point3D FencePost = new Point3D(3406, 3211, 0);
        public static readonly Tuple<string, int, Point3D>[] Fallen =
        {
            Tuple.Create("lynel", 0xF002, new Point3D(6742, 2895, 3)),
            Tuple.Create("nellie", 0xF003, new Point3D(6740, 2901, 3)),
            Tuple.Create("takilis", 0xF004, new Point3D(6734, 2898, 3)),
            Tuple.Create("ciaphas", 0xF005, new Point3D(6736, 2903, 3))
        };
        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(TileMatrixPatch.FrostAndEmberDirectory) ||
                !File.Exists(Path.Combine(TileMatrixPatch.FrostAndEmberDirectory, "fe-mapdifl1.mul"))) return;
            WorldLayoutSetupState.EnsureOnce("fe-wren-hollis-v1",
                () => World.Mobiles.Values.OfType<FrostAndEmberWrenHollis>().Any(m => !m.Deleted),
                () =>
                {
                    var fence = new FrostAndEmberWrenHollis();
                    fence.MoveToWorld(FencePost, Map.Sosaria);
                    fence.Home = FencePost; fence.Direction = Direction.South;
                });
            foreach (var fallen in Fallen)
            {
                if (!World.Items.Values.OfType<FrostAndEmberFallenBody>().Any(i => !i.Deleted && i.Key == fallen.Item1))
                    new FrostAndEmberFallenBody(fallen.Item1, fallen.Item2).MoveToWorld(fallen.Item3, Map.Sosaria);
            }
        }
        public static bool BritishApplies(EpicCharacter actor, PlayerMobile player)
        {
            return FrostAndEmberStageThree.IsLordBritish(actor) && player != null &&
                player.Quests != null && !player.Quests.FrostAndEmberSocietyRoute &&
                (player.Quests.FrostAndEmberStage >= FrostAndEmber.JarthisDefeated ||
                 player.Quests.FrostAndEmberStage == FrostAndEmber.JarthisJournalTaken && player.Quests.FrostAndEmberShardAwarded);
        }
        public static bool OpenBritish(EpicCharacter actor, PlayerMobile player)
        {
            if (!BritishApplies(actor, player) || !FrostAndEmberStageThree.CanTalk(actor, player)) return false;
            FrostAndEmberAscension.RecoverLostShard(player);
            RecoverUnclaimedOathsunder(player);
            FrostAndEmberMedallion.TryAward(player);
            if (player.Quests.FrostAndEmberStage == FrostAndEmber.JarthisDefeated)
                RecoverJournal(player);
            player.CloseGump(typeof(FrostAndEmberEpilogueGump));
            player.SendGump(new FrostAndEmberEpilogueGump(actor, player));
            return true;
        }
        public static bool CanTalkToFence(FrostAndEmberWrenHollis fence, PlayerMobile player)
        { return FrostAndEmber.Enabled && FrostAndEmberStageThree.CanTalk(fence, player); }
        public static bool OpenFence(FrostAndEmberWrenHollis fence, PlayerMobile player)
        {
            if (!CanTalkToFence(fence, player)) return false;
            if (player.Quests != null && player.Quests.FrostAndEmberSocietyRoute)
            {
                FrostAndEmberAscension.RecoverLostShard(player);
                RecoverUnclaimedOathsunder(player);
                if (player.Quests.FrostAndEmberStage == FrostAndEmber.JarthisDefeated) RecoverJournal(player);
            }
            player.CloseGump(typeof(FrostAndEmberEpilogueGump));
            FrostAndEmberMedallion.TryAward(player);
            player.SendGump(new FrostAndEmberEpilogueGump(fence, player));
            return true;
        }
        public static bool RecoverUnclaimedOathsunder(PlayerMobile player)
        {
            if (player == null || player.Quests == null || !Stillheart.HasRecord(player) ||
                player.Quests.FrostAndEmberOathsunderClaimed ||
                player.Backpack == null) return false;
            var blade = new FrostAndEmberOathsunder();
            if (!player.Backpack.TryDropItem(player, blade, false)) { blade.Delete(); return false; }
            player.Quests.FrostAndEmberOathsunderClaimed = true;
            Stillheart.BladeReceived(player);
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.reward.oathsunder.received"));
            return true;
        }
        public static void GiveSallowNote(PlayerMobile player)
        {
            if (!FrostAndEmber.Enabled || player == null || !player.Alive || player.Quests == null ||
                !player.Quests.FrostAndEmberSocietyRoute ||
                player.Quests.FrostAndEmberStage != FrostAndEmber.JarthisDefeated) return;
            var held = player.Holding as FrostAndEmberSallowNote;
            if (held != null && held.Owner == player) return;
            if (player.Backpack != null && player.Backpack.FindItemsByType<FrostAndEmberSallowNote>(true).Any(i => i.Owner == player)) return;
            var note = new FrostAndEmberSallowNote { Owner = player };
            if (player.Backpack == null || !player.Backpack.TryDropItem(player, note, false))
            { note.Delete(); player.SendMessage(StringCatalog.ResolveByKey(player.Account, "fe.works.journal.full")); return; }
            foreach (var old in World.Items.Values.OfType<FrostAndEmberSallowNote>().Where(i => !i.Deleted && i != note && i.Owner == player).ToList()) old.Delete();
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.epilogue.society.note.found"));
        }
        public static bool HasEvidence(PlayerMobile player)
        { return FrostAndEmberWorks.CarriedJournal(player) != null && FrostAndEmberAscension.CarriedShard(player) != null; }
        public static bool RecoverJournal(PlayerMobile player)
        {
            if (player == null || player.Quests == null ||
                player.Quests.FrostAndEmberStage != FrostAndEmber.JarthisDefeated ||
                FrostAndEmberWorks.CarriedJournal(player) != null || player.Holding != null) return false;
            if (FrostAndEmberWorks.GiveJournal(player) == null) return false;
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.epilogue.journal.recovered"));
            return true;
        }
        public static bool CanRestart(Mobile actor, PlayerMobile player)
        {
            if (player == null || player.Quests == null || player.Quests.FrostAndEmberStage < FrostAndEmber.Completed ||
                !FrostAndEmberStageThree.CanTalk(actor, player)) return false;
            return player.Quests.FrostAndEmberSocietyRoute ? actor is FrostAndEmberWrenHollis :
                actor is EpicCharacter && FrostAndEmberStageThree.IsLordBritish((EpicCharacter)actor);
        }
        public static bool OfferRestart(Mobile sender, FrostAndEmberEpilogueGump gump, int button)
        {
            if (gump == null || gump.Answered || button != 2 || sender != gump.Listener ||
                !CanRestart(gump.Actor, gump.Listener)) return false;
            gump.Answered = true;
            gump.Listener.SendGump(new FrostAndEmberRestartGump(gump.Actor, gump.Listener));
            return true;
        }
        public static bool ConfirmRestart(Mobile sender, FrostAndEmberRestartGump gump, int button)
        {
            if (gump == null || gump.Answered || button != 1 || sender != gump.Listener ||
                !CanRestart(gump.Actor, gump.Listener)) return false;
            gump.Answered = true;
            var player = gump.Listener;
            player.Quests.FrostAndEmberStage = 0;
            player.Quests.FrostAndEmberSocietyRoute = false;
            player.Quests.FrostAndEmberSocietyNamedGlenn = false;
            player.Quests.FrostAndEmberShardAwarded = false;
            foreach (var item in World.Items.Values.Where(i => !i.Deleted && (
                i is FrostAndEmberJarthisJournal && ((FrostAndEmberJarthisJournal)i).Owner == player ||
                i is FrostAndEmberStillheartShard && ((FrostAndEmberStillheartShard)i).Owner == player ||
                i is FrostAndEmberMeridianSeal && ((FrostAndEmberMeridianSeal)i).Owner == player ||
                i is FrostAndEmberSallowCrate && ((FrostAndEmberSallowCrate)i).Owner == player ||
                i is FrostAndEmberSallowNote && ((FrostAndEmberSallowNote)i).Owner == player ||
                i is FrostAndEmberValeStudy && ((FrostAndEmberValeStudy)i).Owner == player)).ToList()) item.Delete();
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.restart.done"));
            FrostAndEmberAchievements.Restart(player);
            return true;
        }
        public static bool Respond(Mobile sender, FrostAndEmberEpilogueGump gump, int button)
        {
            if (button == 2) return OfferRestart(sender, gump, button);
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 ||
                sender == null || !Object.ReferenceEquals(sender, gump.Listener) ||
                gump.Listener.Quests == null || gump.Listener.Quests.FrostAndEmberStage != FrostAndEmber.JarthisDefeated ||
                !HasEvidence(gump.Listener)) return false;
            bool society = gump.Listener.Quests.FrostAndEmberSocietyRoute;
            if (society)
            {
                if (!(gump.Actor is FrostAndEmberWrenHollis) ||
                    !CanTalkToFence((FrostAndEmberWrenHollis)gump.Actor, gump.Listener)) return false;
            }
            else if (!(gump.Actor is EpicCharacter) ||
                !BritishApplies((EpicCharacter)gump.Actor, gump.Listener) ||
                !FrostAndEmberStageThree.CanTalk(gump.Actor, gump.Listener)) return false;
            gump.Answered = true;
            var player = gump.Listener;
            bool firstCompletion = !player.Quests.FrostAndEmberVindicator && !player.Quests.FrostAndEmberLedgerTitle;
            player.Quests.FrostAndEmberStage = FrostAndEmber.Completed;
            if (society)
            {
                player.Quests.FrostAndEmberLedgerTitle = true;
                if (!player.Quests.FrostAndEmberSocietyPaymentClaimed)
                {
                    player.Quests.FrostAndEmberSocietyPaymentClaimed = true;
                    player.AddToBackpack(new Gold(2000));
                }
            }
            else player.Quests.FrostAndEmberVindicator = true;
            FrostAndEmberMedallion.TryAward(player);
            FrostAndEmberAchievements.Sync(player);
            player.RefreshSkillCap();
            if (firstCompletion) Stillheart.FirstEnding(player);
            if (firstCompletion)
                player.SendMessage(0x59, StringCatalog.ResolveByKey(player.Account, "fe.epilogue.skill.cap"));
            foreach (var item in World.Items.Values.Where(i => !i.Deleted &&
                (i is FrostAndEmberJarthisJournal && ((FrostAndEmberJarthisJournal)i).Owner == player ||
                 i is FrostAndEmberStillheartShard && ((FrostAndEmberStillheartShard)i).Owner == player ||
                 i is FrostAndEmberMeridianSeal && ((FrostAndEmberMeridianSeal)i).Owner == player ||
                 i is FrostAndEmberSallowCrate && ((FrostAndEmberSallowCrate)i).Owner == player ||
                 i is FrostAndEmberSallowNote && ((FrostAndEmberSallowNote)i).Owner == player ||
                 i is FrostAndEmberValeStudy && ((FrostAndEmberValeStudy)i).Owner == player)).ToList()) item.Delete();
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account,
                society ? "fe.epilogue.society.recorded" : "fe.epilogue.crown.recorded"));
            player.PlaySound(0x5B4);
            return true;
        }
    }
}

namespace Server.Items
{
    using Server.Misc;

    public class FrostAndEmberSallowNote : Item
    {
        public Mobile Owner { get; set; }
        [Constructable] public FrostAndEmberSallowNote() : base(0x14F0)
        { Name = "a folded note"; Weight = 1.0; LootType = LootType.Blessed; }
        public FrostAndEmberSallowNote(Serial serial) : base(serial) { }
        public override bool OnDragLift(Mobile from) { return from == Owner && base.OnDragLift(from); }
        public override bool OnDroppedToWorld(Mobile from, Point3D p) { return false; }
        public override bool OnDroppedToMobile(Mobile from, Mobile target) { return false; }
        public override bool OnDroppedInto(Mobile from, Container target, Point3D p)
        { return from == Owner && target == from.Backpack && base.OnDroppedInto(from, target, p); }
        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (player == null || Owner != player || player.Backpack == null || !IsChildOf(player.Backpack)) return;
            if (player.Quests.FrostAndEmberSocietyRoute)
                FrostAndEmberJournal.Record(player, FrostAndEmberDiscovery.SallowNote);
            player.SendGump(new FrostAndEmberDialogueGump(player, "fe.epilogue.society.note.name", "fe.epilogue.society.note.body"));
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); writer.Write(Owner); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Owner = reader.ReadMobile(); LootType = LootType.Blessed; }
    }

    public class FrostAndEmberFallenBody : Item
    {
        public string Key { get; private set; }
        public FrostAndEmberFallenBody(string key, int itemId) : base(itemId)
        { Key = key; Name = "a fallen Ember Vanguard"; Movable = false; }
        public FrostAndEmberFallenBody(Serial serial) : base(serial) { }
        public override bool Decays => false;
        public override bool OnDragLift(Mobile from) { return false; }
        public override bool ForceShowProperties => true;
        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (player == null || player.Map != Map || !player.InRange(GetWorldLocation(), 3) || !player.InLOS(this)) return;
            FrostAndEmberDiscovery discovery;
            switch (Key)
            {
                case "lynel": discovery = FrostAndEmberDiscovery.Lynel; break;
                case "nellie": discovery = FrostAndEmberDiscovery.Nellie; break;
                case "takilis": discovery = FrostAndEmberDiscovery.Takilis; break;
                case "ciaphas": discovery = FrostAndEmberDiscovery.Ciaphas; break;
                default: discovery = FrostAndEmberDiscovery.None; break;
            }
            FrostAndEmberJournal.Record(player, discovery);
            player.SendGump(new FrostAndEmberDialogueGump(player, "fe.fallen.name", "fe.fallen." + Key));
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); writer.Write(Key); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Key = reader.ReadString(); Movable = false; }
    }
}

namespace Server.Mobiles
{
    public class FrostAndEmberWrenHollis : BasePerson
    {
        [Constructable] public FrostAndEmberWrenHollis() : base()
        {
            Name = "Wren Hollis"; Title = "the fence";
            Female = true; Body = 0x191; Hue = Utility.RandomSkinColor();
            AI = AIType.AI_Citizen; SetStr(60); SetDex(60); SetInt(80); SetHits(60);
            AddItem(new FancyShirt { Hue = 0x455 }); AddItem(new LongPants { Hue = 0x497 });
            AddItem(new Boots { Hue = 0x497 });
            Blessed = true; CantWalk = true; FightMode = FightMode.None;
        }
        public FrostAndEmberWrenHollis(Serial serial) : base(serial) { }
        public override bool InitialInnocent => true;
        public override bool IsInvulnerable => true;
        public override bool OnBeforeDeath() { Hits = HitsMax; return false; }
        public override void GenerateLoot() { }
        public override void GenerateLoot(bool spawning) { }
        public override bool TryTalk(PlayerMobile from)
        { return Server.Misc.FrostAndEmberEpilogue.OpenFence(this, from); }
        public override void GetContextMenuEntries(Mobile from, List<ContextMenuEntry> list)
        { base.GetContextMenuEntries(from, list); list.Add(new TalkEntry(from as PlayerMobile, this)); }
        private sealed class TalkEntry : ContextMenuEntry
        {
            private readonly PlayerMobile _player; private readonly FrostAndEmberWrenHollis _fence;
            public TalkEntry(PlayerMobile player, FrostAndEmberWrenHollis fence) : base(6146, 3)
            { _player = player; _fence = fence; }
            public override void OnClick() { if (_player != null) _fence.TryTalk(_player); }
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Blessed = true; CantWalk = true; FightMode = FightMode.None; }
    }
}

namespace Server.Gumps
{
    using Server.Misc;
    public class FrostAndEmberEpilogueGump : Gump
    {
        public readonly Mobile Actor;
        public readonly PlayerMobile Listener;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberEpilogueGump(Mobile actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener;
            bool society = listener.Quests.FrostAndEmberSocietyRoute;
            int stage = listener.Quests.FrostAndEmberStage;
            OffersChoice = stage == FrostAndEmber.JarthisDefeated &&
                society == (actor is FrostAndEmberWrenHollis) && FrostAndEmberEpilogue.HasEvidence(listener);
            string prefix = society ? "fe.epilogue.society" : "fe.epilogue.crown";
            string body = stage >= FrostAndEmber.Completed ? prefix + ".after" :
                OffersChoice ? prefix + ".body" : prefix + ".missing";
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, prefix + ".name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, prefix + ".choice")), false, false);
            }
            else if (stage >= FrostAndEmber.Completed && FrostAndEmberEpilogue.CanRestart(actor, listener))
            {
                AddButton(25, 330, 4005, 4007, 2, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.restart.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberEpilogue.Respond(sender.Mobile, this, info.ButtonID); }
    }
}

namespace Server.Gumps
{
    using Server.Misc;
    public class FrostAndEmberRestartGump : Gump
    {
        public readonly Mobile Actor;
        public readonly PlayerMobile Listener;
        public bool Answered;
        public FrostAndEmberRestartGump(Mobile actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener;
            AddPage(0); AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.restart.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.restart.body")), true, true);
            AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
            AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.restart.confirm")), false, false);
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        { if (sender != null && info != null) FrostAndEmberEpilogue.ConfirmRestart(sender.Mobile, this, info.ButtonID); }
    }
}
