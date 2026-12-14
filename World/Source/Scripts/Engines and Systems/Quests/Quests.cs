using Server.Commands;
using Server.Engines.MLQuests;
using Server.Engines.MLQuests.Objectives;
using Server.Gumps;
using Server.Misc;
using Server.Mobiles;
using System.Linq;

namespace Server.Items
{
	public class Quests
	{
        public static void Initialize()
        {
            CommandSystem.Register("quests", AccessLevel.Player, new CommandEventHandler( MyQuests_OnCommand ));
            CommandSystem.Register("questjournalmanage", AccessLevel.Player, OpenManagement);
            CommandSystem.Register("questjournalaction", AccessLevel.Player, JournalAction);
        }

        private static void OpenManagement(CommandEventArgs e)
        {
            var player = e.Mobile as PlayerMobile;
            if (FrostAndEmber.Enabled && player != null && player.CheckAlive())
                player.SendGump(new Server.Engines.MLQuests.Gumps.QuestLogGump(player));
        }

        private static void JournalAction(CommandEventArgs e)
        {
            var player = e.Mobile as PlayerMobile;
            if (!FrostAndEmber.Enabled || player == null || !player.CheckAlive() || e.Arguments.Length != 2)
                return;

            string action = e.Arguments[0];
            string id = e.Arguments[1];
            if (action == "open" && id == "stillheart")
            {
                Stillheart.Record(player);
                return;
            }
            if (id.StartsWith("ml.", System.StringComparison.Ordinal))
            {
                int index;
                var context = MLQuestSystem.GetContext(player);
                int separator = id.IndexOf('.', 3);
                if (separator < 0 || !int.TryParse(id.Substring(3, separator - 3), out index) || context == null ||
                    index < 0 || index >= context.QuestInstances.Count)
                    return;

                var instance = context.QuestInstances[index];
                if (instance.Removed || id != "ml." + index + "." + instance.Quest.GetType().FullName)
                    return;
                if (action == "toggle" && !instance.IsCompleted() && !instance.Failed &&
                    instance.Objectives.Any(objective => objective is CollectObjectiveInstance ||
                        objective is CraftObjectiveInstance))
                    player.ToggleQuestItem();
                else if (action == "cancel" && !instance.Quest.MustQuitQuestChain)
                    instance.Cancel(false);
                else if (action == "cancelchain" && (instance.Quest.IsChainTriggered ||
                         instance.Quest.NextQuest != null || instance.Quest.MustQuitQuestChain))
                    instance.Cancel(true);
                else
                    return;
            }
            else if (action == "abandon" &&
                     (id == "StandardQuest" || id == "FishingQuest" || id == "AssassinQuest"))
            {
                int paid;
                string message;
                bool success = ContractQuestAbandon.TryAbandon(player, id, out paid, out message);
                player.SendMessage(success ? 0x44 : 0x22, message);
                if (success && paid > 0)
                    player.PlaySound(0x32);
            }
            else
                return;

            player.ViewQuestLog();
        }

		[Usage( "quests" )]
		[Description( "Opens Quest Gump." )]
        private static void MyQuests_OnCommand( CommandEventArgs e )
        {
			PlayerMobile from = e.Mobile as PlayerMobile;
            if (from == null) return;

            if (!FrostAndEmber.Enabled)
            {
                from.CloseGump(typeof(QuestsGump));
                from.SendGump(new QuestsGump(from));
            }
            from.ViewQuestLog();
        }
    }
}
