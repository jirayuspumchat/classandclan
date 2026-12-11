using System;
using System.Collections.Generic;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// แคตตาล็อกระบบความเกลียด (ฉบับเขียนใหม่ 2026-12-06 ดู docs/hostility-rewrite-plan.md):
    /// การด่า 8 หมวด หมวดละ 6 หัวข้อ, การกลั่นแกล้ง 12 แบบ 3 ระดับ (ใช้พลังงาน 1 ทุกแบบ), ระดับความเกลียด 4 ระดับ + ป้าย 2 แบบ,
    /// การขอโทษ 4 แบบ, แนวทางแก้ตัวในห้องสอบสวน 5 แบบ
    /// </summary>
    public static class HostilityCatalog
    {
        // ================= 8 ประเภทการพูดทางลบ (รวม 48 หัวข้อในหมวดการคุย) =================
        public static readonly string[] NegTalkCategories =
        {
            "mock_looks",       // ล้อเลียนรูปลักษณ์และบุคลิก
            "mock_grade",       // เหยียดผลการเรียนและสติปัญญา
            "mock_status",      // ดูถูกฐานะและครอบครัว
            "sarcasm_jab",      // ประชดประชันและแดกดัน
            "exclude_reject",   // ไล่ตะเพิดและกีดกันออกนอกวง
            "humiliate_public", // หักหน้าและประจานต่อหน้าคนอื่น
            "provoke_anger",    // ยั่วยุให้หัวร้อนและท้าทาย
            "threat_pressure",  // ข่มขู่ทางคำพูดและกดดัน
        };

        public sealed class NegTalkDef
        {
            public readonly string Id;
            public readonly string Category;
            public readonly int Severity;            // 1 = เบา · 2 = กลาง · 3 = หนัก
            public readonly int BaseHate;
            public readonly int BasePain;
            public readonly int BaseStress;
            public readonly int ConductCost;
            public readonly int SinWeight;
            public readonly int PublicRisk;          // โอกาสพยานเห็น/ลามระดับห้อง (%)
            public readonly int ReportRisk;          // โอกาสกระตุ้นฟ้องครูพื้นฐาน (%)
            public readonly string[] VulnerableTraits;
            public readonly string[] ResistTraits;
            public readonly string ConsequenceKind;  // revenge_plot · backlash_rumor · teacher_report · grudge_flare

            public NegTalkDef(string id, string cat, int sev, int hate, int pain, int stress,
                int conduct, int sin, int pubRisk, int repRisk, string consKind,
                string[] vuln, string[] resist)
            {
                Id = id; Category = cat; Severity = sev;
                BaseHate = hate; BasePain = pain; BaseStress = stress;
                ConductCost = conduct; SinWeight = sin;
                PublicRisk = pubRisk; ReportRisk = repRisk;
                ConsequenceKind = consKind;
                VulnerableTraits = vuln ?? Array.Empty<string>();
                ResistTraits = resist ?? Array.Empty<string>();
            }

            public string Label => Loc.Get("game.hos.nt." + Id);
            public string CategoryLabel => Loc.Get("game.hos.ncat." + Category);
        }

        static NegTalkDef N(string id, string cat, int sev, int hate, int pain, int stress,
            int conduct, int sin, int pubRisk, int repRisk, string consKind,
            string[] vuln, string[] resist) =>
            new NegTalkDef(id, cat, sev, hate, pain, stress, conduct, sin, pubRisk, repRisk, consKind, vuln, resist);

        public static readonly NegTalkDef[] NegativeTalks =
        {
            // 1. mock_looks — ล้อเลียนรูปลักษณ์และบุคลิก (6 หัวข้อ)
            N("nt_looks_1", "mock_looks", 1, 12, 12, 6, 1, 3, 25, 8, "grudge_flare",
                new[] { "sensitive_feelings", "fashionista", "shy" }, new[] { "easygoing", "confident", "resilient" }),
            N("nt_looks_2", "mock_looks", 1, 13, 14, 7, 1, 4, 30, 10, "grudge_flare",
                new[] { "sensitive_feelings", "overthinker", "good_looking" }, new[] { "easygoing", "calm" }),
            N("nt_looks_3", "mock_looks", 2, 18, 18, 10, 2, 6, 40, 14, "backlash_rumor",
                new[] { "shy", "timid", "anxious", "sensitive_feelings" }, new[] { "resilient", "confident" }),
            N("nt_looks_4", "mock_looks", 2, 19, 17, 9, 2, 7, 45, 16, "backlash_rumor",
                new[] { "fashionista", "show_off", "emotional" }, new[] { "easygoing", "steady" }),
            N("nt_looks_5", "mock_looks", 2, 20, 20, 12, 2, 8, 50, 18, "revenge_plot",
                new[] { "sensitive_feelings", "timid", "overthinker" }, new[] { "brave", "resilient" }),
            N("nt_looks_6", "mock_looks", 3, 25, 24, 15, 3, 11, 60, 24, "teacher_report",
                new[] { "shy", "sensitive_feelings", "emotional", "anxious" }, new[] { "steady", "resilient" }),

            // 2. mock_grade — เหยียดผลการเรียนและสติปัญญา (6 หัวข้อ)
            N("nt_grade_1", "mock_grade", 1, 11, 10, 8, 1, 3, 20, 8, "grudge_flare",
                new[] { "anxious", "overthinker", "perfectionist" }, new[] { "lazy", "easygoing" }),
            N("nt_grade_2", "mock_grade", 1, 12, 12, 10, 1, 4, 25, 10, "grudge_flare",
                new[] { "nerd", "diligent", "competitive" }, new[] { "easygoing", "funny" }),
            N("nt_grade_3", "mock_grade", 2, 17, 16, 14, 2, 6, 35, 14, "revenge_plot",
                new[] { "perfectionist", "competitive", "anxious" }, new[] { "calm", "resilient" }),
            N("nt_grade_4", "mock_grade", 2, 18, 18, 15, 2, 7, 40, 15, "grudge_flare",
                new[] { "overthinker", "sensitive_feelings", "serious" }, new[] { "easygoing", "steady" }),
            N("nt_grade_5", "mock_grade", 2, 20, 19, 16, 2, 8, 45, 18, "backlash_rumor",
                new[] { "nerd", "diligent", "perfectionist" }, new[] { "confident", "resilient" }),
            N("nt_grade_6", "mock_grade", 3, 24, 22, 18, 3, 10, 55, 22, "teacher_report",
                new[] { "anxious", "overthinker", "timid", "sensitive_feelings" }, new[] { "steady", "calm" }),

            // 3. mock_status — ดูถูกฐานะและครอบครัว (6 หัวข้อ)
            N("nt_status_1", "mock_status", 1, 14, 15, 10, 2, 5, 25, 12, "grudge_flare",
                new[] { "thrifty", "grateful", "sensitive_feelings" }, new[] { "steady", "easygoing" }),
            N("nt_status_2", "mock_status", 2, 19, 20, 13, 2, 8, 35, 16, "revenge_plot",
                new[] { "grateful", "overthinker", "shy" }, new[] { "resilient", "confident" }),
            N("nt_status_3", "mock_status", 2, 21, 22, 14, 2, 9, 45, 18, "backlash_rumor",
                new[] { "thrifty", "sensitive_feelings", "anxious" }, new[] { "calm", "steady" }),
            N("nt_status_4", "mock_status", 2, 22, 21, 14, 3, 10, 45, 20, "revenge_plot",
                new[] { "grateful", "loyal_bro", "hot_headed" }, new[] { "easygoing", "forgiving" }),
            N("nt_status_5", "mock_status", 3, 27, 26, 18, 3, 13, 55, 25, "teacher_report",
                new[] { "grateful", "sensitive_feelings", "emotional" }, new[] { "resilient", "calm" }),
            N("nt_status_6", "mock_status", 3, 30, 28, 20, 4, 15, 65, 30, "teacher_report",
                new[] { "grateful", "hot_headed", "grudge", "sensitive_feelings" }, new[] { "forgiving", "steady" }),

            // 4. sarcasm_jab — ประชดประชันและแดกดัน (6 หัวข้อ)
            N("nt_sarc_1", "sarcasm_jab", 1, 10, 10, 6, 1, 2, 20, 6, "grudge_flare",
                new[] { "sensitive_feelings", "overthinker", "serious" }, new[] { "funny", "easygoing" }),
            N("nt_sarc_2", "sarcasm_jab", 1, 11, 11, 7, 1, 3, 20, 8, "grudge_flare",
                new[] { "honest", "diligent", "emotional" }, new[] { "sly", "easygoing" }),
            N("nt_sarc_3", "sarcasm_jab", 1, 13, 13, 8, 1, 4, 25, 10, "grudge_flare",
                new[] { "perfectionist", "competitive", "show_off" }, new[] { "calm", "funny" }),
            N("nt_sarc_4", "sarcasm_jab", 2, 16, 16, 10, 2, 6, 35, 12, "backlash_rumor",
                new[] { "overthinker", "anxious", "sensitive_feelings" }, new[] { "steady", "resilient" }),
            N("nt_sarc_5", "sarcasm_jab", 2, 18, 18, 11, 2, 7, 40, 15, "revenge_plot",
                new[] { "hot_headed", "grudge", "proud" }, new[] { "forgiving", "calm" }),
            N("nt_sarc_6", "sarcasm_jab", 2, 20, 20, 12, 2, 8, 45, 16, "revenge_plot",
                new[] { "emotional", "sensitive_feelings", "jealous" }, new[] { "resilient", "easygoing" }),

            // 5. exclude_reject — ไล่ตะเพิดและกีดกันออกนอกวง (6 หัวข้อ)
            N("nt_excl_1", "exclude_reject", 1, 13, 14, 9, 1, 4, 30, 10, "grudge_flare",
                new[] { "clingy", "sociable", "sensitive_feelings" }, new[] { "loner", "cold" }),
            N("nt_excl_2", "exclude_reject", 1, 15, 16, 10, 1, 5, 35, 12, "grudge_flare",
                new[] { "shy", "timid", "overthinker" }, new[] { "loner", "confident" }),
            N("nt_excl_3", "exclude_reject", 2, 19, 21, 14, 2, 8, 45, 16, "backlash_rumor",
                new[] { "clingy", "emotional", "anxious", "sensitive_feelings" }, new[] { "loner", "steady" }),
            N("nt_excl_4", "exclude_reject", 2, 21, 22, 15, 2, 9, 50, 18, "backlash_rumor",
                new[] { "sociable", "follower", "team_player" }, new[] { "cold", "resilient" }),
            N("nt_excl_5", "exclude_reject", 3, 25, 26, 18, 3, 12, 60, 22, "teacher_report",
                new[] { "timid", "sensitive_feelings", "clingy", "anxious" }, new[] { "loner", "brave" }),
            N("nt_excl_6", "exclude_reject", 3, 27, 28, 20, 3, 14, 65, 26, "teacher_report",
                new[] { "emotional", "overthinker", "shy", "timid" }, new[] { "steady", "cold" }),

            // 6. humiliate_public — หักหน้าและประจานต่อหน้าคนอื่น (6 หัวข้อ)
            N("nt_hum_1", "humiliate_public", 2, 18, 19, 12, 2, 7, 55, 16, "backlash_rumor",
                new[] { "shy", "sensitive_feelings", "show_off" }, new[] { "funny", "easygoing" }),
            N("nt_hum_2", "humiliate_public", 2, 20, 21, 14, 2, 9, 65, 18, "backlash_rumor",
                new[] { "leader", "confident", "competitive" }, new[] { "calm", "resilient" }),
            N("nt_hum_3", "humiliate_public", 2, 22, 22, 15, 3, 10, 70, 20, "revenge_plot",
                new[] { "timid", "anxious", "overthinker" }, new[] { "resilient", "steady" }),
            N("nt_hum_4", "humiliate_public", 3, 26, 25, 18, 3, 13, 75, 26, "teacher_report",
                new[] { "secret_keeper", "shy", "emotional" }, new[] { "steady", "brave" }),
            N("nt_hum_5", "humiliate_public", 3, 28, 27, 19, 4, 15, 80, 28, "revenge_plot",
                new[] { "leader", "hot_headed", "grudge", "clannish" }, new[] { "forgiving", "calm" }),
            N("nt_hum_6", "humiliate_public", 3, 30, 30, 22, 4, 17, 85, 32, "teacher_report",
                new[] { "sensitive_feelings", "timid", "anxious", "overthinker" }, new[] { "resilient", "steady" }),

            // 7. provoke_anger — ยั่วยุให้หัวร้อนและท้าทาย (6 หัวข้อ)
            N("nt_prov_1", "provoke_anger", 1, 14, 10, 10, 1, 4, 30, 10, "revenge_plot",
                new[] { "hot_headed", "impulsive", "grumpy" }, new[] { "calm", "patient" }),
            N("nt_prov_2", "provoke_anger", 1, 15, 12, 11, 2, 5, 35, 12, "revenge_plot",
                new[] { "competitive", "hot_headed", "brave" }, new[] { "calm", "compromising" }),
            N("nt_prov_3", "provoke_anger", 2, 20, 15, 14, 2, 7, 45, 15, "revenge_plot",
                new[] { "loyal_bro", "clannish", "hot_headed" }, new[] { "patient", "steady" }),
            N("nt_prov_4", "provoke_anger", 2, 22, 16, 15, 3, 8, 50, 18, "revenge_plot",
                new[] { "leader", "competitive", "grudge" }, new[] { "calm", "forgiving" }),
            N("nt_prov_5", "provoke_anger", 2, 24, 18, 16, 3, 10, 55, 20, "revenge_plot",
                new[] { "hot_headed", "impulsive", "loyal_bro" }, new[] { "patient", "calm" }),
            N("nt_prov_6", "provoke_anger", 3, 28, 20, 18, 4, 12, 65, 24, "teacher_report",
                new[] { "hot_headed", "grudge", "clannish", "impulsive" }, new[] { "calm", "patient" }),

            // 8. threat_pressure — ข่มขู่ทางคำพูดและกดดัน (6 หัวข้อ)
            N("nt_thr_1", "threat_pressure", 2, 18, 18, 16, 3, 8, 35, 20, "teacher_report",
                new[] { "timid", "anxious", "jumpy" }, new[] { "brave", "loyal_bro" }),
            N("nt_thr_2", "threat_pressure", 2, 20, 20, 18, 3, 10, 40, 24, "teacher_report",
                new[] { "rule_follower", "honest", "timid" }, new[] { "brave", "steady" }),
            N("nt_thr_3", "threat_pressure", 2, 22, 22, 20, 3, 11, 45, 26, "revenge_plot",
                new[] { "shy", "anxious", "overthinker" }, new[] { "brave", "hot_headed" }),
            N("nt_thr_4", "threat_pressure", 3, 26, 25, 22, 4, 14, 50, 32, "teacher_report",
                new[] { "timid", "sensitive_feelings", "jumpy" }, new[] { "brave", "resilient" }),
            N("nt_thr_5", "threat_pressure", 3, 28, 27, 24, 4, 16, 55, 36, "teacher_report",
                new[] { "honest", "rule_follower", "anxious" }, new[] { "brave", "loyal_bro" }),
            N("nt_thr_6", "threat_pressure", 3, 32, 30, 26, 5, 18, 65, 42, "teacher_report",
                new[] { "timid", "jumpy", "sensitive_feelings", "anxious" }, new[] { "brave", "steady" }),
        };

        // ================= 12 รูปแบบการกลั่นแกล้ง (1⚡ ทั้งหมด · ไม่ทำร้ายร่างกาย · 3 สเกล) =================
        public sealed class BullyActionDef
        {
            public readonly string Id;
            public readonly int Severity;       // 1 = เบา 2 = กลาง 3 = รุนแรง (แต้มทัณฑ์บนเพิ่มเฉพาะตอนแพ้ในห้องสอบสวนเท่านั้น)
            public readonly int EnergyCost;     // 1⚡ เสมอตามสเปก
            public readonly int HateDelta;
            public readonly int PainDelta;
            public readonly int StressDelta;
            public readonly int ConductCost;
            public readonly int SinWeight;      // น้ำหนักต่อระดับเป็นที่สงสัย
            public readonly int WitnessChance;  // % โอกาสมีพยานเห็น
            public readonly int ReportChance;   // % โอกาสกระตุ้นฟ้องครูทันที/เร็ว ๆ นี้
            public readonly int MoneyGain;      // เช่น ไถเงิน (0 = ไม่มี)
            public readonly int StudyGain;      // เช่น บังคับทำการบ้านแทน (0 = ไม่มี)
            public readonly string SinTag;
            public readonly bool PublicShame;   // กระเพื่อมเข้า gossipPool / classHostility ตรง ๆ

            public BullyActionDef(string id, int sev, int hate, int pain, int stress,
                int conduct, int sin, int witness, int report, int moneyGain, int studyGain,
                string sinTag, bool publicShame)
            {
                Id = id; Severity = sev; EnergyCost = 1;
                HateDelta = hate; PainDelta = pain; StressDelta = stress;
                ConductCost = conduct; SinWeight = sin;
                WitnessChance = witness; ReportChance = report;
                MoneyGain = moneyGain; StudyGain = studyGain;
                SinTag = sinTag; PublicShame = publicShame;
            }

            public string Title => Loc.Get("game.hos.bully." + Id);
            public string Desc => Loc.Get("game.hos.bully." + Id + ".desc");
        }

        public static readonly BullyActionDef[] BullyActions =
        {
            // ระดับเบา (Severity 1)
            new BullyActionDef("hide_stationery", 1, 14, 12, 10, 2, 4, 28, 12, 0, 0, "prank_bully", false),
            new BullyActionDef("mock_nickname",   1, 15, 14, 10, 2, 5, 50, 14, 0, 0, "verbal_abuser", true),
            new BullyActionDef("annoy_note",      1, 13, 12, 11, 2, 4, 30, 12, 0, 0, "prank_bully", false),
            new BullyActionDef("interrupt_class", 1, 16, 15, 13, 3, 6, 65, 18, 0, 0, "verbal_abuser", true),

            // ระดับกลาง (Severity 2)
            new BullyActionDef("hide_bag_kit",    2, 24, 22, 18, 4, 10, 40, 28, 0, 0, "prank_bully", false),
            new BullyActionDef("spread_rumor",    2, 26, 25, 22, 4, 12, 55, 30, 0, 0, "rumor_monger", true),
            new BullyActionDef("block_group",     2, 25, 26, 20, 4, 11, 60, 26, 0, 0, "ostracizer", true),
            new BullyActionDef("board_graffiti",  2, 28, 27, 22, 5, 14, 72, 34, 0, 0, "public_shamer", true),

            // ระดับรุนแรงไม่ทำร้ายร่างกาย (Severity 3)
            new BullyActionDef("extort_money",    3, 36, 32, 30, 7, 22, 42, 46, 80, 0, "extortionist", false),
            new BullyActionDef("force_homework",  3, 34, 30, 28, 6, 20, 45, 42, 0, 2, "exploiter", false),
            new BullyActionDef("public_expose",   3, 40, 38, 34, 7, 26, 85, 52, 0, 0, "public_shamer", true),
            new BullyActionDef("frame_trouble",   3, 42, 36, 34, 8, 28, 50, 56, 0, 0, "schemer_bully", true),
        };

        // ================= ระดับความเกลียด 4 ระดับ + ป้าย 2 แบบ (ผู้ออกแบบเลือก 2026-12-06) =================
        // ระดับดูจากค่าความเกลียดอย่างเดียว ช่วงไม่ซ้อนกัน · ป้ายเป็นเงื่อนไขแยก ติดได้ทุกระดับที่ไม่ใช่ "ปกติ"

        public sealed class HateTierDef
        {
            public readonly string Id;
            public readonly int Index;
            public readonly int MinHate;          // ค่าความเกลียดต่ำสุดของระดับนี้
            public readonly string Tone;          // neutral warn bad

            public HateTierDef(string id, int index, int minHate, string tone)
            {
                Id = id; Index = index; MinHate = minHate; Tone = tone;
            }

            public string Name => Loc.Get("game.hos.st." + Id);
            public string Desc => Loc.Get("game.hos.st." + Id + ".desc");
        }

        public static readonly HateTierDef[] HateTiers =
        {
            new HateTierDef("none",      0,  0, "neutral"), // ปกติ 0-19
            new HateTierDef("irritated", 1, 20, "warn"),    // เหม็นขี้หน้า 20-44
            new HateTierDef("hostile",   2, 45, "bad"),     // เป็นปรปักษ์ 45-74
            new HateTierDef("enemy",     3, 75, "bad"),     // ศัตรู 75-100
        };

        public static HateTierDef TierOf(int hate)
        {
            for (int i = HateTiers.Length - 1; i >= 0; i--)
                if (hate >= HateTiers[i].MinHate) return HateTiers[i];
            return HateTiers[0];
        }

        public static HateTierDef FindHateTier(string id)
        {
            for (int i = 0; i < HateTiers.Length; i++)
                if (HateTiers[i].Id == id) return HateTiers[i];
            return HateTiers[0];
        }

        /// <summary>ป้ายความสัมพันธ์: terrified_victim (เหยื่อที่หวาดกลัว) และ burned_bridge (ตัดขาดถาวร)</summary>
        public static readonly string[] HateTags = { "terrified_victim", "burned_bridge" };
        public static string TagName(string id) => Loc.Get("game.hos.st." + id);
        public static string TagDesc(string id) => Loc.Get("game.hos.st." + id + ".desc");

        // ================= แนวทางแก้ตัวในห้องสอบสวน 5 แบบ (คงจำนวนเดิม) =================
        public static readonly string[] DefenseIds = { "confess", "reason", "deflect", "witnesses", "argue" };

        // ================= 4 รูปแบบการขอโทษ =================
        public sealed class ApologyDef
        {
            public readonly string Id;
            public readonly int EnergyCost;
            public readonly int MoneyCost;
            public readonly int RepSelfCost;     // เสีย recognition ชั่วคราว (ขอโทษต่อหน้าทุกคน)
            public readonly int BaseSuccess;     // โอกาสสำเร็จพื้นฐาน (%)
            public readonly int HateDropOk;      // ลด Hate เมื่อสำเร็จ
            public readonly int HateGainFail;    // เพิ่ม Hate เมื่อพัง (โดยเฉพาะแบบประชด)

            public ApologyDef(string id, int energy, int money, int repCost, int baseSucc, int dropOk, int gainFail)
            {
                Id = id; EnergyCost = energy; MoneyCost = money; RepSelfCost = repCost;
                BaseSuccess = baseSucc; HateDropOk = dropOk; HateGainFail = gainFail;
            }

            public string Title => Loc.Get("game.hos.apol." + Id);
            public string Desc => Loc.Get("game.hos.apol." + Id + ".desc");
        }

        public static readonly ApologyDef[] ApologyKinds =
        {
            new ApologyDef("sincere_private",       1,  0, 0, 58, 22, 4),
            new ApologyDef("compensate",            1, 80, 0, 68, 28, 3),
            new ApologyDef("public_apology",        2,  0, 4, 80, 38, 2),
            new ApologyDef("halfhearted_sarcastic", 1,  0, 0, 18,  8, 18),
        };

        // ================= Helpers =================
        public static NegTalkDef FindNegTalk(string id)
        {
            for (int i = 0; i < NegativeTalks.Length; i++)
                if (NegativeTalks[i].Id == id) return NegativeTalks[i];
            return null;
        }

        public static List<NegTalkDef> NegTalksInCategory(string category)
        {
            var list = new List<NegTalkDef>(6);
            for (int i = 0; i < NegativeTalks.Length; i++)
                if (NegativeTalks[i].Category == category) list.Add(NegativeTalks[i]);
            return list;
        }

        public static BullyActionDef FindBullyAction(string id)
        {
            for (int i = 0; i < BullyActions.Length; i++)
                if (BullyActions[i].Id == id) return BullyActions[i];
            return null;
        }

        public static ApologyDef FindApology(string id)
        {
            for (int i = 0; i < ApologyKinds.Length; i++)
                if (ApologyKinds[i].Id == id) return ApologyKinds[i];
            return null;
        }
    }
}
