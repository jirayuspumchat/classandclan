using System;
using System.Collections.Generic;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ค้นพบตัวเองระหว่างเล่น (ต่อจาก #276 เพศวิถีของ NPC)
    /// - ผู้เล่น: คุยหยอด สนิทลึก หรือคบกับคนเพศที่ยังไม่เคยคิดว่าจะชอบ ใจจะค่อย ๆ หวั่นไหว (pull ซ่อน)
    ///   ถึงเกณฑ์มีฉาก "ใจเต้นแปลก ๆ" (self_wonder) แล้วเข้าช่วงกำลังค้นหาตัวเอง ซึ่งมีความสับสน (doubt) ต้องคลายก่อน
    ///   จึงมีฉาก "ยอมรับกับตัวเอง" (self_discover) ให้เลือกว่าเป็นเลสเบียนหรือเกย์ ไบเซ็กชวล ยังไม่แน่ใจ หรือยังไม่พร้อม
    /// - NPC: บางคนยังไม่เปิดตัว (ต้องไว้ใจกันมากพอก่อนเขาจะยอมรับ และขอคบกันเงียบ ๆ ไปก่อน)
    ///   บางคนใจลื่นไหล พอสนิทและไว้ใจกันลึกจะมาปรึกษาเรื่องใจตัวเอง (npc_discover)
    /// - ถามสเปกได้คำใบ้เรื่องเพศวิถีของอีกฝ่าย ไม่บอกตรง ๆ
    /// เพศวิถีไม่ถูกใช้เป็นปมล้อเลียนหรือความลับแฉ (docs/Romances.md เส้นแดงข้อ 4)
    /// </summary>
    public static partial class RomanceSystem
    {
        public const int WonderPull = 35;            // ใจเริ่มหวั่นไหวพอจะสงสัยตัวเอง
        public const int DiscoverPull = 70;          // ใจชัดพอจะตอบตัวเองได้
        public const int DiscoverDoubtMax = 60;      // ยังสับสนเกินนี้ ฉากยอมรับกับตัวเองยังไม่มา
        public const int ClosetTrust = 60;           // คนที่ยังไม่เปิดตัวยอมรับคำสารภาพได้เมื่อไว้ใจถึงเท่านี้
        public const int ClosetInitiateTrust = 70;   // คนที่ยังไม่เปิดตัวกล้ารุกก่อนเมื่อไว้ใจถึงเท่านี้
        public const int OutEncourageTrust = 65;     // ชวนแฟนเปิดใจกับเพื่อนได้ผลเมื่อไว้ใจถึงเท่านี้
        public const int FluidClose = 70, FluidTrust = 60;

        // ================= ตัวตน =================

        /// <summary>เพศของ NPC ที่ผู้เล่นยังไม่เปิดรับเชิงคนรัก ("" = เปิดรับทุกเพศแล้ว หรือเลือกไม่รู้สึกเชิงคนรักไว้ ซึ่งเคารพตามนั้น)</summary>
        public static string ExcludedGender(GameState state)
        {
            if (PlayerOrientation(state) == "asexual") return "";
            if (!OpenToGender(state, "female")) return "female";
            if (!OpenToGender(state, "male")) return "male";
            return "";
        }

        static string SameOrientationId(GameState state) => PlayerGender(state) == "female" ? "lesbian" : "gay";
        static string SameLabel(GameState state) => Loc.Get("cc.lgbtq." + SameOrientationId(state));

        /// <summary>ชอบเพศเดียวกันหรือชอบได้ทุกเพศ แต่ยังไม่เปิดตัว (ซ่อน · ประมาณ 45% ของกลุ่มนี้)</summary>
        public static bool Closeted(GameState state, Student s)
        {
            if (s == null) return false;
            int o = Orientation(state, s);
            if (o != 1 && o != 2) return false;
            var idn = state.romance?.identity;
            if (idn?.npcOut != null && idn.npcOut.Contains(s.id)) return false;
            return Hash(state.seed ^ 0x5EC7, s.id, 11) % 100u < 45u;
        }

        /// <summary>แฟนหรือคนที่ชอบเพศเดียวกับผู้เล่นและยังไม่เปิดตัว (คบกันต้องเงียบ ๆ ไปก่อน)</summary>
        public static bool PartnerInCloset(GameState state, Student s) =>
            s != null && Closeted(state, s) && s.gender == PlayerGender(state);

        /// <summary>ยังไม่เปิดตัวและยังไว้ใจไม่ถึง: ไม่รุกก่อน และยังไม่ยอมรับคำสารภาพ</summary>
        static bool ClosetBlocks(GameState state, Student s, Relation rel, int trustNeeded) =>
            PartnerInCloset(state, s) && (rel?.trust ?? 0) < trustNeeded;

        /// <summary>ชอบต่างเพศมาตลอด แต่ใจลื่นไหลได้ถ้าสนิทกันลึกพอ (ซ่อน · ประมาณ 20% ของกลุ่มนี้)</summary>
        public static bool Fluid(GameState state, Student s) =>
            s != null && Orientation(state, s) == 0 && Hash(state.seed ^ 0xF1D0, s.id, 13) % 100u < 20u;

        static void ComeOut(GameState state, Student s, string feedKey)
        {
            var idn = Ensure(state).identity;
            if (s == null || idn.npcOut.Contains(s.id)) return;
            idn.npcOut.Add(s.id);
            NpcLifeSystem.AddMood(s, 6);
            if (feedKey != null) Feed(state, feedKey, "s:" + s.id);
        }

        // ================= ใจผู้เล่น =================

        static void AddPull(GameState state, Student s, int delta)
        {
            if (s == null || delta == 0) return;
            string ex = ExcludedGender(state);
            if (ex == "" || s.gender != ex) return;
            var idn = Ensure(state).identity;
            idn.pull = Clamp(idn.pull + delta, 0, 100);
            if (delta <= 0) return;
            // คนที่ทำให้ใจหวั่นไหวที่สุดเป็นคนในฉาก
            var cur = S(state, idn.pullStudentId);
            bool curOk = cur != null && cur.gender == ex && cur.id != MeId(state) && !SocialSystem.IsGraduatedOrInactive(cur);
            if (!curOk || (Link(state, s.id)?.playerFeel ?? 0) >= (Link(state, cur.id)?.playerFeel ?? 0)) idn.pullStudentId = s.id;
        }

        /// <summary>
        /// เรียกจาก OnTalk ทุกครั้ง: หยอดคนเพศที่ยังไม่เปิดรับ ใจค่อย ๆ ขยับ (เฉพาะหัวข้อสายหัวใจที่ผู้เล่นเลือกกดเอง ตามหลัก Opt-in #277)
        /// ระหว่างค้นหาตัวเอง คุยกับเพื่อนสนิทหรือคนที่ทำให้หวั่นไหวช่วยคลายความสับสน
        /// </summary>
        static void DiscoveryOnTalk(GameState state, Student s, Relation rel, bool heart, bool deep, string tier)
        {
            if (s == null || rel == null || s.id == MeId(state)) return;
            var idn = Ensure(state).identity;
            if (idn.stage == "wondering" && BestieOfPlayer(state)?.id == s.id)
                idn.doubt = Math.Max(0, idn.doubt - 4);
            string ex = ExcludedGender(state);
            if (!heart || ex == "" || s.gender != ex || SocialSystem.IsGraduatedOrInactive(s)) return;
            AddPull(state, s, (tier == "great" ? 6 : tier == "good" ? 4 : 2) + (deep ? 2 : 0));
            if (idn.stage == "wondering") idn.doubt = Math.Max(0, idn.doubt - 3);
        }

        /// <summary>เรียกทุกเทิร์นก่อนสุ่มฉาก</summary>
        static void DiscoveryTick(GameState state, Random rng, int turn)
        {
            var ro = Ensure(state);
            var idn = ro.identity;
            string ex = ExcludedGender(state);
            if (ex == "") { idn.stage = ""; idn.pull = 0; idn.doubt = 0; }
            else if (turn % 3 == 0)
            {
                // คบหรือสนิทลึกกับคนเพศนั้นอยู่ ใจขยับเองเงียบ ๆ
                foreach (var l in ro.links)
                {
                    var s = S(state, l.studentId);
                    if (s == null || s.gender != ex || l.stage == "ex" || SocialSystem.IsGraduatedOrInactive(s)) continue;
                    var rel = PeopleSystem.FindStudentRelation(state, s.id);
                    if (l.stage == "dating") { AddPull(state, s, 2); break; }
                    if (rel != null && rel.close >= 70 && l.playerFeel >= 20) { AddPull(state, s, 1); break; }
                }
                if (idn.stage == "wondering")
                {
                    if (idn.doubt > 0) idn.doubt--;
                    if (idn.doubt >= 50) TurnEngine.AddHappiness(state.player, -1);   // ยังตอบตัวเองไม่ได้ ใจหนักอึ้ง
                }
                else if (turn % 9 == 0 && idn.pull > 0) idn.pull--;
            }

            // แฟนที่ยังไม่เปิดตัว: คบกันแบบเปิดตัวมาก่อนแล้วถือว่าเปิดตัวแล้ว · ไว้ใจกันมาก ๆ อาจกล้าเปิดตัวเอง
            foreach (var l in ro.links)
            {
                if (l.stage != "dating") continue;
                var s = S(state, l.studentId);
                if (s == null || !Closeted(state, s)) continue;
                if (!l.secret) { ComeOut(state, s, null); continue; }
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (rel != null && rel.trust >= 80 && rng.Next(100) < 3) ComeOut(state, s, "game.rom.feed.partner_out");
            }

            // คนรู้จักที่ยังไม่เปิดตัวค่อย ๆ กล้าเป็นตัวเอง (สัปดาห์ละไม่เกิน 1 คน)
            string wk = "nout@" + state.clock.week;
            if (!Fired(state, wk) && rng.Next(100) < 2)
            {
                MarkFired(state, wk);
                var pool = new List<Student>();
                foreach (var r in state.relations)
                {
                    if (r == null || !r.known || r.student < 0 || r.student == MeId(state)) continue;
                    var s = S(state, r.student);
                    if (s != null && !SocialSystem.IsGraduatedOrInactive(s) && Closeted(state, s) && Link(state, s.id)?.stage != "dating") pool.Add(s);
                }
                if (pool.Count > 0) ComeOut(state, pool[rng.Next(pool.Count)], "game.rom.feed.npc_out");
            }
        }

        /// <summary>เพื่อนใจลื่นไหลที่สนิทและไว้ใจกันลึกพอจะมาปรึกษาเรื่องใจตัวเอง (null = ไม่มี)</summary>
        static Student FluidCandidate(GameState state)
        {
            var idn = Ensure(state).identity;
            foreach (var r in state.relations)
            {
                if (r == null || !r.known || r.student < 0 || r.student == MeId(state) || r.close < FluidClose || r.trust < FluidTrust) continue;
                var s = S(state, r.student);
                if (s == null || s.partnerId >= 0 || SocialSystem.IsGraduatedOrInactive(s) || !Fluid(state, s)) continue;
                if (idn.npcAwakened.Contains(s.id) || idn.npcSettled.Contains(s.id) || NpcAttractedToPlayer(state, s) || !NpcMayInitiate(state, s)) continue;
                return s;
            }
            return null;
        }

        // ================= คำใบ้ =================

        /// <summary>ต่อท้ายคำตอบตอนถามสเปก: บอกเป็นนัย ไม่บอกตรง ๆ</summary>
        static string OrientationHint(GameState state, Student s, Relation rel)
        {
            string nick = GameText.Nick(s);
            var idn = Ensure(state).identity;
            if (idn.npcAwakened.Contains(s.id)) return Loc.Format("game.rom.hint.awakened", nick);
            if (Closeted(state, s) && (rel?.trust ?? 0) < ClosetTrust) return Loc.Format("game.rom.hint.closet", nick);
            int o = Orientation(state, s);
            if (o == 3) return Loc.Format("game.rom.hint.none", nick);
            if (o == 2) return Loc.Format("game.rom.hint.any", nick);
            if (o == 0 && Fluid(state, s) && !idn.npcSettled.Contains(s.id)) return Loc.Format("game.rom.hint.fluid", nick);
            bool likesMale = o == 1 ? s.gender == "male" : s.gender != "male";
            return Loc.Format(likesMale ? "game.rom.hint.male" : "game.rom.hint.female", nick);
        }

        // ================= ฉาก =================

        static bool DiscoveryStillValid(GameState state, RomanceScene sc, RomanceLink l)
        {
            var idn = Ensure(state).identity;
            var s = S(state, sc.studentId);
            if (s == null) return false;
            switch (sc.sceneId)
            {
                case "self_wonder": return idn.stage == "" && s.gender == ExcludedGender(state);
                case "self_discover": return idn.stage == "wondering" && s.gender == ExcludedGender(state);
                case "npc_discover": return !idn.npcAwakened.Contains(s.id) && !idn.npcSettled.Contains(s.id) && l?.stage != "dating";
                case "partner_closet": return l != null && l.stage == "dating" && l.secret && PartnerInCloset(state, s);
            }
            return true;
        }

        static SceneOutcome ResolveDiscovery(GameState state, RomanceScene sc, Student s, string cid)
        {
            var idn = Ensure(state).identity;
            var p = state.player;
            int turn = state.clock.Turn;
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            string n0 = GameText.Nick(s);
            switch (sc.sceneId)
            {
                case "self_wonder":
                {
                    var bestie = cid == "ask_bestie" ? BestieOfPlayer(state, s.id) : null;
                    var snap = Snap.Take(state, s, bestie);
                    sc.otherId = bestie?.id ?? -1;
                    // นิสัยมีผลกับความสับสน: คนคิดมากสับสนนานกว่า คนมั่นใจตอบตัวเองได้เร็วกว่า
                    int temper = (PT(state, "overthinker") || PT(state, "anxious") ? 10 : 0) - (PT(state, "confident") ? 10 : 0);
                    if (cid == "push_away")
                    {
                        idn.pull = Math.Max(0, idn.pull - 15);
                        idn.doubt = Clamp(idn.doubt + 15 + temper, 0, 100);
                        idn.nextSceneTurn = turn + 18;
                        TurnEngine.AddHappiness(p, -2);
                    }
                    else
                    {
                        idn.stage = "wondering";
                        idn.nextSceneTurn = turn + 9;
                        if (cid == "lean_in")
                        {
                            idn.pull = Clamp(idn.pull + 10, 0, 100);
                            idn.doubt = Clamp(idn.doubt + 25 + temper, 0, 100);
                        }
                        else
                        {
                            if (bestie != null)
                            {
                                var br = PeopleSystem.FindOrCreateStudentRelation(state, bestie);
                                br.trust = Clamp(br.trust + 4, 0, 100);
                                SocialSystem.AddClose(br, 3);
                            }
                            idn.pull = Clamp(idn.pull + 5, 0, 100);
                            idn.doubt = Clamp(idn.doubt + 10 + temper, 0, 100);
                        }
                    }
                    return Out(state, snap, H(sc, cid, n0, bestie != null ? GameText.Nick(bestie) : ""));
                }
                case "self_discover":
                {
                    var snap = Snap.Take(state, s);
                    if (cid == "not_ready")
                    {
                        idn.pull = Math.Max(0, idn.pull - 20);
                        idn.doubt = Clamp(idn.doubt + 10, 0, 100);
                        idn.nextSceneTurn = turn + 24;
                        TurnEngine.AddHappiness(p, -2);
                        return Out(state, snap, H(sc, cid, n0, "", SameLabel(state)));
                    }
                    idn.orientation = cid == "same" ? SameOrientationId(state) : cid == "bisexual" ? "bisexual" : "questioning";
                    idn.stage = "";
                    idn.pull = 0;
                    idn.doubt = 0;
                    idn.nextSceneTurn = turn + 36;
                    TurnEngine.AddHappiness(p, 8);
                    AddPlayerFeel(state, GetOrCreate(state, s.id), 5);
                    return Out(state, snap, H(sc, cid, n0, "", SameLabel(state)), Loc.Get("game.rom.sc.self_discover.detail"));
                }
                case "npc_discover":
                {
                    var snap = Snap.Take(state, s);
                    var l = GetOrCreate(state, s.id);
                    bool awaken = cid == "support" || (cid == "listen" && Hash(state.seed ^ 0xD15C, s.id, turn) % 100u < 55u);
                    if (cid == "support")
                    {
                        rel.trust = Clamp(rel.trust + 6, 0, 100);
                        SocialSystem.AddClose(rel, 3);
                        NpcLifeSystem.AddMood(s, 6);
                    }
                    else if (cid == "listen") rel.trust = Clamp(rel.trust + 4, 0, 100);
                    else
                    {
                        rel.trust = Clamp(rel.trust - 6, 0, 100);
                        rel.npcStress = Clamp(rel.npcStress + 8, 0, 100);
                        NpcLifeSystem.AddMood(s, -6);
                    }
                    string res = cid;
                    if (awaken)
                    {
                        if (!idn.npcAwakened.Contains(s.id)) idn.npcAwakened.Add(s.id);
                        AddNpcFeel(state, s, l, 15);
                        res = cid + "_you";
                    }
                    else if (!idn.npcSettled.Contains(s.id)) idn.npcSettled.Add(s.id);
                    return Out(state, snap, H(sc, res, n0));
                }
                case "partner_closet":
                {
                    var snap = Snap.Take(state, s);
                    var l = Link(state, s.id);
                    string res = cid;
                    if (cid == "wait")
                    {
                        AddAffection(l, 6);
                        rel.trust = Clamp(rel.trust + 5, 0, 100);
                    }
                    else if (cid == "encourage")
                    {
                        if (rel.trust >= OutEncourageTrust)
                        {
                            ComeOut(state, s, null);
                            AddAffection(l, 5);
                            NpcLifeSystem.AddMood(s, 8);
                            res = "encourage_ok";
                        }
                        else
                        {
                            AddAffection(l, -4);
                            rel.npcStress = Clamp(rel.npcStress + 8, 0, 100);
                            res = "encourage_early";
                        }
                    }
                    else
                    {
                        AddAffection(l, -10);
                        rel.trust = Clamp(rel.trust - 6, 0, 100);
                        rel.npcStress = Clamp(rel.npcStress + 15, 0, 100);
                    }
                    return Out(state, snap, H(sc, res, n0));
                }
            }
            return Out(state, Snap.Take(state), "");
        }
    }
}
