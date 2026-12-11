using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassAndClan.Creation;
using UnityEditor;
using UnityEngine;
using C = ClassAndClan.Creation.CreationCatalog;
using M = ClassAndClan.Creation.CreationMatch;
using R = ClassAndClan.Creation.CreationRules;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// ตัวตรวจระบบจับคู่ตัวเลือก (#259 · docs/creation-matching.md) เมนู Class and Clan/Validate Creation Matching
    /// ตรวจว่ากฎอ้างถึงของที่มีอยู่จริง ข้อความเตือนครบทุกภาษา ตัวอย่างในแผนได้ผลตามที่เขียน
    /// ป้าย "เข้ากับคุณ" ของช่องเดิมตรงกับระบบเดิม และปุ่มสุ่มไม่สร้างสิ่งที่ขัดกัน
    /// Failures() ไม่ใช้ UnityEditor จึงรันนอก Unity ได้ด้วย
    /// </summary>
    public static class MatchingChecks
    {
        [MenuItem("Class and Clan/Validate Creation Matching")]
        public static void Run()
        {
            var fails = Failures(Path.Combine(Application.dataPath, "Resources", "Localization"), out int passed);
            if (fails.Count == 0)
            {
                Debug.Log($"[Matching] PASS {passed} checks");
                return;
            }
            foreach (var f in fails) Debug.LogError("[Matching] " + f);
            throw new InvalidOperationException($"[Matching] {fails.Count} failed, {passed} passed");
        }

        public static List<string> Failures(string localizationDir, out int passed)
        {
            var fails = new List<string>();
            int ok = 0;
            void Check(bool cond, string what)
            {
                if (cond) ok++;
                else fails.Add(what);
            }

            CatalogChecks(Check);
            LocalizationChecks(Check, localizationDir);
            ScenarioChecks(Check);
            ParityChecks(Check);
            RandomChecks(Check);

            passed = ok;
            return fails;
        }

        // ---------- กฎอ้างถึงของที่มีอยู่จริง ----------

        static void CatalogChecks(Action<bool, string> Check)
        {
            var religions = new HashSet<string>(C.MainReligions.Concat(C.OtherReligions));
            var traits = new HashSet<string>(C.AllTraits);
            bool InCategory(string cat, string id) => C.LikeCategories.Contains(cat) && C.ItemsOf(cat).Contains(id);

            bool TargetExists(string target)
            {
                var p = target.Split('.');
                switch (p[0])
                {
                    case "hair": return C.HairStyles.Any(h => h.id == p[1]);
                    case "head":
                    case "glasses":
                    case "neck":
                    case "ears":
                        return C.AccessorySlots.Any(a => a.slot == p[0] && a.items.Any(i => i.id == p[1]));
                    case "shirt": return C.Shirts.Contains(p[1]);
                    case "sweater": return C.Sweaters.Any(w => w.id == p[1]);
                    case "like":
                    case "dislike":
                        return p.Length == 3 && InCategory(p[1], p[2]);
                    case "trait": return traits.Contains(p[1]);
                    case "job": return p.Length == 3 && C.FamilyMembers.Contains(p[1]) && C.Jobs.Any(j => j.id == p[2]);
                    case "group": return C.Groups.Contains(p[1]);
                    case "issue": return C.Issues.Contains(p[1]);
                    case "itemcolor": return C.ItemPalette.Any(i => i.id == p[1]);
                    default: return false;
                }
            }

            bool FactExists(string fact)
            {
                var p = fact.Split('.');
                switch (p[0])
                {
                    case "gender": return C.Genders.Contains(p[1]);
                    case "look": return p[1] == "masc" || p[1] == "fem" || p[1] == "open";
                    case "religion": return religions.Contains(p[1]);
                    case "region": return C.Regions.Contains(p[1]);
                    case "wealth": return p[1] == "low" || p[1] == "high";
                    case "job": return p.Length == 2 && C.Jobs.Any(j => j.id == p[1]);
                    case "trait":
                    case "guide":
                        return traits.Contains(p[1]);
                    case "like":
                    case "dislike":
                        return p.Length == 3 && InCategory(p[1], p[2]);
                    default: return false;
                }
            }

            foreach (var t in M.Targets) Check(TargetExists(t), "rule target not in catalog: " + t);
            foreach (var f in M.ReferencedFacts) Check(FactExists(f), "rule fact not valid: " + f);
            foreach (var (a, b) in M.Synergies.Concat(M.Tensions))
            {
                Check(traits.Contains(a) && traits.Contains(b), $"pair has unknown trait: {a} {b}");
                Check(!C.Opposites.Any(o => (o.a == a && o.b == b) || (o.a == b && o.b == a)), $"pair is also an opposite: {a} {b}");
            }
            Check(M.Synergies.Select(p => p.a + "|" + p.b).Distinct().Count() == M.Synergies.Length, "duplicate synergy pair");
            Check(M.ItemColorToLikeColor.All(x => C.ItemPalette.Any(i => i.id == x.item) && C.Colors.Any(c => c.id == x.like)),
                "item color map has unknown color");
            Check(M.MuslimMajorityProvinces.All(p => C.Provinces.Any(x => x.id == p)), "unknown province in MuslimMajorityProvinces");
            Check(M.RuleCount > 100, "rule table looks empty: " + M.RuleCount);
        }

        // ---------- ข้อความเตือนครบทุกภาษา ----------

        static void LocalizationChecks(Action<bool, string> Check, string dir)
        {
            var keys = M.WarnKeys.Concat(new[] { "match.tag", "cc.suggested" }).Distinct().ToList();
            var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "creation.json", SearchOption.AllDirectories) : new string[0];
            Check(files.Length >= 5, "expected 5 creation.json files, found " + files.Length + " in " + dir);
            foreach (var file in files)
            {
                string text = File.ReadAllText(file);
                foreach (var k in keys) Check(text.Contains("\"" + k + "\":"), $"missing {k} in {file}");
            }
        }

        // ---------- ตัวอย่างในแผน (ส่วนที่ 6.3) ----------

        static CharacterData Make(string gender, string religion, string lgbtq = "")
        {
            var c = CharacterData.CreateDefault();
            c.gender = gender;
            c.lgbtq = lgbtq;
            c.religion = religion;
            CreationMatch.UniformFollowsGender(c, "male", "");   // ตัวละครตั้งต้นเป็นผู้ชาย ใส่เชิ้ตแขนสั้น
            return c;
        }

        static void ScenarioChecks(Action<bool, string> Check)
        {
            // กลุ่มการแต่งกายตามเพศ
            Check(M.Look(Make("male", "buddhism")) == "masc", "look male");
            Check(M.Look(Make("female", "buddhism")) == "fem", "look female");
            Check(M.Look(Make("male", "buddhism", "trans_woman")) == "fem", "look trans_woman");
            Check(M.Look(Make("female", "buddhism", "lesbian")) == "fem", "look lesbian");
            Check(M.Look(Make("female", "buddhism", "trans_man")) == "masc", "look trans_man");
            Check(M.Look(Make("male", "buddhism", "gay")) == "masc", "look gay");
            Check(M.Look(Make("male", "buddhism", "nonbinary")) == "open", "look nonbinary");
            Check(M.Look(Make("female", "buddhism", "nonbinary")) == "open", "look nonbinary from female birth sex");

            // เพศกำเนิดกับ LGBTQ+ (ไม่บังคับ) ไว้ใช้กับเหตุการณ์
            Check(Make("male", "buddhism").GenderGroup == "male", "group male");
            Check(Make("female", "buddhism", "lesbian").GenderGroup == "female_lgbtq", "group female_lgbtq");
            Check(Make("male", "buddhism", "trans_woman").GenderGroup == "male_lgbtq", "group trans woman = male_lgbtq");
            Check(CharacterData.CreateDefault().GenderGroup == "", "new character has no birth sex yet");
            Check(R.MissingIn(CharacterData.CreateDefault(), 0) != null, "birth sex must be picked");
            Check(C.LgbtqOptions.All(id => C.LgbtqInfo.ContainsKey(id)), "every LGBTQ+ option has data");
            Check(C.LgbtqFor("male").Contains("trans_woman") && !C.LgbtqFor("female").Contains("trans_woman"), "trans_woman only from male birth sex");
            Check(C.LgbtqFor("female").Contains("trans_man") && !C.LgbtqFor("male").Contains("trans_man"), "trans_man only from female birth sex");
            Check(C.LgbtqFor("male").Contains("bisexual") && C.LgbtqFor("female").Contains("bisexual"), "bisexual from both");
            Check(R.DefaultPronoun(Make("male", "buddhism", "trans_woman")) == "she", "pronoun trans woman");
            Check(R.DefaultPronoun(Make("male", "buddhism", "gay")) == "he", "pronoun gay follows birth sex");
            Check(R.DefaultPronoun(Make("female", "buddhism", "nonbinary")) == "they", "pronoun nonbinary");
            Check(C.MainReligions.Concat(C.OtherReligions).All(r => C.ReligionLgbtqStrictness.ContainsKey(r)), "every religion has an LGBTQ+ strictness");
            Check(Make("male", "islam").LgbtqReligionPressure == 0, "no pressure without LGBTQ+");
            Check(Make("male", "islam", "gay").LgbtqReligionPressure == C.LgbtqStrictnessOf("islam"), "pressure follows religion");
            var old = CharacterData.CreateDefault();
            old.gender = "lgbtq"; old.lgbtq = "trans_man"; old.Migrate();
            Check(old.gender == "female" && old.lgbtq == "trans_man", "old save trans_man -> female birth sex");
            old.gender = "lgbtq"; old.lgbtq = "bisexual"; old.pronoun = "she"; old.Migrate();
            Check(old.gender == "female", "old save bisexual + she -> female");

            // ก. ผู้ชาย พุทธ ใส่ฮิญาบ
            var a = Make("male", "buddhism");
            a.head = "hijab";
            var head = M.For(a, "head");
            Check(head.Score("hijab") == -4, "ก hijab score -4, got " + head.Score("hijab"));
            Check(head.WarnKey("hijab") == "match.why.hijab", "ก hijab warn");
            var order = head.Order(C.AccessorySlots.First(s => s.slot == "head").items.Select(i => i.id));
            Check(string.Join(",", order) == "none,headband,hairclip,kopiah,patka,hijab", "ก head order " + string.Join(",", order));
            var conflicts = M.Conflicts(a);
            Check(conflicts.Count == 1 && conflicts[0].group == "head" && conflicts[0].fromReligion && conflicts[0].fromGender,
                "ก one conflict from religion and gender");
            Check(M.For(a, "neck").Suggested("amulet"), "ก amulet suits a Buddhist");
            Check(M.For(a, "neck").Order(new[] { "none", "amulet", "cross", "mala" })[1] == "amulet", "ก amulet first after none");

            // ข. ผู้หญิง อิสลาม
            var b = Make("female", "islam");
            var bh = M.For(b, "head");
            Check(string.Join(",", bh.Order(new[] { "none", "hijab", "kopiah", "patka", "headband", "hairclip" })) ==
                  "none,hijab,headband,hairclip,kopiah,patka", "ข head order");
            Check(bh.Suggested("hijab") && bh.WarnKey("kopiah") == "match.why.kopiah", "ข hijab suits, kopiah warns");
            var bs = M.For(b, "shirt");
            Check(bs.Score("sailor_long") == 3 && bs.Suggested("sailor_long"), "ข sailor_long +3");
            Check(bs.Order(C.Shirts)[0] == "sailor_long", "ข sailor_long first");
            var food = M.For(b, "like.food");
            Check(C.PorkFoods.All(p => food.WarnKey(p) == "match.why.pork"), "ข pork warns");
            Check(food.Score("roti") >= 2 && food.WarnKey("roti") == null, "ข roti suggested");
            Check(R.TasteScore(b, "food", "moo_kratha", true) == null, "ข TasteScore pork like = null");
            Check(R.TasteScore(b, "food", "moo_kratha", false) == 0, "ข TasteScore pork dislike = 0");
            b.Taste("food").likes.Add("moo_kratha");
            var bc = M.Conflicts(b);
            Check(bc.Count == 1 && bc[0].group == "like.food" && bc[0].tab == 3 && bc[0].fromReligion, "ข liked pork is a conflict");
            var lastFoods = food.Order(C.Foods).Skip(C.Foods.Length - C.PorkFoods.Count).ToList();
            Check(lastFoods.All(C.PorkFoods.Contains), "ข pork dishes last in the list");

            // ค. ใส่ฮิญาบ แล้วเปลี่ยนศาสนาเป็นพุทธ (ผู้หญิง)
            var c3 = Make("female", "islam");
            c3.head = "hijab";
            Check(M.Conflicts(c3).Count == 0, "ค no conflict while Muslim");
            c3.religion = "buddhism";
            var cc = M.Conflicts(c3);
            Check(cc.Count == 1 && cc[0].fromReligion && !cc[0].fromGender, "ค conflict from religion only");

            // ผู้ชาย อิสลาม ใส่ฮิญาบ: ขัดเพราะเพศอย่างเดียว
            var mh = Make("male", "islam");
            mh.head = "hijab";
            var mhc = M.Conflicts(mh);
            Check(mhc.Count == 1 && mhc[0].fromGender && !mhc[0].fromReligion, "male Muslim hijab: gender only");

            // ง. ผู้หญิงข้ามเพศ อิสลาม
            var d = Make("male", "islam", "trans_woman");
            Check(M.For(d, "head").Suggested("hijab"), "ง hijab suits");
            Check(M.For(d, "head").WarnKey("kopiah") == "match.why.kopiah", "ง kopiah warns");
            Check(M.For(d, "shirt").WarnKey("shirt_short") == null, "ง shirt no warning (#259 ⑤)");
            Check(M.For(d, "shirt").Order(C.Shirts)[0] == "sailor_long", "ง sailor_long first");

            // จ. ผู้ชายใส่คอทหารเรือ · ผู้หญิงใส่เชิ้ต
            var e = Make("male", "buddhism");
            e.shirt = "sailor_short";
            Check(M.For(e, "shirt").WarnKey("sailor_short") == "match.why.sailor", "จ sailor warns for male");
            Check(string.Join(",", M.For(e, "shirt").Order(C.Shirts)) == "shirt_short,shirt_long,sailor_short,sailor_long", "จ shirt order");
            var ef = Make("female", "buddhism");
            Check(M.For(ef, "shirt").WarnKey("shirt_long") == "match.why.shirt", "จ shirt warns for female");
            Check(M.For(Make("male", "buddhism", "gay"), "shirt").WarnKey("sailor_short") == null, "จ gay no shirt warning");

            // ฉ. นอนไบนารี อิสลาม
            var f = Make("female", "islam", "nonbinary");
            var fh = M.For(f, "head");
            Check(fh.Score("hijab") == 1 && fh.Score("kopiah") == 1 && fh.WarnKey("hijab") == null && fh.WarnKey("kopiah") == null,
                "ฉ hijab and kopiah +1 no warning");
            var fs = M.For(f, "shirt");
            Check(C.Shirts.All(s => fs.WarnKey(s) == null), "ฉ no shirt warning");

            // สร้อยคอ
            Check(M.For(Make("male", "islam"), "neck").WarnKey("cross") == "match.why.cross", "Muslim cross warns");
            Check(M.For(Make("male", "christianity"), "neck").WarnKey("amulet") == "match.why.amulet", "Christian amulet warns");
            var bn = M.For(Make("female", "buddhism"), "neck");
            Check(bn.WarnKey("cross") == null && bn.Score("cross") == -1, "Buddhist cross -1 no warning");
            Check(M.For(Make("female", "sikhism"), "head").Suggested("patka"), "Sikh patka suits");
            Check(M.For(Make("male", "none"), "head").WarnKey("patka") == "match.why.patka", "non-Sikh patka warns");

            // อาชีพ: พี่สาวเห็นนักเรียนนักศึกษาแรก
            var j = CharacterData.CreateDefault();
            Check(M.For(j, "job.sister").Score("student") == 2 && M.For(j, "job.father").Score("student") == -1, "job student order");

            // ไม่นับของในช่องเดียวกัน: ลำดับแถวศีรษะไม่เปลี่ยนเมื่อเปลี่ยนของบนศีรษะ
            var s1 = Make("female", "islam");
            var ids = C.AccessorySlots.First(s => s.slot == "head").items.Select(i => i.id).ToList();
            var before = M.For(s1, "head").Order(ids);
            s1.head = "kopiah";
            Check(before.SequenceEqual(M.For(s1, "head").Order(ids)), "own slot does not change own order");

            // นิสัย: ตัวช่วยแนะนำ +2 · นิสัยที่ไปด้วยกัน
            var t = CharacterData.CreateDefault();
            R.ApplyGuidance(t, "zodiac", "leo");
            var tm = M.For(t, "trait");
            Check(R.RecommendedTraits(t).All(tm.Suggested), "guide traits suggested");
            t.traits.Clear();
            t.traits.Add("nerd");
            t.traits.Add("diligent");
            t.zodiacGuide = "";
            Check(M.For(t, "trait").Score("bookworm") == 1, "synergy +1 bookworm");
            Check(M.For(t, "group").Suggested("nerd") && M.For(t, "issue").Suggested("grades"), "nerd group and grades issue suit");
            t.traits.Add("bookworm");
            Check(M.For(t, "glasses").Suggested("square"), "nerd + bookworm glasses suit");

            // ของผิดระเบียบไม่ได้ป้าย "เข้ากับคุณ" ในหน้าจอ (ป้ายผิดระเบียบชนะ) และอยู่ท้ายสำหรับคนที่ไม่ชอบแหกกฎ
            var rb = Make("female", "buddhism");
            Check(M.For(rb, "sweater").Order(C.Sweaters.Select(w => w.id)).Last() == "hoodie", "hoodie last for non rule-breakers");
        }

        // ---------- ป้ายเดิมต้องเหมือนเดิม ----------

        // Suggested() เดิมในหน้าจอ (ก่อน #259) สำหรับเพศชายและหญิง
        static bool OldSuggested(CharacterData c, string slot, string id)
        {
            bool fem = c.gender == "female" || c.lgbtq == "trans_woman" || c.lgbtq == "lesbian";
            string r = c.religion;
            switch (slot)
            {
                case "head":
                    return (r == "islam" && (id == "hijab" && fem || id == "kopiah" && !fem)) || (r == "sikhism" && id == "patka");
                case "neck":
                    return (r == "buddhism" && id == "amulet") || (r == "christianity" && id == "cross") ||
                           ((r == "hinduism" || r == "jainism") && id == "mala");
                case "shirt":
                    return id.StartsWith("sailor") == fem && id.EndsWith("_long") == (r == "islam" || r == "sikhism");
                default:
                    return false;
            }
        }

        // TasteScore() เดิม (ก่อน #259)
        static int? OldTasteScore(CharacterData c, string category, string id, bool like)
        {
            string tag = category + "." + id;
            int s = 0;
            foreach (var t in c.traits)
            {
                if (!C.TraitTastes.TryGetValue(t, out var taste)) continue;
                if ((like ? taste.likes : taste.dislikes).Contains(tag)) s += 2;
                if ((like ? taste.dislikes : taste.likes).Contains(tag)) s -= 2;
            }
            if (category == "friend")
            {
                if (c.traits.Contains(id)) s += like ? 1 : -1;
                if (R.OppositeOf(id, c.traits) != null) s += like ? -1 : 2;
            }
            if (category == "food")
            {
                bool pork = C.PorkFoods.Contains(id), beef = C.BeefFoods.Contains(id), veg = C.VeggieFoods.Contains(id);
                switch (c.religion)
                {
                    case "islam":
                        if (pork && like) return null;
                        if (id == "khao_mok_gai" || id == "roti") s += like ? 2 : -2;
                        break;
                    case "hinduism":
                    case "sikhism":
                        if (beef && like) return null;
                        break;
                    case "jainism":
                    case "rastafari":
                        if ((pork || beef) && like) return null;
                        if (veg) s += like ? 2 : -2;
                        break;
                    case "bacon":
                        if (pork) s += like ? 3 : -3;
                        break;
                    case "pastafarian":
                        if (id == "spaghetti") s += like ? 3 : -3;
                        break;
                }
            }
            if (category == "activity" && id == "temple" && c.religion == "buddhism") s += like ? 2 : -2;
            return s;
        }

        static void ParityChecks(Action<bool, string> Check)
        {
            var religions = C.MainReligions.Concat(C.OtherReligions).ToList();
            int mismatches = 0;
            string first = null;
            foreach (var gender in new[] { "male", "female" })
                foreach (var r in religions)
                {
                    var c = Make(gender, r);
                    foreach (var slot in new[] { "head", "neck", "shirt" })
                    {
                        var ids = slot == "shirt" ? C.Shirts : C.AccessorySlots.First(a => a.slot == slot).items.Select(i => i.id).ToArray();
                        var v = M.For(c, slot);
                        foreach (var id in ids.Where(i => i != "none"))
                            if (OldSuggested(c, slot, id) != v.Suggested(id))
                            {
                                mismatches++;
                                first = first ?? $"{gender} {r} {slot}.{id}";
                            }
                    }
                }
            Check(mismatches == 0, $"old 'suits you' labels changed in {mismatches} cases, first: {first}");

            // คะแนนของชอบเดิม: ตัวละครตั้งต้น (กรุงเทพ ฐานะกลาง อาชีพที่ไม่มีกฎ) ทุกศาสนา นิสัยสุ่ม
            var rng = new System.Random(259);
            var all = C.AllTraits.ToList();
            mismatches = 0;
            first = null;
            for (int n = 0; n < 300; n++)
            {
                var c = Make(n % 2 == 0 ? "male" : "female", religions[n % religions.Count]);
                while (c.traits.Count < 5)
                {
                    string t = all[rng.Next(all.Count)];
                    if (!c.traits.Contains(t) && R.OppositeOf(t, c.traits) == null) c.traits.Add(t);
                }
                foreach (var cat in C.LikeCategories)
                    foreach (var id in C.ItemsOf(cat))
                    {
                        // ระบบเดิมนับนิสัยตรงข้ามของเพื่อนครั้งเดียว ระบบใหม่นับทุกคู่ ข้ามกรณีที่มีนิสัยตรงข้ามเกิน 1 อย่าง
                        if (cat == "friend" && C.Opposites.Count(o => (o.a == id && c.traits.Contains(o.b)) || (o.b == id && c.traits.Contains(o.a))) > 1)
                            continue;
                        foreach (bool like in new[] { true, false })
                            if (OldTasteScore(c, cat, id, like) != R.TasteScore(c, cat, id, like))
                            {
                                mismatches++;
                                first = first ?? $"{c.religion} {cat}.{id} like={like} old={OldTasteScore(c, cat, id, like)} new={R.TasteScore(c, cat, id, like)}";
                            }
                    }
            }
            Check(mismatches == 0, $"taste scores changed in {mismatches} cases, first: {first}");
        }

        // ---------- ปุ่มสุ่ม ----------

        static void RandomChecks(Action<bool, string> Check)
        {
            var rng = new System.Random(2591);
            int conflicts = 0, breaks = 0, breakers = 0, breakerBreaks = 0, badTraits = 0, muslimFem = 0, hijab = 0, buddhist = 0, amulet = 0;
            string first = null;
            for (int n = 0; n < 2000; n++)
            {
                var c = CharacterData.CreateDefault();
                R.Randomize(c, rng, -1, n % 2 == 0);
                var list = M.Conflicts(c);
                if (list.Count > 0)
                {
                    conflicts++;
                    first = first ?? $"{c.gender}/{c.lgbtq} {c.religion} {list[0].group}.{list[0].id}";
                }
                // คนนิสัยชอบแหกกฎมีโอกาสแต่งผิดระเบียบได้บ้าง (CreationRules.RandomizeOutfit 25%) คนอื่นห้ามผิดเลย
                bool broke = C.HairStyles.Any(h => h.id == c.hair && h.breaksRule) || c.ears == "hoops" || c.sweater == "hoodie";
                if (c.traits.Contains("rule_breaker"))
                {
                    breakers++;
                    if (broke) breakerBreaks++;
                }
                else if (broke) breaks++;
                if (c.traits.Count < C.MinTraits || c.traits.Any(t => R.OppositeOf(t, c.traits) != null)) badTraits++;
                if (c.religion == "islam" && M.Look(c) == "fem")
                {
                    muslimFem++;
                    if (c.head == "hijab") hijab++;
                }
                if (c.religion == "buddhism")
                {
                    buddhist++;
                    if (c.neck == "amulet") amulet++;
                }
            }
            Check(conflicts == 0, $"random characters with conflicts: {conflicts}, first: {first}");
            Check(breaks == 0, "random characters breaking the dress code: " + breaks);
            Check(breakerBreaks <= breakers * 0.4, $"rule breakers breaking the dress code too often: {breakerBreaks}/{breakers}");
            Check(badTraits == 0, "random characters with invalid traits: " + badTraits);
            Check(muslimFem > 0 && hijab > muslimFem * 0.6, $"Muslim girls with hijab {hijab}/{muslimFem}");
            Check(buddhist > 0 && amulet > buddhist * 0.2 && amulet < buddhist * 0.5, $"Buddhists with amulet {amulet}/{buddhist}");

            // สุ่มใหม่เฉพาะแท็บการแต่งกาย ไม่สร้างสิ่งที่ขัดกับแท็บข้อมูลสังเขป
            conflicts = 0;
            for (int n = 0; n < 1000; n++)
            {
                var c = CharacterData.CreateDefault();
                R.Randomize(c, rng, 0, true);
                c.head = "hijab";   // ของเดิมที่อาจขัดกัน ต้องถูกสุ่มใหม่ทับ
                c.shirt = "sailor_long";
                R.Randomize(c, rng, 2, true);
                if (M.Conflicts(c).Count > 0) conflicts++;
            }
            Check(conflicts == 0, "outfit re-roll left conflicts: " + conflicts);
        }
    }
}
