using Server;
using System;
using System.Linq;
using System.Reflection;
using Server.Mobiles;
using Server.Items;
using Server.Spells.Third;
using Server.Engines.PartySystem;
class TestResonance
{
    static void Check(bool pass,string msg)
    {
        if(!pass) throw new Exception(msg);
        Console.WriteLine("RELIC PASS "+msg);
    }
    static object Cycle(PlayerMobile p)
    {
        return typeof(Stillheart).GetMethod("State",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{p});
    }
    static void Ready(PlayerMobile p)
    {
        var c=Cycle(p);
        foreach(string key in new[]{"Tick","Ready","RelicReady","Until"}) c.GetType().GetField(key).SetValue(c,DateTime.MinValue);
    }
    [CallPriority(100000)]
    public static void Initialize()
    {
        try
        {
            var boss=new FrostAndEmberJarthis();
            var place=Server.Misc.FrostAndEmberAscension.JarthisPost;
            boss.MoveToWorld(place,Map.Sosaria);
            var team=new PlayerMobile[3];
            var asc=typeof(Server.Misc.FrostAndEmberAscension);
            var flags=BindingFlags.Static|BindingFlags.NonPublic;
            asc.GetField("_boss",flags).SetValue(null,boss);
            asc.GetField("_fightAt",flags).SetValue(null,DateTime.UtcNow);
            var roster=(System.Collections.Generic.HashSet<PlayerMobile>)asc.GetField("Fighters",flags).GetValue(null);
            for(int k=0;k<3;k++){
                var member=new PlayerMobile{Player=true,Name="Probe"+k,Body=400,RawStr=100};
                member.AddItem(new Backpack{Movable=false});
                member.MoveToWorld(place,Map.Sosaria);
                member.Quests.FrostAndEmberStage=24;
                roster.Add(member);
                team[k]=member;
            }
            var allies=new Party(team[0]);
            team[0].Party=allies;
            allies.Add(team[1]);
            allies.Add(team[2]);
            boss.RegisterDamage(200,team[0]);
            team[0].Hits=10;
            team[0].Heal(15,team[1]);
            var awards=Server.Misc.FrostAndEmberAscension.Award(boss);
            Check(awards.Contains(team[0]) && awards.Contains(team[1]) && !awards.Contains(team[2]),"DPS + healer only");
            Check(team[1].Backpack.FindItemByType(typeof(FrostAndEmberOathsunder))!=null && team[1].Backpack.FindItemByType(typeof(FrostAndEmberStillheartShard))!=null,"healer blade and shard");
            Check(Server.Misc.FrostAndEmberAscension.Award(boss).Count==0,"boss no duplicate");
            var first=new PlayerMobile{Body=400,Player=true,Name="EndingProbe",RawStr=90};
            first.AddItem(new Backpack{Movable=false});
            first.MoveToWorld(new Point3D(3000,1050,0),Map.Sosaria);
            first.Quests.FrostAndEmberStage=Server.Misc.FrostAndEmber.JarthisDefeated;
            first.Quests.FrostAndEmberSocietyRoute=true;
            first.Quests.FrostAndEmberShardAwarded=true;
            first.AddToBackpack(new FrostAndEmberStillheartShard{Owner=first});
            first.AddToBackpack(new FrostAndEmberJarthisJournal{Owner=first});
            first.RefreshSkillCap();
            int cap=first.Skills.Cap;
            var wren=new FrostAndEmberWrenHollis();
            wren.MoveToWorld(first.Location,first.Map);
            Check(Server.Misc.FrostAndEmberEpilogue.RecoverUnclaimedOathsunder(first),"first blade");
            Check(!Server.Misc.FrostAndEmberEpilogue.RecoverUnclaimedOathsunder(first),"blade only once");
            Check(!Stillheart.Choose(first,2),"locked until evidence");
            var gump=new Server.Gumps.FrostAndEmberEpilogueGump(wren,first);
            Check(Server.Misc.FrostAndEmberEpilogue.Respond(first,gump,1),"society epilogue response");
            Check(first.Skills.Cap==cap+500 && first.Quests.FrostAndEmberStage==26,"permanent cap");
            Check(!Server.Misc.FrostAndEmberEpilogue.Respond(first,gump,1),"no replay");
            Stillheart.Record(first);
            Check(!Stillheart.Choose(first,1) && first.Quests.TrialUntil==DateTime.MinValue,"no sword option or automatic trial");
            first.Backpack.MaxItems=1;
            Check(!Stillheart.Choose(first,2) && first.Quests.TrialUntil==DateTime.MinValue,"full bag preserves trial");
            first.Backpack.MaxItems=125;
            Check(Stillheart.Choose(first,2),"first relic");
            var expiry=first.Quests.TrialUntil;
            Check(expiry>DateTime.UtcNow.AddHours(23.99) && expiry<=DateTime.UtcNow.AddHours(24),"first claim starts 24h");
            Check(Stillheart.Choose(first,3) && first.Quests.TrialUntil==expiry,"free switch without extension");
            var previous=first.Quests.Relic;
            var time=first.Quests.LastChoice;
            Check(!Stillheart.Choose(first,3) && !previous.Deleted && first.Quests.LastChoice==time,"same relic protected");
            var menus=new System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry>();
            previous.GetContextMenuEntries(first,menus);
            Check(menus.Count>0 && (menus[0].Number==65210 || menus[0].Number==65211),"change context on owned relic");
            Check(Stillheart.Choose(first,4) && previous.Deleted,"second free exchange takes old item");
            first.Quests.TrialUntil=DateTime.UtcNow.AddSeconds(-1);
            var expired=first.Quests.TrialUntil;
            Stillheart.FirstEnding(first);
            Check(first.Quests.TrialUntil==expired && !Stillheart.Choose(first,2),"expiry and no restart");
            first.Quests.LastChoice=DateTime.UtcNow.AddDays(-6);
            Check(!Stillheart.Choose(first,3),"single route 7 days");
            first.Quests.FrostAndEmberVindicator=true;
            Check(Stillheart.Choose(first,3) && first.Quests.TrialUntil==expired,"dual retroactive cooldown");
            Check(!Stillheart.Choose(first,2),"dual cooldown still applies");
            first.Backpack.MaxItems=1;
            Check(!FrostAndEmberMedallion.TryAward(first) && !first.Quests.FrostAndEmberMedallionClaimed,"medal pending when full");
            first.Backpack.MaxItems=125;
            Check(FrostAndEmberMedallion.TryAward(first) && !FrostAndEmberMedallion.TryAward(first),"medal retry once");
            var medal=(FrostAndEmberMedallion)first.Backpack.FindItemByType(typeof(FrostAndEmberMedallion));
            medal.OnDoubleClick(first);
            Check(first.Quests.FrostwardReadyUtc==DateTime.MinValue,"medal requires house");
            var p=World.Mobiles.Values.OfType<PlayerMobile>().First(x=>x.Name=="StillheartProbe");
            p.MoveToWorld(new Point3D(3000,1050,0),Map.Sosaria);
            var b=(FrostAndEmberOathsunder)p.Backpack.FindItemByType(typeof(FrostAndEmberOathsunder));
            var enemy=new Cow();
            enemy.MoveToWorld(new Point3D(p.X+1,p.Y,p.Z),p.Map);
            enemy.HitsMaxSeed=3000;
            enemy.Hits=enemy.HitsMax;
            Console.WriteLine("TARGET "+enemy.Hits+" attackable="+p.CanBeHarmful(enemy,false));
            for(int id=1;id<=6;id++)
            {
                p.Quests.LastChoice=DateTime.UtcNow.AddHours(-25);
                if (id>1) Check(Stillheart.Choose(p,id),"dual cooldown "+id);
                Item item=id==1 ? b : p.Quests.Relic;
                if(id==6)
                {
                    Check(p.EquipItem(b) && Stillheart.HasSeal(p) && Stillheart.CombatSource(p)==1,"craft passive with sword");
                    var gear=new Broadsword{BuiltBy=p}; var original=gear.Name;
                    p.AddToBackpack(gear);
                    item.OnDoubleClick(p);
                    p.Target.Invoke(p,gear);
                    Check(gear.Name==original && gear.InfoText5==Stillheart.Text(p,"mark"),"maker engraving");
                    var hammer=new SmithHammer();
                    int saved=0;
                    for(int n=0;n<1000;n++) if(Stillheart.Craft(p,hammer))saved++;
                    Check(saved>50 && saved<160,"tool saves "+saved+"/1000");
                    break;
                }
                Check(p.EquipItem(item),"equip "+id);
                p.Stam=1; p.Mana=1; p.Hits=10;
                if(id==1 || id==2)
                {
                    for(int n=0;n<5;n++){Ready(p);Stillheart.Attack(p,enemy,10,id==2,false);}
                    Check(p.Stam==(id==1?11:9),"frost "+id);
                    int hp=enemy.Hits;
                    for(int n=0;n<5;n++){Ready(p);Stillheart.Attack(p,enemy,10,id==2,false);}
                    Check(enemy.Hits<hp,"ember "+id);
                    if(id==1) Check(Stillheart.Burning(p),"burning");
                }
                if(id==3)
                {
                    for(int n=0;n<5;n++)
                    {
                        Ready(p);
                        var cast=new FireballSpell(p,null);
                        Stillheart.SpellHit(cast,p,enemy,12);
                        Ready(p);
                        Stillheart.SpellHit(cast,p,enemy,12);
                        if(n<4) Check(p.Mana==1,"single credit per cast "+n);
                    }
                    Check(p.Mana==11,"magic recovery");
                }
                if(id==4)
                {
                    var pet=new Cow();
                    pet.MoveToWorld(p.Location,p.Map);
                    pet.ControlMaster=p;
                    pet.Controlled=true;
                    item.OnDoubleClick(p);
                    p.Target.Invoke(p,pet);
                    Check(Cycle(p).GetType().GetField("Partner").GetValue(Cycle(p))==pet,"bound pet");
                    pet.Hits=2;
                    Check(p.EquipItem(b) && Stillheart.CombatSource(p)==1 && b.Attributes.WeaponSpeed==35,"sword wins over bell");
                    for(int n=0;n<6;n++){Ready(p);Stillheart.Attack(pet,enemy,8,false,false);}
                    Check(pet.Hits==2,"no pet proc with sword");
                    p.AddToBackpack(b);
                    Check(Stillheart.CombatSource(p)==4,"bell resumes on removal");
                    for(int n=0;n<6;n++){Ready(p);Stillheart.Attack(pet,enemy,8,false,false);}
                    Check(pet.Hits>2,"pet healing");
                }
                if(id==5)
                {
                    var friend=new PlayerMobile{Player=true,Body=400,RawStr=90};
                    friend.MoveToWorld(p.Location,p.Map);
                    var party=new Party(p); p.Party=party;
                    party.Add(friend);
                    friend.Hits=5;
                    Check(p.EquipItem(b) && Stillheart.CombatSource(p)==1,"sword wins over aid");
                    for(int n=0;n<4;n++){Ready(p);friend.Heal(2,p);Stillheart.Attack(p,enemy,10,false,false);}
                    Check(friend.Hits==13 && p.Stam==1 && p.Hits==10,"no aid and no extra buildup");
                    Ready(p);Stillheart.Attack(p,enemy,10,false,false);
                    Check(p.Stam==11 && friend.Hits==13,"only sword procs on fifth hit");
                    p.AddToBackpack(b);
                    Check(Stillheart.CombatSource(p)==5 && !Stillheart.Burning(p),"aid resumes on removal");
                    friend.Hits=5;
                    for(int n=0;n<4;n++){Ready(p);friend.Heal(2,p);}
                    Console.WriteLine("HP "+p.Hits+" "+friend.Hits); Check(p.Hits==22 && friend.Hits==25,"effective party healing");
                }
                p.AddToBackpack(item);
            }
            var house=new Server.Multis.SmallOldHouse(first,0x64);
            int floor=Map.Sosaria.GetAverageZ(3200,1250)+12;
            house.MoveToWorld(new Point3D(3200,1250,floor),Map.Sosaria);
            first.MoveToWorld(new Point3D(3200,1250,floor+7),Map.Sosaria);
            medal.MoveToWorld(new Point3D(3201,1250,floor+7),Map.Sosaria);
            Check(house.LockDown(first,medal),"house lockdown");
            var cold=first.ColdResistance;
            medal.OnDoubleClick(first);
            var until=first.Quests.FrostwardReadyUtc;
            Console.WriteLine("WARD before={0} after={1} ready={2} los={3} house={4} owner={5} locked={6} map={7} position={8}",cold,first.ColdResistance,until,first.InLOS(medal),Server.Multis.BaseHouse.FindHouseAt(medal)==house,house.IsCoOwner(first),medal.IsLockedDown,first.Map,first.Location);
            Check(first.ColdResistance==cold+5 && until>DateTime.UtcNow.AddMinutes(59) &&
                first.Quests.FrostwardExpiresUtc>DateTime.UtcNow.AddMinutes(29),"ward bonus and duration");
            medal.OnDoubleClick(first);
            Check(first.Quests.FrostwardReadyUtc==until && first.ColdResistance==cold+5,"no ward stacking");
            Console.WriteLine("RELIC PASS ALL");
            Environment.Exit(0);
        }catch(Exception ex){Console.WriteLine("RELIC FAIL "+ex); Environment.Exit(1);}
    }
}
