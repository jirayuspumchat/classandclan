using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.School;
using static ClassAndClan.Game.StyleEvolutionSystem;

namespace ClassAndClan.Game
{
    [Serializable]
    public class FashionState
    {
        public int lastWeek;
        public List<FashionTrend> trends = new List<FashionTrend>();
        public bool councilManaged;
        public DressCodeMotion motion;
        [NonSerialized] internal IDressCodeCouncilRules councilRules;
    }

    [Serializable]
    public class FashionTrend
    {
        public string slot, item;
        public int count, change, heat;
        public static string Key(string slot, string item) =>
            (slot == "hair" || slot == "sweater" ? "cc." : "cc.acc.") + slot + "." + item;
    }

    public static class FashionSystem
    {
        public static string Policy(GameState state) => state.character.school?.DressCode ?? "standard";

        static bool Active(Student s) => !SocialSystem.IsGraduatedOrInactive(s) && s.grade >= 1;
        static bool Covered(string head) => head == "hijab" || head == "kopiah" || head == "patka";
        static bool IsPlayer(GameState state, Student s) => state.placed && state.player.studentId == s.id;
        static NpcOutfit Outfit(GameState state, Student s) =>
            IsPlayer(state, s) ? NpcOutfit.From(state.character) : s.style?.current ?? default;

        public static bool CanSetPolicyDirectly(GameState state) => state.fashion?.councilManaged != true;

        public static void SetPolicy(GameState state, string code)
        {
            if (CanSetPolicyDirectly(state)) ApplyPolicy(state, code);
        }

        internal static void ApplyPolicy(GameState state, string code)
        {
            if (code == Policy(state) || !SchoolSettingsCatalog.Find("dress").Valid(code)) return;
            state.character.school ??= SchoolSettings.CreateDefault();
            state.character.school.dressCode = code;
            foreach (var s in state.world.students)
                if (Active(s) && !IsPlayer(state, s) && s.style != null) Enforce(state, s);
            // Policy changes reset the baseline, so removals are not counted as a new fad.
            state.fashion ??= new FashionState();
            state.fashion.trends = Survey(state, null);
        }

        internal static void Enforce(GameState state, Student s)
        {
            if (IsPlayer(state, s) || !Active(s) || s.style == null) return;
            string code = Policy(state);
            if (code == "relaxed" || (code == "standard" && CanBreakRules(s))) return;
            var look = s.style.current;
            if (CreationRules.DressViolation(code, "hair", look.hair)) look.hair = "ponytail";
            if (CreationRules.DressViolation(code, "hairColor", look.hairColor)) look.hairColor = "black";
            if (CreationRules.DressViolation(code, "head", look.head)) look.head = "none";
            if (CreationRules.DressViolation(code, "ears", look.ears)) look.ears = "none";
            if (CreationRules.DressViolation(code, "sweater", look.outerwear)) look.outerwear = "none";
            if (!look.Equals(s.style.current)) Commit(state, s, look, "policy", "");
        }

        static void Commit(GameState state, Student s, NpcOutfit look, string source, string item)
        {
            s.style.current = look;
            s.style.lastInfluenceWeek = state.clock.week;
            s.style.lastInfluence = source;
            s.style.lastFashionItem = item;
            PeopleSystem.InvalidateStudentLook(s.id);
        }

        // Only visible features can become trends. Religious garments are never fashion items.
        static string Item(NpcOutfit look, string slot)
        {
            switch (slot)
            {
                case "hair": return Covered(look.head) ? null : look.hair;
                case "head": return Covered(look.head) ? null : look.head;
                case "ears": return Covered(look.head) ? null : look.ears;
                case "glasses": return look.glasses;
                case "sweater": return look.outerwear;
                default: return null;
            }
        }

        static readonly string[] Slots = { "hair", "head", "ears", "glasses", "sweater" };

