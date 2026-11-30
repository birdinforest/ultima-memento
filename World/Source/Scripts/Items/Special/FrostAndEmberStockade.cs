using System;
using System.Collections.Generic;
using System.Linq;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;
using Server.Misc;
using Server.Network;

namespace Server.Misc
{
    public static class FrostAndEmberStockade
    {
        public static readonly Point3D PapersPosition = new Point3D(3006, 373, 6);

        public static readonly int[,] Layout =
        {
            {0x07CD,3041,382,0,0x0},
            {0x07CD,3041,383,0,0x0},
            {0x07CD,3041,384,0,0x0},
            {0x07CD,3042,382,0,0x0},
            {0x07CD,3042,383,0,0x0},
            {0x07CD,3042,384,0,0x0},
            {0x07CD,3043,382,0,0x0},
            {0x07CD,3043,383,0,0x0},
            {0x07CD,3043,384,0,0x0},
            {0x07CD,3044,382,0,0x0},
            {0x07CD,3044,383,0,0x0},
            {0x07CD,3044,384,0,0x0},
            {0x07CD,3045,382,0,0x0},
            {0x07CD,3045,383,0,0x0},
            {0x07CD,3045,384,0,0x0},
            {0x07CD,3046,382,0,0x0},
            {0x07CD,3046,383,0,0x0},
            {0x07CD,3046,384,0,0x0},
            {0x07CD,3047,382,0,0x0},
            {0x07CD,3047,383,0,0x0},
            {0x07CD,3047,384,0,0x0},
            {0x07CD,3048,382,0,0x0},
            {0x07CD,3048,383,0,0x0},
            {0x07CD,3048,384,0,0x0},
            {0x07CD,3049,380,0,0x0},
            {0x07CD,3049,381,0,0x0},
            {0x07CD,3049,382,0,0x0},
            {0x07CD,3049,383,0,0x0},
            {0x07CD,3049,384,0,0x0},
            {0x07CD,3049,385,0,0x0},
            {0x07CD,3049,386,0,0x0},
            {0x07CD,3050,380,0,0x0},
            {0x07CD,3050,381,0,0x0},
            {0x07CD,3050,382,0,0x0},
            {0x07CD,3050,383,0,0x0},
            {0x07CD,3050,384,0,0x0},
            {0x07CD,3050,385,0,0x0},
            {0x07CD,3050,386,0,0x0},
            {0x07CD,3051,380,0,0x0},
            {0x07CD,3051,381,0,0x0},
            {0x07CD,3051,382,0,0x0},
            {0x07CD,3051,383,0,0x0},
            {0x07CD,3051,384,0,0x0},
            {0x07CD,3051,385,0,0x0},
            {0x07CD,3051,386,0,0x0},
            {0x07CD,3052,380,0,0x0},
            {0x07CD,3052,381,0,0x0},
            {0x07CD,3052,382,0,0x0},
            {0x07CD,3052,383,0,0x0},
            {0x07CD,3052,384,0,0x0},
            {0x07CD,3052,385,0,0x0},
            {0x07CD,3052,386,0,0x0},
            {0x0143,3041,384,-2,0x0},
            {0x0143,3042,384,-2,0x0},
            {0x0143,3043,384,-2,0x0},
            {0x0143,3044,384,-2,0x0},
            {0x0143,3045,384,-2,0x0},
            {0x0143,3046,384,-2,0x0},
            {0x0143,3047,384,-2,0x0},
            {0x0143,3048,384,-2,0x0},
            {0x0143,3049,386,-2,0x0},
            {0x0143,3050,386,-2,0x0},
            {0x0143,3051,386,-2,0x0},
            {0x0142,3052,380,-2,0x0},
            {0x0142,3052,381,-2,0x0},
            {0x0142,3052,382,-2,0x0},
            {0x0142,3052,383,-2,0x0},
            {0x0142,3052,384,-2,0x0},
            {0x0142,3052,385,-2,0x0},
            {0x0142,3052,386,-2,0x0},
            {0x0143,3052,386,-2,0x0},
            {0x03A5,3045,381,-4,0x0},
            {0x03AA,3045,381,1,0x0},
            {0x03A5,3048,381,-4,0x0},
            {0x03AA,3048,381,1,0x0},
            {0x03A5,3045,385,-4,0x0},
            {0x03AA,3045,385,1,0x0},
            {0x03A5,3048,385,-4,0x0},
            {0x03AA,3048,385,1,0x0},
            {0x03A5,3049,379,-4,0x0},
            {0x03AA,3049,379,1,0x0},
            {0x03A5,3053,380,-4,0x0},
            {0x03AA,3053,380,1,0x0},
            {0x03A5,3053,386,-4,0x0},
            {0x03AA,3053,386,1,0x0},
            {0x03A5,3049,387,-4,0x0},
            {0x03AA,3049,387,1,0x0},
            {0x0A25,3053,380,6,0x0},
            {0x0A25,3053,386,6,0x0},
            {0x0E3C,3050,380,1,0x0},
            {0x0E3C,3050,380,7,0x0},
            {0x0E3C,3051,380,1,0x0},
            {0x0E77,3052,380,1,0x0},
            {0x09AA,3049,380,1,0x0},
            {0x14F8,3052,385,1,0x0},
            {0x0E3C,3039,380,0,0x0},
            {0x0E3C,3040,380,0,0x0},
            {0x0E3C,3039,380,6,0x0},
            {0x0E3D,3041,380,0,0x0},
            {0x0E77,3038,380,0,0x0},
            {0x175D,3040,380,6,0x455},
            {0x0891,3037,381,0,0x0},
            {0x175D,3005,373,6,0x455},
            {0x1854,3012,374,46,0x0}
        };

