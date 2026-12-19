using System;
using System.IO;
using System.Linq;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Misc;
using Server.Network;

namespace Server.Misc
{
    // Crown route: Nell cannot find an intake record for the special shipment.
    public static class FrostAndEmberWorkshop
    {
        public static readonly Point3D ClerkPost = new Point3D(7053, 3599, 0);
        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled) return;
            string directory = TileMatrixPatch.FrostAndEmberDirectory;
            if (String.IsNullOrEmpty(directory) ||
                !File.Exists(Path.Combine(directory, "fe-mapdifl1.mul"))) return;
            WorldLayoutSetupState.EnsureOnce("fe-workshop-nell-v1",
                () => World.Mobiles.Values.OfType<FrostAndEmberNell>().Any(m => !m.Deleted),
                () =>
                {
                    var clerk = new FrostAndEmberNell();
                    clerk.Home = ClerkPost;
                    clerk.MoveToWorld(ClerkPost, Map.Sosaria);
                    clerk.Direction = Direction.West;
                });
        }
        public static bool Respond(Mobile sender, FrostAndEmberNellGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 ||
                !FrostAndEmber.Enabled || sender == null || !Object.ReferenceEquals(sender, gump.Listener) ||
                gump.Listener.Quests == null || gump.Listener.Quests.FrostAndEmberSocietyRoute ||
                gump.Listener.Quests.FrostAndEmberStage != gump.Stage ||
                !FrostAndEmberStageThree.CanTalk(gump.Actor, gump.Listener)) return false;
            string notice;
            if (gump.Stage == FrostAndEmber.CouncilAudienceHeld)
            {
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.LornmereLeadNoted;
                notice = "fe.workshop.nell.recorded";
            }
            else if (gump.Stage == FrostAndEmber.FoundingAccountHeard)
            {
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.FoundingRecordsExamined;
                GiveStudy(gump.Listener);
                notice = "fe.workshop.nell.founding.recorded";
            }
            else if (gump.Stage == FrostAndEmber.DirectorRecognised)
            {
                gump.Listener.Quests.FrostAndEmberStage = FrostAndEmber.MeridianLeadNoted;
                notice = "fe.workshop.nell.meridian.recorded";
            }
            else return false;
            gump.Answered = true;
            gump.Listener.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Listener.Account, notice));
            gump.Listener.PlaySound(0x3D);
            return true;
        }

        public static FrostAndEmberValeStudy CarriedStudy(PlayerMobile player)
        {
            if (player == null || player.Backpack == null) return null;
            return player.Backpack.FindItemByType(typeof(FrostAndEmberValeStudy), true) as FrostAndEmberValeStudy;
        }

        public static bool HasStudy(PlayerMobile player)
        {
            if (CarriedStudy(player) != null) return true;
            if (player == null) return false;
            Container bank = player.FindBankNoCreate();
            return bank != null && bank.FindItemByType(typeof(FrostAndEmberValeStudy), true) != null;
        }

        public static void GiveStudy(PlayerMobile player)
        {
            if (player == null || player.Deleted || HasStudy(player)) return;
            foreach (var stray in World.Items.Values.OfType<FrostAndEmberValeStudy>().Where(i =>
                !i.Deleted && i.Owner == player && i.Parent == null).ToList()) stray.Delete();
            var study = new FrostAndEmberValeStudy { Owner = player };
            if (player.Backpack == null || !player.Backpack.TryDropItem(player, study, false))
                study.MoveToWorld(player.Location, player.Map);
            player.SendMessage(StringCatalog.ResolveByKey(player.Account, "fe.workshop.nell.study.received"));
        }
    }
}

namespace Server.Mobiles
{
    public class FrostAndEmberNell : FrostAndEmberCouncilActor
    {
        [Constructable] public FrostAndEmberNell() : base("fe.workshop.nell.name", true) { }
        public FrostAndEmberNell(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); }
        public override bool TryTalk(PlayerMobile from)
        {
            if (!Server.Misc.FrostAndEmber.Enabled || !Server.Misc.FrostAndEmberStageThree.CanTalk(this, from)) return false;
            if (from.Quests != null && !from.Quests.FrostAndEmberSocietyRoute &&
                from.Quests.FrostAndEmberStage == Server.Misc.FrostAndEmber.FoundingRecordsExamined)
                Server.Misc.FrostAndEmberWorkshop.GiveStudy(from);
            from.CloseGump(typeof(FrostAndEmberNellGump));
            from.SendGump(new FrostAndEmberNellGump(this, from));
            return true;
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberValeStudy : Item
    {
        public Mobile Owner { get; set; }
        [Constructable] public FrostAndEmberValeStudy() : base(0x0E34)
        {
            Name = "a charcoal study of Director Lucan Vale";
            Weight = 1.0; LootType = LootType.Blessed;
        }
        public FrostAndEmberValeStudy(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.workshop.nell.study.name";
        public override void OnDoubleClick(Mobile from)
        {
            if (from != null && from.Backpack != null && IsChildOf(from.Backpack))
                from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.workshop.nell.study.description"));
        }
        public override void Serialize(GenericWriter writer)
        { base.Serialize(writer); writer.Write(0); writer.Write(Owner); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Owner = reader.ReadMobile(); }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberNellGump : Gump
    {
        public readonly FrostAndEmberNell Actor;
        public readonly PlayerMobile Listener;
        public readonly bool OffersChoice;
        public readonly int Stage;
        public bool Answered;
        public FrostAndEmberNellGump(FrostAndEmberNell actor, PlayerMobile listener) : base(100, 80)
        {
            Actor = actor; Listener = listener;
            int stage = listener.Quests.FrostAndEmberStage;
            Stage = stage;
            OffersChoice = !listener.Quests.FrostAndEmberSocietyRoute &&
                (stage == FrostAndEmber.CouncilAudienceHeld || stage == FrostAndEmber.FoundingAccountHeard ||
                stage == FrostAndEmber.DirectorRecognised);
            string body = listener.Quests.FrostAndEmberSocietyRoute || stage < FrostAndEmber.CouncilAudienceHeld ?
                "fe.workshop.nell.early" : stage == FrostAndEmber.DirectorRecognised ?
                "fe.workshop.nell.meridian" : stage >= FrostAndEmber.MeridianLeadNoted ?
                "fe.workshop.nell.meridian.reminder" : stage == FrostAndEmber.FoundingAccountHeard ?
                "fe.workshop.nell.founding" : stage >= FrostAndEmber.FoundingRecordsExamined ?
                "fe.workshop.nell.founding.reminder" : OffersChoice ? "fe.workshop.nell.account" :
                "fe.workshop.nell.reminder";
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, "fe.workshop.nell.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account, body)), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(listener.Account,
                    stage == FrostAndEmber.DirectorRecognised ? "fe.workshop.nell.meridian.choice" :
                    stage == FrostAndEmber.FoundingAccountHeard ? "fe.workshop.nell.founding.choice" :
                    "fe.workshop.nell.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberWorkshop.Respond(sender.Mobile, this, info.ButtonID);
        }
    }
}
