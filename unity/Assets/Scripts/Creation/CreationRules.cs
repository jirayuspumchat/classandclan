using System;
using System.Collections.Generic;
using System.Linq;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// กติกาของหน้าสร้างตัวละคร: ฐานะครอบครัว อุดมการณ์ คำแนะนำนิสัยและของชอบ การสุ่ม
    /// C# ล้วน ไม่พึ่ง Unity (ตามแนวทางแยกสมองเกมใน collaboration.md) · ตัวเลขทั้งหมดยังเป็นข้อเสนอ 💡
    /// </summary>
    public static class CreationRules
    {
        // ---------- ฐานะครอบครัว ----------

        /// <summary>
        /// ฐานะ 1–5: ค่าเฉลี่ยระดับรายได้ของคนที่มีรายได้ บวกครึ่งระดับต่อคนหาเงินที่เพิ่มขึ้น
        /// ไม่มีใครมีรายได้ = จนมาก
        /// </summary>
        public static int Wealth(CharacterData c)
        {
            var earners = c.family.Where(f => C.JobIncome(f.job) > 0 && f.income > 0).ToList();
            if (earners.Count == 0) return 1;
            double score = earners.Average(f => f.income) + 0.5 * (earners.Count - 1);
            return Math.Max(1, Math.Min(5, (int)Math.Round(score, MidpointRounding.AwayFromZero)));
        }

        public static int Allowance(CharacterData c) => C.Allowance[Wealth(c) - 1];

        // ---------- อุดมการณ์ 3 แกน ----------

        // ข้อ 1–7: เห็นด้วยแล้วแกนขยับไปทางไหน (เสรีภาพ, กิจกรรม, เท่าเทียม)
        static readonly float[][] QuizWeights =
        {
            new[] { 1f, 0.2f, 0.2f },     // ยกเลิกเครื่องแบบ
            new[] { -1f, 0f, -0.2f },     // ตรวจกระเป๋าทุกเช้า ยึดมือถือ
            new[] { 0.3f, 0f, 1f },       // ยกเลิกระบบรุ่นพี่รุ่นน้อง
            new[] { -0.2f, 0f, -1f },     // ม.6 ได้ซื้อข้าวก่อน
            new[] { -0.3f, -1f, 0f },     // ตัดคาบกิจกรรม ติวสอบแทน
            new[] { 0.3f, 1f, 0.2f },     // ยกเลิกสอบ ใช้ผลงานกิจกรรม
            new[] { 0.5f, 0f, 0.7f },     // นักเรียนโหวตปลดครู
        };

        static readonly float[][] GroupWeights =
        {
            new[] { -0.3f, -1f, 0f },     // เด็กเนิร์ด
            new[] { 1f, 0.3f, 0.2f },     // เด็กเกรียน
            new[] { 0f, 1f, -0.2f },      // เด็กกีฬา
            new[] { 0.6f, 0.6f, 0.3f },   // เด็กศิลป์
            new[] { 0.2f, 0.8f, 0.4f },   // เด็กกิจกรรม
            new[] { 0f, 0f, 0f },         // เด็กธรรมดา
        };

        static readonly float[][] IssueWeights =
        {
            new[] { -0.8f, 0f, 0f },      // ความสะอาด
            new[] { -1f, 0f, 0.1f },      // ความปลอดภัย
            new[] { 0.6f, 0.8f, 0f },     // ความสนุกและความคิดสร้างสรรค์
            new[] { -0.2f, -1f, 0f },     // ผลการเรียน
            new[] { 1f, 0f, 0.3f },       // เสรีภาพของนักเรียน
            new[] { 0f, 0f, 1f },         // อาหารและสวัสดิการ
        };

        // จุดยืนชั่วคราวของพรรค A B C (ชื่อพรรคยังไม่ได้ตั้ง)
        static readonly float[][] PartyAxes =
        {
            new[] { -0.6f, -0.5f, -0.6f },
            new[] { 0.7f, 0.6f, 0.3f },
            new[] { 0.2f, -0.3f, 0.8f },
        };

        public static int QuizAnswered(CharacterData c) => c.quiz.Count(q => q != 0);

        /// <summary>คำนวณ 3 แกนและชื่ออุดมการณ์ แบบทดสอบหนักที่สุด (60%) กลุ่มกับประเด็นอย่างละ 20%</summary>
        public static void ComputeIdeology(CharacterData c)
        {
            var quiz = Weighted(QuizWeights, c.quiz.Select(q => (float)q).ToArray(), QuizWeights.Length);
            var groups = Weighted(GroupWeights, c.groupPoints.Select(p => (float)p).ToArray(), Math.Max(1, c.groupPoints.Sum()));
            // ประเด็นวัดจากแต้มที่เกินค่าเริ่มต้น 1
            var issueExtra = c.issuePoints.Select(p => (float)(p - C.IssueMin)).ToArray();
            var issues = Weighted(IssueWeights, issueExtra, Math.Max(1f, issueExtra.Sum()));

            float wq = QuizAnswered(c) > 0 ? 0.6f : 0f;
            float wg = c.groupPoints.Sum() > 0 ? 0.2f : 0f;
            float wi = issueExtra.Sum() > 0 ? 0.2f : 0f;
            float total = Math.Max(0.0001f, wq + wg + wi);

            float[] axes = new float[3];
            for (int a = 0; a < 3; a++)
                axes[a] = Clamp((quiz[a] * wq + groups[a] * wg + issues[a] * wi) / total * 1.4f);

            c.axisLiberty = axes[0];
            c.axisActivity = axes[1];
            c.axisEquality = axes[2];
            c.ideology = IdeologyOf(c);
        }

        static float[] Weighted(float[][] weights, float[] amounts, float divisor)
        {
            var r = new float[3];
            for (int i = 0; i < weights.Length && i < amounts.Length; i++)
                for (int a = 0; a < 3; a++) r[a] += weights[i][a] * amounts[i];
            for (int a = 0; a < 3; a++) r[a] = Clamp(r[a] / divisor);
            return r;
        }

        static float Clamp(float v) => Math.Max(-1f, Math.Min(1f, v));

        /// <summary>
        /// 10 อุดมการณ์ = 5 ระดับบนเส้นอนุรักษ์นิยม ถึง เสรีนิยม (เฉลี่ยแกนเสรีภาพกับแกนเท่าเทียม)
        /// คูณ 2 สาย (วิชาการ หรือ กิจกรรม ตามแกนที่สาม)
        /// </summary>
        public static string IdeologyOf(CharacterData c)
        {
            float lean = (c.axisLiberty + c.axisEquality) / 2f;
            string level = lean < -0.5f ? "hard_con" : lean < -0.15f ? "con" : lean <= 0.15f ? "center" : lean <= 0.5f ? "lib" : "hard_lib";
            string flavor = c.axisActivity < 0f ? "academic" : "activity";
            return level + "_" + flavor;
        }

        public static readonly string[] Ideologies =
        {
            "hard_con_academic", "hard_con_activity", "con_academic", "con_activity", "center_academic",
            "center_activity", "lib_academic", "lib_activity", "hard_lib_academic", "hard_lib_activity",
        };

        /// <summary>ความเข้ากันกับพรรค A B C เป็นเปอร์เซ็นต์ เรียงตามลำดับพรรค</summary>
        public static int[] PartyMatch(CharacterData c)
        {
            var me = new[] { c.axisLiberty, c.axisActivity, c.axisEquality };
            double maxDist = Math.Sqrt(12); // ระยะไกลสุดในกล่อง −1..1 สามมิติ
            return PartyAxes.Select(p =>
            {
                double d = Math.Sqrt(Enumerable.Range(0, 3).Sum(a => (me[a] - p[a]) * (me[a] - p[a])));
                return (int)Math.Round(100 * (1 - d / maxDist));
            }).ToArray();
        }

        // ---------- นิสัย ----------

        public static string OppositeOf(string trait, IEnumerable<string> chosen)
        {
            foreach (var (a, b) in C.Opposites)
            {
                if (a == trait && chosen.Contains(b)) return b;
                if (b == trait && chosen.Contains(a)) return a;
            }
            return null;
        }

        /// <summary>ชุดนิสัยที่แสดงและได้รับตรงกัน ไม่มีคู่ตรงข้าม และไม่เกินจำนวนสูงสุด</summary>
        public static List<string> GuidanceTraits(string kind, string id)
        {
            var candidates = new List<string>();
            if (kind == "zodiac" && C.ZodiacTraits.TryGetValue(id, out var z)) candidates.AddRange(z);
            if (kind == "blood" && C.BloodTraits.TryGetValue(id, out var b)) candidates.AddRange(b);
            if (kind == "mbti" && C.Mbti.Contains(id))
                // ให้ครบทั้งสี่ด้านก่อน แล้วจึงเติมรายละเอียดของแต่ละด้าน
                for (int n = 0; n < 2; n++)
                    foreach (char letter in id) candidates.Add(C.MbtiLetterTraits[letter][n]);
            var result = new List<string>();
            foreach (string t in candidates)
                if (result.Count < C.MaxTraits && !result.Contains(t) && OppositeOf(t, result) == null)
                    result.Add(t);
            return result;
        }

        /// <summary>เลือกได้หนึ่งแนวทางเท่านั้น ยืนยันแล้วแทนค่ากับนิสัยชุดก่อนหน้า</summary>
        public static void ApplyGuidance(CharacterData c, string kind, string id)
        {
            ApplyGuidanceTraits(c, kind, id, GuidanceTraits(kind, id));
        }

        /// <summary>
        /// ใช้ผลแบบทดสอบ 16 บุคลิก (docs/personality-quiz.md): จำไทป์ไว้เหมือนหมุนวงล้อ แต่นิสัยมาจากความเข้มของแต่ละด้าน
        /// </summary>
        public static void ApplyQuiz(CharacterData c, PersonalityQuiz.Result result)
        {
            if (result == null || !C.Mbti.Contains(result.type)) return;
            ApplyGuidanceTraits(c, "mbti", result.type, result.traits);
        }

        static void ApplyGuidanceTraits(CharacterData c, string kind, string id, List<string> traits)
        {
            if (traits == null || traits.Count == 0) return;
            c.birthDay = c.birthMonth = 0;
            c.zodiacGuide = kind == "zodiac" ? id : "";
            c.mbti = kind == "mbti" ? id : "";
            c.blood = kind == "blood" ? id : "";
            c.traits.Clear();
            c.traits.AddRange(traits);
        }

        public static List<string> RecommendedTraits(CharacterData c)
        {
            if (!string.IsNullOrEmpty(c.mbti)) return GuidanceTraits("mbti", c.mbti);
            if (!string.IsNullOrEmpty(c.blood)) return GuidanceTraits("blood", c.blood);
            return GuidanceTraits("zodiac", c.Zodiac);
        }

        public static string ZodiacOf(int day, int month)
        {
            // วันเริ่มของราศีถัดไปในแต่ละเดือน (ตามปฏิทินสากลแบบตะวันตก)
            int[] cut = { 20, 19, 21, 20, 21, 21, 23, 23, 23, 23, 22, 22 };
            int i = month - 1;
            int idx = day >= cut[i] ? (i + 1) % 12 : i;
            return C.Zodiac[idx];
        }

        // ---------- ของชอบ ไม่ชอบ ----------

        /// <summary>
        /// คะแนนแนะนำของแต่ละรายการ (มาก = ควรอยู่บนสุด) จากระบบจับคู่ตัวเลือก (CreationMatch · #259)
        /// like = true คิดสำหรับแท็บชอบ · false สำหรับแท็บไม่ชอบ · คืน null เมื่อของนั้นขัดกับศาสนา (มีคำเตือนเบา)
        /// ปุ่มให้ระบบเลือกจึงไม่เลือกเมนูที่ศาสนาห้าม
        /// </summary>
        public static int? TasteScore(CharacterData c, string category, string id, bool like) =>
            TasteScore(CreationMatch.For(c, (like ? "like." : "dislike.") + category), id);

        static int? TasteScore(CreationMatch.View view, string id) => view.WarnKey(id) != null ? (int?)null : view.Score(id);

        // ---------- ความถูกต้องก่อนไปต่อ ----------

        /// <summary>คืนคีย์ข้อความบอกสิ่งที่ยังขาดในแท็บนั้น หรือ null ถ้าครบแล้ว</summary>
        public static string MissingIn(CharacterData c, int tab)
        {
            switch (tab)
            {
                case 0:
                    if (string.IsNullOrWhiteSpace(c.firstName)) return "cc.need.first";
                    if (string.IsNullOrWhiteSpace(c.lastName)) return "cc.need.last";
                    if (string.IsNullOrWhiteSpace(c.nickname)) return "cc.need.nick";
                    if (c.gender != "male" && c.gender != "female") return "cc.need.gender";
                    return null;
                case 3:
                    return c.traits.Count < C.MinTraits ? "cc.need.traits" : null;
                default:
                    return null;
            }
        }

        // ---------- ผิดระเบียบ ----------

        public static bool BreaksRules(CharacterData c) => RuleBreaks(c).Any();

        /// <summary>ผมยาวเกินระเบียบของทรงนั้น (C.HairLengthLimit)</summary>
        public static bool HairTooLong(CharacterData c) =>
            c.school?.DressCode != "relaxed" && C.HairLengthLimit.TryGetValue(c.hair, out float lim) && c.HairTune("length") > lim;

        public static bool DressViolation(string code, string slot, string item)
        {
            if (code == "relaxed" || item == "none" || string.IsNullOrEmpty(item)) return false;
            switch (slot)
            {
                case "hair": return item == "long_loose";
                case "hairColor": return HairColorBreaks(item);
                case "sweater": return item == "hoodie";
                case "ears": return code == "strict" || item == "hoops";
                case "head": return code == "strict" && (item == "headband" || item == "hairclip");
                default: return false;
            }
        }

        /// <summary>
        /// สีผมผิดระเบียบไหม: สีในตาราง (id) ตามที่ตารางกำหนด · สีที่กำหนดเอง (รหัส "#RRGGBB") ผิดเมื่อสว่างเกิน
        /// (ค่าความสว่างแบบ HSV เกิน C.HairRuleMaxBrightness) หรือสดเกิน (ผลต่างสีสูงต่ำสุดของ RGB เกิน C.HairRuleMaxChroma)
        /// </summary>
        public static bool HairColorBreaks(string idOrHex)
        {
            if (string.IsNullOrEmpty(idOrHex) || idOrHex[0] != '#')
                return C.HairColors.Any(h => h.id == idOrHex && h.breaksRule);
            if (!UnityEngine.ColorUtility.TryParseHtmlString(idOrHex, out var col)) return false;
            UnityEngine.Color.RGBToHSV(col, out _, out float s, out float v);
            return v > C.HairRuleMaxBrightness || v * s > C.HairRuleMaxChroma;
        }

        /// <summary>
        /// สีตาผิดระเบียบไหม: สีในตาราง (id) ตามที่ตารางกำหนด · สีที่กำหนดเอง (รหัส "#RRGGBB") ไม่ผิดเมื่อใกล้สีตาธรรมชาติ
        /// (สีในตารางที่ไม่ผิดระเบียบ) สีใดสีหนึ่งภายใน C.EyeRuleMaxDistance ไกลกว่านั้น = เหมือนใส่คอนแทคเลนส์สี ผิดระเบียบ
        /// </summary>
        public static bool EyeColorBreaks(string idOrHex)
        {
            if (string.IsNullOrEmpty(idOrHex) || idOrHex[0] != '#')
                return C.EyeColors.Any(e => e.id == idOrHex && e.breaksRule);
            if (!UnityEngine.ColorUtility.TryParseHtmlString(idOrHex, out var col)) return false;
            foreach (var e in C.EyeColors)
            {
                if (e.breaksRule || !UnityEngine.ColorUtility.TryParseHtmlString(e.hex, out var n)) continue;
                float dr = col.r - n.r, dg = col.g - n.g, db = col.b - n.b;
                if (dr * dr + dg * dg + db * db <= C.EyeRuleMaxDistance * C.EyeRuleMaxDistance) return false;
            }
            return true;
        }

        public static IEnumerable<string> RuleBreaks(CharacterData c)
        {
            string code = c.school?.DressCode;
            if (DressViolation(code, "hair", c.hair)) yield return "hair";
            if (HairTooLong(c)) yield return "hairLength";
            if (DressViolation(code, "hairColor", c.hairColor)) yield return "hairColor";
            if (EyeColorBreaks(c.eyeColor)) yield return "eyeColor";
            if (C.LipColors.Any(l => l.id == c.lipColor && l.breaksRule) && c.looks.Get("lips") > C.LipRuleMin) yield return "lipColor";
            if (DressViolation(code, "head", c.head)) yield return "head";
            if (DressViolation(code, "ears", c.ears)) yield return "ears";
            if (DressViolation(code, "sweater", c.Outerwear)) yield return "sweater";
        }

        // ---------- สุ่ม ----------

        enum CultureOrigin { ThaiGeneral, ThaiChinese, ThaiMuslim, RuralRegional, LukKhrueng }

        sealed class Archetype
        {
            public string id;
            public string[] coreTraits;
            public string[] preferMbti;
            public string preferGroup;
            public string preferIssue;
        }

        static readonly Archetype[] Archetypes =
        {
            new Archetype { id = "scholar", coreTraits = new[] { "nerd", "diligent", "bookworm", "planner", "good_memory" }, preferMbti = new[] { "ISTJ", "INTJ", "INFJ", "ISFJ" }, preferGroup = "nerd", preferIssue = "grades" },
            new Archetype { id = "jock", coreTraits = new[] { "sporty", "hyper", "health_nut", "competitive", "team_player" }, preferMbti = new[] { "ESTP", "ESFP", "ENFP", "ESTJ" }, preferGroup = "jock", preferIssue = "fun" },
            new Archetype { id = "trendy", coreTraits = new[] { "fashionista", "social_media", "good_looking", "expressive", "show_off" }, preferMbti = new[] { "ESFP", "ENFP", "ESFJ", "ENFJ" }, preferGroup = "artist", preferIssue = "fun" },
            new Archetype { id = "artist", coreTraits = new[] { "artsy", "music_lover", "emotional", "curious", "observant" }, preferMbti = new[] { "INFP", "ISFP", "ENFP", "INFJ" }, preferGroup = "artist", preferIssue = "fun" },
            new Archetype { id = "rebel", coreTraits = new[] { "rule_breaker", "funny", "impulsive", "sly", "brave" }, preferMbti = new[] { "ENTP", "ESTP", "ISTP", "ENFP" }, preferGroup = "troll", preferIssue = "freedom" },
            new Archetype { id = "activist", coreTraits = new[] { "leader", "volunteer", "kind", "fair", "idealist" }, preferMbti = new[] { "ENFJ", "ENTJ", "INFJ", "ENFP" }, preferGroup = "activist", preferIssue = "welfare" },
            new Archetype { id = "chill", coreTraits = new[] { "gamer", "techie", "homebody", "quiet", "sleepyhead" }, preferMbti = new[] { "INTP", "ISTP", "INFP", "INTJ" }, preferGroup = "nerd", preferIssue = "freedom" },
            new Archetype { id = "wholesome", coreTraits = new[] { "kind", "thrifty", "humble", "honest", "resilient" }, preferMbti = new[] { "ISFJ", "ESFJ", "ISFP", "ISTJ" }, preferGroup = "ordinary", preferIssue = "clean" },
        };

        public static void Randomize(CharacterData c, Random rng, int tab, bool thaiNames)
        {
            CultureOrigin origin = CultureOrigin.ThaiGeneral;
            Archetype arch = null;

            if (tab < 0 || tab == 0)
            {
                origin = RandomizeProfile(c, rng, thaiNames);
                arch = PickArchetype(c, origin, rng);
            }
            else
            {
                origin = InferOrigin(c);
                arch = InferArchetype(c, origin, rng);
            }

            // สุ่มทั้งตัว: นิสัยและของชอบมาก่อน เพราะรูปลักษณ์ การแต่งกาย และอุดมการณ์ใช้นิสัย + Archetype + Origin เป็นฐานเชื่อมโยง
            if (tab < 0 || tab == 3) RandomizeTraits(c, arch, rng);
            if (tab < 0 || tab == 1) RandomizeLooks(c, origin, arch, rng);
            if (tab < 0 || tab == 2) RandomizeOutfit(c, origin, arch, rng);
            if (tab < 0 || tab == 4) RandomizeIdeology(c, arch, rng);
        }

        static T Pick<T>(IList<T> list, Random rng) => list[rng.Next(list.Count)];

        static int WeightedIndex(double[] weights, Random rng)
        {
            double sum = 0;
            for (int i = 0; i < weights.Length; i++) if (weights[i] > 0) sum += weights[i];
            if (sum <= 0) return rng.Next(weights.Length);
            double roll = rng.NextDouble() * sum;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0) continue;
                roll -= weights[i];
                if (roll <= 0) return i;
            }
            return weights.Length - 1;
        }

        static T WeightedPick<T>(IList<T> items, Func<T, double> weightOf, Random rng)
        {
            var weights = new double[items.Count];
            for (int i = 0; i < items.Count; i++) weights[i] = Math.Max(0.0, weightOf(items[i]));
            return items[WeightedIndex(weights, rng)];
        }

        static string RegionOf(string provinceId)
        {
            foreach (var p in C.Provinces)
                if (p.id == provinceId) return p.region;
            return "central";
        }

        static readonly HashSet<string> MajorProvinces = new HashSet<string>
        {
            "nonthaburi", "samut_prakan", "pathum_thani", "chonburi", "nakhon_ratchasima",
            "chiang_mai", "khon_kaen", "udon_thani", "ubon_ratchathani", "songkhla",
            "nakhon_si_thammarat", "surat_thani", "chiang_rai", "roi_et", "buri_ram", "si_sa_ket",
        };

        static CultureOrigin InferOrigin(CharacterData c)
        {
            if (c.religion == "islam") return CultureOrigin.ThaiMuslim;
            string region = RegionOf(c.province);
            bool commercial = c.family.Any(m => m.job == "merchant" || m.job == "shop_owner" || m.job == "business_owner");
            bool ruralJob = c.family.Any(m => m.job == "farmer" || m.job == "fisher" || m.job == "laborer");
            if (commercial && (c.province == "bangkok" || region == "central" || Wealth(c) >= 4)) return CultureOrigin.ThaiChinese;
            if (ruralJob && c.province != "bangkok" && Wealth(c) <= 3) return CultureOrigin.RuralRegional;
            return CultureOrigin.ThaiGeneral;
        }

        static Archetype PickArchetype(CharacterData c, CultureOrigin origin, Random rng)
        {
            int w = Wealth(c);
            return WeightedPick(Archetypes, a =>
            {
                double score = a.id == "wholesome" ? 2.4 : 1.0;
                if (a.id == "trendy" && w >= 4) score *= 2.0;
                if (a.id == "trendy" && w <= 1) score *= 0.4;
                if (a.id == "scholar" && (origin == CultureOrigin.ThaiChinese || w >= 3)) score *= 1.5;
                if (a.id == "wholesome" && origin == CultureOrigin.RuralRegional) score *= 2.2;
                if (a.id == "rebel" && c.religion == "islam") score *= 0.6;
                return score;
            }, rng);
        }

        static Archetype InferArchetype(CharacterData c, CultureOrigin origin, Random rng)
        {
            if (c.traits.Count == 0) return PickArchetype(c, origin, rng);
            Archetype best = Archetypes[Archetypes.Length - 1];
            int bestHits = 0;
            foreach (var a in Archetypes)
            {
                int hits = a.coreTraits.Count(t => c.traits.Contains(t));
                if (hits > bestHits) { bestHits = hits; best = a; }
            }
            return bestHits > 0 ? best : PickArchetype(c, origin, rng);
        }

        static string PickLgbtqWeighted(string birthSex, Random rng)
        {
            var opts = C.LgbtqFor(birthSex).ToList();
            return WeightedPick(opts, id =>
            {
                switch (id)
                {
                    case "gay": case "lesbian": return 4.5;
                    case "bisexual": return 4.0;
                    case "questioning": return 2.2;
                    case "trans_woman": case "trans_man": return 1.5;
                    case "pansexual": case "asexual": case "queer": return 1.2;
                    case "nonbinary": case "genderfluid": return 0.7;
                    case "genderqueer": case "agender": case "bigender": return 0.3;
                    case "intersex": return 0.15;
                    default: return 1.0;
                }
            }, rng);
        }

        static bool PreferFemPresentation(CharacterData c, Random rng)
        {
            string look = CreationMatch.Look(c);
            if (look == "fem") return true;
            if (look == "masc") return false;
            bool isIdentity = C.LgbtqInfo.TryGetValue(c.lgbtq ?? "", out var info) && info.kind == "identity";
            double sameBirthChance = isIdentity ? 0.65 : 0.90;
            bool followBirth = rng.NextDouble() < sameBirthChance;
            return followBirth ? c.gender == "female" : rng.Next(2) == 0;
        }

        static readonly (string th, string roman)[] AuthenticMaleNicks =
        {
            ("ต้น","Ton"),("นนท์","Non"),("ภูมิ","Phum"),("ไผ่","Phai"),("ปืน","Puen"),("ตูน","Toon"),("บอส","Boss"),("เต้ย","Toey"),
            ("แบงค์","Bank"),("ปอนด์","Pond"),("บีม","Beam"),("อาร์ม","Arm"),("ไนซ์","Nice"),("เต็นท์","Tent"),("พีท","Pete"),("กาย","Guy"),
            ("โอ๊ต","Oat"),("ก้อง","Kong"),("กันต์","Kan"),("ฟลุ๊ค","Fluke"),("เบสท์","Best"),("มาร์ค","Mark"),("เอิร์ธ","Earth"),("พอร์ช","Porsche"),
            ("วิน","Win"),("เจ","Jay"),("มิกซ์","Mix"),("ปลื้ม","Pluem"),("โชกุน","Shogun"),("คิว","Q"),("กัปตัน","Captain"),("ต้นกล้า","Tonkla"),
            ("น้ำพุ","Namphu"),("ภูผา","Phupha"),("นิว","New"),("ดิว","Dew"),("ซี","Zee"),("ปั้น","Pan"),("ท็อป","Top"),("จ๊อบ","Job"),
            ("กอล์ฟ","Golf"),("แชมป์","Champ"),("ตั้ม","Tum"),("โดม","Dome"),("เมฆ","Mek"),("หมอก","Mok"),("ปาล์ม","Palm"),("พี","Pee"),
            ("ธีร์","Thee"),("ธาม","Tham"),("ภีม","Pheem"),("ภัทร","Phat"),("ริว","Ryu"),("ออมสิน","Omsin"),("ข้าวปั้น","Khaopan"),("ซัน","Sun"),
            ("เซน","Zen"),("คิม","Kim"),("เกมส์","Games"),("ต้นข้าว","Tonkhao"),("เจได","Jedi"),("โอ๊ค","Oak"),("บิ๊ก","Big"),("ปิง","Ping"),
        };

        static readonly (string th, string roman)[] AuthenticFemaleNicks =
        {
            ("แพรว","Praew"),("มายด์","Mind"),("ใบเตย","Baitoey"),("ฟ้า","Fah"),("น้ำหวาน","Namwan"),("ปุยฝ้าย","Puifai"),("เฟิร์น","Fern"),("มะปราง","Maprang"),
            ("พลอย","Ploy"),("นุ่น","Nun"),("เนย","Noei"),("เตย","Toey"),("พิม","Pim"),("แยม","Yam"),("มุก","Mook"),("มิ้นท์","Mint"),
            ("จูน","June"),("เมย์","May"),("น้ำ","Nam"),("อิง","Ing"),("ออม","Aom"),("แก้ว","Kaew"),("น้ำขิง","Namkhing"),("น้ำตาล","Namtan"),
            ("น้ำใส","Namsai"),("ใบบัว","Baibua"),("ข้าวหอม","Khaohom"),("ข้าวฟ่าง","Khaofang"),("ต้นข้าว","Tonkhao"),("ไข่มุก","Khaimook"),("พราว","Proud"),("พรีม","Preem"),
            ("พริม","Prim"),("พลอยใส","Ploysai"),("ณิชา","Nicha"),("ไนซ์","Nice"),("บัว","Bua"),("ดาว","Dao"),("เดือน","Duean"),("ตาล","Tan"),
            ("ทราย","Sai"),("บีม","Beam"),("แบม","Bam"),("เบลล์","Bell"),("กิ๊ฟ","Gift"),("กวาง","Kwang"),("ปาย","Pai"),("ป๊อป","Pop"),
            ("ปุ้ย","Pui"),("เปิ้ล","Apple"),("ไอซ์","Ice"),("อาย","Eye"),("โม","Mo"),("มีน","Meen"),("แพร","Prae"),("แนน","Nan"),
            ("นุ๊ก","Nook"),("จ๋า","Ja"),("ชมพู","Chompoo"),("แก้ม","Kaem"),("มิว","Mew"),("ฟาง","Fang"),("เกด","Ked"),("จอย","Joy"),
        };

        static readonly (string th, string roman)[] ThaiChineseMaleNicks =
        {
            ("ตี๋","Tee"),("ปั้น","Pan"),("เปา","Pao"),("อาโป","Apo"),("มังกร","Mangkorn"),("เคน","Ken"),("เฮีย","Hia"),("ฮ่องเต้","Hongtae"),
            ("กิ๊ฟ","Gift"),("ตง","Tong"),("คิง","King"),("ปิง","Ping"),
        };

        static readonly (string th, string roman)[] ThaiChineseFemaleNicks =
        {
            ("หมวย","Muay"),("เปา","Pao"),("หยก","Yok"),("หงส์","Hong"),("แป้ง","Paeng"),("ปั้น","Pan"),("กิ๊ฟ","Gift"),("มินตรา","Mintra"),
            ("อาโป","Apo"),("ไพลิน","Phailin"),("จิน","Jin"),("หลิน","Lin"),
        };

        static readonly (string th, string roman)[] LukKhruengMaleNicks =
        {
            ("ลูคัส","Lucas"),("อเล็กซ์","Alex"),("เคน","Ken"),("เจมส์","James"),("แดน","Dan"),("นิค","Nick"),("ไคล์","Kyle"),("มาร์ค","Mark"),
        };

        static readonly (string th, string roman)[] LukKhruengFemaleNicks =
        {
            ("มาย่า","Maya"),("โซฟี","Sophie"),("เอมม่า","Emma"),("ลิลลี่","Lily"),("มิล่า","Mila"),("อลิซ","Alice"),("โคลอี้","Chloe"),("แคลร์","Claire"),
        };

        static bool IsDatedThaiFirstName(string th) =>
            th.StartsWith("สม") || th.StartsWith("ประ") || th.StartsWith("บุญ") || th.StartsWith("ละมัย") || th.StartsWith("ชดช้อย") ||
            th == "ชนะ" || th == "อดิศักดิ์" || th == "วิชัย" || th == "จตุรงค์" || th == "รัตนา" || th == "อินทิรา";

        static bool SharesRootWithFirst(string firstTh, string nickTh)
        {
            if (string.IsNullOrEmpty(firstTh) || string.IsNullOrEmpty(nickTh)) return false;
            if (firstTh == nickTh) return true;
            if (firstTh.Contains(nickTh) && nickTh.Length >= 2) return true;
            return firstTh.Length >= 2 && nickTh.Length >= 2 && firstTh.Substring(0, 2) == nickTh.Substring(0, 2);
        }

        static (string th, string roman) PickAuthenticFirst(bool fem, CultureOrigin origin, string region, Random rng)
        {
            if (origin == CultureOrigin.ThaiMuslim && rng.NextDouble() < (region == "south" ? 0.65 : 0.35))
                return Pick(fem ? RandomNames.MuslimFemaleFirst : RandomNames.MuslimMaleFirst, rng);
            var pool = fem ? RandomNames.FemaleFirst : RandomNames.MaleFirst;
            return WeightedPick(pool, x => IsDatedThaiFirstName(x.th) ? 0.08 : 1.0, rng);
        }

        static (string th, string roman) PickAuthenticLast(bool richFamily, CultureOrigin origin, string region, Random rng)
        {
            if (!richFamily && origin == CultureOrigin.ThaiMuslim && rng.NextDouble() < (region == "south" ? 0.70 : 0.40))
                return Pick(RandomNames.MuslimLast, rng);
            if (richFamily) return Pick(RandomNames.RichLast, rng);
            if (origin == CultureOrigin.ThaiChinese)
                return WeightedPick(RandomNames.Last, x =>
                    x.th == "จันทร์โอชา" ? 0.05 : (x.th.Contains("ตั้ง") || x.th.Contains("วัฒน") || x.th.Contains("พานิช") || x.th.Contains("สกุล") || x.th.Contains("รุ่ง")) ? 4.0 : 1.0, rng);
            return WeightedPick(RandomNames.Last, x => x.th == "จันทร์โอชา" ? 0.05 : 1.0, rng);
        }

        static (string th, string roman) PickAuthenticNick(bool fem, string firstTh, CultureOrigin origin, string region, Random rng)
        {
            IList<(string th, string roman)> pool;
            if (origin == CultureOrigin.ThaiMuslim && rng.NextDouble() < (region == "south" ? 0.45 : 0.25))
                pool = fem ? RandomNames.MuslimFemaleNick : RandomNames.MuslimMaleNick;
            else if (origin == CultureOrigin.LukKhrueng && rng.NextDouble() < 0.70)
                pool = fem ? LukKhruengFemaleNicks : LukKhruengMaleNicks;
            else if (origin == CultureOrigin.ThaiChinese && rng.NextDouble() < 0.45)
                pool = fem ? ThaiChineseFemaleNicks : ThaiChineseMaleNicks;
            else
                pool = fem ? AuthenticFemaleNicks : AuthenticMaleNicks;

            return WeightedPick(pool, x => SharesRootWithFirst(firstTh, x.th) ? 0.01 : 1.0, rng);
        }

        static CultureOrigin RandomizeProfile(CharacterData c, Random rng, bool thaiNames)
        {
            string oldGender = c.gender, oldLgbtq = c.lgbtq;
            c.gender = rng.Next(2) == 0 ? "male" : "female";
            c.lgbtq = rng.NextDouble() < 0.09 ? PickLgbtqWeighted(c.gender, rng) : "";
            c.pronoun = DefaultPronoun(c);
            CreationMatch.UniformFollowsGender(c, oldGender, oldLgbtq);

            // จังหวัด: ถ่วงน้ำหนักตามประชากรจริงของไทย (กทม./ปริมณฑล/หัวเมืองหลัก)
            c.province = WeightedPick(C.Provinces, p =>
                p.id == "bangkok" ? 9.0 : MajorProvinces.Contains(p.id) ? 2.6 : 1.0, rng).id;
            string region = RegionOf(c.province);

            // ศาสนา: สอดคล้องกับสัดส่วนประชากรไทยและภูมิภาค · ศาสนาล้อเลียน/เฉพาะทางน้อยมาก (<0.5%)
            c.religion = PickReligion(c.province, region, rng);

            // พื้นเพวัฒนธรรมย่อยของไทย (ไทยมุสลิม / ไทย-จีน / ลูกครึ่ง / ภูมิภาค / ไทยทั่วไป)
            bool urban = c.province == "bangkok" || region == "central" || region == "east";
            bool interHub = c.province == "bangkok" || c.province == "chonburi" || c.province == "phuket" || c.province == "chiang_mai";
            CultureOrigin origin;
            if (c.religion == "islam") origin = CultureOrigin.ThaiMuslim;
            else if (interHub && rng.NextDouble() < 0.018) origin = CultureOrigin.LukKhrueng;
            else if ((urban && rng.NextDouble() < 0.24) || rng.NextDouble() < 0.10) origin = CultureOrigin.ThaiChinese;
            else if (c.province != "bangkok" && !urban && rng.NextDouble() < 0.45) origin = CultureOrigin.RuralRegional;
            else origin = CultureOrigin.ThaiGeneral;

            // ชื่อ-นามสกุล-ชื่อเล่นแบบไทยแท้และสมวัย ม.1 (คนไทยไม่มีชื่อกลางแบบฝรั่ง · กันชื่อเล่นพ้องชื่อจริง)
            bool richFamily = rng.NextDouble() < (origin == CultureOrigin.ThaiChinese ? RandomNames.RichSurnameChance * 2.5 : RandomNames.RichSurnameChance);
            bool fem = PreferFemPresentation(c, rng);
            var first = PickAuthenticFirst(fem, origin, region, rng);
            var last = PickAuthenticLast(richFamily, origin, region, rng);
            var nick = PickAuthenticNick(fem, first.th, origin, region, rng);
            c.firstName = thaiNames ? first.th : first.roman;
            c.middleName = "";
            c.lastName = thaiNames ? last.th : last.roman;
            c.nickname = thaiNames ? nick.th : nick.roman;

            double[] tierWeights = origin == CultureOrigin.ThaiChinese ? new[] { 0.04, 0.18, 0.38, 0.28, 0.12 }
                : origin == CultureOrigin.RuralRegional ? new[] { 0.22, 0.38, 0.28, 0.10, 0.02 }
                : new[] { 0.14, 0.30, 0.34, 0.17, 0.05 };
            int targetTier = richFamily ? 5 : WeightedIndex(tierWeights, rng) + 1;
            RandomizeFamily(c, region, origin, targetTier, richFamily, rng);
            return origin;
        }

        static string PickReligion(string province, string region, Random rng)
        {
            if (CreationMatch.MuslimMajorityProvinces.Contains(province))
            {
                double r = rng.NextDouble();
                if (r < 0.78) return "islam";
                if (r < 0.98) return "buddhism";
                return Pick(new[] { "christianity", "none" }, rng);
            }
            if (region == "south")
            {
                double r = rng.NextDouble();
                if (r < 0.22) return "islam";
                if (r < 0.97) return "buddhism";
                if (r < 0.99) return "christianity";
                return "none";
            }
            double roll = rng.NextDouble();
            if (roll < 0.90) return "buddhism";
            if (roll < 0.935) return "christianity";
            if (roll < 0.965) return "islam";
            if (roll < 0.990) return "none";
            if (roll < 0.996) return Pick(new[] { "hinduism", "sikhism" }, rng);
            return Pick(C.OtherReligions.Concat(new[] { "bacon" }).ToList(), rng);
        }

        static void RandomizeFamily(CharacterData c, string region, CultureOrigin origin, int targetTier, bool richFamily, Random rng)
        {
            c.family.Clear();
            bool urban = c.province == "bangkok" || region == "central" || region == "east";
            foreach (var m in C.FamilyMembers)
            {
                double chance = m == "father" ? 0.85 : m == "mother" ? 0.90 : 0.30;
                if (rng.NextDouble() >= chance) continue;
                if (m == "sister" && rng.NextDouble() < 0.68)
                {
                    c.family.Add(new FamilyMember { member = m, job = "student", income = 0 });
                    continue;
                }
                var job = WeightedPick(C.Jobs, j =>
                {
                    if (j.id == "student") return m == "sister" ? 1.0 : 0.0;
                    if (richFamily && j.income < 4) return 0.0;
                    double w = j.income == 0 ? (m == "mother" && j.id == "homemaker" ? 1.4 : targetTier == 1 ? 0.7 : 0.08)
                        : Math.Max(0.15, 4.0 / (1.0 + Math.Abs(j.income - targetTier) * 1.6));
                    if (j.id == "farmer" && (region == "northeast" || region == "north" || origin == CultureOrigin.RuralRegional)) w *= 3.2;
                    if (j.id == "fisher" && (region == "south" || region == "east")) w *= 2.6;
                    if (j.id == "factory_worker" && (region == "central" || region == "east")) w *= 2.2;
                    if (j.id == "merchant" || j.id == "shop_owner" || j.id == "civil_servant" || j.id == "teacher") w *= 1.4;
                    if (origin == CultureOrigin.ThaiChinese && (j.id == "merchant" || j.id == "shop_owner" || j.id == "business_owner" || j.id == "accountant" || j.id == "pharmacist")) w *= 2.8;
                    if ((j.id == "office_worker" || j.id == "programmer" || j.id == "designer" || j.id == "bank_staff" || j.id == "architect") && urban) w *= 1.9;
                    if ((j.id == "hotel_staff" || j.id == "tour_guide") && (region == "south" || region == "north" || c.province == "bangkok")) w *= 1.5;
                    return w;
                }, rng);
                c.family.Add(new FamilyMember { member = m, job = job.id, income = richFamily && job.income > 0 ? 5 : job.income });
            }
            if (c.family.Count == 0)
            {
                var fallback = targetTier >= 4 ? ("business_owner", 4) : ("merchant", 2);
                c.family.Add(new FamilyMember { member = "relative", job = fallback.Item1, income = richFamily ? 5 : fallback.Item2 });
            }
            if (richFamily && !c.family.Any(m => C.JobIncome(m.job) > 0 && m.income > 0))
                c.family.Add(new FamilyMember { member = "father", job = "business_owner", income = 5 });
        }

        static void PickBirthDateForZodiac(CharacterData c, string zodiac, Random rng)
        {
            int[] daysInMonth = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
            var valid = new List<(int d, int m)>();
            for (int m = 1; m <= 12; m++)
                for (int d = 1; d <= daysInMonth[m - 1]; d++)
                    if (ZodiacOf(d, m) == zodiac) valid.Add((d, m));
            if (valid.Count == 0) return;
            var picked = Pick(valid, rng);
            c.birthDay = picked.d;
            c.birthMonth = picked.m;
        }

        static void RandomizeTraits(CharacterData c, Archetype arch, Random rng)
        {
            int guide = rng.Next(3);
            if (guide == 0)
            {
                string z = Pick(C.Zodiac, rng);
                ApplyGuidance(c, "zodiac", z);
                PickBirthDateForZodiac(c, z, rng);
            }
            else if (guide == 1)
            {
                string mbti = arch != null && rng.NextDouble() < 0.70 ? Pick(arch.preferMbti, rng) : Pick(C.Mbti, rng);
                ApplyGuidance(c, "mbti", mbti);
            }
            else
            {
                ApplyGuidance(c, "blood", Pick(C.BloodTypes, rng));
            }

            c.traits.Clear();
            // ปักหมุดนิสัยเด่นจาก Archetype 1–2 อย่างก่อน แล้วเติมส่วนที่เหลือด้วย PickTrait เพื่อความกลมกลืน
            if (arch != null && rng.NextDouble() < 0.80)
            {
                string firstCore = Pick(arch.coreTraits, rng);
                c.traits.Add(firstCore);
                if (rng.NextDouble() < 0.45)
                {
                    string secondCore = Pick(arch.coreTraits, rng);
                    if (!c.traits.Contains(secondCore) && OppositeOf(secondCore, c.traits) == null)
                        c.traits.Add(secondCore);
                }
            }

            int want = rng.Next(3, 6);
            while (c.traits.Count < want)
            {
                string t = CreationMatch.PickTrait(c, rng);
                if (t == null) break;
                c.traits.Add(t);
            }
            AutoTastes(c, rng, null);
        }

        static void RandomizeLooks(CharacterData c, CultureOrigin origin, Archetype arch, Random rng)
        {
            float F() => (float)rng.NextDouble();
            bool Has(string t) => c.traits.Contains(t);
            bool AnyTrait(params string[] list) => list.Any(Has);

            bool fem = PreferFemPresentation(c, rng);
            bool masc = !fem;
            string region = RegionOf(c.province);
            int wealth = Wealth(c);
            bool outdoorFamily = c.family.Any(m => m.job == "farmer" || m.job == "fisher" || m.job == "construction" || m.job == "laborer" || m.job == "rider");
            bool stylish = AnyTrait("fashionista", "show_off", "good_looking") || arch?.id == "trendy";
            bool sporty = AnyTrait("sporty", "health_nut", "hyper") || arch?.id == "jock" || c.family.Any(m => m.job == "athlete");
            bool foodie = AnyTrait("foodie", "home_cook", "sleepyhead", "lazy", "homebody");
            bool bright = AnyTrait("cheerful", "optimist", "good_mood", "funny", "sociable", "talkative", "hyper");
            bool reserved = AnyTrait("quiet", "cold", "serious", "anxious", "pessimist", "grumpy", "loner", "shy");

            int pickBuild = -1;
            var partById = C.Parts.ToDictionary(p => p.id);
            string[] order = { "skin", "build", "height", "face", "eyes", "brows", "nose", "mouth", "marks" };
            foreach (var pid in order)
            {
                if (!partById.TryGetValue(pid, out var part)) continue;
                double[] w = { 1.0, 1.0, 1.0 };
                switch (pid)
                {
                    case "skin":
                        w = origin == CultureOrigin.ThaiChinese ? new[] { 0.52, 0.44, 0.04 }
                          : origin == CultureOrigin.LukKhrueng ? new[] { 0.48, 0.44, 0.08 }
                          : origin == CultureOrigin.RuralRegional ? new[] { 0.10, 0.56, 0.34 }
                          : region == "south" ? new[] { 0.12, 0.58, 0.30 }
                          : (region == "north" || wealth >= 4) ? new[] { 0.30, 0.60, 0.10 }
                          : new[] { 0.20, 0.64, 0.16 };
                        if (outdoorFamily || sporty || Has("nature_lover")) { w[0] *= 0.6; w[1] *= 1.1; w[2] *= 1.7; }
                        if (AnyTrait("homebody", "gamer", "bookworm", "nerd")) { w[0] *= 1.4; w[1] *= 1.1; w[2] *= 0.65; }
                        break;
                    case "build":
                        w = masc ? new[] { 0.30, 0.48, 0.22 } : fem ? new[] { 0.46, 0.38, 0.16 } : new[] { 0.36, 0.44, 0.20 };
                        if (sporty) { w[1] *= 2.5; w[2] *= 0.25; }
                        if (foodie) { w[0] *= 0.7; w[2] *= 1.85; }
                        if (AnyTrait("anxious", "overthinker")) { w[0] *= 1.45; w[2] *= 0.7; }
                        break;
                    case "height":
                        w = masc ? new[] { 0.20, 0.48, 0.32 } : fem ? new[] { 0.42, 0.46, 0.12 } : new[] { 0.30, 0.50, 0.20 };
                        if (sporty || AnyTrait("leader", "confident")) { w[0] *= 0.6; w[2] *= 1.7; }
                        if (AnyTrait("shy", "timid")) { w[0] *= 1.35; w[2] *= 0.75; }
                        break;
                    case "face":
                        w = masc ? new[] { 0.22, 0.42, 0.36 } : fem ? new[] { 0.36, 0.52, 0.12 } : new[] { 0.30, 0.48, 0.22 };
                        if (pickBuild == 2) { w[0] *= 2.0; w[2] *= 0.5; }
                        else if (pickBuild == 0) { w[1] *= 1.5; }
                        break;
                    case "eyes":
                        w = (fem || stylish || AnyTrait("kind", "cheerful")) ? new[] { 0.44, 0.16, 0.40 }
                          : (masc || AnyTrait("serious", "calm", "cold", "nerd")) ? new[] { 0.26, 0.48, 0.26 }
                          : new[] { 0.34, 0.34, 0.32 };
                        if (AnyTrait("sly", "quick_witted")) w[1] *= 1.65;
                        break;
                    case "brows":
                        w = (masc || AnyTrait("leader", "brave", "hot_headed")) ? new[] { 0.58, 0.16, 0.26 }
                          : fem ? new[] { 0.16, 0.46, 0.38 }
                          : new[] { 0.34, 0.33, 0.33 };
                        if (stylish || wealth >= 4 || AnyTrait("confident")) w[2] *= 1.5;
                        break;
                    case "nose":
                        w = origin == CultureOrigin.LukKhrueng ? new[] { 0.20, 0.65, 0.15 }
                          : (fem || stylish) ? new[] { 0.46, 0.36, 0.18 }
                          : new[] { 0.28, 0.36, 0.36 };
                        break;
                    case "mouth":
                        w = bright && !reserved ? new[] { 0.50, 0.10, 0.40 }
                          : reserved && !bright ? new[] { 0.18, 0.72, 0.10 }
                          : new[] { 0.45, 0.35, 0.20 };
                        break;
                    case "marks":
                        // ฐานะดี/สายแฟชั่นดูแลผิวมาก · เด็กไทยแทบไม่มีกระเต็มหน้า (freckled ~2-3%)
                        w = (fem || stylish || AnyTrait("shy", "cheerful")) ? new[] { wealth >= 4 ? 0.55 : 0.64, wealth >= 4 ? 0.43 : 0.33, 0.02 }
                          : masc ? new[] { 0.87, 0.10, 0.03 }
                          : new[] { 0.72, 0.25, 0.03 };
                        break;
                }
                int preset = WeightedIndex(w, rng);
                if (pid == "build") pickBuild = preset;
                c.looks.ApplyPreset(part, preset);
                foreach (var s in part.sliders) c.looks.Set(s, c.looks.Get(s) + (F() - 0.5f) * 0.20f);
                if (pid == "skin")
                {
                    float tone = c.looks.Get("skinTone");
                    if (preset == 0) tone = 0.24f + F() * 0.11f;
                    else if (preset == 1) tone = 0.38f + F() * 0.16f;
                    else tone = 0.58f + F() * 0.16f;
                    c.looks.Set("skinTone", tone);
                    c.looks.Set("skinWarm", origin == CultureOrigin.LukKhrueng ? 0.46f + F() * 0.14f : 0.54f + (F() - 0.35f) * 0.16f);
                }
                if (pid == "marks" && rng.NextDouble() < 0.82) c.looks.Set("mole", 0f);
                if (pid == "mouth" && masc && !stylish) c.looks.Set("lips", Math.Min(c.looks.Get("lips"), 0.24f));
            }

            // สีตา: เด็กไทย ~97% ตาเข้ม · ลูกครึ่งมีโอกาสตาสีน้ำตาลอ่อน/เฮเซล/เขียว-ฟ้ามากขึ้น
            bool expressive = AnyTrait("rule_breaker", "fashionista", "artsy") && !Has("rule_follower");
            if (origin == CultureOrigin.LukKhrueng && rng.NextDouble() < 0.45)
                c.eyeColor = Pick(new[] { "brown", "hazel", "green", "blue", "gray" }, rng);
            else if (expressive && rng.NextDouble() < 0.09)
                c.eyeColor = rng.NextDouble() < 0.25 ? Pick(new[] { "purple", "red", "gold" }, rng) : Pick(new[] { "hazel", "green", "gray", "blue" }, rng);
            else if (rng.NextDouble() < 0.97)
                c.eyeColor = WeightedPick(new[] { "black", "dark_brown", "brown" }, id => id == "black" ? 5.0 : id == "dark_brown" ? 3.8 : 1.2, rng);
            else
                c.eyeColor = "hazel";

            // สีปาก: เด็กชายเน้นสีธรรมชาติ · เด็กหญิงเน้นชมพูอ่อน/ธรรมชาติ/นู้ด
            if (masc && !stylish)
                c.lipColor = rng.NextDouble() < 0.94 ? "natural" : "nude";
            else if (expressive && rng.NextDouble() < 0.08)
                c.lipColor = Pick(new[] { "red", "berry" }, rng);
            else
                c.lipColor = Pick(new[] { "natural", "natural", "natural", "pink", "coral", "nude" }, rng);
        }

        static void RandomizeOutfit(CharacterData c, CultureOrigin origin, Archetype arch, Random rng)
        {
            float F() => (float)rng.NextDouble();
            bool ruleBreaker = c.traits.Contains("rule_breaker");
            bool ruleFollower = c.traits.Contains("rule_follower");
            bool stylish = c.traits.Contains("fashionista") || c.traits.Contains("show_off") || c.traits.Contains("social_media") || c.traits.Contains("good_looking") || arch?.id == "trendy";
            bool allowBreak = ruleBreaker && rng.NextDouble() < 0.25;
            int wealth = Wealth(c);

            bool fem = PreferFemPresentation(c, rng);
            string hairGroup = fem ? "female" : "male";
            var hairPool = C.HairFor(hairGroup).ToList();
            if (hairGroup == "male")
            {
                var thaiBoys = new HashSet<string> { "buzz", "crew", "side_part", "french_crop", "ivy_league", "caesar", "side_fringe" };
                hairPool = hairPool.SelectMany(id => Enumerable.Repeat(id, thaiBoys.Contains(id) ? (stylish || ruleBreaker ? 2 : 5) : 1)).ToList();
            }
            else
            {
                var thaiGirls = new HashSet<string> { "earbob", "bangs_bob", "ponytail", "braids", "bun" };
                hairPool = hairPool.SelectMany(id => Enumerable.Repeat(id, thaiGirls.Contains(id) ? 4 : 1)).ToList();
            }

            c.hair = CreationMatch.PickItem(c, "hair", hairPool,
                id => C.HairStyles.Any(s => s.id == id && s.breaksRule), rng, 1, 1, 1, allowBreak);
            foreach (var s in C.HairSliders[c.hair])
            {
                float v = 0.5f + (F() - 0.5f) * 0.50f;
                if (s == "length" && !allowBreak && C.HairLengthLimit.TryGetValue(c.hair, out float lim))
                    v = Math.Min(v, lim);
                c.SetHairTune(s, v);
            }

            Func<string, bool> Breaks(string slot) => id =>
                C.AccessorySlots.Any(a => a.slot == slot && a.items.Any(i => i.id == id && i.breaksRule));
            string Item(string slot, double strong, double mild, double plain) =>
                CreationMatch.PickItem(c, slot, C.AccessorySlots.First(a => a.slot == slot).items.Select(i => i.id),
                    Breaks(slot), rng, strong, mild, plain, allowBreak);

            double headStrong = c.religion == "sikhism" ? 0.90 : c.religion == "islam" ? (fem ? 0.86 : 0.35) : (wealth >= 4 && stylish ? 0.72 : 0.55);
            c.head = Item("head", headStrong, stylish ? 0.38 : 0.16, 0);
            c.glasses = Item("glasses", arch?.id == "scholar" ? 0.70 : 0.56, 0.28, 0.15);
            double neckMult = wealth <= 2 && c.religion != "buddhism" ? 0.5 : 1.0;
            c.neck = Item("neck", (c.traits.Contains("superstitious") ? 0.50 : 0.28) * neckMult, 0.10 * neckMult, 0);
            double earsStrong = fem || stylish ? (wealth <= 1 ? 0.20 : wealth >= 4 ? 0.62 : 0.45) : 0.06;
            c.ears = Item("ears", earsStrong, fem || stylish ? 0.22 : 0.03, 0);
            c.shirt = CreationMatch.PickItem(c, "shirt", c.UniformOptions, _ => false, rng, 1, 1, 1);

            c.sweater = "none";

            // สีผม: เด็กไทย ~96% ผมดำ/น้ำตาลเข้ม · ลูกครึ่งมีโอกาสผมน้ำตาลอ่อนขึ้น
            bool coverHead = c.head == "hijab" || c.head == "patka";
            if (!ruleFollower && !coverHead && (ruleBreaker || stylish || c.traits.Contains("artsy")) && rng.NextDouble() < 0.14)
                c.hairColor = rng.NextDouble() < 0.5 ? C.HairColors[3].hex : Pick(C.HairColors, rng).hex;
            else if (origin == CultureOrigin.LukKhrueng && rng.NextDouble() < 0.40)
                c.hairColor = Pick(new[] { "dark_brown", C.HairColors[3].hex, C.HairColors[4].hex }, rng);
            else
                c.hairColor = WeightedPick(C.HairPresetColors, id => id == "black" ? 7.0 : id == "dark_brown" ? 2.5 : 0.5, rng);

            // สี + ขนาด (itemColors & itemTune): เชื่อมโยงกับฐานะและบุคลิกของตัวละคร
            c.itemColors = new StringMap();
            c.itemTune = new Looks();
            var colorView = CreationMatch.For(c, "itemcolor");
            void TuneAccessory(string slot, string itemId)
            {
                if (string.IsNullOrEmpty(itemId) || itemId == "none") return;
                if (C.SlotPalette.TryGetValue(slot, out var pal))
                {
                    string def = C.ItemDefaultColor(slot, itemId);
                    string chosen = WeightedPick(pal, col =>
                    {
                        double w = col == def ? 4.0 : 1.0;
                        int sc = colorView.Score(col);
                        if (sc > 0) w *= 2.2;
                        else if (sc < 0) w *= 0.3;
                        return w;
                    }, rng);
                    c.SetItemColor(slot, itemId, chosen);
                }

                float size = 0.5f + (F() - 0.5f) * 0.14f;
                if (slot == "glasses") size = arch?.id == "scholar" ? 0.54f + F() * 0.12f : 0.46f + F() * 0.12f;
                else if (slot == "head" && (itemId == "headband" || itemId == "hairclip") && stylish) size = 0.55f + F() * 0.14f;
                else if (slot == "ears" && itemId == "studs" && wealth <= 2) size = 0.40f + F() * 0.10f;
                c.SetItemSize(slot, itemId, Math.Max(0.25f, Math.Min(0.80f, size)));
            }
            TuneAccessory("head", c.head);
            TuneAccessory("glasses", c.glasses);
            TuneAccessory("neck", c.neck);
            TuneAccessory("ears", c.ears);
        }

        static void RandomizeIdeology(CharacterData c, Archetype arch, Random rng)
        {
            var groupView = CreationMatch.For(c, "group");
            var groupWeights = new double[C.Groups.Length];
            for (int i = 0; i < C.Groups.Length; i++)
            {
                string g = C.Groups[i];
                int sc = groupView.Score(g);
                double w = g == "ordinary" ? 1.8 : 0.6;
                if (sc > 0) w += sc * 2.2;
                if (arch != null && g == arch.preferGroup) w += 2.5;
                if (g == "troll" && c.traits.Contains("rule_follower")) w *= 0.2;
                if (g == "nerd" && c.traits.Contains("lazy")) w *= 0.35;
                groupWeights[i] = w;
            }
            c.groupPoints = new int[C.Groups.Length];
            for (int i = 0; i < C.GroupPoints; i++) c.groupPoints[WeightedIndex(groupWeights, rng)]++;

            var issueView = CreationMatch.For(c, "issue");
            var issueWeights = new double[C.Issues.Length];
            for (int i = 0; i < C.Issues.Length; i++)
            {
                string iss = C.Issues[i];
                int sc = issueView.Score(iss);
                double w = 1.0 + Math.Max(0, sc) * 1.8;
                if (arch != null && iss == arch.preferIssue) w += 2.0;
                issueWeights[i] = w;
            }
            c.issuePoints = Enumerable.Repeat(C.IssueMin, C.Issues.Length).ToArray();
            int remaining = C.IssuePoints - C.Issues.Length;
            int guard = 0;
            while (remaining > 0 && guard++ < 100)
            {
                int k = WeightedIndex(issueWeights, rng);
                if (c.issuePoints[k] < C.IssueMax) { c.issuePoints[k]++; remaining--; }
            }

            // คำนวณแนวโน้ม 3 แกนจากนิสัย เพศทางเลือก และฐานะ เพื่อตอบแบบสอบถามให้สอดคล้องกัน
            float lib = 0f, act = 0f, eq = 0f;
            foreach (var t in c.traits)
            {
                if (t == "rule_breaker" || t == "idealist" || t == "artsy" || t == "impulsive") lib += 0.55f;
                if (t == "rule_follower" || t == "planner" || t == "serious" || t == "meticulous") lib -= 0.55f;
                if (t == "sporty" || t == "hyper" || t == "artsy" || t == "music_lover" || t == "volunteer") act += 0.55f;
                if (t == "nerd" || t == "diligent" || t == "bookworm" || t == "theorist") act -= 0.55f;
                if (t == "volunteer" || t == "fair" || t == "kind" || t == "idealist" || t == "selfless") eq += 0.55f;
                if (t == "clannish" || t == "selfish" || t == "show_off" || t == "competitive") eq -= 0.45f;
            }
            if (c.IsLgbtq) { lib += 0.35f; eq += 0.45f; }
            if (Wealth(c) >= 4 && c.traits.Contains("big_spender")) eq -= 0.4f;

            for (int i = 0; i < C.QuizCount; i++)
            {
                if (i == C.QuizCount - 1) { c.quiz[i] = 0; continue; }
                float dot = QuizWeights[i][0] * lib + QuizWeights[i][1] * act + QuizWeights[i][2] * eq;
                double pAgree = 1.0 / (1.0 + Math.Exp(-dot * 1.4));
                c.quiz[i] = rng.NextDouble() < pAgree ? 1 : -1;
            }
            ComputeIdeology(c);
        }

        /// <summary>ให้ระบบเลือกของชอบและไม่ชอบ: ทุกหมวด (category = null) หรือหมวดเดียว</summary>
        public static void AutoTastes(CharacterData c, Random rng, string category)
        {
            if (!C.TasteOptionsEnabled) return;
            foreach (var cat in C.LikeCategories)
            {
                if (category != null && cat != category) continue;
                var t = c.Taste(cat);
                t.likes.Clear();
                t.dislikes.Clear();
                var items = C.ItemsOf(cat).OrderBy(_ => rng.Next()).ToList();
                var likeView = CreationMatch.For(c, "like." + cat);
                foreach (var id in items.OrderByDescending(id => TasteScore(likeView, id) ?? -99).Take(C.MaxLikes))
                    if (TasteScore(likeView, id) != null) t.likes.Add(id);
                var dislikeView = CreationMatch.For(c, "dislike." + cat);
                foreach (var id in items.Where(id => !t.likes.Contains(id))
                             .OrderByDescending(id => TasteScore(dislikeView, id) ?? -99).Take(C.MaxLikes))
                    t.dislikes.Add(id);
            }
        }

        public static string DefaultPronoun(CharacterData c)
        {
            // ข้ามเพศใช้สรรพนามตามเพศที่เป็น · เพศสภาพอื่นใช้ "เรา" · รสนิยมทางเพศไม่เปลี่ยนสรรพนาม ใช้ตามเพศกำเนิด
            if (c.lgbtq == "trans_man") return "he";
            if (c.lgbtq == "trans_woman") return "she";
            if (C.LgbtqInfo.TryGetValue(c.lgbtq ?? "", out var info) && info.kind == "identity") return "they";
            if (c.gender == "male") return "he";
            if (c.gender == "female") return "she";
            return "they";
        }
    }

    /// <summary>ชื่อสำหรับปุ่มสุ่ม: ตัวเขียนไทย และตัวอักษรโรมันสำหรับภาษาอื่น</summary>
    public static class RandomNames
    {
        // Optional English-language middle names; Thai-language randomization leaves this blank.
        // ชุดหลัก 12/12/12/8/8 + ชุดขยายใน RandomNamesData รวมกันที่ท้ายคลาส · โอกาสสุ่มนามสกุลดัง (มาพร้อมฐานะรวย) 1%
        public const double RichSurnameChance = 0.01;

        static readonly string[] MiddleCore =
        {
            "Alex", "Andrew", "Anna", "Benjamin", "Charles", "David", "Elizabeth", "Grace", "James", "Jane",
            "John", "Joseph", "Kate", "Lee", "Marie", "Michael", "Rose", "Ryan", "Thomas", "William"
        };
        static readonly (string th, string roman)[] MaleFirstCore =
        {
            ("ภูมิ","Phum"),("ธนกร","Thanakorn"),("ปกรณ์","Pakorn"),("ณัฐวุฒิ","Nattawut"),("กิตติพัฒน์","Kittiphat"),("วรเมธ","Woramet"),
            ("ภาคิน","Phakin"),("ธีรภัทร","Theerapat"),("พีรพล","Peerapon"),("ศุภกร","Suppakorn"),("ชยพล","Chayapon"),("อนุชา","Anucha"),
        };
        static readonly (string th, string roman)[] FemaleFirstCore =
        {
            ("มะปราง","Maprang"),("ปวีณา","Paweena"),("ณิชา","Nicha"),("กมลชนก","Kamonchanok"),("พิมพ์ชนก","Pimchanok"),("ธิดารัตน์","Thidarat"),
            ("ศิริพร","Siriporn"),("วรัญญา","Waranya"),("ชนิดา","Chanida"),("อรอุมา","Onuma"),("ภัทรา","Pattra"),("นภัสสร","Napatsorn"),
        };
        static readonly (string th, string roman)[] LastCore =
        {
            ("ศรีสวัสดิ์","Srisawat"),("วงศ์สุวรรณ","Wongsuwan"),("แก้วมณี","Kaewmanee"),("ทองดี","Thongdee"),("บุญมา","Boonma"),
            ("จันทร์เพ็ญ","Chanpen"),("สุขสวัสดิ์","Suksawat"),("พรหมวงศ์","Promwong"),("รัตนพันธ์","Rattanaphan"),("เจริญผล","Charoenphon"),
            ("ใจดี","Jaidee"),("มั่นคง","Mankong"),
        };
        static readonly (string th, string roman)[] MaleNickCore =
            { ("ต้นข้าว","Tonkhao"),("บอส","Boss"),("ภูมิ","Phum"),("เจได","Jedi"),("ไผ่","Phai"),("กัปตัน","Captain"),("ปืน","Puen"),("ตูน","Toon") };
        static readonly (string th, string roman)[] FemaleNickCore =
            { ("มะปราง","Maprang"),("แพรว","Praew"),("ใบเตย","Baitoey"),("มายด์","Mind"),("ฟ้า","Fah"),("น้ำหวาน","Namwan"),("ปุยฝ้าย","Puifai"),("เฟิร์น","Fern") };

        // ชุดชื่อไทยมุสลิม (ใช้ร่วมกับชื่อชุดหลักเมื่อสุ่มได้ศาสนาอิสลาม โดยเฉพาะภาคใต้)
        public static readonly (string th, string roman)[] MuslimMaleFirst =
        {
            ("อับดุลลาห์","Abdullah"),("อิบรอฮีม","Ibrahim"),("มูฮัมหมัด","Muhammad"),("ยูซุฟ","Yusuf"),("อัซฮาร์","Azhar"),
            ("อิลฮัม","Ilham"),("ฮากีม","Hakim"),("ฟาริส","Faris"),("ซูลกิฟลี","Zulkifli"),("อานัส","Anas"),
            ("รุสลัน","Ruslan"),("อิมรอน","Imron"),
        };
        public static readonly (string th, string roman)[] MuslimFemaleFirst =
        {
            ("ฟาฏิมะฮ์","Fatimah"),("อาอีชะฮ์","Aishah"),("นูรฮาฟีซะห์","Nurhafizah"),("ซัลมา","Salma"),("ยัสมิน","Yasmin"),
            ("รอยฮาน","Raihan"),("อามีนะฮ์","Aminah"),("นัจวา","Najwa"),("โซเฟีย","Sofiah"),("ฮาน่า","Hana"),
            ("ซารีนา","Zarina"),("ฟารีดา","Farida"),
        };
        public static readonly (string th, string roman)[] MuslimMaleNick =
            { ("มิน","Min"),("ฟี","Fee"),("ฮา","Ha"),("อัซ","Az"),("รีส","Ris"),("รอน","Ron"),("ยู","Yu"),("บัง","Bang") };
        public static readonly (string th, string roman)[] MuslimFemaleNick =
            { ("ฟา","Fa"),("นูร์","Nur"),("ฮาน่า","Hana"),("ซัล","Sal"),("มิน","Min"),("นา","Na"),("ดา","Da"),("มีน","Meen") };
        public static readonly (string th, string roman)[] MuslimLast =
        {
            ("สะมะแอ","Sama-ae"),("หะยีมะ","Hayima"),("ดอเลาะ","Doloh"),("มะแซ","Masae"),("อาแว","Awae"),
            ("กาเดร์","Kader"),("ยูโซะ","Yuso"),("มะซอ","Maso"),("เจะมุ","Chemu"),("มานะวงศ์","Manawong"),
            ("บินอุสมาน","Bin-Usman"),("มูซอ","Muso"),
        };

        // ชุดที่เกมใช้สุ่มจริง = ชุดหลัก + ชุดขยาย
        public static readonly string[] Middle = MiddleCore.Concat(RandomNamesData.Middle).ToArray();
        public static readonly (string th, string roman)[] MaleFirst = MaleFirstCore.Concat(RandomNamesData.MaleFirst).ToArray();
        public static readonly (string th, string roman)[] FemaleFirst = FemaleFirstCore.Concat(RandomNamesData.FemaleFirst).ToArray();
        public static readonly (string th, string roman)[] Last = LastCore.Concat(RandomNamesData.Last).ToArray();
        public static readonly (string th, string roman)[] MaleNick = MaleNickCore.Concat(RandomNamesData.MaleNick).ToArray();
        public static readonly (string th, string roman)[] FemaleNick = FemaleNickCore.Concat(RandomNamesData.FemaleNick).ToArray();
        public static readonly (string th, string roman)[] RichLast = RandomNamesData.RichLast;
    }
}
