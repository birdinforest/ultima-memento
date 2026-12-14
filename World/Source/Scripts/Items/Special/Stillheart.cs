using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Server.Mobiles;
using Server.Gumps;
using Server.Network;
using Server.Misc;
using Server.Localization;
using Server.Engines.PartySystem;
using Server.Targeting;

namespace Server.Items
{
    public static partial class Stillheart
    {
        public const int Sword = 0x7820;
        public static string Text(Mobile m, string key)
        {
            return StringCatalog.ResolveByKey(m.Account, "fe.relic." + key);
        }
        public static bool Eligible(PlayerMobile p)
        {
            return FrostAndEmber.Enabled && p != null && p.Alive && p.Quests != null &&
                (p.Quests.FrostAndEmberVindicator || p.Quests.FrostAndEmberLedgerTitle);
        }
        public static void Initialize()
        {
            EventSink.Login += e =>
            {
                var blade = e.Mobile.Weapon as FrostAndEmberOathsunder;
                if (blade != null) blade.RefreshResonance(e.Mobile);
            };
            EventSink.Logout += e => States.Remove(e.Mobile);
            EventSink.PlayerDeath += e => States.Remove(e.Mobile);
        }
        internal static void FirstEnding(PlayerMobile p)
        {
            if (!Eligible(p)) return;
            var blade = p.Weapon as FrostAndEmberOathsunder;
            if (blade != null) blade.RefreshResonance(p);
            Open(p);
        }
        private static TimeSpan Remaining(PlayerQuestContext q, DateTime now)
        {
            if (q.Resonance == 0 || now < q.TrialUntil) return TimeSpan.Zero;
            return q.LastChoice.AddDays(q.FrostAndEmberVindicator && q.FrostAndEmberLedgerTitle ? 1 : 7) - now;
        }
        private static string Clock(TimeSpan left)
        {
            int minutes = (int)Math.Ceiling(left.TotalMinutes);
            return String.Format("{0:00}:{1:00}", minutes / 60, minutes % 60);
        }
        // The 4005 artwork has transparent padding above the visible arrow.
        private const int ArrowCenterY = 12;
        private static readonly int[] IconSizes = { 48, 38, 30, 24, 26, 24 };
        private static void Icon(Gump g, PlayerMobile p, int x, int y, int id, bool basic)
        {
            g.AddItem(x, y, Sword + id - 1);
            string tip = Text(p, "name" + id) + "\n" + Text(p, basic ? "base" : "detail" + id);
            if (!basic)
            {
                tip += "\n" + Text(p, "cycle" + id);
                tip = tip.Replace("。", "。\n").Replace(". ", ".\n").Replace("\n\n", "\n").TrimEnd();
            }
            g.AddTooltip("FETIP:" + g.Intern(tip));
        }
        internal static void BladeReceived(PlayerMobile p)
        {
            p.CloseGump(typeof(BladeReceipt));
            p.SendGump(new BladeReceipt(p));
        }
        private sealed class BladeReceipt : Gump
        {
            public BladeReceipt(PlayerMobile p) : base(80, 100)
            {
                AddBackground(0, 0, 486, 254, 9200);
                AddLabel(22, 17, 1152, Text(p, Eligible(p) ? "awake" : "bladeTitle"));
                Icon(this, p, 24, 58, 1, !Eligible(p));
                AddHtml(90, 53, 373, 92, FrostAndEmber.FormatHtml(Text(p, Eligible(p) ? "detail1" : "bladeBody")), false, false);
                AddHtml(22, 146, 440, 58, FrostAndEmber.FormatHtml(Text(p, Eligible(p) ? "priority" : "bladeHint")), false, false);
                AddButton(22, 211, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddLabel(62, 211, 1152, Text(p, "ok"));
            }
        }
        private static bool CanAccess(PlayerMobile p, Item item)
        {
            return HasRecord(p) && !item.Deleted && (item is FrostAndEmberOathsunder || Eligible(p) && p.Quests.Relic == item) &&
                (item.Parent == p || (p.Backpack != null && item.IsChildOf(p.Backpack)));
        }
        internal static void Menu(Mobile from, Item item, System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry> list)
        {
            var p = from as PlayerMobile;
            if (CanAccess(p, item)) list.Insert(0, new ChangeEntry(p, item));
        }
        private sealed class ChangeEntry : Server.ContextMenus.ContextMenuEntry
        {
            readonly PlayerMobile player;
            readonly Item relic;
            internal ChangeEntry(PlayerMobile p, Item item)
                : base((item is FrostAndEmberOathsunder ? 65216 : 65210) + (AccountLang.IsChinese(AccountLang.GetLanguageCode(p.Account)) ? 0 : 1), 2)
            { player = p; relic = item; }
            public override void OnClick()
            {
                if (!CanAccess(player, relic)) return;
                if (relic is FrostAndEmberOathsunder) BladeReceived(player); else Open(player);
            }
        }
        public static void Open(PlayerMobile p)
        {
            if (!Eligible(p)) return;
            p.CloseGump(typeof(Choice));
            p.SendGump(new Choice(p, 0));
        }
        // FEUI is a hint for the Expedition client. Keep the payload standard UO HTML.
        private static void StyledText(Gump g, int x, int y, int width, int height,
            string role, string text, string color, bool scroll = false)
        {
            string html = "<FEUI role=" + role + "><BASEFONT COLOR=" + color + ">" +
                FrostAndEmber.FormatHtml(text) + "</BASEFONT>";
            g.AddHtml(x, y, width, height, html, scroll, scroll, false);
        }