        public static List<FashionTrend> Survey(GameState state, List<FashionTrend> previous)
        {
            var counts = new Dictionary<(string slot, string item), int>();
            foreach (var s in state.world.students)
            {
                if (!Active(s)) continue;
                var look = Outfit(state, s);
                foreach (var slot in Slots)
                {
                    var item = Item(look, slot);
                    if (string.IsNullOrEmpty(item) || item == "none") continue;
                    counts.TryGetValue((slot, item), out int n);
                    counts[(slot, item)] = n + 1;
                }
            }
            var trends = new List<FashionTrend>();
            foreach (var pair in counts)
            {
                var old = previous?.Find(x => x.slot == pair.Key.slot && x.item == pair.Key.item);
                int change = previous == null || previous.Count == 0 ? 0 : pair.Value - (old?.count ?? 0);
                trends.Add(new FashionTrend
                {
                    slot = pair.Key.slot, item = pair.Key.item, count = pair.Value, change = change,
                    heat = Math.Max(0, (old?.heat ?? 0) * 2 / 3 + change)
                });
            }
            return trends.OrderByDescending(t => t.heat).ThenByDescending(t => t.count)
                .ThenBy(t => t.item, StringComparer.Ordinal).ToList();
        }

        // Snapshot all sources before anyone copies a look. A new detail can travel
        // one friendship hop per week, independently of the order of the students.
        internal static void EndWeek(GameState state)
        {
            var f = state.fashion ??= new FashionState();
            int week = state.clock.week;
            if (f.lastWeek >= week) return;
            var students = state.world.students;
            var looks = new NpcOutfit[students.Count];
            var friends = new int[students.Count];
            var strength = new int[students.Count];
            var seniors = new Dictionary<(string club, int grade, int group), Student>();
            var gangs = new Dictionary<int, CliqueRecord>();
            bool Valid(int id) => id >= 0 && id < students.Count && Active(students[id]);
            string Club(Student s) => (IsPlayer(state, s) ? state.clubs?.playerClubId : s.club) ?? "";
            void Candidate(Student s, string club)
            {
                var key = (club, s.grade, club == "" ? s.group : -1);
                int Rank(Student x) => (x.clubRole == "captain" ? 4 : 0) + (x.cliqueRole == "leader" ? 2 : 0) + x.tier;
                if (!seniors.TryGetValue(key, out var other) || Rank(s) > Rank(other) ||
                    (Rank(s) == Rank(other) && s.id < other.id)) seniors[key] = s;
            }
            foreach (var s in students)
            {
                if (!Active(s)) continue;
                looks[s.id] = Outfit(state, s);
                friends[s.id] = Valid(s.friend) && s.friend != s.id ? s.friend : -1;
                if (friends[s.id] >= 0) strength[s.id] = 65;
                Candidate(s, "");
                seniors.TryAdd(("", s.grade, -1), s);
                if (Club(s).Length > 0) Candidate(s, Club(s));
            }
            void Link(int a, int b, int bond)
            {
                if (bond < 65 || !Valid(a) || !Valid(b) || a == b) return;
                if (bond > strength[a] || (bond == strength[a] && b < friends[a]))
                {
                    strength[a] = bond;
                    friends[a] = b;
                }
            }
            if (state.social?.peerEdges != null)
                foreach (var e in state.social.peerEdges)
                    if (e != null && e.bond >= 65 && e.tension < 50)
                    {
                        Link(e.a, e.b, e.bond);
                        Link(e.b, e.a, e.bond);
                    }
            if (state.relations != null)
                foreach (var r in state.relations)
                    if (r != null && r.known && r.student >= 0) Link(r.student, state.player.studentId, r.close);
            if (state.social?.cliques != null)
                foreach (var c in state.social.cliques)
                    if (c?.memberIds != null) gangs[c.id] = c;

            int Senior(Student s)
            {
                string club = Club(s);
                if (club.Length > 0)
                    for (int g = s.grade + 1; g <= GameCatalog.Grades; g++)
                        if (seniors.TryGetValue((club, g, -1), out var member)) return member.id;
                if (seniors.TryGetValue(("", s.grade + 1, s.group), out var peer)) return peer.id;
                return seniors.TryGetValue(("", s.grade + 1, -1), out var older) ? older.id : -1;
            }

            var hot = f.trends?.Where(t => t.heat > 0 && t.count >= 2).Take(3).ToArray();
            foreach (var s in students)
            {
                if (!Active(s) || IsPlayer(state, s) || s.style == null) continue;
                var p = s.style;
                if (p.lastInfluenceWeek > 0 && week - p.lastInfluenceWeek < 4) continue;
                int chance = 3 + p.interest / 15 - p.attachment / 25 + (Has(s, "follower") ? 6 : 0)
                    + (Has(s, "social_media") ? 4 : 0) - (Has(s, "loner") ? 2 : 0);
                // Allocate a generator only for students considering a change this week.
                uint seed = PeopleSystem.Hash(state.seed ^ 0x46415348, week, s.id);
                if (seed % 100 >= Math.Max(1, chance)) continue;
                var rng = new Random(unchecked((int)seed));

                int friend = friends[s.id], senior = Senior(s), gang = -1;
                int gangWeight = 0;
                if (gangs.TryGetValue(s.cliqueId, out var c) && c.memberIds.Count > 0)
                {
                    gang = rng.Next(2) == 0 ? c.leaderId : c.memberIds[rng.Next(c.memberIds.Count)];
                    if (gang == s.id || !Valid(gang) || !c.memberIds.Contains(gang))
                        gang = c.memberIds.Find(id => id != s.id && Valid(id));
                    if (gang != s.id && Valid(gang) && c.memberIds.Contains(gang))
                        gangWeight = 10 + c.cohesion / 4 + c.status / 10;
                }
                int bestWeight = friend < 0 ? 0 : strength[s.id] / 2;
                int olderWeight = senior < 0 ? 0 : 18;
                int trendWeight = hot == null || hot.Length == 0 ? 0 : 10 + p.interest / 5;
                int total = bestWeight + gangWeight + olderWeight + trendWeight;
                if (total <= 0) continue;
                int roll = rng.Next(total);
                if (roll >= total - trendWeight)
                {
                    var trend = hot[rng.Next(hot.Length)];
                    TryAdopt(state, s, trend.slot, trend.item, "trend");
                    continue;
                }
                string source = roll < bestWeight ? "friend" : roll < bestWeight + gangWeight ? "clique" : "senior";
                var model = looks[source == "friend" ? friend : source == "clique" ? gang : senior];
                int start = rng.Next(Slots.Length);
                for (int i = 0; i < Slots.Length; i++)
                {
                    var slot = Slots[(start + i) % Slots.Length];
                    if (TryAdopt(state, s, slot, Item(model, slot), source)) break;
                }
            }
            f.trends = Survey(state, f.trends);
            f.lastWeek = week;
        }

