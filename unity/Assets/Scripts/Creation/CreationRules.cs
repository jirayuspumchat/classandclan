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
            C.HairLengthLimit.TryGetValue(c.hair, out float lim) && c.HairTune("length") > lim;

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
            if (C.HairStyles.Any(h => h.id == c.hair && h.breaksRule)) yield return "hair";
            if (HairTooLong(c)) yield return "hairLength";
            if (HairColorBreaks(c.hairColor)) yield return "hairColor";
            if (EyeColorBreaks(c.eyeColor)) yield return "eyeColor";
            if (C.LipColors.Any(l => l.id == c.lipColor && l.breaksRule) && c.looks.Get("lips") > C.LipRuleMin) yield return "lipColor";
            if (c.ears == "hoops") yield return "ears";
            if (c.sweater == "hoodie") yield return "sweater";
        }

        // ---------- สุ่ม ----------

        public static void Randomize(CharacterData c, Random rng, int tab, bool thaiNames)
        {
            T Pick<T>(IList<T> list) => list[rng.Next(list.Count)];
            float F() => (float)rng.NextDouble();

            if (tab < 0 || tab == 0)
            {
                string oldGender = c.gender, oldLgbtq = c.lgbtq;
                c.gender = rng.Next(2) == 0 ? "male" : "female";
                c.lgbtq = rng.NextDouble() < 0.12 ? Pick(C.LgbtqFor(c.gender).ToList()) : "";
                c.pronoun = DefaultPronoun(c);
                CreationMatch.UniformFollowsGender(c, oldGender, oldLgbtq);
                bool fem = CreationMatch.Look(c) == "fem";
                var first = fem ? RandomNames.FemaleFirst : RandomNames.MaleFirst;
                var pick = Pick(first);
                c.firstName = thaiNames ? pick.th : pick.roman;
                c.middleName = thaiNames ? "" : Pick(RandomNames.Middle);
                // นามสกุลดัง 1% มาพร้อมครอบครัวฐานะรวย (รายได้ผู้หาเงินทุกคนเป็นระดับ 5 ด้านล่าง)
                bool richFamily = rng.NextDouble() < RandomNames.RichSurnameChance;
                var last = Pick(richFamily ? RandomNames.RichLast : RandomNames.Last);
                c.lastName = thaiNames ? last.th : last.roman;
                var nick = Pick(fem ? RandomNames.FemaleNick : RandomNames.MaleNick);
                c.nickname = thaiNames ? nick.th : nick.roman;
                c.province = Pick(C.Provinces).id;
                // เกิดในจังหวัดที่ชาวมุสลิมเป็นส่วนใหญ่ โอกาสนับถืออิสลามสูงขึ้น (#259 · ตัวเลข 💡)
                if (CreationMatch.MuslimMajorityProvinces.Contains(c.province) && rng.NextDouble() < CreationMatch.MuslimMajorityChance)
                    c.religion = "islam";
                else c.religion = rng.NextDouble() < 0.75 ? "buddhism" : Pick(C.MainReligions.Concat(C.OtherReligions).ToList());
                c.family.Clear();
                foreach (var m in C.FamilyMembers)
                {
                    double chance = m == "father" ? 0.85 : m == "mother" ? 0.9 : 0.3;
                    if (rng.NextDouble() >= chance) continue;
                    var job = m == "sister" && rng.NextDouble() < 0.6 ? C.Jobs.First(j => j.id == "student") : Pick(C.Jobs.Take(47).ToList());
                    c.family.Add(new FamilyMember { member = m, job = job.id, income = job.income });
                }
                if (c.family.Count == 0) c.family.Add(new FamilyMember { member = "relative", job = "merchant", income = 2 });
                if (richFamily)
                {
                    foreach (var m in c.family) if (m.income > 0) m.income = 5;
                    if (!c.family.Any(m => C.JobIncome(m.job) > 0 && m.income > 0))
                        c.family.Add(new FamilyMember { member = "father", job = "office_worker", income = 5 });
                }
            }

            if (tab < 0 || tab == 1)
                foreach (var part in C.Parts)
                {
                    c.looks.ApplyPreset(part, rng.Next(3));
                    foreach (var s in part.sliders) c.looks.Set(s, c.looks.Get(s) + (F() - 0.5f) * 0.3f);
                    if (part.id == "marks" && rng.NextDouble() < 0.6) c.looks.Set("mole", 0f);
                }
            if (tab < 0 || tab == 1)
            {
                // ส่วนใหญ่ตาสีเข้มและปากสีธรรมชาติ สีแฟนซีนาน ๆ ครั้ง
                c.eyeColor = rng.NextDouble() < 0.85 ? Pick(new[] { "black", "dark_brown", "brown" }) : Pick(C.EyeColors).id;
                c.lipColor = rng.NextDouble() < 0.8 ? Pick(new[] { "natural", "pink", "nude" }) : Pick(C.LipColors).id;
            }

            // สุ่มทั้งตัว: นิสัยและของชอบก่อนการแต่งกาย เพราะการแต่งกายใช้นิสัยและของชอบเรียงของที่เข้ากัน
            // (นิสัยและของชอบไม่ได้ใช้การแต่งกายเลย จึงสลับลำดับได้โดยไม่ขัดกัน)
            if (tab < 0 || tab == 3)
            {
                int guide = rng.Next(3);
                ApplyGuidance(c, guide == 0 ? "zodiac" : guide == 1 ? "mbti" : "blood",
                    guide == 0 ? Pick(C.Zodiac) : guide == 1 ? Pick(C.Mbti) : Pick(C.BloodTypes));
                c.traits.Clear();
                // นิสัยจากตัวช่วย นิสัยที่ไปด้วยกัน และนิสัยที่เข้ากับครอบครัว ขึ้นบ่อยกว่า (CreationMatch.PickTrait)
                int want = rng.Next(3, 6);
                while (c.traits.Count < want)
                {
                    string t = CreationMatch.PickTrait(c, rng);
                    if (t == null) break;
                    c.traits.Add(t);
                }
                AutoTastes(c, rng, null);
            }

            if (tab < 0 || tab == 2)
            {
                // ทุกช่องสุ่มผ่านระบบจับคู่ตัวเลือก (#259): ไม่สุ่มของที่ขัดกับศาสนาหรือเพศ ไม่สุ่มของผิดระเบียบ
                // แล้วเลือกจากกลุ่มที่เข้ากับตัวละครมากที่สุด · โอกาสที่จะใส่ของแต่ละช่องเป็นข้อเสนอ 💡
                // ทรงผม: กลุ่มทรงผมตามกลุ่มการแต่งกาย (กลุ่มเปิดได้ทุกทรง)
                c.hair = CreationMatch.PickItem(c, "hair", C.HairStyles.Select(h => h.id),
                    id => C.HairStyles.Any(s => s.id == id && s.breaksRule), rng, 1, 1, 1);
                // ปรับทรงเล็กน้อยรอบค่ากลาง ความยาวไม่เกินระเบียบ
                foreach (var s in C.HairSliders[c.hair])
                {
                    float v = 0.5f + (F() - 0.5f) * 0.6f;
                    if (s == "length" && C.HairLengthLimit.TryGetValue(c.hair, out float lim)) v = Math.Min(v, lim);
                    c.SetHairTune(s, v);
                }
                // ส่วนใหญ่ 3 สีโทนดำ นาน ๆ ครั้งเป็นสีที่กำหนดเอง (เก็บเป็นรหัสสี)
                c.hairColor = rng.NextDouble() < 0.85 ? Pick(C.HairPresetColors) : Pick(C.HairColors).hex;

                // โอกาสที่จะใส่ (ของที่เข้ากันมาก · เข้ากันเล็กน้อย · ไม่มีอะไรโยง)
                Func<string, bool> Breaks(string slot) => id =>
                    C.AccessorySlots.Any(a => a.slot == slot && a.items.Any(i => i.id == id && i.breaksRule));
                string Item(string slot, double strong, double mild, double plain) =>
                    CreationMatch.PickItem(c, slot, C.AccessorySlots.First(a => a.slot == slot).items.Select(i => i.id),
                        Breaks(slot), rng, strong, mild, plain);
                c.head = Item("head", 0.9, 0.3, 0);
                c.glasses = Item("glasses", 0.6, 0.45, 0.3);
                c.neck = Item("neck", 0.35, 0.15, 0);
                c.ears = Item("ears", 0.5, 0.3, 0);
                c.shirt = CreationMatch.PickItem(c, "shirt", C.Shirts, _ => false, rng, 1, 1, 1);
                c.sweater = CreationMatch.PickItem(c, "sweater", C.Sweaters.Select(w => w.id),
                    id => C.Sweaters.Any(w => w.id == id && w.breaksRule), rng, 0.5, 0.4, 0.3);
            }

            if (tab < 0 || tab == 4)
            {
                c.groupPoints = new int[C.Groups.Length];
                for (int i = 0; i < C.GroupPoints; i++) c.groupPoints[rng.Next(C.Groups.Length)]++;
                c.issuePoints = Enumerable.Repeat(C.IssueMin, C.Issues.Length).ToArray();
                for (int i = 0; i < C.IssuePoints - C.Issues.Length; i++)
                {
                    int k = rng.Next(C.Issues.Length);
                    if (c.issuePoints[k] < C.IssueMax) c.issuePoints[k]++;
                }
                for (int i = 0; i < C.QuizCount; i++) c.quiz[i] = i == C.QuizCount - 1 ? 0 : (rng.Next(2) == 0 ? 1 : -1);
                ComputeIdeology(c);
            }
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
