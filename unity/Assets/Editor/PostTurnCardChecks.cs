using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    /// <summary>ตรวจการ์ดหลังข้ามเทิร์น: ไม่จำกัดจำนวน แต่ห้ามซ้ำโดยไม่มีเหตุผล (SocialSystem.TryQueueEvent)</summary>
    public static class PostTurnCardChecks
    {
        [MenuItem("Class and Clan/Validate Post Turn Cards")]
        public static void Run()
        {
            var failures = Failures(out int passed);
            foreach (var f in failures) Debug.LogError("[PostTurnCardChecks] " + f);
            Debug.Log($"[PostTurnCardChecks] passed {passed}, failed {failures.Count}");
        }

        static GameState NewWorld(int seed)
        {
            var c = CharacterData.CreateDefault();
            c.firstName = "ภูมิ"; c.lastName = "ศรีสวัสดิ์"; c.nickname = "ภูมิ";
            c.groupPoints = new int[CreationCatalog.Groups.Length];
            c.groupPoints[0] = 5;
            c.school = School.SchoolSettings.CreateDefault();
            var state = WorldGenerator.Generate(c, seed);
            WorldGenerator.Place(state, 5);
            StudyPlan.Ensure(state);
            SocialSystem.Ensure(state);
            return state;
        }

        static List<Student> Befriend(GameState state, int count)
        {
            var mates = state.world.students.Where(x => x.room == state.world.playerRoom && x.id != state.player.studentId).Take(count).ToList();
            foreach (var s in mates)
            {
                var rel = PeopleSystem.FindOrCreateStudentRelation(state, s);
                rel.known = true; rel.close = 60; rel.trust = 55; rel.lastTalkTurn = state.clock.Turn;
            }
            return mates;
        }

        static void Clear(GameState state)
        {
            state.social.pendingEvent.active = false;
            state.social.eventQueue.Clear();
            state.romance?.pending.Clear();
        }

        /// <summary>เปิดการ์ดทุกใบตามลำดับที่ผู้เล่นเจอ แล้วคืนรายการ</summary>
        static List<PendingSocialEvent> Drain(GameState state)
        {
            var shown = new List<PendingSocialEvent>();
            while (SocialSystem.HasPendingEvent(state) && shown.Count < 200)
            {
                shown.Add(state.social.pendingEvent);
                state.social.pendingEvent.active = false;
            }
            return shown;
        }

        public static List<string> Failures(out int passed)
        {
            var failures = new List<string>();
            int count = 0;
            void Check(bool ok, string msg) { count++; if (!ok) failures.Add(msg); }

            // 1. หลายเรื่องที่มีเหตุพร้อมกันเข้าคิวได้ทุกเรื่อง และเจ้าหนี้สองคนทวงได้ทั้งคู่
            var state = NewWorld(5101);
            state.clock.week = 6;
            var mates = Befriend(state, 6);
            int turn = state.clock.Turn;
            state.player.study = 30; state.player.happiness = 20;
            for (int i = 0; i < 2; i++)
                state.social.loans.Add(new LoanRecord { id = 900 + i, lenderId = mates[i].id, amount = 40, dueTurn = turn - 1 });
            PeopleSystem.FindStudentRelation(state, mates[2].id).memories.Add(new SocialMemory { kind = "mention", sentiment = -40, turn = turn - 1 });
            SocialSystem.RollPostTurnEvents(state, new System.Random(3));
            var cards = Drain(state);
            var ids = cards.Select(e => e.eventId).ToList();
            Check(ids.Count(x => x == "react_debt_confront") == 2, "both overdue lenders come in the same turn");
            Check(ids.Contains("react_gossip_confront") && ids.Contains("react_teacher_warning") && ids.Contains("react_burnout_checkin"),
                "every story with a real cause appears in the same turn: " + string.Join(", ", ids));
            Check(cards.Count >= 5, "no cap on cards per turn");
            Check(!ids.Contains("react_parent_pressure"), "home reacts to the same grades on a later turn, not beside the teacher");

            // 2. สุ่มใหม่ทันที เรื่องที่เพิ่งเกิดไม่กลับมา แต่ที่บ้านที่รออยู่มาได้แล้ว
            SocialSystem.RollPostTurnEvents(state, new System.Random(4));
            var again = Drain(state).Select(e => e.eventId).ToList();
            Check(!again.Intersect(ids).Any(), "a story that just happened does not repeat: " + string.Join(", ", again.Intersect(ids)));
            Check(again.Contains("react_parent_pressure"), "the waiting home talk arrives on the next roll");

            // 3. เหตุหมดไประหว่างตอบใบก่อนหน้า การ์ดใบนั้นไม่ขึ้น
            Clear(state); state.social.eventCooldowns.Clear();
            SocialSystem.RollPostTurnEvents(state, new System.Random(3));
            foreach (var loan in state.social.loans) loan.repaid = true;
            Check(Drain(state).All(e => e.eventId != "react_debt_confront"), "a repaid loan is not collected again");

            // 4. เล่นยาว: คนละใบต่อเทิร์น เรื่องละใบต่อเทิร์น และมีเทิร์นที่ได้เกิน 2 ใบ
            foreach (int seed in new[] { 5102, 5103 })
            {
                var g = NewWorld(seed);
                Befriend(g, 8);
                var rng = new System.Random(seed);
                int most = 0, health = Array.IndexOf(GameCatalog.Subjects, "health");
                var lastSeen = new Dictionary<string, int>();
                for (int t = 0; t < 45 && !g.player.ended; t++)
                {
                    TurnEngine.Advance(g);
                    int now = g.clock.Turn;
                    var people = new List<int>();
                    if (g.romance != null)
                    {
                        people.AddRange(g.romance.pending.Where(x => x.turn == now).Select(x => x.studentId));
                        g.romance.pending.Clear();
                    }
                    people.AddRange(g.social.pendingInvites.Select(v => v.studentId));
                    int invites = g.social.pendingInvites.Count;
                    g.social.pendingInvites.Clear();
                    var shown = new List<string>();
                    while (SocialSystem.HasPendingEvent(g))
                    {
                        var ev = g.social.pendingEvent;
                        var def = SocialCatalog.FindEvent(ev.eventId);
                        if (def.NeedsFriend) people.Add(ev.primaryStudentId);
                        shown.Add(ev.eventId);
                        if (ev.eventId == "sol_forgot_pe_kit") Check(StudyPlan.HasClassOnDay(health, g.clock.day), "forgotten PE kit only on a PE day");
                        if (ev.eventId == "sol_classroom_duty") Check(!ClassDutySystem.IsToday(g), "generic duty story stays off the player's duty day");
                        if (def.Layer == "daily" && DailyStoryCatalog.Find(ev.eventId) == null) // เรื่องจากไฟล์ข้อมูลมีระยะพักของตัวเอง ตรวจใน DailyStoryChecks
                        {
                            string key = ev.eventId + "@" + ev.primaryStudentId;
                            Check(!lastSeen.TryGetValue(ev.eventId, out int e0) || now - e0 >= GameCatalog.DailyEventRestTurns, "daily story rests before returning: " + ev.eventId);
                            Check(!lastSeen.TryGetValue(key, out int p0) || now - p0 >= def.CooldownTurns * 2, "same friend does not repeat the same daily story: " + key);
                            lastSeen[ev.eventId] = now; lastSeen[key] = now;
                        }
                        SocialSystem.ResolvePostTurnEvent(g, def.Choices[rng.Next(def.Choices.Length)], 50);
                    }
                    Check(people.Distinct().Count() == people.Count, $"seed {seed} turn {now}: one card per person per turn");
                    Check(shown.Where(x => x != "react_debt_confront" && x != "react_gossip_confront").GroupBy(x => x).All(x => x.Count() == 1),
                        $"seed {seed} turn {now}: no duplicate story in one turn");
                    most = Math.Max(most, shown.Count + invites);
                }
                Check(most > 2, "some turns bring more than two cards (most " + most + ")");
            }

            passed = count - failures.Count;
            return failures;
        }
    }
}
