using System;
using System.Collections.Generic;
using System.Linq;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// ระบบจับคู่ตัวเลือกในหน้าสร้างตัวละคร (#259 · docs/creation-matching.md)
    /// อ่านสิ่งที่เลือกไว้แล้วเป็น "ข้อเท็จจริง" (เช่น religion.islam) แล้วเทียบกับตารางกฎ ได้ผล 2 อย่าง
    /// ① คะแนนจับคู่: ใช้เรียงของที่เข้ากันขึ้นก่อน และติดป้าย "เข้ากับคุณ" เมื่อถึง SuggestMin
    /// ② คำเตือนเบา: ของที่เลือกไว้ขัดกับศาสนาหรือเพศ (เตือนเฉพาะเรื่องศาสนาและเพศ ตาม #259)
    /// ระบบนี้ไม่ห้ามเลือกอะไร · C# ล้วน ไม่ใช้ UnityEngine · น้ำหนักและเกณฑ์ทั้งหมดเป็นข้อเสนอ 💡
    /// ชื่อเป้าหมายของกฎ = "{กลุ่ม}.{id}" เช่น head.hijab · like.food.roti · trait.nerd · job.sister.student
    /// </summary>
    public static class CreationMatch
    {
        /// <summary>คะแนนตั้งแต่ค่านี้ได้ป้าย "เข้ากับคุณ" หรือ "แนะนำสำหรับคุณ"</summary>
        public const int SuggestMin = 2;

        /// <summary>ปุ่มสุ่มนิสัย: โอกาสของแต่ละนิสัย ∝ RandomBase ^ คะแนน 💡</summary>
        public const double RandomBase = 4.0;

        /// <summary>ช่องการแต่งกายที่ใส่ได้ชิ้นเดียว (รวมทรงผม) · คิดคะแนนของช่องไหน ไม่นับของที่ใส่อยู่ในช่องนั้น</summary>
        public static readonly string[] OutfitSlots = { "hair", "head", "glasses", "neck", "ears", "shirt", "sweater" };

        /// <summary>ศาสนาล้อเลียน (ใช้แยกกลุ่มในกฎสร้อยคอ)</summary>
        public static readonly HashSet<string> ParodyReligions = new HashSet<string> { "bacon", "pastafarian", "jediism", "dudeism", "kopimism" };

        /// <summary>จังหวัดที่ปุ่มสุ่มให้โอกาสนับถืออิสลามสูงขึ้น 💡</summary>
        public static readonly HashSet<string> MuslimMajorityProvinces = new HashSet<string> { "pattani", "yala", "narathiwat", "satun" };

        /// <summary>โอกาสได้ศาสนาอิสลามตอนสุ่ม เมื่อเกิดใน MuslimMajorityProvinces 💡</summary>
        public const double MuslimMajorityChance = 0.6;

        // ---------- ข้อเท็จจริงของตัวละคร ----------

        /// <summary>
        /// กลุ่มการแต่งกายตามเพศ (#259 ข้อ ④): ชาย ผู้ชายข้ามเพศ เกย์ = masc · หญิง ผู้หญิงข้ามเพศ เลสเบียน = fem · อีก 11 แบบ = open
        /// ใช้เรียงของและเตือนเรื่องของทางศาสนาที่ผูกกับเพศเท่านั้น ไม่ได้บอกตัวตนของตัวละคร
        /// </summary>
        public static string Look(CharacterData c)
        {
            // ไม่ได้เลือก LGBTQ+ = ตามเพศกำเนิด · เลือกแล้วใช้ตารางเดิมของ #259 (ไม่ขึ้นกับเพศกำเนิด)
            if (!c.IsLgbtq) return c.gender == "male" ? "masc" : c.gender == "female" ? "fem" : "open";
            switch (c.lgbtq)
            {
                case "trans_woman":
                case "lesbian":
                    return "fem";
                case "trans_man":
                case "gay":
                    return "masc";
                default:
                    return "open";
            }
        }

        /// <summary>
        /// สิ่งที่เลือกไว้แล้วทั้งหมดเป็นชุดข้อเท็จจริง · excludeSlot = ช่องการแต่งกายที่ไม่ต้องนับ
        /// รูปลักษณ์หน้าตาไม่สร้างข้อเท็จจริง (ไม่โยงสีผิว หุ่น ส่วนสูง กับอะไรเลย)
        /// </summary>
        public static HashSet<string> Facts(CharacterData c, string excludeSlot = null)
        {
            var f = new HashSet<string>();
            // gender.male/female เฉพาะตัวละครที่ไม่ได้เลือก LGBTQ+ (ความหมายเดิมของ #259 · เสื้อนักเรียนไม่เตือน LGBTQ+ ตามข้อ ⑤)
            if (c.IsLgbtq) f.Add("lgbtq." + c.lgbtq);
            else if (!string.IsNullOrEmpty(c.gender)) f.Add("gender." + c.gender);
            f.Add("look." + Look(c));
            if (!string.IsNullOrEmpty(c.religion)) f.Add("religion." + c.religion);

            foreach (var p in C.Provinces)
            {
                if (p.id != c.province) continue;
                f.Add("province." + p.id);
                f.Add("region." + p.region);
                break;
            }

            int wealth = CreationRules.Wealth(c);
            f.Add("wealth." + wealth);
            if (wealth <= 2) f.Add("wealth.low");
            if (wealth >= 4) f.Add("wealth.high");
            foreach (var m in c.family)
            {
                if (string.IsNullOrEmpty(m.job)) continue;
                f.Add("job." + m.job);
                f.Add("job." + m.member + "." + m.job);
            }

            foreach (var slot in OutfitSlots)
            {
                if (slot == excludeSlot) continue;
                string id = ItemOf(c, slot);
                if (!string.IsNullOrEmpty(id)) f.Add(slot + "." + id);
            }

            foreach (var t in c.traits) f.Add("trait." + t);
            foreach (var t in CreationRules.RecommendedTraits(c)) f.Add("guide." + t);
            foreach (var taste in c.likes)
            {
                foreach (var id in taste.likes) f.Add("like." + taste.category + "." + id);
                foreach (var id in taste.dislikes) f.Add("dislike." + taste.category + "." + id);
            }
            return f;
        }

        /// <summary>ของที่ใส่อยู่ในช่องการแต่งกาย (hair หรือช่องใน CharacterData.Item)</summary>
        public static string ItemOf(CharacterData c, string slot) => slot == "hair" ? c.hair : c.Item(slot);

        // ---------- คะแนนและคำเตือนของกลุ่มตัวเลือกหนึ่งกลุ่ม ----------

        /// <summary>
        /// ตัวคิดคะแนนของตัวเลือกในกลุ่มเดียว เช่น For(c, "head") · For(c, "like.food") · For(c, "trait")
        /// สร้างครั้งเดียวต่อการวาดกลุ่ม แล้วเรียก Score / WarnKey ทีละตัว
        /// </summary>
        public static View For(CharacterData c, string group) =>
            new View(Facts(c, Array.IndexOf(OutfitSlots, group) >= 0 ? group : null), group);

        public sealed class View
        {
            readonly HashSet<string> _facts;
            readonly string _group;

            internal View(HashSet<string> facts, string group)
            {
                _facts = facts;
                _group = group;
            }

            IEnumerable<Rule> Firing(string id)
            {
                if (!ByTarget.TryGetValue(_group + "." + id, out var rules)) yield break;
                foreach (var r in rules)
                    if (Holds(r, _facts)) yield return r;
            }

            /// <summary>ผลรวมน้ำหนักของกฎที่ตรงกับตัวเลือกนี้</summary>
            public int Score(string id)
            {
                int s = 0;
                foreach (var r in Firing(id)) s += r.weight;
                return s;
            }

            /// <summary>คีย์ข้อความคำเตือนเบา (กฎที่ติดลบมากสุด เท่ากันใช้กฎที่อยู่ก่อน) · null = ไม่ขัด</summary>
            public string WarnKey(string id)
            {
                Rule best = null;
                foreach (var r in Firing(id))
                    if (r.warn != null && (best == null || r.weight < best.weight)) best = r;
                return best?.warn;
            }

            /// <summary>คำเตือนของตัวเลือกนี้มาจากศาสนาหรือเพศ (ใช้บอกย้อนที่แท็บข้อมูลสังเขป)</summary>
            public (bool religion, bool gender) WarnSources(string id)
            {
                bool religion = false, gender = false;
                foreach (var r in Firing(id))
                {
                    if (r.warn == null) continue;
                    foreach (var w in r.when)
                    {
                        string fact = w.TrimStart('!');
                        if (fact.StartsWith("religion.")) religion = true;
                        if (fact.StartsWith("gender.") || fact.StartsWith("look.") || fact.StartsWith("lgbtq.")) gender = true;
                    }
                }
                return (religion, gender);
            }

            /// <summary>ได้ป้าย "เข้ากับคุณ": คะแนนถึง SuggestMin และไม่ขัดกับอะไร</summary>
            public bool Suggested(string id) => WarnKey(id) == null && Score(id) >= SuggestMin;

            /// <summary>
            /// เรียงตัวเลือก: "none" อยู่แรกเสมอ → ของที่ไม่ขัด เรียงคะแนนมากไปน้อย → ของที่ขัด (มีคำเตือน) อยู่ท้าย
            /// คะแนนเท่ากันคงลำดับเดิมของรายการ
            /// </summary>
            public List<string> Order(IEnumerable<string> ids)
            {
                var list = ids.ToList();
                var keyed = list.Select((id, index) => (id, index, warn: WarnKey(id) != null, score: Score(id)));
                return keyed
                    .OrderBy(x => x.id == "none" ? 0 : 1)
                    .ThenBy(x => x.warn ? 1 : 0)
                    .ThenByDescending(x => x.score)
                    .ThenBy(x => x.index)
                    .Select(x => x.id)
                    .ToList();
            }
        }

        // ---------- สิ่งที่ขัดกันทั้งตัวละคร ----------

        public struct Conflict
        {
            public string group;     // head · shirt · like.food ฯลฯ
            public string id;
            public string key;       // คีย์ข้อความ match.why.*
            public int tab;          // แท็บที่ของชิ้นนี้อยู่: 2 การแต่งกาย · 3 ลักษณะนิสัย
            public bool fromReligion;
            public bool fromGender;
        }

        /// <summary>ของที่เลือกไว้อยู่ตอนนี้ทุกชิ้นที่มีคำเตือนเบา (ของที่ใส่และของที่ชอบ)</summary>
        public static List<Conflict> Conflicts(CharacterData c)
        {
            var list = new List<Conflict>();
            void Check(View v, string group, string id, int tab)
            {
                if (string.IsNullOrEmpty(id) || id == "none") return;
                string key = v.WarnKey(id);
                if (key == null) return;
                var (religion, gender) = v.WarnSources(id);
                list.Add(new Conflict { group = group, id = id, key = key, tab = tab, fromReligion = religion, fromGender = gender });
            }
            foreach (var slot in OutfitSlots) Check(For(c, slot), slot, ItemOf(c, slot), 2);
            foreach (var taste in c.likes)
            {
                if (taste.likes.Count == 0) continue;
                var v = For(c, "like." + taste.category);
                foreach (var id in taste.likes) Check(v, "like." + taste.category, id, 3);
            }
            return list;
        }

        // ---------- เปลี่ยนเพศ ----------

        /// <summary>
        /// เปลี่ยนเพศแล้ว เสื้อนักเรียนที่เคยเข้ากันกลายเป็นชุดของอีกเพศ: เปลี่ยนเป็นแบบของเพศใหม่ ความยาวแขนเท่าเดิม
        /// (แบบเดียวกับสรรพนามที่ตั้งตามเพศให้) · เสื้อที่ขัดอยู่ก่อนแล้ว (ผู้เล่นตั้งใจเลือก) ไม่เปลี่ยนให้
        /// ของอื่นไม่เปลี่ยนให้ เช่น ฮิญาบยังใส่อยู่ แค่มีคำเตือนเบา
        /// </summary>
        public static void UniformFollowsGender(CharacterData c, string oldGender, string oldLgbtq)
        {
            string gender = c.gender, lgbtq = c.lgbtq;
            c.gender = oldGender;
            c.lgbtq = oldLgbtq;
            bool before = For(c, "shirt").WarnKey(c.shirt) != null;
            c.gender = gender;
            c.lgbtq = lgbtq;
            if (before || For(c, "shirt").WarnKey(c.shirt) == null) return;
            string sleeve = c.shirt.EndsWith("_long") ? "_long" : "_short";
            c.shirt = (c.shirt.StartsWith("sailor") ? "shirt" : "sailor") + sleeve;
        }

        // ---------- ปุ่มสุ่ม ----------

        /// <summary>
        /// สุ่มของในช่องที่ใส่ได้ชิ้นเดียว: ไม่สุ่มของที่มีคำเตือนเบา (และไม่สุ่มของผิดระเบียบ เว้นแต่ allowBreaksRule = true)
        /// โอกาสที่จะใส่ขึ้นกับคะแนนสูงสุดในกลุ่ม: ถึง SuggestMin = strong · +1 = mild · 0 หรือต่ำกว่า = plain
        /// จากนั้นสุ่มแบบถ่วงน้ำหนักตามคะแนน (คะแนนสูงขึ้นบ่อยกว่า แต่ไม่ล็อกแค่คะแนนสูงสุดตัวเดียว)
        /// </summary>
        public static string PickItem(CharacterData c, string slot, IEnumerable<string> ids, Func<string, bool> breaksRule,
            Random rng, double strong, double mild, double plain, bool allowBreaksRule = false)
        {
            var v = For(c, slot);
            var cands = ids.Where(id => id != "none" && v.WarnKey(id) == null && (allowBreaksRule || !breaksRule(id))).ToList();
            if (cands.Count == 0) return "none";
            int best = cands.Max(v.Score);
            double chance = best >= SuggestMin ? strong : best >= 1 ? mild : plain;
            if (chance < 1.0 && rng.NextDouble() >= chance) return "none";
            var weights = cands.Select(id => Math.Pow(4.5, Math.Max(-2, Math.Min(4, v.Score(id))))).ToList();
            double roll = rng.NextDouble() * weights.Sum();
            for (int i = 0; i < cands.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0) return cands[i];
            }
            return cands[cands.Count - 1];
        }

        /// <summary>สุ่มนิสัยหนึ่งอย่าง: ไม่ซ้ำ ไม่ตรงข้ามกับที่มีอยู่ · โอกาส ∝ RandomBase ^ คะแนน (นิสัยจากตัวช่วยและนิสัยที่ไปด้วยกันขึ้นบ่อยกว่า)</summary>
        public static string PickTrait(CharacterData c, Random rng)
        {
            var v = For(c, "trait");
            var cands = C.AllTraits.Where(t => !c.traits.Contains(t) && CreationRules.OppositeOf(t, c.traits) == null).ToList();
            if (cands.Count == 0) return null;
            var weights = cands.Select(t => Math.Pow(RandomBase, Math.Max(-3, Math.Min(4, v.Score(t))))).ToList();
            double roll = rng.NextDouble() * weights.Sum();
            for (int i = 0; i < cands.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0) return cands[i];
            }
            return cands[cands.Count - 1];
        }

        // ---------- กฎ ----------

        sealed class Rule
        {
            public string[] when;   // ข้อเท็จจริงที่ต้องมีครบทุกข้อ · ขึ้นต้นด้วย ! = ต้องไม่มี
            public string target;
            public int weight;
            public string warn;     // คีย์ข้อความคำเตือนเบา · null = ใช้เรียงลำดับอย่างเดียว
        }

        static readonly Dictionary<string, List<Rule>> ByTarget = new Dictionary<string, List<Rule>>();

        /// <summary>จำนวนกฎทั้งหมด (ใช้ในตัวตรวจ)</summary>
        public static int RuleCount { get; private set; }

        /// <summary>ทุกเป้าหมายที่มีกฎ (ใช้ในตัวตรวจว่า id มีอยู่ในแคตตาล็อกจริง)</summary>
        public static IEnumerable<string> Targets => ByTarget.Keys;

        /// <summary>ทุกข้อเท็จจริงที่กฎอ้างถึง (ใช้ในตัวตรวจ)</summary>
        public static IEnumerable<string> ReferencedFacts =>
            ByTarget.Values.SelectMany(l => l).SelectMany(r => r.when).Select(w => w.TrimStart('!')).Distinct();

        /// <summary>คีย์ข้อความเตือนทั้งหมด (ใช้ในตัวตรวจไฟล์ภาษา)</summary>
        public static IEnumerable<string> WarnKeys =>
            ByTarget.Values.SelectMany(l => l).Where(r => r.warn != null).Select(r => r.warn).Distinct();

        static bool Holds(Rule r, HashSet<string> facts)
        {
            foreach (var w in r.when)
            {
                if (w[0] == '!') { if (facts.Contains(w.Substring(1))) return false; }
                else if (!facts.Contains(w)) return false;
            }
            return true;
        }

        static void Add(int weight, string target, params string[] when) => AddRule(weight, target, null, when);

        static void Warn(int weight, string target, string warn, params string[] when) => AddRule(weight, target, warn, when);

        static void AddRule(int weight, string target, string warn, string[] when)
        {
            if (!ByTarget.TryGetValue(target, out var list)) ByTarget[target] = list = new List<Rule>();
            list.Add(new Rule { when = when, target = target, weight = weight, warn = warn });
            RuleCount++;
        }

        static void Pair(int weight, string a, string b)
        {
            Add(weight, "trait." + b, "trait." + a);
            Add(weight, "trait." + a, "trait." + b);
        }

        static CreationMatch()
        {
            // 5.1 ศาสนาและเพศ → เครื่องประดับศีรษะ
            Add(3, "head.hijab", "religion.islam", "look.fem");   // 3 ให้ฮิญาบชนะที่คาดผมและกิ๊บตอนสุ่มแบบถ่วงน้ำหนัก
            Add(2, "head.kopiah", "religion.islam", "look.masc");
            Add(1, "head.hijab", "religion.islam", "look.open");
            Add(1, "head.kopiah", "religion.islam", "look.open");
            Add(2, "head.patka", "religion.sikhism");
            Add(1, "head.headband", "look.fem");
            Add(1, "head.hairclip", "look.fem");
            Warn(-2, "head.hijab", "match.why.hijab", "!religion.islam");
            Warn(-2, "head.kopiah", "match.why.kopiah", "!religion.islam");
            Warn(-2, "head.patka", "match.why.patka", "!religion.sikhism");
            Warn(-2, "head.hijab", "match.why.hijab", "look.masc");
            Warn(-2, "head.kopiah", "match.why.kopiah", "look.fem");

            // 5.2 ศาสนา → สร้อยคอ
            Add(2, "neck.amulet", "religion.buddhism");
            Add(2, "neck.cross", "religion.christianity");
            Add(1, "neck.mala", "religion.christianity");
            Add(2, "neck.mala", "religion.hinduism");
            Add(2, "neck.mala", "religion.jainism");
            Warn(-2, "neck.amulet", "match.why.amulet", "religion.islam");
            Warn(-2, "neck.amulet", "match.why.amulet", "religion.christianity");
            Warn(-2, "neck.cross", "match.why.cross", "religion.islam");
            foreach (var r in new[] { "buddhism", "sikhism", "hinduism", "jainism" }) Add(-1, "neck.cross", "religion." + r);
            Add(-1, "neck.mala", "religion.islam");
            Add(-1, "neck.mala", "religion.buddhism");
            // ไม่นับถือศาสนา ศาสนาล้อเลียน และศาสนาอื่นที่ไม่มีกฎสร้อยคอของตัวเอง
            var loose = new[] { "none" }.Concat(ParodyReligions)
                .Concat(C.OtherReligions.Where(r => r != "jainism" && !ParodyReligions.Contains(r)));
            foreach (var r in loose)
            {
                Add(-1, "neck.amulet", "religion." + r);
                Add(-1, "neck.cross", "religion." + r);
            }

            // 5.3 ศาสนาและเพศ → เสื้อนักเรียน
            foreach (var s in new[] { "sailor_short", "sailor_long" }) Add(1, "shirt." + s, "look.fem");
            foreach (var s in new[] { "shirt_short", "shirt_long" }) Add(1, "shirt." + s, "look.masc");
            // แขนสั้นเป็นแบบปกติในโรงเรียนไทย แขนยาวขึ้นก่อนสำหรับอิสลามและซิกข์
            foreach (var s in new[] { "shirt_short", "sailor_short" }) Add(3, "shirt." + s, "!religion.islam", "!religion.sikhism");
            Add(2, "shirt.sailor_long", "religion.islam", "look.fem");
            Add(1, "shirt.shirt_long", "religion.islam", "look.masc");
            Add(1, "shirt.shirt_long", "religion.sikhism");
            Add(1, "shirt.sailor_long", "religion.sikhism");
            // เสื้อนักเรียนข้ามเพศ: เตือนเฉพาะเพศชายและหญิง (#259 ข้อ ⑤)
            foreach (var s in new[] { "sailor_short", "sailor_long" }) Warn(-2, "shirt." + s, "match.why.sailor", "gender.male");
            foreach (var s in new[] { "shirt_short", "shirt_long" }) Warn(-2, "shirt." + s, "match.why.shirt", "gender.female");

            // 5.4 ศาสนา → อาหารและกิจกรรม (ฝั่งชอบ · ฝั่งไม่ชอบไม่ดันเมนูต้องห้ามขึ้น)
            foreach (var p in C.PorkFoods) Warn(-2, "like.food." + p, "match.why.pork", "religion.islam");
            foreach (var id in new[] { "khao_mok_gai", "roti" })
            {
                Add(2, "like.food." + id, "religion.islam");
                Add(-2, "dislike.food." + id, "religion.islam");
            }
            foreach (var r in new[] { "hinduism", "sikhism" })
                foreach (var b in C.BeefFoods) Warn(-2, "like.food." + b, "match.why.beef", "religion." + r);
            foreach (var r in new[] { "jainism", "rastafari" })
            {
                foreach (var m in C.PorkFoods.Concat(C.BeefFoods)) Warn(-2, "like.food." + m, "match.why.meat", "religion." + r);
                foreach (var v in C.VeggieFoods)
                {
                    Add(2, "like.food." + v, "religion." + r);
                    Add(-2, "dislike.food." + v, "religion." + r);
                }
            }
            foreach (var p in C.PorkFoods)
            {
                Add(3, "like.food." + p, "religion.bacon");
                Add(-3, "dislike.food." + p, "religion.bacon");
            }
            Add(3, "like.food.spaghetti", "religion.pastafarian");
            Add(-3, "dislike.food.spaghetti", "religion.pastafarian");
            Add(2, "like.activity.temple", "religion.buddhism");
            Add(-2, "dislike.activity.temple", "religion.buddhism");

            // 5.5 ภาค → อาหาร
            Add(1, "like.food.somtam", "region.northeast");
            Add(1, "like.food.khao_mok_gai", "region.south");
            Add(1, "like.food.roti", "region.south");

            // 5.6 ฐานะครอบครัว → ไลฟ์สไตล์ (มีแต่บวก ไม่เตือน)
            foreach (var t in new[] { "like.style.brand_name", "like.food.sushi", "like.food.beef_steak", "like.food.shabu", "trait.big_spender" })
                Add(1, t, "wealth.high");
            Add(1, "trait.thrifty", "wealth.low");
            Add(1, "like.food.chicken_rice", "wealth.low");

            // 5.7 อาชีพของคนในครอบครัว → ของชอบและนิสัย
            var jobs = new (string[] jobs, string[] targets)[]
            {
                (new[] { "doctor", "nurse", "pharmacist", "dentist", "vet", "scientist" }, new[] { "like.subject.science" }),
                (new[] { "programmer", "engineer" }, new[] { "like.subject.computer", "like.subject.math", "like.activity.coding" }),
                (new[] { "musician" }, new[] { "like.subject.music", "like.activity.instrument" }),
                (new[] { "artist", "designer", "architect" }, new[] { "like.subject.art", "like.activity.drawing" }),
                (new[] { "athlete" }, new[] { "like.subject.pe", "trait.sporty" }),
                (new[] { "farmer" }, new[] { "like.activity.gardening", "trait.nature_lover" }),
                (new[] { "fisher" }, new[] { "like.activity.swimming" }),
                (new[] { "cook", "restaurant_owner" }, new[] { "like.activity.cooking", "trait.home_cook" }),
                (new[] { "police", "soldier" }, new[] { "trait.rule_follower" }),
                (new[] { "influencer" }, new[] { "trait.social_media", "like.activity.making_clips" }),
                (new[] { "teacher", "teacher_here", "lecturer" }, new[] { "trait.diligent" }),
                (new[] { "journalist" }, new[] { "trait.curious" }),
            };
            foreach (var (js, targets) in jobs)
                foreach (var j in js)
                    foreach (var t in targets) Add(1, t, "job." + j);
            Add(2, "job.sister.student");
            Add(-1, "job.father.student");
            Add(-1, "job.mother.student");

            // 5.8 ตัวช่วยนิสัย → นิสัย
            foreach (var t in C.AllTraits) Add(2, "trait." + t, "guide." + t);
            foreach (var (a, b) in C.Opposites)
            {
                Add(-1, "trait." + b, "guide." + a);
                Add(-1, "trait." + a, "guide." + b);
            }

            // 5.9 นิสัยที่ไปด้วยกัน +1 · ไม่ค่อยไปด้วยกัน −1 (เรียงอย่างเดียว ไม่เตือน)
            foreach (var (a, b) in Synergies) Pair(1, a, b);
            foreach (var (a, b) in Tensions) Pair(-1, a, b);

            // 5.10 นิสัย → ชอบและไม่ชอบ (TraitTastes เดิม) · นิสัยเพื่อน
            foreach (var kv in C.TraitTastes)
            {
                string when = "trait." + kv.Key;
                foreach (var tag in kv.Value.likes)
                {
                    Add(2, "like." + tag, when);
                    Add(-2, "dislike." + tag, when);
                }
                foreach (var tag in kv.Value.dislikes)
                {
                    Add(2, "dislike." + tag, when);
                    Add(-2, "like." + tag, when);
                }
            }
            foreach (var t in C.AllTraits)
            {
                Add(1, "like.friend." + t, "trait." + t);
                Add(-1, "dislike.friend." + t, "trait." + t);
            }
            foreach (var (a, b) in C.Opposites)
            {
                Add(-1, "like.friend." + b, "trait." + a);
                Add(2, "dislike.friend." + b, "trait." + a);
                Add(-1, "like.friend." + a, "trait." + b);
                Add(2, "dislike.friend." + a, "trait." + b);
            }

            // 5.11 เพศ นิสัย และของชอบ → การแต่งกาย
            foreach (var h in C.HairForMale) Add(1, "hair." + h, "look.masc");
            foreach (var h in C.HairForFemale) Add(1, "hair." + h, "look.fem");
            foreach (var h in C.ShortStudentHair) Add(1, "hair." + h, "trait.rule_follower", "look.masc");
            Add(1, "sweater.cardigan", "trait.rule_follower");
            Add(1, "sweater.track_jacket", "like.style.sporty");
            Add(1, "sweater.hoodie", "like.style.hoodie_style");
            Add(1, "ears.studs", "like.style.lots_of_jewelry");
            Add(1, "ears.hoops", "like.style.lots_of_jewelry");
            Add(1, "ears.studs", "look.fem");
            foreach (var x in new[] { "headband", "hairclip" })
            {
                Add(1, "head." + x, "like.style.korean_cute");
                Add(1, "head." + x, "trait.fashionista");
            }
            foreach (var g in new[] { "square", "round" })
            {
                Add(1, "glasses." + g, "trait.nerd");
                Add(1, "glasses." + g, "trait.bookworm");
            }
            // ของที่ผิดระเบียบอยู่ท้ายแถว ยกเว้นคนที่ชอบแหกกฎ
            foreach (var h in C.HairStyles.Where(h => h.breaksRule)) Add(-1, "hair." + h.id, "!trait.rule_breaker");
            foreach (var (slot, items) in C.AccessorySlots)
                foreach (var i in items.Where(i => i.breaksRule)) Add(-1, slot + "." + i.id, "!trait.rule_breaker");
            foreach (var w in C.Sweaters.Where(w => w.breaksRule)) Add(-1, "sweater." + w.id, "!trait.rule_breaker");
            // สีที่ชอบขึ้นก่อนในแถวสีของเครื่องประดับและเสื้อกันหนาว สีที่ไม่ชอบอยู่ท้าย
            foreach (var (item, like) in ItemColorToLikeColor)
            {
                Add(1, "itemcolor." + item, "like.color." + like);
                Add(-1, "itemcolor." + item, "dislike.color." + like);
            }

            // 5.12 นิสัย → กลุ่มในโรงเรียนและประเด็น (ป้ายอย่างเดียว)
            var ideology = new (string target, string[] traits)[]
            {
                ("group.nerd", new[] { "nerd", "diligent" }),
                ("group.jock", new[] { "sporty", "hyper" }),
                ("group.troll", new[] { "rule_breaker", "funny" }),
                ("group.artist", new[] { "artsy", "music_lover" }),
                ("group.activist", new[] { "volunteer", "leader", "idealist" }),
                ("issue.grades", new[] { "nerd", "diligent" }),
                ("issue.fun", new[] { "sporty", "hyper", "artsy", "music_lover" }),
                ("issue.freedom", new[] { "rule_breaker", "funny" }),
                ("issue.welfare", new[] { "volunteer", "leader", "idealist", "foodie" }),
                ("issue.clean", new[] { "rule_follower" }),
                ("issue.safety", new[] { "rule_follower" }),
            };
            foreach (var (target, traits) in ideology)
                foreach (var t in traits) Add(SuggestMin, target, "trait." + t);
        }

        /// <summary>นิสัยที่ไปด้วยกัน 20 คู่ (5.9) 💡</summary>
        public static readonly (string a, string b)[] Synergies =
        {
            ("nerd", "bookworm"), ("nerd", "diligent"), ("sporty", "hyper"), ("sporty", "health_nut"), ("social_media", "fashionista"),
            ("gamer", "techie"), ("artsy", "music_lover"), ("leader", "confident"), ("kind", "volunteer"), ("shy", "listener"),
            ("foodie", "home_cook"), ("nature_lover", "animal_lover"), ("planner", "meticulous"), ("honest", "promise_keeper"), ("sly", "quick_witted"),
            ("cheerful", "optimist"), ("anxious", "overthinker"), ("homebody", "series_addict"), ("curious", "traveler"), ("calm", "patient"),
        };

        /// <summary>นิสัยที่ไม่ค่อยไปด้วยกัน 9 คู่ (5.9) เรียงท้ายเท่านั้น 💡</summary>
        public static readonly (string a, string b)[] Tensions =
        {
            ("honest", "gossip"), ("shy", "show_off"), ("lazy", "perfectionist"), ("loner", "clingy"), ("calm", "jumpy"),
            ("thrifty", "fashionista"), ("quiet", "talkative"), ("timid", "leader"), ("cold", "considerate"),
        };

        /// <summary>สีในแถวสีของเครื่องแต่งกาย (ItemPalette) → สีในหมวดสีที่ชอบ (Colors) ที่ใกล้ที่สุด</summary>
        public static readonly (string item, string like)[] ItemColorToLikeColor =
        {
            ("white", "white"), ("black", "black"), ("charcoal", "gray"), ("gray", "gray"), ("navy", "blue"), ("blue", "blue"),
            ("maroon", "red"), ("brown", "brown"), ("gold", "yellow"), ("silver", "gray"), ("yellow", "yellow"),
        };
    }
}
