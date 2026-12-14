using System;
using Server.Gumps;
using Server.Mobiles;
using Server.Network;
using Server.Misc;

namespace Server.Items
{
    public static partial class Stillheart
    {
        internal static bool HasRecord(PlayerMobile p)
        {
            return FrostAndEmber.Enabled && p != null && !p.Deleted && p.Alive && p.Quests != null &&
                (Eligible(p) || p.Quests.FrostAndEmberShardAwarded || p.Quests.FrostAndEmberOathsunderClaimed);
        }
        private static bool Both(PlayerMobile p)
        {
            return p.Quests.FrostAndEmberVindicator && p.Quests.FrostAndEmberLedgerTitle;
        }
        internal static string Summary(PlayerMobile p)
        {
            var q = p.Quests;
            return !q.FrostAndEmberOathsunderClaimed || Eligible(p) && q.Resonance == 0 ||
                Both(p) && !q.FrostAndEmberMedallionClaimed ? "! " + Text(p,"pending") : Text(p,"action");
        }
        internal static void Record(PlayerMobile p)
        {
            if (!HasRecord(p)) return;
            p.CloseGump(typeof(Rewards));
            p.SendGump(new Rewards(p));
        }
        internal static void MedalInfo(PlayerMobile p)
        {
            if (!HasRecord(p) || !p.Quests.FrostAndEmberMedallionClaimed) return;
            p.CloseGump(typeof(MedalReceipt));
            p.SendGump(new MedalReceipt(p));
        }
        private static string WardStatus(PlayerMobile p)
        {
            var q = p.Quests;
            var now = DateTime.UtcNow;
            return (q.FrostwardExpiresUtc > now ? Text(p,"wardOn") + Clock(q.FrostwardExpiresUtc - now) + "   " : "") +
                (q.FrostwardReadyUtc > now ? Text(p,"wardWait") + Clock(q.FrostwardReadyUtc - now) : Text(p,"wardReady"));
        }
        private static void MedalIcon(Gump g, PlayerMobile p, int x, int y)
        {
            g.AddItem(x,y,FrostAndEmberMedallion.GraphicA);
            g.AddTooltip("FETIP:" + g.Intern(Text(p,"medal") + "\n" + Text(p,"ward") + "\n" + Text(p,"place") +
                (p.Quests.FrostAndEmberMedallionClaimed ? "\n" + WardStatus(p) : "")));
        }
        private abstract class Panel : Gump
        {
            protected readonly PlayerMobile Player;
            protected Panel(PlayerMobile p, int height) : base(74,60)
            {
                Player = p;
                AddBackground(0,0,564,height,0x2422);
                AddImageTiled(13,13,538,height-26,0xA8E);
            }
            protected string T(string key) { return Text(Player,key); }
            protected void Line(int x,int y,int w,int h,string text, string color = "#E8E2D1")
            {
                AddHtml(x,y,w,h,"<BASEFONT COLOR="+color+">"+FrostAndEmber.FormatHtml(text)+"</BASEFONT>",false,false);
            }
            protected void Button(int x,int y,int id,string key)
            {
                AddButton(x,y,4005,4007,id,GumpButtonType.Reply,0);
                Line(x+39,y,148,30,T(key),"#F0D391");
            }
        }
        private sealed class MedalReceipt : Panel
        {
            internal MedalReceipt(PlayerMobile p) : base(p,412)
            {
                Line(30,26,505,34,T("both"),"#F0D391");
                MedalIcon(this,p,36,75);
                Line(105,74,425,30,T("medal"),"#F0D391");
                Line(105,104,425,52,T("keepsake"));
                AddImageTiled(29,160,502,2,0xA40);
                Line(30,178,500,44,T("ward"),"#91DDEB");
                Line(30,221,500,62,T("place"));
                Line(30,286,500,30,WardStatus(p),"#91DDEB");
                Line(30,321,500,37,T("dual"),"#F0D391");
                Button(30,366,1,"rewards");
                Button(420,366,0,"ok");
            }
            public override void OnResponse(NetState sender, RelayInfo info)
            {
                if (sender.Mobile == Player && info.ButtonID == 1) Record(Player);
            }
        }
        private sealed class Rewards : Panel
        {
            private const int Left = 28, Right = 536, NameX = 92, ActionX = 376;
            private const string Gold = "#EACB89", Cyan = "#8DD5D8", Body = "#E8E2D1";

