using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สมองระบบความรักในวัยเรียน (docs/Romances.md) ซึมอยู่ในระบบที่มีจริงทั้งหมด ไม่มีปุ่ม "จีบ" แยก (#273)
    /// - ความรู้สึกพิเศษสองทิศทางซ่อนเสมอ (#277): ผู้เล่น→NPC โตจากทางเลือกสายหัวใจที่ผู้เล่นกดเองเท่านั้น (Opt-in)
    /// - บุคลิกรัก 6 แบบถอดจากนิสัย แรงจูงใจ และบรรยากาศบ้านของ NPC · เคมีจากความเข้ากันได้ ราศี และกรุ๊ปเลือด (เบา ๆ ไม่ล็อกคู่)
    /// - เพศวิถีของ NPC (#276) · ห่างกันไม่เกิน 2 ชั้นปี (#274) · ครูเป็นคนรักไม่ได้ · ปิดระบบได้ในตั้งค่า (#272)
    /// ไฟล์นี้: ข้อมูล ตัวตน เคมี การคุย กิจกรรม ติว คำชวน และลูปเทิร์น · ฉากหัวใจอยู่ใน RomanceScenes.cs
    /// </summary>
    public static partial class RomanceSystem
    {
        // ================= ข้อมูล =================

        public static RomanceState Ensure(GameState state)
        {
            if (state == null) return new RomanceState();
            if (state.romance == null) state.romance = new RomanceState();
            var ro = state.romance;
            if (ro.links == null) ro.links = new List<RomanceLink>();
            if (ro.pending == null) ro.pending = new List<RomanceScene>();
            if (ro.firedOnce == null) ro.firedOnce = new List<string>();
            if (ro.identity == null) ro.identity = new IdentityState();
            if (ro.identity.npcOut == null) ro.identity.npcOut = new List<int>();
            if (ro.identity.npcAwakened == null) ro.identity.npcAwakened = new List<int>();
            if (ro.identity.npcSettled == null) ro.identity.npcSettled = new List<int>();
            if (ro.identity.stage == null) ro.identity.stage = "";
            if (ro.identity.orientation == null) ro.identity.orientation = "";
            foreach (var l in ro.links)
            {
                if (l.dateLog == null) l.dateLog = new List<string>();
                if (l.familyPromise == null) l.familyPromise = new PromiseRecord();
            }
            return ro;
        }

        /// <summary>เปิดระบบความรักอยู่ไหม (ตั้งค่าก่อนเริ่มเกม · เซฟเก่าที่ไม่มีค่าถือว่าเปิด)</summary>
        public static bool Enabled(GameState state) =>
            state?.world?.students != null && state.player != null
            && (state.character?.school == null || state.character.school.romance != "off");

        public static RomanceLink Link(GameState state, int studentId)
        {
            var links = state?.romance?.links;
            if (links == null) return null;
            for (int i = 0; i < links.Count; i++)
                if (links[i] != null && links[i].studentId == studentId) return links[i];
            return null;
        }

        static RomanceLink GetOrCreate(GameState state, int studentId)
        {
            var l = Link(state, studentId);
            if (l != null) return l;
            l = new RomanceLink { studentId = studentId };
            Ensure(state).links.Add(l);
            return l;
        }

        static Student S(GameState state, int id) =>
            state?.world?.students != null && id >= 0 && id < state.world.students.Count ? state.world.students[id] : null;

        static int MeId(GameState state) => state.player.studentId;

        // ================= ตัวตน เพศวิถี ราศี กรุ๊ปเลือด =================

        /// <summary>เพศที่ผู้เล่นแสดงออก: male · female · nb (ผู้หญิงข้ามเพศนับเป็นหญิง ผู้ชายข้ามเพศนับเป็นชาย)</summary>
        public static string PlayerGender(GameState state)
        {
            var c = state?.character;
            switch (c?.lgbtq ?? "")
            {
                case "trans_woman": return "female";
                case "trans_man": return "male";
                case "nonbinary": case "genderfluid": case "genderqueer": case "agender": case "bigender": return "nb";
            }
            return c?.gender == "female" ? "female" : "male";
        }

        /// <summary>
        /// เพศวิถีตั้งต้นของ NPC จากเมล็ดโลก: 0 ชอบต่างเพศ 72% · 1 ชอบเพศเดียวกัน 12% · 2 ชอบได้ทุกเพศ 13% · 3 ไม่รู้สึกเชิงคนรัก 3%
        /// (ใจลื่นไหลที่ค้นพบตัวเองแล้วอยู่ใน IdentityState.npcAwakened ดู RomanceDiscovery.cs)
        /// </summary>
        static int Orientation(GameState state, Student s)
        {
            uint h = Hash(state.seed ^ 0x10FE, s.id, 7) % 100u;
            return h < 72u ? 0 : h < 84u ? 1 : h < 97u ? 2 : 3;
        }

        static bool AttractedToGender(int orientation, string selfGender, string otherGender)
        {
            if (orientation == 3) return false;
            if (orientation == 2) return true;
            if (otherGender == "nb") return false;
            bool same = selfGender == otherGender;
            return orientation == 1 ? same : !same;
        }

        /// <summary>NPC คนนี้มีโอกาสรู้สึกเชิงคนรักกับผู้เล่นไหม (ไม่ตรงก็ยังเป็นเพื่อนตายได้เต็มร้อย)</summary>
        public static bool NpcAttractedToPlayer(GameState state, Student s)
        {
            if (s == null) return false;
            if (AttractedToGender(Orientation(state, s), s.gender, PlayerGender(state))) return true;
            // ใจลื่นไหลที่ค้นพบว่ารู้สึกกับผู้เล่น · คู่ที่คบกันอยู่แล้วนับว่ามีใจเสมอ (กันเซฟเก่าที่สัดส่วนเพศวิถีเปลี่ยน)
            var idn = state.romance?.identity;
            if (idn?.npcAwakened != null && idn.npcAwakened.Contains(s.id)) return true;
            return Link(state, s.id)?.stage == "dating";
        }

        static bool NpcAttractedTo(GameState state, Student a, Student b) =>
            a != null && b != null && AttractedToGender(Orientation(state, a), a.gender, b.gender);

        /// <summary>
        /// ผู้เล่นเปิดรับให้ NPC คนนี้เป็นฝ่ายรุกจีบก่อนไหม (เคารพเพศวิถีที่ผู้เล่นเลือก ไม่ระบุถือว่าชอบต่างเพศ)
        /// ฝั่งผู้เล่นเริ่มเองได้กับทุกคนเสมอ
        /// </summary>
        public static bool PlayerOpenTo(GameState state, Student s) => s != null && OpenToGender(state, s.gender);

        /// <summary>ผู้เล่นเปิดรับคนเพศนี้เชิงคนรักไหม (ตามเพศวิถีปัจจุบัน รวมที่ค้นพบระหว่างเล่น)</summary>
        public static bool OpenToGender(GameState state, string gender)
        {
            string l = PlayerOrientation(state);
            if (l == "asexual") return false;
            string pg = PlayerGender(state);
            if (l == "gay" || l == "lesbian") return gender == pg || pg == "nb";
            if (l == "bisexual" || l == "pansexual" || l == "queer" || l == "questioning" || pg == "nb") return true;
            return gender != pg;
        }

        /// <summary>เพศวิถีปัจจุบันของผู้เล่น: ที่ยอมรับกับตัวเองระหว่างเล่นก่อน ไม่มีก็ใช้ค่าตอนสร้างตัวละคร</summary>
        public static string PlayerOrientation(GameState state)
        {
            string d = state?.romance?.identity?.orientation ?? "";
            return d != "" ? d : state?.character?.lgbtq ?? "";
        }

        public static string NpcZodiac(GameState state, Student s) =>
            SocialCatalog.ZodiacIds[(int)(Hash(state.seed ^ 0x2D1A, s.id, 3) % (uint)SocialCatalog.ZodiacIds.Length)];

        public static string NpcBlood(GameState state, Student s)
        {
            uint h = Hash(state.seed ^ 0x8B1D, s.id, 5) % 100u;
            return h < 30u ? "A" : h < 60u ? "B" : h < 95u ? "O" : "AB";
        }

        static string PlayerBlood(GameState state) => state?.character?.blood ?? "";

        /// <summary>คบได้ไหมตามช่วงชั้น (ห่างไม่เกิน 2 ชั้นปี · รุ่นพี่ที่จบแล้วนับตามชั้นสุดท้าย)</summary>
        /// <summary>ห่างกันกี่ชั้นปี (รุ่นพี่ที่จบแล้วนับตามชั้นสุดท้าย) บวก = เขาเป็นรุ่นพี่ ลบ = เขาเป็นรุ่นน้อง</summary>
        public static int GradeDiff(GameState state, Student s)
        {
            var me = state?.Me;
            if (me == null || s == null) return 0;
            return Math.Min(s.grade, GameCatalog.Grades) - me.grade;
        }

        public static int GradeGap(GameState state, Student s) => Math.Abs(GradeDiff(state, s));

        /// <summary>ห่างเกิน 2 ชั้นปี: คบได้ แต่ทุกอย่างยากขึ้น</summary>
        public static bool FarGrade(GameState state, Student s) => GradeGap(state, s) > RomanceCatalog.MaxGradeGap;

        /// <summary>แรงต้านของช่วงชั้น: หักจากโอกาสตอบตกลง 10 ต่อทุกชั้นที่เกิน 2</summary>
        public static int GapPenalty(GameState state, Student s) =>
            Math.Max(0, GradeGap(state, s) - RomanceCatalog.MaxGradeGap) * RomanceCatalog.GapPenaltyPerGrade;

        /// <summary>
        /// NPC เป็นฝ่ายรุกจีบผู้เล่นเองได้ไหม (สารภาพ ชวนไปสองต่อสอง ส่งเพื่อนมาหยั่งเชิง ฉากรักจากความขัดแย้ง)
        /// รุ่นพี่ที่ห่างเกิน 2 ชั้นปีไม่รุกรุ่นน้องเอง ผู้เล่นต้องเป็นฝ่ายเริ่ม
        /// </summary>
        public static bool NpcMayInitiate(GameState state, Student s) =>
            s != null && !(GradeDiff(state, s) > RomanceCatalog.MaxGradeGap);

        static bool PT(GameState state, string trait) => PersonalityGrowth.PlayerTraits(state).Contains(trait);

        static HashSet<string> NT(GameState state, Student s) => new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));

        // ================= บุคลิกรัก 6 แบบ =================

        /// <summary>บุคลิกรักที่ถอดจากนิสัย แรงจูงใจ และบรรยากาศบ้านจริงของ NPC (ไม่สุ่มป้ายแยกให้ขัดบุคลิกเดิม)</summary>
        public static string LoveStyleOf(GameState state, Student s)
        {
            if (s == null) return "steady";
            var tr = NT(state, s);
            var sc = new int[RomanceCatalog.LoveStyles.Length];
            void T(int i, int w, params string[] ids) { foreach (var id in ids) if (tr.Contains(id)) sc[i] += w; }
            T(0, 3, "shy", "timid", "quiet"); T(0, 1, "overthinker", "loner", "humble");
            T(1, 3, "diligent", "planner"); T(1, 1, "serious", "perfectionist", "rule_follower", "attentive");
            T(2, 3, "sociable", "cheerful", "good_mood", "talkative", "expressive"); T(2, 1, "funny", "show_off", "social_media", "confident");
            T(3, 3, "sensitive_feelings", "jealous", "clingy"); T(3, 1, "overthinker", "clannish", "emotional", "anxious");
            T(4, 3, "calm", "promise_keeper", "patient", "steady"); T(4, 1, "fair", "honest", "forgiving", "considerate");
            T(5, 3, "sporty", "hyper", "easygoing"); T(5, 1, "rule_breaker", "impulsive", "brave", "easily_bored", "traveler");
            if (s.motives != null)
                foreach (int m in s.motives)
                {
                    string id = m >= 0 && m < GameCatalog.Motives.Length ? GameCatalog.Motives[m] : "";
                    if (id == "future" || id == "family") sc[1] += 3;
                    else if (id == "kin" || id == "fame") sc[2] += 2;
                    else if (id == "justice" || id == "ideology") sc[4] += 2;
                    else if (id == "thrill" || id == "flow") sc[5] += 2;
                    else if (id == "heart") sc[3] += 2;
                }
            string atm = SocialSystem.BuildFamilyTree(state, s)?.AtmosphereKey ?? "";
            if (atm == "strict_academic" || atm == "high_expectation") sc[1] += 2;

            int best = -1, bestScore = 0;
            for (int i = 0; i < sc.Length; i++)
                if (sc[i] > bestScore) { bestScore = sc[i]; best = i; }
            if (best < 0) best = (int)(Hash(state.seed ^ 0x51E7, s.id, 1) % (uint)sc.Length);
            return RomanceCatalog.LoveStyles[best];
        }

        static int StyleIndex(string style) => Math.Max(0, Array.IndexOf(RomanceCatalog.LoveStyles, style));

        // ================= เคมี =================

        /// <summary>เคมีพื้นฐาน −15..+25 จากความเข้ากันได้ บวกเคมีธาตุราศีและกรุ๊ปเลือดแบบเบา ๆ (ไม่กรอกก็ไม่ติดลบ)</summary>
        public static int Chemistry(GameState state, Student s)
        {
            int chem = (PeopleSystem.Compatibility(state, s) - 50) / 3;
            string pz = state.character?.Zodiac ?? "";
            if (!string.IsNullOrEmpty(pz))
            {
                string a = RomanceCatalog.ElementOf(pz), b = RomanceCatalog.ElementOf(NpcZodiac(state, s));
                if (a == b || (a == "fire" && b == "air") || (a == "air" && b == "fire") || (a == "earth" && b == "water") || (a == "water" && b == "earth"))
                    chem += 4;
            }
            if (PlayerBlood(state) == "AB")
            {
                var tr = NT(state, s);
                if (tr.Contains("curious") || tr.Contains("artsy")) chem += 3;
            }
            return Clamp(chem, -15, 25);
        }

        public static bool ZodiacSpark(GameState state, Student s)
        {
            string pz = state.character?.Zodiac ?? "";
            if (string.IsNullOrEmpty(pz)) return false;
            string a = RomanceCatalog.ElementOf(pz), b = RomanceCatalog.ElementOf(NpcZodiac(state, s));
            return a == b || (a == "fire" && b == "air") || (a == "air" && b == "fire") || (a == "earth" && b == "water") || (a == "water" && b == "earth");
        }

        /// <summary>แต้มความรู้สึกฝั่ง NPC ที่ได้จริง ปรับตามเคมี (ไม่มีแรงดึงดูดเชิงคนรัก = 0)</summary>
        static int Gain(GameState state, Student s, int baseGain)
        {
            if (baseGain <= 0 || !NpcAttractedToPlayer(state, s)) return 0;
            int g = baseGain * (40 + Chemistry(state, s)) / 40;
            if (PT(state, "good_looking")) g += Math.Max(1, g / 4);
            return Math.Max(1, g);
        }

        static void AddNpcFeel(GameState state, Student s, RomanceLink l, int delta)
        {
            if (l == null || delta == 0) return;
            if (delta > 0)
            {
                // ความรู้สึกวิ่งนำความสนิทไปไกลไม่ได้
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                int cap = Math.Min(100, (rel?.close ?? 0) + 30);
                if (l.npcFeel >= cap) return;
                l.npcFeel = Math.Min(cap, l.npcFeel + delta);
            }
            else l.npcFeel = Clamp(l.npcFeel + delta, 0, 100);
        }

        static void AddPlayerFeel(GameState state, RomanceLink l, int delta)
        {
            if (l == null || delta == 0) return;
            int before = l.playerFeel;
            l.playerFeel = Clamp(l.playerFeel + delta, 0, 100);
            if (before < RomanceCatalog.CrushFeel && l.playerFeel >= RomanceCatalog.CrushFeel) l.crushSince = state.clock.Turn;
        }

        static void AddAffection(RomanceLink l, int delta)
        {
            if (l == null) return;
            l.affection = Clamp(l.affection + delta, 0, 100);
        }

        // ================= สถานะ =================

        public static bool IsDating(GameState state, int studentId) => Link(state, studentId)?.stage == "dating";

        public static List<RomanceLink> Partners(GameState state)
        {
            var list = new List<RomanceLink>();
            var links = state?.romance?.links;
            if (links == null) return list;
            foreach (var l in links) if (l != null && l.stage == "dating" && S(state, l.studentId) != null) list.Add(l);
            return list;
        }

        /// <summary>ขั้นของหัวใจ: "" · crush (ผู้เล่นเผลอใจ) · npc_crush (เขาแอบชอบ) · talking (คนคุย) · dating · ex</summary>
        public static string StageOf(GameState state, Student s)
        {
            var l = s != null ? Link(state, s.id) : null;
            if (l == null) return "";
            if (l.stage == "dating" || l.stage == "ex") return l.stage;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            bool pc = l.playerFeel >= RomanceCatalog.CrushFeel;
            if (pc && l.playerFeel >= RomanceCatalog.TalkingFeel && l.npcFeel >= RomanceCatalog.TalkingFeel && (rel?.close ?? 0) >= 45) return "talking";
            if (pc) return "crush";
            if (l.npcFeel >= RomanceCatalog.NpcCrushFeel && NpcAttractedToPlayer(state, s)) return "npc_crush";
            return "";
        }

        static bool IsSeatmate(GameState state, Student s) => s != null && StudyPlan.SeatmateStudent(state)?.id == s.id;

        static bool SameRoom(GameState state, Student s) => s != null && s.room >= 0 && s.room == state.world.playerRoom;

        static bool SameClub(GameState state, Student s) =>
            s != null && !string.IsNullOrEmpty(s.club) && s.club == state.clubs?.playerClubId;

        static int HeartMemoryCount(Relation rel) => rel?.memories == null ? 0 : rel.memories.Count(m => m.kind == "heart");

        /// <summary>เพื่อนสนิทที่สุดของผู้เล่น (สนิท 65 ขึ้นไป) ที่ไม่ใช่คนที่ยกเว้น</summary>
        static Student BestieOfPlayer(GameState state, int exceptId = -1)
        {
            Relation best = null;
            foreach (var r in state.relations)
            {
                if (r == null || !r.known || r.student < 0 || r.student == exceptId || r.student == MeId(state) || r.close < 65) continue;
                var s = S(state, r.student);
                if (s == null || SocialSystem.IsGraduatedOrInactive(s) || IsDating(state, s.id)) continue;
                if (best == null || r.close > best.close) best = r;
            }
            return best != null ? S(state, best.student) : null;
        }

        // ================= บรรทัดอ่านใจบนการ์ดคน (ไม่มีตัวเลข) =================

        public static string CardSignal(GameState state, Student s)
        {
            if (!Enabled(state) || s == null || s.id == MeId(state)) return "";
            var l = Link(state, s.id);
            if (l == null) return "";
            string nick = GameText.Nick(s);
            if (l.stage == "dating")
            {
                if (!string.IsNullOrEmpty(l.wave) && l.wave != "sweet")
                    return Loc.Format("game.rom.sig.wave." + l.wave, nick);
                if (l.secret) return Loc.Format("game.rom.sig.dating_secret", nick);
                return SocialSystem.IsGraduatedOrInactive(s) ? Loc.Format("game.rom.sig.dating_far", nick) : Loc.Format("game.rom.sig.dating_open", nick);
            }
            if (l.stage == "ex")
            {
                var ro = Ensure(state);
                if (ro.heartbreakExId == s.id && ro.heartbreakStage == 1) return Loc.Format("game.rom.sig.ex.fresh", nick);
                return Loc.Format("game.rom.sig.ex." + (string.IsNullOrEmpty(l.exFlavor) ? "kind" : l.exFlavor), nick);
            }
            string stage = StageOf(state, s);
            if (stage == "talking") return Loc.Format("game.rom.sig.talking", nick);
            // อาการแอบชอบของเขา ผู้เล่นที่ช่างสังเกตจับได้เร็วกว่า
            int seeAt = PT(state, "observant") ? 30 : 40;
            bool npcLikes = l.npcFeel >= seeAt && NpcAttractedToPlayer(state, s);
            if (npcLikes && l.npcFeel >= 65) return Loc.Format("game.rom.sig.npc_strong", nick);
            if (npcLikes) return Loc.Format("game.rom.sig.npc." + LoveStyleOf(state, s), nick);
            if (stage == "crush")
                return FarGrade(state, s) ? Loc.Format("game.rom.sig.far_grade", nick) : Loc.Format("game.rom.sig.crush", nick);
            return "";
        }

        // ================= หัวข้อคุยสายหัวใจ =================

        public static List<SocialCatalog.TalkTopic> HeartTopicsFor(GameState state, Student s)
        {
            var list = new List<SocialCatalog.TalkTopic>();
            if (!Enabled(state) || s == null || s.id == MeId(state)) return list;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (rel == null || !rel.known) return list;
            var l = Link(state, s.id);
            var T = new Func<string, SocialCatalog.TalkTopic>(RomanceCatalog.FindHeartTopic);
            if (l?.stage == "ex")
            {
                list.Add(T("hrt_ex_checkin"));
                list.Add(T("hrt_ex_guilt"));
                if (HeartMemoryCount(rel) > 0) list.Add(T("hrt_memory"));
                return list;
            }
            bool warm = rel.close >= RomanceCatalog.HeartTopicClose
                || (l != null && (l.playerFeel >= RomanceCatalog.CrushFeel || l.npcFeel >= RomanceCatalog.NpcCrushFeel || l.stage == "dating" || l.isRedeemed || l.teaseSpark))
                || rel.protectedByPlayer || rel.protectedPlayer;
            // หัวข้อหยอดเบา ๆ ขึ้นตั้งแต่รู้จักกัน (ผู้เล่นเลือกกดเองเสมอ) ส่วนเรื่องลึกต้องสนิทหรือเริ่มมีใจก่อน
            list.Add(T("hrt_type"));
            list.Add(T("hrt_compliment"));
            list.Add(T("hrt_weekend"));
            list.Add(T("hrt_horoscope"));
            list.Add(T("hrt_bloodtype"));
            if (!warm) return list;
            list.Add(T("hrt_dream"));
            if (l?.stage == "dating") list.Add(T("hrt_future_us"));
            if (rel.peakHate >= HostilitySystem.RedeemPeakHate && rel.hate < HostilityCatalog.HateTiers[1].MinHate) list.Add(T("hrt_redeem_past")); // เคยเป็นปรปักษ์ ตอนนี้กลับมาระดับปกติ
            if (rel.protectedByPlayer || rel.protectedPlayer || s.depressed) list.Add(T("hrt_safe_harbor"));
            if ((l != null && (l.toxicity >= 25 || (l.stage == "dating" && rel.hate >= 20))) || (rel.hate >= 25 && l != null && l.playerFeel >= 20))
                list.Add(T("hrt_toxic_test"));
            if ((l != null && l.teaseSpark) || s.bullyArchetype == 4) list.Add(T("hrt_tease_flirt"));
            if (!string.IsNullOrEmpty(s.problem) || rel.npcStress >= 60) list.Add(T("hrt_worry"));
            if ((l != null && l.dateCount > 0) || HeartMemoryCount(rel) > 0) list.Add(T("hrt_memory"));
            return list;
        }

        public readonly struct TalkHook
        {
            public readonly string Replace;   // แทนคำตอบทั้งหมด (หัวข้อสายหัวใจ) · null = ใช้คำตอบเดิม
            public readonly string Append;    // ต่อท้ายคำตอบเดิม
            public TalkHook(string replace, string append) { Replace = replace; Append = append ?? ""; }
        }

        /// <summary>เรียกท้าย SocialSystem.ExecuteTalk ทุกครั้ง (คุยหัวข้อใดก็ได้)</summary>
        public static TalkHook OnTalk(GameState state, Student s, Relation rel, SocialCatalog.TalkTopic topic,
            int tone, int style, int mentionId, int mentionSlant, int reaction)
        {
            if (!Enabled(state) || s == null || rel == null) return new TalkHook(null, "");
            int turn = state.clock.Turn;
            string nick = GameText.Nick(s);
            string append = "";
            var l = Link(state, s.id);
            if (l != null)
            {
                if (l.stage == "dating" && l.lastContactTurn != turn) AddAffection(l, 1);
                l.lastContactTurn = turn;
            }

            // แถบที่ 3: ชมคนที่เราชอบให้เพื่อนสนิทของเขาฟัง คำชมลอยไปถึงหูเจ้าตัว + เพื่อนสนิทหลุดพิรุธ
            if (mentionId >= 0 && mentionSlant >= 70)
            {
                var m = S(state, mentionId);
                bool bestOf = m != null && (m.friend == s.id || s.friend == m.id || (CliqueSystem.FindEdge(state, s.id, m.id)?.bond ?? 0) >= 65);
                if (bestOf)
                {
                    var ml = Link(state, m.id);
                    if (ml != null && ml.playerFeel >= RomanceCatalog.CrushFeel) AddNpcFeel(state, m, ml, Gain(state, m, 3));
                    if (ml != null && ml.npcFeel >= RomanceCatalog.NpcCrushFeel && NpcAttractedToPlayer(state, m) && reaction >= 0)
                        append += " " + Loc.Format("game.rom.talk.bestie_hint", nick, GameText.Nick(m));
                }
            }

            bool heart = topic != null && topic.Category == "heart";
            if (!heart)
            {
                // คุยดี ๆ เป็นประจำ อีกฝ่ายอาจค่อย ๆ หวั่นไหวเองเงียบ ๆ (ฝั่งผู้เล่นไม่ขยับจนกว่าจะเลือกเอง)
                if (reaction >= 6 && rel.close >= 25 && NpcAttractedToPlayer(state, s) && !SocialSystem.IsGraduatedOrInactive(s))
                {
                    var lk = l ?? GetOrCreate(state, s.id);
                    AddNpcFeel(state, s, lk, Gain(state, s, reaction >= 22 ? 2 : 1));
                }
                DiscoveryOnTalk(state, s, rel, false, false, reaction >= 22 ? "great" : reaction >= 6 ? "good" : "awkward");
                return new TalkHook(null, append);
            }

            var link = GetOrCreate(state, s.id);
            link.lastContactTurn = turn;
            string styleId = LoveStyleOf(state, s);
            int si = StyleIndex(styleId);
            bool attracted = NpcAttractedToPlayer(state, s);
            var npcTr = NT(state, s);

            // ---------- แฟนเก่า ----------
            if (topic.Id == "hrt_ex_checkin" || topic.Id == "hrt_ex_guilt")
            {
                var ro = Ensure(state);
                bool fresh = ro.heartbreakExId == s.id && ro.heartbreakStage == 1;
                if (topic.Id == "hrt_ex_guilt")
                {
                    rel.trust = Clamp(rel.trust - 4, 0, 100);
                    rel.npcPain = Clamp(rel.npcPain + 8, 0, 100);
                    link.npcFeel = Clamp(link.npcFeel - 8, 0, 100);
                    if (ro.heartbreakExId == s.id && ro.heartbreakStage >= 1) ro.heartbreakNextTurn += 2;
                    if (link.exFlavor == "lingering") link.exFlavor = "shattered";
                    return new TalkHook(Loc.Format("game.rom.talk.ex_guilt", nick), append);
                }
                if (fresh)
                {
                    ro.heartbreakNextTurn += 2; // ทักไปตอนแผลยังสด ยิ่งยืดเวลาเจ็บ
                    TurnEngine.AddHappiness(state.player, -2);
                    return new TalkHook(Loc.Format("game.rom.talk.ex_checkin.fresh", nick), append);
                }
                if (link.exFlavor == "shattered" && rel.trust < 40)
                    return new TalkHook(Loc.Format("game.rom.talk.ex_checkin.cold", nick), append);
                if (link.exFlavor != "shattered" && link.npcFeel >= 45 && state.clock.Turn - link.breakupTurn >= 9) link.reunionReady = true;
                return new TalkHook(Loc.Format("game.rom.talk.ex_checkin.warm", nick), append);
            }

            // ---------- ความเข้ากันของน้ำเสียงและวิธีพูดกับบุคลิกรัก ----------
            int fit = 0;
            if (tone <= 30 && style <= 52) fit += si == 0 || si == 3 ? 8 : 3;          // นุ่มนวลรับฟัง + สุภาพ
            else if (tone <= 68 && style <= 52) fit += si == 2 || si == 5 ? 6 : 2;    // สบาย ๆ เป็นกันเอง
            else if (tone > 68) fit -= si == 5 || si == 0 ? 8 : 4;                    // กดดันจริงจัง
            if (style > 77) fit -= rel.closeStatus == "sworn_friend" || rel.close >= 80 ? 2 : 10;  // หยาบโลน
            else if (style > 52) fit -= rel.peakClose >= 70 ? 0 : 4;                   // กูมึง ทำบรรยากาศสะดุด เว้นแต่ซี้กันมาก่อน
            if (rel.npcStress >= 60 && tone <= 30) fit += 4;

            // นิสัยและกรุ๊ปเลือดของผู้เล่น
            if (PT(state, "confident") || PT(state, "expressive")) fit += 2;
            if (PT(state, "shy") && tone > 30) fit -= 2;
            if (PT(state, "funny") && (si == 2 || si == 5)) fit += 2;
            if ((PT(state, "listener") || PT(state, "kind")) && topic.Id == "hrt_worry") fit += 6;
            if (PlayerBlood(state) == "A" && tone <= 30) fit += 2;
            if (PlayerBlood(state) == "AB" && topic.IsDeep) fit += 3;
            bool mu = PT(state, "superstitious") || npcTr.Contains("superstitious");
            if (mu && (topic.Id == "hrt_horoscope" || topic.Id == "hrt_bloodtype")) fit += 5;
            if (topic.Id == "hrt_horoscope" && ZodiacSpark(state, s)) fit += 4;
            if (topic.Id == "hrt_worry")
            {
                if (!string.IsNullOrEmpty(s.problem)) { fit += 6; rel.npcStress = Clamp(rel.npcStress - 8, 0, 100); }
            }
            if (topic.Id == "hrt_future_us" && link.stage == "dating") { fit += 4; AddAffection(link, 3); }
            if (topic.Id == "hrt_redeem_past")
            {
                rel.hate = Math.Max(0, rel.hate - 10);
                link.isRedeemed = true;
                fit += 6;
                HostilitySystem.EvaluateHateStatus(state, s, rel);
            }
            if (topic.Id == "hrt_safe_harbor")
            {
                rel.npcPain = Math.Max(0, rel.npcPain - 14);
                rel.npcHappiness = Clamp(rel.npcHappiness + 10, 0, 100);
                if (s.depressed) HostilitySystem.RecoverNpc(s, rel);
                fit += 7;
            }
            if (topic.Id == "hrt_toxic_test")
            {
                link.toxicity = Clamp(link.toxicity + 14, 0, 100);
                rel.hate = Clamp(rel.hate + 6, 0, 100);
                HostilitySystem.EvaluateHateStatus(state, s, rel);
                fit += 2;
            }
            if (topic.Id == "hrt_tease_flirt")
            {
                link.teaseSpark = true;
                fit += s.bullyArchetype == 4 ? 8 : 3;
            }
            if (link.stage == "dating") fit += 4;
            if (rel.close < 20 && link.stage != "dating") fit -= 3;   // เพิ่งรู้จักกันก็หยอดแล้ว เสี่ยงเขินหรือเงิบ

            int total = reaction / 3 + fit;
            string tier = total >= 12 ? "great" : total >= 2 ? "good" : "awkward";

            // ฝั่งผู้เล่นเลือกเองว่าจะหยอด (Opt-in)
            AddPlayerFeel(state, link, topic.IsDeep ? 7 : 5);
            // ประชดหยั่งเชิงไม่ใช่การหยอด ความรู้สึกอีกฝ่ายไม่ขึ้น มีแต่ลด
            if (topic.Id == "hrt_toxic_test") { if (attracted) AddNpcFeel(state, s, link, -2); }
            else if (attracted)
                AddNpcFeel(state, s, link, tier == "great" ? Gain(state, s, 8) : tier == "good" ? Gain(state, s, 4) : -3);
            if (tier == "awkward" && link.stage == "dating") AddAffection(link, -2);
            if (tier == "great" && link.stage == "dating") AddAffection(link, 2);
            if (topic.Id != "hrt_toxic_test") DiscoveryOnTalk(state, s, rel, true, topic.IsDeep, tier);

            // หยอดคนอื่นต่อหน้าต่อตาตอนมีแฟนแล้ว แฟนระแวง
            foreach (var pl in Partners(state))
            {
                if (pl.studentId == s.id) continue;
                var ps = S(state, pl.studentId);
                bool visible = ps != null && (ps.room == s.room || (ps.cliqueId > 0 && ps.cliqueId == s.cliqueId) || (!string.IsNullOrEmpty(ps.club) && ps.club == s.club));
                pl.suspicion = Clamp(pl.suspicion + (visible ? 10 : 5), 0, 100);
                pl.suspectId = s.id;
                pl.leakPoints += visible ? 4 : 2;
            }

            // คำตอบ
            string reply;
            if (topic.Id == "hrt_horoscope")
            {
                string pz = state.character?.Zodiac ?? "";
                string nz = Loc.Get("cc.zodiac." + NpcZodiac(state, s));
                reply = string.IsNullOrEmpty(pz)
                    ? Loc.Format("game.rom.talk.horoscope.unknown", nick, nz)
                    : Loc.Format(ZodiacSpark(state, s) ? "game.rom.talk.horoscope.match" : "game.rom.talk.horoscope.clash", nick, Loc.Get("cc.zodiac." + pz), nz);
            }
            else if (topic.Id == "hrt_bloodtype")
            {
                string pb = PlayerBlood(state);
                reply = string.IsNullOrEmpty(pb)
                    ? Loc.Format("game.rom.talk.bloodtype.unknown", nick, NpcBlood(state, s))
                    : Loc.Format("game.rom.talk.bloodtype", nick, pb, NpcBlood(state, s));
            }
            else if (topic.Id == "hrt_toxic_test") reply = Loc.Format("game.rom.talk.toxic_test", nick);
            else if (!attracted && tier != "awkward") reply = Loc.Format("game.rom.talk.friend_vibe", nick);
            else if (FarGrade(state, s) && (l?.npcFeel ?? 0) < RomanceCatalog.TalkingFeel && tier != "awkward") reply = Loc.Format("game.rom.talk.far_grade", nick);
            else reply = Loc.Format("game.rom.talk." + tier + "." + styleId, nick);
            // ถามสเปก: ได้คำใบ้เรื่องเพศวิถีของอีกฝ่าย (ไม่บอกตรง ๆ)
            if (topic.Id == "hrt_type") reply += " " + OrientationHint(state, s, rel);

            return new TalkHook(reply, append);
        }

        // ================= กิจกรรม เดต และติว =================

        /// <summary>ชวนแบบ "ไปกันสองคน (เดต)" ได้ไหม (ตัวเลือกเสริมเสมอ)</summary>
        public static bool CanAskDate(GameState state, Student s)
        {
            if (!Enabled(state) || s == null || s.id == MeId(state)) return false;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (rel == null || !rel.known) return false;
            var l = Link(state, s.id);
            if (l?.stage == "ex") return false;
            return l?.stage == "dating" || rel.close >= RomanceCatalog.HeartTopicClose
                || (l != null && (l.playerFeel >= RomanceCatalog.CrushFeel || l.npcFeel >= RomanceCatalog.NpcCrushFeel));
        }

        /// <summary>เหตุผลที่ชวนเดตกับคนนี้ไม่ได้ตอนนี้ (บ้านแฟนสั่งห้าม) หรือ null</summary>
        public static string DateBlockReason(GameState state, Student s)
        {
            var l = s != null ? Link(state, s.id) : null;
            if (l != null && l.stage == "dating" && state.clock.Turn <= l.familyBanUntil)
                return Loc.Format(l.familyBanMine ? "game.rom.date.family_ban.mine" : "game.rom.date.family_ban", GameText.Nick(s));
            return null;
        }

        /// <summary>โอกาสตอบรับคำชวนเดตบวก/ลบจากความรู้สึกและบุคลิกรัก</summary>
        public static int DateAcceptBonus(GameState state, Student s, SocialCatalog.ActivityDef act)
        {
            var l = Link(state, s.id);
            int b = 0;
            if (l?.stage == "dating") b += 40;
            else if (!NpcAttractedToPlayer(state, s)) b -= 15;
            else if ((l?.npcFeel ?? 0) >= 40) b += 15;
            else if ((l?.npcFeel ?? 0) < 20) b -= 20;
            if (RomanceCatalog.StyleDates.TryGetValue(LoveStyleOf(state, s), out var fav) && fav.Contains(act.Id)) b += 10;
            if (l?.stage != "dating") b -= GapPenalty(state, s);
            return b;
        }

        /// <summary>ส่วนลดพลังงานของ "ที่ประจำของคู่เรา" (สัปดาห์ละครั้ง กันฟาร์ม)</summary>
        public static int RitualDiscountFor(GameState state, Student s, SocialCatalog.ActivityDef act)
        {
            if (!Enabled(state) || s == null || act == null) return 0;
            var l = Link(state, s.id);
            if (l == null || l.stage != "dating" || l.ritualId != act.Id || l.ritualWeek == state.clock.week) return 0;
            return RomanceCatalog.RitualDiscount;
        }

        /// <summary>เรียกตอนนัดกิจกรรมสำเร็จ (ใช้ส่วนลดที่ประจำไปแล้วในสัปดาห์นี้)</summary>
        public static void OnActivityScheduled(GameState state, Student s, SocialCatalog.ActivityDef act, bool usedRitualDiscount)
        {
            var l = s != null ? Link(state, s.id) : null;
            if (l == null) return;
            l.lastContactTurn = state.clock.Turn;
            if (usedRitualDiscount) l.ritualWeek = state.clock.week;
        }

        /// <summary>เรียกท้าย SocialSystem.ResolveActivity: เปลี่ยนกิจกรรมเพื่อนเป็นโมเมนต์ใจเต้นหรือเดต</summary>
        public static void OnActivityResolved(GameState state, Student s, SocialCatalog.ActivityDef act, bool isDate, bool great, bool rough)
        {
            if (!Enabled(state) || s == null || act == null) return;
            int turn = state.clock.Turn;
            var ro = Ensure(state);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            var l = Link(state, s.id);

            // ทำกิจกรรมซ้ำรอยที่ประจำของแฟนเก่ากับคนอื่นตอนแผลยังไม่หาย
            if (ro.heartbreakExId >= 0 && ro.heartbreakExId != s.id && (ro.heartbreakStage == 1 || ro.heartbreakStage == 2))
            {
                var exl = Link(state, ro.heartbreakExId);
                if (exl != null && exl.ritualId == act.Id)
                {
                    TurnEngine.AddHappiness(state.player, -3);
                    Feed(state, "game.rom.feed.ritual_echo", "s:" + ro.heartbreakExId, "k:game.soc.act." + act.Id);
                }
            }

            // ไปทำกิจกรรมสองต่อสองกับคนอื่นถี่ ๆ ตอนมีแฟน แฟนระแวง (นับเฉพาะคนที่แฟนมองว่าอาจเป็นคู่แข่ง)
            foreach (var pl in Partners(state))
            {
                if (pl.studentId == s.id) continue;
                bool romantic = isDate || (l != null && (l.playerFeel >= RomanceCatalog.CrushFeel || l.stage == "ex"));
                if (!romantic && (!act.IsOutOfSchool || !NpcAttractedToPlayer(state, s))) continue;
                var ps = S(state, pl.studentId);
                bool visible = ps != null && (ps.room == s.room || (!string.IsNullOrEmpty(ps.club) && ps.club == s.club) || (ps.cliqueId > 0 && ps.cliqueId == s.cliqueId));
                pl.suspicion = Clamp(pl.suspicion + (isDate ? 15 : romantic ? 8 : 4) + (visible ? 6 : 0), 0, 100);
                pl.suspectId = s.id;
                pl.leakPoints += isDate ? 8 : 3;
            }

            bool attracted = NpcAttractedToPlayer(state, s);
            if (l == null)
            {
                // เพื่อนที่ไม่เคยมีหัวใจเกี่ยวข้อง: ถ้าสนุกมากและเคมีดี อีกฝ่ายอาจหวั่นไหวเงียบ ๆ
                if (!isDate && great && attracted && (rel?.close ?? 0) >= 30)
                    AddNpcFeel(state, s, GetOrCreate(state, s.id), Gain(state, s, 1));
                if (!isDate) return;
                l = GetOrCreate(state, s.id);
            }
            bool heartLink = isDate || l.stage == "dating" || l.playerFeel >= RomanceCatalog.CrushFeel || (l.npcFeel >= RomanceCatalog.NpcCrushFeel && attracted);
            if (!heartLink || l.stage == "ex") return;

            l.lastContactTurn = turn;
            string style = LoveStyleOf(state, s);
            int fit = 0;
            if (RomanceCatalog.StyleDates.TryGetValue(style, out var favs) && favs.Contains(act.Id)) fit += 4;
            bool traitSpark = false;
            foreach (var kv in RomanceCatalog.TraitDates)
                if (PT(state, kv.Key) && kv.Value.Contains(act.Id)) { fit += 3; traitSpark = true; break; }
            if (PlayerBlood(state) == "B" && RomanceCatalog.FunDates.Contains(act.Id)) fit += 2;

            if (isDate) AddPlayerFeel(state, l, 6);
            if (rough) AddNpcFeel(state, s, l, -3);
            else AddNpcFeel(state, s, l, Gain(state, s, (isDate ? 6 : 3) + fit / 2 + (great ? 3 : 0)));

            string actKey = "k:game.soc.act." + act.Id;
            if (l.stage == "dating")
            {
                AddAffection(l, rough ? -4 : 4 + fit / 2);
                if (l.wave == "sulk" || l.wave == "distant") SetWave(state, s, l, "sweet");
                if (!rough && (isDate || act.IsOutOfSchool))
                {
                    l.dateCount++;
                    l.lastDateTurn = turn;
                    if (l.promiseDateBy >= 0) l.promiseDateBy = -1;
                    l.dateLog.Add(act.Id);
                    if (l.dateLog.Count > 30) l.dateLog.RemoveAt(0);
                    if (l.dateCount == 1)
                        RecordHeart(state, rel, "first_date", 34, "game.rom.mem.first_date", "s:" + s.id, actKey);
                    else if (great)
                        RecordHeart(state, rel, "date", 26, "game.rom.mem.date", "s:" + s.id, actKey);
                    // ที่ประจำของคู่เรา: ไปที่เดิมครบ 3 ครั้ง
                    if (string.IsNullOrEmpty(l.ritualId) && l.dateLog.Count(x => x == act.Id) >= RomanceCatalog.RitualDates)
                    {
                        l.ritualId = act.Id;
                        RecordHeart(state, rel, "ritual", 30, "game.rom.mem.ritual", "s:" + s.id, actKey);
                        Feed(state, "game.rom.feed.ritual_new", "s:" + s.id, actKey);
                    }
                    else if (l.ritualId == act.Id)
                    {
                        TurnEngine.AddHappiness(state.player, 3);
                        state.player.fatigue = Clamp(state.player.fatigue - 4, 0, 100);
                    }
                }
                // แฟนลับทำกิจกรรมคู่โจ๋งครึ่มในโรงเรียน เสี่ยงหลุดเข้าวงซุบซิบ
                if (l.secret && !act.IsOutOfSchool) l.leakPoints += 12;
            }
            else if (isDate && !rough && l.dateCount == 0)
            {
                l.dateCount++;
                l.lastDateTurn = turn;
                RecordHeart(state, rel, "first_date", 28, "game.rom.mem.first_date", "s:" + s.id, actKey);
            }
            else if (isDate && !rough) { l.dateCount++; l.lastDateTurn = turn; }

            if (rough) return;
            if (fit >= 3 && (traitSpark || isDate))
            {
                TurnEngine.AddHappiness(state.player, 2);
                Feed(state, "game.rom.feed.spark", "s:" + s.id, actKey);
                return;
            }
            // บรรยากาศเปลี่ยน: เกมเดิมแต่ใจเต้นกว่าเดิม
            string momentKey = (act.IsOutOfSchool ? "game.rom.feed.moment.date." : "game.rom.feed.moment.in.") + act.Id;
            if (!Loc.TryGetIn(Loc.Current, momentKey, out _))
                momentKey = act.IsOutOfSchool ? "game.rom.feed.moment.date" : "game.rom.feed.moment.in";
            Feed(state, momentKey, "s:" + s.id, actKey);
        }

        /// <summary>เรียกท้าย SocialSystem.TryTutorWithOffer: ชวนติวพร้อมเลี้ยงขนม/ข้าวกลายเป็นเดตหน้าสมุดเรียน</summary>
        public static void OnTutor(GameState state, Student s, string offerId, int subjectIndex)
        {
            if (!Enabled(state) || s == null) return;
            var l = Link(state, s.id);
            if (l == null) return;
            l.lastContactTurn = state.clock.Turn;
            bool treat = offerId == "snack" || offerId == "meal";
            bool heartLink = l.stage == "dating" || l.playerFeel >= RomanceCatalog.CrushFeel;
            if (!heartLink || !treat)
            {
                if (l.stage == "dating") AddAffection(l, 2);
                return;
            }
            AddPlayerFeel(state, l, 3);
            AddNpcFeel(state, s, l, Gain(state, s, 4 + (LoveStyleOf(state, s) == "future" ? 2 : 0)));
            if (l.stage == "dating") AddAffection(l, 3);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            string subj = "k:game.subject." + GameCatalog.Subjects[Clamp(subjectIndex, 0, GameCatalog.Subjects.Length - 1)];
            if (rel?.memories == null || !rel.memories.Any(m => m.kind == "heart" && m.topicId == "tutor_date"))
                RecordHeart(state, rel, "tutor_date", 24, "game.rom.mem.tutor_date", "s:" + s.id, subj);
            Feed(state, "game.rom.feed.tutor_date", "s:" + s.id, subj);
        }

        /// <summary>แฟนช่วยติวให้ฟรีแม้วันที่เงินช็อต</summary>
        public static bool PartnerTutorsFree(GameState state, Student s) =>
            Enabled(state) && s != null && IsDating(state, s.id);

        /// <summary>ผู้เล่นช่วยเขา (ติวให้ / รับฟังปัญหาชีวิต) ในวันที่ใจพัง ความรู้สึกพิเศษขยับแรงกว่าวันปกติ</summary>
        public static void OnPlayerHelped(GameState state, Student s, bool crisis)
        {
            if (!Enabled(state) || s == null) return;
            var l = Link(state, s.id);
            if (l == null && !NpcAttractedToPlayer(state, s)) return;
            l = l ?? GetOrCreate(state, s.id);
            l.lastContactTurn = state.clock.Turn;
            AddNpcFeel(state, s, l, Gain(state, s, crisis ? 6 : 3));
            if (l.stage == "dating") AddAffection(l, crisis ? 6 : 3);
        }

        // ================= คำชวนฝั่งหัวใจ (ต่อจาก NpcInviteSystem) =================

        public static NpcInvite PickInvite(GameState state, Random rng, HashSet<int> used, int turn)
        {
            if (!Enabled(state)) return null;
            var ro = Ensure(state);
            var p = state.player;
            var soc = state.social;
            var cands = new List<(NpcInvite inv, int w)>();
            bool birthday = BirthdayDue(state) && ro.birthdayYear != AcademicYear(state);
            foreach (var l in ro.links)
            {
                var s = S(state, l.studentId);
                if (s == null || used.Contains(s.id) || turn - s.lastInviteTurn < 3) continue;
                if (l.stage == "dating")
                {
                    if (birthday) cands.Add((new NpcInvite { kind = "birthday", studentId = s.id, reason = "known", turn = turn }, 400));
                    bool low = (soc?.burnoutActive ?? false) || p.happiness < 40 || p.fatigue >= 70;
                    if (low && l.wave != "pause" && l.wave != "sulk")
                        cands.Add((new NpcInvite { kind = "comfort", studentId = s.id, reason = "known", turn = turn }, 70));
                    var act = PickDateActivity(state, s);
                    // แฟนชวนเดตเมื่อห่างจากเดตล่าสุด 2 สัปดาห์ขึ้นไป (ไม่ทวงเวลาจุกจิกทุกวัน)
                    if (act != null && l.wave != "pause" && turn - l.lastDateTurn >= 6 && DateBlockReason(state, s) == null
                        && SocialSystem.ActivityBlockReason(state, s, act) == null)
                        cands.Add((new NpcInvite { kind = "date_ask", studentId = s.id, activityId = act.Id, reason = "known", turn = turn },
                            25 + (SocialSystem.IsGraduatedOrInactive(s) ? 25 : 0) + (turn - l.lastContactTurn >= 4 ? 15 : 0)));
                }
                else if (l.stage == "" && NpcAttractedToPlayer(state, s) && PlayerOpenTo(state, s) && NpcMayInitiate(state, s) && !SocialSystem.IsGraduatedOrInactive(s))
                {
                    if (birthday && l.npcFeel >= 55)
                        cands.Add((new NpcInvite { kind = "birthday", studentId = s.id, reason = "known", turn = turn }, 120));
                    if (l.npcFeel >= 40)
                        cands.Add((new NpcInvite { kind = "heart", studentId = s.id, reason = "known", turn = turn }, l.npcFeel / 2));
                }
            }
            if (cands.Count == 0) return null;
            int total = cands.Sum(c => Math.Max(1, c.w));
            int r = rng.Next(total);
            foreach (var c in cands)
            {
                r -= Math.Max(1, c.w);
                if (r < 0) return c.inv;
            }
            return cands[cands.Count - 1].inv;
        }

        /// <summary>โอกาสที่คำชวนฝั่งหัวใจจะเด้งในเทิร์นนี้</summary>
        public static int InviteChance(NpcInvite inv) =>
            inv.kind == "birthday" ? 100 : inv.kind == "comfort" ? 55 : inv.kind == "date_ask" ? 20 : 35;

        static SocialCatalog.ActivityDef PickDateActivity(GameState state, Student s)
        {
            var style = LoveStyleOf(state, s);
            var pool = new List<SocialCatalog.ActivityDef>();
            if (RomanceCatalog.StyleDates.TryGetValue(style, out var favs))
                foreach (var id in favs)
                {
                    var a = SocialCatalog.FindActivity(id);
                    if (a != null && a.IsOutOfSchool && a.MoneyCost <= state.player.money) pool.Add(a);
                }
            if (pool.Count == 0)
                foreach (var id in RomanceCatalog.FreeDates) pool.Add(SocialCatalog.FindActivity(id));
            pool.RemoveAll(a => a == null);
            if (pool.Count == 0) return null;
            return pool[(int)(Hash(state.seed ^ 0x3DA7, s.id, state.clock.Turn) % (uint)pool.Count)];
        }

        public static int InviteEnergyCost(GameState state, NpcInvite inv, Student s)
        {
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            var ep = SocialSystem.EvaluateTalkEnergy(state, s, rel);
            switch (inv.kind)
            {
                case "date_ask":
                    var act = SocialCatalog.FindActivity(inv.activityId);
                    return act != null ? Math.Max(1, SocialSystem.ActivityEnergyCost(ep, act) - RitualDiscountFor(state, s, act)) : ep.TalkEnergy;
                case "comfort":
                case "birthday":
                    return 0;
                default:
                    return ep.TalkEnergy;
            }
        }

        public static int InviteMoneyCost(NpcInvite inv) =>
            inv?.kind == "date_ask" ? (SocialCatalog.FindActivity(inv.activityId)?.MoneyCost ?? 0) : 0;

        public static string InviteBlockReason(GameState state, NpcInvite inv, Student s)
        {
            if (inv.kind != "date_ask") return null;
            var act = SocialCatalog.FindActivity(inv.activityId);
            if (act == null) return null;
            string ban = DateBlockReason(state, s);
            if (ban != null) return ban;
            // พลังงานและเงินไม่พอ ตรวจแยกจากค่าที่หักส่วนลดที่ประจำแล้ว
            int turn = state.clock.Turn;
            var soc = state.social;
            if (turn <= soc.detentionUntilTurn) return Loc.Get("game.soc.act.blocked_detention");
            if (turn <= soc.groundingUntilTurn) return Loc.Get("game.soc.act.blocked_grounding");
            if (SocialSystem.HasScheduledOutOfSchoolActivity(state)) return Loc.Get("game.soc.act.out_already_booked");
            return null;
        }

        public static string InviteTitle(GameState state, NpcInvite inv, Student s)
        {
            var act = SocialCatalog.FindActivity(inv.activityId);
            return Loc.Format("game.soc.invite.title." + inv.kind, GameText.Nick(s), act != null ? Loc.Get("game.soc.act." + act.Id) : "");
        }

        public static string InviteSpeech(GameState state, NpcInvite inv, Student s)
        {
            switch (inv.kind)
            {
                case "date_ask":
                    var act = SocialCatalog.FindActivity(inv.activityId);
                    string actName = act != null ? Loc.Get("game.soc.act." + act.Id) : "";
                    return Loc.Format(SocialSystem.IsGraduatedOrInactive(s) ? "game.rom.inv.say.date_ask_far" : "game.rom.inv.say.date_ask", actName);
                case "comfort": return Loc.Get("game.rom.inv.say.comfort");
                case "birthday": return Loc.Get("game.rom.inv.say.birthday");
                default: return Loc.Get("game.rom.inv.say.heart." + LoveStyleOf(state, s));
            }
        }

        public static string InviteEmoji(NpcInvite inv) =>
            inv.kind == "date_ask" ? (SocialCatalog.FindActivity(inv.activityId)?.Emoji ?? "💌")
            : inv.kind == "comfort" ? "🫶" : inv.kind == "birthday" ? "🎂" : "💌";

        public static NpcInviteSystem.InviteResult AcceptInvite(GameState state, NpcInvite inv)
        {
            var res = new NpcInviteSystem.InviteResult();
            var s = NpcInviteSystem.StudentOf(state, inv);
            if (s == null) { NpcInviteSystem.PopCurrent(state); return res; }
            string block = InviteBlockReason(state, inv, s);
            if (block != null) { res.Headline = block; return res; }
            int energy = InviteEnergyCost(state, inv, s);
            int money = InviteMoneyCost(inv);
            if (state.player.energy < energy) { res.Headline = Loc.Format("game.people.act.no_energy", energy); return res; }
            if (money > 0 && state.player.money < money) { res.Headline = Loc.Format("game.soc.act.no_money", GameText.Number(money)); return res; }

            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            SocialSystem.EnsureNpcMind(state, s, rel);
            var snap = Snap.Take(state, s);
            var p = state.player;
            int turn = state.clock.Turn;
            var l = GetOrCreate(state, s.id);
            string nick = GameText.Nick(s);
            p.energy -= energy;
            rel.known = true;
            rel.lastTalkTurn = turn;
            l.lastContactTurn = turn;
            if (p.socialActTurn != turn + 1) { p.socialActTurn = turn + 1; p.socialGroupMask = 0; }

            switch (inv.kind)
            {
                case "heart":
                    SocialSystem.AddClose(rel, 3);
                    rel.npcHappiness = Clamp(rel.npcHappiness + 4, 0, 100);
                    AddNpcFeel(state, s, l, Gain(state, s, 2));
                    NpcLifeSystem.AddMood(s, 3);
                    TurnEngine.AddHappiness(p, 1);
                    res.Headline = Loc.Format("game.rom.inv.res.heart", nick);
                    break;
                case "date_ask":
                {
                    var act = SocialCatalog.FindActivity(inv.activityId);
                    if (act == null) break;
                    int disc = RitualDiscountFor(state, s, act);
                    if (money > 0) p.money -= money;
                    Ensure(state);
                    SocialSystem.Ensure(state).scheduledActivities.Add(new ScheduledActivity
                    {
                        studentId = s.id, activityId = act.Id, isOutOfSchool = true, scheduledTurn = turn,
                        moneyPaid = money, energyPaid = energy, isDate = true,
                    });
                    OnActivityScheduled(state, s, act, disc > 0);
                    AddAffection(l, 2);
                    res.Headline = Loc.Format("game.rom.inv.res.date_ask", nick, Loc.Get("game.soc.act." + act.Id));
                    break;
                }
                case "comfort":
                    TurnEngine.AddHappiness(p, 6);
                    p.fatigue = Clamp(p.fatigue - 8, 0, 100);
                    AddAffection(l, 3);
                    SocialSystem.AddClose(rel, 1);
                    res.Headline = Loc.Format("game.rom.inv.res.comfort", nick);
                    break;
                case "birthday":
                    TurnEngine.AddHappiness(p, 5);
                    Ensure(state).birthdayYear = AcademicYear(state);
                    if (l.stage == "dating") AddAffection(l, 4); else AddNpcFeel(state, s, l, Gain(state, s, 3));
                    SocialSystem.AddClose(rel, 2);
                    RecordHeart(state, rel, "birthday", 30, "game.rom.mem.birthday", "s:" + s.id);
                    res.Headline = Loc.Format("game.rom.inv.res.birthday", nick);
                    break;
            }
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            snap.Diff(state, res.Effects);
            // คำชวนเรื่องรักที่ตอบรับแล้วลงฟีดด้วย (เดตลงฟีดอีกทีตอนไปจริง)
            if (inv.kind != "date_ask") Feed(state, "game.rom.inv.res." + inv.kind, "s:" + s.id);
            res.Ok = true;
            NpcInviteSystem.PopCurrent(state);
            return res;
        }

        public static void OnInviteDeclined(GameState state, NpcInvite inv)
        {
            var s = NpcInviteSystem.StudentOf(state, inv);
            var l = s != null ? Link(state, s.id) : null;
            if (l == null) return;
            switch (inv.kind)
            {
                case "heart": AddNpcFeel(state, s, l, -3); break;
                case "date_ask":
                    AddAffection(l, -4);
                    if (l.affection < 40) SetWave(state, s, l, "sulk");
                    break;
                case "comfort": AddAffection(l, -2); break;
                case "birthday": AddAffection(l, -3); break;
            }
        }

        // ================= วันเกิด (แปลงสัปดาห์ในเทอมเป็นเดือนโดยประมาณ) =================

        public static int AcademicYear(GameState state) => (StudyPlan.CurrentTermNumber(state) - 1) / 2 + 1;

        /// <summary>
        /// เทอม 1 ราว พ.ค.–ก.ย. · เทอม 2 ราว พ.ย.–มี.ค. (เดือนละ 4 สัปดาห์)
        /// เกิด ต.ค. อวยพรต้นเทอม 2 · เกิด เม.ย. อวยพรต้นเทอม 1 (ช่วงปิดเทอม)
        /// </summary>
        static bool BirthdayDue(GameState state)
        {
            var c = state.character;
            if (c == null || c.birthMonth < 1 || c.birthMonth > 12 || c.birthDay < 1) return false;
            int m = c.birthMonth;
            int inMonth = Math.Min(3, (c.birthDay - 1) / 8);
            int term, week;
            if (m >= 5 && m <= 9) { term = 1; week = (m - 5) * 4 + 1 + inMonth; }
            else if (m == 10) { term = 2; week = 1; }
            else if (m == 4) { term = 1; week = 1; }
            else { term = 2; week = (m >= 11 ? m - 11 : m + 1) * 4 + 1 + inMonth; }
            week = Clamp(week, 1, GameCatalog.TermWeeks);
            int w = StudyPlan.WeekInTerm(state);
            return StudyPlan.CurrentTermInYear(state) == term && w >= week && w <= week + 1;
        }

        // ================= ความทรงจำหัวใจ =================

        static void RecordHeart(GameState state, Relation rel, string topicId, int sentiment, string summaryKey, params string[] args)
        {
            if (rel == null) return;
            SocialSystem.RecordMemory(state, rel, "heart", topicId, "", 30, 30, -1, 50, sentiment, true, summaryKey, args);
        }

        /// <summary>ป้ายของความทรงจำบนการ์ด ("" = ไม่ใช่ความทรงจำหัวใจ)</summary>
        public static string MemoryTag(SocialMemory m) =>
            m == null || m.kind != "heart" ? "" : m.subParam == "warm" ? Loc.Get("game.rom.mem.tag_warm") : Loc.Get("game.rom.mem.tag");

        /// <summary>หลังเลิกกัน ความทรงจำชิ้นเดิมไม่หาย แต่ถูกเติมประโยคต่อท้ายที่พลิกอารมณ์</summary>
        public static string MemoryTail(GameState state, Student s, SocialMemory m)
        {
            if (m == null || m.kind != "heart" || s == null || m.subParam == "warm") return "";
            if (Link(state, s.id)?.stage != "ex") return "";
            string v = m.topicId == "tutor_date" ? "study"
                : m.topicId == "first_date" || m.topicId == "date" || m.topicId == "ritual" ? "date" : "other";
            return Loc.Get("game.rom.mem.tail." + v);
        }

        // ================= ที่นั่ง =================

        /// <summary>คีย์ข้อความห้ามย้ายที่นั่งกลับ (ครูจับแยก) หรือ null</summary>
        public static string SeatZoneBlockKey(GameState state, string zoneId)
        {
            var ro = state?.romance;
            if (ro == null || string.IsNullOrEmpty(ro.seatSplitZone) || state.clock.Turn > ro.seatSplitUntilTurn) return null;
            return zoneId == ro.seatSplitZone ? "game.rom.err.seat_split" : null;
        }

        // ================= เริ่มคบ และเลิกกัน =================

        static string OriginOf(GameState state, Student s, Relation rel)
        {
            var l = Link(state, s.id);
            if (l != null && (l.toxicity >= 35 || rel.hate >= 25)) return "toxic_hate_love";
            if ((l != null && l.isRedeemed) || (rel.peakHate >= HostilitySystem.RedeemPeakHate && rel.hate <= HostilitySystem.RedeemHateMax)) return "enemies_to_lovers";
            if (rel.protectedByPlayer || rel.protectedPlayer) return "protector_healer";
            if ((l != null && l.teaseSpark) || s.bullyArchetype == 4) return "teasing_crush";
            if (rel.closeStatus == "frenemy") return "frenemy";
            if (rel.closeStatus == "sworn_friend" || rel.closeStatus == "best_friend") return "sworn";
            if (IsSeatmate(state, s)) return "seatmate";
            if (s.grade > (state.Me?.grade ?? s.grade)) return "senior";
            int myW = state.character != null ? CreationRules.Wealth(state.character) : 3;
            string kind = state.MyRoom?.kind ?? "regular";
            if (Math.Abs(myW - s.wealth) >= 3 || ((kind == "ep" || kind == "stem") && s.wealth <= 2)) return "wealth";
            return "";
        }

        static void StartDating(GameState state, Student s, RomanceLink l, bool secret)
        {
            var ro = Ensure(state);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            int turn = state.clock.Turn;
            int me = MeId(state);

            l.rebound = ro.heartbreakExId != s.id && (ro.heartbreakStage == 1 || ro.heartbreakStage == 2);
            if (ro.heartbreakExId == s.id) { ro.heartbreakStage = 0; ro.heartbreakExId = -1; }
            l.origin = OriginOf(state, s, rel);
            l.stage = "dating";
            l.secret = secret || PartnerInCloset(state, s);   // แฟนที่ยังไม่เปิดตัวขอคบกันเงียบ ๆ ก่อนเสมอ
            l.datingSince = turn;
            l.lastContactTurn = turn;
            int originBonus = l.origin == "sworn" ? 15 : l.origin == "seatmate" ? 5 : 0;
            l.affection = Clamp(60 + (rel.trust - 50) / 4 + originBonus, 40, 85);
            l.wave = "sweet";
            l.waveTurn = turn;
            l.suspicion = 0;
            l.suspectId = -1;
            l.leakPoints = 0;
            l.exFlavor = "";
            l.cheating = false;
            l.cheatWithId = -1;
            l.playerFeel = Math.Max(l.playerFeel, 50);
            l.npcFeel = Math.Max(l.npcFeel, 55);
            l.dateLog.Clear();
            l.ritualId = "";
            l.goal = "";
            l.familyApproved = false;
            l.familyBanUntil = -1;
            l.familyBanMine = false;
            l.gapTeaseTurn = turn;
            l.gapFamilyDone = false;
            l.familyPromise = new PromiseRecord();
            l.memoryChoice = "";
            l.reunionReady = false;
            l.promiseDateBy = -1;
            if (l.origin == "frenemy") rel.respect = Clamp(rel.respect + 5, 0, 100);

            // ฝั่ง NPC
            var oldPartner = S(state, s.partnerId);
            if (oldPartner != null && oldPartner.id != me && oldPartner.partnerId == s.id) oldPartner.partnerId = -1;
            s.partnerId = me;
            s.crushId = -1;
            NpcLifeSystem.SetFeeling(state, s, "new_love", me);
            NpcLifeSystem.AddMood(s, 10);

            // เคยตกลงกับเพื่อนสนิทว่าจะเปิดทางให้ หรือแอบจีบลับหลังเพื่อน → เพื่อนรู้ทีหลังกลายเป็นแก้วร้าว
            var bestie = S(state, l.pactBestieId);
            if (bestie != null && (l.pactKind == "gave_way" || l.pactKind == "secret"))
            {
                var brel = PeopleSystem.FindStudentRelation(state, bestie.id);
                if (brel != null)
                {
                    brel.trust = Clamp(brel.trust - 30, 0, 100);
                    brel.close = Clamp(brel.close - 15, 0, 100);
                    brel.hadBrokenTrust = true;
                    SocialSystem.SyncRelationExtremesAndStatuses(state, bestie, brel);
                    Feed(state, "game.rom.feed.pact_broken", "s:" + bestie.id, "s:" + s.id);
                }
            }
            l.pactBestieId = -1;
            l.pactKind = "";

            // รักข้ามแก๊งคู่กัด ความระแวงนกสองหัวขยับ
            if (CliqueSystem.IsPlayerInRivalCliqueOf(state, s))
                state.social.doubleAgentSuspicion = Clamp(state.social.doubleAgentSuspicion + 8, 0, 100);

            Feed(state, secret ? "game.rom.feed.dating_secret" : "game.rom.feed.dating_open", "s:" + s.id);
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
        }

        /// <summary>เลิกกัน: flavor = kind (จบด้วยความเข้าใจ) · lingering (ยังค้างคา) · shattered (แก้วร้าว)</summary>
        static void EndRelationship(GameState state, Student s, RomanceLink l, string flavor, bool byPlayer)
        {
            var ro = Ensure(state);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            int turn = state.clock.Turn;
            int feelBefore = l.playerFeel;
            int datedTurns = l.datingSince >= 0 ? turn - l.datingSince : 0;

            l.stage = "ex";
            l.exFlavor = flavor;
            l.breakupTurn = turn;
            l.breakupByPlayer = byPlayer;
            l.secret = false;
            l.wave = "";
            l.goal = "";
            l.cheating = false;
            l.reunionReady = false;
            if (s.partnerId == MeId(state)) s.partnerId = -1;

            // หัวใจฝั่ง NPC ก็เจ็บจริง (ซึม เก็บตัว ผลการเรียนดรอปชั่วคราว)
            int hurt = flavor == "shattered" ? 25 : flavor == "lingering" ? 15 : 8;
            if (!byPlayer) hurt /= 2;
            rel.npcPain = Clamp(rel.npcPain + hurt, 0, 100);
            rel.npcHappiness = Clamp(rel.npcHappiness - hurt / 2, 0, 100);
            NpcLifeSystem.AddMood(s, -hurt / 2);
            s.stress = Clamp(s.stress + hurt / 2, 0, 100);
            if (byPlayer && hurt >= 15) s.diligence = Clamp(s.diligence - 6, 0, 100);
            if (flavor == "shattered")
            {
                rel.trust = Clamp(rel.trust - 25, 0, 100);
                rel.close = Clamp(rel.close - 15, 0, 100);
                rel.hadRift = true;
                if (byPlayer) rel.lastHurtTurn = turn;
                l.npcFeel = Math.Min(l.npcFeel, 10);
                l.playerFeel = Math.Min(l.playerFeel, 10);
                // คู่ในแก๊งเดียวกันเลิกกันไม่สวย แก๊งสั่นคลอน
                if (s.cliqueId > 0 && CliqueSystem.IsPlayerInClique(state, s.cliqueId))
                {
                    var c = CliqueSystem.FindClique(state, s.cliqueId);
                    if (c != null) c.cohesion = Clamp(c.cohesion - 8, 0, 100);
                }
            }
            else if (flavor == "lingering")
            {
                rel.close = Clamp(rel.close - 6, 0, 100);
                l.npcFeel = Clamp(l.npcFeel - 10, 0, 100);
                l.playerFeel = Clamp(l.playerFeel - 10, 0, 100);
            }
            else
            {
                rel.close = Clamp(rel.close - 3, 0, 100);
                l.npcFeel = Clamp(l.npcFeel - 25, 0, 100);
                l.playerFeel = Clamp(l.playerFeel - 20, 0, 100);
            }

            TurnEngine.AddHappiness(state.player, -((byPlayer ? 4 : 10) + (flavor == "shattered" ? 6 : 0)), 15);
            Feed(state, "game.rom.feed.breakup." + flavor, "s:" + s.id);

            // สามฤดูของการอกหัก (ยิ่งมีความทรงจำหัวใจและคบกันนาน แผลยิ่งลึก)
            if (feelBefore >= 30 || !byPlayer)
            {
                int mems = HeartMemoryCount(rel);
                int d1 = 5 + Math.Min(6, mems) + Math.Min(6, datedTurns / 15);
                if (PT(state, "good_memory")) d1 += 3;
                if (PT(state, "grudge")) d1 += 2;
                if (PT(state, "overthinker") || PT(state, "sensitive_feelings")) d1 += 2;
                if (PT(state, "resilient")) d1 -= 3;
                if (PT(state, "easygoing")) d1 -= 2;
                if (PT(state, "forgiving")) d1 -= 1;
                ro.heartbreakStage = 1;
                ro.heartbreakExId = s.id;
                ro.heartbreakNextTurn = turn + Clamp(d1, 3, 18);
            }
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
        }

        static int HeartbreakStage2Turns(GameState state)
        {
            int d = 6;
            if (PT(state, "good_memory")) d += 2;
            if (PT(state, "grudge")) d += 2;
            if (PT(state, "resilient")) d -= 2;
            if (PT(state, "easygoing") || PT(state, "forgiving")) d -= 1;
            var l = Link(state, state.romance.heartbreakExId);
            if (l?.memoryChoice == "drawer") d -= 3;
            if (l?.memoryChoice == "keep") d += 1;
            return Clamp(d, 3, 12);
        }

        static void SetWave(GameState state, Student s, RomanceLink l, string wave)
        {
            if (l.wave == wave) return;
            l.wave = wave;
            l.waveTurn = state.clock.Turn;
            if (wave == "sulk" || wave == "distant") Feed(state, "game.rom.feed." + wave, "s:" + s.id);
        }

        // ================= เดินเทิร์น =================

        /// <summary>เรียกจาก SocialSystem.OnTurnAdvance หลังอัปเดตจิตใจ NPC และก่อนสุ่มเหตุการณ์หลังกดเทิร์น</summary>
        public static void OnTurnAdvance(GameState state, Random rng)
        {
            var ro = Ensure(state);
            if (!Enabled(state))
            {
                ro.pending.Clear();
                return;
            }
            if (!state.placed || state.study?.graduated == true) return;
            int turn = state.clock.Turn;

            ro.links.RemoveAll(l => l == null || S(state, l.studentId) == null || l.studentId == MeId(state));
            // ฉากที่ค้างนานเกินไป (คนในฉากไม่อยู่แล้ว) ทิ้ง
            ro.pending.RemoveAll(sc => sc == null || RomanceCatalog.FindScene(sc.sceneId) == null || (sc.studentId >= 0 && S(state, sc.studentId) == null));

            foreach (var l in ro.links.ToList())
            {
                var s = S(state, l.studentId);
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (rel == null) continue;
                if (l.stage == "dating") DatingTick(state, s, rel, l, turn, rng);
                else
                {
                    int idle = turn - Math.Max(l.lastContactTurn, Math.Max(rel.lastTalkTurn, rel.lastHangoutTurn));
                    if (turn % 3 == 0)
                    {
                        if (l.stage == "" && idle > 9 && l.playerFeel > 0) l.playerFeel--;
                        if (idle > 6 && l.npcFeel > 0 && l.stage != "ex") l.npcFeel--;
                        // อยู่ในวงโคจรเดียวกันทุกวัน: เพื่อนข้างโต๊ะและเพื่อนชุมนุม
                        if (l.stage == "" && rel.close >= 30 && NpcAttractedToPlayer(state, s))
                        {
                            if (IsSeatmate(state, s)) AddNpcFeel(state, s, l, 1);
                            if (state.clock.day == 0 && SameClub(state, s)) AddNpcFeel(state, s, l, 1);
                        }
                    }
                    // คนที่แอบชอบเริ่มคบกับคนอื่นไปแล้ว
                    if (l.stage == "" && l.playerFeel >= 30 && s.partnerId >= 0 && s.partnerId != MeId(state) && !ro.firedOnce.Contains("taken@" + s.id + "@" + s.partnerId))
                    {
                        ro.firedOnce.Add("taken@" + s.id + "@" + s.partnerId);
                        AddPlayerFeel(state, l, -12);
                        TurnEngine.AddHappiness(state.player, -3);
                        Feed(state, "game.rom.feed.crush_taken", "s:" + s.id, "s:" + s.partnerId);
                    }
                }
            }

            HeartbreakTick(state, rng, turn);
            SeatSplitCheck(state, rng, turn);
            ResolveGoalsAndPromises(state, turn);
            NpcLoveLife(state, rng);
            DiscoveryTick(state, rng, turn);
            RollEvent(state, rng, turn);
            if (ro.firedOnce.Count > 200) ro.firedOnce.RemoveRange(0, ro.firedOnce.Count - 200);
        }

        /// <summary>
        /// แรงต้านของคู่ที่ห่างเกิน 2 ชั้นปี (เฉพาะคู่ที่เปิดตัวแล้ว)
        /// - เพื่อนแซว: ไม่เกิน 1 ครั้งต่อ 3 สัปดาห์ ความสุขลดนิดหน่อย คนขี้อายงอนง่ายกว่า
        /// - บ้านเป็นห่วง: ครั้งเดียวต่อการคบรอบนั้น บ้านของฝ่ายที่เป็นรุ่นน้องขอให้พักนัดเดต 1 สัปดาห์
        /// </summary>
        public static void GapResistance(GameState state, Student s, RomanceLink l, int turn, Random rng)
        {
            if (l.secret || !FarGrade(state, s) || SocialSystem.IsGraduatedOrInactive(s)) return;
            var p = state.player;
            bool partnerSenior = GradeDiff(state, s) > 0;
            int gapExtra = GradeGap(state, s) - RomanceCatalog.MaxGradeGap;
            if (turn - l.gapTeaseTurn >= RomanceCatalog.GapTeaseCooldownTurns && rng.Next(100) < 20 + gapExtra * 5)
            {
                l.gapTeaseTurn = turn;
                Feed(state, partnerSenior ? "game.rom.feed.gap_tease.senior" : "game.rom.feed.gap_tease.junior", "s:" + s.id);
                TurnEngine.AddHappiness(p, PT(state, "confident") ? -1 : -2);
                if (LoveStyleOf(state, s) == "shy") AddAffection(l, -2);
            }
            if (!l.gapFamilyDone && turn - l.datingSince >= 6 && rng.Next(100) < 15 + gapExtra * 5)
            {
                l.gapFamilyDone = true;
                l.familyBanMine = partnerSenior;
                l.familyBanUntil = Math.Max(l.familyBanUntil, turn + RomanceCatalog.GapFamilyBanTurns);
                Feed(state, partnerSenior ? "game.rom.feed.gap_family.mine" : "game.rom.feed.gap_family.theirs", "s:" + s.id);
                TurnEngine.AddHappiness(p, -3);
                AddAffection(l, -2);
            }
        }

        static void DatingTick(GameState state, Student s, Relation rel, RomanceLink l, int turn, Random rng)
        {
            var p = state.player;
            string style = LoveStyleOf(state, s);
            bool far = SocialSystem.IsGraduatedOrInactive(s);
            int contact = Math.Max(l.lastContactTurn, Math.Max(rel.lastTalkTurn, rel.lastHangoutTurn));
            int idle = turn - contact;
            int tolerate = style == "free" ? 9 : style == "clingy" ? 4 : RomanceCatalog.NoContactSulkTurns;
            if (far) tolerate += 3;
            if (PT(state, "clingy")) tolerate -= 1;

            if (l.wave == "pause")
            {
                // ขอเว้นระยะทบทวนใจ: ไม่ได้เลิก แต่พักนัดเดต 3 สัปดาห์
                if (turn - l.waveTurn >= 9)
                {
                    if (l.affection < 25) Queue(state, "npc_breakup", s.id, -1, 0);
                    else SetWave(state, s, l, "sweet");
                }
            }
            else if (idle <= 3)
            {
                AddAffection(l, PT(state, "clingy") && style == "clingy" ? 2 : 1);
                if (l.wave == "sulk" || l.wave == "distant") SetWave(state, s, l, "sweet");
            }
            else if (idle > tolerate)
            {
                AddAffection(l, style == "clingy" ? -3 : -2);
                if (l.wave != "jealous") SetWave(state, s, l, "sulk");
            }
            else if (!SameRoom(state, s) && idle > tolerate / 2 && l.wave == "sweet")
                SetWave(state, s, l, "distant");

            if (l.wave == "jealous" && turn - l.waveTurn >= 6 && l.suspicion < 20) SetWave(state, s, l, "sweet");

            // เซฟโซนประจำวัน: พยุงความสุขและคลายความเหนื่อย (ความสุขสูงช่วยรักษาพลังงานการเรียน)
            if ((l.wave == "sweet" || l.wave == "") && idle <= 6)
            {
                if (p.happiness < 60) TurnEngine.AddHappiness(p, 2);
                p.fatigue = Clamp(p.fatigue - 2, 0, 100);
            }

            l.suspicion = Clamp(l.suspicion - 2, 0, 100);

            GapResistance(state, s, l, turn, rng);

            // แฟนลับ: ยิ่งอยู่ห้องเดียวกันและปากไว ยิ่งเสี่ยงหลุด
            // แฟนที่ยังไม่เปิดตัวเรื่องเพศวิถีไม่มีวันถูกแฉ (เส้นแดง Romances.md ข้อ 4) เขาเปิดตัวเองเมื่อพร้อมเท่านั้น
            if (l.secret && !PartnerInCloset(state, s))
            {
                if (FarGrade(state, s)) l.leakPoints += 1;   // คู่ห่างหลายชั้นเดินด้วยกันทีไรคนก็หันมามอง
                l.leakPoints += 1 + (SameRoom(state, s) ? 1 : 0) + (PT(state, "gossip") || PT(state, "talkative") || PT(state, "impulsive") ? 1 : 0)
                    - (PT(state, "secret_keeper") ? 1 : 0) - (PT(state, "sly") ? 1 : 0);
                l.leakPoints = Math.Max(0, l.leakPoints);
                if (l.leakPoints >= 30 && rng.Next(100) < l.leakPoints - 20)
                {
                    l.secret = false;
                    l.leakPoints = 0;
                    Feed(state, "game.rom.feed.secret_leaked", "s:" + s.id);
                    AddAffection(l, style == "shy" || style == "future" ? -6 : style == "bright" ? 2 : -2);
                }
            }

            // รักเป็นพิษ (toxic_hate_love): ความเป็นพิษสูงทำให้ความสุขลดและเสี่ยงฉากปะทะรุนแรง
            if (l.toxicity >= 55)
            {
                TurnEngine.AddHappiness(p, -3);
                NpcLifeSystem.AddMood(s, -3);
                if (l.toxicity >= 75 && rng.Next(100) < 35 && !SocialSystem.PeopleWithCards(state).Contains(s.id))
                    Queue(state, "toxic_clash", s.id, -1, l.toxicity);
            }

            // รักข้ามแก๊งคู่กัด
            if (state.clock.day == 0 && CliqueSystem.IsPlayerInRivalCliqueOf(state, s))
                state.social.doubleAgentSuspicion = Clamp(state.social.doubleAgentSuspicion + 2, 0, 100);

            // อิทธิพลส่งผ่าน: คนรักสายตั้งใจเรียนพาอีกฝ่ายเอาจริงขึ้น (หรือพากันร่วง)
            if (turn % 6 == s.id % 6)
            {
                if (p.study >= 65) { s.diligence = Clamp(s.diligence + 3, 0, 100); s.study = Clamp(s.study + 1, 0, 98); }
                else if (p.study < 35) s.diligence = Clamp(s.diligence - 2, 0, 100);
            }

            // ความทรงจำหวนคืนตอนยังรักกัน
            if ((l.wave == "sweet" || l.wave == "") && turn - l.lastEchoTurn >= 9 && HeartMemoryCount(rel) > 0 && rng.Next(100) < 7)
            {
                l.lastEchoTurn = turn;
                TurnEngine.AddHappiness(p, 2);
                Feed(state, "game.rom.feed.echo_sweet", "s:" + s.id);
            }

            // สัญญาว่าจะพาไปเที่ยวหลังสอบ แล้วลืม
            if (l.promiseDateBy >= 0 && turn > l.promiseDateBy)
            {
                l.promiseDateBy = -1;
                AddAffection(l, -8);
                Feed(state, "game.rom.feed.promise_broken", "s:" + s.id);
            }

            // แฟนบางคนที่เอาตัวเองเป็นศูนย์กลางและความรู้สึกเริ่มจาง อาจแอบปันใจ
            if (!l.cheating && l.affection < 40 && l.npcFeel < 60 && rng.Next(100) < 3)
            {
                var tr = NT(state, s);
                if (tr.Contains("selfish") || tr.Contains("show_off") || tr.Contains("sly"))
                {
                    var other = CliqueSystem.EdgesOf(state, s.id).Where(e => e.bond >= 25)
                        .Select(e => S(state, CliqueSystem.OtherId(e, s.id)))
                        .FirstOrDefault(o => o != null && o.id != MeId(state) && NpcAttractedTo(state, s, o) && o.partnerId < 0);
                    if (other != null) { l.cheating = true; l.cheatWithId = other.id; }
                }
            }
        }

        static void HeartbreakTick(GameState state, Random rng, int turn)
        {
            var ro = state.romance;
            if (ro.heartbreakStage != 1 && ro.heartbreakStage != 2) return;
            var ex = S(state, ro.heartbreakExId);
            var l = Link(state, ro.heartbreakExId);
            if (ex == null || l == null) { ro.heartbreakStage = 0; ro.heartbreakExId = -1; return; }
            var p = state.player;
            bool sameRoom = SameRoom(state, ex);
            if (ro.heartbreakStage == 1)
            {
                // แผลสดกลางคาบเรียน: ใจไม่อยู่กับเนื้อกับตัว ยิ่งนั่งห้องเดียวกันยิ่งเสียสมาธิ
                TurnEngine.AddHappiness(p, sameRoom ? -2 : -1, 25);
                p.fatigue = Clamp(p.fatigue + (sameRoom ? 2 : 1), 0, 100);
            }
            else if (turn - l.lastEchoTurn >= 3 && rng.Next(100) < (sameRoom ? 14 : 8) && l.memoryChoice != "drawer")
            {
                l.lastEchoTurn = turn;
                TurnEngine.AddHappiness(p, -2, 30);
                Feed(state, "game.rom.feed.echo_pain", "s:" + ex.id);
            }
            if (turn < ro.heartbreakNextTurn) return;
            if (ro.heartbreakStage == 1)
            {
                ro.heartbreakStage = 2;
                ro.heartbreakNextTurn = turn + HeartbreakStage2Turns(state);
                return;
            }
            // วันที่มองตากันได้อีกครั้ง
            ro.heartbreakStage = 0;
            ro.heartbreakExId = -1;
            Feed(state, "game.rom.feed.heartbreak_healed", "s:" + ex.id);
            if (l.memoryChoice == "keep")
            {
                var rel = PeopleSystem.FindStudentRelation(state, ex.id);
                if (rel?.memories != null)
                    foreach (var m in rel.memories) if (m.kind == "heart") m.subParam = "warm";
            }
        }

        static void SeatSplitCheck(GameState state, Random rng, int turn)
        {
            var ro = state.romance;
            if (turn <= ro.seatSplitUntilTurn) return;
            var mate = StudyPlan.SeatmateStudent(state);
            if (mate == null || !IsDating(state, mate.id)) return;
            var st = state.study;
            if (st?.stances == null) return;
            bool chattyStrict = false;
            for (int i = 0; i < Math.Min(st.stances.Length, GameCatalog.Subjects.Length); i++)
            {
                if (st.stances[i] != StudyPlan.Chat) continue;
                var t = StudyPlan.TeacherOf(state, GameCatalog.Subjects[i]);
                if (t != null && t.temper == "strict") { chattyStrict = true; break; }
            }
            if (!chattyStrict || rng.Next(100) >= 30) return;

            string old = string.IsNullOrEmpty(st.seatZone) ? StudyPlan.SeatMiddle : st.seatZone;
            string target = old == StudyPlan.SeatFront ? StudyPlan.SeatBack : StudyPlan.SeatFront;
            if (!StudyPlan.TrySetSeatZone(state, target, out _))
            {
                target = old == StudyPlan.SeatMiddle ? StudyPlan.SeatBack : StudyPlan.SeatMiddle;
                if (!StudyPlan.TrySetSeatZone(state, target, out _)) return;
            }
            ro.seatSplitUntilTurn = turn + RomanceCatalog.SeatSplitCooldownTurns;
            ro.seatSplitZone = old;
            Queue(state, "seat_split", mate.id, -1, 0);
        }

        static void ResolveGoalsAndPromises(GameState state, int turn)
        {
            var reports = state.study?.reports;
            foreach (var l in Partners(state))
            {
                var s = S(state, l.studentId);
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                // สัญญากับบ้านแฟน
                var pr = l.familyPromise;
                if (pr != null && pr.kind == "partner_family" && !pr.resolved && turn >= pr.deadlineTurn)
                {
                    pr.resolved = true;
                    pr.kept = state.player.study >= pr.targetStudy;
                    if (pr.kept)
                    {
                        l.familyApproved = true;
                        AddAffection(l, 10);
                        Feed(state, "game.rom.feed.family_ok", "s:" + s.id);
                    }
                    else
                    {
                        l.familyBanUntil = turn + 12;
                        AddAffection(l, -4);
                        Feed(state, "game.rom.feed.family_fail", "s:" + s.id);
                    }
                }
                // เป้าหมายคู่: เทอมนี้ไม่ติด 0 หรือ ร
                if (l.goal == "clean_term" && reports != null)
                {
                    var rep = reports.LastOrDefault(r => r.term == l.goalTerm);
                    if (rep != null)
                    {
                        l.goal = "";
                        if (rep.cleanRecord)
                        {
                            AddAffection(l, 12);
                            SocialSystem.AddClose(rel, 4);
                            TurnEngine.AddHappiness(state.player, 5);
                            RecordHeart(state, rel, "goal_clean", 36, "game.rom.mem.goal_clean", "s:" + s.id);
                            Feed(state, "game.rom.feed.goal_ok", "s:" + s.id);
                        }
                        else
                        {
                            AddAffection(l, -5);
                            Feed(state, "game.rom.feed.goal_fail", "s:" + s.id);
                        }
                    }
                }
            }
        }

        // ================= ความรักของ NPC ด้วยกันเอง (สัปดาห์ละครั้ง วันจันทร์) =================

        static void NpcLoveLife(GameState state, Random rng)
        {
            var ro = state.romance;
            if (state.clock.day != 0 || ro.lastNpcLoveWeek == state.clock.week) return;
            ro.lastNpcLoveWeek = state.clock.week;
            var all = state.world.students;
            int me = MeId(state);
            int week = state.clock.week;

            // 1. คู่ที่คบกันอยู่ เลิกกันได้ราว 3% ต่อสัปดาห์
            foreach (var s in all)
            {
                if (s == null || s.id == me || s.partnerId < 0 || s.partnerId == me) continue;
                var b = S(state, s.partnerId);
                if (b == null || b.partnerId != s.id) { s.partnerId = -1; continue; }
                if (s.id > b.id) continue;
                bool gone = SocialSystem.IsGraduatedOrInactive(s) != SocialSystem.IsGraduatedOrInactive(b);
                if (Hash(state.seed ^ 0x6C0F, s.id, week) % 100u >= (gone ? 25u : 3u)) continue;
                s.partnerId = -1;
                b.partnerId = -1;
                var hurt = (Hash(state.seed, b.id, week) & 1u) == 0 ? b : s;
                var other = hurt == b ? s : b;
                if (string.IsNullOrEmpty(hurt.problem)) NpcLifeSystem.SetProblem(state, hurt, "heartbroken", other.id);
                NpcLifeSystem.AddMood(hurt, -15);
                hurt.stress = Clamp(hurt.stress + 10, 0, 100);
                NpcLifeSystem.AddGossip(state, "broke_up", s.id, b.id, -1);
            }

            // 2. แอบชอบและเริ่มคบกัน (สุ่มจากคนส่วนหนึ่งต่อสัปดาห์ ไม่วนทั้งโรงเรียน)
            int samples = Math.Max(10, all.Count / 30);
            for (int k = 0; k < samples; k++)
            {
                var s = all[rng.Next(all.Count)];
                if (s == null || s.id == me || s.partnerId >= 0 || SocialSystem.IsGraduatedOrInactive(s) || Orientation(state, s) == 3) continue;
                if (s.crushId >= 0)
                {
                    var t = S(state, s.crushId);
                    if (t == null || t.id == me || SocialSystem.IsGraduatedOrInactive(t)) { s.crushId = -1; continue; }
                    if (t.partnerId < 0 && NpcAttractedTo(state, t, s) && (CliqueSystem.FindEdge(state, s.id, t.id)?.bond ?? 0) >= 20 && rng.Next(100) < 25)
                    {
                        s.partnerId = t.id;
                        t.partnerId = s.id;
                        s.crushId = -1;
                        if (t.crushId == s.id) t.crushId = -1;
                        NpcLifeSystem.SetFeeling(state, s, "new_love", t.id);
                        NpcLifeSystem.SetFeeling(state, t, "new_love", s.id);
                        NpcLifeSystem.AddMood(s, 8);
                        NpcLifeSystem.AddMood(t, 8);
                        NpcLifeSystem.AddGossip(state, "new_couple", s.id, t.id, -1);
                    }
                    else if (rng.Next(100) < 60) s.crushId = -1;
                    continue;
                }
                foreach (var e in CliqueSystem.EdgesOf(state, s.id))
                {
                    if (e.bond < 25) continue;
                    var t = S(state, CliqueSystem.OtherId(e, s.id));
                    if (t == null || t.id == me || SocialSystem.IsGraduatedOrInactive(t) || Math.Abs(t.grade - s.grade) > RomanceCatalog.MaxGradeGap) continue;
                    if (!NpcAttractedTo(state, s, t) || rng.Next(100) >= 8) continue;
                    s.crushId = t.id;
                    if (rng.Next(100) < 15) NpcLifeSystem.AddGossip(state, "crush_rumor", s.id, t.id, -1);
                    break;
                }
            }
        }

        // ================= ปีการศึกษาใหม่ และวันจบ ม.6 =================

        /// <summary>เรียกจาก GradePromotionSystem หลังจัดห้องเรียนใหม่ทั้งโรงเรียน</summary>
        public static void OnNewAcademicYear(GameState state, int fromGrade, int toGrade)
        {
            if (!Enabled(state)) return;
            var ro = Ensure(state);
            foreach (var l in Partners(state))
            {
                var s = S(state, l.studentId);
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (SocialSystem.IsGraduatedOrInactive(s))
                {
                    Feed(state, "game.rom.feed.partner_graduated", "s:" + s.id);
                    continue;
                }
                bool same = SameRoom(state, s);
                if (l.goal == "same_room")
                {
                    l.goal = "";
                    if (same)
                    {
                        AddAffection(l, 12);
                        RecordHeart(state, rel, "goal_room", 36, "game.rom.mem.goal_room", "s:" + s.id);
                        Feed(state, "game.rom.feed.room_ok", "s:" + s.id);
                    }
                    else
                    {
                        AddAffection(l, -4);
                        Feed(state, "game.rom.feed.room_fail", "s:" + s.id);
                    }
                }
                else if (!same) Feed(state, "game.rom.feed.split_rooms", "s:" + s.id);
            }
            ro.seatSplitUntilTurn = -1;
            ro.seatSplitZone = "";
        }

        // ================= 4 เส้นทางความรักจากความขัดแย้งและการบูลลี่ (Hostility Patch Hooks) =================

        /// <summary>เมื่อผู้เล่นด่าหรือแกล้ง NPC: ป้อนเส้นทางรักเป็นพิษ (toxic_hate_love) หรือแกล้งเพราะชอบ (teasing_crush)</summary>
        public static void OnHostileAct(GameState state, Student s, Relation rel, int severity, bool isBully)
        {
            if (!Enabled(state) || s == null || rel == null || s.id == MeId(state)) return;
            var l = Link(state, s.id);
            if (l != null && (l.stage == "dating" || l.playerFeel >= 25 || l.npcFeel >= 25))
            {
                l.toxicity = Clamp(l.toxicity + 12 + severity * 10, 0, 100);
                if (l.stage == "dating")
                {
                    l.origin = "toxic_hate_love";
                    AddAffection(l, -(4 + severity * 4));
                    if (l.toxicity >= 65 && !HasPendingScene(state))
                        Queue(state, "toxic_clash", s.id, -1, l.toxicity);
                }
                return;
            }
            // แกล้งหยอกระดับเบาใส่สายปากแข็ง/ขี้แกล้ง -> มีโอกาสเกิด teasing_crush
            if (severity == 1 && !isBully && IsTeaser(state, s) && NpcAttractedToPlayer(state, s) && rel.hate < HostilitySystem.HateHostile)
            {
                OnTeaseExchange(state, s, rel);
            }
        }

        /// <summary>
        /// ฉากเส้นทางรักจากความขัดแย้ง เกิดได้เฉพาะคนที่รู้สึกเชิงคนรักกับผู้เล่นได้ ผู้เล่นเปิดรับ และไม่ใช่รุ่นพี่ที่ห่างเกิน 2 ชั้นปี
        /// ความรู้สึกฝั่งผู้เล่นไม่ขยับเอง (Opt-in) จะขยับก็ต่อเมื่อผู้เล่นเลือกตอบแบบเปิดใจในฉาก
        /// </summary>
        static bool CanOfferHeartScene(GameState state, Student s) =>
            NpcAttractedToPlayer(state, s) && PlayerOpenTo(state, s) && NpcMayInitiate(state, s) && !SocialSystem.IsGraduatedOrInactive(s)
            && !IsDating(state, s.id) && (s.partnerId < 0 || s.partnerId == MeId(state));

        /// <summary>เมื่อผู้เล่นขอโทษสำเร็จและเคยเกลียดกันหนัก (peakHate >= 45 -> hate <= 15): ปลดล็อก Enemies-to-Lovers</summary>
        public static void OnSincereApology(GameState state, Student s, Relation rel)
        {
            if (!Enabled(state) || s == null || rel == null || s.id == MeId(state)) return;
            if (rel.peakHate < HostilitySystem.RedeemPeakHate || rel.hate > HostilitySystem.RedeemHateMax) return;
            var l = Link(state, s.id);
            if (l != null) l.toxicity = Math.Max(0, l.toxicity - 25);
            if (!NpcAttractedToPlayer(state, s)) return;
            l = l ?? GetOrCreate(state, s.id);
            l.isRedeemed = true;
            AddNpcFeel(state, s, l, Gain(state, s, 12));
            string key = "enemies_spark:" + s.id;
            if (CanOfferHeartScene(state, s) && !Fired(state, key) && !HasPendingScene(state))
            {
                MarkFired(state, key);
                Queue(state, "enemies_spark", s.id, -1, rel.peakHate);
            }
        }

        /// <summary>เมื่อผู้เล่นออกหน้าช่วยปกป้อง NPC จากการโดนบูลลี่ -> ปลดล็อก Protector & Healer</summary>
        public static void OnProtectedNpc(GameState state, Student s, Relation rel) => ProtectorBond(state, s, rel, 1, 12);

        /// <summary>เมื่อ NPC ออกหน้าปกป้องหรือปลอบผู้เล่นตอนโดนบูลลี่/ซึมเศร้า -> ปลดล็อก Protector & Healer</summary>
        public static void OnProtectedByNpc(GameState state, Student s, Relation rel) => ProtectorBond(state, s, rel, 0, 8);

        static void ProtectorBond(GameState state, Student s, Relation rel, int playerProtected, int feel)
        {
            if (!Enabled(state) || s == null || rel == null || s.id == MeId(state) || !NpcAttractedToPlayer(state, s)) return;
            var l = GetOrCreate(state, s.id);
            AddNpcFeel(state, s, l, Gain(state, s, feel));
            string key = "protector_bond:" + s.id;
            if (CanOfferHeartScene(state, s) && !Fired(state, key) && !HasPendingScene(state))
            {
                MarkFired(state, key);
                Queue(state, "protector_bond", s.id, -1, playerProtected);
            }
        }

        /// <summary>คนที่เส้นทางแกล้งเพราะชอบเกิดได้: NPC สายขี้แกล้งปากแข็ง (bullyArchetype 4) หรือนิสัยชอบอวดหรือตลก</summary>
        public static bool IsTeaser(GameState state, Student s)
        {
            if (s == null) return false;
            if (s.bullyArchetype == 4) return true;
            var ts = PeopleSystem.EffectiveTraitsOf(state, s);
            return ts.Contains("show_off") || ts.Contains("funny");
        }

        /// <summary>เมื่อแลกฝีปาก/หยอกแรงกับ NPC สายปากแข็ง -> ปลดล็อก Teasing-to-Crush</summary>
        public static void OnTeaseExchange(GameState state, Student s, Relation rel)
        {
            if (!Enabled(state) || s == null || rel == null || s.id == MeId(state)) return;
            if (!IsTeaser(state, s)) return;
            if (!NpcAttractedToPlayer(state, s)) return;
            var l = GetOrCreate(state, s.id);
            l.teaseSpark = true;
            AddNpcFeel(state, s, l, Gain(state, s, 8));
            string key = "tease_confess:" + s.id;
            if (l.npcFeel >= 30 && CanOfferHeartScene(state, s) && !Fired(state, key) && !HasPendingScene(state))
            {
                MarkFired(state, key);
                Queue(state, "tease_confess", s.id, -1, 0);
            }
        }

        // ================= ตัวช่วย =================

        /// <summary>
        /// เรื่องความรักเป็นเรื่องของผู้เล่นเอง ขึ้นฟีดเสมอ ไม่โดนตัดตามโควตาเรื่องของคนรู้จักวันละ 3 เรื่อง
        /// ระหว่างจบฉาก ประโยคสรุปของฉากลงฟีดแทนเรื่องเริ่มคบ/เลิก/คบซ้อนที่ซ้ำกัน
        /// </summary>
        static void Feed(GameState state, string key, params string[] args)
        {
            if (s_inScene && (key.StartsWith("game.rom.feed.dating_") || key.StartsWith("game.rom.feed.breakup.") || key == "game.rom.feed.two_timing")) return;
            state.feed.Add(new FeedEntry
            {
                week = state.clock.week, day = state.clock.day,
                icon = "Heart", key = key, args = args ?? new string[0],
                prio = TurnEngine.FeedTierPlayer,
            });
            TurnEngine.TrimFeed(state);
        }

        /// <summary>เก็บค่าก่อนเปลี่ยน แล้วสรุปเป็นรายการผลแยกตามคน (ใช้กับกล่องผลแบบเดียวกับคำชวน)</summary>
        sealed class Snap
        {
            readonly List<(int id, int close, int trust, int respect, int hap)> _npc = new List<(int, int, int, int, int)>();
            int _hap, _money, _energy;

            public static Snap Take(GameState state, params Student[] people)
            {
                var sn = new Snap { _hap = state.player.happiness, _money = state.player.money, _energy = state.player.energy };
                foreach (var s in people)
                {
                    if (s == null) continue;
                    var r = PeopleSystem.FindStudentRelation(state, s.id);
                    sn._npc.Add((s.id, r?.close ?? 0, r?.trust ?? 0, r?.respect ?? 0, r?.npcHappiness ?? 0));
                }
                return sn;
            }

            public void Diff(GameState state, List<(int who, string dim, int delta)> fx)
            {
                void Add(int who, string dim, int d) { if (d != 0) fx.Add((who, dim, d)); }
                foreach (var (id, close, trust, respect, hap) in _npc)
                {
                    var r = PeopleSystem.FindStudentRelation(state, id);
                    if (r == null) continue;
                    Add(id, "close", r.close - close);
                    Add(id, "trust", r.trust - trust);
                    Add(id, "respect", r.respect - respect);
                    Add(id, "happiness", r.npcHappiness - hap);
                }
                Add(-1, "happiness", state.player.happiness - _hap);
                Add(-1, "money", state.player.money - _money);
                Add(-1, "energy", state.player.energy - _energy);
            }
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)a * 2246822519u ^ (uint)b * 3266489917u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return h;
            }
        }
    }
}
