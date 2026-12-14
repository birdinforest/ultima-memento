// Isolated test server only. Install as the sole probe in Info/Scripts, enable FE
// and run the server. This creates synthetic players, exports TSV and exits.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Server;
using Server.Accounting;
using Server.Gumps;
using Server.Items;
using Server.Localization;
using Server.Mobiles;

internal static class StillheartLayoutProbe
{
    private static void Inspect(TextWriter output, string lang, string stage, string kind,
        int[] expectedButtons, params object[] args)
    {
        var type = typeof(Stillheart).GetNestedType(kind, BindingFlags.NonPublic);
        var panel = (Gump)Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic, null, args, null);
        var buttons = panel.Entries.OfType<GumpButton>().OrderBy(b => b.ButtonID).ToArray();
        var fields = panel.Entries.OfType<GumpHtml>().ToArray();
        if (!buttons.Select(b => b.ButtonID).SequenceEqual(expectedButtons))
            throw new Exception(stage + ": unexpected actions");
        if (fields.Count(h => h.Scrollbar) != (kind == "Choice" ? 2 : 0))
            throw new Exception(stage + ": wrong number of scrollable regions");

        foreach (var button in buttons)
        {
            // The arrow's visible centre sits 12px below the 4005 origin.
            if (!fields.Any(h => h.X == button.X + 34 && h.Y + h.Height / 2 == button.Y + 12))
                throw new Exception(stage + ": misaligned button " + button.ButtonID);
        }
        foreach (var h in fields)
        {
            if (!h.Text.StartsWith("<FEUI role=") || h.Text.Contains("fe.relic.") ||
                h.X < 0 || h.Y < 0 || h.Width <= 0 || h.Height <= 0 ||
                h.X + h.Width > (kind == "Rewards" ? 564 : 600) ||
                h.Y + h.Height > (kind == "Rewards" ? 520 : 614))
                throw new Exception(stage + ": invalid field " + h.Text);
            if (fields.Any(other => other != h && h.X < other.X + other.Width && h.X + h.Width > other.X &&
                h.Y < other.Y + other.Height && h.Y + h.Height > other.Y))
                throw new Exception(stage + ": overlapping field " + h.Text);
            output.WriteLine("{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}",
                lang, stage, kind, h.X, h.Y, h.Width, h.Height, h.Scrollbar ? 1 : 0, h.Text);
        }
    }

    private static void CheckLanguage(TextWriter output, string lang)
    {
        var p = new PlayerMobile { Player = true, Name = "TypeProbe", Body = 400,
            Account = new Account("type" + lang, Guid.NewGuid().ToString()) };
        AccountLang.SetLanguageCode(p.Account, lang);
        p.AddItem(new Backpack { Movable = false });
        var q = p.Quests;
        int[] oneEnding = { 0, 1, 2, 4 }, both = { 0, 1, 2, 3, 4 };
        int[] initial = { 2, 3, 4, 5, 6, 8 }, confirm = { 2, 3, 4, 5, 6, 7, 8 };
        Inspect(output, lang, "locked", "Rewards", new[] { 0, 1, 4 }, p);
        q.FrostAndEmberVindicator = true;
        Inspect(output, lang, "choose", "Rewards", oneEnding, p);
        Inspect(output, lang, "initial", "Choice", initial, p, 0);
        q.FrostAndEmberOathsunderClaimed = true;
        q.FrostAndEmberLedgerTitle = true;
        q.FrostAndEmberMedallionClaimed = true;
        q.TrialUntil = DateTime.UtcNow.AddHours(24);
        for (int i = 2; i <= 6; i++)
        {
            q.Resonance = i;
            Inspect(output, lang, "trial" + i, "Rewards", both, p);
            Inspect(output, lang, "switch" + i, "Choice", confirm, p, i == 6 ? 2 : i + 1);
        }
        q.TrialUntil = DateTime.UtcNow.AddHours(-1);
        q.LastChoice = DateTime.UtcNow;
        q.FrostwardExpiresUtc = DateTime.UtcNow.AddMinutes(30);
        q.FrostwardReadyUtc = DateTime.UtcNow.AddMinutes(60);
        Inspect(output, lang, "ward", "Rewards", both, p);
        q.FrostAndEmberLedgerTitle = false;
        Inspect(output, lang, "cooldown", "Choice", initial, p, 0);
        Inspect(output, lang, "cooldown", "Rewards", oneEnding, p);
    }

    [CallPriority(100000)]
    public static void Initialize()
    {
        try
        {
            using (var output = new StreamWriter("stillheart-layout.tsv"))
            {
                CheckLanguage(output, "en");
                CheckLanguage(output, "zh-Hans");
            }
            Console.WriteLine("STILLHEART LAYOUT PASS");
            Environment.Exit(0);
        }
        catch (Exception error)
        {
            Console.WriteLine(error);
            Environment.Exit(1);
        }
    }
}