            private void ActionButton(int x, int centerY, int id, string key)
            {
                AddButton(x, centerY - ArrowCenterY, 4005, 4007, id, GumpButtonType.Reply, 0);
                int textX = x + 34; // 26px arrow and 8px gutter
                StyledText(this, textX, centerY - 12, Math.Min(126, Right - textX), 24, "button", T(key), Gold);
            }

            private void RewardName(int centerY, string text)
            {
                StyledText(this, NameX, centerY - 12, ActionX - NameX - 8, 24, "name", text, Gold);
            }

            internal Rewards(PlayerMobile p) : base(p, 520)
            {
                var q = p.Quests;
                bool done = Eligible(p);
                StyledText(this, Left, 23, Right - Left, 30, "title", T("rewards"), Gold);
                StyledText(this, Left, 57, 232, 24, "body", T(q.FrostAndEmberVindicator ? "crownYes" : "crownNo"), Cyan);
                StyledText(this, 282, 57, 254, 24, "body", T(q.FrostAndEmberLedgerTitle ? "guildYes" : "guildNo"), Cyan);
                AddImageTiled(Left, 91, Right - Left, 2, 0xA40);

                Icon(this, p, Left, 107, 1, !done);
                RewardName(119, T(!q.FrostAndEmberOathsunderClaimed ? "bladePending" : done ? "awake" : "bladeTitle"));
                ActionButton(ActionX, 119, 1, q.FrostAndEmberOathsunderClaimed ? "view" : "collect");
                StyledText(this, NameX, 136, Right - NameX, 46, "body", T(done ? "skill" : "finish"), Body);
                AddImageTiled(Left, 193, Right - Left, 2, 0xA40);

                if (done)
                {
                    int id = q.Resonance;
                    if (id >= 2 && id <= 6)
                    {
                        int size = IconSizes[id - 1];
                        Icon(this, p, Left + 24 - size / 2, 236 - size / 2, id, false);
                    }
                    RewardName(222, id == 0 ? T("pendingChoice") : T("name" + id));
                    var now = DateTime.UtcNow;
                    var wait = Remaining(q, now);
                    StyledText(this, NameX, 239, Right - NameX, 24, "body", id == 0 ? T("unstarted") : now < q.TrialUntil ?
                        T("trial") + Clock(q.TrialUntil - now) : wait > TimeSpan.Zero ? T("remaining") + Clock(wait) : T("ready"), Body);
                    ActionButton(ActionX, 222, 2, id == 0 ? "pick" : "change");
                }
                else StyledText(this, NameX, 212, Right - NameX, 46, "body", T("locked"), Body);
                StyledText(this, Left, 277, Right - Left, 44, "note", T("priority"), Cyan);
                AddImageTiled(Left, 333, Right - Left, 2, 0xA40);

                MedalIcon(this, p, Left, 350);
                RewardName(362, T("medal"));
                bool medal = q.FrostAndEmberMedallionClaimed;
                if (Both(p)) ActionButton(ActionX, 362, 3, medal ? "view" : "collect");
                StyledText(this, NameX, 379, Right - NameX, 24, "body", medal ? WardStatus(p) : T(Both(p) ? "pending" : "needBoth"), Body);
                if (Both(p)) StyledText(this, Left, 420, Right - Left, 24, "body", T("dual"), Gold);
                ActionButton(Left, 482, 4, "refresh");
                ActionButton(420, 482, 0, "ok");
            }
            public override void OnResponse(NetState sender, RelayInfo info)
            {
                if (sender.Mobile != Player || !HasRecord(Player)) return;
                switch (info.ButtonID)
                {
                    case 1:
                        if (Player.Quests.FrostAndEmberOathsunderClaimed) BladeReceived(Player);
                        else if (!FrostAndEmberEpilogue.RecoverUnclaimedOathsunder(Player))
                        { Player.SendMessage(T("full")); Record(Player); }
                        break;
                    case 2: Open(Player); break;
                    case 3:
                        if (Player.Quests.FrostAndEmberMedallionClaimed) MedalInfo(Player);
                        else if (!FrostAndEmberMedallion.TryAward(Player)) Record(Player);
                        break;
                    case 4: Record(Player); break;
                }
            }
        }
    }
}
