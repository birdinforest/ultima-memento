using Scripts.Mythik.Systems.Achievements;
using Server.Mobiles;

namespace Server.Misc
{
    // Explicit achievements are idempotent in AchievementSystem. Sync also covers
    // characters whose quest state predates the achievement definitions.
    public static class FrostAndEmberAchievements
    {
        public static void Sync(PlayerMobile player)
        {
            if (!FrostAndEmber.Enabled || player == null || player.Deleted || player.Account == null ||
                player.Quests == null) return;
            var quest = player.Quests;
            int stage = quest.FrostAndEmberStage;
            bool society = quest.FrostAndEmberSocietyRoute;

            if (stage >= FrostAndEmber.OrdersDiscovered)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberCrownBegun, player);
            if (society && stage >= FrostAndEmber.GuideAccountHeard)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberSocietyBegun, player);
            if (stage >= FrostAndEmber.FreightEntryCopied)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberPaperTrail, player);
            if (stage >= FrostAndEmber.VanguardRevealed)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberVanguard, player);
            if (stage >= FrostAndEmber.MeridianSealRead)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberMeridian, player);
            if (stage >= FrostAndEmber.JarthisDefeated)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberJarthis, player);
            if (quest.FrostAndEmberVindicator || stage >= FrostAndEmber.Completed && !society)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberCrownComplete, player);
            if (quest.FrostAndEmberLedgerTitle || stage >= FrostAndEmber.Completed && society)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberSocietyComplete, player);
        }

        public static void Restart(PlayerMobile player)
        {
            if (FrostAndEmber.Enabled && player != null)
                ExplicitAchievement.TryAward(ExplicitAchievementType.FrostAndEmberRestart, player);
        }
    }
}