        public static void PlaceEncounter()
        {
            if (!TryConvertSpawns())
                Timer.DelayCall(TimeSpan.FromMinutes(1), () => TryConvertSpawns());
            WorldLayoutSetupState.EnsureOnce("frost-and-ember-stockade-dock-v1",
                () => World.Items.Values.OfType<FrostAndEmberStockadeDecor>().Any(p => !p.Deleted) ||
                      World.Items.Values.OfType<FrostAndEmberShippingPapers>().Any(p => !p.Deleted), PlaceDock);
        }

        // Startup world building can create config spawners after ServerStarted.
        // Do not record the one-time conversion marker while the area is still empty.
        private static bool TryConvertSpawns()
        {
            if (World.Items.Values.OfType<WorldLayoutSetupState>().Any(i => !i.Deleted && i.Key == "frost-and-ember-stockade-spawns-v1"))
                return true;
            if (!World.Items.Values.OfType<PremiumSpawner>().Any(s => !s.Deleted && s.Map == Map.Sosaria && s.Parent == null && InArea(s.Location)))
                return false;
            WorldLayoutSetupState.EnsureOnce("frost-and-ember-stockade-spawns-v1", () => false, ConvertCampSpawners);
            return true;
        }

        public static bool InArea(IPoint3D p)
        {
            return p.X >= 2979 && p.X <= 3045 && p.Y >= 351 && p.Y <= 421;
        }

        public static bool IsCampBrigandSpawner(PremiumSpawner spawner)
        {
            return spawner != null && !spawner.Deleted && spawner.Map == Map.Sosaria && spawner.Parent == null &&
                InArea(spawner.Location) && spawner.CreaturesName != null && spawner.CreaturesName.Count > 0 &&
                spawner.CreaturesName.All(n => n != null && n.Trim().Equals("brigand", StringComparison.OrdinalIgnoreCase));
        }

        public static void ConvertCampSpawners()
        {
            var spawners = World.Items.Values.OfType<PremiumSpawner>().Where(IsCampBrigandSpawner).ToList();
            foreach (var spawner in spawners)
            {
                spawner.CreaturesName = new List<string> { "ProgressStockadeCultist", "ProgressStockadeCultist", "ProgressStockadeAdept" };
                spawner.Team = 0;
                spawner.Respawn();
            }
            Console.WriteLine("Frost and Ember: converted {0} brigand stockade spawners.", spawners.Count);
        }

        private static void PlaceDock()
        {
            for (int i = 0; i < Layout.GetLength(0); i++)
                new FrostAndEmberStockadeDecor(Layout[i, 0], Layout[i, 4]).MoveToWorld(
                    new Point3D(Layout[i, 1], Layout[i, 2], Layout[i, 3]), Map.Sosaria);
            new FrostAndEmberShippingPapers().MoveToWorld(PapersPosition, Map.Sosaria);
            RestoreDockSpawnersAfterBuild();
        }

