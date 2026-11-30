using System;
using System.IO;
using System.Linq;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Network;

namespace Server.Misc
{
    public static class FrostAndEmberMeridian
    {
        public static readonly Point3D DeskPost = new Point3D(7044, 3593, 0);
        public static void PlaceEncounter()
        {
            if (!FrostAndEmber.Enabled || String.IsNullOrEmpty(TileMatrixPatch.FrostAndEmberDirectory) ||
                !File.Exists(Path.Combine(TileMatrixPatch.FrostAndEmberDirectory, "fe-mapdifl1.mul"))) return;
            WorldLayoutSetupState.EnsureOnce("fe-vale-meridian-desk-v1",
                () => World.Items.Values.OfType<FrostAndEmberValeDesk>().Any(i => !i.Deleted),
                () => new FrostAndEmberValeDesk().MoveToWorld(DeskPost, Map.Sosaria));
        }
        public static bool CanRead(FrostAndEmberValeDesk desk, PlayerMobile reader)
        {
            return FrostAndEmber.Enabled && desk != null && !desk.Deleted && desk.Parent == null &&
                reader != null && !reader.Deleted && reader.Alive && reader.Quests != null &&
                reader.Map == desk.Map && reader.InRange(desk.Location, 2) &&
                Math.Abs(reader.Z - desk.Z) <= 12 && reader.CanSee(desk) && reader.InLOS(desk);
        }
        public static bool Respond(Mobile sender, FrostAndEmberMeridianGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersChoice || button != 1 ||
                sender == null || !Object.ReferenceEquals(sender, gump.Reader) ||
                !CanRead(gump.Desk, gump.Reader) || gump.Reader.Quests.FrostAndEmberSocietyRoute ||
                gump.Reader.Quests.FrostAndEmberStage != FrostAndEmber.MeridianLeadNoted)
                return false;
            gump.Answered = true;
            gump.Reader.Quests.FrostAndEmberStage = FrostAndEmber.MeridianFolioCopied;
            gump.Reader.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Reader.Account, "fe.meridian.desk.recorded"));
            gump.Reader.PlaySound(0x3D);
            return true;
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberValeDesk : Item
    {
        [Constructable] public FrostAndEmberValeDesk() : base(0x118D)
        { Name = "the Director's writing desk"; Movable = false; }
        public FrostAndEmberValeDesk(Serial serial) : base(serial) { }
        public override string DisplayNameLocalizationKey => "fe.meridian.desk.name";
        public override bool Decays => false;
        public override void OnDoubleClick(Mobile from)
        {
            var reader = from as PlayerMobile;
            if (!FrostAndEmberMeridian.CanRead(this, reader)) return;
            if (reader.Quests.FrostAndEmberSocietyRoute ||
                reader.Quests.FrostAndEmberStage < FrostAndEmber.MeridianLeadNoted)
            {
                reader.SendMessage(StringCatalog.ResolveByKey(reader.Account, "fe.meridian.desk.locked"));
                return;
            }
            reader.CloseGump(typeof(FrostAndEmberMeridianGump));
            reader.SendGump(new FrostAndEmberMeridianGump(this, reader));
        }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Movable = false; }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberMeridianGump : Gump
    {
        public readonly FrostAndEmberValeDesk Desk;
        public readonly PlayerMobile Reader;
        public readonly bool OffersChoice;
        public bool Answered;
        public FrostAndEmberMeridianGump(FrostAndEmberValeDesk desk, PlayerMobile reader) : base(100, 80)
        {
            Desk = desk; Reader = reader;
            OffersChoice = !reader.Quests.FrostAndEmberSocietyRoute &&
                reader.Quests.FrostAndEmberStage == FrostAndEmber.MeridianLeadNoted;
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.meridian.desk.name")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account,
                OffersChoice ? "fe.meridian.desk.folio" : "fe.meridian.desk.reminder")), true, true);
            if (OffersChoice)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account,
                    "fe.meridian.desk.choice")), false, false);
            }
        }
        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberMeridian.Respond(sender.Mobile, this, info.ButtonID);
        }
    }
}
