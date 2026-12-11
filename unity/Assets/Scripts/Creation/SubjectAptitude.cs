using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// อัลกอริทึมคำนวณความถนัดทางวิชาตั้งต้น (0–3 วิชา) จากข้อมูลหน้าสร้างตัวละคร
    /// ประเมินอย่างมีเหตุผลจาก 3 แกนหลัก:
    /// 1) การเข้าถึงและสภาพแวดล้อมในครอบครัว (Exposure: อาชีพสมาชิกในบ้าน)
    /// 2) ความเข้าใจและโครงสร้างการคิด (Cognitive Fit: นิสัย 100 แบบ + บุคลิกภาพ 16 แบบ)
    /// 3) ความสนใจและอัตลักษณ์ (Intrinsic Interest: ของชอบ/ไม่ชอบ + แต้มกลุ่มนักเรียน + ประเด็นที่สนใจ)
    /// เคารพกฎเหล็ก: เพศ ศาสนา และรูปลักษณ์ไม่มีโทษทางตัวเลข
    /// </summary>
    public static class SubjectAptitude
    {
        public static readonly string[] SubjectIds =
        {
            "thai", "math", "science", "social", "english", "health", "arts", "career"
        };

        public const int MaxInitialStrong = 3;
        public const int MaxInitialWeak = 2;
        public const int StrongThreshold = 46;
        public const int FallbackStrongThreshold = 34;

        public sealed class InitialResult
        {
            public int[] Scores;         // คะแนนดิบ 0–100 รายวิชา
            public int[] Tiers;          // -1 ขัดทาง · 0 ปกติ · 1 ถนัดตั้งต้น
            public string[] ReasonKeys;  // เหตุผลหลักที่ถนัดวิชานี้ (family / trait / mbti / interest)
            public int[] StrongIndices;  // index วิชาที่ถนัดตั้งต้น (0..3 วิชา เรียงตามคะแนน)
        }

        // ---------- 1) การเข้าถึงจากอาชีพในครอบครัว (Exposure: 0..28) ----------
        static readonly Dictionary<string, (int subj, int pts)[]> JobExposure = new Dictionary<string, (int, int)[]>
        {
            // การแพทย์ & วิทยาศาสตร์
            ["doctor"] = new[] { (2, 18), (5, 12), (1, 8), (4, 6) },
            ["dentist"] = new[] { (2, 16), (5, 12), (1, 6) },
            ["pharmacist"] = new[] { (2, 18), (5, 10), (1, 6) },
            ["nurse"] = new[] { (5, 16), (2, 12) },
            ["vet"] = new[] { (2, 18), (5, 8) },
            ["scientist"] = new[] { (2, 22), (1, 12), (7, 8) },

            // วิศวกรรม ไอที ช่าง
            ["programmer"] = new[] { (7, 20), (1, 14), (4, 8), (2, 6) },
            ["engineer"] = new[] { (1, 16), (2, 14), (7, 14) },
            ["architect"] = new[] { (6, 16), (1, 12), (7, 10) },
            ["mechanic"] = new[] { (7, 18), (2, 8) },
            ["construction"] = new[] { (7, 14), (5, 8) },

            // การเงิน ธุรกิจ ค้าขาย
            ["accountant"] = new[] { (1, 20), (7, 10), (3, 6) },
            ["bank_staff"] = new[] { (1, 16), (3, 10), (7, 8) },
            ["business_owner"] = new[] { (1, 12), (7, 14), (3, 10), (4, 6) },
            ["merchant"] = new[] { (1, 12), (7, 12), (0, 6) },
            ["shop_owner"] = new[] { (1, 12), (7, 14), (3, 6) },
            ["office_worker"] = new[] { (7, 8), (1, 6), (4, 6) },

            // กฎหมาย การเมือง ราชการ สื่อ
            ["lawyer"] = new[] { (3, 20), (0, 14) },
            ["local_politician"] = new[] { (3, 20), (0, 12) },
            ["civil_servant"] = new[] { (3, 14), (0, 10) },
            ["police"] = new[] { (3, 12), (5, 12) },
            ["soldier"] = new[] { (5, 14), (3, 10) },
            ["journalist"] = new[] { (0, 18), (3, 14), (4, 8) },

            // การบิน ท่องเที่ยว ภาษา
            ["pilot"] = new[] { (4, 18), (2, 12), (1, 10) },
            ["flight_attendant"] = new[] { (4, 20), (3, 8), (0, 6) },
            ["tour_guide"] = new[] { (4, 18), (3, 14), (0, 8) },
            ["hotel_staff"] = new[] { (4, 16), (7, 10) },

            // ศิลปะ ดนตรี สื่อสร้างสรรค์
            ["artist"] = new[] { (6, 22), (0, 6) },
            ["musician"] = new[] { (6, 22), (4, 6) },
            ["designer"] = new[] { (6, 20), (7, 10) },
            ["influencer"] = new[] { (6, 12), (7, 12), (0, 10), (4, 6) },

            // กีฬา
            ["athlete"] = new[] { (5, 22) },

            // อาหาร เกษตร บริการ
            ["cook"] = new[] { (7, 20), (5, 8) },
            ["restaurant_owner"] = new[] { (7, 16), (1, 10) },
            ["farmer"] = new[] { (7, 14), (2, 10), (5, 6) },
            ["fisher"] = new[] { (7, 14), (2, 8), (5, 8) },
            ["barber"] = new[] { (7, 14), (6, 8) },

            // ครู & วิชาการ
            ["teacher"] = new[] { (0, 10), (1, 10), (2, 10), (3, 10), (4, 10) },
            ["teacher_here"] = new[] { (0, 10), (1, 10), (2, 10), (3, 10), (4, 10) },
            ["lecturer"] = new[] { (2, 12), (3, 12), (4, 12), (0, 10), (1, 10) },

            // อาชีพทั่วไป (ได้ประสบการณ์ชีวิตจริง)
            ["factory_worker"] = new[] { (7, 10) },
            ["laborer"] = new[] { (5, 10), (7, 8) },
            ["rider"] = new[] { (3, 6), (7, 8) },
            ["taxi_driver"] = new[] { (3, 8), (0, 6) },
            ["motorbike_taxi"] = new[] { (3, 8), (5, 6) },
            ["store_staff"] = new[] { (1, 8), (7, 8) },
            ["security_guard"] = new[] { (5, 10) },
            ["homemaker"] = new[] { (7, 10), (0, 6) },
        };

        // ---------- 2) ความเข้าใจจากนิสัย 100 แบบ (Cognitive Fit) ----------
        static readonly Dictionary<string, (int subj, int pts)[]> TraitWeights = new Dictionary<string, (int, int)[]>
        {
            // การเรียนและการคิด
            ["nerd"] = new[] { (1, 14), (2, 14), (4, 6), (5, -4) },
            ["theorist"] = new[] { (1, 14), (2, 14), (3, 8) },
            ["quick_witted"] = new[] { (1, 12), (4, 8), (0, 8), (2, 6) },
            ["curious"] = new[] { (2, 14), (3, 8), (7, 8) },
            ["observant"] = new[] { (2, 12), (6, 8), (3, 6) },
            ["bookworm"] = new[] { (0, 16), (3, 12), (4, 10) },
            ["good_memory"] = new[] { (0, 10), (3, 12), (4, 10), (2, 6) },
            ["diligent"] = new[] { (1, 8), (2, 6), (0, 6), (4, 6) },
            ["planner"] = new[] { (1, 10), (7, 10), (3, 6) },
            ["meticulous"] = new[] { (1, 10), (6, 8), (2, 6) },
            ["perfectionist"] = new[] { (1, 8), (6, 8), (0, 6) },
            ["attentive"] = new[] { (0, 8), (4, 8), (1, 6) },
            ["hands_on"] = new[] { (7, 16), (5, 8), (6, 8) },
            ["team_player"] = new[] { (5, 8), (3, 6) },
            ["slow_steady"] = new[] { (0, 6), (3, 6) },

            // ไลฟ์สไตล์ & ความถนัดเฉพาะทาง
            ["sporty"] = new[] { (5, 22) },
            ["health_nut"] = new[] { (5, 16), (2, 6) },
            ["hyper"] = new[] { (5, 10), (6, 4) },
            ["artsy"] = new[] { (6, 22), (0, 6) },
            ["music_lover"] = new[] { (6, 20), (4, 6) },
            ["fashionista"] = new[] { (6, 12), (7, 6) },
            ["techie"] = new[] { (7, 20), (1, 8), (2, 8), (4, 6) },
            ["gamer"] = new[] { (7, 10), (4, 8), (1, 4) },
            ["home_cook"] = new[] { (7, 16), (5, 6) },
            ["nature_lover"] = new[] { (2, 12), (3, 6), (7, 6) },
            ["animal_lover"] = new[] { (2, 10) },
            ["series_addict"] = new[] { (4, 12), (0, 8), (6, 6) },
            ["traveler"] = new[] { (4, 12), (3, 10) },
            ["social_media"] = new[] { (4, 8), (7, 8), (6, 6) },
            ["foodie"] = new[] { (7, 8) },

            // สังคม อารมณ์ คุณธรรม
            ["talkative"] = new[] { (0, 10), (4, 12) },
            ["expressive"] = new[] { (0, 12), (4, 10), (6, 10) },
            ["confident"] = new[] { (4, 10), (0, 8), (5, 6) },
            ["listener"] = new[] { (0, 8), (3, 8), (4, 6) },
            ["leader"] = new[] { (3, 12), (0, 6), (5, 6) },
            ["idealist"] = new[] { (3, 14), (0, 8) },
            ["fair"] = new[] { (3, 12) },
            ["pragmatic"] = new[] { (7, 10), (1, 8), (3, 6) },
            ["thrifty"] = new[] { (1, 8), (7, 8) },
            ["volunteer"] = new[] { (3, 10), (5, 6) },
            ["brave"] = new[] { (5, 8) },
            ["resilient"] = new[] { (5, 10) },
            ["sensitive_feelings"] = new[] { (6, 8), (0, 8) },
            ["emotional"] = new[] { (6, 8), (0, 6) },
            ["calm"] = new[] { (1, 6), (2, 6) },

            // นิสัยที่อาจทำให้ขัดทางบางวิชา (สมเหตุสมผล ไม่รุนแรง)
            ["lazy"] = new[] { (1, -8), (2, -6), (5, -10), (7, -6) },
            ["procrastinator"] = new[] { (1, -6), (2, -6), (7, -6) },
            ["careless"] = new[] { (1, -10), (2, -8) },
            ["forgetful"] = new[] { (1, -6), (3, -8), (4, -6) },
            ["short_focus"] = new[] { (0, -6), (1, -8), (2, -6), (3, -6) },
            ["sleepyhead"] = new[] { (5, -10), (1, -4) },
            ["easily_bored"] = new[] { (3, -8), (0, -6) },
            ["homebody"] = new[] { (5, -6) },
            ["shy"] = new[] { (4, -4) },
        };

        // ---------- 3) กิจกรรม & วิชาที่ชอบ (จาก CreationCatalog.Likes) ----------
        static readonly Dictionary<string, int[]> ActivityToSubjects = new Dictionary<string, int[]>
        {
            ["reading"] = new[] { 0, 3, 4 },
            ["coding"] = new[] { 7, 1 },
            ["gaming"] = new[] { 7, 4 },
            ["football"] = new[] { 5 },
            ["basketball"] = new[] { 5 },
            ["swimming"] = new[] { 5 },
            ["drawing"] = new[] { 6 },
            ["singing"] = new[] { 6, 4 },
            ["instrument"] = new[] { 6 },
            ["dancing"] = new[] { 6, 5 },
            ["cooking"] = new[] { 7, 5 },
            ["movies"] = new[] { 4, 6, 0 },
            ["photography"] = new[] { 6, 7 },
            ["making_clips"] = new[] { 6, 7, 0 },
            ["gardening"] = new[] { 2, 7 },
            ["pets"] = new[] { 2 },
            ["temple"] = new[] { 3, 0 },
            ["volunteering"] = new[] { 3, 5 },
            ["manga"] = new[] { 6, 0 },
        };

        static readonly Dictionary<string, int> TasteSubjectToIndex = new Dictionary<string, int>
        {
            ["thai"] = 0,
            ["math"] = 1,
            ["science"] = 2,
            ["social"] = 3,
            ["history"] = 3,
            ["english"] = 4,
            ["chinese"] = 4,
            ["health"] = 5,
            ["pe"] = 5,
            ["art"] = 6,
            ["music"] = 6,
            ["dance"] = 6,
            ["career"] = 7,
            ["computer"] = 7,
        };

        /// <summary>คำนวณความถนัดตั้งต้นของตัวละครผู้เล่น (ใช้แสดงตั้งแต่บันทึกประจำตัวนักเรียน)</summary>
        public static InitialResult EvaluateInitial(CharacterData c)
        {
            int n = SubjectIds.Length;
            var exp = new int[n];
            var cog = new int[n];
            var mbtiPts = new int[n];
            var interest = new int[n];

            if (c != null)
            {
                // 1. Exposure จากอาชีพในครอบครัว (สูงสุดของคนแรก + 35% ของคนถัดไป เพดาน 28)
                if (c.family != null && c.family.Count > 0)
                {
                    var perSubj = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
                    foreach (var fm in c.family)
                    {
                        if (fm == null || string.IsNullOrEmpty(fm.job)) continue;
                        if (!JobExposure.TryGetValue(fm.job, out var map)) continue;
                        foreach (var (s, pts) in map)
                            perSubj[s].Add(pts);
                    }
                    for (int s = 0; s < n; s++)
                    {
                        if (perSubj[s].Count == 0) continue;
                        perSubj[s].Sort((a, b) => b.CompareTo(a));
                        double sum = perSubj[s][0];
                        for (int k = 1; k < perSubj[s].Count; k++)
                            sum += perSubj[s][k] * 0.35;
                        exp[s] = Clamp((int)Math.Round(sum), 0, 28);
                    }
                }

                // 2. Cognitive Fit จากนิสัย 100 แบบ
                if (c.traits != null)
                {
                    foreach (string t in c.traits)
                    {
                        if (string.IsNullOrEmpty(t) || !TraitWeights.TryGetValue(t, out var map)) continue;
                        foreach (var (s, pts) in map)
                            cog[s] += pts;
                    }
                    for (int s = 0; s < n; s++)
                        cog[s] = Clamp(cog[s], -15, 34);
                }

                // โบนัสวิธีคิดจาก 16 บุคลิกภาพ (MBTI)
                ApplyMbtiBonus(c.mbti, mbtiPts);

                // 3. Intrinsic Interest จากของชอบ/ไม่ชอบ, แต้มกลุ่มนักเรียน, ประเด็นที่สนใจ
                if (c.likes != null)
                {
                    var subjTaste = c.likes.FirstOrDefault(l => l.category == "subject");
                    if (subjTaste != null)
                    {
                        if (subjTaste.likes != null)
                            foreach (var id in subjTaste.likes)
                                if (TasteSubjectToIndex.TryGetValue(id, out int s)) interest[s] += 12;
                        if (subjTaste.dislikes != null)
                            foreach (var id in subjTaste.dislikes)
                                if (TasteSubjectToIndex.TryGetValue(id, out int s)) interest[s] -= 12;
                    }
                    var actTaste = c.likes.FirstOrDefault(l => l.category == "activity");
                    if (actTaste != null)
                    {
                        if (actTaste.likes != null)
                            foreach (var id in actTaste.likes)
                                if (ActivityToSubjects.TryGetValue(id, out var arr))
                                    foreach (int s in arr) interest[s] += 7;
                        if (actTaste.dislikes != null)
                            foreach (var id in actTaste.dislikes)
                                if (ActivityToSubjects.TryGetValue(id, out var arr))
                                    foreach (int s in arr) interest[s] -= 5;
                    }
                }

                if (c.groupPoints != null && c.groupPoints.Length >= CreationCatalog.Groups.Length)
                {
                    // nerd(0), troll(1), jock(2), artist(3), activist(4), ordinary(5)
                    int nerd = c.groupPoints[0];
                    int troll = c.groupPoints[1];
                    int jock = c.groupPoints[2];
                    int artist = c.groupPoints[3];
                    int activist = c.groupPoints[4];

                    interest[1] += nerd * 2;
                    interest[2] += nerd * 2;
                    interest[7] += nerd + troll;
                    interest[5] += jock * 3;
                    interest[6] += artist * 3;
                    interest[0] += artist + activist;
                    interest[3] += activist * 2 + (nerd / 2);
                    interest[4] += activist + (nerd / 2);
                }

                if (c.issuePoints != null && c.issuePoints.Length >= CreationCatalog.Issues.Length)
                {
                    // clean(0), safety(1), fun(2), grades(3), freedom(4), welfare(5)
                    if (c.issuePoints[3] >= 4) { interest[1] += 4; interest[2] += 4; interest[4] += 4; }
                    if (c.issuePoints[4] >= 4 || c.issuePoints[5] >= 4) { interest[3] += 5; interest[0] += 3; }
                    if (c.issuePoints[2] >= 4) { interest[6] += 4; interest[5] += 4; }
                }

                for (int s = 0; s < n; s++)
                    interest[s] = Clamp(interest[s], -14, 24);
            }

            // รวมคะแนนตั้งต้น (ฐาน 16 เพื่อให้คนที่มีแรงส่งชัด 2 มิติแตะเกณฑ์ >= 46 ได้อย่างสมเหตุสมผล)
            var scores = new int[n];
            var reasons = new string[n];
            for (int s = 0; s < n; s++)
            {
                int total = 16 + exp[s] + cog[s] + mbtiPts[s] + interest[s];
                scores[s] = Clamp(total, 0, 100);

                // เลือกที่มาที่เด่นที่สุดสำหรับอธิบายให้ผู้เล่นเห็น
                int bestVal = exp[s];
                string bestKey = "family";
                if (cog[s] > bestVal) { bestVal = cog[s]; bestKey = "trait"; }
                if (interest[s] > bestVal) { bestVal = interest[s]; bestKey = "interest"; }
                if (mbtiPts[s] > bestVal) { bestKey = "mbti"; }
                reasons[s] = bestVal > 0 ? bestKey : "balanced";
            }

            // คัดเลือกวิชาถนัดตั้งต้น 0..3 วิชา (ไม่สุ่มมั่ว ยึดคะแนนจริง)
            var ranked = Enumerable.Range(0, n)
                .OrderByDescending(i => scores[i])
                .ThenByDescending(i => cog[i] + interest[i])
                .ThenBy(i => i)
                .ToArray();

            var tiers = new int[n];
            var strong = new List<int>();
            foreach (int idx in ranked)
            {
                if (strong.Count >= MaxInitialStrong) break;
                if (scores[idx] >= StrongThreshold)
                {
                    tiers[idx] = 1;
                    strong.Add(idx);
                }
            }

            // ถ้าโปรไฟล์กระจายจนไม่มีวิชาไหนถึงเกณฑ์หลัก แต่วิชาอันดับ 1 เด่นพอ (>= 34) ให้ถนัด 1 วิชา
            if (strong.Count == 0 && scores[ranked[0]] >= FallbackStrongThreshold)
            {
                tiers[ranked[0]] = 1;
                strong.Add(ranked[0]);
            }

            // คัดวิชาขัดทาง (Tier -1) เฉพาะกรณีที่นิสัย/ความชอบขัดกับวิชานั้นชัดเจน ไม่บังคับยัด
            int weakCount = 0;
            for (int r = n - 1; r >= 0 && weakCount < MaxInitialWeak; r--)
            {
                int idx = ranked[r];
                if (tiers[idx] != 0) continue;
                if (cog[idx] + interest[idx] <= -6 && scores[idx] <= 24)
                {
                    tiers[idx] = -1;
                    weakCount++;
                }
            }

            return new InitialResult
            {
                Scores = scores,
                Tiers = tiers,
                ReasonKeys = reasons,
                StrongIndices = strong.ToArray(),
            };
        }

        /// <summary>คำนวณความถนัดวิชาให้ NPC เชิงกำหนด (1–3 วิชาถนัด)</summary>
        public static int[] EvaluateNpc(int seed, int studentId, int group, string[] traits, string mbti, string club, int wealth, string roomKind)
        {
            int n = SubjectIds.Length;
            var scores = new int[n];
            var rng = new Random(unchecked(seed * 409 + studentId * 7919 + 17));
            for (int i = 0; i < n; i++) scores[i] = 14 + rng.Next(0, 12);

            if (traits != null)
            {
                foreach (var t in traits)
                {
                    if (!string.IsNullOrEmpty(t) && TraitWeights.TryGetValue(t, out var map))
                        foreach (var (s, pts) in map) scores[s] += pts;
                }
            }

            var mbtiPts = new int[n];
            ApplyMbtiBonus(mbti, mbtiPts);
            for (int i = 0; i < n; i++) scores[i] += mbtiPts[i];

            if (!string.IsNullOrEmpty(club) && ActivityToSubjects.TryGetValue(club, out var clubSubj))
                foreach (int s in clubSubj) scores[s] += 10;

            string grp = group >= 0 && group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[group] : "ordinary";
            switch (grp)
            {
                case "nerd": scores[1] += 14; scores[2] += 14; scores[4] += 6; break;
                case "jock": scores[5] += 20; break;
                case "artist": scores[6] += 20; scores[0] += 8; break;
                case "activist": scores[3] += 14; scores[0] += 10; scores[4] += 8; break;
                case "troll": scores[7] += 10; scores[6] += 6; break;
            }

            if (roomKind == "stem" || roomKind == "gifted") { scores[1] += 12; scores[2] += 12; }
            else if (roomKind == "ep") { scores[4] += 16; }
            if (wealth >= 4) scores[4] += 6;

            var ranked = Enumerable.Range(0, n).OrderByDescending(i => scores[i]).ThenBy(i => i).ToArray();
            var tiers = new int[n];
            int strongCount = 0;
            foreach (int idx in ranked)
            {
                if (strongCount >= MaxInitialStrong) break;
                if (scores[idx] >= 46 || strongCount == 0)
                {
                    tiers[idx] = 1;
                    strongCount++;
                }
            }
            if (scores[ranked[n - 1]] <= 18 && tiers[ranked[n - 1]] == 0)
                tiers[ranked[n - 1]] = -1;
            return tiers;
        }

        static void ApplyMbtiBonus(string mbti, int[] pts)
        {
            if (string.IsNullOrEmpty(mbti) || mbti.Length < 4) return;
            bool isN = mbti[1] == 'N';
            bool isT = mbti[2] == 'T';
            bool isJ = mbti[3] == 'J';
            bool isE = mbti[0] == 'E';

            if (isN && isT) { pts[1] += 7; pts[2] += 7; pts[7] += 5; }
            else if (isN && !isT) { pts[0] += 7; pts[6] += 7; pts[3] += 5; pts[4] += 5; }
            else if (!isN && isJ) { pts[3] += 7; pts[1] += 6; pts[0] += 5; }
            else { pts[5] += 7; pts[6] += 6; pts[7] += 6; }

            if (isE) { pts[4] += 3; pts[0] += 2; }
            else { pts[2] += 2; pts[1] += 2; }
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
