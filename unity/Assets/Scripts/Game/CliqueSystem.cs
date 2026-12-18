using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ระบบนิเวศแก๊งเพื่อน NPC, กราฟความสัมพันธ์ NPC-to-NPC ถาวร, 18 เฉดย่อยใน 6 กลุ่ม,
    /// การเปลี่ยนกลุ่มตามเหตุผลได้ทุกเมื่อ (คงนิสัยเดิม), กิจกรรมร่วมกันรายสัปดาห์,
    /// การเมืองแก๊ง (Coup/Poach/Expel/Rivalry/Alliance) และระบบสังกัดแก๊งผู้เล่น (1 หลัก + สำรองไม่จำกัด / Floater)
    /// </summary>
    public static class CliqueSystem
    {
        public readonly struct SubArchetypeProfile
        {
            public readonly string Id;
            public readonly string Group;
            public readonly int TutorBias;
            public readonly int GossipRisk;
            public readonly int IdeologySensitivity;
            public readonly int CoupAmbition;
            public readonly int LoyaltyAnchor;

            public SubArchetypeProfile(string id, string group, int tutor, int gossip, int ideo, int coup, int loyalty)
            {
                Id = id; Group = group; TutorBias = tutor; GossipRisk = gossip;
                IdeologySensitivity = ideo; CoupAmbition = coup; LoyaltyAnchor = loyalty;
            }
        }

        public readonly struct PlayerPerkSummary
        {
            public readonly bool IsFloater;
            public readonly double StudyEfficiencyBonus;   // 0..0.18 (nerd)
            public readonly int HappinessRecoveryBonus;    // 0..+4/turn (troll/artist)
            public readonly int FatigueRecoveryBonus;      // 0..+4/turn (jock)
            public readonly int BurnoutShield;             // 0..2 (artist/troll)
            public readonly int PopularityAura;            // 0..+5 (activist/jock)
            public readonly int RecruitBulkBonus;          // 0..+25% (activist)
            public readonly int TeacherFriction;           // 0..+2 (troll trade-off)
            public readonly int StudyPressureFloor;        // 0..50 (nerd trade-off)
            public readonly int FloaterDiplomacyBonus;     // 0..+3 (floater)
            public readonly int ActiveCliqueCount;
            public readonly int RivalPairCount;

            public PlayerPerkSummary(bool floater, double studyEff, int hapRec, int fatRec, int burnShield,
                int popAura, int recruitBulk, int teacherFric, int studyFloor, int floatDip, int count, int rivalPairs)
            {
                IsFloater = floater; StudyEfficiencyBonus = studyEff; HappinessRecoveryBonus = hapRec;
                FatigueRecoveryBonus = fatRec; BurnoutShield = burnShield; PopularityAura = popAura;
                RecruitBulkBonus = recruitBulk; TeacherFriction = teacherFric; StudyPressureFloor = studyFloor;
                FloaterDiplomacyBonus = floatDip; ActiveCliqueCount = count; RivalPairCount = rivalPairs;
            }
        }

        public readonly struct CliqueActionResult
        {
            public readonly bool Ok;
            public readonly string Message;
            public readonly int CliqueId;

            public CliqueActionResult(bool ok, string msg, int cliqueId = -1)
            {
                Ok = ok; Message = msg ?? ""; CliqueId = cliqueId;
            }
        }

        public static readonly SubArchetypeProfile[] SubArchetypes =
        {
            // Ordinary (3)
            new SubArchetypeProfile("ord_survivor", "ordinary", 0, 5, 0, 0, 8),
            new SubArchetypeProfile("ord_trend", "ordinary", -2, 18, 4, 4, 4),
            new SubArchetypeProfile("ord_observer", "ordinary", 4, 4, 6, -4, 10),
            // Nerd (3)
            new SubArchetypeProfile("nerd_achiever", "nerd", -4, 2, 6, 12, 4),
            new SubArchetypeProfile("nerd_geek", "nerd", 6, 0, 8, -2, 6),
            new SubArchetypeProfile("nerd_helper", "nerd", 18, 0, 4, -6, 12),
            // Troll (3)
            new SubArchetypeProfile("troll_clown", "troll", -4, 6, 0, 2, 10),
            new SubArchetypeProfile("troll_instigator", "troll", -10, 26, 4, 14, -4),
            new SubArchetypeProfile("troll_rebel", "troll", -6, 8, 12, 10, 14),
            // Jock (3)
            new SubArchetypeProfile("jock_captain", "jock", 4, 0, 6, 14, 16),
            new SubArchetypeProfile("jock_competitor", "jock", -2, 4, 2, 12, 8),
            new SubArchetypeProfile("jock_quota", "jock", 6, 0, 2, 0, 12),
            // Artist (3)
            new SubArchetypeProfile("art_dreamer", "artist", 2, 0, 10, -8, 10),
            new SubArchetypeProfile("art_stage", "artist", 0, 8, 8, 8, 8),
            new SubArchetypeProfile("art_creator", "artist", 4, 10, 10, 2, 6),
            // Activist (3)
            new SubArchetypeProfile("act_council", "activist", 6, 4, 14, 16, 8),
            new SubArchetypeProfile("act_reformer", "activist", 2, 6, 22, 12, 10),
            new SubArchetypeProfile("act_volunteer", "activist", 12, 0, 12, 0, 16),
        };

        public static SubArchetypeProfile FindSubProfile(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < SubArchetypes.Length; i++)
                    if (SubArchetypes[i].Id == id) return SubArchetypes[i];
            }
            return SubArchetypes[0];
        }

        public static string GroupNameOf(Student s) =>
            (s != null && s.group >= 0 && s.group < CreationCatalog.Groups.Length)
                ? CreationCatalog.Groups[s.group]
                : "ordinary";

        public static int GroupIndexOf(string groupName)
        {
            int idx = Array.IndexOf(CreationCatalog.Groups, groupName);
            return idx >= 0 ? idx : Array.IndexOf(CreationCatalog.Groups, "ordinary");
        }

        /// <summary>คำนวณเฉดย่อย 1 ใน 18 ของ NPC จากกลุ่ม นิสัย MBTI การเรียน และฐานะ</summary>
        public static string InferSubArchetype(GameState state, Student s)
        {
            if (s == null) return "ord_survivor";
            string grp = GroupNameOf(s);
            var tr = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            string mbti = PeopleSystem.EffectiveMbtiOf(state, s);
            uint h = Hash((state?.seed ?? 1) ^ 0x71C3, s.id, s.group + 1);

            switch (grp)
            {
                case "nerd":
                    if (tr.Contains("kind") || tr.Contains("selfless") || tr.Contains("volunteer") || tr.Contains("considerate"))
                        return "nerd_helper";
                    if (tr.Contains("competitive") || tr.Contains("perfectionist") || tr.Contains("planner") || s.study >= 84)
                        return "nerd_achiever";
                    if (tr.Contains("techie") || tr.Contains("curious") || tr.Contains("theorist") || mbti.Contains("NT"))
                        return "nerd_geek";
                    return (h % 3u) == 0 ? "nerd_achiever" : (h % 3u) == 1 ? "nerd_geek" : "nerd_helper";

                case "troll":
                    if (tr.Contains("gossip") || tr.Contains("sly") || tr.Contains("show_off") || tr.Contains("jealous"))
                        return "troll_instigator";
                    if (tr.Contains("rule_breaker") || tr.Contains("brave") || tr.Contains("loyal_bro") || tr.Contains("hot_headed"))
                        return "troll_rebel";
                    if (tr.Contains("funny") || tr.Contains("cheerful") || tr.Contains("kind") || tr.Contains("easygoing"))
                        return "troll_clown";
                    return (h % 3u) == 0 ? "troll_clown" : (h % 3u) == 1 ? "troll_instigator" : "troll_rebel";

                case "jock":
                    if (tr.Contains("leader") || tr.Contains("loyal_bro") || tr.Contains("fair") || tr.Contains("promise_keeper"))
                        return "jock_captain";
                    if (tr.Contains("competitive") || tr.Contains("hot_headed") || tr.Contains("show_off") || tr.Contains("brave"))
                        return "jock_competitor";
                    if (s.wealth <= 2 || tr.Contains("diligent") || tr.Contains("patient") || tr.Contains("resilient"))
                        return "jock_quota";
                    return (h % 3u) == 0 ? "jock_captain" : (h % 3u) == 1 ? "jock_competitor" : "jock_quota";

                case "artist":
                    if (tr.Contains("expressive") || tr.Contains("confident") || tr.Contains("music_lover") || mbti.StartsWith("E"))
                        return "art_stage";
                    if (tr.Contains("social_media") || tr.Contains("curious") || tr.Contains("techie") || tr.Contains("gamer"))
                        return "art_creator";
                    if (tr.Contains("quiet") || tr.Contains("loner") || tr.Contains("sensitive_feelings") || tr.Contains("observant"))
                        return "art_dreamer";
                    return (h % 3u) == 0 ? "art_dreamer" : (h % 3u) == 1 ? "art_stage" : "art_creator";

                case "activist":
                    if (tr.Contains("idealist") || tr.Contains("fair") || tr.Contains("brave") || Math.Abs(s.liberty) >= 45)
                        return "act_reformer";
                    if (tr.Contains("volunteer") || tr.Contains("selfless") || tr.Contains("kind") || tr.Contains("considerate"))
                        return "act_volunteer";
                    if (tr.Contains("leader") || tr.Contains("planner") || tr.Contains("serious") || mbti.EndsWith("J"))
                        return "act_council";
                    return (h % 3u) == 0 ? "act_council" : (h % 3u) == 1 ? "act_reformer" : "act_volunteer";

                default:
                    if (tr.Contains("sociable") || tr.Contains("gossip") || tr.Contains("social_media") || tr.Contains("fashionista"))
                        return "ord_trend";
                    if (tr.Contains("quiet") || tr.Contains("observant") || tr.Contains("listener") || tr.Contains("loner"))
                        return "ord_observer";
                    return (h % 3u) == 0 ? "ord_survivor" : (h % 3u) == 1 ? "ord_trend" : "ord_observer";
            }
        }

        public static string EffectiveSubArchetype(GameState state, Student s)
        {
            if (s == null) return "ord_survivor";
            if (!string.IsNullOrEmpty(s.subArchetype))
            {
                var p = FindSubProfile(s.subArchetype);
                if (p.Group == GroupNameOf(s)) return s.subArchetype;
            }
            s.subArchetype = InferSubArchetype(state, s);
            return s.subArchetype;
        }

        // ================= การเริ่มต้นระบบและสร้างแก๊งระดับห้อง (Tier 1 LOD) =================

        public static void Ensure(GameState state)
        {
            if (state?.world?.students == null) return;
            var soc = SocialSystem.Ensure(state);
            if (soc.playerSecondaryCliqueIds == null) soc.playerSecondaryCliqueIds = new List<int>();
            if (soc.cliques == null) soc.cliques = new List<CliqueRecord>();
            if (soc.peerEdges == null) soc.peerEdges = new List<NpcPeerEdge>();
            if (soc.cliqueUpkeeps == null) soc.cliqueUpkeeps = new List<PlayerCliqueUpkeep>();
            if (soc.initializedCliqueRooms == null) soc.initializedCliqueRooms = new List<int>();
            if (soc.nextCliqueId < 1) soc.nextCliqueId = Math.Max(1, soc.cliques.Count + 1);

            // กวาดซ่อม null list ภายใน CliqueRecord (สำหรับเซฟเก่า)
            foreach (var c in soc.cliques)
            {
                if (c == null) continue;
                if (c.memberIds == null) c.memberIds = new List<int>();
                if (c.rivalCliqueIds == null) c.rivalCliqueIds = new List<int>();
                if (c.allyCliqueIds == null) c.allyCliqueIds = new List<int>();
            }

            if (state.world.playerRoom >= 0)
                EnsureRoomCliques(state, state.world.playerRoom);
        }

        public static void EnsureRoomCliques(GameState state, int roomId)
        {
            if (state?.world?.students == null || roomId < 0) return;
            var soc = SocialSystem.Ensure(state);
            if (soc.initializedCliqueRooms == null) soc.initializedCliqueRooms = new List<int>();
            if (soc.initializedCliqueRooms.Contains(roomId)) return;
            soc.initializedCliqueRooms.Add(roomId);

            int myId = state.player?.studentId ?? -1;
            var peers = state.world.students
                .Where(s => s != null && s.room == roomId && s.id != myId && !SocialSystem.IsGraduatedOrInactive(s))
                .ToList();
            if (peers.Count == 0) return;

            foreach (var s in peers)
            {
                if (s.groupHistory == null) s.groupHistory = new List<string>();
                EffectiveSubArchetype(state, s);
            }

            // เฉพาะคนที่ยังไม่มีแก๊ง active (รองรับเคสที่เพื่อนย้ายห้องมาพร้อมแก๊งเก่าแล้ว)
            var freePeers = peers.Where(s => s.cliqueId < 0 || FindClique(state, s.cliqueId) == null).ToList();
            if (freePeers.Count < 3) return;

            var rng = new Random(unchecked((state.seed * 7919) ^ (roomId * 2741) ^ 0x51C));

            // คัดกลุ่มคนสันโดษ/อิสระ (Floater) ออกส่วนหนึ่ง (~12–18% ของห้อง)
            var floaters = new HashSet<int>();
            foreach (var s in freePeers)
            {
                var tr = PeopleSystem.EffectiveTraitsOf(state, s);
                int soloChance = tr.Contains("loner") ? 55 : (tr.Contains("shy") || tr.Contains("quiet")) ? 22 : 8;
                if (rng.Next(100) < soloChance && floaters.Count < Math.Max(4, freePeers.Count / 5))
                {
                    floaters.Add(s.id);
                    s.cliqueId = -1;
                    s.cliqueRole = "floater";
                }
            }

            var pool = freePeers.Where(s => !floaters.Contains(s.id)).ToList();
            int targetCliques = Clamp(pool.Count / 6, 4, 7);
            var created = new List<CliqueRecord>();

            // เลือกแกนนำเริ่มต้น (Leader Seeds) โดยกระจายความหลากหลายกลุ่ม
            var leaderCandidates = pool
                .OrderByDescending(s => LeaderScore(state, s) + rng.Next(18))
                .ToList();
            var pickedLeaders = new List<Student>();
            var usedGroups = new HashSet<int>();

            foreach (var cand in leaderCandidates)
            {
                if (pickedLeaders.Count >= targetCliques) break;
                if (!usedGroups.Contains(cand.group) || pickedLeaders.Count >= 4)
                {
                    pickedLeaders.Add(cand);
                    usedGroups.Add(cand.group);
                }
            }

            var assigned = new HashSet<int>();
            foreach (var ldr in pickedLeaders)
            {
                string gName = GroupNameOf(ldr);
                var c = new CliqueRecord
                {
                    id = soc.nextCliqueId++,
                    homeRoomId = roomId,
                    dominantGroup = gName,
                    vibeTag = DefaultVibeForGroup(gName),
                    leaderId = ldr.id,
                    cohesion = 68 + rng.Next(18),
                    status = Clamp(45 + LeaderScore(state, ldr) / 3, 35, 82),
                    lastActivityTurn = state.clock?.Turn ?? 0,
                };
                c.memberIds.Add(ldr.id);
                ldr.cliqueId = c.id;
                ldr.cliqueRole = "leader";
                assigned.Add(ldr.id);
                soc.cliques.Add(c);
                created.Add(c);
            }

            // กระจายสมาชิกที่เหลือเข้าแก๊งที่เคมีตรงที่สุด (จำกัด 3–7 คนต่อแก๊ง)
            foreach (var s in pool.OrderBy(_ => rng.Next()))
            {
                if (assigned.Contains(s.id)) continue;
                CliqueRecord best = null;
                int bestScore = int.MinValue;
                foreach (var c in created)
                {
                    if (c.memberIds.Count >= 7) continue;
                    var ldr = state.world.students[c.leaderId];
                    int sc = PairNaturalCompatibility(state, s, ldr)
                        + (GroupNameOf(s) == c.dominantGroup ? 16 : 0)
                        - (c.memberIds.Count * 3);
                    if (sc > bestScore) { bestScore = sc; best = c; }
                }

                if (best != null && bestScore >= -8)
                {
                    best.memberIds.Add(s.id);
                    s.cliqueId = best.id;
                    s.cliqueRole = best.memberIds.Count <= 3 ? "core" : "satellite";
                    assigned.Add(s.id);
                }
                else
                {
                    s.cliqueId = -1;
                    s.cliqueRole = "floater";
                }
            }

            // สร้าง Persistent Peer Edges ภายในแก๊ง + คู่ขัดแย้ง/คู่ถูกคอข้ามแก๊ง
            foreach (var c in created)
            {
                RefreshCliqueDominantGroup(state, c);
                for (int i = 0; i < c.memberIds.Count; i++)
                {
                    for (int j = i + 1; j < c.memberIds.Count; j++)
                    {
                        var sa = state.world.students[c.memberIds[i]];
                        var sb = state.world.students[c.memberIds[j]];
                        int compat = PairNaturalCompatibility(state, sa, sb);
                        int initBond = Clamp(38 + compat / 2 + rng.Next(-6, 15), 20, 82);
                        var edge = GetOrCreateEdge(state, sa.id, sb.id);
                        edge.bond = initBond;
                        edge.trust = Clamp(45 + initBond / 2, 25, 88);
                        edge.tension = Clamp(Math.Max(0, 20 - compat), 0, 40);
                        UpdateEdgeLabel(edge, sameClique: true);
                    }
                }
            }

            // สร้างความสัมพันธ์ข้ามแก๊ง (ทั้งคนคุ้นเคยและคู่ไม่ถูกชะตา/อริ)
            for (int i = 0; i < peers.Count; i++)
            {
                var sa = peers[i];
                var others = peers.Where(x => x.id != sa.id && x.cliqueId != sa.cliqueId)
                    .OrderBy(x => PairNaturalCompatibility(state, sa, x))
                    .ToList();
                if (others.Count == 0) continue;

                // 1 คู่ไม่ถูกชะตา/อริที่มีเหตุผลจากนิสัยและอุดมการณ์
                var worst = others[0];
                int worstCompat = PairNaturalCompatibility(state, sa, worst);
                if (worstCompat <= -10)
                {
                    var eBad = GetOrCreateEdge(state, sa.id, worst.id);
                    if (eBad.bond == 0)
                    {
                        eBad.bond = Clamp(worstCompat - rng.Next(5, 18), -75, -18);
                        eBad.trust = Clamp(35 + eBad.bond / 2, 5, 40);
                        eBad.tension = Clamp(35 - eBad.bond / 2, 25, 85);
                        UpdateEdgeLabel(eBad, sameClique: false);
                    }
                }

                // 1 คู่คุ้นเคย/ถูกคอข้ามแก๊ง
                var bestCross = others[others.Count - 1];
                int bestCompat = PairNaturalCompatibility(state, sa, bestCross);
                if (bestCompat >= 14)
                {
                    var eGood = GetOrCreateEdge(state, sa.id, bestCross.id);
                    if (eGood.bond == 0)
                    {
                        eGood.bond = Clamp(18 + bestCompat / 2, 15, 58);
                        eGood.trust = Clamp(45 + bestCompat / 3, 35, 75);
                        UpdateEdgeLabel(eGood, sameClique: false);
                    }
                }
            }

            foreach (var s in peers) SyncBestFriendPointer(state, s);
            RefreshRoomCliqueDiplomacy(state, roomId);
        }

        // ================= การคำนวณความเข้ากันได้ระหว่าง NPC และ Peer Graph =================

        public static int PairNaturalCompatibility(GameState state, Student a, Student b)
        {
            if (a == null || b == null || a.id == b.id) return 0;
            int score = 0;
            if (a.group == b.group) score += 16;
            if (a.room == b.room && a.room >= 0) score += 6;

            var ta = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, a));
            var tb = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, b));

            // นิสัยเหมือนกันหรือเสริมกัน
            int shared = ta.Count(tb.Contains);
            score += Math.Min(18, shared * 7);
            if ((ta.Contains("talkative") && tb.Contains("listener")) || (tb.Contains("talkative") && ta.Contains("listener"))) score += 10;
            if ((ta.Contains("diligent") && tb.Contains("planner")) || (tb.Contains("diligent") && ta.Contains("planner"))) score += 8;

            // นิสัยปะทะกันโดยตรง
            if ((ta.Contains("rule_follower") && tb.Contains("rule_breaker")) || (tb.Contains("rule_follower") && ta.Contains("rule_breaker"))) score -= 18;
            if ((ta.Contains("diligent") && tb.Contains("lazy")) || (tb.Contains("diligent") && ta.Contains("lazy"))) score -= 12;
            if ((ta.Contains("honest") && (tb.Contains("sly") || tb.Contains("gossip"))) || (tb.Contains("honest") && (ta.Contains("sly") || ta.Contains("gossip")))) score -= 14;
            if ((ta.Contains("humble") && tb.Contains("show_off")) || (tb.Contains("humble") && ta.Contains("show_off"))) score -= 12;
            if (ta.Contains("hot_headed") && tb.Contains("hot_headed")) score -= 10;
            if (ta.Contains("competitive") && tb.Contains("competitive") && Math.Abs(a.study - b.study) <= 8) score -= 8;

            // เคมี MBTI + อุดมการณ์ 3 แกน
            score += SocialSystem.MbtiChemistry(PeopleSystem.EffectiveMbtiOf(state, a), PeopleSystem.EffectiveMbtiOf(state, b));
            double ideoDist = SocialSystem.IdeologyDistance(a, b);
            if (ideoDist <= 70) score += 10;
            else if (ideoDist >= 120) score -= 14;

            return Clamp(score, -55, 65);
        }

        static long EdgeKey(int lo, int hi) => ((long)lo << 32) | (uint)hi;

        /// <summary>สร้างแคชดัชนี edge ใหม่เมื่อยังไม่มี หรือจำนวน peerEdges ไม่ตรงกับตอนสร้าง (เช่น หลังโหลดเซฟหรือลบ edge)</summary>
        static void EnsureEdgeIndex(SocialState soc)
        {
            if (soc.peerEdges == null) soc.peerEdges = new List<NpcPeerEdge>();
            if (soc.edgeIndex != null && soc.edgeAdjacency != null && soc.edgeIndexCount == soc.peerEdges.Count) return;
            soc.edgeIndex = new Dictionary<long, NpcPeerEdge>(soc.peerEdges.Count);
            soc.edgeAdjacency = new Dictionary<int, List<NpcPeerEdge>>();
            foreach (var e in soc.peerEdges)
            {
                if (e == null) continue;
                long k = EdgeKey(e.a, e.b);
                if (soc.edgeIndex.ContainsKey(k)) continue;
                soc.edgeIndex[k] = e;
                AddAdjacency(soc, e.a, e);
                AddAdjacency(soc, e.b, e);
            }
            soc.edgeIndexCount = soc.peerEdges.Count;
        }

        static void AddAdjacency(SocialState soc, int id, NpcPeerEdge e)
        {
            if (!soc.edgeAdjacency.TryGetValue(id, out var list))
            {
                list = new List<NpcPeerEdge>();
                soc.edgeAdjacency[id] = list;
            }
            list.Add(e);
        }

        public static NpcPeerEdge FindEdge(GameState state, int id1, int id2)
        {
            var soc = state?.social;
            if (soc?.peerEdges == null || id1 == id2) return null;
            EnsureEdgeIndex(soc);
            int lo = Math.Min(id1, id2), hi = Math.Max(id1, id2);
            return soc.edgeIndex.TryGetValue(EdgeKey(lo, hi), out var e) ? e : null;
        }

        public static NpcPeerEdge GetOrCreateEdge(GameState state, int id1, int id2)
        {
            var soc = SocialSystem.Ensure(state);
            int lo = Math.Min(id1, id2), hi = Math.Max(id1, id2);
            var existing = FindEdge(state, lo, hi);
            if (existing != null) return existing;
            var e = new NpcPeerEdge { a = lo, b = hi, bond = 0, trust = 45, tension = 0, label = "acquaintance", lastEventTurn = state.clock?.Turn ?? 0 };
            EnsureEdgeIndex(soc);
            soc.peerEdges.Add(e);
            soc.edgeIndex[EdgeKey(lo, hi)] = e;
            AddAdjacency(soc, lo, e);
            AddAdjacency(soc, hi, e);
            soc.edgeIndexCount = soc.peerEdges.Count;
            return e;
        }

        public static List<NpcPeerEdge> EdgesOf(GameState state, int studentId)
        {
            var soc = state?.social;
            if (soc?.peerEdges == null) return new List<NpcPeerEdge>();
            EnsureEdgeIndex(soc);
            return soc.edgeAdjacency.TryGetValue(studentId, out var list) ? new List<NpcPeerEdge>(list) : new List<NpcPeerEdge>();
        }

        /// <summary>ลบ edge ที่ทั้งสองฝั่งเรียนจบหรือไม่อยู่ในโรงเรียนแล้ว (ไม่มีระบบไหนใช้ต่อ) กันเซฟบวมข้ามหลายปี</summary>
        static void PruneInactiveEdges(GameState state)
        {
            var soc = state?.social;
            if (soc?.peerEdges == null || state.world?.students == null) return;
            var students = state.world.students;
            bool Inactive(int id) => id < 0 || id >= students.Count || SocialSystem.IsGraduatedOrInactive(students[id]);
            int removed = soc.peerEdges.RemoveAll(e => e == null || (Inactive(e.a) && Inactive(e.b)));
            if (removed > 0) soc.edgeIndexCount = -1;
        }

        /// <summary>เส้นแค่คนคุ้นหน้าที่ความผูกพันใกล้ศูนย์ ไม่ตึง และไม่ได้ขยับเกิน 3 สัปดาห์ ลบทิ้งได้โดยไม่เสียเรื่องราว (เจอกันใหม่ก็สร้างใหม่)</summary>
        static void PruneFadedEdges(GameState state, int turn)
        {
            var soc = state?.social;
            if (soc?.peerEdges == null) return;
            var students = state.world.students;
            int removed = soc.peerEdges.RemoveAll(e => e != null && e.label == "acquaintance"
                && Math.Abs(e.bond) < 12 && e.tension < 15 && turn - e.lastEventTurn > 9
                && !(e.a >= 0 && e.a < students.Count && students[e.a].friend == e.b)
                && !(e.b >= 0 && e.b < students.Count && students[e.b].friend == e.a));
            if (removed > 0) soc.edgeIndexCount = -1;
        }

        public static int OtherId(NpcPeerEdge e, int myId) => e.a == myId ? e.b : e.a;

        public static void UpdateEdgeLabel(NpcPeerEdge e, bool sameClique)
        {
            if (e == null) return;
            e.bond = Clamp(e.bond, -100, 100);
            e.trust = Clamp(e.trust, 0, 100);
            e.tension = Clamp(e.tension, 0, 100);

            if (e.bond >= 65 && e.tension < 45) e.label = "bestie";
            else if (e.bond <= -30 || e.tension >= 68) e.label = e.label == "bestie" || e.label == "clique" ? "ex_friend" : "rival";
            else if (e.bond <= -10 || e.tension >= 45) e.label = "annoyed";
            else if (sameClique && e.bond >= 18) e.label = "clique";
            else if (e.bond >= 32) e.label = "study_partner";
            else e.label = "acquaintance";
        }

        public static void SyncBestFriendPointer(GameState state, Student s)
        {
            if (state?.world?.students == null || s == null) return;
            var edges = EdgesOf(state, s.id);
            NpcPeerEdge top = null;
            foreach (var e in edges)
            {
                int oid = OtherId(e, s.id);
                if (oid == state.player?.studentId || oid < 0 || oid >= state.world.students.Count) continue;
                var os = state.world.students[oid];
                if (os == null || SocialSystem.IsGraduatedOrInactive(os)) continue;
                if (e.bond >= 20 && (top == null || e.bond > top.bond)) top = e;
            }
            int oldFriend = s.friend;
            // เพื่อนสนิทเดิมยังดีอยู่ ต้องมีคนใหม่ที่สนิทกว่าชัดเจน (เกิน 8) ถึงจะเปลี่ยน ไม่สลับไปมาทุกเทิร์น
            if (top != null && oldFriend >= 0 && OtherId(top, s.id) != oldFriend)
            {
                var cur = FindEdge(state, s.id, oldFriend);
                if (cur != null && cur.bond >= 20 && top.bond < cur.bond + 8) top = cur;
            }
            if (top != null)
            {
                s.friend = OtherId(top, s.id);
                if (s.friend != oldFriend) NpcLifeSystem.OnBestFriendChanged(state, s, oldFriend, s.friend);
            }
            else if (s.friend >= 0)
            {
                // เพื่อนสนิทเดิมความสัมพันธ์จืดลงหรือกลายเป็นคู่อริแล้ว ไม่นับเป็นเพื่อนสนิทอีก
                // (ถ้ายังไม่มี edge กับเพื่อนเดิมเลย คงค่าจากตอนสร้างโลกไว้)
                var cur = FindEdge(state, s.id, s.friend);
                if (cur != null && cur.bond < 20) s.friend = -1;
            }
        }

        public static CliqueRecord FindClique(GameState state, int cliqueId)
        {
            var soc = state?.social;
            var list = soc?.cliques;
            if (list == null || cliqueId <= 0) return null;
            if (soc.cliqueIndex == null || soc.cliqueIndexCount != list.Count)
            {
                if (soc.cliqueIndex == null) soc.cliqueIndex = new Dictionary<int, CliqueRecord>();
                soc.cliqueIndex.Clear();
                foreach (var c in list)
                    if (c != null) soc.cliqueIndex[c.id] = c;
                soc.cliqueIndexCount = list.Count;
            }
            return soc.cliqueIndex.TryGetValue(cliqueId, out var found) ? found : null;
        }

        public static CliqueRecord CliqueOfStudent(GameState state, Student s) =>
            s == null ? null : FindClique(state, s.cliqueId);

        public static List<CliqueRecord> CliquesInRoom(GameState state, int roomId)
        {
            Ensure(state);
            EnsureRoomCliques(state, roomId);
            var list = new List<CliqueRecord>();
            foreach (var c in state.social.cliques)
            {
                if (c == null || c.memberIds.Count < 2) continue;
                bool hasInRoom = c.homeRoomId == roomId
                    || c.memberIds.Any(id => id >= 0 && id < state.world.students.Count && state.world.students[id].room == roomId);
                if (hasInRoom) list.Add(c);
            }
            return list.OrderByDescending(c => c.status).ThenByDescending(c => c.memberIds.Count).ToList();
        }

        /// <summary>
        /// ชื่อเรียกกลุ่มในข้อความ: "กลุ่มของ{ชื่อเล่นแกนนำ}" ไม่มีชื่อแก๊งตั้งเอง (ผู้ออกแบบสั่ง 2026-11-30)
        /// ผู้เล่นเป็นแกนนำ = "กลุ่มของคุณ" · ไม่มีแกนนำใช้ชื่อสมาชิกคนแรกแทน
        /// </summary>
        public static string CliqueDisplayName(GameState state, CliqueRecord c)
        {
            if (c == null) return Loc.Get("game.soc.clique.role.floater");
            var students = state?.world?.students;
            int myId = state?.player?.studentId ?? -1;
            int anchor = c.leaderId;
            if ((anchor < 0 || students == null || anchor >= students.Count) && c.memberIds != null)
                anchor = c.memberIds.FirstOrDefault(id => id != myId && students != null && id >= 0 && id < students.Count);
            if (anchor == myId && myId >= 0) return Loc.Get("game.soc.clique.name_mine");
            if (students == null || anchor < 0 || anchor >= students.Count || students[anchor] == null)
                return Loc.Get("game.soc.clique.role.floater");
            return Loc.Format("game.soc.clique.name", GameText.Nick(students[anchor]));
        }

        /// <summary>เพื่อนในกลุ่มเดียวกันที่คนนี้มักอยู่ด้วย (ชื่อเล่นสูงสุด max คน ไม่รวมผู้เล่น) · ไม่มีกลุ่มคืนค่าว่าง</summary>
        public static string OftenWithText(GameState state, Student s, int max)
        {
            var c = CliqueOfStudent(state, s);
            var students = state?.world?.students;
            if (c == null || c.memberIds == null || students == null) return "";
            int myId = state.player.studentId;
            var names = c.memberIds
                .Where(id => id != s.id && id != myId && id >= 0 && id < students.Count && students[id] != null
                    && !SocialSystem.IsGraduatedOrInactive(students[id]))
                .Select(id => students[id])
                .OrderByDescending(m => FindEdge(state, s.id, m.id)?.bond ?? 0)
                .Take(max)
                .Select(GameText.Nick)
                .ToList();
            return names.Count == 0 ? "" : string.Join(", ", names);
        }

        /// <summary>
        /// ผู้เล่นเข้าออกกลุ่มเองตามความสนิท ไม่มีปุ่มกด: อยู่กลุ่มเดียว (ไม่มีกลุ่มสำรอง)
        /// สนิทกับคนในกลุ่มพอ (CanJoinClique) = เข้ากลุ่มนั้นเอง · ไม่เหลือใครที่สนิทในกลุ่มเดิมแล้ว = ค่อย ๆ ห่างออกมา
        /// </summary>
        static void SyncPlayerMembership(GameState state)
        {
            var soc = state.social;
            int myId = state.player.studentId;

            // ระบบเดิมมีกลุ่มสำรอง: ไม่ใช้แล้ว ถอนออกเงียบ ๆ
            foreach (int sec in soc.playerSecondaryCliqueIds.ToList())
                LeaveClique(state, sec, silent: true);

            int CloseCount(CliqueRecord c) => c.memberIds.Count(mid =>
            {
                if (mid == myId) return false;
                var rel = PeopleSystem.FindStudentRelation(state, mid);
                return rel != null && rel.known && rel.close >= 50;
            });
            int Affinity(CliqueRecord c) => c.memberIds.Sum(mid =>
            {
                if (mid == myId) return 0;
                var rel = PeopleSystem.FindStudentRelation(state, mid);
                return rel != null && rel.known ? rel.close : 0;
            });

            var current = soc.playerPrimaryCliqueId > 0 ? FindClique(state, soc.playerPrimaryCliqueId) : null;
            if (current != null)
            {
                bool leadsIt = current.leaderId == myId;
                bool inRoom = CliquesInRoom(state, state.world.playerRoom).Any(x => x.id == current.id);
                if (inRoom && (leadsIt || CloseCount(current) > 0)) return;
                LeaveClique(state, current.id, silent: true);
                TurnEngine.AddFeed(state, "Users", "game.soc.clique.feed.left", CliqueDisplayName(state, current));
            }

            CliqueRecord best = null;
            int bestScore = int.MinValue;
            foreach (var c in CliquesInRoom(state, state.world.playerRoom))
            {
                if (c == null || c.memberIds.Count < 2 || !CanJoinClique(state, c, out _)) continue;
                int score = Affinity(c);
                if (score > bestScore) { best = c; bestScore = score; }
            }
            if (best != null) TryJoinClique(state, best.id, asPrimary: true);
        }

        public static string DefaultVibeForGroup(string group)
        {
            switch (group)
            {
                case "nerd": return "front_row_study";
                case "troll": return "back_row_chaos";
                case "jock": return "varsity_pack";
                case "artist": return "window_creatives";
                case "activist": return "council_crew";
                default: return "canteen_chill";
            }
        }

        static int LeaderScore(GameState state, Student s)
        {
            if (s == null) return 0;
            var tr = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            var sub = FindSubProfile(EffectiveSubArchetype(state, s));
            int sc = s.study / 3 + s.wealth * 4 + sub.CoupAmbition + (s.brain?.initiative ?? 0);
            if (tr.Contains("leader")) sc += 26;
            if (tr.Contains("confident")) sc += 14;
            if (tr.Contains("sociable")) sc += 14;
            if (tr.Contains("expressive")) sc += 8;
            if (tr.Contains("shy") || tr.Contains("loner") || tr.Contains("timid")) sc -= 20;
            if (tr.Contains("follower")) sc -= 14;
            return sc;
        }

        static void RefreshCliqueDominantGroup(GameState state, CliqueRecord c)
        {
            if (c == null || c.memberIds == null || c.memberIds.Count == 0) return;
            var counts = new Dictionary<string, int>();
            foreach (int id in c.memberIds)
            {
                if (id < 0 || id >= state.world.students.Count) continue;
                string g = GroupNameOf(state.world.students[id]);
                counts[g] = counts.TryGetValue(g, out int n) ? n + 1 : 1;
            }
            if (counts.Count == 0) return;
            var top = counts.OrderByDescending(kv => kv.Value).First();
            c.dominantGroup = top.Value * 2 >= c.memberIds.Count ? top.Key : "mixed";
            if (!c.playerFounded)
                c.vibeTag = c.dominantGroup == "mixed" ? "canteen_chill" : DefaultVibeForGroup(c.dominantGroup);
        }

        public static void RefreshRoomCliqueDiplomacy(GameState state, int roomId)
        {
            var roomCliques = state.social.cliques
                .Where(c => c != null && c.memberIds.Count >= 2 && (c.homeRoomId == roomId
                    || c.memberIds.Any(id => id >= 0 && id < state.world.students.Count && state.world.students[id].room == roomId)))
                .ToList();

            foreach (var c in roomCliques)
            {
                c.rivalCliqueIds.Clear();
                c.allyCliqueIds.Clear();
            }

            for (int i = 0; i < roomCliques.Count; i++)
            {
                for (int j = i + 1; j < roomCliques.Count; j++)
                {
                    var ca = roomCliques[i];
                    var cb = roomCliques[j];
                    int sumBond = 0, edgeCnt = 0, minBond = 0;
                    foreach (int ma in ca.memberIds)
                    {
                        foreach (int mb in cb.memberIds)
                        {
                            var e = FindEdge(state, ma, mb);
                            if (e != null) { sumBond += e.bond; edgeCnt++; if (e.bond < minBond) minBond = e.bond; }
                        }
                    }
                    int leaderBond = (ca.leaderId >= 0 && cb.leaderId >= 0) ? (FindEdge(state, ca.leaderId, cb.leaderId)?.bond ?? 0) : 0;
                    if (edgeCnt == 0 && ca.leaderId >= 0 && cb.leaderId >= 0
                        && ca.leaderId < state.world.students.Count && cb.leaderId < state.world.students.Count)
                    {
                        sumBond = PairNaturalCompatibility(state, state.world.students[ca.leaderId], state.world.students[cb.leaderId]);
                        edgeCnt = 1;
                    }
                    int avg = edgeCnt > 0 ? sumBond / edgeCnt : 0;
                    if (avg <= -16 || leaderBond <= -30 || minBond <= -45
                        || (ca.dominantGroup == "activist" && cb.dominantGroup == "troll" && avg < 4)
                        || (ca.dominantGroup == "troll" && cb.dominantGroup == "activist" && avg < 4))
                    {
                        if (!ca.rivalCliqueIds.Contains(cb.id)) ca.rivalCliqueIds.Add(cb.id);
                        if (!cb.rivalCliqueIds.Contains(ca.id)) cb.rivalCliqueIds.Add(ca.id);
                    }
                    else if (avg >= 24)
                    {
                        if (!ca.allyCliqueIds.Contains(cb.id)) ca.allyCliqueIds.Add(cb.id);
                        if (!cb.allyCliqueIds.Contains(ca.id)) cb.allyCliqueIds.Add(ca.id);
                    }
                }
            }
        }

        // ================= การประมวลผลสังคม NPC รายเทิร์น (Co-Actions, Politics, Anytime Migration, Player Upkeep) =================

        public static void OnTurnAdvance(GameState state, Random rng)
        {
            if (state?.world?.students == null || state.clock == null) return;
            OnTurnAdvance(state, rng, SocialSystem.ActiveNpcRooms(state));
        }

        internal static void OnTurnAdvance(GameState state, Random rng, Dictionary<int, List<Student>> byRoom)
        {
            Ensure(state);
            int turn = state.clock.Turn;
            int myRoom = state.world.playerRoom;
            int myId = state.player.studentId;

            // ทุกห้องในโรงเรียนเดินชีวิตละเอียดเท่ากัน (ผู้ออกแบบสั่ง 2026-12-02) จัดรายชื่อต่อห้องครั้งเดียวต่อเทิร์น
            foreach (int roomId in byRoom.Keys) EnsureRoomCliques(state, roomId);

            var cliquesByRoom = new Dictionary<int, List<CliqueRecord>>();
            foreach (var c in state.social.cliques)
            {
                if (c == null || c.memberIds.Count < 2) continue;
                if (!cliquesByRoom.TryGetValue(c.homeRoomId, out var cl)) cliquesByRoom[c.homeRoomId] = cl = new List<CliqueRecord>();
                cl.Add(c);
            }
            // ห้องผู้เล่นใช้ชุดเดิม: แก๊งที่มีคนในห้อง และแก๊งที่ผู้เล่นสังกัด
            var myRoomCliques = CliquesInRoom(state, myRoom);
            foreach (int cid in PlayerCliqueIds(state))
            {
                var pc = FindClique(state, cid);
                if (pc != null && !myRoomCliques.Any(x => x.id == pc.id)) myRoomCliques.Add(pc);
            }
            cliquesByRoom[myRoom] = myRoomCliques;

            // 1. กิจกรรมร่วมกันของแก๊ง (ทุกแก๊งทั้งโรงเรียน แก๊งละครั้ง)
            foreach (var c in state.social.cliques.ToList())
                if (c != null && c.memberIds.Count >= 2) SimulateCliqueTick(state, c, turn, rng);

            foreach (var kv in byRoom)
            {
                // 2. คู่ความสัมพันธ์ NPC กับ NPC ในห้อง (คบกัน ห่างกัน ทะเลาะ)
                SimulatePeerPairEvolution(state, kv.Value, turn, rng);
                // 3. การเมืองแก๊ง: ชิงหัวหน้า ดึงตัว ไล่ออก รับคนลอยเข้าแก๊ง
                var rc = cliquesByRoom.TryGetValue(kv.Key, out var clist) ? clist : new List<CliqueRecord>();
                SimulateCliquePolitics(state, kv.Key, rc, kv.Value, turn, rng);
            }

            // 4. เปลี่ยนกลุ่มอย่างมีเหตุผล: ตรวจหมุนเวียนทั่วโรงเรียน
            SimulateAnytimeGroupMigration(state, myRoom, turn, rng);

            // 4b. ตัดเส้นความสัมพันธ์ที่จืดและไม่ได้ขยับนาน คุมขนาดเซฟเมื่อจำลองทั้งโรงเรียน (ทุก 3 สัปดาห์)
            if (turn % 9 == 0) PruneFadedEdges(state, turn);

            // 5. บาลานซ์สังกัดแก๊งผู้เล่น: Upkeep (ไม่คุยหลุดแก๊ง) + Double-Agent Suspicion (นกสองหัว)
            SyncPlayerMembership(state);
            ProcessPlayerCliqueUpkeepAndFriction(state, turn, rng);
        }

        static void SimulateCliqueTick(GameState state, CliqueRecord c, int turn, Random rng)
        {
            if (c == null || c.memberIds.Count < 2) return;
            if (turn - c.lastActivityTurn < 2 && rng.Next(100) < 65) return; // เฉลี่ย 1–2 กิจกรรมต่อสัปดาห์

            int myId = state.player.studentId;
            var npcMembers = c.memberIds
                .Where(id => id != myId && id >= 0 && id < state.world.students.Count && !SocialSystem.IsGraduatedOrInactive(state.world.students[id]))
                .Select(id => state.world.students[id])
                .ToList();
            if (npcMembers.Count == 0) return;

            int phase = TurnEngine.TermPressurePhase(state.clock.week);
            string actKey = PickCliqueCoAction(state, c, npcMembers, phase, rng);
            c.lastActivityTurn = turn;
            c.lastActivityKey = actKey;

            bool isFriction = actKey == "clique_friction";
            int bondDelta = isFriction ? -9 : (actKey == "clique_sports_drill" || actKey == "clique_creative_jam" ? 5 : 4);
            int tensionDelta = isFriction ? 14 : -4;
            c.cohesion = Clamp(c.cohesion + (isFriction ? -10 : 3), 5, 100);
            if (actKey == "clique_civic_plan" || actKey == "clique_study_circle") c.status = Clamp(c.status + 2, 10, 100);

            foreach (var s in npcMembers)
            {
                NpcLifeSystem.OnGangActivity(state, s, isFriction, c.leaderId);
                if (actKey == "clique_study_circle") s.study = Clamp(s.study + (rng.Next(100) < 60 ? 1 : 0), 15, 98);
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (rel != null && rel.known)
                {
                    SocialSystem.EnsureNpcMind(state, s, rel);
                    if (actKey == "clique_chaos_game" || actKey == "clique_hangout_gossip")
                    {
                        rel.npcHappiness = Clamp(rel.npcHappiness + 5, 0, 100);
                        rel.npcStress = Clamp(rel.npcStress - 5, 0, 100);
                    }
                    else if (actKey == "clique_creative_jam")
                    {
                        rel.npcPain = Clamp(rel.npcPain - 7, 0, 100);
                        rel.npcHappiness = Clamp(rel.npcHappiness + 6, 0, 100);
                    }
                    else if (actKey == "clique_sports_drill")
                    {
                        rel.npcStress = Clamp(rel.npcStress - 6, 0, 100);
                    }
                    else if (isFriction)
                    {
                        rel.npcPain = Clamp(rel.npcPain + 7, 0, 100);
                        rel.npcStress = Clamp(rel.npcStress + 8, 0, 100);
                    }

                    // บันทึกชีวิตจริงของ NPC ลง npcLogs (จำกัดไม่ให้ล้น)
                    if (rel.npcLogs == null) rel.npcLogs = new List<FeedEntry>();
                    if (rel.npcLogs.Count == 0 || rel.npcLogs[rel.npcLogs.Count - 1].key != "game.soc.clique.log." + actKey)
                    {
                        PeopleSystem.AddNpcLog(rel, new FeedEntry
                        {
                            week = state.clock.week, day = state.clock.day,
                            icon = isFriction ? "FaceWarn" : "Users",
                            key = "game.soc.clique.log." + actKey,
                            args = new[] { "s:" + s.id, CliqueDisplayName(state, c) },
                        });
                    }
                }
            }

            // อัปเดต NpcPeerEdge ระหว่างสมาชิกแก๊งที่ทำกิจกรรมด้วยกัน
            for (int i = 0; i < npcMembers.Count; i++)
            {
                for (int j = i + 1; j < npcMembers.Count; j++)
                {
                    var e = GetOrCreateEdge(state, npcMembers[i].id, npcMembers[j].id);
                    e.bond = Clamp(e.bond + bondDelta, -100, 100);
                    e.tension = Clamp(e.tension + tensionDelta, 0, 100);
                    e.lastEventTurn = turn;
                    UpdateEdgeLabel(e, sameClique: true);
                }
                SyncBestFriendPointer(state, npcMembers[i]);
            }

            // กิจกรรมเมาท์/รวมกลุ่มของแก๊งมีโอกาสแพร่ชื่อเสียงผู้เล่นข้ามคนในแก๊ง (Clique Gossip Ripple)
            if (actKey == "clique_hangout_gossip" && npcMembers.Count >= 2)
            {
                var knownRels = npcMembers
                    .Select(m => PeopleSystem.FindStudentRelation(state, m.id))
                    .Where(r => r != null && r.known)
                    .ToList();
                if (knownRels.Count > 0)
                {
                    int avgClose = (int)knownRels.Average(r => r.close);
                    if (avgClose >= 62)
                    {
                        foreach (var m in npcMembers)
                        {
                            var mr = PeopleSystem.FindStudentRelation(state, m.id);
                            if (mr != null && mr.known && mr.close < avgClose - 10)
                                SocialSystem.AddClose(mr, 2);
                        }
                    }
                    else if (avgClose <= 22)
                    {
                        foreach (var m in npcMembers)
                        {
                            var mr = PeopleSystem.FindStudentRelation(state, m.id);
                            if (mr != null && mr.known && mr.trust > 25)
                                mr.trust = Clamp(mr.trust - 2, 0, 100);
                        }
                    }
                }
            }
        }

        static string PickCliqueCoAction(GameState state, CliqueRecord c, List<Student> members, int phase, Random rng)
        {
            if (c.cohesion < 34 && rng.Next(100) < 55) return "clique_friction";
            if (phase == 2 && rng.Next(100) < (c.dominantGroup == "nerd" ? 80 : 48)) return "clique_study_circle";

            int r = rng.Next(100);
            switch (c.dominantGroup)
            {
                case "nerd": return r < 60 ? "clique_study_circle" : r < 85 ? "clique_hangout_gossip" : "clique_civic_plan";
                case "troll": return r < 55 ? "clique_chaos_game" : r < 85 ? "clique_hangout_gossip" : "clique_friction";
                case "jock": return r < 60 ? "clique_sports_drill" : r < 88 ? "clique_chaos_game" : "clique_hangout_gossip";
                case "artist": return r < 62 ? "clique_creative_jam" : r < 90 ? "clique_hangout_gossip" : "clique_study_circle";
                case "activist": return r < 58 ? "clique_civic_plan" : r < 82 ? "clique_study_circle" : "clique_hangout_gossip";
                default: return r < 52 ? "clique_hangout_gossip" : r < 76 ? "clique_study_circle" : r < 90 ? "clique_chaos_game" : "clique_creative_jam";
            }
        }

        static void SimulatePeerPairEvolution(GameState state, List<Student> peers, int turn, Random rng)
        {
            int myId = state.player.studentId;
            if (peers == null || peers.Count < 4) return;
            int roomId = peers[0].room;

            // สุ่มคู่ NPC 6 คู่ต่อเทิร์นมาประเมินความรัก-ความเกลียดกันเองจริงตามเคมีและนิสัย
            // คู่ที่ 2 4 6 เลือกคนในแก๊งเดียวกันก่อน (คนที่เจอกันบ่อยความสัมพันธ์ขยับไวกว่า) ห้องจึงไม่นิ่ง
            for (int k = 0; k < 6; k++)
            {
                var sa = peers[rng.Next(peers.Count)];
                Student sb = null;
                if ((k & 1) == 1 && sa.cliqueId > 0)
                {
                    var mates = FindClique(state, sa.cliqueId)?.memberIds;
                    if (mates != null && mates.Count >= 2)
                    {
                        int mid = mates[rng.Next(mates.Count)];
                        if (mid != myId && mid >= 0 && mid < state.world.students.Count)
                        {
                            var ms = state.world.students[mid];
                            if (ms != null && ms.room == roomId && !SocialSystem.IsGraduatedOrInactive(ms)) sb = ms;
                        }
                    }
                }
                if (sb == null) sb = peers[rng.Next(peers.Count)];
                if (sa.id == sb.id) continue;

                var e = GetOrCreateEdge(state, sa.id, sb.id);
                int compat = PairNaturalCompatibility(state, sa, sb);
                bool sameC = sa.cliqueId > 0 && sa.cliqueId == sb.cliqueId;
                int delta = compat >= 14 ? rng.Next(2, 7)
                    : compat <= -10 ? -rng.Next(3, 9)
                    : rng.Next(-2, 4);

                // เพื่อนสนิทกันก็ทะเลาะกันได้บ้าง (ราว 3% ต่อครั้งที่สุ่มเจอคู่นี้) · Claude ตัดสินเอง 2026-12-02
                bool closePair = sa.friend == sb.id || sb.friend == sa.id || e.label == "bestie";
                bool wasOk = e.bond >= 0 && e.tension < 45;
                if (closePair && rng.Next(100) < 3) { delta = -rng.Next(22, 34); e.tension = Clamp(e.tension + 30, 0, 100); }

                e.bond = Clamp(e.bond + delta, -100, 100);
                if (delta < 0) e.tension = Clamp(e.tension - delta, 0, 100);
                else e.tension = Clamp(e.tension - 2, 0, 100);
                e.lastEventTurn = turn;
                UpdateEdgeLabel(e, sameC);
                if (closePair && wasOk && (e.bond < 0 || e.tension >= 45))
                    NpcLifeSystem.OnFight(state, sa, sb);

                SyncBestFriendPointer(state, sa);
                SyncBestFriendPointer(state, sb);
            }
        }

        static void SimulateCliquePolitics(GameState state, int roomId, List<CliqueRecord> activeCliques, List<Student> roomPeers, int turn, Random rng)
        {
            int myId = state.player.studentId;
            bool changed = false;

            foreach (var c in activeCliques)
            {
                if (c == null || c.memberIds.Count < 3) continue;

                // 1. Leader Coup (ชิงตำแหน่งหัวหน้าแก๊งเมื่อความเหนียวแน่นต่ำและมีผู้ท้าชิงที่เด่นกว่ามาก)
                if (c.leaderId != myId && c.leaderId >= 0 && c.leaderId < state.world.students.Count && c.cohesion < 56 && rng.Next(100) < 18)
                {
                    var curLeader = state.world.students[c.leaderId];
                    int ldrPower = LeaderScore(state, curLeader);
                    var challenger = c.memberIds
                        .Where(id => id != myId && id != c.leaderId && id >= 0 && id < state.world.students.Count)
                        .Select(id => state.world.students[id])
                        .OrderByDescending(s => LeaderScore(state, s))
                        .FirstOrDefault();

                    if (challenger != null && LeaderScore(state, challenger) >= ldrPower + 12)
                    {
                        int oldLdrId = curLeader.id;
                        curLeader.cliqueRole = "satellite";
                        challenger.cliqueRole = "leader";
                        c.leaderId = challenger.id;
                        c.cohesion = Clamp(c.cohesion - 8, 15, 100);
                        var eCoup = GetOrCreateEdge(state, oldLdrId, challenger.id);
                        eCoup.bond = Clamp(eCoup.bond - 28, -100, 100);
                        eCoup.tension = Clamp(eCoup.tension + 35, 0, 100);
                        UpdateEdgeLabel(eCoup, sameClique: true);
                        changed = true;
                        NpcLifeSystem.OnGangCoup(state, challenger.id, oldLdrId);

                        bool relevant = IsPlayerInClique(state, c.id)
                            || (PeopleSystem.FindStudentRelation(state, challenger.id)?.known ?? false)
                            || (PeopleSystem.FindStudentRelation(state, oldLdrId)?.known ?? false);
                        if (relevant)
                            TurnEngine.AddFeed(state, "Flag", "game.soc.clique.feed.coup", "s:" + challenger.id, "s:" + oldLdrId, CliqueDisplayName(state, c));
                    }
                }

                // 2. Expulsion / Leave (สมาชิกที่ bond เฉลี่ยในแก๊งติดลบ หรือแก๊งแตกวง)
                if (c.memberIds.Count >= 4 && rng.Next(100) < 22)
                {
                    int worstMember = -1;
                    int worstAvg = 999;
                    foreach (int mid in c.memberIds)
                    {
                        if (mid == myId || mid == c.leaderId || mid < 0 || mid >= state.world.students.Count) continue;
                        var bonds = c.memberIds.Where(o => o != mid && o != myId)
                            .Select(o => FindEdge(state, mid, o)?.bond ?? 10).ToList();
                        int avg = bonds.Count > 0 ? (int)bonds.Average() : 10;
                        if (avg < worstAvg) { worstAvg = avg; worstMember = mid; }
                    }
                    if (worstMember >= 0 && (worstAvg < 6 || (c.cohesion < 26 && worstAvg < 22)))
                    {
                        var leaving = state.world.students[worstMember];
                        c.memberIds.Remove(worstMember);
                        leaving.cliqueId = -1;
                        leaving.cliqueRole = "floater";
                        changed = true;

                        // ลองเช็กว่ามีแก๊งอื่นในห้องดึงตัวไปอยู่ด้วยหรือไม่ (Poaching!)
                        var poacher = activeCliques
                            .Where(oc => oc.id != c.id && oc.memberIds.Count < 7 && oc.leaderId >= 0 && oc.leaderId < state.world.students.Count)
                            .OrderByDescending(oc => FindEdge(state, worstMember, oc.leaderId)?.bond ?? PairNaturalCompatibility(state, leaving, state.world.students[oc.leaderId]))
                            .FirstOrDefault();

                        if (poacher != null && PairNaturalCompatibility(state, leaving, state.world.students[poacher.leaderId]) >= 12)
                        {
                            poacher.memberIds.Add(worstMember);
                            leaving.cliqueId = poacher.id;
                            leaving.cliqueRole = "satellite";
                            var pe = GetOrCreateEdge(state, worstMember, poacher.leaderId);
                            pe.bond = Clamp(pe.bond + 14, 15, 85);
                            UpdateEdgeLabel(pe, sameClique: true);
                            if (PeopleSystem.FindStudentRelation(state, worstMember)?.known ?? false)
                                TurnEngine.AddFeed(state, "Users", "game.soc.clique.feed.poached", "s:" + worstMember, CliqueDisplayName(state, poacher));
                        }
                        else
                        {
                            NpcLifeSystem.OnLeftGang(state, leaving, c.leaderId);
                            if (PeopleSystem.FindStudentRelation(state, worstMember)?.known ?? false)
                                TurnEngine.AddFeed(state, "FaceWarn", "game.soc.clique.feed.expelled", "s:" + worstMember, CliqueDisplayName(state, c));
                        }
                        RefreshCliqueDominantGroup(state, c);
                    }
                }
            }

            // 3. Floater ที่เข้าขากับแก๊งในห้องอาจถูกชวนเข้าแก๊งใหม่
            if (rng.Next(100) < 20)
            {
                var floaters = roomPeers.Where(s => s.cliqueId < 0).ToList();
                if (floaters.Count > 0 && activeCliques.Count > 0)
                {
                    var fl = floaters[rng.Next(floaters.Count)];
                    if (!PeopleSystem.EffectiveTraitsOf(state, fl).Contains("loner"))
                    {
                        var target = activeCliques.FirstOrDefault(c => c.memberIds.Count < 7 && c.leaderId >= 0
                            && c.leaderId < state.world.students.Count
                            && PairNaturalCompatibility(state, fl, state.world.students[c.leaderId]) >= 18);
                        if (target != null)
                        {
                            target.memberIds.Add(fl.id);
                            fl.cliqueId = target.id;
                            fl.cliqueRole = "satellite";
                            changed = true;
                        }
                    }
                }
            }

            if (changed || turn % 4 == 0)
                RefreshRoomCliqueDiplomacy(state, roomId);
        }

        // ================= การเปลี่ยนกลุ่มอย่างมีเหตุผลได้ทุกเมื่อ (Anytime Logical Group Migration) =================

        static void SimulateAnytimeGroupMigration(GameState state, int roomId, int turn, Random rng)
        {
            int myId = state.player.studentId;
            var candidates = new List<Student>();
            foreach (var s in state.world.students)
            {
                if (s == null || s.id == myId || SocialSystem.IsGraduatedOrInactive(s)) continue;
                bool inMyRoom = s.room == roomId;
                bool isKnown = PeopleSystem.FindStudentRelation(state, s.id)?.known ?? false;
                // คนทั้งโรงเรียนผลัดกันถูกตรวจ ราว 1 ใน 30 ต่อเทิร์น (แต่ละคนถูกตรวจทุก 10 สัปดาห์ เปลี่ยนกลุ่มได้ไม่ถี่กว่า 18 เทิร์นอยู่แล้ว)
                if (inMyRoom || isKnown) candidates.Add(s);
                else if (s.id % 30 == turn % 30) EvaluateNpcGroupMigration(state, s, turn, isAnnualPromotion: false);
            }

            // ตรวจแบบกระจายทุกเทิร์น (สุ่มตรวจ 10 คน + เพื่อนที่มีแรงชักจูงสูงจากผู้เล่น) เพื่อประหยัด CPU และเกิดได้ทุกเมื่อจริง
            int checkedCount = 0;
            foreach (var s in candidates.OrderByDescending(x => PeopleSystem.FindStudentRelation(state, x.id)?.playerNudgeScore ?? 0).ThenBy(_ => rng.Next()))
            {
                if (checkedCount >= 12 && (PeopleSystem.FindStudentRelation(state, s.id)?.playerNudgeScore ?? 0) < 12) break;
                checkedCount++;
                EvaluateNpcGroupMigration(state, s, turn, isAnnualPromotion: false);
            }
        }

        /// <summary>
        /// ประเมิน 5-Factor Identity Pull ให้ NPC เปลี่ยนกลุ่มได้ทุกเมื่อเมื่อมีเหตุผลรองรับจริง
        /// (คงนิสัยพื้นฐาน 5-6 อย่างไว้ครบถ้วน เพื่อรักษาเอกลักษณ์ตัวละคร)
        /// </summary>
        public static bool EvaluateNpcGroupMigration(GameState state, Student s, int turn, bool isAnnualPromotion)
        {
            if (state == null || s == null || s.id == state.player?.studentId || SocialSystem.IsGraduatedOrInactive(s))
                return false;
            if (!isAnnualPromotion && turn - s.lastGroupShiftTurn < 18) return false;
            if (isAnnualPromotion && turn - s.lastGroupShiftTurn < 6) return false;

            int curGroupIdx = Clamp(s.group, 0, CreationCatalog.Groups.Length - 1);
            string curGroup = CreationCatalog.Groups[curGroupIdx];
            var tr = new HashSet<string>(PeopleSystem.EffectiveTraitsOf(state, s));
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            var rm = (s.room >= 0 && s.room < state.world.rooms.Count) ? state.world.rooms[s.room] : null;

            // คำนวณ Identity Pull Score ของแต่ละกลุ่ม (0..100)
            var pull = new int[CreationCatalog.Groups.Length];
            int iNerd = GroupIndexOf("nerd"), iTroll = GroupIndexOf("troll"), iJock = GroupIndexOf("jock"),
                iArt = GroupIndexOf("artist"), iAct = GroupIndexOf("activist"), iOrd = GroupIndexOf("ordinary");

            // แรงยึดกลุ่มเดิม (inertia) ขึ้นอยู่กับนิสัยและเฉดย่อย
            var sub = FindSubProfile(EffectiveSubArchetype(state, s));
            pull[curGroupIdx] += 42 + sub.LoyaltyAnchor / 2
                + (tr.Contains("loyal_bro") || tr.Contains("serious") || tr.Contains("idealist") ? 8 : 0)
                - (tr.Contains("follower") || tr.Contains("easily_bored") || tr.Contains("compromising") ? 7 : 0);

            // ปัจจัยที่ 1: ผลการเรียน ห้องเรียน และสายการเรียน ม.4
            if (s.study >= 78) pull[iNerd] += 30;
            else if (s.study >= 68) pull[iNerd] += 14;
            else if (s.study < 46) { pull[iNerd] -= 18; pull[iTroll] += 18; pull[iOrd] += 14; }
            if (rm != null && (rm.kind == "stem" || rm.number <= 2)) pull[iNerd] += 14;
            if (!string.IsNullOrEmpty(s.trackId))
            {
                if (s.trackId == CurriculumCatalog.TrackGifted || s.trackId == CurriculumCatalog.TrackSciMath) pull[iNerd] += 16;
                else if (s.trackId.StartsWith("arts_lang") || s.trackId == CurriculumCatalog.TrackArtsGeneral) pull[iArt] += 18;
                else if (s.trackId == CurriculumCatalog.TrackArtsSocial) pull[iAct] += 16;
            }
            // โตขึ้นตอน ม.ปลาย (ม.4-ม.6) สายเกรียนที่เกรดโอเคมีแนวโน้มโตขึ้นเป็น ordinary/jock
            if (curGroup == "troll" && s.grade >= 4 && s.study >= 56) { pull[iOrd] += 22; pull[iJock] += 12; }

            // ปัจจัยที่ 2: อิทธิพลของแก๊งที่สังกัดและเพื่อนสนิทจริง (Clique Peer Pull)
            var clique = CliqueOfStudent(state, s);
            if (clique != null && clique.memberIds.Count >= 3)
            {
                int sameDom = 0;
                foreach (int mid in clique.memberIds)
                {
                    if (mid == s.id || mid < 0 || mid >= state.world.students.Count) continue;
                    int mg = state.world.students[mid].group;
                    if (mg >= 0 && mg < pull.Length) pull[mg] += 8;
                    if (GroupNameOf(state.world.students[mid]) == clique.dominantGroup) sameDom++;
                }
                if (clique.dominantGroup != "mixed" && sameDom >= 2)
                    pull[GroupIndexOf(clique.dominantGroup)] += 16;
            }
            if (s.friend >= 0 && s.friend < state.world.students.Count)
            {
                int fg = state.world.students[s.friend].group;
                if (fg >= 0 && fg < pull.Length) pull[fg] += 12;
            }

            // ปัจจัยที่ 3: สภาวะจิตใจ / หมดไฟ / บาดแผลใจ
            if (rel != null && rel.mindInit)
            {
                if (curGroup == "nerd" && (rel.npcStress >= 72 || rel.npcPain >= 58))
                {
                    pull[iNerd] -= 22;
                    pull[iOrd] += 22;
                    pull[iArt] += 18;
                }
                if (rel.npcPain >= 60 && (tr.Contains("sensitive_feelings") || tr.Contains("artsy")))
                    pull[iArt] += 18;
            }

            // ปัจจัยที่ 4: บทบาทในห้องเรียน / อุดมการณ์ / กีฬา / ศิลปะ
            if (rm != null && rm.head == s.id) pull[iAct] += 30;
            if (s.party >= 0) pull[iAct] += 16;
            if (Math.Abs(s.liberty) + Math.Abs(s.equality) >= 110) pull[iAct] += 16;
            if (tr.Contains("sporty") || tr.Contains("competitive")) pull[iJock] += 18;
            if (tr.Contains("artsy") || tr.Contains("music_lover")) pull[iArt] += 18;
            if (tr.Contains("funny") || tr.Contains("rule_breaker") || tr.Contains("gamer")) pull[iTroll] += 16;
            if (tr.Contains("volunteer") || tr.Contains("leader") || tr.Contains("idealist")) pull[iAct] += 16;

            // ปัจจัยที่ 5: อิทธิพลจากผู้เล่นเมื่อสนิทกันจริง (Player Influence)
            if (rel != null && rel.known && rel.close >= 58 && rel.playerNudgeGroup >= 0 && rel.playerNudgeGroup < pull.Length)
                pull[rel.playerNudgeGroup] += Math.Min(36, rel.playerNudgeScore * 3);

            // หาเป้าหมายที่ชนะแรงยึดเดิมชัดเจน (+16 ขึ้นไป และคะแนนรวม >= 60)
            int bestIdx = curGroupIdx;
            int bestPull = pull[curGroupIdx];
            for (int g = 0; g < pull.Length; g++)
            {
                if (g == curGroupIdx) continue;
                if (pull[g] >= 60 && pull[g] >= pull[curGroupIdx] + 16 && pull[g] > bestPull)
                {
                    bestPull = pull[g];
                    bestIdx = g;
                }
            }
            if (bestIdx == curGroupIdx) return false;

            // ดำเนินการเปลี่ยนกลุ่ม! (คง s.traits เดิมไว้ 100% ตามข้อตกลง)
            string oldGroup = CreationCatalog.Groups[curGroupIdx];
            string newGroup = CreationCatalog.Groups[bestIdx];
            s.group = bestIdx;
            s.subArchetype = InferSubArchetype(state, s);
            s.lastGroupShiftTurn = turn;
            if (s.groupHistory == null) s.groupHistory = new List<string>();
            s.groupHistory.Add(oldGroup + ">" + newGroup + "@" + (state.clock?.week ?? 1));

            // ปรับสมดุล Study / Ideology เบา ๆ ให้สะท้อนตัวตนใหม่ (ไม่แตะต้อง traits)
            if (newGroup == "nerd") s.study = Clamp(s.study + 4, 15, 98);
            else if (newGroup == "troll") s.study = Clamp(s.study - 3, 15, 98);
            else if (newGroup == "activist") s.activity = Clamp(s.activity + 15, -100, 100);

            if (clique != null) RefreshCliqueDominantGroup(state, clique);
            if (rel != null && rel.playerNudgeGroup == bestIdx) { rel.playerNudgeScore = 0; rel.playerNudgeGroup = -1; }
            if (!isAnnualPromotion) NpcLifeSystem.OnGroupSwitched(state, s, bestIdx);

            if (rel != null && rel.known)
            {
                SocialSystem.RecordMemory(state, rel, "event", "group_shift", newGroup, 50, 50, -1, 50, 14, true,
                    "game.soc.clique.mem.group_shift", "s:" + s.id, "k:cc.group." + oldGroup, "k:cc.group." + newGroup);
                TurnEngine.AddFeed(state, "Users", "game.soc.clique.feed.group_shift",
                    "s:" + s.id, "k:cc.group." + oldGroup, "k:cc.group." + newGroup);
            }
            return true;
        }

        public static void RecordPlayerGroupNudge(GameState state, Relation rel, SocialCatalog.TalkTopic topic, int reaction)
        {
            if (rel == null || topic == null || reaction < 12 || rel.close < 52) return;
            int targetGroup = -1;
            if (topic.Category == "study") targetGroup = GroupIndexOf("nerd");
            else if (topic.Category == "games" || topic.Id == "wd06") targetGroup = GroupIndexOf("troll");
            else if (topic.Category == "sports") targetGroup = GroupIndexOf("jock");
            else if (topic.Category == "music" || topic.Category == "media" || topic.Category == "hobby") targetGroup = GroupIndexOf("artist");
            else if (SocialSystem.IsIdeologyTopic(topic)) targetGroup = GroupIndexOf("activist");
            if (targetGroup < 0) return;

            if (rel.playerNudgeGroup == targetGroup) rel.playerNudgeScore = Math.Min(20, rel.playerNudgeScore + 2);
            else { rel.playerNudgeGroup = targetGroup; rel.playerNudgeScore = 2; }
        }

        // ================= ระบบสังกัดแก๊งของผู้เล่น (1 Primary + Unlimited Secondary / Floater + Found Clique) =================

        public static List<int> PlayerCliqueIds(GameState state)
        {
            var list = new List<int>();
            var soc = state?.social;
            if (soc == null) return list;
            if (soc.playerPrimaryCliqueId > 0) list.Add(soc.playerPrimaryCliqueId);
            if (soc.playerSecondaryCliqueIds != null)
                foreach (int id in soc.playerSecondaryCliqueIds)
                    if (id > 0 && !list.Contains(id)) list.Add(id);
            return list;
        }

        public static bool IsPlayerInClique(GameState state, int cliqueId) =>
            cliqueId > 0 && PlayerCliqueIds(state).Contains(cliqueId);

        public static bool IsPlayerFloater(GameState state) => PlayerCliqueIds(state).Count == 0;

        public static bool AreCliquesRivals(GameState state, int cliqueIdA, int cliqueIdB)
        {
            if (cliqueIdA <= 0 || cliqueIdB <= 0 || cliqueIdA == cliqueIdB) return false;
            var ca = FindClique(state, cliqueIdA);
            var cb = FindClique(state, cliqueIdB);
            return (ca != null && ca.rivalCliqueIds.Contains(cliqueIdB)) || (cb != null && cb.rivalCliqueIds.Contains(cliqueIdA));
        }

        public static PlayerCliqueUpkeep FindOrCreateUpkeep(GameState state, int cliqueId)
        {
            var soc = SocialSystem.Ensure(state);
            var up = soc.cliqueUpkeeps.FirstOrDefault(u => u.cliqueId == cliqueId);
            if (up != null) return up;
            up = new PlayerCliqueUpkeep { cliqueId = cliqueId, lastInteractTurn = state.clock?.Turn ?? 0, standing = 58 };
            soc.cliqueUpkeeps.Add(up);
            return up;
        }

        public static void TouchPlayerCliqueInteraction(GameState state, Student s, int standingDelta)
        {
            if (state == null || s == null || s.cliqueId <= 0) return;
            if (!IsPlayerInClique(state, s.cliqueId)) return;
            var up = FindOrCreateUpkeep(state, s.cliqueId);
            up.lastInteractTurn = state.clock?.Turn ?? 0;
            up.standing = Clamp(up.standing + standingDelta, 0, 100);
        }

        public static bool CanJoinClique(GameState state, CliqueRecord c, out string reasonKey)
        {
            reasonKey = "";
            if (state == null || c == null) { reasonKey = "game.soc.clique.err.not_found"; return false; }
            if (IsPlayerInClique(state, c.id)) { reasonKey = "game.soc.clique.err.already_in"; return false; }
            if (HostilitySystem.GetCliqueHostility(state, c.id) >= 55) { reasonKey = "game.hos.clique.err.boycott"; return false; }
            if (state.player != null && state.player.suspicion >= HostilitySystem.SuspicionGangBlock && (c.dominantGroup == "nerd" || c.dominantGroup == "activist"))
            {
                reasonKey = "game.hos.clique.err.sin_reputation";
                return false;
            }

            int myId = state.player.studentId;
            int closeMembers = 0;
            bool leaderOk = false;
            foreach (int mid in c.memberIds)
            {
                if (mid == myId) continue;
                var rel = PeopleSystem.FindStudentRelation(state, mid);
                if (rel == null || !rel.known) continue;
                if (mid == c.leaderId)
                {
                    if (rel.hadBrokenTrust || rel.close < 20 || rel.hate >= HostilitySystem.HateHostile) { reasonKey = "game.soc.clique.err.leader_hostile"; return false; }
                    if (rel.close >= 60 && rel.trust >= 48) leaderOk = true;
                }
                if (rel.close >= 50 && rel.hate < 35) closeMembers++;
            }

            if (leaderOk || closeMembers >= 2) return true;
            reasonKey = "game.soc.clique.err.need_friends";
            return false;
        }

        public static CliqueActionResult TryJoinClique(GameState state, int cliqueId, bool asPrimary)
        {
            Ensure(state);
            var soc = state.social;
            var c = FindClique(state, cliqueId);
            if (!CanJoinClique(state, c, out var errKey))
                return new CliqueActionResult(false, Loc.Get(errKey));

            int myId = state.player.studentId;
            if (!c.memberIds.Contains(myId)) c.memberIds.Add(myId);

            if (asPrimary || soc.playerPrimaryCliqueId <= 0)
            {
                // ย้ายแก๊งหลักเดิมไปเป็นสำรอง (ถ้ามี)
                if (soc.playerPrimaryCliqueId > 0 && soc.playerPrimaryCliqueId != cliqueId
                    && !soc.playerSecondaryCliqueIds.Contains(soc.playerPrimaryCliqueId))
                    soc.playerSecondaryCliqueIds.Add(soc.playerPrimaryCliqueId);
                soc.playerSecondaryCliqueIds.Remove(cliqueId);
                soc.playerPrimaryCliqueId = cliqueId;
                if (state.Me != null) { state.Me.cliqueId = cliqueId; state.Me.cliqueRole = "core"; }
            }
            else
            {
                if (!soc.playerSecondaryCliqueIds.Contains(cliqueId))
                    soc.playerSecondaryCliqueIds.Add(cliqueId);
            }

            var up = FindOrCreateUpkeep(state, cliqueId);
            up.lastInteractTurn = state.clock?.Turn ?? 0;
            up.standing = Math.Max(up.standing, 60);

            string cName = CliqueDisplayName(state, c);
            TurnEngine.AddFeed(state, "Users", asPrimary ? "game.soc.clique.feed.joined_primary" : "game.soc.clique.feed.joined_secondary", cName);
            return new CliqueActionResult(true, Loc.Format("game.soc.clique.msg.joined", cName), cliqueId);
        }

        public static CliqueActionResult TrySwitchPrimaryClique(GameState state, int cliqueId)
        {
            Ensure(state);
            var soc = state.social;
            if (soc.playerPrimaryCliqueId == cliqueId) return new CliqueActionResult(true, "", cliqueId);
            if (!soc.playerSecondaryCliqueIds.Contains(cliqueId))
                return new CliqueActionResult(false, Loc.Get("game.soc.clique.err.not_member"));

            int oldPrimary = soc.playerPrimaryCliqueId;
            soc.playerSecondaryCliqueIds.Remove(cliqueId);
            if (oldPrimary > 0 && !soc.playerSecondaryCliqueIds.Contains(oldPrimary))
                soc.playerSecondaryCliqueIds.Add(oldPrimary);
            soc.playerPrimaryCliqueId = cliqueId;
            if (state.Me != null) { state.Me.cliqueId = cliqueId; state.Me.cliqueRole = FindClique(state, cliqueId)?.leaderId == state.player.studentId ? "leader" : "core"; }

            var c = FindClique(state, cliqueId);
            return new CliqueActionResult(true, Loc.Format("game.soc.clique.msg.switched_primary", CliqueDisplayName(state, c)), cliqueId);
        }

        public static CliqueActionResult LeaveClique(GameState state, int cliqueId, bool silent = false)
        {
            Ensure(state);
            var soc = state.social;
            var c = FindClique(state, cliqueId);
            int myId = state.player.studentId;
            bool wasPrimary = soc.playerPrimaryCliqueId == cliqueId;
            bool wasSec = soc.playerSecondaryCliqueIds.Remove(cliqueId);
            if (!wasPrimary && !wasSec) return new CliqueActionResult(false, Loc.Get("game.soc.clique.err.not_member"));

            if (wasPrimary)
            {
                if (soc.playerSecondaryCliqueIds.Count > 0)
                {
                    soc.playerPrimaryCliqueId = soc.playerSecondaryCliqueIds[0];
                    soc.playerSecondaryCliqueIds.RemoveAt(0);
                    if (state.Me != null) { state.Me.cliqueId = soc.playerPrimaryCliqueId; state.Me.cliqueRole = "core"; }
                }
                else
                {
                    soc.playerPrimaryCliqueId = -1;
                    if (state.Me != null) { state.Me.cliqueId = -1; state.Me.cliqueRole = "floater"; }
                }
            }

            soc.cliqueUpkeeps.RemoveAll(u => u.cliqueId == cliqueId);
            if (c != null)
            {
                c.memberIds.Remove(myId);
                if (c.leaderId == myId)
                {
                    var nextLdr = c.memberIds.Where(id => id >= 0 && id < state.world.students.Count)
                        .Select(id => state.world.students[id])
                        .OrderByDescending(s => LeaderScore(state, s))
                        .FirstOrDefault();
                    c.leaderId = nextLdr?.id ?? -1;
                    if (nextLdr != null) nextLdr.cliqueRole = "leader";
                }
                if (!silent) TurnEngine.AddFeed(state, "Users", "game.soc.clique.feed.left", CliqueDisplayName(state, c));
            }
            return new CliqueActionResult(true, Loc.Format("game.soc.clique.msg.left", CliqueDisplayName(state, c)), cliqueId);
        }

        public static CliqueActionResult TryFoundCustomClique(GameState state, string customName, string dominantGroup, List<int> recruitIds)
        {
            Ensure(state);
            var soc = state.social;
            int myId = state.player.studentId;
            if (recruitIds == null) recruitIds = new List<int>();

            var validMembers = new List<int>();
            foreach (int rid in recruitIds.Distinct())
            {
                if (rid == myId || rid < 0 || rid >= state.world.students.Count) continue;
                var s = state.world.students[rid];
                if (SocialSystem.IsGraduatedOrInactive(s)) continue;
                var rel = PeopleSystem.FindStudentRelation(state, rid);
                if (rel != null && rel.known && rel.close >= 58 && rel.trust >= 50)
                    validMembers.Add(rid);
            }
            if (validMembers.Count < 2)
                return new CliqueActionResult(false, Loc.Get("game.soc.clique.err.found_need_2"));

            string grp = CreationCatalog.Groups.Contains(dominantGroup) ? dominantGroup : GroupNameOf(state.Me);
            var c = new CliqueRecord
            {
                id = soc.nextCliqueId++,
                homeRoomId = state.world.playerRoom,
                customName = string.IsNullOrWhiteSpace(customName) ? "" : customName.Trim(),
                dominantGroup = grp,
                vibeTag = string.IsNullOrWhiteSpace(customName) ? "player_crew" : DefaultVibeForGroup(grp),
                leaderId = myId,
                cohesion = 84,
                status = 60,
                lastActivityTurn = state.clock?.Turn ?? 0,
                playerFounded = true,
            };
            c.memberIds.Add(myId);

            foreach (int rid in validMembers)
            {
                var s = state.world.students[rid];
                var oldC = CliqueOfStudent(state, s);
                if (oldC != null)
                {
                    oldC.memberIds.Remove(rid);
                    if (oldC.leaderId == rid)
                    {
                        var repl = oldC.memberIds.Where(id => id != myId && id >= 0 && id < state.world.students.Count)
                            .Select(id => state.world.students[id]).OrderByDescending(x => LeaderScore(state, x)).FirstOrDefault();
                        oldC.leaderId = repl?.id ?? -1;
                        if (repl != null) repl.cliqueRole = "leader";
                    }
                }
                c.memberIds.Add(rid);
                s.cliqueId = c.id;
                s.cliqueRole = "core";
            }

            // เชื่อม Peer Edges ระหว่างสมาชิกผู้ก่อตั้งแก๊งใหม่
            for (int i = 0; i < validMembers.Count; i++)
                for (int j = i + 1; j < validMembers.Count; j++)
                {
                    var e = GetOrCreateEdge(state, validMembers[i], validMembers[j]);
                    e.bond = Clamp(Math.Max(e.bond + 20, 45), 35, 90);
                    UpdateEdgeLabel(e, sameClique: true);
                }

            soc.cliques.Add(c);
            if (soc.playerPrimaryCliqueId > 0 && !soc.playerSecondaryCliqueIds.Contains(soc.playerPrimaryCliqueId))
                soc.playerSecondaryCliqueIds.Add(soc.playerPrimaryCliqueId);
            soc.playerPrimaryCliqueId = c.id;
            if (state.Me != null) { state.Me.cliqueId = c.id; state.Me.cliqueRole = "leader"; }

            var up = FindOrCreateUpkeep(state, c.id);
            up.standing = 88;
            up.lastInteractTurn = state.clock?.Turn ?? 0;

            RefreshRoomCliqueDiplomacy(state, state.world.playerRoom);
            string cName = CliqueDisplayName(state, c);
            TurnEngine.AddFeed(state, "Flag", "game.soc.clique.feed.founded", cName, "n:" + c.memberIds.Count);
            return new CliqueActionResult(true, Loc.Format("game.soc.clique.msg.founded", cName), c.id);
        }

        public static CliqueActionResult TryChallengeCliqueLeadership(GameState state, int cliqueId)
        {
            Ensure(state);
            var c = FindClique(state, cliqueId);
            int myId = state.player.studentId;
            if (c == null || !IsPlayerInClique(state, cliqueId))
                return new CliqueActionResult(false, Loc.Get("game.soc.clique.err.not_member"));
            if (c.leaderId == myId)
                return new CliqueActionResult(false, Loc.Get("game.soc.clique.err.already_leader"));

            var up = FindOrCreateUpkeep(state, cliqueId);
            var npcMates = c.memberIds.Where(id => id != myId && id >= 0 && id < state.world.students.Count).ToList();
            double avgClose = npcMates.Count == 0 ? 0 : npcMates.Average(id => PeopleSystem.FindStudentRelation(state, id)?.close ?? 0);

            if (up.standing < 76 || avgClose < 65)
                return new CliqueActionResult(false, Loc.Get("game.soc.clique.err.leader_need_standing"));

            if (c.leaderId >= 0 && c.leaderId < state.world.students.Count)
            {
                var oldLdr = state.world.students[c.leaderId];
                oldLdr.cliqueRole = "core";
                var oldRel = PeopleSystem.FindStudentRelation(state, oldLdr.id);
                if (oldRel != null) { oldRel.respect = Clamp(oldRel.respect + 4, 0, 100); oldRel.npcStress = Clamp(oldRel.npcStress + 8, 0, 100); }
            }
            c.leaderId = myId;
            if (state.Me != null && state.social.playerPrimaryCliqueId == cliqueId) state.Me.cliqueRole = "leader";
            TurnEngine.AddFeed(state, "Flag", "game.soc.clique.feed.player_leader", CliqueDisplayName(state, c));
            return new CliqueActionResult(true, Loc.Format("game.soc.clique.msg.became_leader", CliqueDisplayName(state, c)), cliqueId);
        }

        static void ProcessPlayerCliqueUpkeepAndFriction(GameState state, int turn, Random rng)
        {
            var soc = state.social;
            var myCliques = PlayerCliqueIds(state);
            if (myCliques.Count == 0)
            {
                soc.doubleAgentSuspicion = Math.Max(0, soc.doubleAgentSuspicion - 10);
                return;
            }

            // 1. Social Upkeep: ไม่คุยกับแก๊งไหนนาน -> standing ตก -> หลุดจากแก๊งนั้น
            int overloadPenalty = Math.Max(0, myCliques.Count - 2) * 2; // อยู่เกิน 2 แก๊งพร้อมกัน ดูแลยากขึ้น
            foreach (int cid in myCliques.ToList())
            {
                var c = FindClique(state, cid);
                if (c == null || c.memberIds.Count < 2) { LeaveClique(state, cid, silent: true); continue; }
                var up = FindOrCreateUpkeep(state, cid);
                int idle = turn - up.lastInteractTurn;
                int grace = cid == soc.playerPrimaryCliqueId ? 9 : 7;
                // เครดิตในกลุ่มยังลดลงเมื่อห่างหาย แต่การหลุดกลุ่มตัดสินจากความสนิทใน SyncPlayerMembership เท่านั้น
                if (idle > grace && (idle - grace) % 3 == 0)
                    up.standing = Clamp(up.standing - (8 + overloadPenalty), 0, 100);
            }

            // 2. Loyalty Friction (Double-Agent Suspicion): นับคู่แก๊งคู่กัดที่ผู้เล่นแอบสังกัดพร้อมกัน
            myCliques = PlayerCliqueIds(state);
            int rivalPairs = 0;
            bool hasGossipWatcher = false;
            for (int i = 0; i < myCliques.Count; i++)
            {
                for (int j = i + 1; j < myCliques.Count; j++)
                {
                    if (AreCliquesRivals(state, myCliques[i], myCliques[j]))
                    {
                        rivalPairs++;
                        var ca = FindClique(state, myCliques[i]);
                        if (ca != null && ca.memberIds.Any(id => id != state.player.studentId && id >= 0 && id < state.world.students.Count
                            && PeopleSystem.EffectiveTraitsOf(state, state.world.students[id]).Contains("gossip")))
                            hasGossipWatcher = true;
                    }
                }
            }

            if (rivalPairs > 0)
            {
                int gain = rivalPairs * (hasGossipWatcher ? 11 : 8);
                soc.doubleAgentSuspicion = Clamp(soc.doubleAgentSuspicion + gain, 0, 100);
            }
            else
            {
                soc.doubleAgentSuspicion = Math.Max(0, soc.doubleAgentSuspicion - 8);
            }
        }

        /// <summary>สรุป Passive Perks & Trade-offs ของผู้เล่นจาก Primary (100%) + Secondary (38%) หรือ Floater</summary>
        public static PlayerPerkSummary ComputePlayerPerks(GameState state)
        {
            if (state?.social == null) return new PlayerPerkSummary(true, 0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0);
            var ids = PlayerCliqueIds(state);
            if (ids.Count == 0)
                return new PlayerPerkSummary(true, 0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0);

            double studyEff = 0, hapRec = 0, fatRec = 0, burn = 0, pop = 0, recBulk = 0, tFric = 0, sFloor = 0;
            int primaryId = state.social.playerPrimaryCliqueId;
            double secBudget = 0;

            foreach (int cid in ids)
            {
                var c = FindClique(state, cid);
                if (c == null) continue;
                bool isPrim = cid == primaryId;
                double w = isPrim ? 1.0 : 0.38;
                if (!isPrim)
                {
                    if (secBudget >= 0.76) w = 0.15; // Diminishing returns กันฟาร์มหลายแก๊งจนล้น
                    secBudget += w;
                }

                switch (c.dominantGroup)
                {
                    case "nerd":
                        studyEff += 0.12 * w;
                        sFloor = Math.Max(sFloor, isPrim ? 50 : 42);
                        break;
                    case "troll":
                        hapRec += 3.0 * w;
                        burn += 1.0 * w;
                        tFric += 1.5 * w;
                        break;
                    case "jock":
                        fatRec += 3.5 * w;
                        pop += 2.0 * w;
                        break;
                    case "artist":
                        hapRec += 3.0 * w;
                        burn += 1.8 * w;
                        break;
                    case "activist":
                        pop += 4.0 * w;
                        recBulk += 22.0 * w;
                        break;
                    default: // ordinary / mixed
                        hapRec += 1.5 * w;
                        fatRec += 1.5 * w;
                        break;
                }
            }

            int rivalPairs = 0;
            for (int i = 0; i < ids.Count; i++)
                for (int j = i + 1; j < ids.Count; j++)
                    if (AreCliquesRivals(state, ids[i], ids[j])) rivalPairs++;

            return new PlayerPerkSummary(false,
                Math.Min(0.18, studyEff),
                (int)Math.Round(Math.Min(4.0, hapRec)),
                (int)Math.Round(Math.Min(4.0, fatRec)),
                (int)Math.Round(Math.Min(2.0, burn)),
                (int)Math.Round(Math.Min(5.0, pop)),
                (int)Math.Round(Math.Min(30.0, recBulk)),
                (int)Math.Round(Math.Min(2.0, tFric)),
                (int)Math.Round(sFloor),
                0,
                ids.Count,
                rivalPairs);
        }

        // ================= ผลกระทบลูกโซ่ระดับแก๊ง & ผังความสัมพันธ์จริง (แทนตัวสุ่มเก่า) =================

        /// <summary>ทำดีหรือมีเรื่องกับสมาชิกหลัก/แกนนำแก๊ง -> กระจายแรงกระเพื่อมไปยังสมาชิกคนอื่นในแก๊งเดียวกัน</summary>
        public static void ApplyCliqueRipple(GameState state, Student target, int reaction, int dClose, int dTrust)
        {
            if (state == null || target == null || target.cliqueId <= 0) return;
            var c = FindClique(state, target.cliqueId);
            if (c == null || c.memberIds.Count < 2) return;

            bool highRole = target.cliqueRole == "leader" || target.cliqueRole == "core";
            int rippleClose = 0, rippleTrust = 0;
            if (reaction >= 18 && dClose > 0) { rippleClose = highRole ? 2 : 1; rippleTrust = highRole ? 2 : 1; }
            else if (reaction <= -14 || dTrust <= -5) { rippleClose = highRole ? -3 : -1; rippleTrust = highRole ? -4 : -2; }
            if (rippleClose == 0 && rippleTrust == 0) return;

            int myId = state.player.studentId;
            foreach (int mid in c.memberIds)
            {
                if (mid == target.id || mid == myId || mid < 0 || mid >= state.world.students.Count) continue;
                var mRel = PeopleSystem.FindStudentRelation(state, mid);
                if (mRel == null || !mRel.known) continue;
                SocialSystem.AddClose(mRel, rippleClose);
                mRel.trust = Clamp(mRel.trust + rippleTrust, 0, 100);
            }
        }

        /// <summary>เช็กว่าผู้เล่นอยู่แก๊งคู่กัดของ NPC หรือไม่ (Floater จะไม่โดนบทลงโทษนี้)</summary>
        public static bool IsPlayerInRivalCliqueOf(GameState state, Student s)
        {
            if (state == null || s == null || s.cliqueId <= 0 || IsPlayerFloater(state)) return false;
            foreach (int cid in PlayerCliqueIds(state))
                if (AreCliquesRivals(state, cid, s.cliqueId)) return true;
            return false;
        }

        /// <summary>แทนที่ BuildRelationshipTree แบบสุ่มคงที่ด้วยกราฟแก๊งและ NpcPeerEdge ที่เกิดขึ้นจริงในเซฟนี้</summary>
        public static NpcRelationshipTree BuildRealRelationshipTree(GameState state, Student s, Relation relWithPlayer)
        {
            var tree = new NpcRelationshipTree();
            if (state?.world?.students == null || s == null) return tree;
            Ensure(state);
            if (s.room >= 0) EnsureRoomCliques(state, s.room);

            var clique = CliqueOfStudent(state, s);
            string grp = GroupNameOf(s);
            tree.CircleArchetypeKey = clique != null
                ? "game.soc.clique.vibe." + (string.IsNullOrEmpty(clique.vibeTag) ? "canteen_chill" : clique.vibeTag)
                : "game.soc.tree.circle." + grp;

            if (relWithPlayer == null || !relWithPlayer.known)
                tree.PlayerPositionKey = "game.soc.tree.pos.outsider";
            else if (clique != null && IsPlayerInClique(state, clique.id))
                tree.PlayerPositionKey = "game.soc.tree.pos.inner_core";
            else if (IsPlayerInRivalCliqueOf(state, s))
                tree.PlayerPositionKey = "game.soc.tree.pos.tension";
            else
            {
                var cSt = SocialSystem.EvaluateCloseStatus(state, s, relWithPlayer);
                if (cSt.Id == "sworn_friend" || cSt.Id == "best_friend" || cSt.Id == "kindred_mind")
                    tree.PlayerPositionKey = "game.soc.tree.pos.inner_core";
                else if (cSt.Id == "close_friend" || cSt.Id == "chaotic_duo" || cSt.Id == "secret_ally" || cSt.Id == "reconciled_buddy")
                    tree.PlayerPositionKey = "game.soc.tree.pos.inner_circle";
                else if (cSt.Id == "awkward_ex_friend" || cSt.Id == "frenemy")
                    tree.PlayerPositionKey = "game.soc.tree.pos.tension";
                else if (relWithPlayer.close >= 45)
                    tree.PlayerPositionKey = "game.soc.tree.pos.friend_ring";
                else
                    tree.PlayerPositionKey = "game.soc.tree.pos.outer_ring";
            }

            var used = new HashSet<int> { s.id, state.player.studentId };
            var edges = EdgesOf(state, s.id)
                .Where(e =>
                {
                    int oid = OtherId(e, s.id);
                    return oid >= 0 && oid < state.world.students.Count && !used.Contains(oid);
                })
                .ToList();

            // 1. เพื่อนซี้ที่สุด (bestie - Tier 2)
            var bestEdge = edges.Where(e => e.bond >= 45).OrderByDescending(e => e.bond).FirstOrDefault();
            if (bestEdge != null)
            {
                int bid = OtherId(bestEdge, s.id);
                if (used.Add(bid))
                    tree.Nodes.Add(new NpcRelationNode { StudentId = bid, LinkKind = "bestie", UnlockTier = 2 });
            }
            else if (s.friend >= 0 && s.friend < state.world.students.Count && used.Add(s.friend))
            {
                tree.Nodes.Add(new NpcRelationNode { StudentId = s.friend, LinkKind = "bestie", UnlockTier = 2 });
            }

            // 2. เพื่อนร่วมแก๊งเดียวกัน (clique - Tier 1/2)
            if (clique != null)
            {
                int addedClique = 0;
                foreach (int mid in clique.memberIds)
                {
                    if (addedClique >= 3) break;
                    if (mid < 0 || mid >= state.world.students.Count || !used.Add(mid)) continue;
                    tree.Nodes.Add(new NpcRelationNode
                    {
                        StudentId = mid,
                        LinkKind = "clique",
                        UnlockTier = mid == clique.leaderId ? 1 : 2,
                    });
                    addedClique++;
                }
            }

            // 3. คนคุ้นเคย / เพื่อนติว (study_partner / acquaintance - Tier 1)
            int addedAcq = 0;
            foreach (var e in edges.Where(x => x.bond >= 10).OrderByDescending(x => x.bond))
            {
                if (addedAcq >= 2) break;
                int oid = OtherId(e, s.id);
                if (!used.Add(oid)) continue;
                tree.Nodes.Add(new NpcRelationNode
                {
                    StudentId = oid,
                    LinkKind = e.label == "study_partner" ? "study_mate" : "acquaintance",
                    UnlockTier = 1,
                });
                addedAcq++;
            }

            // 4. คู่ไม่ถูกชะตา / อริ / อดีตเพื่อนที่แตกหักจริง (rival / tension - Tier 3)
            int addedTension = 0;
            foreach (var e in edges.Where(x => x.bond <= -10 || x.tension >= 45).OrderBy(x => x.bond))
            {
                if (addedTension >= 2) break;
                int oid = OtherId(e, s.id);
                if (!used.Add(oid)) continue;
                tree.Nodes.Add(new NpcRelationNode
                {
                    StudentId = oid,
                    LinkKind = (e.label == "rival" || e.label == "ex_friend" || e.bond <= -28) ? "rival" : "tension",
                    UnlockTier = 3,
                });
                addedTension++;
            }

            return tree;
        }

        // ================= การอยู่รอดของแก๊งข้ามห้องตอนเปลี่ยนปีการศึกษา =================

        public static void OnNewAcademicYear(GameState state, int fromGrade, int toGrade, Random rng)
        {
            if (state?.world?.students == null) return;
            Ensure(state);
            var soc = state.social;
            PruneInactiveEdges(state);
            int myId = state.player.studentId;
            int turn = state.clock?.Turn ?? 0;

            // 1. คงแก๊งที่ยังมีสมาชิกเรียนอยู่ >= 2 คน (อยู่รอดข้ามห้องได้!) แต่ลด cohesion ตามสัดส่วนคนแยกห้อง
            var surviving = new List<CliqueRecord>();
            foreach (var c in soc.cliques)
            {
                if (c == null) continue;
                c.memberIds.RemoveAll(id => id < 0 || id >= state.world.students.Count
                    || (id != myId && SocialSystem.IsGraduatedOrInactive(state.world.students[id])));

                if (c.memberIds.Count < 2)
                {
                    if (c.memberIds.Count == 1)
                    {
                        int rem = c.memberIds[0];
                        if (rem == myId) LeaveClique(state, c.id, silent: true);
                        else { state.world.students[rem].cliqueId = -1; state.world.students[rem].cliqueRole = "floater"; }
                    }
                    continue;
                }

                // อัปเดต homeRoomId ไปยังห้องที่มีสมาชิกอยู่มากที่สุด
                var roomGroups = c.memberIds
                    .Where(id => id >= 0 && id < state.world.students.Count && state.world.students[id].room >= 0)
                    .GroupBy(id => state.world.students[id].room)
                    .OrderByDescending(g => g.Count())
                    .ToList();
                if (roomGroups.Count > 0) c.homeRoomId = roomGroups[0].Key;

                int scattered = c.memberIds.Count(id => id >= 0 && id < state.world.students.Count && state.world.students[id].room != c.homeRoomId);
                if (scattered > 0)
                    c.cohesion = Clamp(c.cohesion - Math.Min(28, scattered * 6), 18, 100);

                // ซ่อมหัวหน้าแก๊งถ้าหัวหน้าเดิมเรียนจบ
                if (c.leaderId < 0 || !c.memberIds.Contains(c.leaderId))
                {
                    var nextLdr = c.memberIds.Where(id => id != myId && id >= 0 && id < state.world.students.Count)
                        .Select(id => state.world.students[id]).OrderByDescending(x => LeaderScore(state, x)).FirstOrDefault();
                    c.leaderId = nextLdr != null ? nextLdr.id : c.memberIds[0];
                    if (nextLdr != null) nextLdr.cliqueRole = "leader";
                }

                RefreshCliqueDominantGroup(state, c);
                surviving.Add(c);
            }
            soc.cliques = surviving;
            soc.cliqueIndexCount = -1;

            // 2. ล้าง cache ห้องที่เคย initialize เพื่อให้ห้องใหม่ของผู้เล่นสร้างแก๊งเพิ่มเติมให้เพื่อนใหม่ที่ยังไม่มีแก๊ง
            // ทุกห้องจัดใหม่หลังเลื่อนชั้น จึงล้างทั้งหมดให้สร้างแก๊งของคนที่ยังไม่มีแก๊งใหม่ (ชีวิต NPC ทั้งโรงเรียน 2026-12-02)
            soc.initializedCliqueRooms.Clear();
            EnsureRoomCliques(state, state.world.playerRoom);

            // 3. ประเมิน Group Migration ตอนขึ้นชั้นใหม่/แยกสาย ม.4 สำหรับเพื่อนในห้องใหม่และเพื่อนที่รู้จัก
            foreach (var s in state.world.students)
            {
                if (s == null || s.id == myId || SocialSystem.IsGraduatedOrInactive(s)) continue;
                EvaluateNpcGroupMigration(state, s, turn, isAnnualPromotion: true);
                SyncBestFriendPointer(state, s);
            }
            RefreshRoomCliqueDiplomacy(state, state.world.playerRoom);
        }

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B9u;
                h ^= (uint)(a + 17) * 0x85EBCA6Bu;
                h = (h ^ (h >> 15)) * 0xC2B2AE35u;
                h ^= (uint)(b + 4099) * 0x27D4EB2Fu;
                h ^= h >> 16;
                return h;
            }
        }

        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