        static bool TryAdopt(GameState state, Student s, string slot, string item, string source)
        {
            var p = s.style;
            var look = p.current;
            if (string.IsNullOrEmpty(item) || item == "none" || Item(look, slot) == item) return false;
            if (Covered(look.head) && (slot == "head" || slot == "hair" || slot == "ears")) return false;
            string code = Policy(state);
            if (CreationRules.DressViolation(code, slot, item) && (code == "strict" || !CanBreakRules(s))) return false;
            switch (slot)
            {
                case "hair":
                    if (Array.IndexOf(s.gender == "female" ? CreationCatalog.HairForFemale : CreationCatalog.HairForMale, item) < 0) return false;
                    look.hair = item;
                    break;
                case "head":
                    if (p.taste == "minimal" || (s.gender != "female" && p.taste != "korean_cute" && !Has(s, "expressive"))) return false;
                    Equip(p, ref look.head, item, 1);
                    break;
                case "ears":
                    if (p.taste != "lots_of_jewelry" && (p.confidence < 50 || p.taste == "minimal" || p.taste == "sporty")) return false;
                    Equip(p, ref look.ears, item, 2);
                    break;
                case "glasses":
                    if (look.glasses == "none") return false;
                    Equip(p, ref look.glasses, item, 3);
                    break;
                case "sweater": Equip(p, ref look.outerwear, item, 4); break;
                default: return false;
            }
            if (Item(look, slot) != item) return false;
            Commit(state, s, look, source, FashionTrend.Key(slot, item));
            return true;
        }
    }
}
