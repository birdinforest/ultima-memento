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
            internal Rewards(PlayerMobile p) : base(p,520)
            {
                var q = p.Quests;
                bool done = Eligible(p);
                Line(28,25,510,26,T("rewards"),"#F0D391");
                Line(28,57,510,32,T(q.FrostAndEmberVindicator ? "crownYes" : "crownNo") + "     " +
                    T(q.FrostAndEmberLedgerTitle ? "guildYes" : "guildNo"),"#91DDEB");
                AddImageTiled(28,93,505,2,0xA40);
                Icon(this,p,30,108,1,!done);
                Line(95,108,280,50,T(!q.FrostAndEmberOathsunderClaimed ? "bladePending" : done ? "awake" : "bladeTitle"));
                Button(376,111,1,q.FrostAndEmberOathsunderClaimed ? "view" : "collect");
                Line(29,170,505,36,T(done ? "skill" : "finish"));
                AddImageTiled(28,209,505,2,0xA40);
                if (done)
                {
                    int id = q.Resonance;
                    if (id >= 2 && id <= 6) Icon(this,p,33,229,id,false);
                    Line(95,225,275,26,id == 0 ? T("pendingChoice") : T("name"+id),"#F0D391");
                    var now = DateTime.UtcNow;
                    var wait = Remaining(q,now);
                    Line(95,253,440,32,id == 0 ? T("unstarted") : now < q.TrialUntil ?
                        T("trial")+Clock(q.TrialUntil-now) : wait > TimeSpan.Zero ? T("remaining")+Clock(wait) : T("ready"));
                    Button(376,223,2,id == 0 ? "pick" : "change");
                }
                else Line(30,231,494,52,T("locked"));
                Line(30,291,505,54,T("priority"),"#91DDEB");
                AddImageTiled(28,347,505,2,0xA40);
                MedalIcon(this,p,31,360);
                Line(95,362,275,28,T("medal"),"#F0D391");
                bool medal = q.FrostAndEmberMedallionClaimed;
                if (Both(p)) Button(376,360,3,medal ? "view" : "collect");
                Line(95,393,435,56,medal ? WardStatus(p) : T(Both(p) ? "pending" : "needBoth"));
                if (Both(p)) Line(30,441,500,32,T("dual"),"#F0D391");
                Button(30,475,4,"refresh");
                Button(420,475,0,"ok");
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
