using Server;
using Server.Mobiles;
using Server.Items;
using Server.Misc;
using System;
using System.Linq;
using System.IO;
class RelicQA
{
    static void Check(bool ok,string test)
    {
        if(!ok) throw new Exception(test);
        Console.WriteLine("PASS "+test);
    }
    [CallPriority(100000)]
    public static void Initialize()
    {
        try
        {
            Check(FrostAndEmber.Enabled,"feature enabled");
            var prior=World.Mobiles.Values.OfType<PlayerMobile>().FirstOrDefault(x=>x.Name=="StillheartProbe");
            if(prior!=null)
            {
                Check(prior.Quests.Resonance==6 && prior.Quests.Relic is ForgeSeal && Stillheart.HasSeal(prior),"reload active seal");
                Check(prior.Quests.LastChoice>DateTime.UtcNow.AddDays(-1),"cooldown restored");
                Environment.Exit(0);
            }
            var p=new PlayerMobile{Player=true,Body=400,Name="StillheartProbe",RawStr=110,RawDex=80,RawInt=90};
            p.AddItem(new Backpack{Movable=false});
            p.MoveToWorld(new Point3D(3000,1050,0),Map.Sosaria);
            p.Hits=p.HitsMax;
            p.Skills[SkillName.Magery].Base=100;
            var blade=new FrostAndEmberOathsunder();
            p.AddToBackpack(blade);
            Check(!Stillheart.Choose(p,2),"locked before ending");
            p.Quests.FrostAndEmberVindicator=true;
            Stillheart.Open(p);
            Check(!Stillheart.Choose(p,1) && p.Quests.TrialUntil==DateTime.MinValue,"sword excluded");
            Check(p.EquipItem(blade) && blade.Attributes.WeaponSpeed==35,"automatic awakening");
            p.AddToBackpack(blade);
            for(int i=2;i<=6;i++)
            {
                p.Quests.LastChoice=DateTime.MinValue;
                var old=p.Quests.Relic;
                Check(Stillheart.Choose(p,i),"choose "+i);
                var item=p.Quests.Relic??blade;
                Check(item.ItemID==0x781F+i && (old==null||old.Deleted),"graphic and previous item "+i);
                if(i==2)
                {
                    Check(p.Quests.TrialUntil>DateTime.UtcNow.AddHours(23),"legacy first choice trial");
                    p.Quests.TrialUntil=DateTime.UtcNow.AddSeconds(-1);
                }
                Check(!Stillheart.Choose(p,i==6?2:i+1),"cooldown "+i);
                if(i==6) break;
                Check(p.EquipItem(item),"equip "+i);
                p.AddToBackpack(item);
                if(i==2)
                {
                    var arrows=new Arrow(5);
                    ((Container)item).DropItem(arrows);
                    p.Quests.LastChoice=DateTime.MinValue;
                    Check(!Stillheart.Choose(p,3) && !arrows.Deleted,"quiver protected");
                    p.AddToBackpack(arrows);
                }
            }
            Check(Stillheart.HasSeal(p),"seal active");
            Check(blade.Attributes.WeaponSpeed==25,"blade restored");
            Check(!FrostAndEmberMedallion.TryAward(p),"medal locked");
            p.Quests.FrostAndEmberLedgerTitle=true;
            Check(FrostAndEmberMedallion.TryAward(p) && !FrostAndEmberMedallion.TryAward(p),"medal once");
            World.Save(false,false);
            Console.WriteLine("PASS save");
            Environment.Exit(0);
        } catch(Exception e){Console.WriteLine("FAIL "+e); Environment.Exit(1);}
    }
}
