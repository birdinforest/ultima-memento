using System;
using System.Collections.Generic;
using Server.Commands;
using Server.Localization;
using Server.Misc;
using Server.Mobiles;
using Server.Multis;
using Server.Targeting;

namespace Server.Items
{
    [Furniture]
    [Flipable(GraphicA, GraphicB)]
    public sealed class FrostAndEmberMedallion : Item
    {
        public const int GraphicA = 0x7818;
        public const int GraphicB = 0x7819;

        private static readonly TimeSpan WardDuration = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan RechargeDuration = TimeSpan.FromMinutes(60);

        private sealed class Ward
        {
            public ResistanceMod Mod;
            public Timer Timer;
        }

        private static readonly Dictionary<PlayerMobile, Ward> Active = new Dictionary<PlayerMobile, Ward>();
        private Mobile _recipient;

        public override string DisplayNameLocalizationKey { get { return "fe.medallion.name"; } }

        private FrostAndEmberMedallion(PlayerMobile recipient) : base(GraphicA)
        {
            _recipient = recipient;
            Name = "Crown and Lantern Medallion";
            Weight = 1.0;
            LootType = LootType.Blessed;
        }

        public FrostAndEmberMedallion(Serial serial) : base(serial) { }

        public static void Initialize()
        {
            CommandSystem.Register("ResetFrostward", AccessLevel.GameMaster, e =>
            {
                var from = e.Mobile;
                from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.medallion.gm.target"));
                from.BeginTarget(-1, false, TargetFlags.None, ResetFrostward);
            });
            EventSink.Login += e =>
            {
                var player = e.Mobile as PlayerMobile;
                if (player != null && player.Alive && player.Quests != null)
                    RestoreWard(player);
            };
            EventSink.Logout += e =>
            {
                var player = e.Mobile as PlayerMobile;
                if (player != null)
                    RemoveWard(player);
            };
            EventSink.PlayerDeath += e =>
            {
                var player = e.Mobile as PlayerMobile;
                if (player != null && player.Quests != null)
                {
                    RemoveWard(player);
                    player.Quests.FrostwardExpiresUtc = DateTime.MinValue;
                }
            };
        }

        private static void ResetFrostward(Mobile from, object target)
        {
            if (from.AccessLevel < AccessLevel.GameMaster)
                return;
            var player = target as PlayerMobile;
            if (player == null || player.Quests == null ||
                (from != player && from.AccessLevel <= player.AccessLevel))
            {
                from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.medallion.gm.invalid"));
                return;
            }

            RemoveWard(player);
            player.Quests.FrostwardExpiresUtc = DateTime.MinValue;
            player.Quests.FrostwardReadyUtc = DateTime.MinValue;
            CommandLogging.WriteLine(from, "{0} reset Frostward for {1}",
                CommandLogging.Format(from), CommandLogging.Format(player));
            from.SendMessage(StringCatalog.ResolveByKey(from.Account, "fe.medallion.gm.reset"));
        }

        internal static bool TryAward(PlayerMobile player)
        {
            var quest = player.Quests;
            if (!FrostAndEmber.Enabled || !player.Alive || quest == null ||
                !quest.FrostAndEmberVindicator || !quest.FrostAndEmberLedgerTitle ||
                quest.FrostAndEmberMedallionClaimed)
                return false;

            var medal = new FrostAndEmberMedallion(player);
            if (player.Backpack == null || !player.Backpack.TryDropItem(player, medal, false))
            {
                medal.Delete();
                player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.medallion.full"));
                return false;
            }

            quest.FrostAndEmberMedallionClaimed = true;
            Stillheart.MedalInfo(player);
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.medallion.award"));
            return true;
        }