        public static void RestoreDockSpawnersAfterBuild()
        {
            if (!FrostAndEmber.Enabled)
                return;
            if (!World.Items.Values.OfType<ProgressStockadeSpawner>().Any(s => !s.Deleted &&
                s.Map == Map.Sosaria && s.X == 3040 && s.Y == 382))
            {
                var shore = new ProgressStockadeSpawner();
                shore.MoveToWorld(new Point3D(3040, 382, 0), Map.Sosaria);
                shore.Respawn();
            }
            if (!World.Items.Values.OfType<ProgressStockadeSpawner>().Any(s => !s.Deleted &&
                s.Map == Map.Sosaria && s.X == 3051 && s.Y == 383))
            {
                var dock = new ProgressStockadeSpawner();
                dock.MoveToWorld(new Point3D(3051, 383, 1), Map.Sosaria);
                dock.Respawn();
            }
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberStockadeDecor : Item
    {
        public FrostAndEmberStockadeDecor(int itemID, int hue) : base(itemID)
        {
            Movable = false;
            Hue = hue;
        }
        public FrostAndEmberStockadeDecor(Serial serial) : base(serial) { }
        public override bool Decays { get { return false; } }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }

    public class FrostAndEmberShippingPapers : Item
    {
        [Constructable]
        public FrostAndEmberShippingPapers() : base(0x0E34)
        {
            Name = StringCatalog.TryResolveByKey("en", "fe.papers.name") ?? "Shipping Papers";
            Movable = false;
        }

        public FrostAndEmberShippingPapers(Serial serial) : base(serial) { }
        public override bool Decays { get { return false; } }

        public bool CanRead(Mobile from)
        {
            if (from == null || from.Deleted || !from.Alive || Deleted || Parent != null || Map == null || Map == Map.Internal || from.Map != Map)
                return false;
            Point3D p = GetWorldLocation();
            return from.InRange(p, 2) && Math.Abs(from.Z - p.Z) <= 12 && from.CanSee(this) && from.InLOS(this);
        }

        public override void OnDoubleClick(Mobile from)
        {
            if (!CanRead(from))
            {
                if (from != null)
                    from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.papers.range"));
                return;
            }

            var player = from as PlayerMobile;
            from.CloseGump(typeof(FrostAndEmberShippingPapersGump));
            from.SendGump(new FrostAndEmberShippingPapersGump(this, player));
        }

        public static bool Confirm(Mobile sender, FrostAndEmberShippingPapersGump gump, int button)
        {
            if (gump == null || gump.Answered || !gump.OffersConfirm || button != 1 ||
                sender == null || !Object.ReferenceEquals(sender, gump.Reader) ||
                gump.Papers == null || !gump.Papers.CanRead(gump.Reader) ||
                gump.Reader.Quests == null || gump.Reader.Quests.FrostAndEmberStage != FrostAndEmber.MeetingPlaceNoted ||
                !FrostAndEmber.Enabled)
                return false;

            gump.Answered = true;
            gump.Reader.Quests.FrostAndEmberStage = FrostAndEmber.ShipmentDestinationNoted;
            gump.Reader.SendMessage(0x53D, StringCatalog.ResolveByKey(gump.Reader.Account, "fe.papers.recorded"));
            gump.Reader.PlaySound(0x3D);
            return true;
        }

        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }
}

namespace Server.Mobiles
{
    public class ProgressStockadeCultist : ProgressCultSentry
    {
        [Constructable] public ProgressStockadeCultist() : base(false) { }
        public ProgressStockadeCultist(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }

    public class ProgressStockadeAdept : ProgressCultSentry
    {
        [Constructable] public ProgressStockadeAdept() : base(true) { }
        public ProgressStockadeAdept(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); }
    }

    public class ProgressStockadeSpawner : PremiumSpawner
    {
        [Constructable]
        public ProgressStockadeSpawner() : base("ProgressStockadeCultist")
        {
            Name = "Frost and Ember stockade spawner";
            HomeRange = 0; WalkingRange = 3;
            MinDelay = TimeSpan.FromMinutes(10); MaxDelay = TimeSpan.FromMinutes(15); Count = 1; Team = 0;
        }
        public ProgressStockadeSpawner(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer) { base.Serialize(writer); writer.Write(0); }
        public override void Deserialize(GenericReader reader) { base.Deserialize(reader); reader.ReadInt(); Team = 0; }
    }
}

namespace Server.Gumps
{
    public class FrostAndEmberShippingPapersGump : Gump
    {
        public readonly FrostAndEmberShippingPapers Papers;
        public readonly PlayerMobile Reader;
        public readonly bool OffersConfirm;
        public bool Answered;

        public FrostAndEmberShippingPapersGump(FrostAndEmberShippingPapers papers, PlayerMobile reader) : base(100, 80)
        {
            Papers = papers; Reader = reader;
            OffersConfirm = reader != null && reader.Quests != null && reader.Quests.FrostAndEmberStage == FrostAndEmber.MeetingPlaceNoted;
            string body = StringCatalog.ResolveByKey(reader == null ? null : reader.Account, "fe.papers.body");
            if (reader != null && reader.Quests != null && reader.Quests.FrostAndEmberSocietyRoute)
                body += "\n\n" + StringCatalog.ResolveByKey(reader.Account, "fe.papers.society");
            AddPage(0);
            AddBackground(0, 0, 490, 390, 9200);
            AddHtml(25, 18, 440, 32, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader == null ? null : reader.Account, "fe.papers.title")), false, false);
            AddHtml(25, 55, 440, 265, FrostAndEmber.FormatHtml(body), true, true);
            if (OffersConfirm)
            {
                AddButton(25, 330, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(65, 331, 395, 30, FrostAndEmber.FormatHtml(StringCatalog.ResolveByKey(reader.Account, "fe.papers.choice")), false, false);
            }
        }

        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (sender != null && info != null)
                FrostAndEmberShippingPapers.Confirm(sender.Mobile, this, info.ButtonID);
        }
    }
}
