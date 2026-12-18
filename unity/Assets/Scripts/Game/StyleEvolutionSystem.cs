using System;
using ClassAndClan.Creation;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.Game
{
    // Value type so the yearbook retains a copy when the current look changes.
    [Serializable]
    public struct NpcOutfit
    {
        public string hair, hairColor, head, glasses, ears, outerwear;
        public bool longSleeves;
        public int palette;

        public static NpcOutfit From(CharacterData c) => new NpcOutfit
        {
            hair = c.hair, hairColor = c.hairColor, head = c.head, glasses = c.glasses,
            ears = c.ears, outerwear = c.Outerwear, longSleeves = c.LongSleeves
        };

        public void Apply(CharacterData c)
        {
            if (string.IsNullOrEmpty(hair)) return; // Earlier yearbooks use the original procedural look.
            c.hair = hair;
            c.hairColor = hairColor;
            c.head = head;
            c.glasses = glasses;
            c.ears = ears;
            c.shirt = c.UniformOptions[longSleeves ? 1 : 0];
            c.SetItem("sweater", outerwear);
            c.itemColors.keys.Clear();
            c.itemColors.values.Clear();
            if (palette == 0) return; // Original catalog colors.
            if (head == "headband" || head == "hairclip") Tint(c, "head", head);
            if (ears != "none") Tint(c, "ears", ears);
            if (glasses != "none") Tint(c, "glasses", glasses);
            if (outerwear != "none") Tint(c, "sweater", outerwear);
        }

        void Tint(CharacterData c, string slot, string id)
        {
            string[] colors = C.SlotPalette[slot];
            c.SetItemColor(slot, id, colors[(palette - 1) % colors.Length]);
        }
    }

    [Serializable]
    public class NpcStyle
    {
        public NpcOutfit current;
        public string taste;
        public int favoritePalette, interest, confidence, attachment, lastTerm;
        public int owned, saved, goodWeeks, toughWeeks, sportsWeeks;
        public bool changedGroup, ledClub, hadCrush;
        public int lastInfluenceWeek;
        public string lastInfluence, lastFashionItem;
    }

    public static class StyleEvolutionSystem
    {
        static readonly string[] Tastes = { "uniform_neat", "minimal", "sporty", "korean_cute",
            "lots_of_jewelry", "hoodie_style", "streetwear", "vintage" };
        static readonly string[] Purchases = { "cardigan", "sweater", "track_jacket", "hoodie",
            "studs", "hoops", "headband", "hairclip", "round", "square" };

        internal static bool Has(Student s, string trait) => PersonalityGrowth.HasTrait(s, trait);

        internal static bool CanBreakRules(Student s) =>
            !Has(s, "rule_follower") && !Has(s, "meticulous") && s.style.taste != "uniform_neat" &&
            (Has(s, "rule_breaker") || (s.liberty > 70 && Has(s, "expressive")));

        static int Allowance(Student s) => Math.Max(1, s.wealth + (Has(s, "big_spender") ? 1 : 0)
            - (Has(s, "thrifty") ? 1 : 0));

        static Random RandomFor(GameState state, Student s, int term) =>
            new Random(unchecked(state.seed * 7919 ^ s.id * 73856093 ^ term * 19349663));

        internal static Looks Enroll(GameState state, Student s, bool loading)
        {
            int firstTerm = (s.grade - 1) * 2 + 1;
            if (!string.IsNullOrEmpty(s.style?.current.hair))
            {
                if (!loading && s.style.lastTerm < firstTerm) Review(state, s, false);
                return null;
            }

            // Keep the exact existing procedural portrait when upgrading a save.
            var original = PeopleSystem.BuildStudentAppearance(state, s);
            var rng = RandomFor(state, s, 0);
            int term = firstTerm + ((state.clock.week - 1) / GameCatalog.TermWeeks % 2);
            var style = new NpcStyle
            {
                current = NpcOutfit.From(original), taste = Tastes[rng.Next(Tastes.Length)],
                favoritePalette = rng.Next(1, C.SlotPalette["sweater"].Length + 1),
                interest = rng.Next(15, 76), confidence = rng.Next(25, 76), attachment = rng.Next(15, 86),
                lastTerm = term
            };
            if (Has(s, "sporty")) style.taste = "sporty";
            else if (Has(s, "rule_follower")) style.taste = "uniform_neat";
            if (Has(s, "fashionista")) style.interest = 95;
            foreach (var item in new[] { original.head, original.glasses, original.ears })
                style.owned |= ItemBit(item);
            s.style = style;
            // Older cohorts and transfers have already had time to find their own style.
            if (!loading && term > 1)
            {
                style.lastTerm--;
                Review(state, s, term % 2 == 0);
            }
            else style.saved = Allowance(s);
            if (!loading || FashionSystem.Policy(state) == "strict") FashionSystem.Enforce(state, s);
            return original.looks;
        }

        internal static void ObserveWeek(GameState state, Student s, bool sportsClub)
        {
            var p = s.style;
            if (p == null) return;
            if (s.stress >= 65 || !string.IsNullOrEmpty(s.problem)) p.toughWeeks++;
            else if (s.mood >= 70 || s.feeling == "proud_grade" || s.feeling == "new_best") p.goodWeeks++;
            if (sportsClub || s.doing == "sport" || s.doing == "clique_sports_drill") p.sportsWeeks++;
            p.ledClub |= s.clubRole == "captain";
            p.hadCrush |= s.crushId >= 0 || s.partnerId >= 0;
            p.changedGroup |= s.lastGroupShiftTurn >= 0 && state.clock.Turn - s.lastGroupShiftTurn < 3;
        }

        static int ItemBit(string id)
        {
            int index = Array.IndexOf(Purchases, id);
            return index < 0 ? 0 : 1 << index;
        }

        // A small wardrobe allowance, not player currency. Owned pieces are free to reuse.
        internal static void Equip(NpcStyle p, ref string slot, string choice, int price)
        {
            if (slot == choice) return;
            int bit = ItemBit(choice);
            if (choice != "none" && (p.owned & bit) == 0)
            {
                if (p.saved < price) return;
                p.saved -= price;
                p.owned |= bit;
            }
            slot = choice;
        }

        internal static void Review(GameState state, Student s, bool secondTerm)
        {
            if (SocialSystem.IsGraduatedOrInactive(s) || (state.placed && state.player.studentId == s.id)) return;
            var p = s.style;
            int term = (s.grade - 1) * 2 + (secondTerm ? 2 : 1);
            if (p == null || p.lastTerm >= term) return;
            p.lastTerm = term;
            var rng = RandomFor(state, s, term);
            bool stream = s.grade == 4 && !secondTerm;
            bool neat = p.taste == "uniform_neat" || Has(s, "meticulous") || p.ledClub;
            bool sport = p.taste == "sporty" || p.sportsWeeks >= 4;
            string code = state.character.school?.DressCode;
            bool risk = code == "relaxed" || (code != "strict" && !neat && CanBreakRules(s));
            int confidence = p.confidence + (Has(s, "confident") ? 20 : 0) - (Has(s, "shy") ? 20 : 0)
                + Math.Max(-20, Math.Min(20, 2 * (p.goodWeeks - p.toughWeeks)));
            int chance = 25 + p.interest / 3 + confidence / 5 - p.attachment / 4 + s.grade * 2
                + (p.changedGroup ? 18 : 0) + (p.hadCrush ? 8 : 0) + (stream ? 35 : 0)
                + (Has(s, "easily_bored") ? 15 : 0) + (secondTerm ? 0 : 8);
            p.saved = Math.Min(10, p.saved + Allowance(s));
            p.goodWeeks = p.toughWeeks = p.sportsWeeks = 0;
            p.ledClub = p.hadCrush = p.changedGroup = false;
            if (rng.Next(100) >= chance) return;

            var look = p.current;
            bool covered = look.head == "hijab" || look.head == "patka" || look.head == "kopiah";
            bool female = s.gender == "female";
            if (!covered && rng.Next(100) < (stream ? 90 : 44 + p.interest / 4))
            {
                var pool = female ? C.HairForFemale : C.HairForMale;
                string hair = pool[rng.Next(pool.Length)];
                if (sport && rng.Next(3) != 0) hair = female ? "ponytail" : "crew";
                else if (neat) hair = female ? (s.grade <= 3 ? "braids" : "bun") : "side_part";
                else if (p.taste == "korean_cute") hair = female ? "bangs_bob" : "twoblock";
                else if (p.taste == "vintage") hair = female ? "earbob" : "ivy_league";
                if (hair == "long_loose" && !risk) hair = "ponytail";
                look.hair = hair;
                if (risk && p.saved >= 3 && rng.Next(100) < confidence / 2)
                {
                    string dye = C.HairColors[rng.Next(C.HairColors.Length)].id;
                    if (dye != look.hairColor) p.saved -= 3;
                    look.hairColor = dye;
                }
                else if (neat && CreationRules.HairColorBreaks(look.hairColor)) look.hairColor = "black";
            }

            if (rng.Next(100) < 42 || stream)
                look.longSleeves = !sport && (neat || p.taste == "vintage" || rng.Next(3) == 0);
            if (rng.Next(100) < 62 || stream)
            {
                string layer = sport ? "track_jacket" : neat ? "cardigan" : p.taste switch
                {
                    "korean_cute" => "cardigan",
                    "hoodie_style" when risk => "hoodie",
                    "streetwear" => risk ? "hoodie" : "track_jacket",
                    "minimal" => "none",
                    _ => "sweater"
                };
                if (look.outerwear != "none" && rng.Next(100) < 45) layer = "none";
                Equip(p, ref look.outerwear, layer, 4);
            }
            if (code != "strict" && !covered && (female || p.taste == "korean_cute") && rng.Next(100) < 45)
                Equip(p, ref look.head, neat || p.taste == "minimal" ? "none" :
                    sport ? "headband" : rng.Next(2) == 0 ? "hairclip" : "headband", 1);
            if (code != "strict" && !covered && rng.Next(100) < 38)
            {
                bool jewelry = p.taste == "lots_of_jewelry" || (!neat && !sport && confidence > 55);
                Equip(p, ref look.ears, jewelry ? (risk && rng.Next(2) == 0 ? "hoops" : "studs") : "none", 2);
            }
            if (look.glasses != "none" && rng.Next(100) < 24)
                Equip(p, ref look.glasses, look.glasses == "round" ? "square" : "round", 3);
            if (rng.Next(100) < p.interest) look.palette = p.favoritePalette;
            p.current = look;
            PeopleSystem.InvalidateStudentLook(s.id);
        }
    }
}