        private sealed class Choice : Gump
        {
            readonly PlayerMobile owner;
            readonly int selected;
            readonly bool canConfirm;
            public Choice(PlayerMobile p, int choice) : base(55, 42)
            {
                owner = p;
                selected = choice;
                var q = p.Quests;
                var now = DateTime.UtcNow;
                var left = Remaining(q, now);
                bool ready = left <= TimeSpan.Zero;
                bool trial = now < q.TrialUntil;
                bool first = q.Resonance == 0;
                AddBackground(0, 0, 600, 614, 9200);
                const string ink = "#211B16", heading = "#1B1209";
                StyledText(this, 22, 11, 289, 30, "title", Text(p, first ? "first" : "title"), heading);
                StyledText(this, 323, 14, 255, 24, "name", trial ? Text(p, "trial") + Clock(q.TrialUntil - now) :
                    ready ? Text(p, "ready") : Text(p, "remaining") + Clock(left), heading);
                string intro = Text(p, trial ? "trialInfo" : first && q.TrialUntil == DateTime.MinValue ? "legacy" : "normal");
                StyledText(this, 22, 46, 556, 78, "note", intro, ink, true);
                const int rowHeight = 50, textHeight = 44;
                for (int i = 2; i <= 6; i++)
                {
                    int center = 125 + (i - 2) * rowHeight + rowHeight / 2;
                    int size = IconSizes[i - 1];
                    Icon(this, p, 44 - size / 2, center - size / 2, i, false);
                    AddButton(76, center - ArrowCenterY, 4005, 4007, i, GumpButtonType.Reply, 0);
                    StyledText(this, 110, center - textHeight / 2, 136, textHeight, "name", Text(p, "name" + i), heading);
                    StyledText(this, 251, center - textHeight / 2, 307, textHeight, "note", Text(p, i.ToString()), ink);
                    if (q.Resonance == i) StyledText(this, 560, center - 12, 18, 24, "name", "*", "#164518");
                }
                StyledText(this, 22, 380, 556, 44, "note", Text(p, "priority"), ink);
                string description = choice == 0 ? Text(p, "rules") :
                    Text(p, "cycle" + choice) + "\n" + Text(p, "detail" + choice);
                StyledText(this, 22, 429, 556, 91, "note", description, ink, true);
                StyledText(this, 22, 525, 556, 42, "note", Text(p, "returnHint"), ink);
                const int footerCenter = 580;
                canConfirm = choice > 0 && ready && !Active(q, choice);
                if (canConfirm)
                {
                    AddButton(24, footerCenter - ArrowCenterY, 4005, 4007, 7, GumpButtonType.Reply, 0);
                    StyledText(this, 58, footerCenter - 12, 350, 24, "button", Text(p, "confirm") + " " + Text(p, "name" + choice), heading);
                }
                AddButton(415, footerCenter - ArrowCenterY, 4005, 4007, 8, GumpButtonType.Reply, 0);
                StyledText(this, 449, footerCenter - 12, 129, 24, "button", Text(p, "guide"), heading);
            }
            public override void OnResponse(NetState sender, RelayInfo info)
            {
                if (sender.Mobile != owner || !Eligible(owner)) return;
                int id = info.ButtonID;
                if (id >= 2 && id <= 6) owner.SendGump(new Choice(owner, id));
                else if (id == 8) Open(owner);
                else if (id == 7 && canConfirm && !Choose(owner, selected)) Open(owner);
            }
        }
        private static bool Active(PlayerQuestContext q, int id)
        {
            return q.Resonance == id && (q.Relic != null && !q.Relic.Deleted);
        }
        internal static bool Choose(PlayerMobile p, int id)
        {
            if (!Eligible(p) || id < 2 || id > 6 || p.Backpack == null || p.Holding != null) return false;
            var q = p.Quests;
            if (Active(q, id) || Remaining(q, DateTime.UtcNow) > TimeSpan.Zero)
            {
                p.SendMessage(Text(p, "wait"));
                return false;
            }
            var old = q.Relic;
            if (old != null && !old.Deleted && (!old.IsChildOf(p.Backpack) || old is Container && ((Container)old).Items.Count != 0))
            {
                p.SendMessage(Text(p, "return"));
                return false;
            }
            Item next = null;
            switch (id)
            {
                case 2: next = new EmberQuiver(); break;
                case 3: next = new StillheartCodex(); break;
                case 4: next = new BeastChime(); break;
                case 5: next = new VanguardOath(); break;
                case 6: next = new ForgeSeal(); break;
            }
            if (next != null && !p.Backpack.TryDropItem(p, next, false))
            {
                next.Delete();
                p.SendMessage(Text(p, "full"));
                return false;
            }
            if (old != null && !old.Deleted) old.Delete();
            var now = DateTime.UtcNow;
            if (q.Resonance == 0) q.TrialUntil = now.AddHours(24);
            q.Relic = next;
            q.Resonance = id;
            q.LastChoice = now;
            var blade = p.Weapon as FrostAndEmberOathsunder;
            if (blade != null) blade.RefreshResonance(p);
            if (CombatSource(p) != 1) States.Remove(p);
            p.SendMessage(Text(p, "chosen") + " " + Text(p, "name" + id));
            Visual(p, id, false, Pulse.Claim);
            return true;
        }
        public static bool Owns(Mobile m, Item item)
        {
            var p = m as PlayerMobile;
            return Eligible(p) && p.Quests.Relic == item;
        }
        // All combat entry points, including delayed spells and pet hits, use this resolver.
        internal static int CombatSource(PlayerMobile p)
        {
            if (!Eligible(p)) return 0;
            if (p.Weapon is FrostAndEmberOathsunder) return 1;
            var q = p.Quests;
            return q.Resonance >= 2 && q.Resonance <= 5 && q.Relic != null &&
                !q.Relic.Deleted && q.Relic.Parent == p ? q.Resonance : 0;
        }
        internal static void BladeChanged(Mobile m)
        {
            Cycle old;
            if (!States.TryGetValue(m, out old)) return;
            // Drop partial charges and the active blade phase, preserve pet binding and relic cooldown.
            var partner = old.Partner;
            var ready = old.RelicReady;
            States.Remove(m);
            var next = State(m);
            next.Partner = partner;
            next.RelicReady = ready;
        }
        private sealed class Cycle
        {
            public int Count, Charges;
            public bool Ember, NextEmber;
            public DateTime Last, Ready, Until, Tick;
            public Mobile Partner;
            public DateTime NextSpark, RelicReady;
        }
        private static readonly ConditionalWeakTable<Mobile, Cycle> States = new ConditionalWeakTable<Mobile, Cycle>();
        static Cycle State(Mobile p)
        {
            return States.GetValue(p, m => new Cycle());
        }
        // FixedXYZ signature shared with StillheartEffect. The graphic identifies the relic.
        internal enum Pulse { Resonance, Impact, Claim, Link, Mark, Salvage, Burst }
        internal static void Visual(Mobile m, int id, bool fire, Pulse pulse)
        {
            if (m.Map == null || m.Map == Map.Internal || id < 1 || id > 6) return;
            Effects.SendLocationEffect(m.Location, m.Map, Sword + id - 1, 15, 10,
                0x480 + (int)pulse * 2 + (fire ? 1 : 0), 0);
        }
        static void FX(PlayerMobile p, bool fire)
        {
            Visual(p, CombatSource(p), fire, Pulse.Resonance);
            p.PlaySound(fire ? 0x208 : 0x64F);
        }
        static bool Advance(PlayerMobile p, Cycle c, int hits, int delay, double throttle)
        {
            var now = DateTime.UtcNow;
            if (now < c.Tick || now < c.Until) return false;
            if ((now - c.Last).TotalSeconds > 30) { c.Count = 0; c.NextEmber = false; }
            c.Last = now;
            c.Tick = now.AddSeconds(throttle);
            c.Count = Math.Min(hits, c.Count + 1);
            if (c.Count < hits || now < c.Ready || (delay > 0 && now < c.RelicReady)) return false;
            c.Count = 0;
            c.Ember = c.NextEmber;
            c.NextEmber = !c.Ember;
            c.Ready = now.AddSeconds(delay);
            if (delay > 0) c.RelicReady = c.Ready;
            FX(p, c.Ember);
            p.SendMessage(Text(p, c.Ember ? "ember" : "frost"));
            return true;
        }
        public static bool Burning(Mobile p)
        {
            Cycle c;
            return CombatSource(p as PlayerMobile) == 1 && States.TryGetValue(p, out c) && c.Ember && c.Until > DateTime.UtcNow;
        }
        static bool Enemy(Mobile m)
        {
            var b = m as BaseCreature;
            return b != null && !b.Controlled && !b.Summoned && !b.Deleted && b.Alive;
        }
        static void Hit(Mobile p, Mobile m, int damage, bool fire)
        {
            if (!Enemy(m) || !p.CanBeHarmful(m, false)) return;
            Visual(m, CombatSource(p as PlayerMobile), fire, Pulse.Burst);
            p.DoHarmful(m, true);
            AOS.Damage(m, p, damage, 0, fire ? 100 : 0, fire ? 0 : 100, 0, 0);
        }
        private static readonly ConditionalWeakTable<Server.Spells.Spell, object> CountedSpells =
            new ConditionalWeakTable<Server.Spells.Spell, object>();
        public static void SpellHit(Server.Spells.Spell cast, Mobile from, Mobile target, int damage)
        {
            if (!FrostAndEmber.Enabled || cast == null || cast.Caster != from || damage <= 0 || !Enemy(target)) return;
            var p = from as PlayerMobile;
            if (CombatSource(p) != 3) return;
            object seen;
            if (CountedSpells.TryGetValue(cast, out seen)) return;
            CountedSpells.Add(cast, new object());
            Attack(p, target, damage, false, true);
        }
        public static void Attack(Mobile from, Mobile target, int damage, bool ranged, bool spell)
        {
            if (!FrostAndEmber.Enabled || damage <= 0 || !Enemy(target) || from == null || from.Map != target.Map) return;
            var pet = from as BaseCreature;
            var p = (pet == null ? from : pet.ControlMaster) as PlayerMobile;
            if (!Eligible(p) || !p.CanBeHarmful(target, false)) return;
            int id = CombatSource(p);
            if (id == 0 || (pet != null) != (id == 4)) return;
            var c = State(p);
            // Light contact accent, independent of proc timing. Never consume charges for visuals.
            if (((id == 1 || id == 5) && !spell && !ranged || id == 2 && ranged ||
                 id == 3 && spell || id == 4 && c.Partner == pet && pet.Controlled &&
                 p.Map == pet.Map && p.InRange(pet, 12)) && DateTime.UtcNow >= c.NextSpark)
            {
                c.NextSpark = DateTime.UtcNow.AddMilliseconds(450);
                Visual(target, id, c.Until > DateTime.UtcNow ? c.Ember : c.NextEmber, Pulse.Impact);
            }
            if (id == 4)
            {
                if (c.Partner != pet || !pet.Controlled || p.Map != pet.Map || !p.InRange(pet, 12)) return;
                if ((!c.NextEmber || (DateTime.UtcNow - c.Last).TotalSeconds > 30) && pet.Hits >= pet.HitsMax) return;
                if (!Advance(p, c, 6, 12, 0.7)) return;
                if (c.Ember) Hit(p, target, 20, true);
                else
                {
                    pet.Hits += Math.Min(30, Math.Max(1, pet.HitsMax * 3 / 100));
                    Visual(pet, 4, false, Pulse.Link);
                }
            }
            else if (id == 3 && spell && Advance(p, c, 5, 0, 1))
            {
                if (c.Ember) Hit(p, target, Utility.RandomMinMax(15, 25), true);
                else p.Mana += 10;
            }
            else if (id == 2 && !spell && ranged && Advance(p, c, 5, 10, 0.5))
            {
                Hit(p, target, Utility.RandomMinMax(12, 18), c.Ember);
                if (!c.Ember) p.Stam += 8;
                else
                {
                    var near = target.GetMobilesInRange(2);
                    try
                    {
                        foreach (var other in near.Cast<Mobile>().Where(m => m != target && Enemy(m) &&
                            p.InLOS(m) && Server.Spells.SpellHelper.ValidIndirectTarget(p, m) &&
                            p.CanBeHarmful(m, false)).Take(3).ToArray()) Hit(p, other, Utility.RandomMinMax(6, 10), true);
                    }
                    finally { near.Free(); }
                }
            }
            else if (id == 1 && !spell && !ranged)
            {
                if (c.Until > DateTime.UtcNow && c.Charges > 0)
                {
                    c.Charges--;
                    if (c.Ember) Hit(p, target, 5, true);
                    else p.Hits += 3;
                }
                else if (Advance(p, c, 5, 0, 0.5))
                {
                    c.Until = DateTime.UtcNow.AddSeconds(8);
                    c.Charges = c.Ember ? 4 : 5;
                    if (c.Ember) Hit(p, target, Utility.RandomMinMax(12, 18), true);
                    else p.Stam += 10;
                }
            }
            else if (id == 5 && !spell && !ranged) Aid(p, p);
        }
        public static void Bind(Mobile m, Item bell)
        {
            if (Owns(m, bell) && bell.Parent == m)
                m.BeginTarget(12, false, TargetFlags.None, (from, target) =>
                {
                    var pet = target as BaseCreature;
                    if (Owns(from, bell) && bell.Parent == from && pet != null && pet.Controlled && pet.ControlMaster == from)
                    {
                        var c = State(from);
                        c.Partner = pet;
                        Visual(from, 4, false, Pulse.Link);
                        Visual(pet, 4, false, Pulse.Link);
                        if (CombatSource(from as PlayerMobile) == 4) c.Count = 0;
                        from.SendMessage(Text(from, "bound") + " " + pet.Name);
                    }
                });
        }
        public static void Healing(Mobile healer, Mobile patient, int amount, bool cured = false)
        {
            var p = healer as PlayerMobile;
            if (!FrostAndEmber.Enabled || p == null || patient == p || amount <= 0 || (!cured && patient.Hits >= patient.HitsMax) ||
                p.Map != patient.Map || !p.InRange(patient, 12)) return;
            var pet = patient as BaseCreature;
            var ally = (pet == null ? patient : pet.ControlMaster) as PlayerMobile;
            if (ally == null || (ally != p && (Party.Get(p) == null || Party.Get(p) != Party.Get(ally)))) return;
            FrostAndEmberAscension.Support(p, ally);
            if (CombatSource(p) == 5)
                Aid(p, ally);
        }
        private static void Aid(PlayerMobile p, PlayerMobile ally)
        {
            var party = Party.Get(p);
            if (party != null)
                ally = party.Members.Select(x => x.Mobile).OfType<PlayerMobile>()
                    .Where(m => m != p && m.Alive && m.Map == p.Map && p.InRange(m, 10) && p.InLOS(m) &&
                        p.CanBeBeneficial(m, false))
                    .OrderBy(m => m.Hits / (double)Math.Max(1, m.HitsMax)).FirstOrDefault() ?? p;
            var c = State(p);
            if (!Advance(p, c, 4, 12, 1.5)) return;
            foreach (var m in new[] { p, ally }.Distinct())
            {
                if (m != p) Visual(m, 5, c.Ember, Pulse.Link);
                if (c.Ember) { m.Mana += 8; m.Stam += 10; }
                else m.Hits += 12;
            }
        }
        public static bool HasSeal(Mobile from)
        {
            var p = from as PlayerMobile;
            return Eligible(p) && p.Quests.Resonance == 6 && p.Quests.Relic is ForgeSeal &&
                p.Backpack != null && p.Quests.Relic.IsChildOf(p.Backpack);
        }
        public static bool Craft(Mobile from, BaseTool tool)
        {
            var p = from as PlayerMobile;
            if (tool is BaseRunicTool || !HasSeal(from)) return false;
            bool save = Utility.Random(10) == 0;
            if (save) FX(p, true);
            return save;
        }
    }

