using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    /// <summary>
    /// สมองการเลือกชุมนุมของ NPC (ผู้ออกแบบสั่งทำกลุ่ม A–C 2026-12-03):
    /// - ความชอบรายคน 10 แนวกิจกรรม จากกลุ่ม เฉดย่อย MBTI ความถนัด และรสนิยมส่วนตัว (ไม่ผูกรหัสชุมนุมในโค้ด)
    /// - จัดอันดับทุกชุมนุมที่เข้าได้ ตามเพื่อนสนิทและแก๊งตอนตัดสินใจจริง คัดตัวและวิชาเสริมตามสายเหมือนผู้เล่น
    /// - ความพอใจในชุมนุม (clubFit) อายุสมาชิก (clubYears) ความฮิตที่เปลี่ยนทุกปี และรางวัลแข่งขันปลายเทอม
    /// - วันจันทร์คาบชุมนุม: NPC ไปชุมนุม อารมณ์และความเครียดขยับตามความพอใจ ได้เพื่อนต่างห้อง
    /// </summary>
    public static partial class ClubSystem
    {
        // ================= ความชอบ 10 แนวกิจกรรม =================

        static readonly string[] Kinds =
            { "academic", "lab", "language", "boardgame", "craft_cook", "media", "music_stage", "politics", "sports", "volunteer" };

        static readonly Dictionary<string, int> KindIndex = Kinds.Select((k, i) => (k, i)).ToDictionary(x => x.k, x => x.i);

        //                                                        acad  lab  lang board craft media music polit sport volun
        static readonly Dictionary<string, float[]> GroupInterest = new Dictionary<string, float[]>
        {
            { "nerd",     new[] { 0.90f, 0.90f, 0.50f, 0.55f, 0.20f, 0.30f, 0.10f, 0.20f, 0.05f, 0.30f } },
            { "troll",    new[] { 0.10f, 0.20f, 0.30f, 0.90f, 0.50f, 0.70f, 0.50f, 0.30f, 0.40f, 0.10f } },
            { "jock",     new[] { 0.10f, 0.10f, 0.20f, 0.30f, 0.30f, 0.20f, 0.30f, 0.20f, 1.00f, 0.40f } },
            { "artist",   new[] { 0.20f, 0.20f, 0.40f, 0.30f, 0.80f, 0.90f, 0.90f, 0.10f, 0.10f, 0.30f } },
            { "activist", new[] { 0.40f, 0.20f, 0.50f, 0.20f, 0.20f, 0.60f, 0.40f, 1.00f, 0.20f, 0.90f } },
            { "ordinary", new[] { 0.35f, 0.30f, 0.40f, 0.50f, 0.60f, 0.50f, 0.50f, 0.25f, 0.50f, 0.40f } },
        };

        static readonly Dictionary<string, (string kind, float d)[]> SubTweaks = new Dictionary<string, (string, float)[]>
        {
            { "ord_survivor",     new[] { ("craft_cook", 0.20f) } },
            { "ord_trend",        new[] { ("media", 0.30f), ("music_stage", 0.30f) } },
            { "ord_observer",     new[] { ("boardgame", 0.20f), ("language", 0.20f) } },
            { "nerd_achiever",    new[] { ("academic", 0.30f) } },
            { "nerd_geek",        new[] { ("lab", 0.30f), ("boardgame", 0.20f) } },
            { "nerd_helper",      new[] { ("volunteer", 0.40f) } },
            { "troll_clown",      new[] { ("music_stage", 0.30f), ("media", 0.20f) } },
            { "troll_instigator", new[] { ("politics", 0.30f) } },
            { "troll_rebel",      new[] { ("music_stage", 0.30f), ("sports", 0.20f) } },
            { "jock_captain",     new[] { ("politics", 0.20f), ("volunteer", 0.10f) } },
            { "jock_competitor",  new[] { ("sports", 0.20f) } },
            { "jock_quota",       new[] { ("sports", 0.10f) } },
            { "art_dreamer",      new[] { ("craft_cook", 0.30f), ("language", 0.20f) } },
            { "art_stage",        new[] { ("music_stage", 0.40f) } },
            { "art_creator",      new[] { ("media", 0.40f) } },
            { "act_council",      new[] { ("politics", 0.30f) } },
            { "act_reformer",     new[] { ("politics", 0.20f), ("media", 0.20f) } },
            { "act_volunteer",    new[] { ("volunteer", 0.40f) } },
        };

        static readonly Dictionary<string, int> ClubIndex = new Dictionary<string, int>();

        static int ClubIndexOf(string clubId)
        {
            if (string.IsNullOrEmpty(clubId)) return -1;
            if (ClubIndex.Count != ClubCatalog.All.Count)
            {
                ClubIndex.Clear();
                for (int i = 0; i < ClubCatalog.All.Count; i++) ClubIndex[ClubCatalog.All[i].Id] = i;
            }
            return ClubIndex.TryGetValue(clubId, out int idx) ? idx : -1;
        }

        static string GroupKeyOf(Student s) =>
            s != null && s.group >= 0 && s.group < CreationCatalog.Groups.Length ? CreationCatalog.Groups[s.group] : "ordinary";

        static float[] ComputeInterest(GameState state, Student s)
        {
            string g = GroupKeyOf(s);
            var v = (float[])(GroupInterest.TryGetValue(g, out var baseV) ? baseV : GroupInterest["ordinary"]).Clone();

            string sub = CliqueSystem.EffectiveSubArchetype(state, s);
            if (!string.IsNullOrEmpty(sub) && SubTweaks.TryGetValue(sub, out var tweaks))
                foreach (var (kind, d) in tweaks) v[KindIndex[kind]] += d;

            string mbti = PeopleSystem.EffectiveMbtiOf(state, s) ?? "";
            if (mbti.Length >= 4)
            {
                void Add(float d, params string[] ks) { foreach (var k in ks) v[KindIndex[k]] += d; }
                if (mbti[0] == 'E') Add(0.15f, "music_stage", "sports", "politics", "media");
                else Add(0.15f, "academic", "lab", "boardgame", "craft_cook");
                if (mbti[1] == 'N') Add(0.10f, "media", "lab", "language");
                else Add(0.10f, "craft_cook", "sports", "volunteer");
                if (mbti[2] == 'F') Add(0.10f, "volunteer", "music_stage");
                else Add(0.10f, "academic", "boardgame", "politics");
            }

            // รสนิยมส่วนตัวคงที่ต่อคน: เด็กกลุ่มทั่วไปกระจายความชอบกว้างกว่า
            float spread = g == "ordinary" ? 0.40f : 0.25f;
            for (int k = 0; k < v.Length; k++)
            {
                uint h = Mix(unchecked((uint)state.seed * 2654435761u ^ (uint)s.id * 40503u ^ (uint)(k + 1) * 2246822519u));
                float taste = (h % 1000u) / 999f * 2f - 1f;
                v[k] = Math.Max(0f, Math.Min(1.3f, v[k] + taste * spread));
            }
            return v;
        }

        static float ComputeMbtiBoostForKind(string mbti, string activityKind)
        {
            if (string.IsNullOrEmpty(mbti) || mbti.Length < 4 || string.IsNullOrEmpty(activityKind)) return 0f;
            float boost = 0f;
            if (mbti[0] == 'E')
            {
                if (activityKind == "music_stage" || activityKind == "sports" || activityKind == "politics" || activityKind == "media") boost += 0.15f;
            }
            else
            {
                if (activityKind == "academic" || activityKind == "lab" || activityKind == "boardgame" || activityKind == "craft_cook") boost += 0.15f;
            }
            if (mbti[1] == 'N')
            {
                if (activityKind == "media" || activityKind == "lab" || activityKind == "language") boost += 0.10f;
            }
            else
            {
                if (activityKind == "craft_cook" || activityKind == "sports" || activityKind == "volunteer") boost += 0.10f;
            }
            if (mbti[2] == 'F')
            {
                if (activityKind == "volunteer" || activityKind == "music_stage") boost += 0.10f;
            }
            else
            {
                if (activityKind == "academic" || activityKind == "boardgame" || activityKind == "politics") boost += 0.10f;
            }
            return boost;
        }

        // ================= ชุมนุม "เหมาะกับคุณ" สำหรับผู้เล่น (ใช้โมเดลเดียวกับ NPC) =================

        public sealed class RecommendedClub
        {
            public ClubCatalog.ClubDef Def;
            public string ReasonKey;
            public string ReasonArg;
            public float Score;
        }

        /// <summary>
        /// คำนวณชุมนุมที่เหมาะกับผู้เล่น (สูงสุด maxCount ชุมนุม) โดยใช้โมเดลความชอบเดียวกับ NPC
        /// พิจารณาจากกลุ่มตัวละคร MBTI ความถนัดรายวิชา สายการเรียน และเพื่อนสนิท พร้อมคืนคีย์เหตุผลสั้น ๆ
        /// </summary>
        public static List<RecommendedClub> RecommendClubsForPlayer(
            GameState state,
            LiveRegistrationSession session = null,
            int maxCount = 5)
        {
            var result = new List<RecommendedClub>();
            if (state == null || maxCount <= 0) return result;
            var cs = Ensure(state);
            var me = state.world?.students != null && state.player != null
                && state.player.studentId >= 0 && state.player.studentId < state.world.students.Count
                ? state.world.students[state.player.studentId]
                : null;
            if (me == null) return result;

            int myGrade = PlayerGrade(state);
            string myTrack = CurriculumCatalog.EffectiveTrack(state);
            string groupKey = GroupKeyOf(me);
            string mbti = PeopleSystem.EffectiveMbtiOf(state, me) ?? "";
            float[] interest = ComputeInterest(state, me);
            float[] baseGroup = GroupInterest.TryGetValue(groupKey, out var bg) ? bg : GroupInterest["ordinary"];

            int[] aptitudes = state.study?.aptitude != null && state.study.aptitude.Length > 0
                ? state.study.aptitude
                : me.aptitudes;

            var students = state.world.students;
            int myId = state.player.studentId;

            // หาเพื่อนสนิทที่สุด (me.friend หรือเพื่อนที่มีค่า close สูงสุด >= 20) และเพื่อนใกล้ชิดทั้งหมด
            int bestFriendId = me.friend >= 0 && me.friend < students.Count && me.friend != myId ? me.friend : -1;
            var closeIds = new HashSet<int>();
            int topClose = -1;
            if (bestFriendId >= 0) closeIds.Add(bestFriendId);
            if (state.relations != null)
            {
                foreach (var r in state.relations)
                {
                    if (r == null || r.teacher >= 0 || r.student < 0 || r.student == myId || r.student >= students.Count) continue;
                    if (r.close >= 20)
                    {
                        closeIds.Add(r.student);
                        if (bestFriendId < 0 && r.close > topClose)
                        {
                            topClose = r.close;
                            bestFriendId = r.student;
                        }
                    }
                }
            }

            // แผนที่เพื่อนที่อยู่ในชุมนุม / เล็งชุมนุมอยู่
            var friendOnClub = new Dictionary<string, (int studentId, bool alreadyIn, bool isBest)>();
            void RecordFriend(string clubId, int sid, bool alreadyIn)
            {
                if (string.IsNullOrEmpty(clubId) || sid < 0 || sid >= students.Count) return;
                bool isBest = sid == bestFriendId;
                if (friendOnClub.TryGetValue(clubId, out var cur))
                {
                    if ((isBest && !cur.isBest) || (isBest == cur.isBest && alreadyIn && !cur.alreadyIn))
                        friendOnClub[clubId] = (sid, alreadyIn, isBest);
                }
                else
                {
                    friendOnClub[clubId] = (sid, alreadyIn, isBest);
                }
            }

            if (session != null)
            {
                foreach (var kv in session.FriendJoined)
                    foreach (int sid in kv.Value) RecordFriend(kv.Key, sid, alreadyIn: true);
                foreach (var kv in session.FriendTargets)
                    foreach (int sid in kv.Value) RecordFriend(kv.Key, sid, alreadyIn: false);
            }
            else
            {
                foreach (int sid in closeIds)
                {
                    var st = students[sid];
                    if (st != null && !string.IsNullOrEmpty(st.club))
                        RecordFriend(st.club, sid, alreadyIn: true);
                }
            }

            string currentClubId = cs != null && cs.registeredYear == cs.academicYear ? cs.playerClubId : "";
            var candidates = new List<RecommendedClub>(64);

            foreach (var def in ClubCatalog.All)
            {
                if (!def.AllowsGrade(myGrade)) continue;
                if (def.Category == ClubCatalog.CatHsElective && !def.MatchesTrack(myTrack)) continue;
                if (!string.IsNullOrEmpty(currentClubId) && def.Id == currentClubId) continue;

                var rt = RuntimeOf(state, def.Id);
                if (rt != null && rt.dissolved) continue;

                int k = KindIndex.TryGetValue(def.ActivityKind ?? "", out int ki) ? ki : -1;
                float kindInterest = k >= 0 ? interest[k] : 0.3f;
                float kindGroupBase = k >= 0 ? baseGroup[k] : 0.35f;
                float mbtiBoost = ComputeMbtiBoostForKind(mbti, def.ActivityKind);

                float sc = kindInterest * 60f;
                sc += EffectivePopularity(def, rt) * 3f;

                bool matchesTrack = def.Category == ClubCatalog.CatHsElective && def.MatchesTrack(myTrack);
                if (matchesTrack) sc += 26f;
                else if (myGrade >= 4 && def.GradeBand == ClubCatalog.BandUpper) sc += 5f;

                int sIdx = def.SubjectIndex;
                int apt = (sIdx >= 0 && aptitudes != null && sIdx < aptitudes.Length) ? aptitudes[sIdx] : 0;
                float aptScore = apt * 14f;
                sc += aptScore;

                float friendScore = 0f;
                bool hasFriend = friendOnClub.TryGetValue(def.Id, out var finfo);
                if (hasFriend) friendScore = finfo.isBest ? 28f : 14f;
                sc += friendScore;

                // ลดคะแนนชุมนุมที่เต็มแล้ว เพื่อให้ชุมนุมที่ยังสมัครได้ขึ้นมาก่อน
                if (rt != null && SeatsLeft(def, rt) <= 0) sc -= 40f;

                // เลือกเหตุผลที่ชัดเจนที่สุดสำหรับชุมนุมนี้
                string reasonKey;
                string reasonArg = "";

                if (hasFriend && (finfo.isBest || friendScore >= aptScore))
                {
                    reasonKey = finfo.alreadyIn ? "game.club.rec.reason_friend_in" : "game.club.rec.reason_friend_eyeing";
                    reasonArg = GameText.Nick(students[finfo.studentId]);
                }
                else if (apt >= 1 && sIdx >= 0)
                {
                    reasonKey = "game.club.rec.reason_aptitude";
                    reasonArg = ClubCatalog.CategoryLabel(def.Category);
                }
                else if (matchesTrack)
                {
                    reasonKey = "game.club.rec.reason_track";
                    reasonArg = "";
                }
                else if (kindGroupBase >= 0.55f && groupKey != "ordinary")
                {
                    reasonKey = "game.club.rec.reason_group";
                    reasonArg = Localization.Loc.Get("cc.group." + groupKey);
                }
                else if (mbti.Length >= 4 && mbtiBoost >= 0.15f)
                {
                    reasonKey = "game.club.rec.reason_mbti";
                    reasonArg = mbti;
                }
                else if (groupKey != "ordinary")
                {
                    reasonKey = "game.club.rec.reason_group";
                    reasonArg = Localization.Loc.Get("cc.group." + groupKey);
                }
                else if (mbti.Length >= 4)
                {
                    reasonKey = "game.club.rec.reason_mbti";
                    reasonArg = mbti;
                }
                else
                {
                    reasonKey = "game.club.rec.reason_popular";
                    reasonArg = "";
                }

                candidates.Add(new RecommendedClub
                {
                    Def = def,
                    ReasonKey = reasonKey,
                    ReasonArg = reasonArg,
                    Score = sc,
                });
            }

            candidates.Sort((a, b) =>
            {
                int cmp = b.Score.CompareTo(a.Score);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.Def.Id, b.Def.Id);
            });

            // คัดไม่เกิน 2 ชุมนุมต่อแนวกิจกรรมก่อนเพื่อให้หลากหลาย แล้วเติมจากอันดับถัดไปถ้ายังไม่ครบ maxCount
            var kindCounts = new Dictionary<string, int>();
            var deferred = new List<RecommendedClub>();
            foreach (var c in candidates)
            {
                if (result.Count >= maxCount) break;
                string ak = c.Def.ActivityKind ?? "";
                kindCounts.TryGetValue(ak, out int cnt);
                if (cnt >= 2)
                {
                    deferred.Add(c);
                    continue;
                }
                kindCounts[ak] = cnt + 1;
                result.Add(c);
            }
            for (int i = 0; i < deferred.Count && result.Count < maxCount; i++)
                result.Add(deferred[i]);

            return result;
        }

        public static string FormatRecommendReason(RecommendedClub rec)
        {
            if (rec == null || string.IsNullOrEmpty(rec.ReasonKey)) return "";
            return string.IsNullOrEmpty(rec.ReasonArg)
                ? Localization.Loc.Get(rec.ReasonKey)
                : Localization.Loc.Format(rec.ReasonKey, rec.ReasonArg);
        }

        // ================= สถานะการแตะสองครั้งเพื่อยืนยัน (ทดสอบแยกได้โดยไม่พึ่ง UnityEngine) =================

        public enum RegistrationTapAction
        {
            OpenDetails,
            SelectRow,
            ConfirmEnroll,
            OpenWaitlist,
            AlreadyIn,
        }

        public sealed class RegistrationTapState
        {
            public string SelectedClubId { get; private set; }

            public void Clear() => SelectedClubId = null;

            public bool ClearIfSelected(string clubId)
            {
                if (string.IsNullOrEmpty(clubId) || SelectedClubId != clubId) return false;
                SelectedClubId = null;
                return true;
            }

            /// <summary>
            /// จัดการการแตะแถวชุมนุม:
            /// - ก่อนกดเริ่ม (canEnroll == false): เปิดหน้ารายละเอียดเสมอ
            /// - ระหว่างนับถอยหลัง หรือรอบ Add/Drop (canEnroll == true):
            ///   · อยู่ชุมนุมนี้อยู่แล้ว → AlreadyIn
            ///   · เต็มแล้ว → เปิดหน้าต่างสำรอง/ขอโควตาทันที
            ///   · แตะครั้งแรก → เลือกแถว (SelectRow)
            ///   · แตะแถวเดิมครั้งที่สอง → ยืนยันเข้าชุมนุม (ConfirmEnroll)
            /// </summary>
            public RegistrationTapAction HandleTap(string clubId, bool canEnroll, bool isFull, bool isCurrent)
            {
                if (string.IsNullOrEmpty(clubId)) return RegistrationTapAction.OpenDetails;
                if (!canEnroll)
                {
                    SelectedClubId = null;
                    return RegistrationTapAction.OpenDetails;
                }
                if (isCurrent)
                {
                    SelectedClubId = null;
                    return RegistrationTapAction.AlreadyIn;
                }
                if (isFull)
                {
                    SelectedClubId = null;
                    return RegistrationTapAction.OpenWaitlist;
                }
                if (SelectedClubId == clubId)
                {
                    SelectedClubId = null;
                    return RegistrationTapAction.ConfirmEnroll;
                }
                SelectedClubId = clubId;
                return RegistrationTapAction.SelectRow;
            }
        }

        static uint Mix(uint h)
        {
            h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
            return h;
        }

        // ================= บริบทการจัดอันดับ (สร้างครั้งเดียวต่อรอบ) =================

        internal sealed class RankContext
        {
            public Dictionary<string, ClubRuntime> RtMap;
            public Dictionary<string, Teacher> Advisors;
            public readonly Dictionary<int, float[]> Interests = new Dictionary<int, float[]>();
            public readonly Dictionary<long, int> CliqueClub = new Dictionary<long, int>();   // (cliqueId, clubIndex) → จำนวนคนในแก๊งที่อยู่ชุมนุมนั้น
            public readonly Dictionary<int, int> CliqueLeader = new Dictionary<int, int>();

            public float[] InterestOf(GameState state, Student s)
            {
                if (!Interests.TryGetValue(s.id, out var v))
                    Interests[s.id] = v = ComputeInterest(state, s);
                return v;
            }

            public void OnJoin(Student s, string clubId) => Bump(s, clubId, +1);
            public void OnLeave(Student s, string clubId) => Bump(s, clubId, -1);

            void Bump(Student s, string clubId, int d)
            {
                if (s == null || s.cliqueId <= 0) return;
                int ci = ClubIndexOf(clubId);
                if (ci < 0) return;
                long key = (long)s.cliqueId * 1000 + ci;
                CliqueClub.TryGetValue(key, out int n);
                CliqueClub[key] = Math.Max(0, n + d);
            }

            public int CliqueMates(int cliqueId, string clubId)
            {
                if (cliqueId <= 0) return 0;
                int ci = ClubIndexOf(clubId);
                return ci >= 0 && CliqueClub.TryGetValue((long)cliqueId * 1000 + ci, out int n) ? n : 0;
            }
        }

        static RankContext BuildRankContext(GameState state, Dictionary<string, ClubRuntime> rtMap)
        {
            var ctx = new RankContext { RtMap = rtMap, Advisors = new Dictionary<string, Teacher>() };
            var teachers = state?.world?.teachers;
            if (teachers != null)
            {
                var byId = new Dictionary<int, Teacher>(teachers.Count);
                foreach (var t in teachers)
                    if (t != null && !byId.ContainsKey(t.id)) byId[t.id] = t;
                foreach (var kv in rtMap)
                    if (kv.Value.advisorId >= 0 && byId.TryGetValue(kv.Value.advisorId, out var t))
                        ctx.Advisors[kv.Key] = t;
            }

            var students = state?.world?.students;
            if (students != null)
                foreach (var s in students)
                    if (s != null && !string.IsNullOrEmpty(s.club) && s.grade >= 1 && s.grade <= GameCatalog.Grades && s.room >= 0)
                        ctx.OnJoin(s, s.club);

            var cliques = state?.social?.cliques;
            if (cliques != null)
                foreach (var c in cliques)
                    if (c != null && c.id > 0) ctx.CliqueLeader[c.id] = c.leaderId;
            return ctx;
        }

        // ================= จัดอันดับ คัดตัว และนั่งที่ =================

        static int EffectivePopularity(ClubCatalog.ClubDef def, ClubRuntime rt) =>
            Math.Max(1, Math.Min(6, def.Popularity + (rt?.popularityBonus ?? 0)));

        static string TrackOf(Student s) => !string.IsNullOrEmpty(s.trackId) ? s.trackId : CurriculumCatalog.TrackRegular;

        /// <summary>วิชาเสริม ม.4–6 รับเฉพาะคนที่เรียนสายนั้น</summary>
        static bool ElectiveOk(Student s, ClubCatalog.ClubDef def) =>
            def.Category != ClubCatalog.CatHsElective || def.MatchesTrack(TrackOf(s));

        /// <summary>เกณฑ์คัดตัวของ NPC (เทียบกับผู้เล่น): ผลการเรียน ความถนัดวิชา ใจรักแนวนั้นจริง หรือสายตรง</summary>
        static bool NpcPassesAudition(GameState state, Student s, ClubCatalog.ClubDef def, RankContext ctx)
        {
            if (def.AccessKind != ClubCatalog.AccessAudition) return true;
            if (s.study >= AuditionStudyMin) return true;
            int sIdx = def.SubjectIndex;
            if (sIdx >= 0 && s.aptitudes != null && sIdx < s.aptitudes.Length && s.aptitudes[sIdx] >= 1) return true;
            if (KindIndex.TryGetValue(def.ActivityKind ?? "", out int k) && ctx.InterestOf(state, s)[k] >= 0.85f && s.study >= 35) return true;
            return def.Category == ClubCatalog.CatHsElective && def.MatchesTrack(TrackOf(s)) && s.study >= AuditionTrackStudyMin;
        }

        /// <summary>จัดอันดับทุกชุมนุมที่ NPC เข้าได้ (topN &lt;= 0 = ทั้งหมด) ตามความชอบ เพื่อนสนิท แก๊ง และความฮิต ณ ตอนที่เรียก</summary>
        static string[] RankClubsForNpc(GameState state, Student s, Random rng, int topN, RankContext ctx, string excludeId = null)
        {
            var interest = ctx.InterestOf(state, s);
            string groupKey = GroupKeyOf(s);
            var students = state.world?.students;

            string friendClub = "";
            if (s.friend >= 0 && students != null && s.friend < students.Count)
                friendClub = students[s.friend]?.club ?? "";
            string leaderClub = "";
            if (s.cliqueId > 0 && ctx.CliqueLeader.TryGetValue(s.cliqueId, out int leaderId) && leaderId != s.id
                && leaderId >= 0 && students != null && leaderId < students.Count)
                leaderClub = students[leaderId]?.club ?? "";

            var scored = new List<(string id, float score)>(96);
            foreach (var def in ClubCatalog.All)
            {
                if (def.Id == excludeId || !def.AllowsGrade(s.grade) || !ElectiveOk(s, def)) continue;
                ctx.RtMap.TryGetValue(def.Id, out var rt);
                if (rt != null && rt.dissolved) continue;

                float sc = (KindIndex.TryGetValue(def.ActivityKind ?? "", out int k) ? interest[k] : 0.3f) * 60f;
                sc += EffectivePopularity(def, rt) * 4f;
                sc += (float)rng.NextDouble() * 12f;

                if (def.Category == ClubCatalog.CatHsElective) sc += 26f;
                else if (s.grade >= 4 && def.GradeBand == ClubCatalog.BandUpper) sc += 6f;

                int sIdx = def.SubjectIndex;
                if (sIdx >= 0 && s.aptitudes != null && sIdx < s.aptitudes.Length)
                    sc += s.aptitudes[sIdx] * 12f;

                if (def.HasAirCon && (s.diligence <= 45 || s.grade == 6)) sc += 10f;
                if (def.HasAirCon && groupKey == "troll") sc += 6f;
                if (ctx.Advisors.TryGetValue(def.Id, out var advisor))
                {
                    if ((advisor.temper == "lazy" || advisor.temper == "kind") && (s.diligence <= 45 || s.grade == 6)) sc += 8f;
                    if ((advisor.temper == "strict" || advisor.temper == "idealist") && s.diligence >= 70) sc += 6f;
                }

                // ตามเพื่อนสนิทและแก๊ง ณ ตอนตัดสินใจจริง
                if (friendClub == def.Id) sc += 26f;
                if (leaderClub == def.Id) sc += 12f;
                sc += Math.Min(18, ctx.CliqueMates(s.cliqueId, def.Id) * 6);

                // ชุมนุมเก็บตก (ห้องสมุด ลูกเสือ เกษตร ฯลฯ) เป็นชุมนุมจริง ให้ความชอบตัดสินเอง ไม่หักคะแนน
                scored.Add((def.Id, sc));
            }

            scored.Sort((a, b) => b.score.CompareTo(a.score));
            int take = topN <= 0 ? scored.Count : Math.Min(topN, scored.Count);
            var res = new string[take];
            for (int i = 0; i < take; i++) res[i] = scored[i].id;
            return res;
        }

        static int FitFromRank(int rankIndex) => Math.Max(25, Math.Min(100, 100 - rankIndex * 6));

        static void PlaceNpc(Student s, string clubId, ClubRuntime rt, RankContext ctx, int fit)
        {
            s.club = clubId;
            s.clubRole = "member";
            s.clubFit = fit;
            s.clubYears = 1;
            rt.memberCount++;
            ctx?.OnJoin(s, clubId);
        }

        static void UnseatNpc(Student s, Dictionary<string, ClubRuntime> rtMap, RankContext ctx)
        {
            if (string.IsNullOrEmpty(s.club)) return;
            if (rtMap.TryGetValue(s.club, out var rt)) rt.memberCount = Math.Max(0, rt.memberCount - 1);
            ctx?.OnLeave(s, s.club);
            s.club = "";
            s.clubRole = "";
        }

        /// <summary>นั่งชุมนุมตามอันดับที่ชอบที่สุดที่ยังมีที่ คัดตัวผ่าน และตรงสาย แล้วจึงเก็บตก/ชุมนุมกลาง</summary>
        static string SeatSingleNpc(GameState state, Student s, string[] rankedClubs, Dictionary<string, ClubRuntime> rtMap,
            RankContext ctx, string excludeId = null)
        {
            if (rankedClubs != null)
            {
                for (int i = 0; i < rankedClubs.Length; i++)
                {
                    string cid = rankedClubs[i];
                    if (cid == excludeId) continue;
                    var def = ClubCatalog.Find(cid);
                    if (def == null || !def.AllowsGrade(s.grade) || !ElectiveOk(s, def)) continue;
                    if (!rtMap.TryGetValue(cid, out var rt) || rt.dissolved) continue;
                    if (rt.memberCount >= EffectiveCapacity(def, rt)) continue;
                    if (!NpcPassesAudition(state, s, def, ctx)) continue;
                    PlaceNpc(s, cid, rt, ctx, FitFromRank(i));
                    return cid;
                }
            }

            // ทุกอันดับเต็มหรือเข้าไม่ได้: เก็บตก (overflow) ที่ว่างมากสุดก่อน
            ClubCatalog.ClubDef best = null;
            int bestScore = -1;
            foreach (var def in ClubCatalog.All)
            {
                if (def.Id == excludeId || !def.AllowsGrade(s.grade) || !ElectiveOk(s, def)) continue;
                if (!rtMap.TryGetValue(def.Id, out var rt) || rt.dissolved) continue;
                if (def.AccessKind == ClubCatalog.AccessAudition && !NpcPassesAudition(state, s, def, ctx)) continue;
                int free = EffectiveCapacity(def, rt) - rt.memberCount;
                if (free <= 0) continue;
                int score = free + (def.AccessKind == ClubCatalog.AccessOverflow ? 100 : 0);
                if (score > bestScore) { bestScore = score; best = def; }
            }
            if (best != null && rtMap.TryGetValue(best.Id, out var brt))
            {
                PlaceNpc(s, best.Id, brt, ctx, 25);
                return best.Id;
            }

            var central = ClubCatalog.CentralClub;
            if (central != null && rtMap.TryGetValue(central.Id, out var crt))
            {
                PlaceNpc(s, central.Id, crt, ctx, 20);
                return central.Id;
            }
            return "";
        }

        static Random NpcRng(GameState state, Student s, int salt) =>
            new Random(unchecked(state.seed * 7919 + s.id * 104729 + salt * 613 + (state.clubs?.academicYear ?? 1) * 31));

        // ================= ประธานชมรม: อายุสมาชิก + ภาวะผู้นำ =================

        static int NpcCaptainScore(GameState state, Student s)
        {
            int score = s.grade * 40 + Math.Max(1, s.clubYears) * 50 + s.study / 4 + s.clubFit / 5 + s.tier * 10;
            string sub = CliqueSystem.EffectiveSubArchetype(state, s);
            if (sub == "jock_captain" || sub == "act_council") score += 25;
            string mbti = PeopleSystem.EffectiveMbtiOf(state, s) ?? "";
            if (mbti.Length > 0 && mbti[0] == 'E') score += 5;
            return score;
        }

        static int PlayerCaptainScore(GameState state)
        {
            var cs = state.clubs;
            int bond = ClubStorySystem.BondOf(state, cs?.playerClubId);
            return PlayerGrade(state) * 40 + Math.Max(1, cs.playerClubYears) * 50 + (state.player?.study ?? 50) / 4
                + bond / 2 + (state.Me?.tier ?? 0) * 10;
        }

        // ================= ความฮิตเปลี่ยนทุกปี (คิดจากความเต็มอย่างเดียว) =================

        /// <summary>
        /// ปลายปีการศึกษา: เทียบกันเองทั้งโรงเรียน (ไม่ให้ทุกชุมนุมฮิตขึ้นพร้อมกัน)
        /// เต็มเร็วสุด 20% แรกฮิตขึ้น คนน้อยสุด 20% ฮิตลง ที่เหลือค่อย ๆ กลับสู่ปกติ
        /// ชุมนุมที่ถูกยุบได้ครูช่วยรณรงค์ชวนคนปีหน้า (ตัดระบบรางวัลชุมนุมออกแล้ว)
        /// </summary>
        static void UpdatePopularityForNewYear(GameState state)
        {
            var cs = state.clubs;
            var live = new List<(ClubRuntime rt, int fill)>();
            foreach (var rt in cs.runtimes)
            {
                var def = ClubCatalog.Find(rt.id);
                if (def == null) continue;
                int fill = rt.dissolved ? 0 : rt.memberCount * 100 / Math.Max(1, EffectiveCapacity(def, rt));
                rt.lastFillPct = fill;
                if (!rt.dissolved && def.Id != ClubCatalog.CentralClubId) live.Add((rt, fill));
            }
            live.Sort((x, y) => y.fill.CompareTo(x.fill));
            int band = Math.Max(1, live.Count / 5);
            var top = new HashSet<ClubRuntime>(live.Take(band).Select(x => x.rt));
            var bottom = new HashSet<ClubRuntime>(live.Skip(Math.Max(0, live.Count - band)).Select(x => x.rt));

            foreach (var rt in cs.runtimes)
            {
                int b = rt.popularityBonus;
                int d = b > 0 ? -1 : b < 0 ? 1 : 0;           // ความฮิตปีก่อน ๆ จางลง
                if (rt.dissolved) d = 1;
                else if (top.Contains(rt)) d += 1;
                else if (bottom.Contains(rt)) d -= 1;
                rt.popularityBonus = Math.Max(-2, Math.Min(2, b + d));
            }
        }

        /// <summary>
        /// ก่อนยุบชุมนุมที่คนไม่ถึงเกณฑ์: ครูที่ปรึกษาชวนเด็กที่ชอบแนวนี้และยังไม่ค่อยพอใจชุมนุมที่ได้ ให้ย้ายมา
        /// ชวนได้ครบเกณฑ์ = ไม่ยุบ (คืน true)
        /// </summary>
        static bool TryRescueClub(GameState state, ClubCatalog.ClubDef def, ClubRuntime rt, Dictionary<string, ClubRuntime> rtMap, RankContext ctx)
        {
            int need = GameCatalog.ClubMinMembers - rt.memberCount;
            if (need <= 0) return true;
            if (!KindIndex.TryGetValue(def.ActivityKind ?? "", out int k)) return false;
            int playerId = state.player?.studentId ?? -1;

            var cands = new List<(Student s, float pull)>();
            foreach (var s in state.world.students)
            {
                if (s == null || s.id == playerId || s.grade < 1 || s.grade > GameCatalog.Grades || s.room < 0) continue;
                if (s.club == def.Id || s.clubRole == "captain" || s.clubYears > 1 || s.clubFit > 70) continue;
                if (!def.AllowsGrade(s.grade) || !ElectiveOk(s, def) || !NpcPassesAudition(state, s, def, ctx)) continue;
                float like = ctx.InterestOf(state, s)[k];
                if (def.Category == ClubCatalog.CatHsElective) like += 0.3f;
                if (like < 0.6f) continue;
                cands.Add((s, like - s.clubFit / 100f));
            }
            if (cands.Count < need) return false;

            foreach (var (s, _) in cands.OrderByDescending(c => c.pull).Take(need))
            {
                UnseatNpc(s, rtMap, ctx);
                PlaceNpc(s, def.Id, rt, ctx, 70);
            }
            return true;
        }

        // ================= วันจันทร์คาบชุมนุมของ NPC (เรียกจาก NpcLifeSystem) =================

        public static bool IsClubMondayNow(GameState state) =>
            state?.clock != null && state.clock.day == 0 && IsActiveClubWeek(CurrentWeekInTerm(state));

        /// <summary>ชื่อชุมนุมจากเลขลำดับในแคตตาล็อก (ใช้กับ doingArg ของ NPC)</summary>
        public static string ClubNameByIndex(int index) =>
            index >= 0 && index < ClubCatalog.All.Count ? ClubCatalog.All[index].LocalizedName : "";

        public static int ClubIndexOfStudent(Student s) => ClubIndexOf(s?.club);

        /// <summary>
        /// ผลคาบชุมนุมต่อชีวิต NPC ทั้งโรงเรียน ครั้งเดียวต่อวันจันทร์:
        /// อารมณ์และความเครียดตามความพอใจ, เพื่อนร่วมชุมนุมต่างห้องค่อย ๆ สนิท, เด็กเหงาเจอเพื่อนในชุมนุม
        /// </summary>
        public static void ApplyNpcClubMonday(GameState state)
        {
            var students = state?.world?.students;
            if (students == null || !IsClubMondayNow(state)) return;
            int turn = state.clock.Turn;
            int myId = state.player?.studentId ?? -1;

            var members = new Dictionary<string, List<int>>();
            foreach (var s in students)
            {
                if (s == null || s.id == myId || string.IsNullOrEmpty(s.club) || SocialSystem.IsGraduatedOrInactive(s)) continue;
                if (!members.TryGetValue(s.club, out var list)) members[s.club] = list = new List<int>();
                list.Add(s.id);
            }

            foreach (var kv in members)
            {
                var list = kv.Value;
                if (list.Count < 2) continue;
                foreach (int id in list)
                {
                    var s = students[id];
                    var rng = new Random(unchecked(state.seed * 3301 + turn * 97 + id * 13));

                    NpcLifeSystem.AddMood(s, (s.clubFit - 50) / 10);
                    if (s.clubFit >= 60) s.stress = Math.Max(0, s.stress - 3);

                    bool lonely = s.problem == "lonely";
                    double meetChance = lonely ? (s.clubFit >= 50 ? 0.35 : 0.12) : 0.04;
                    if (rng.NextDouble() >= meetChance) continue;

                    int mateId = list[rng.Next(list.Count)];
                    if (mateId == id) continue;
                    var mate = students[mateId];
                    var e = CliqueSystem.GetOrCreateEdge(state, id, mateId);
                    e.bond = Math.Min(100, e.bond + (lonely ? 26 : 10));
                    e.trust = Math.Min(100, e.trust + 3);
                    e.lastEventTurn = turn;
                    CliqueSystem.UpdateEdgeLabel(e, s.cliqueId > 0 && s.cliqueId == mate.cliqueId);

                    if (lonely)
                    {
                        NpcLifeSystem.ClearProblem(s);
                        NpcLifeSystem.SetFeeling(state, s, "club_friend", mateId);
                        NpcLifeSystem.AddMood(s, 6);
                    }
                }
            }
        }
    }
}
