using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ห้องน้ำนักเรียน (docs/zone2-3-rooms.md ส่วนที่ 4.4): ข้อความบนผนังมาจากเรื่องของนักเรียนจริง ผู้เล่นเลือกว่าจะทำอะไรกับมัน
    /// แสดงเฉพาะบริเวณอ่างล้างหน้า ไม่พูดถึงคนในห้องย่อย
    /// </summary>
    public static class ToiletsSystem
    {
        const string Place = PlaceCatalog.PlaceToilets;
        public const string Tease = "tease", Rumor = "rumor", Confess = "confess", Thanks = "thanks";
        public const int EraseEnergy = 2, ListenEnergy = 2, Lines = 3, CaughtWriterPercent = 35, TargetMePercent = 25;

        public static ToiletsState Get(GameState s) => s?.places == null ? null : s.places.toilets ??= new ToiletsState();
        static int Term(GameState s) => (s.clock.week - 1) / GameCatalog.TermWeeks + 1;

        // ---------- ข้อความบนผนัง ----------

        /// <summary>ข้อความของสัปดาห์นี้ · null = ผนังสะอาด</summary>
        public static WallMessage Wall(GameState s)
        {
            var st = Get(s);
            if (st == null) return null;
            if (st.rolledWeek != s.clock.week)
            {
                st.rolledWeek = s.clock.week;
                st.wall = Roll(s);
            }
            // JsonUtility คืนก้อนว่างแทน null หลังโหลดเซฟ
            return st.wall != null && st.wall.week == s.clock.week && st.wall.week > 0 ? st.wall : null;
        }

        static WallMessage Roll(GameState s)
        {
            var rng = new Random(unchecked(s.seed * 1301 + s.clock.week * 24593));
            int level = RoomActs.Zone(s, RoomSubZone.ToiWalls);
            if (rng.Next(100) >= (level > 0 ? 35 : level < 0 ? 92 : 65)) return null;
            bool Active(Student z) => z != null && !SocialSystem.IsGraduatedOrInactive(z) && z.id != s.player.studentId;
            var w = new WallMessage { week = s.clock.week, line = rng.Next(Lines) };
            int kind = rng.Next(100);
            // คนที่เกลียดผู้เล่นมากพอเขียนถึงผู้เล่นเองได้
            var enemy = s.relations.Where(r => r != null && r.student >= 0 && r.hate >= 45).Select(r => RoomSceneSystem.StudentById(s, r.student)).FirstOrDefault(Active);
            if (enemy != null && rng.Next(100) < TargetMePercent)
            {
                w.kind = Tease; w.writerId = enemy.id; w.targetId = s.player.studentId;
                return w;
            }
            if (kind >= 70)
            {
                // ข้อความดี ๆ ก็มีคนเขียน
                var fans = s.world.students.Where(z => Active(z) && (kind >= 85 ? z.crushId >= 0 && Active(RoomSceneSystem.StudentById(s, z.crushId)) : z.friend >= 0 && Active(RoomSceneSystem.StudentById(s, z.friend)))).ToList();
                if (fans.Count > 0)
                {
                    var from = Near(s, fans, rng);
                    w.kind = kind >= 85 ? Confess : Thanks;
                    w.writerId = from.id;
                    w.targetId = kind >= 85 ? from.crushId : from.friend;
                    return w;
                }
            }
            var targets = s.world.students.Where(z => Active(z) && (z.problem == "bullied" || z.bulliedCount > 0 || z.problem == "left_out")).ToList();
            if (targets.Count == 0) targets = s.world.students.Where(z => Active(z) && z.stress >= 45).ToList();
            if (targets.Count == 0) return null;
            var victim = Near(s, targets, rng);
            var writers = s.world.students.Where(z => Active(z) && z.id != victim.id && z.grade == victim.grade && (z.bullyArchetype > 0 || (z.traits != null && (z.traits.Contains("gossip") || z.traits.Contains("jealous"))))).ToList();
            if (writers.Count == 0) return null;
            w.kind = kind < 40 ? Tease : Rumor;
            w.targetId = victim.id;
            w.writerId = Near(s, writers, rng).id;
            return w;
        }

        /// <summary>คนที่ผู้เล่นรู้จักหรืออยู่ชั้นเดียวกันมีโอกาสมากกว่า เรื่องบนผนังจึงมักเกี่ยวกับคนใกล้ตัว</summary>
        static Student Near(GameState s, List<Student> pool, Random rng)
        {
            var near = pool.Where(z => z.grade == s.Me.grade || (PeopleSystem.FindStudentRelation(s, z.id)?.known ?? false)).ToList();
            var from = near.Count > 0 && rng.Next(5) > 0 ? near : pool;
            return from[rng.Next(from.Count)];
        }

        public static bool Unkind(WallMessage w) => w != null && (w.kind == Tease || w.kind == Rumor);
        public static bool AboutMe(GameState s, WallMessage w) => w != null && w.targetId == s.player.studentId;
        public static bool Settled(WallMessage w) => w == null || w.done.Length > 0;

        public static string WallText(GameState s, WallMessage w)
        {
            var target = RoomSceneSystem.StudentById(s, w.targetId);
            string who = AboutMe(s, w) ? Loc.Get("game.toi.you") : target != null ? GameText.Nick(target) : "";
            return Loc.Format("game.toi.wall." + w.kind + "." + w.line, who);
        }

        static Student Target(GameState s, WallMessage w) => AboutMe(s, w) ? null : RoomSceneSystem.StudentById(s, w.targetId);

        public static string EraseBlocker(GameState s) => Settled(Wall(s)) ? "game.toi.why.settled" : RoomActs.Blocker(s, EraseEnergy);

        /// <summary>ลบทิ้ง: คนที่โดนเขียนถึงรู้ทีหลังว่าใครลบให้</summary>
        public static RoomOutcome Erase(GameState s)
        {
            var o = new RoomOutcome();
            var w = Wall(s);
            if (EraseBlocker(s) != null) return o;
            RoomActs.Pay(s, EraseEnergy, 0, DaySlot.None, "toi_erase");
            w.done = "erased";
            var target = Target(s, w);
            if (target != null)
            {
                RoomActs.Meet(s, target, 2, 5, 1, o);
                target.stress = RoomActs.Clamp(target.stress - 6);
                Protect(s, target);
            }
            RoomPillarSystem.Nudge(s, RoomSubZone.ToiWalls, 2);
            return Done(s, o, target != null ? "erased" : "erased_me", target);
        }

        public static string ReportBlocker(GameState s) => Settled(Wall(s)) ? "game.toi.why.settled" : null;

        /// <summary>แจ้งครูฝ่ายปกครอง: คนเขียนโดนเรียกคุย และอาจรู้ว่าใครแจ้ง</summary>
        public static RoomOutcome Report(GameState s)
        {
            var o = new RoomOutcome();
            var w = Wall(s);
            if (ReportBlocker(s) != null || !Unkind(w)) return o;
            w.done = "reported";
            var target = Target(s, w);
            var writer = RoomSceneSystem.StudentById(s, w.writerId);
            if (target != null) { RoomActs.Meet(s, target, 0, 3, 2, o); Protect(s, target); }
            RoomActs.Conduct(s, 1);
            if (writer != null)
            {
                writer.npcSinScore = Math.Max(0, writer.npcSinScore - 10);
                writer.stress = RoomActs.Clamp(writer.stress + 8);
                if (RoomActs.Rng(s, "wall", 9).Next(100) < CaughtWriterPercent)
                {
                    var rel = PeopleSystem.FindOrCreateStudentRelation(s, writer);
                    rel.known = true;
                    rel.hate = RoomActs.Clamp(rel.hate + 12);
                    SocialSystem.SyncRelationExtremesAndStatuses(s, writer, rel);
                    o.Note = Loc.Format("game.toi.note.writer_knows", GameText.Nick(writer));
                }
            }
            return Done(s, o, "reported", target);
        }

        /// <summary>เก็บเป็นหลักฐาน: ข้อความยังอยู่ถึงวันจันทร์ ใช้กับประเด็นห้องน้ำไม่ปลอดภัย</summary>
        public static RoomOutcome Keep(GameState s)
        {
            var o = new RoomOutcome { Tone = 0 };
            var w = Wall(s);
            if (Settled(w) || !Unkind(w)) return o;
            var st = Get(s);
            if (st.evidenceTerm != Term(s)) { st.evidenceTerm = Term(s); st.evidenceCount = 0; }
            st.evidenceCount++;
            w.done = "kept";
            var target = Target(s, w);
            if (target != null) target.stress = RoomActs.Clamp(target.stress + 5);
            return Done(s, o, "kept", target);
        }

        /// <summary>ข้อความดี ๆ: ไปบอกเจ้าตัวให้มาดู</summary>
        public static RoomOutcome Tell(GameState s)
        {
            var o = new RoomOutcome();
            var w = Wall(s);
            var target = w != null ? Target(s, w) : null;
            if (Settled(w) || Unkind(w) || target == null) return o;
            w.done = "told";
            target.mood = RoomActs.Clamp(target.mood + 10);
            RoomActs.Meet(s, target, 3, 1, 0, o);
            var writer = RoomSceneSystem.StudentById(s, w.writerId);
            if (writer != null) writer.mood = RoomActs.Clamp(writer.mood + 5);
            return Done(s, o, "told", target);
        }

        public static HostilityCatalog.BullyActionDef WriteDef => HostilityCatalog.FindBullyAction("board_graffiti");

        /// <summary>เขียนต่อ ใช้กติกาการแกล้ง พยาน และความสงสัยเดิมทั้งหมด</summary>
        public static HostilitySystem.ActionOutcome WriteOn(GameState s)
        {
            var w = Wall(s);
            var target = w != null ? Target(s, w) : null;
            if (Settled(w) || !Unkind(w) || target == null) return null;
            var r = HostilitySystem.DoBullyAction(s, target, WriteDef);
            if (!r.Ok) return r;
            w.done = "wrote";
            RoomPillarSystem.Nudge(s, RoomSubZone.ToiWalls, -4);
            RoomActs.Finish(s, Place, "toi_wall");
            return r;
        }

        static void Protect(GameState s, Student target)
        {
            if (target.problem != "bullied" || !(PeopleSystem.FindStudentRelation(s, target.id) is { } rel) || rel.protectedByPlayer) return;
            rel.protectedByPlayer = true;
            RomanceSystem.OnProtectedNpc(s, target, rel);
        }

        static RoomOutcome Done(GameState s, RoomOutcome o, string key, Student target)
        {
            o.Ok = true;
            o.Text = Loc.Format("game.toi.res." + key, target != null ? GameText.Nick(target) : Loc.Get("game.toi.you"));
            RoomActs.Finish(s, Place, "toi_wall");
            return o;
        }

        public static int EvidenceCount(GameState s) => Get(s) is { } st && st.evidenceTerm == Term(s) ? st.evidenceCount : 0;
        public static void ClearEvidence(GameState s) { if (Get(s) is { } st) st.evidenceCount = 0; }

        // ---------- ล้างหน้า ----------

        public static bool Upset(GameState s) => !string.IsNullOrEmpty(s.player.badMoodReason) && s.player.badMoodUntilTurn >= s.clock.Turn;

        public static string WashBlocker(GameState s)
        {
            if (RoomActs.Bad(s, RoomSubZone.ToiSinks)) return "game.toi.why.no_water";
            if (RoomActs.Did(s, "toi_wash")) return RoomActs.WhyUsed;
            return Upset(s) || RoomActs.Good(s, RoomSubZone.ToiSinks) || (RoomActs.Good(s, RoomSubZone.ToiAir) && s.player.fatigue > 0) ? null : "game.toi.why.calm";
        }

        public static RoomOutcome Wash(GameState s)
        {
            var o = new RoomOutcome();
            if (WashBlocker(s) != null) return o;
            bool upset = Upset(s);
            RoomActs.Count(s, "toi_wash");
            if (upset)
            {
                s.player.badMoodUntilTurn--;
                if (s.player.badMoodUntilTurn < s.clock.Turn) s.player.badMoodReason = "";
            }
            TurnEngine.AddHappiness(s.player, (RoomActs.Good(s, RoomSubZone.ToiSinks) ? 1 : 0) - (RoomActs.Bad(s, RoomSubZone.ToiStalls) ? 1 : 0));
            if (RoomActs.Good(s, RoomSubZone.ToiAir)) RoomActs.Tire(s, -1);
            o.Ok = true;
            o.Text = Loc.Get(upset ? "game.toi.res.washed_upset" : "game.toi.res.washed");
            Slip(s, o);
            RoomActs.Finish(s, Place, "toi_wash");
            return o;
        }

        public static bool Slippery(GameState s) => RoomActs.Bad(s, RoomSubZone.ToiPlumbing);

        static void Slip(GameState s, RoomOutcome o)
        {
            if (!Slippery(s) || !AilmentSystem.Risk(s, AilmentSystem.Sprain, Place, salt: 7)) return;
            SchoolIssueSystem.OnHurt(s, Place);
            o.Note = Loc.Get("game.toi.note.slipped");
            o.Tone = -1;
        }

        // ---------- ส่องกระจก ----------

        /// <summary>ส่วนของชุดหรือทรงผมที่ผิดระเบียบตอนนี้ (hair hairColor sweater ears head)</summary>
        public static List<string> Violations(GameState s)
        {
            string code = FashionSystem.Policy(s);
            var c = s.character;
            var list = new List<string>();
            foreach (var (slot, item) in new[] { ("hair", c.hair), ("hairColor", c.hairColor), ("sweater", c.Outerwear), ("ears", c.ears), ("head", c.head) })
                if (CreationRules.DressViolation(code, slot, item)) list.Add(slot);
            return list;
        }

        // ---------- ฟังเสียงหน้ากระจก ----------

        public static string ListenBlocker(GameState s)
            => RoomActs.Bad(s, RoomSubZone.ToiAir) ? "game.toi.why.nobody_stays" : RoomActs.Blocker(s, ListenEnergy, perTurn: "toi_listen");

        /// <summary>ได้เรื่องจริงเสมอ: ยืนยันข่าวที่เคยได้ยินก่อน ถ้าไม่มีจึงได้เรื่องใหม่</summary>
        public static RoomOutcome Listen(GameState s)
        {
            var o = new RoomOutcome { Tone = 0 };
            if (ListenBlocker(s) != null) return o;
            RoomActs.Pay(s, ListenEnergy, 0, DaySlot.None, "toi_listen");
            var r = CafeteriaSystem.ConfirmOne(s);
            if (r != null)
            {
                o.Text = Loc.Get(r.truth ? "game.toi.res.heard_true" : "game.toi.res.heard_false");
                o.Note = CafeteriaSystem.RumorText(s, r);
            }
            else
            {
                string fresh = CafeteriaSystem.GainRumor(s, sure: true);
                o.Text = Loc.Get(fresh != null ? "game.toi.res.heard_new" : "game.toi.res.heard_none");
                o.Note = fresh ?? "";
            }
            o.Ok = true;
            Slip(s, o);
            RoomActs.Finish(s, Place, "toi_listen");
            return o;
        }
    }
}