    public sealed class EmberQuiver : ArcherQuiver
    {
        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            Stillheart.Menu(from, this, list);
        }
        public override string DisplayNameLocalizationKey => "fe.relic.name2";
        public override bool Nontransferable => true;
        public override bool CanEquip(Mobile m) { return Stillheart.Owns(m, this) && base.CanEquip(m); }
        public override int FireResistance { get { return 5; } }
        public override int ColdResistance { get { return 5; } }
        public EmberQuiver() : base()
        {
            ItemID = 0x7821;
            Name = "EmberQuiver";
            Hue = 0;
            LootType = LootType.Blessed;
            Attributes.AttackChance = 10; Attributes.WeaponDamage = 15; LowerAmmoCost = 20;
        }
        public EmberQuiver(Serial s) : base(s) { }
        public override void Serialize(GenericWriter w) { base.Serialize(w); w.Write(0); }
        public override void Deserialize(GenericReader r) { base.Deserialize(r); r.ReadInt(); ItemID = 0x7821; }
    }

    public sealed class StillheartCodex : Spellbook
    {
        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            Stillheart.Menu(from, this, list);
        }
        public override string DisplayNameLocalizationKey => "fe.relic.name3";
        public override bool Nontransferable => true;
        public override bool CanEquip(Mobile m) { return Stillheart.Owns(m, this) && base.CanEquip(m); }
        public StillheartCodex() : base()
        {
            ItemID = 0x7822;
            Name = "StillheartCodex";
            Hue = 0;
            LootType = LootType.Blessed;
            Content = ulong.MaxValue; Attributes.SpellDamage = 15; Attributes.LowerManaCost = 8; Attributes.RegenMana = 2; Attributes.BonusInt = 5; Attributes.CastRecovery = 2;
        }
        public StillheartCodex(Serial s) : base(s) { }
        public override void Serialize(GenericWriter w) { base.Serialize(w); w.Write(0); }
        public override void Deserialize(GenericReader r) { base.Deserialize(r); r.ReadInt(); ItemID = 0x7822; }
    }

    public sealed class BeastChime : BaseTrinket
    {
        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            Stillheart.Menu(from, this, list);
        }
        public override string DisplayNameLocalizationKey => "fe.relic.name4";
        public override bool Nontransferable => true;
        public override bool CanEquip(Mobile m) { return Stillheart.Owns(m, this) && base.CanEquip(m); }
        public BeastChime() : base(0x7823)
        {
            ItemID = 0x7823;
            Name = "BeastChime";
            Hue = 0;
            LootType = LootType.Blessed;
            SkillBonuses.SetValues(0, SkillName.Taming, 5); SkillBonuses.SetValues(1, SkillName.Druidism, 5); SkillBonuses.SetValues(2, SkillName.Veterinary, 5); Attributes.RegenMana = 2; Attributes.Luck = 50;
        }
        public BeastChime(Serial s) : base(s) { }
        public override void Serialize(GenericWriter w) { base.Serialize(w); w.Write(0); }
        public override void Deserialize(GenericReader r) { base.Deserialize(r); r.ReadInt(); ItemID = 0x7823; }
        public override void OnDoubleClick(Mobile m) { Stillheart.Bind(m, this); }
    }

    public sealed class VanguardOath : BaseTrinket
    {
        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            Stillheart.Menu(from, this, list);
        }
        public override string DisplayNameLocalizationKey => "fe.relic.name5";
        public override bool Nontransferable => true;
        public override bool CanEquip(Mobile m) { return Stillheart.Owns(m, this) && base.CanEquip(m); }
        public VanguardOath() : base(0x7824)
        {
            ItemID = 0x7824;
            Name = "VanguardOath";
            Hue = 0;
            LootType = LootType.Blessed;
            Attributes.DefendChance = 10; Attributes.BonusHits = 5; Attributes.BonusMana = 5; Attributes.RegenHits = 2; Attributes.RegenMana = 1;
        }
        public VanguardOath(Serial s) : base(s) { }
        public override void Serialize(GenericWriter w) { base.Serialize(w); w.Write(0); }
        public override void Deserialize(GenericReader r) { base.Deserialize(r); r.ReadInt(); ItemID = 0x7824; }
    }

    public sealed class ForgeSeal : Item
    {
        public override void GetContextMenuEntries(Mobile from, System.Collections.Generic.List<Server.ContextMenus.ContextMenuEntry> list)
        {
            base.GetContextMenuEntries(from, list);
            Stillheart.Menu(from, this, list);
        }
        public override string DisplayNameLocalizationKey => "fe.relic.name6";
        public override bool Nontransferable => true;
        public override bool CanEquip(Mobile m) { return Stillheart.Owns(m, this) && base.CanEquip(m); }
        public ForgeSeal() : base(0x7825)
        {
            ItemID = 0x7825;
            Name = "ForgeSeal";
            Hue = 0;
            LootType = LootType.Blessed;

        }
        public ForgeSeal(Serial s) : base(s) { }
        public override void Serialize(GenericWriter w) { base.Serialize(w); w.Write(0); }
        public override void Deserialize(GenericReader r) { base.Deserialize(r); r.ReadInt(); ItemID = 0x7825; }
        public override void OnDoubleClick(Mobile m)
        {
            if (!Stillheart.Owns(m, this) || !IsChildOf(m.Backpack)) return;
            m.BeginTarget(2, false, TargetFlags.None, (from, target) =>
            {
                var item = target as Item;
                if (item == null || !Stillheart.Owns(from, this) || !IsChildOf(from.Backpack) ||
                    !item.IsChildOf(from.Backpack) || item.Stackable || item.BuiltBy != from ||
                    !(item is BaseWeapon || item is BaseArmor) || !String.IsNullOrEmpty(item.InfoText5)) return;
                item.InfoText5 = Stillheart.Text(from, "mark");
                Stillheart.Visual(from, 6, true, Stillheart.Pulse.Mark);
            });
        }
    }
}
