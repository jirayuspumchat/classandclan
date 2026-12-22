using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ข้อสอบกลาง TCAS (A-Level) ที่เป็นข้อสอบจริง: ดึงข้อ MCQ จากคลังข้อสอบ ม.6 ของเกม
    /// 5 วิชาแกน วิชาที่ตรงกับสายที่ฝันมีจำนวนข้อมากกว่า แล้วส่งให้ห้องสอบ (ExamArena) ทำแบบมีเวลา
    /// </summary>
    public static class TcasExam
    {
        public static readonly string[] Core = { "thai", "math", "science", "social", "english" };
        public const int EmphasisCount = 5, NormalCount = 3;

        /// <summary>วิชาที่สายอาชีพนั้นเน้น (ออกข้อสอบมากกว่าและนับน้ำหนักมากกว่า)</summary>
        public static string[] Emphasis(string careerId)
        {
            switch (careerId)
            {
                case "doctor": case "scientist": return new[] { "science", "math" };
                case "engineer": return new[] { "math", "science" };
                case "programmer": return new[] { "math", "english" };
                case "lawyer": return new[] { "social", "thai" };
                case "teacher": return new[] { "thai", "social" };
                case "business": return new[] { "math", "social" };
                case "designer": return new[] { "english", "social" };
                case "musician": return new[] { "thai", "english" };
                case "athlete": return new[] { "science", "social" };
                default: return new[] { "thai", "math" };
            }
        }

        /// <summary>mock = สอบจำลองสั้นๆ (วิชาเน้น 3 ข้อ วิชาอื่น 2 ข้อ ชุดข้อสอบคนละชุดกับของจริง)</summary>
        public static StudyPlan.ExamSessionChallenge Build(GameState state, bool mock = false, int extraElim = 0, int bonusTokens = 0, int mockNo = 0)
        {
            var st = StudyPlan.Ensure(state);
            var f = FutureSystem.Ensure(state);
            var career = FutureSystem.MyCareer(state);
            var emph = Emphasis(career.Id);
            var bank = CurriculumQuestionBank.ForGrade(6);
            var session = new StudyPlan.ExamSessionChallenge
            {
                ExamKind = StudyPlan.ExamFinal,
                Term = 0,
                FocusTokens = Mathf.Clamp(2 + f.examBoost / 4 + bonusTokens, 2, 6),
            };

            foreach (string subj in Core)
            {
                int idx = Array.IndexOf(GameCatalog.Subjects, subj);
                if (idx < 0 || !bank.BySubject.TryGetValue(subj, out var all)) continue;
                var pool = all.Where(e => e.Kind == CurriculumQuestionBank.KindMcq).ToList();
                if (pool.Count == 0) continue;

                int count = mock ? (emph.Contains(subj) ? 3 : 2) : (emph.Contains(subj) ? EmphasisCount : NormalCount);
                var rng = new System.Random(unchecked(state.seed * 911 + idx * 131 + (mock ? 77 + mockNo * 13 : 5)));
                var order = pool.OrderBy(_ => rng.Next()).ToList();
                var used = new HashSet<string>();
                int freeElim = 0;
                if (st.understanding != null && idx < st.understanding.Length && st.understanding[idx] >= 85) freeElim++;
                if (st.aptitude != null && idx < st.aptitude.Length && st.aptitude[idx] >= 2) freeElim++;
                if (f.examBoost >= 6) freeElim++;
                freeElim = Mathf.Min(3, freeElim + extraElim);
                bool hint = st.understanding != null && idx < st.understanding.Length && st.understanding[idx] >= 80;

                int made = 0;
                foreach (var e in order)
                {
                    if (made >= count) break;
                    if (!used.Add(e.Prompt)) continue;
                    var unit = CurriculumCatalog.FindById(e.UnitId);
                    var ch = bank.BuildChallenge(e, 0, idx, unit?.LocalizedTitle ?? StudyPlan.SubjectName(subj), freeElim, hint, false, false, rng);
                    if (ch == null) continue;
                    session.Challenges.Add(ch);
                    made++;
                }
                session.SubjectQuestionCounts[idx] = made;
            }
            return session;
        }
    }
}