        public override void GetContextMenuEntries(Mobile from, List<Server.ContextMenus.ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            var p = from as PlayerMobile;
            if (from != _recipient || !Stillheart.HasRecord(p)) return;
            list.Add(new MedalEntry(this,p,false));
            list.Add(new MedalEntry(this,p,true));
        }
        private sealed class MedalEntry : Server.ContextMenus.ContextMenuEntry
        {
            readonly FrostAndEmberMedallion medal;
            readonly PlayerMobile player;
            readonly bool use;
            internal MedalEntry(FrostAndEmberMedallion m, PlayerMobile p, bool activate) :
                base((activate ? 65214 : 65212) + (AccountLang.IsChinese(AccountLang.GetLanguageCode(p.Account)) ? 0 : 1), 2)
            { medal = m; player = p; use = activate; }
            public override void OnClick()
            {
                if (medal.Deleted || medal._recipient != player) return;
                if (use) medal.OnDoubleClick(player);
                else Stillheart.MedalInfo(player);
            }
        }
        public override void AddNameProperties(ObjectPropertyList list)
        {
            base.AddNameProperties(list);
            AddLocalizedProperty(list, "fe.relic.ward");
            AddLocalizedProperty(list, "fe.relic.place");
            var p = _recipient as PlayerMobile;
            if (p == null || p.Quests == null) return;
            var now = DateTime.UtcNow;
            var q = p.Quests;
            if (q.FrostwardExpiresUtc > now)
                AddLocalizedProperty(list,"fe.relic.wardActiveM",Math.Ceiling((q.FrostwardExpiresUtc-now).TotalMinutes));
            if (q.FrostwardReadyUtc > now)
                AddLocalizedProperty(list,"fe.relic.wardWaitM",Math.Ceiling((q.FrostwardReadyUtc-now).TotalMinutes));
            else AddLocalizedProperty(list,"fe.relic.wardReady");
        }
        private Timer _refresh;
        private void RefreshTooltip()
        {
            if (_refresh != null) { _refresh.Stop(); _refresh = null; }
            if (Deleted) return;
            InvalidateProperties();
            var p = _recipient as PlayerMobile;
            if (p != null && p.Quests != null && p.Quests.FrostwardReadyUtc > DateTime.UtcNow)
                _refresh = Timer.DelayCall(TimeSpan.FromMinutes(1),RefreshTooltip);
        }
        public override void OnDelete()
        {
            if (_refresh != null) _refresh.Stop();
            base.OnDelete();
        }
        public override void OnDoubleClick(Mobile from)
        {
            var player = from as PlayerMobile;
            if (player == null || player != _recipient || !player.Alive || player.Quests == null ||
                !FrostAndEmber.Enabled)
                return;

            var house = BaseHouse.FindHouseAt(this);
            if (!IsLockedDown || Parent != null || house == null || !house.IsCoOwner(player))
            {
                player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.medallion.house"));
                return;
            }
            if (player.Map != Map || !player.InRange(Location, 2) || !player.InLOS(this))
            {
                player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.medallion.range"));
                return;
            }

            DateTime now = DateTime.UtcNow;
            var quest = player.Quests;
            if (quest.FrostwardReadyUtc > now)
            {
                var minutes = Math.Ceiling((quest.FrostwardReadyUtc - now).TotalMinutes);
                player.SendMessage(0x53D, StringCatalog.ResolveFormatByKey(
                    player.Account, "fe.medallion.cooldown", minutes));
                return;
            }

            if (player.ColdResistance >= player.GetMaxResistance(ResistanceType.Cold))
            {
                player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.medallion.at-cap"));
                return;
            }

            quest.FrostwardExpiresUtc = now + WardDuration;
            quest.FrostwardReadyUtc = now + RechargeDuration;
            RestoreWard(player);
            RefreshTooltip();
            Effects.SendLocationEffect(Location, Map, GraphicA, 15, 10, 0x0481, 0);
            player.PlaySound(0x64F);
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.medallion.active"));
        }

        private static void RestoreWard(PlayerMobile player)
        {
            RemoveWard(player);
            TimeSpan remaining = player.Quests.FrostwardExpiresUtc - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
                return;

            var ward = new Ward { Mod = new ResistanceMod(ResistanceType.Cold, 5) };
            Active.Add(player, ward);
            player.AddResistanceMod(ward.Mod);
            ward.Timer = Timer.DelayCall(remaining, () => ExpireWard(player));
        }

        private static void ExpireWard(PlayerMobile player)
        {
            RemoveWard(player);
            player.Quests.FrostwardExpiresUtc = DateTime.MinValue;
            player.SendMessage(0x53D, StringCatalog.ResolveByKey(player.Account, "fe.medallion.expired"));
        }

        private static void RemoveWard(PlayerMobile player)
        {
            Ward ward;
            if (!Active.TryGetValue(player, out ward))
                return;

            Active.Remove(player);
            if (ward.Timer != null)
                ward.Timer.Stop();
            player.RemoveResistanceMod(ward.Mod);
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            writer.Write(0);
            writer.Write(_recipient);
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            reader.ReadInt();
            _recipient = reader.ReadMobile();
            Timer.DelayCall(TimeSpan.Zero,RefreshTooltip);
        }
    }
}
