using System;
using System.IO;
using System.Reflection;
using Server;
using Server.Mobiles;

public static class SaveProbe
{
    private const int Sentinel = 0x4A591B2C;
    private static readonly Type Discovery = typeof(PlayerQuestContext).Assembly
        .GetType("Server.Misc.FrostAndEmberDiscovery", true);
    private static readonly MethodInfo HasDiscovery = typeof(PlayerQuestContext)
        .GetMethod("HasFrostAndEmberDiscovery", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void Require(bool expected, string context)
    {
        if (!expected)
            throw new Exception(context);
    }

    private static bool Has(PlayerQuestContext context, string flag)
    {
        return (bool)HasDiscovery.Invoke(context, new[] { Enum.Parse(Discovery, flag) });
    }

    private static byte[] LegacyContext(int version)
    {
        var stream = new MemoryStream();
        var writer = new BinaryFileWriter(stream, true);
        writer.Write(version);
        writer.Write("assassin");
        writer.Write("bard");
        writer.Write("epic");
        writer.Write(1729);
        writer.Write("fishing");
        writer.Write("message");
        writer.Write("standard");
        writer.Write("thief");
        if (version >= 1)
        {
            writer.Write(25);
            writer.Write(true);
        }
        if (version >= 2)
            writer.Write(true);
        if (version >= 3)
        {
            writer.Write(true);
            writer.Write(false);
        }
        if (version >= 4)
        {
            writer.Write(true);
            writer.Write(false);
            writer.Write(true);
        }
        if (version >= 5)
            writer.Write(33); // Memorial and SallowNote.
        if (version >= 6)
        {
            writer.Write(true);
            writer.Write(DateTime.MinValue);
            writer.Write(DateTime.MinValue);
        }
        if (version >= 7)
        {
            writer.Write(1);
            writer.Write((Item)null);
            writer.Write(new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc));
        }
        if (version >= 8) writer.Write(DateTime.UtcNow.AddHours(12));
        writer.Write(Sentinel);
        writer.Close();
        return stream.ToArray();
    }

    private static PlayerQuestContext Read(byte[] bytes)
    {
        var reader = new BinaryFileReader(new BinaryReader(new MemoryStream(bytes)));
        var context = new PlayerQuestContext(reader);
        Require(reader.ReadInt() == Sentinel, "stream misalignment before trailing field");
        reader.Close();
        return context;
    }

    public static void Main()
    {
        typeof(World).GetField("m_Items",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,new System.Collections.Generic.Dictionary<Serial,Item>());
        for (int version = 0; version <= 8; version++)
        {
            var c = Read(LegacyContext(version));
            Require(c.TrialUntil == DateTime.MinValue && c.Resonance == 0,"trial migration v" + version);
            Require(c.AssassinQuest == "assassin" && c.BardsTaleQuest == "bard" && c.EpicQuestName == "epic"
                && c.EpicQuestNumber == 1729 && c.FishingQuest == "fishing" && c.MessageQuest == "message"
                && c.StandardQuest == "standard" && c.ThiefQuest == "thief", "ordinary context v" + version);
            Require(c.FrostAndEmberStage == (version == 0 ? 0 : 25), "stage v" + version);
            Require(c.FrostAndEmberSocietyRoute == (version >= 1), "route v" + version);
            Require(c.FrostAndEmberSocietyNamedGlenn == (version >= 2), "Glenn v" + version);
            Require(c.FrostAndEmberShardAwarded == (version >= 3), "shard v" + version);
            Require(!c.FrostAndEmberOathsunderClaimed && !c.FrostAndEmberLedgerTitle
                && c.FrostAndEmberVindicator == (version >= 4) && c.FrostAndEmberSocietyPaymentClaimed == (version >= 4),
                "awards v" + version);
            Require(Has(c, "Memorial") == (version >= 5) && Has(c, "SallowNote") == (version >= 5),
                "journal discoveries v" + version);
        }

        var current = Read(LegacyContext(5));
        current.Resonance=5;
        current.TrialUntil=DateTime.UtcNow.AddHours(24);
        var output = new MemoryStream();
        var writer = new BinaryFileWriter(output, true);
        current.Serialize(writer);
        writer.Write(Sentinel);
        writer.Close();
        byte[] serialized = output.ToArray();
        Require(BitConverter.ToInt32(serialized, 0) == 8, "emitted schema version");
        var roundtrip = Read(serialized);
        Require(roundtrip.TrialUntil == current.TrialUntil, "trial expiry persisted");
        Require(Has(roundtrip, "Memorial") && Has(roundtrip, "SallowNote")
            && roundtrip.FrostAndEmberStage == 25, "v5 round trip");
        roundtrip.FrostAndEmberStage = 0;
        Require(!Has(roundtrip, "Memorial") && !Has(roundtrip, "SallowNote"), "repeat clears discovered clues");
        Console.WriteLine("PASS: legacy v0–v8, sword migration with trailing sentinel, v8 round trip, replay reset");
    }
}
