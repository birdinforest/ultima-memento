using System;
using System.Text;
using Server.Engines.Help;
using Server.Engines.MLQuests;
using Server.Engines.MLQuests.Gumps;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Network;

namespace Server.Gumps
{
    public class QuestsGump : Gump
    {
        private const int Width = 620;
        private const int Height = 506;
        private const int DarkTile = 0xA8E;
        private const int GoldFrame = 0x2422;
        private const int ManageButton = 1;

        public QuestsGump(Mobile from) : base(50, 50)
        {
            if (!FrostAndEmber.Enabled)
            {
                BuildLegacyLayout(from);
                return;
            }
            PlayerMobile player = (PlayerMobile)from;
            var context = MLQuestSystem.GetContext(player);
            var active = new StringBuilder();
            if (context != null)
            {
                foreach (var instance in context.QuestInstances)
                {
                    AddEntry(active, QuestText(player, instance.Quest.Title),
                        QuestText(player, instance.Quest.Description),
                        instance.Failed ? Local(player, "failed") : null);
                }
            }

            if (PlayerSettings.GetQuestState(player, "StandardQuest"))
                AddEntry(active, Translate(player, "Seeking Brave Adventurers"), Escape(StandardQuestFunctions.QuestStatus(player)));
            if (PlayerSettings.GetQuestState(player, "FishingQuest"))
                AddEntry(active, Translate(player, "Fishing Delivery"), Escape(FishingQuestFunctions.QuestStatus(player)));
            if (PlayerSettings.GetQuestState(player, "AssassinQuest"))
                AddEntry(active, Translate(player, "Assassination Contract"), Escape(AssassinFunctions.QuestStatus(player)));

            var content = new StringBuilder();
            AddSection(content, Local(player, "story"), FrostAndEmber.JournalEntry(player));
            AddSection(content, Local(player, "active"), active.ToString());
            string leads = HelpGump.OtherQuests(player);
            string discoveries = HelpGump.Discoveries(player);
            AddSection(content, Local(player, "leads"), leads);
            AddSection(content, Local(player, "discoveries"), discoveries);
            if (content.Length == 0)
                content.Append(Escape(Local(player, "empty")));

            AddPage(0);
            AddBackground(0, 0, Width, Height, GoldFrame);
            AddImageTiled(13, 13, Width - 26, Height - 26, DarkTile);
            AddImageTiled(24, 72, Width - 48, 2, 0xA40);
            AddHtml(26, 22, 480, 24, Color("#EBCB8A", Escape(Local(player, "title"))), false, false);
            AddHtml(26, 46, 480, 22, Color("#CEC1A8", Escape(player.Name)), false, false);
            AddButton(Width - 51, 24, 4017, 4019, 0, GumpButtonType.Reply, 0);
            AddHtml(26, 86, Width - 52, 366, Color("#EEE6D8", content.ToString()), false, true);

            Server.Engines.QuestJournal.QuestJournal.AddSnapshot(this, player, leads, discoveries);

            if (Server.Items.Stillheart.HasRecord(player))
            {
                AddButton(395, 466, 4005, 4007, 27102, GumpButtonType.Reply, 0);
                AddHtml(435, 466, 155, 24, Color("#EBCB8A", Escape(Server.Items.Stillheart.Text(player, "rewards"))), false, false);
            }
            if (active.Length > 0)
            {
                AddButton(26, 466, 0x26B0, 0x26B1, ManageButton, GumpButtonType.Reply, 0);
                AddHtml(55, 466, Width - 82, 24, Color("#EBCB8A", Escape(Local(player, "manage"))), false, false);
            }
        }

        private void BuildLegacyLayout(Mobile from)
        {
            from.SendSound(0x4A);

            Closable = true;
            Disposable = true;
            Dragable = true;
            Resizable = false;

            AddPage(0);
            AddImage(0, 0, 9585, PlayerSettings.GetGumpHue(from));
            AddButton(668, 9, 4017, 4017, 0, GumpButtonType.Reply, 0);
            AddHtml(13, 13, 637, 20, "<BODY><BASEFONT Color=#b0cfb8>QUESTS & DISCOVERIES</BASEFONT></BODY>", false, false);
            AddHtml(16, 48, 675, 488, "<BODY><BASEFONT Color=#b0cfb8>" + HelpGump.MyQuests(from) + "</BASEFONT></BODY>", false, true);
        }

        public override void OnResponse(NetState sender, RelayInfo info)
        {
            if (!FrostAndEmber.Enabled)
            {
                sender.Mobile?.SendSound(0x4A);
                return;
            }
            if (!(sender.Mobile is PlayerMobile player))
                return;
            if (info.ButtonID == Server.Engines.QuestJournal.QuestJournal.SubscribeButton)
                Server.Engines.QuestJournal.QuestJournal.Subscribe(sender, player);
            else if (info.ButtonID == 27102) Server.Items.Stillheart.Record(player);
            else if (info.ButtonID == ManageButton && player.Alive)
                player.SendGump(new QuestLogGump(player));
        }

        private static void AddSection(StringBuilder content, string title, string body)
        {
            if (String.IsNullOrWhiteSpace(body))
                return;

            content.Append(Color("#EBCB8A", Escape(title))).Append("<br><br>")
                .Append(body).Append("<br>");
        }

        private static void AddEntry(StringBuilder content, string title, string description, string status = null)
        {
            content.Append(Color("#DFCEA7", title)).Append("<br>");
            if (!String.IsNullOrEmpty(status))
                content.Append(Color("#F6A49D", Escape(status))).Append("<br>");
            content.Append(description).Append("<br><br>");
        }

        internal static string QuestText(PlayerMobile player, TextDefinition definition)
        {
            if (definition == null)
                return String.Empty;
            if (definition.Number <= 0)
                return BaseQuestGump.ResolveQuestTextForPlayer(player, definition).String ?? String.Empty;

            string english = CliLocTable.LookupEnglish(definition.Number);
            string text = english == null ? null : StringCatalog.TryResolve(AccountLang.GetLanguageCode(player.Account), english);
            if (text == null && AccountLang.IsChinese(AccountLang.GetLanguageCode(player.Account)))
                text = CliLocTable.Lookup(definition.Number);
            return text ?? english ?? CliLocTable.Lookup(definition.Number) ?? definition.String ?? String.Empty;
        }

        private static string Local(PlayerMobile player, string key)
        {
            return StringCatalog.ResolveByKey(player.Account, "questjournal." + key);
        }

        internal static string Translate(PlayerMobile player, string english)
        {
            return Escape(StringCatalog.TryResolve(AccountLang.GetLanguageCode(player.Account), english) ?? english);
        }

        private static string Escape(string value)
        {
            return FrostAndEmber.FormatHtml(value ?? String.Empty);
        }

        private static string Color(string color, string html)
        {
            return "<basefont color=" + color + ">" + html + "</basefont>";
        }
    }
}
