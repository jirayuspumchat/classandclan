using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ฉากหัวใจ (docs/Romances.md ข้อ 4.4 · 5 · 6 · 8 · 9.3)
    /// - ฉากบทสนทนาหลายจังหวะ: สารภาพ · เคลียร์ใจตอนหึง · จับมือประคองวันที่ล้ม · บอกเลิก · แฟนเก่าเปิดใจคุยใหม่
    /// - เหตุการณ์ทางแยก: NPC รุกก่อน · เพื่อนมาหยั่งเชิง · รักสามเส้า · คู่แข่งหัวใจ · พายุช่วงสอบ · กระเป๋าแบน · บ้านสั่งงด · ครูจับแยกที่นั่ง
    ///   บ้านแฟน · เป้าหมายคู่ · จุดเปลี่ยนนิสัย · คบซ้อน · แฟนปันใจ · รักคั่นเวลา · ความอิจฉาเงียบ ๆ · อกหัก · เก็บความหลัง · บทสรุปวันจบ ม.6
    /// ฉากจากการเดินเทิร์นต่อคิวใน RomanceState.pending (ปิดเกมกลางคันแล้วกลับมายังเป็นฉากเดิม)
    /// ฉากที่ผู้เล่นเริ่มเองจากการ์ดคนไม่เข้าคิว ปิดกลางทางได้โดยไม่มีผลอะไร
    /// </summary>
    public static partial class RomanceSystem
    {
        // ================= คิวฉาก =================

        public static bool HasPendingScene(GameState state) =>
            Enabled(state) && state.romance?.pending != null && state.romance.pending.Count > 0;

        public static RomanceScene CurrentScene(GameState state)
        {
            if (!HasPendingScene(state)) return null;
            var ro = state.romance;
            while (ro.pending.Count > 0)
            {
                var sc = ro.pending[0];
                if (sc != null && RomanceCatalog.FindScene(sc.sceneId) != null && (sc.studentId < 0 || S(state, sc.studentId) != null)
                    && StillValid(state, sc)) return sc;
                ro.pending.RemoveAt(0);
            }
            return null;
        }

        /// <summary>ฉากที่ค้างคิวต้องยังสมเหตุผลตอนจะเปิด เช่น ฉากของคู่ที่เพิ่งเลิกกันไปแล้วทิ้งไป</summary>
        static bool StillValid(GameState state, RomanceScene sc)
        {
            var l = Link(state, sc.studentId);
            bool dating = l != null && l.stage == "dating";
            switch (sc.sceneId)
            {
                case "jealous": case "crisis": case "npc_breakup": case "rival_on_partner": case "exam_storm":
                case "broke_date": case "grounded_date": case "seat_split": case "partner_family": case "couple_goal":
                case "two_timing": case "npc_cheat": case "rebound": case "quiet_envy": case "grad_couple": case "toxic_clash":
                    return dating;
                case "npc_confess": case "enemies_spark": case "protector_bond": case "tease_confess": case "rival_suitor":
                    return !dating;
                case "heartbreak": case "memory_choice": case "grad_ex":
                    return l != null && l.stage == "ex";
                case "self_wonder": case "self_discover": case "npc_discover": case "partner_closet":
                    return DiscoveryStillValid(state, sc, l);
                default:
                    return true;
            }
        }

        static void Queue(GameState state, string sceneId, int studentId, int otherId, int arg)
        {
            var ro = Ensure(state);
            if (ro.pending.Any(p => p.sceneId == sceneId && p.studentId == studentId)) return;
            ro.pending.Add(new RomanceScene
            {
                id = ro.nextSceneId++, sceneId = sceneId, studentId = studentId, otherId = otherId, arg = arg, turn = state.clock.Turn,
            });
            if (studentId >= 0)
                SocialSystem.StartCooldown(SocialSystem.Ensure(state), SceneRestKey(studentId), state.clock.Turn, RomanceCatalog.EventGapTurns);
        }

        static string SceneRestKey(int studentId) => "rom@" + studentId;

        static bool Fired(GameState state, string key) => Ensure(state).firedOnce.Contains(key);
        static void MarkFired(GameState state, string key) { var ro = Ensure(state); if (!ro.firedOnce.Contains(key)) ro.firedOnce.Add(key); }

        // ================= ฉากที่ผู้เล่นเริ่มเองจากการ์ดคน =================

        /// <summary>หัวใจและความสัมพันธ์ถึงเกณฑ์บอกความในใจ และมีช่องทางสารภาพที่ใช้ได้อย่างน้อย 1 ทาง (ยังไม่คิดพลังงานวันนี้)</summary>
        public static bool CanShowConfess(GameState state, Student s)
        {
            if (!Enabled(state) || s == null || s.id == MeId(state)) return false;
            var l = Link(state, s.id);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (l == null || rel == null || !rel.known || l.stage == "dating" || l.stage == "ex") return false;
            if (l.playerFeel < RomanceCatalog.ConfessFeel || rel.close < RomanceCatalog.ConfessClose) return false;
            int turn = state.clock.Turn;
            if (turn - l.rejectedTurn < RomanceCatalog.ConfessCooldownTurns) return false;
            foreach (var cid in RomanceCatalog.ConfessPlaces)
                if (ConfessPlaceBlock(state, s, rel, turn, cid) == null)
                    return true;
            return false;
        }

        /// <summary>ต้นทุนพลังงานของการบอกความในใจกับนักเรียนคนนี้</summary>
        public static int ConfessEnergyCost(GameState state, Student s)
        {
            if (state == null || s == null) return 0;
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            return SocialSystem.EvaluateTalkEnergy(state, s, rel).TalkEnergy;
        }

        /// <summary>เหตุผลที่ยังกดบอกความในใจไม่ได้ตอนนี้ (null = เปิดฉากและเลือกได้อย่างน้อย 1 ทาง)</summary>
        public static string ConfessBlockReason(GameState state, Student s)
        {
            if (!CanShowConfess(state, s)) return Loc.Get("game.hos.err.unavailable");
            int cost = ConfessEnergyCost(state, s);
            if (state.player.energy < cost) return Loc.Format("game.people.act.no_energy", cost);
            return null;
        }

        /// <summary>ตัวเลือก "หาจังหวะบอกความในใจ" เปิดเมื่อหัวใจสุกงอม มีช่องทางที่ใช้ได้ และพลังงานวันนี้พอ</summary>
        public static bool CanConfess(GameState state, Student s) =>
            CanShowConfess(state, s) && ConfessBlockReason(state, s) == null;

        public static bool CanBreakUp(GameState state, Student s) => Enabled(state) && s != null && IsDating(state, s.id);

        public static bool CanGoPublic(GameState state, Student s)
        {
            var l = s != null ? Link(state, s.id) : null;
            // แฟนที่ยังไม่เปิดตัวเรื่องเพศวิถีขอคบกันเงียบ ๆ ไปก่อน (ฉาก partner_closet)
            return Enabled(state) && l != null && l.stage == "dating" && l.secret && !PartnerInCloset(state, s);
        }

        /// <summary>เปิดตัวให้เพื่อนรู้ (คืนข้อความแจ้งบนการ์ด)</summary>
        public static string GoPublic(GameState state, Student s)
        {
            var l = Link(state, s.id);
            if (l == null || l.stage != "dating" || !l.secret) return "";
            l.secret = false;
            l.leakPoints = 0;
            string style = LoveStyleOf(state, s);
            AddAffection(l, style == "bright" ? 6 : (style == "shy" || style == "future") && !l.familyApproved ? -4 : 2);
            Feed(state, "game.rom.feed.went_public", "s:" + s.id);
            return Loc.Format(style == "bright" ? "game.rom.public.happy" : (style == "shy" || style == "future") ? "game.rom.public.nervous" : "game.rom.public.ok", GameText.Nick(s));
        }

        /// <summary>แฟนเก่าที่จบกันแบบค้างคาหรือเข้าใจกัน กลับมาเปิดใจคุยกันใหม่ได้เมื่อเวลาผ่านไปจนแผลเริ่มจาง</summary>
        public static bool CanReunite(GameState state, Student s)
        {
            if (!Enabled(state) || s == null) return false;
            var l = Link(state, s.id);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            if (l == null || l.stage != "ex" || rel == null || l.exFlavor == "shattered") return false;
            var ro = Ensure(state);
            if (ro.heartbreakExId == s.id && ro.heartbreakStage == 1) return false;
            return l.reunionReady || (state.clock.Turn - l.breakupTurn >= 15 && rel.close >= 25 && l.npcFeel >= 30);
        }

        /// <summary>บรรทัดบอกพลังงานที่ใช้ของฉากที่ผู้เล่นเริ่มเองจากการ์ดคน ("" = ไม่ใช้)</summary>
        public static string SceneCostLine(GameState state, RomanceScene sc)
        {
            if (sc == null || (sc.sceneId != "confess" && sc.sceneId != "ex_reunion" && sc.sceneId != "breakup")) return "";
            var s = S(state, sc.studentId);
            if (s == null) return "";
            int cost = SocialSystem.EvaluateTalkEnergy(state, s, PeopleSystem.FindStudentRelation(state, s.id)).TalkEnergy;
            return cost > 0 ? Loc.Format("game.soc.invite.cost", cost) : "";
        }

        public static RomanceScene NewCardScene(GameState state, string sceneId, Student s) =>
            new RomanceScene { sceneId = sceneId, studentId = s?.id ?? -1, turn = state.clock.Turn };

        // ================= มุมมองฉาก =================

        public sealed class SceneChoice
        {
            public string Id;
            public string Label;
            public string Block;     // null = กดได้
        }

        public sealed class SceneView
        {
            public string Title = "";
            public string Emoji = "";
            public string Say = "";
            public int StudentId = -1;
            public readonly List<SceneChoice> Choices = new List<SceneChoice>();
        }

        public sealed class SceneOutcome
        {
            public string Headline = "";
            public string Detail = "";
            public readonly List<(int who, string dim, int delta)> Effects = new List<(int, string, int)>();
        }

        static readonly (string src, string dst, bool positive)[] TraitShifts =
        {
            ("shy", "confident", true), ("timid", "brave", true), ("pessimist", "optimist", true),
            ("optimist", "overthinker", false), ("forgiving", "grudge", false),
        };

        static string[] ChoicesOf(GameState state, RomanceScene sc)
        {
            var def = RomanceCatalog.FindScene(sc.sceneId);
            if (sc.sceneId == "confess" && sc.beat == 2)
            {
                if (sc.result == "yes") return new[] { "secret", "open" };
                return sc.result == "no:not_ready" || sc.result == "no:closet" ? new[] { "graceful", "wait", "insist" } : new[] { "graceful", "still_friends" };
            }
            if (sc.sceneId == "self_discover")
                return sc.arg == 0 ? new[] { "same", "bisexual", "unsure", "not_ready" } : new[] { "bisexual", "unsure", "not_ready" };
            if (sc.sceneId == "heartbreak")
                return new[] { IsSeatmate(state, S(state, sc.studentId)) ? "move_seat" : "focus", "vent_bestie", "keep_in" };
            if (sc.sceneId == "couple_goal" && (state.Me?.grade ?? 1) >= GameCatalog.Grades)
                return new[] { "clean_term", "no_goal" };
            return def.Beats[Math.Min(sc.beat, def.Beats.Length - 1)];
        }

        static string ConfessPlaceBlock(GameState state, Student s, Relation rel, int turn, string cid)
        {
            switch (cid)
            {
                case "classroom": return SameRoom(state, s) ? null : Loc.Format("game.rom.block.not_classmate", GameText.Nick(s));
                case "library": return SocialSystem.IsGraduatedOrInactive(s) ? Loc.Format("game.rom.block.graduated", GameText.Nick(s)) : null;
                case "club": return SameClub(state, s) ? null : Loc.Format("game.rom.block.not_clubmate", GameText.Nick(s));
                case "date": return rel != null && turn - rel.lastHangoutTurn <= 9 ? null : Loc.Format("game.rom.block.no_recent_date", GameText.Nick(s));
                case "friend": return MutualFriend(state, s) != null ? null : Loc.Format("game.rom.block.no_mutual", GameText.Nick(s));
                default: return null;
            }
        }

        static string ChoiceBlock(GameState state, RomanceScene sc, string cid, Student s)
        {
            var rel = s != null ? PeopleSystem.FindStudentRelation(state, s.id) : null;
            int turn = state.clock.Turn;
            if ((sc.sceneId == "confess" || sc.sceneId == "ex_reunion" || sc.sceneId == "breakup") && sc.beat == 0)
            {
                int cost = SocialSystem.EvaluateTalkEnergy(state, s, rel).TalkEnergy;
                if (state.player.energy < cost) return Loc.Format("game.people.act.no_energy", cost);
            }
            if (sc.sceneId == "confess" && sc.beat == 0)
            {
                string placeBlock = ConfessPlaceBlock(state, s, rel, turn, cid);
                if (placeBlock != null) return placeBlock;
            }
            if (sc.sceneId == "heartbreak" && cid == "vent_bestie" && BestieOfPlayer(state, sc.studentId) == null)
                return Loc.Get("game.rom.block.no_bestie");
            if (sc.sceneId == "self_wonder" && cid == "ask_bestie" && BestieOfPlayer(state, sc.studentId) == null)
                return Loc.Get("game.rom.block.no_bestie");
            // แฟนที่ยังไม่เปิดตัวขอคบกันเงียบ ๆ ก่อน
            if (((sc.sceneId == "confess" && sc.beat == 2 && sc.result == "yes" && cid == "open") || (sc.sceneId == "npc_confess" && cid == "accept_open"))
                && PartnerInCloset(state, s))
                return Loc.Format("game.rom.block.closet", GameText.Nick(s));
            return null;
        }

        public static SceneView ViewOf(GameState state, RomanceScene sc)
        {
            var v = new SceneView();
            var def = RomanceCatalog.FindScene(sc?.sceneId);
            if (def == null) return v;
            var s = S(state, sc.studentId);
            var o = S(state, sc.otherId);
            string n0 = s != null ? GameText.Nick(s) : "";
            string n1 = o != null ? GameText.Nick(o) : "";
            string n2 = "";
            string id = sc.sceneId;
            if (id == "trait_shift" && sc.arg >= 0 && sc.arg < TraitShifts.Length)
            {
                n1 = Loc.Get("cc.trait." + TraitShifts[sc.arg].src);
                n2 = Loc.Get("cc.trait." + TraitShifts[sc.arg].dst);
            }
            if (id == "self_discover") n2 = SameLabel(state);
            v.StudentId = sc.studentId;
            v.Emoji = def.Emoji;
            v.Title = Loc.Format("game.rom.sc." + id + ".title", n0, n1, n2);

            string sayKey = "game.rom.sc." + id + ".say" + (sc.beat > 0 ? sc.beat.ToString() : "");
            if (id == "confess" && sc.beat == 2)
                sayKey = sc.result == "yes" ? "game.rom.sc.confess.say_yes" : "game.rom.sc.confess.say_no." + sc.result.Substring(3);
            else if (id == "crisis" && sc.beat == 0 && sc.arg == 1) sayKey = "game.rom.sc.crisis.say_me";
            else if (id == "grad_secret" && sc.arg == 1) sayKey = "game.rom.sc.grad_secret.say_npc";
            else if (id == "protector_bond" && sc.arg == 0) sayKey = "game.rom.sc.protector_bond.say_me";
            else if ((id == "self_wonder" || id == "self_discover") && sc.arg == 1) sayKey = "game.rom.sc." + id + ".say_other";
            else if (id == "trait_shift" && sc.arg >= 0 && sc.arg < TraitShifts.Length && !TraitShifts[sc.arg].positive) sayKey = "game.rom.sc.trait_shift.say_neg";
            v.Say = Loc.Format(sayKey, n0, n1, n2);

            string cPrefix = id == "grad_secret" && sc.arg == 1 ? ".cn." : ".c.";
            foreach (var cid in ChoicesOf(state, sc))
                v.Choices.Add(new SceneChoice
                {
                    Id = cid,
                    Label = Loc.Format("game.rom.sc." + id + cPrefix + cid, n0, n1, n2),
                    Block = ChoiceBlock(state, sc, cid, s),
                });
            return v;
        }

        /// <summary>เลือกคำตอบ 1 จังหวะ · คืน null เมื่อฉากยังไม่จบ (ไปจังหวะถัดไป) หรือคำตอบใช้ไม่ได้</summary>
        public static SceneOutcome Choose(GameState state, RomanceScene sc, string choiceId)
        {
            if (sc == null || RomanceCatalog.FindScene(sc.sceneId) == null) return null;
            var s = S(state, sc.studentId);
            if (s == null) { Ensure(state).pending.Remove(sc); return new SceneOutcome(); }
            if (!ChoicesOf(state, sc).Contains(choiceId) || ChoiceBlock(state, sc, choiceId, s) != null) return null;
            sc.picks += (sc.picks.Length > 0 ? "," : "") + choiceId;

            SceneOutcome o;
            s_feedKey = null;
            s_inScene = true;
            try
            {
            switch (sc.sceneId)
            {
                case "confess": o = ResolveConfess(state, sc, s, choiceId); break;
                case "jealous": o = ResolveJealous(state, sc, s, choiceId); break;
                case "crisis": o = ResolveCrisis(state, sc, s, choiceId); break;
                case "breakup": o = ResolveBreakup(state, sc, s, choiceId); break;
                case "ex_reunion": o = ResolveReunion(state, sc, s, choiceId); break;
                case "self_wonder": case "self_discover": case "npc_discover": case "partner_closet":
                    o = ResolveDiscovery(state, sc, s, choiceId); break;
                default: o = ResolveSingle(state, sc, s, choiceId); break;
            }
            }
            finally { s_inScene = false; }
            if (o != null)
            {
                Ensure(state).pending.Remove(sc);
                if (s_feedKey != null) Feed(state, s_feedKey, s_feedArgs);
            }
            return o;
        }

        static string Key(RomanceScene sc, string res) => "game.rom.sc." + sc.sceneId + ".res." + res;

        // ผลของฉากลงฟีดแท็บฉันเสมอ (ผู้ออกแบบสั่ง 2026-12-06): จำคีย์ประโยคสรุปไว้ แล้ว Choose เขียนลงฟีดตอนจบฉาก
        [ThreadStatic] static string s_feedKey;
        [ThreadStatic] static string[] s_feedArgs;
        [ThreadStatic] static bool s_inScene;

        /// <summary>ประโยคสรุปผลของฉาก + จำไว้ลงฟีด ({0} คนหลัก {1} คนที่สอง · จุดเปลี่ยนนิสัยใช้ชื่อนิสัย)</summary>
        static string H(RomanceScene sc, string res, params object[] args)
        {
            s_feedKey = Key(sc, res);
            if (sc.sceneId == "trait_shift" && sc.arg >= 0 && sc.arg < TraitShifts.Length)
                s_feedArgs = new[] { "s:" + sc.studentId, "k:cc.trait." + TraitShifts[sc.arg].src, "k:cc.trait." + TraitShifts[sc.arg].dst };
            else
                s_feedArgs = new[] { "s:" + sc.studentId, sc.otherId >= 0 ? "s:" + sc.otherId : "" };
            return Loc.Format(s_feedKey, args);
        }

        static SceneOutcome Out(GameState state, Snap snap, string headline, string detail = "")
        {
            var o = new SceneOutcome { Headline = headline ?? "", Detail = detail ?? "" };
            snap.Diff(state, o.Effects);
            return o;
        }

        static Student MutualFriend(GameState state, Student s)
        {
            Student best = null;
            int bestClose = -1;
            foreach (var e in CliqueSystem.EdgesOf(state, s.id))
            {
                if (e.bond < 35) continue;
                var f = S(state, CliqueSystem.OtherId(e, s.id));
                if (f == null || f.id == MeId(state)) continue;
                var fr = PeopleSystem.FindStudentRelation(state, f.id);
                if (fr == null || !fr.known || fr.close < 50) continue;
                if (fr.close > bestClose) { bestClose = fr.close; best = f; }
            }
            return best;
        }

        static bool TryChargeTalk(GameState state, Student s)
        {
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            if (rel == null) return false;
            int cost = SocialSystem.EvaluateTalkEnergy(state, s, rel).TalkEnergy;
            if (state.player.energy < cost) return false;
            state.player.energy = Math.Max(0, state.player.energy - cost);
            rel.known = true;
            rel.lastTalkTurn = state.clock.Turn;
            return true;
        }

        static void ChargeTalk(GameState state, Student s) => TryChargeTalk(state, s);

        // ================= 1. วินาทีสารภาพ =================

        static SceneOutcome ResolveConfess(GameState state, RomanceScene sc, Student s, string cid)
        {
            var l = GetOrCreate(state, s.id);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            int si = StyleIndex(LoveStyleOf(state, s));
            int turn = state.clock.Turn;
            if (sc.beat == 0)
            {
                int pi = Array.IndexOf(RomanceCatalog.ConfessPlaces, cid);
                sc.arg = pi;
                sc.score += RomanceCatalog.PlaceFit[si, pi];
                bool privatePlace = cid == "library" || cid == "classroom";
                if (PT(state, "shy")) sc.score += privatePlace ? 6 : -6;
                if (PT(state, "confident") || PT(state, "expressive")) sc.score += 4;
                if (cid == "friend")
                {
                    var f = MutualFriend(state, s);
                    var fr = f != null ? PeopleSystem.FindStudentRelation(state, f.id) : null;
                    sc.otherId = f?.id ?? -1;
                    sc.score += fr != null && fr.close >= 65 && fr.trust >= 60 ? 5 : -5;
                }
                sc.beat = 1;
                return null;
            }
            if (sc.beat == 1)
            {
                int wi = Array.IndexOf(RomanceCatalog.ConfessWords, cid);
                sc.score += RomanceCatalog.WordsFit[si, wi];
                if (cid == "sincere" && PT(state, "honest")) sc.score += 4;
                if (cid == "playful" && PT(state, "funny")) sc.score += 4;
                if (cid == "sincere" && PlayerBlood(state) == "A") sc.score += 2;

                string reason = null;
                if (!NpcAttractedToPlayer(state, s)) reason = "not_attracted";
                else if (s.partnerId >= 0 && s.partnerId != MeId(state)) reason = "taken";
                else if (ClosetBlocks(state, s, rel, ClosetTrust)) reason = "closet";   // ยังไม่กล้ายอมรับ ต้องไว้ใจกันมากกว่านี้
                else
                {
                    string origin = OriginOf(state, s, rel);
                    int chance = l.npcFeel + sc.score + Chemistry(state, s) / 2 + (rel.close - 50) / 3 + (rel.trust - 50) / 4;
                    if (origin == "sworn") chance += 5;
                    if (origin == "frenemy" && rel.respect >= 60) chance += 5;
                    if (rel.situationId == "hurt_by_player") chance -= 30;
                    int roll = (int)(Hash(state.seed ^ 0xC0F5, s.id, turn) % 21u) - 10;
                    int gapPenalty = GapPenalty(state, s);
                    // ห่างหลายชั้นปียังตอบตกลงได้ แต่ต้องใจตรงกันมากกว่าเดิม ถ้าตกเพราะระยะชั้นจริง ๆ เขาจะบอกตรง ๆ
                    if (chance - gapPenalty + roll < 70) reason = gapPenalty > 0 && chance + roll >= 70 ? "far_grade" : "not_ready";
                }
                sc.result = reason == null ? "yes" : "no:" + reason;
                sc.beat = 2;
                return null;
            }

            var friend = S(state, sc.otherId);
            var snap = Snap.Take(state, s, friend);
            if (!TryChargeTalk(state, s)) return null;
            l.confessTurn = turn;
            l.lastContactTurn = turn;
            string place = sc.arg >= 0 && sc.arg < RomanceCatalog.ConfessPlaces.Length ? RomanceCatalog.ConfessPlaces[sc.arg] : "classroom";
            string nick = GameText.Nick(s);
            var p = state.player;
            string headline, detail = "";
            if (sc.result == "yes")
            {
                bool secret = cid == "secret";
                StartDating(state, s, l, secret);
                SocialSystem.AddClose(rel, 6);
                rel.trust = Clamp(rel.trust + 4, 0, 100);
                rel.npcHappiness = Clamp(rel.npcHappiness + 10, 0, 100);
                TurnEngine.AddHappiness(p, 8);
                RecordHeart(state, rel, "confess", 40, "game.rom.mem.confess", "s:" + s.id, "k:game.rom.place." + place);
                headline = H(sc, secret ? "yes_secret" : "yes_open", nick);
                if (!string.IsNullOrEmpty(l.origin)) detail = Loc.Format("game.rom.origin." + l.origin, nick);
            }
            else
            {
                string reason = sc.result.Length > 3 ? sc.result.Substring(3) : "not_ready";
                l.rejectedTurn = turn;
                bool sworn = rel.closeStatus == "sworn_friend" || rel.closeStatus == "best_friend";
                switch (cid)
                {
                    case "graceful":
                        AddPlayerFeel(state, l, -10);
                        TurnEngine.AddHappiness(p, -5);
                        if (reason != "not_ready") { rel.trust = Clamp(rel.trust + 2, 0, 100); rel.respect = Clamp(rel.respect + 2, 0, 100); }
                        else SocialSystem.AddClose(rel, sworn ? -4 : -2); // ก้าวข้ามเส้นเฟรนด์โซนไม่สำเร็จ อึดอัดไปพักใหญ่
                        break;
                    case "still_friends":
                        SocialSystem.AddClose(rel, 2);
                        rel.trust = Clamp(rel.trust + 3, 0, 100);
                        AddPlayerFeel(state, l, -15);
                        TurnEngine.AddHappiness(p, -3);
                        break;
                    case "wait":
                        l.rejectedTurn = turn - RomanceCatalog.ConfessCooldownTurns / 2;
                        AddNpcFeel(state, s, l, Gain(state, s, 3));
                        TurnEngine.AddHappiness(p, -3);
                        break;
                    case "insist":
                        SocialSystem.AddClose(rel, -6);
                        rel.trust = Clamp(rel.trust - 5, 0, 100);
                        rel.npcStress = Clamp(rel.npcStress + 10, 0, 100);
                        rel.lastHurtTurn = turn;
                        AddNpcFeel(state, s, l, -6);
                        TurnEngine.AddHappiness(p, -6);
                        break;
                }
                headline = H(sc, cid, nick);
            }
            if (place == "friend" || place == "club") Feed(state, "game.rom.feed.confess_rumor", "s:" + s.id);
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            return Out(state, snap, headline, detail);
        }

        // ================= 2. เคลียร์ใจตอนหึง =================

        static SceneOutcome ResolveJealous(GameState state, RomanceScene sc, Student s, string cid)
        {
            int si = StyleIndex(LoveStyleOf(state, s));
            if (sc.beat == 0)
            {
                switch (cid)
                {
                    case "explain": sc.score += 8 + (PT(state, "calm") ? 4 : 0) + (PT(state, "honest") ? 4 : 0); break;
                    case "defensive": sc.score += -6 - (PT(state, "hot_headed") ? 4 : 0); break;
                    case "reassure": sc.score += 6 + (si == 3 || si == 4 ? 4 : 0); break;
                }
                sc.beat = 1;
                return null;
            }
            switch (cid)
            {
                case "apologize": sc.score += 6; break;
                case "ask_trust": sc.score += 2 + (si == 4 ? 6 : 0); break;
                case "turn_back": sc.score -= 10; break;
            }
            var l = GetOrCreate(state, s.id);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            var snap = Snap.Take(state, s);
            l.lastContactTurn = state.clock.Turn;
            string res;
            if (sc.score >= 10)
            {
                l.suspicion = 0;
                AddAffection(l, 5);
                SetWave(state, s, l, "sweet");
                rel.trust = Clamp(rel.trust + 3, 0, 100);
                res = "good";
            }
            else if (sc.score >= 0)
            {
                l.suspicion /= 2;
                AddAffection(l, -3);
                res = "mixed";
            }
            else
            {
                AddAffection(l, -10);
                SetWave(state, s, l, "jealous");
                rel.trust = Clamp(rel.trust - 4, 0, 100);
                res = "bad";
            }
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            var o = Out(state, snap, H(sc, res, GameText.Nick(s), GameText.Nick(S(state, sc.otherId) ?? s)));
            if (l.affection <= 12) Queue(state, "npc_breakup", s.id, -1, 0);
            return o;
        }

        // ================= 3. จับมือประคองกันในวันที่ฝ่ายใดฝ่ายหนึ่งล้ม =================

        static SceneOutcome ResolveCrisis(GameState state, RomanceScene sc, Student s, string cid)
        {
            int si = StyleIndex(LoveStyleOf(state, s));
            if (sc.beat == 0)
            {
                switch (cid)
                {
                    case "stay": sc.score += 8 + (PT(state, "listener") || PT(state, "kind") || PlayerBlood(state) == "O" ? 3 : 0); break;
                    case "practical": sc.score += 6; break;
                    case "space": sc.score += si == 5 || si == 0 ? 2 : -4; break;
                }
                sc.beat = 1;
                return null;
            }
            var l = GetOrCreate(state, s.id);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            var snap = Snap.Take(state, s);
            var p = state.player;
            l.lastContactTurn = state.clock.Turn;
            string nick = GameText.Nick(s);
            switch (cid)
            {
                case "together":
                {
                    bool strong = sc.score >= 6;
                    AddAffection(l, strong ? 10 : 3);
                    if (sc.arg == 0)
                    {
                        if (strong) NpcLifeSystem.ClearProblem(s);
                        s.stress = Clamp(s.stress - (strong ? 15 : 6), 0, 100);
                        rel.npcStress = Clamp(rel.npcStress - (strong ? 15 : 6), 0, 100);
                        rel.npcHappiness = Clamp(rel.npcHappiness + 6, 0, 100);
                    }
                    else
                    {
                        TurnEngine.AddHappiness(p, strong ? 6 : 3);
                        p.fatigue = Clamp(p.fatigue - (strong ? 10 : 4), 0, 100);
                    }
                    if (strong)
                    {
                        rel.helpedInCrisis = true;
                        RecordHeart(state, rel, "crisis", 38, "game.rom.mem.crisis", "s:" + s.id);
                    }
                    SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
                    return Out(state, snap, H(sc, "together", nick), strong ? "" : Loc.Format(Key(sc, "rough"), nick));
                }
                case "pause":
                    SetWave(state, s, l, "pause");
                    AddAffection(l, -2);
                    return Out(state, snap, H(sc, "pause", nick));
                default:
                    EndRelationship(state, s, l, l.npcFeel >= 60 ? "lingering" : "kind", true);
                    return Out(state, snap, H(sc, "let_go", nick));
            }
        }

        // ================= 4. บอกเลิก =================

        static SceneOutcome ResolveBreakup(GameState state, RomanceScene sc, Student s, string cid)
        {
            var l = GetOrCreate(state, s.id);
            if (sc.beat == 0)
            {
                sc.result = cid;
                sc.beat = 1;
                return null;
            }
            var snap = Snap.Take(state, s);
            ChargeTalk(state, s);
            string flavor = sc.result == "blame" ? "shattered" : sc.result == "studies" && l.npcFeel >= 55 ? "lingering" : "kind";
            if (cid == "walk_away" && flavor == "kind") flavor = "lingering";
            EndRelationship(state, s, l, flavor, true);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            if (cid == "friends" && flavor == "kind") SocialSystem.AddClose(rel, 3);
            if (cid == "thanks") rel.respect = Clamp(rel.respect + 2, 0, 100);
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            return Out(state, snap, H(sc, flavor, GameText.Nick(s)));
        }

        // ================= 5. แฟนเก่าเปิดใจคุยกันอีกครั้ง =================

        static SceneOutcome ResolveReunion(GameState state, RomanceScene sc, Student s, string cid)
        {
            var l = GetOrCreate(state, s.id);
            if (sc.beat == 0)
            {
                switch (cid)
                {
                    case "apologize": sc.score += l.breakupByPlayer ? 6 : 4; break;
                    case "reminisce": sc.score += l.memoryChoice == "drawer" ? -4 : 6 + (l.exFlavor == "lingering" ? 2 : 0); break;
                    case "clear_air": sc.score += 5 + (LoveStyleOf(state, s) == "steady" ? 3 : 0); break;
                }
                sc.beat = 1;
                return null;
            }
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            var snap = Snap.Take(state, s);
            ChargeTalk(state, s);
            var ro = Ensure(state);
            string nick = GameText.Nick(s);
            l.reunionReady = false;
            l.lastContactTurn = state.clock.Turn;
            void Heal() { if (ro.heartbreakExId == s.id) { ro.heartbreakStage = 0; ro.heartbreakExId = -1; } }
            switch (cid)
            {
                case "try_again":
                    if (sc.score >= 8 && l.npcFeel >= 45 + GapPenalty(state, s) && NpcAttractedToPlayer(state, s) && s.partnerId < 0)
                    {
                        StartDating(state, s, l, false);
                        RecordHeart(state, rel, "reunion", 36, "game.rom.mem.reunion", "s:" + s.id);
                        TurnEngine.AddHappiness(state.player, 8);
                        return Out(state, snap, H(sc, "try_again_yes", nick));
                    }
                    TurnEngine.AddHappiness(state.player, -3);
                    l.breakupTurn = state.clock.Turn;
                    return Out(state, snap, H(sc, "try_again_no", nick));
                case "stay_friends":
                    l.exFlavor = "kind";
                    SocialSystem.AddClose(rel, 5);
                    rel.trust = Clamp(rel.trust + 3, 0, 100);
                    Heal();
                    SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
                    return Out(state, snap, H(sc, "stay_friends", nick));
                default:
                    l.exFlavor = "kind";
                    l.playerFeel = 0;
                    Heal();
                    TurnEngine.AddHappiness(state.player, 3);
                    return Out(state, snap, H(sc, "close_chapter", nick));
            }
        }

        // ================= เหตุการณ์ทางแยก (จังหวะเดียว) =================

        static SceneOutcome ResolveSingle(GameState state, RomanceScene sc, Student s, string cid)
        {
            var o = S(state, sc.otherId);
            var snap = Snap.Take(state, s, o);
            var p = state.player;
            var soc = state.social;
            int turn = state.clock.Turn;
            var l = Link(state, s.id);
            var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
            string style = LoveStyleOf(state, s);
            string n0 = GameText.Nick(s), n1 = o != null ? GameText.Nick(o) : "";
            string res = cid;
            string detail = "";
            if (l != null) l.lastContactTurn = turn;

            switch (sc.sceneId)
            {
                case "npc_confess":
                {
                    l = l ?? GetOrCreate(state, s.id);
                    l.npcConfessed = true;
                    l.npcConfessTurn = turn;
                    if (cid == "accept_secret" || cid == "accept_open")
                    {
                        if (l.playerFeel < 45) AddPlayerFeel(state, l, 45 - l.playerFeel);
                        StartDating(state, s, l, cid == "accept_secret");
                        SocialSystem.AddClose(rel, 5);
                        rel.npcHappiness = Clamp(rel.npcHappiness + 10, 0, 100);
                        TurnEngine.AddHappiness(p, 8);
                        RecordHeart(state, rel, "npc_confess", 40, "game.rom.mem.npc_confess", "s:" + s.id);
                        res = "accept";
                        if (!string.IsNullOrEmpty(l.origin)) detail = Loc.Format("game.rom.origin." + l.origin, n0);
                    }
                    else if (cid == "need_time")
                    {
                        AddPlayerFeel(state, l, 5);
                        SocialSystem.AddClose(rel, 1);
                    }
                    else
                    {
                        AddNpcFeel(state, s, l, -15);
                        SocialSystem.AddClose(rel, -2);
                        rel.trust = Clamp(rel.trust + 1, 0, 100);
                        NpcLifeSystem.AddMood(s, -8);
                    }
                    break;
                }
                case "npc_breakup":
                {
                    if (l == null || l.stage != "dating") break;
                    string flavor = cid == "angry" ? "shattered" : cid == "beg" || l.affection < 10 ? "lingering" : "kind";
                    EndRelationship(state, s, l, flavor, false);
                    if (cid == "beg") { TurnEngine.AddHappiness(p, -4); rel.respect = Clamp(rel.respect - 3, 0, 100); }
                    break;
                }
                case "friend_probe":
                {
                    if (o == null) break;
                    var ol = GetOrCreate(state, o.id);
                    if (cid == "hint_yes")
                    {
                        AddNpcFeel(state, o, ol, Gain(state, o, 8));
                        AddPlayerFeel(state, ol, 10);
                        SocialSystem.AddClose(rel, 2);
                    }
                    else if (cid == "nobody") AddNpcFeel(state, o, ol, -2);
                    else SocialSystem.AddClose(rel, 3);
                    break;
                }
                case "bestie_crush":
                {
                    if (o == null) break;
                    if (cid == "matchmake")
                    {
                        rel.trust = Clamp(rel.trust + 5, 0, 100);
                        SocialSystem.AddClose(rel, 3);
                        if (NpcAttractedTo(state, o, s) && o.partnerId < 0 && s.partnerId < 0 && (Hash(state.seed ^ 0x77AA, s.id, turn) % 100u) < 60u)
                        {
                            s.partnerId = o.id; o.partnerId = s.id; s.crushId = -1;
                            NpcLifeSystem.SetFeeling(state, s, "new_love", o.id);
                            NpcLifeSystem.SetFeeling(state, o, "new_love", s.id);
                            NpcLifeSystem.AddGossip(state, "new_couple", s.id, o.id, -1);
                            res = "matchmake_ok";
                        }
                        else s.crushId = o.id;
                    }
                    else if (cid == "cheer") { SocialSystem.AddClose(rel, 2); s.crushId = o.id; }
                    else SocialSystem.AddClose(rel, -1);
                    break;
                }
                case "bestie_same":
                {
                    if (o == null) break;
                    var ol = GetOrCreate(state, o.id);
                    s.crushId = o.id;
                    ol.pactBestieId = s.id;
                    ol.pactKind = cid == "give_way" ? "gave_way" : cid == "fair_fight" ? "fair" : "secret";
                    if (cid == "give_way")
                    {
                        if (ol.playerFeel > 10) AddPlayerFeel(state, ol, 10 - ol.playerFeel);
                        rel.trust = Clamp(rel.trust + 8, 0, 100);
                        SocialSystem.AddClose(rel, 3);
                    }
                    else if (cid == "fair_fight")
                    {
                        rel.trust = Clamp(rel.trust + 2, 0, 100);
                        rel.respect = Clamp(rel.respect + 4, 0, 100);
                    }
                    break;
                }
                case "rival_suitor":
                {
                    if (l == null) break;
                    if (cid == "make_move")
                    {
                        AddPlayerFeel(state, l, 6);
                        AddNpcFeel(state, s, l, Gain(state, s, 4));
                        l.rejectedTurn = -99;
                    }
                    else if (cid == "step_back")
                    {
                        AddPlayerFeel(state, l, -10);
                        if (o != null && NpcAttractedTo(state, s, o) && s.partnerId < 0 && o.partnerId < 0 && (Hash(state.seed ^ 0x51AB, s.id, turn) % 2u) == 0u)
                        {
                            s.partnerId = o.id; o.partnerId = s.id; o.crushId = -1;
                            NpcLifeSystem.SetFeeling(state, s, "new_love", o.id);
                            NpcLifeSystem.SetFeeling(state, o, "new_love", s.id);
                            NpcLifeSystem.AddGossip(state, "new_couple", s.id, o.id, -1);
                            MarkFired(state, "taken@" + s.id + "@" + o.id);
                        }
                    }
                    else res = l.npcFeel >= 45 && NpcAttractedToPlayer(state, s) ? "intel_good" : "intel_bad";
                    break;
                }
                case "rival_on_partner":
                {
                    if (l == null) break;
                    if (cid == "stand_by") { AddAffection(l, 5); l.suspicion = Clamp(l.suspicion - 10, 0, 100); }
                    else if (cid == "trust_partner") AddAffection(l, style == "steady" || style == "free" ? 3 : style == "clingy" ? -2 : 1);
                    else
                    {
                        if (o != null)
                        {
                            var orel = PeopleSystem.FindOrCreateStudentRelation(state, o);
                            orel.known = true;
                            orel.close = Clamp(orel.close - 10, 0, 100);
                            orel.conflictCount++;
                        }
                        p.conduct = Clamp(p.conduct - 2, 0, 100);
                        AddAffection(l, style == "bright" ? 2 : -2);
                    }
                    break;
                }
                case "exam_storm":
                {
                    if (l == null) break;
                    if (cid == "study_together")
                    {
                        AddAffection(l, 6);
                        s.study = Clamp(s.study + 1, 0, 98);
                        StudyPlan.AddStudy(state, 1);
                        p.fatigue = Clamp(p.fatigue + 3, 0, 100);
                        TurnEngine.AddHappiness(p, 2);
                    }
                    else if (cid == "promise_after") { AddAffection(l, 1); l.promiseDateBy = turn + 9; }
                    else { AddAffection(l, -8); SetWave(state, s, l, "sulk"); }
                    break;
                }
                case "broke_date":
                {
                    if (l == null) break;
                    if (cid == "free_date")
                    {
                        string actId = style == "future" || style == "shy" || style == "steady" ? "library_chill" : "park_walk";
                        var act = SocialCatalog.FindActivity(actId);
                        var rng = new Random(unchecked(state.seed * 41 + turn * 613 + s.id));
                        SocialSystem.ResolveActivity(state, s, act, rng, 10, true);
                        if (style == "steady" || style == "future" || s.wealth <= 2) AddAffection(l, 4);
                        detail = Loc.Format(Key(sc, "free_date_where"), n0, Loc.Get("game.soc.act." + actId));
                    }
                    else if (cid == "they_treat")
                    {
                        if (s.wealth >= 4) { AddAffection(l, 2); res = "they_treat_ok"; }
                        else { AddAffection(l, -3); res = "they_treat_tight"; }
                    }
                    else
                    {
                        AddAffection(l, style == "steady" || style == "future" ? 2 : -2);
                        TurnEngine.AddHappiness(p, -2);
                    }
                    break;
                }
                case "grounded_date":
                {
                    if (l == null) break;
                    if (cid == "tell_truth") AddAffection(l, style == "steady" || style == "future" ? 4 : 2);
                    else if (cid == "sneak_out")
                    {
                        int chance = 50 + (PT(state, "sly") ? 15 : 0) - (PT(state, "honest") ? 10 : 0);
                        if ((int)(Hash(state.seed ^ 0x5AE1, s.id, turn) % 100u) < chance)
                        {
                            AddAffection(l, 6);
                            TurnEngine.AddHappiness(p, 4);
                            res = "sneak_ok";
                        }
                        else
                        {
                            soc.groundingUntilTurn = Math.Max(soc.groundingUntilTurn, turn) + 6;
                            p.conduct = Clamp(p.conduct - 5, 0, 100);
                            TurnEngine.AddHappiness(p, -3);
                            res = "sneak_caught";
                        }
                    }
                    else
                    {
                        AddAffection(l, 3);
                        TurnEngine.AddHappiness(p, 2);
                    }
                    break;
                }
                case "seat_split":
                {
                    if (l == null) break;
                    if (cid == "accept") { p.conduct = Clamp(p.conduct + 1, 0, 100); AddAffection(l, -1); }
                    else if (cid == "pass_notes")
                    {
                        if ((Hash(state.seed ^ 0x9E7D, s.id, turn) % 100u) < 40u)
                        {
                            soc.detentionUntilTurn = Math.Max(soc.detentionUntilTurn, turn + 3);
                            p.conduct = Clamp(p.conduct - 3, 0, 100);
                            res = "pass_caught";
                        }
                        else { AddAffection(l, 4); res = "pass_ok"; }
                    }
                    else AddAffection(l, 3);
                    break;
                }
                case "partner_family":
                {
                    if (l == null) break;
                    if (cid == "take_challenge")
                    {
                        int target = Math.Min(95, p.study + 8);
                        l.familyPromise = new PromiseRecord
                        {
                            id = soc.promises.Count + 1, kind = "partner_family", targetStudy = target,
                            negotiatedTurn = turn, deadlineTurn = turn + 18,
                        };
                        AddAffection(l, 3);
                        detail = Loc.Format(Key(sc, "take_challenge_goal"), n0, target, GameText.UntilDay(state.clock, turn + 18, true));
                    }
                    else if (cid == "keep_secret") { l.secret = true; l.leakPoints += 10; }
                    else { SetWave(state, s, l, "pause"); AddAffection(l, -3); }
                    break;
                }
                case "couple_goal":
                {
                    if (l == null) break;
                    if (cid == "clean_term") { l.goal = "clean_term"; l.goalTerm = StudyPlan.CurrentTermNumber(state); AddAffection(l, 2); }
                    else if (cid == "same_room") { l.goal = "same_room"; l.goalTerm = AcademicYear(state); AddAffection(l, 2); }
                    break;
                }
                case "trait_shift":
                {
                    var link = l ?? Link(state, sc.studentId);
                    if (link != null) link.traitShifts++;
                    if (cid == "embrace" && sc.arg >= 0 && sc.arg < TraitShifts.Length && state.character?.traits != null)
                    {
                        var (src, dst, _) = TraitShifts[sc.arg];
                        int idx = state.character.traits.IndexOf(src);
                        if (idx >= 0 && !state.character.traits.Contains(dst))
                        {
                            state.character.traits[idx] = dst;
                            var meStu = state.Me;
                            if (meStu?.traits != null)
                                meStu.traits = meStu.traits.Select(t => t == src ? dst : t).Distinct().ToArray();
                            if (meStu?.growth != null) PersonalityGrowth.Initialize(state, meStu);
                        }
                    }
                    var (f0, t0, _) = TraitShifts[Clamp(sc.arg, 0, TraitShifts.Length - 1)];
                    return Out(state, snap, H(sc, cid, n0, Loc.Get("cc.trait." + f0), Loc.Get("cc.trait." + t0)));
                }
                case "two_timing":
                {
                    if (l == null || o == null) break;
                    var ol = Link(state, o.id);
                    int honestPen = PT(state, "honest") ? 12 : 8;
                    Feed(state, "game.rom.feed.two_timing", "s:" + s.id, "s:" + o.id);
                    if (cid == "confess_all")
                    {
                        bool forgive = style == "steady" && l.affection >= 80 && (Hash(state.seed ^ 0x3E3E, s.id, turn) % 100u) < 30u;
                        if (forgive) { l.affection = 20; rel.trust = Clamp(rel.trust - 15, 0, 100); res = "confess_forgiven"; }
                        else EndRelationship(state, s, l, "shattered", true);
                        if (ol != null && ol.stage == "dating") { AddAffection(ol, -20); ol.suspicion = 60; ol.suspectId = s.id; }
                        TurnEngine.AddHappiness(p, -honestPen);
                        AddReputation(state, s, -4);
                    }
                    else if (cid == "lie")
                    {
                        int believe = 50 + (PT(state, "sly") ? 25 : 0) - (PT(state, "honest") ? 20 : 0);
                        if ((int)(Hash(state.seed ^ 0x1E1E, s.id, turn) % 100u) < believe)
                        {
                            l.suspicion = Clamp(l.suspicion + 30, 0, 100);
                            l.suspectId = o.id;
                            AddAffection(l, -8);
                            res = "lie_ok";
                        }
                        else
                        {
                            EndRelationship(state, s, l, "shattered", true);
                            if (ol != null && ol.stage == "dating") EndRelationship(state, o, ol, "shattered", true);
                            AddReputation(state, s, -8);
                            TurnEngine.AddHappiness(p, -honestPen);
                            res = "lie_caught";
                        }
                    }
                    else
                    {
                        if (ol != null && ol.stage == "dating") EndRelationship(state, o, ol, "shattered", true);
                        AddAffection(l, -15);
                        rel.trust = Clamp(rel.trust - 10, 0, 100);
                        TurnEngine.AddHappiness(p, -honestPen / 2);
                    }
                    break;
                }
                case "npc_cheat":
                {
                    if (l == null) break;
                    l.cheating = false;
                    if (cid == "confront")
                    {
                        if ((Hash(state.seed ^ 0x2C2C, s.id, turn) % 100u) < 40u) { AddAffection(l, -10); res = "confront_sorry"; }
                        else { EndRelationship(state, s, l, "lingering", false); res = "confront_leave"; }
                    }
                    else if (cid == "forgive") { AddAffection(l, -5); TurnEngine.AddHappiness(p, -4); }
                    else EndRelationship(state, s, l, "shattered", false);
                    break;
                }
                case "rebound":
                {
                    if (l == null) break;
                    l.rebound = false;
                    if (cid == "be_honest") { AddAffection(l, -4); rel.trust = Clamp(rel.trust + 4, 0, 100); }
                    else if (cid == "push_through")
                    {
                        bool slip = (Hash(state.seed ^ 0x4B4B, s.id, turn) % 2u) == 0u;
                        if (slip) { AddAffection(l, -10); rel.npcPain = Clamp(rel.npcPain + 8, 0, 100); }
                        res = slip ? "push_slip" : "push_ok";
                    }
                    else SetWave(state, s, l, "pause");
                    break;
                }
                case "quiet_envy":
                {
                    if (l == null) break;
                    if (cid == "proud") { AddAffection(l, 6); TurnEngine.AddHappiness(p, 2); }
                    else if (cid == "sarcastic") { AddAffection(l, -10); rel.trust = Clamp(rel.trust - 4, 0, 100); }
                    else { AddAffection(l, 4); StudyPlan.AddStudy(state, 1); rel.respect = Clamp(rel.respect + 3, 0, 100); }
                    break;
                }
                case "heartbreak":
                {
                    var ro = Ensure(state);
                    if (cid == "move_seat")
                    {
                        var st = state.study;
                        string old = string.IsNullOrEmpty(st.seatZone) ? StudyPlan.SeatMiddle : st.seatZone;
                        string target = old == StudyPlan.SeatFront ? StudyPlan.SeatMiddle : StudyPlan.SeatFront;
                        if (!StudyPlan.TrySetSeatZone(state, target, out _)) StudyPlan.TrySetSeatZone(state, StudyPlan.SeatBack, out _);
                        ro.heartbreakNextTurn -= 2;
                    }
                    else if (cid == "focus") { TurnEngine.AddHappiness(p, 1); ro.heartbreakNextTurn -= 1; }
                    else if (cid == "vent_bestie")
                    {
                        var b = BestieOfPlayer(state, s.id);
                        if (b != null)
                        {
                            var brel = PeopleSystem.FindStudentRelation(state, b.id);
                            snap = Snap.Take(state, s, b);
                            SocialSystem.AddClose(brel, 4);
                            brel.trust = Clamp(brel.trust + 3, 0, 100);
                            brel.lastTalkTurn = turn;
                            SocialSystem.SyncRelationExtremesAndStatuses(state, b, brel);
                            n1 = GameText.Nick(b);
                            sc.otherId = b.id;
                        }
                        TurnEngine.AddHappiness(p, 3);
                        ro.heartbreakNextTurn -= 3;
                    }
                    else { TurnEngine.AddHappiness(p, -2); ro.heartbreakNextTurn += 3; }
                    break;
                }
                case "memory_choice":
                {
                    if (l == null) break;
                    var ro = Ensure(state);
                    if (cid == "drawer") { l.memoryChoice = "drawer"; ro.heartbreakNextTurn -= 3; SocialSystem.AddClose(rel, -5); }
                    else if (cid == "keep") { l.memoryChoice = "keep"; ro.heartbreakNextTurn += 1; }
                    else if (l.exFlavor != "shattered" && l.npcFeel >= 50)
                    {
                        l.reunionReady = true;
                        TurnEngine.AddHappiness(p, 2);
                        res = "reach_warm";
                    }
                    else
                    {
                        TurnEngine.AddHappiness(p, -4);
                        ro.heartbreakNextTurn += 3;
                        res = "reach_cold";
                    }
                    break;
                }
                case "grad_couple":
                {
                    if (l != null) AddAffection(l, 5);
                    TurnEngine.AddHappiness(p, cid == "promise" ? 10 : 6);
                    if (cid != "thank_you") RecordHeart(state, rel, "grad", 44, "game.rom.mem.grad_together", "s:" + s.id);
                    break;
                }
                case "grad_ex":
                {
                    if (l != null && cid == "thank") l.exFlavor = l.exFlavor == "shattered" ? "shattered" : "kind";
                    if (cid == "thank") SocialSystem.AddClose(rel, 6);
                    else if (cid == "apologize") rel.trust = Clamp(rel.trust + 6, 0, 100);
                    TurnEngine.AddHappiness(p, cid == "thank" ? 4 : 3);
                    break;
                }
                case "grad_secret":
                {
                    l = l ?? GetOrCreate(state, s.id);
                    if (cid == "confess_now")
                    {
                        bool yes = sc.arg == 1 || (NpcAttractedToPlayer(state, s) && l.npcFeel >= 45 && s.partnerId < 0);
                        if (yes && (s.partnerId < 0 || s.partnerId == MeId(state)))
                        {
                            StartDating(state, s, l, false);
                            RecordHeart(state, rel, "grad", 44, "game.rom.mem.grad_together", "s:" + s.id);
                            TurnEngine.AddHappiness(p, 10);
                            res = "confess_yes";
                        }
                        else { TurnEngine.AddHappiness(p, 2); res = "confess_no"; }
                    }
                    else if (cid == "write_note")
                    {
                        RecordHeart(state, rel, "grad_note", 30, "game.rom.mem.grad_note", "s:" + s.id);
                        TurnEngine.AddHappiness(p, 4);
                    }
                    else if (sc.arg == 1) NpcLifeSystem.AddMood(s, -4);
                    if (sc.arg == 1) res = res + "_npc";
                    break;
                }
                case "enemies_spark":
                {
                    l = l ?? GetOrCreate(state, s.id);
                    if (cid == "admit_changed")
                    {
                        l.isRedeemed = true;
                        l.npcFeel = Clamp(l.npcFeel + 18, 0, 100);
                        l.playerFeel = Clamp(l.playerFeel + 20, 0, 100);
                        rel.hate = Math.Max(0, rel.hate - 15);
                        SocialSystem.AddClose(rel, 12);
                        rel.trust = Clamp(rel.trust + 12, 0, 100);
                        TurnEngine.AddHappiness(p, 8);
                        RecordHeart(state, rel, "enemies_spark", 40, "game.rom.mem.enemies_spark", "s:" + s.id);
                    }
                    else if (cid == "stay_guarded")
                    {
                        l.npcFeel = Clamp(l.npcFeel + 6, 0, 100);
                        SocialSystem.AddClose(rel, 4);
                    }
                    else // mock_old_days
                    {
                        l.toxicity = Clamp(l.toxicity + 22, 0, 100);
                        rel.hate = Clamp(rel.hate + 10, 0, 100);
                        TurnEngine.AddHappiness(p, -2);
                    }
                    break;
                }
                case "protector_bond":
                {
                    l = l ?? GetOrCreate(state, s.id);
                    if (cid == "stay_close")
                    {
                        l.npcFeel = Clamp(l.npcFeel + 20, 0, 100);
                        l.playerFeel = Clamp(l.playerFeel + 22, 0, 100);
                        SocialSystem.AddClose(rel, 12);
                        rel.trust = Clamp(rel.trust + 15, 0, 100);
                        TurnEngine.AddHappiness(p, 10);
                        RecordHeart(state, rel, "protector_bond", 45, "game.rom.mem.protector_bond", "s:" + s.id);
                    }
                    else if (cid == "reassure_gentle")
                    {
                        l.npcFeel = Clamp(l.npcFeel + 12, 0, 100);
                        SocialSystem.AddClose(rel, 8);
                        TurnEngine.AddHappiness(p, 6);
                    }
                    else // keep_friendly
                    {
                        SocialSystem.AddClose(rel, 5);
                        rel.respect = Clamp(rel.respect + 6, 0, 100);
                    }
                    break;
                }
                case "toxic_clash":
                {
                    l = l ?? GetOrCreate(state, s.id);
                    if (cid == "heal_together")
                    {
                        l.toxicity = Math.Max(0, l.toxicity - 35);
                        rel.hate = Math.Max(0, rel.hate - 20);
                        AddAffection(l, 12);
                        TurnEngine.AddHappiness(p, 6);
                    }
                    else if (cid == "embrace_chaos")
                    {
                        l.toxicity = Clamp(l.toxicity + 18, 0, 100);
                        l.origin = "toxic_hate_love";
                        AddAffection(l, -6);
                        TurnEngine.AddHappiness(p, -8);
                        NpcLifeSystem.AddMood(s, -10);
                        HostilitySystem.SetPlayerBadMood(state, "angry", turn + 2);
                    }
                    else // walk_away_toxic
                    {
                        if (l.stage == "dating") EndRelationship(state, s, l, "shattered", true);
                        else { l.playerFeel = 0; l.npcFeel = 0; }
                        TurnEngine.AddHappiness(p, -6);
                    }
                    break;
                }
                case "tease_confess":
                {
                    l = l ?? GetOrCreate(state, s.id);
                    if (cid == "flirt_back")
                    {
                        l.teaseSpark = true;
                        l.npcFeel = Clamp(l.npcFeel + 22, 0, 100);
                        l.playerFeel = Clamp(l.playerFeel + 22, 0, 100);
                        rel.hate = Math.Max(0, rel.hate - 12);
                        SocialSystem.AddClose(rel, 10);
                        TurnEngine.AddHappiness(p, 8);
                        RecordHeart(state, rel, "tease_confess", 38, "game.rom.mem.tease_confess", "s:" + s.id);
                    }
                    else if (cid == "call_out_blush")
                    {
                        l.teaseSpark = true;
                        l.npcFeel = Clamp(l.npcFeel + 16, 0, 100);
                        l.playerFeel = Clamp(l.playerFeel + 12, 0, 100);
                        SocialSystem.AddClose(rel, 8);
                        TurnEngine.AddHappiness(p, 5);
                    }
                    else // brush_off_tease
                    {
                        l.npcFeel = Math.Max(0, l.npcFeel - 10);
                        rel.hate = Clamp(rel.hate + 8, 0, 100);
                    }
                    break;
                }
            }
            SocialSystem.SyncRelationExtremesAndStatuses(state, s, rel);
            return Out(state, snap, H(sc, res, n0, n1), detail);
        }

        static void AddReputation(GameState state, Student s, int delta)
        {
            var rep = state.player.reputation;
            if (rep == null || s.group < 0 || s.group >= rep.Length) return;
            rep[s.group] = Clamp(rep[s.group] + delta, 0, 100);
        }

        // ================= สุ่มฉากตอนเดินเทิร์น (ไม่จำกัดจำนวนฉาก แต่ละคนอยู่ได้ฉากเดียวต่อเทิร์น) =================

        static void RollEvent(GameState state, Random rng, int turn)
        {
            var ro = state.romance;
            var soc = state.social;
            var p = state.player;
            var me = state.Me;
            int myId = MeId(state);
            var partners = Partners(state);

            var cands = new List<(string id, int prio, int sid, int oid, int arg, string fireKey)>();
            // ฉากไม่ด่วนของคนเดิมเว้นกันอย่างน้อย EventGapTurns เทิร์น ฉากด่วน (เลิกกัน หึง จับได้) มาได้ทันที
            void Cand(string id, int prio, bool urgent, int sid, int oid, int arg, string fireKey)
            {
                if (!urgent && SocialSystem.IsEventOnCooldown(state, SceneRestKey(sid), turn)) return;
                if (fireKey != null && Fired(state, fireKey)) return;
                cands.Add((id, prio, sid, oid, arg, fireKey));
            }

            // ---- คบซ้อน: รถไฟชนกัน ----
            if (partners.Count >= 2)
            {
                for (int i = 0; i < partners.Count; i++)
                    for (int j = i + 1; j < partners.Count; j++)
                    {
                        var a = S(state, partners[i].studentId);
                        var b = S(state, partners[j].studentId);
                        int risk = 2 + (a.room == b.room ? 5 : 0) + (a.cliqueId > 0 && a.cliqueId == b.cliqueId ? 4 : 0)
                            + (!string.IsNullOrEmpty(a.club) && a.club == b.club ? 3 : 0)
                            + (turn - partners[i].lastDateTurn <= 6 && turn - partners[j].lastDateTurn <= 6 ? 6 : 0)
                            + (PT(state, "gossip") || PT(state, "talkative") ? 3 : 0)
                            - (PT(state, "secret_keeper") ? 3 : 0) - (PT(state, "sly") ? 3 : 0)
                            + (partners[i].leakPoints + partners[j].leakPoints) / 10;
                        if (rng.Next(100) >= Math.Max(1, risk)) continue;
                        bool aFinds = rng.Next(2) == 0;
                        Cand("two_timing", 100, true, aFinds ? a.id : b.id, aFinds ? b.id : a.id, 0, null);
                        break;
                    }
            }

            foreach (var pl in partners)
            {
                var s = S(state, pl.studentId);
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                int idle = turn - Math.Max(pl.lastContactTurn, Math.Max(rel?.lastTalkTurn ?? -1, rel?.lastHangoutTurn ?? -1));
                int dated = turn - pl.datingSince;
                string style = LoveStyleOf(state, s);

                if (pl.affection <= 12) Cand("npc_breakup", 95, true, s.id, -1, 0, "nbk@" + s.id + "@" + pl.datingSince);
                if (pl.suspicion >= 30 && S(state, pl.suspectId) != null) Cand("jealous", 90, true, s.id, pl.suspectId, 0, "jeal@" + s.id + "@" + turn / 9);
                if (pl.cheating && rng.Next(100) < 6 + (PT(state, "observant") ? 6 : 0) && S(state, pl.cheatWithId) != null)
                    Cand("npc_cheat", 85, false, s.id, pl.cheatWithId, 0, null);

                bool partnerDown = s.problem == "burned_out" || s.problem == "failed_exam" || s.problem == "heartbroken" || s.problem == "fight";
                bool meDown = (soc.burnoutActive) || (state.study?.clearance?.active ?? false);
                if (partnerDown || meDown) Cand("crisis", 75, false, s.id, -1, partnerDown ? 0 : 1, "crisis@" + s.id + "@" + turn / 15);

                // คนอื่นเดินรุกเข้ามาจีบแฟนเราต่อหน้าต่อตา
                if (!pl.secret && !SocialSystem.IsGraduatedOrInactive(s) && rng.Next(100) < 4)
                {
                    var rival = CliqueSystem.EdgesOf(state, s.id).Where(e => e.bond >= 25)
                        .Select(e => S(state, CliqueSystem.OtherId(e, s.id)))
                        .FirstOrDefault(t => t != null && t.id != myId && t.partnerId < 0 && NpcAttractedTo(state, t, s));
                    if (rival != null) Cand("rival_on_partner", 48, false, s.id, rival.id, 0, "rop@" + rival.id + "@" + s.id);
                }

                int wit = StudyPlan.WeekInTerm(state);
                if ((wit == 9 || wit == 10 || wit == 19 || wit == 20) && idle >= 4)
                    Cand("exam_storm", 45, false, s.id, -1, 0, "exam@" + StudyPlan.CurrentTermNumber(state) + "@" + (wit <= 10 ? 1 : 2));
                int lockUntil = Math.Max(soc.groundingUntilTurn, soc.detentionUntilTurn);
                if (turn <= lockUntil) Cand("grounded_date", 44, false, s.id, -1, 0, "ground@" + lockUntil);
                if (p.money < 40 && idle >= 3) Cand("broke_date", 42, false, s.id, -1, 0, "broke@" + turn / 12);

                string atm = SocialSystem.BuildFamilyTree(state, s)?.AtmosphereKey ?? "";
                bool promiseOpen = pl.familyPromise != null && pl.familyPromise.kind == "partner_family" && !pl.familyPromise.resolved;
                if (dated >= 9 && !pl.familyApproved && !promiseOpen && (atm == "strict_academic" || atm == "high_expectation") && (p.study < 50 || s.study < 50))
                    Cand("partner_family", 40, false, s.id, -1, 0, "fam@" + s.id + "@" + pl.datingSince);
                if (dated >= 6 && pl.secret && PartnerInCloset(state, s))
                    Cand("partner_closet", 46, false, s.id, -1, 0, "pcl@" + s.id + "@" + pl.datingSince);
                if (dated >= 12 && pl.goal == "")
                    Cand("couple_goal", 35, false, s.id, -1, 0, "goal@" + s.id + "@" + StudyPlan.CurrentTermNumber(state));
                if (pl.rebound && dated >= 4 && dated <= 15 && rng.Next(100) < 15)
                    Cand("rebound", 34, false, s.id, Ensure(state).heartbreakExId, 0, "reb@" + s.id + "@" + pl.datingSince);

                var reports = state.study?.reports;
                var rep = reports != null && reports.Count > 0 ? reports[reports.Count - 1] : null;
                if (rep?.top5 != null && rep.top5.Any(e => e.studentId == s.id) && !rep.top5.Any(e => e.isPlayer)
                    && (PT(state, "competitive") || PT(state, "overthinker") || PT(state, "jealous")))
                    if (StudyPlan.WeekInTerm(state) <= 2) Cand("quiet_envy", 32, false, s.id, -1, 0, "envy@" + rep.term);

                if (dated >= 30 && pl.affection >= 70 && pl.traitShifts < RomanceCatalog.MaxTraitShifts)
                {
                    int shift = PickTraitShift(state, true);
                    if (shift >= 0) Cand("trait_shift", 30, false, s.id, -1, shift, "ts@" + s.id + "@" + shift);
                }
            }

            // ---- อกหักและความหลัง ----
            if (ro.heartbreakStage == 1 || ro.heartbreakStage == 2)
            {
                var exl = Link(state, ro.heartbreakExId);
                if (exl != null)
                {
                    if (ro.heartbreakStage == 1)
                        Cand("heartbreak", 78, true, exl.studentId, -1, 0, "hb@" + exl.studentId + "@" + exl.breakupTurn);
                    else
                    {
                        Cand("memory_choice", 70, false, exl.studentId, -1, 0, "mc@" + exl.studentId + "@" + exl.breakupTurn);
                        if (exl.exFlavor == "shattered" && exl.traitShifts < RomanceCatalog.MaxTraitShifts)
                        {
                            int shift = PickTraitShift(state, false);
                            if (shift >= 0) Cand("trait_shift", 30, false, exl.studentId, -1, shift, "ts@" + exl.studentId + "@" + shift);
                        }
                    }
                }
            }

            // ---- ค้นพบตัวเอง: ใจผู้เล่นเริ่มหวั่นไหว · NPC ใจลื่นไหลมาปรึกษา ----
            {
                var idn = ro.identity;
                string ex = ExcludedGender(state);
                var ps = S(state, idn.pullStudentId);
                if (ex != "" && ps != null && ps.gender == ex && ps.id != myId && !SocialSystem.IsGraduatedOrInactive(ps) && turn >= idn.nextSceneTurn)
                {
                    int dArg = ex == PlayerGender(state) ? 0 : 1;   // 0 ใจเอนมาทางเพศเดียวกัน · 1 ใจเอนไปทางต่างเพศ
                    if (idn.stage == "wondering" && idn.pull >= DiscoverPull && idn.doubt < DiscoverDoubtMax)
                        Cand("self_discover", 62, false, ps.id, -1, dArg, null);
                    else if (idn.stage == "" && idn.pull >= WonderPull)
                        Cand("self_wonder", 56, false, ps.id, -1, dArg, null);
                }
                var fluid = FluidCandidate(state);
                if (fluid != null) Cand("npc_discover", 57, false, fluid.id, -1, 0, "ndisc@" + fluid.id);
            }

            // ---- NPC รุกก่อน และคนรอบตัว ----
            foreach (var l in ro.links)
            {
                if (l.stage != "") continue;
                var s = S(state, l.studentId);
                if (s == null || SocialSystem.IsGraduatedOrInactive(s)) continue;
                var rel = PeopleSystem.FindStudentRelation(state, s.id);
                if (rel == null) continue;
                bool attracted = NpcAttractedToPlayer(state, s) && PlayerOpenTo(state, s) && NpcMayInitiate(state, s)
                    && !ClosetBlocks(state, s, rel, ClosetInitiateTrust);   // คนที่ยังไม่เปิดตัวไม่กล้ารุกก่อนจนกว่าจะไว้ใจกันมาก

                int confessAt = RomanceCatalog.NpcConfessFeel + (LoveStyleOf(state, s) == "shy" ? 10 : 0);
                if (attracted && l.npcFeel >= confessAt && rel.close >= 50 && s.partnerId < 0
                    && (!l.npcConfessed || turn - l.npcConfessTurn >= 24) && rng.Next(100) < 35)
                    Cand("npc_confess", 80, false, s.id, -1, 0, null);

                if (attracted && l.npcFeel >= 45 && rng.Next(100) < 30)
                {
                    var f = S(state, s.friend);
                    if (f != null && f.id != myId && !SocialSystem.IsGraduatedOrInactive(f))
                        Cand("friend_probe", 60, false, f.id, s.id, 0, "probe@" + s.id);
                }

                if (l.playerFeel >= 30 && l.crushSince >= 0 && turn - l.crushSince >= 12 && s.partnerId < 0)
                {
                    var rival = CliqueSystem.EdgesOf(state, s.id).Where(e => e.bond >= 25)
                        .Select(e => S(state, CliqueSystem.OtherId(e, s.id)))
                        .FirstOrDefault(t => t != null && t.id != myId && t.partnerId < 0 && !SocialSystem.IsGraduatedOrInactive(t)
                            && NpcAttractedTo(state, t, s) && NpcAttractedTo(state, s, t));
                    if (rival != null && !Fired(state, "rival@" + s.id))
                    {
                        rival.crushId = s.id;
                        Cand("rival_suitor", 58, false, s.id, rival.id, 0, "rival@" + s.id);
                    }
                }
            }

            // ---- เพื่อนสนิทมาปรึกษาเรื่องหัวใจ (สัปดาห์ละครั้ง) ----
            if (state.clock.day == 0 && rng.Next(100) < 25)
            {
                var bestie = BestieOfPlayer(state);
                if (bestie != null)
                {
                    var myCrush = ro.links.Where(x => x.stage == "" && x.playerFeel >= 30 && x.studentId != bestie.id)
                        .Select(x => S(state, x.studentId)).FirstOrDefault(x => x != null && !SocialSystem.IsGraduatedOrInactive(x));
                    if (myCrush != null && NpcAttractedTo(state, bestie, myCrush) && (CliqueSystem.FindEdge(state, bestie.id, myCrush.id)?.bond ?? 0) >= 20)
                        Cand("bestie_same", 55, false, bestie.id, myCrush.id, 0, "bsame@" + bestie.id + "@" + myCrush.id);
                    else
                    {
                        var target = S(state, bestie.crushId);
                        if (target != null && target.id != myId && bestie.partnerId < 0)
                            Cand("bestie_crush", 50, false, bestie.id, target.id, 0, "bcrush@" + bestie.id + "@" + target.id);
                    }
                }
            }

            // เรื่องสำคัญก่อน แต่ละฉากมีได้ใบเดียว และคนที่อยู่ในฉากของเทิร์นนี้แล้วรอเทิร์นถัดไป
            var busy = SocialSystem.PeopleWithCards(state);
            foreach (var cd in cands.OrderByDescending(x => x.prio))
            {
                if (busy.Contains(cd.sid) || (cd.oid >= 0 && busy.Contains(cd.oid)) || ro.pending.Any(q => q.sceneId == cd.id)) continue;
                if (cd.fireKey != null) MarkFired(state, cd.fireKey);
                Queue(state, cd.id, cd.sid, cd.oid, cd.arg);
                busy.Add(cd.sid);
                if (cd.oid >= 0) busy.Add(cd.oid);
            }
        }

        /// <summary>ชอยส์จุดเปลี่ยนนิสัยที่ผู้เล่นมีนิสัยต้นทางอยู่และนิสัยปลายทางไม่ขัดกับนิสัยอื่น (-1 = ไม่มี)</summary>
        static int PickTraitShift(GameState state, bool positive)
        {
            var traits = state.character?.traits;
            if (traits == null) return -1;
            for (int i = 0; i < TraitShifts.Length; i++)
            {
                var (src, dst, pos) = TraitShifts[i];
                if (pos != positive || !traits.Contains(src) || traits.Contains(dst)) continue;
                bool clash = false;
                foreach (var op in CreationCatalog.Opposites)
                {
                    string other = op.a == dst ? op.b : op.b == dst ? op.a : null;
                    if (other != null && other != src && traits.Contains(other)) { clash = true; break; }
                }
                if (!clash) return i;
            }
            return -1;
        }

        // ================= บทสรุปหัวใจวันจบ ม.6 =================

        /// <summary>ต่อคิวฉากบทสรุปหัวใจก่อนหน้าจอจบการศึกษา (ครั้งเดียว) · true = มีฉากให้เล่น</summary>
        public static bool TryQueueGraduationFinale(GameState state)
        {
            if (!Enabled(state)) return false;
            var ro = Ensure(state);
            if (ro.gradFinaleDone) return HasPendingScene(state);
            ro.gradFinaleDone = true;

            var partner = Partners(state).OrderByDescending(l => l.affection).FirstOrDefault();
            if (partner != null) Queue(state, "grad_couple", partner.studentId, -1, 0);
            else
            {
                var secret = ro.links.Where(l => l.stage == "" && l.playerFeel >= 40 && S(state, l.studentId) != null)
                    .OrderByDescending(l => l.playerFeel).FirstOrDefault();
                if (secret != null) Queue(state, "grad_secret", secret.studentId, -1, 0);
                else
                {
                    var npcSecret = ro.links.Where(l => l.stage == "" && l.npcFeel >= 60 && !l.npcConfessed && S(state, l.studentId) != null
                            && S(state, l.studentId).partnerId < 0
                            && NpcAttractedToPlayer(state, S(state, l.studentId)) && PlayerOpenTo(state, S(state, l.studentId)))
                        .OrderByDescending(l => l.npcFeel).FirstOrDefault();
                    if (npcSecret != null) Queue(state, "grad_secret", npcSecret.studentId, -1, 1);
                }
            }
            var ex = ro.links.Where(l => l.stage == "ex" && l.exFlavor != "shattered" && l.memoryChoice != "drawer" && S(state, l.studentId) != null)
                .OrderByDescending(l => l.breakupTurn).FirstOrDefault();
            if (ex != null) Queue(state, "grad_ex", ex.studentId, -1, 0);
            return HasPendingScene(state);
        }
    }
}
