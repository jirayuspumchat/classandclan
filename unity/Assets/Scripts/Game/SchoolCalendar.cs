using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>ปฏิทินของเทอมปัจจุบัน รวมสอบ เลือกตั้งสภานักเรียน และงานโรงเรียน (ใช้บนสุดของแท็บการเรียน)</summary>
    public static class SchoolCalendar
    {
        public sealed class Item
        {
            public int Week;           // สัปดาห์ในเทอม 1-20
            public int Day;            // 0 จันทร์ · 1 พุธ · 2 ศุกร์
            public string Id, Emoji, LabelKey;
            public int Date;           // วันนับจากสัปดาห์ 1
            public int DaysLeft;       // < 0 ผ่านแล้ว · 0 วันนี้
            public bool NextTerm;      // เป็นรายการของเทอมหน้า แสดงล่วงหน้า (Week นับในเทอมหน้า)
        }

        public static int TermOf(int week) => ((week - 1) / GameCatalog.TermWeeks) + 1;
        public static int WeekInTerm(int week) => ((week - 1) % GameCatalog.TermWeeks) + 1;

        public static List<Item> TermItems(GameState state)
        {
            int week = state.clock.week;
            int term = TermOf(week);
            int termInYear = ((term - 1) % 2) + 1;
            int baseWeek = (term - 1) * GameCatalog.TermWeeks;
            int now = state.clock.Date;
            var list = new List<Item>();

            void Add(int w, int d, string id, string emoji, string key, bool nextTerm = false)
            {
                int date = GameClock.DateOf(baseWeek + w + (nextTerm ? GameCatalog.TermWeeks : 0), d);
                list.Add(new Item { Week = w, Day = d, Id = id, Emoji = emoji, LabelKey = key, Date = date, DaysLeft = date - now, NextTerm = nextTerm });
            }

            Add(1, 0, "term_open", "🔔", "game.cal.item.term_open");
            if (termInYear == 1)
            {
                Add(2, 0, "party_open", "📣", "game.cal.item.party_open");
                Add(5, 1, "wai_khru", "🙏", "game.cal.item.wai_khru");
                Add(StudentCouncilSystem.RegisterDeadlineWeek, 2, "party_deadline", "⏰", "game.cal.item.party_deadline");
                Add(StudentCouncilSystem.ElectionWeek, StudentCouncilSystem.ElectionDay, "election", "🗳️", "game.cal.item.election");
                Add(StudentCouncilSystem.CouncilOpenWeek, 0, "council_open", "🏛️", "game.cal.item.council_open");
                Add(StudentCouncilSystem.SessionWeek("budget"), StudentCouncilSystem.SessionDay, "council_budget", "🗳️", "game.council.sess.budget.title");
            }
            else
            {
                Add(StudentCouncilSystem.SessionWeek("review"), StudentCouncilSystem.SessionDay, "council_review", "🏛️", "game.council.sess.review.title");
            }
            Add(GameCatalog.MidtermWeekInTerm, 0, "midterm", "📝", "game.milestone.midterm");
            foreach (var st in SchoolEventSystem.Stages)
                if (st.TermInYear == termInYear)
                    Add(st.Week, st.Day, "sev_" + st.Id, st.Emoji, "game.sev.title." + st.Id);
            int termYear = (term - 1) / 2;
            // ด่านเส้นทางอนาคตของเทอมนี้ (ผ่านแล้วก็ยังแสดง เป็นสถานะ "ผ่านแล้ว") ยกเว้นด่านที่จะถูกข้ามเพราะไม่เกี่ยวกับผู้เล่น
            foreach (var fs in FutureSystem.Stages)
                if (fs.Year == termYear && fs.Term == termInYear && !FutureSystem.WillSkip(state, fs))
                    Add(fs.Week, fs.Day, "fut_" + fs.Id, fs.Emoji, "game.fut.stage." + fs.Id);
            // ม.6 เทอม 1: ให้เห็นวันสอบกลาง TCAS และวันสมัครรอบ Admission ของเทอม 2 ล่วงหน้า
            if (termYear == 5 && termInYear == 1)
                foreach (var fs in FutureSystem.Stages)
                    if (fs.Year == 5 && fs.Term == 2 && (fs.Id == "exam" || fs.Id == "tcas3") && !FutureSystem.WillSkip(state, fs))
                        Add(fs.Week, fs.Day, "fut_" + fs.Id, fs.Emoji, "game.fut.stage." + fs.Id, true);
            Add(TurnEngine.FinalWeekInTerm(baseWeek + 1), 2, "final_exam", "📚", "game.milestone.final_exam");

            return list.OrderBy(i => i.Date).ToList();
        }
    }
}
