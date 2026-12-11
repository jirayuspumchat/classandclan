using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClassAndClan.Localization;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// คลังโจทย์การบ้านและข้อสอบรายชั้นปี ม.1–ม.6 ผูกตรงตามหน่วยการเรียนรู้ใน docs/curriculum/m1–m6.md
    /// รองรับ 3 รูปแบบ:
    /// - M  : ปรนัย 4 ตัวเลือก (M|unitId|subject|term|fromW|toW|question|correct|w1|w2|w3)
    /// - TF : ใช่ / ไม่ใช่ (TF|unitId|subject|term|fromW|toW|statement|T_or_F|explanation)
    /// - S  : ตัวเลือกตัดสินใจเชิงสถานการณ์ 3 แนวทาง (S|unitId|subject|term|fromW|toW|prompt|opt0|pts0|eff0|opt1|pts1|eff1|opt2|pts2|eff2)
    /// </summary>
    public sealed class CurriculumQuestionBank
    {
        public const string KindMcq = "M";
        public const string KindTrueFalse = "TF";
        public const string KindDecision = "S";

        public sealed class Entry
        {
            public string Kind;        // M · TF · S
            public string UnitId;
            public string Subject;
            public int Term;           // 1 or 2
            public int FromWeek;
            public int ToWeek;
            public string Prompt;
            // สำหรับ M: 4 ตัวเลือก (index 0 คือคำตอบถูกก่อนสลับ)
            // สำหรับ TF: [0] ใช่, [1] ไม่ใช่ และ TrueIsCorrect บอกคำตอบถูก
            // สำหรับ S: 3 ทางเลือก พร้อม DecisionScores (1..6) และ DecisionEffects (เช่น "rep_class+2", "energy_save", "teacher+2", "skill_speech+1")
            public string[] Options;
            public bool TrueIsCorrect;
            public string Explanation;
            public int[] DecisionScores;
            public string[] DecisionEffects;
        }

        public sealed class ActiveChallenge
        {
            public string Kind;        // M · TF · S
            public int TaskId;
            public int SubjectIndex;
            public string SubjectId;
            public string UnitId;
            public string UnitTitle;
            public string Prompt;
            public string[] Choices;
            public int AnswerIndex;    // สำหรับ M และ TF (-1 สำหรับ S)
            public bool[] Eliminated;
            public int EliminatedCount;
            public string HintText;    // สำหรับ TF เมื่อ Mastery สูง / ติวแล้ว
            public string Explanation;
            public int[] DecisionScores;
            public string[] DecisionEffects;
            public bool FromTeacherHint;
            public bool FromPreStudy;
            public bool FromClassGuide; // เคยตั้งใจเรียนหน่วยนี้ในคาบแล้ว (แสดงแถบช่วยจำ)
        }

        public readonly Dictionary<string, List<Entry>> BySubject = new Dictionary<string, List<Entry>>();
        static readonly Dictionary<int, CurriculumQuestionBank> _cache = new Dictionary<int, CurriculumQuestionBank>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => _cache.Clear();

        public static void RegisterForGrade(int grade, CurriculumQuestionBank bank)
        {
            int g = Math.Max(1, Math.Min(6, grade));
            if (bank != null) _cache[g] = bank;
        }

        public static CurriculumQuestionBank ForGrade(int grade)
        {
            int g = Math.Max(1, Math.Min(6, grade));
            if (_cache.TryGetValue(g, out var cached)) return cached;
            var asset = Resources.Load<TextAsset>("Data/Curriculum/questions_m" + g);
            var bank = Parse(asset != null ? asset.text : "");
            _cache[g] = bank;
            return bank;
        }

        public static CurriculumQuestionBank Parse(string text)
        {
            var bank = new CurriculumQuestionBank();
            if (string.IsNullOrEmpty(text)) return bank;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var p = line.Split('|');
                if (p.Length < 8) continue;
                string kind = p[0].Trim();
                string unitId = p[1].Trim();
                string subj = p[2].Trim();
                int term = ParseInt(p[3], 1);
                int fromW = ParseInt(p[4], 1);
                int toW = ParseInt(p[5], 20);
                string prompt = p[6].Trim().Replace("\\n", "\n");

                Entry entry = null;
                if (kind == KindMcq && p.Length >= 11)
                {
                    entry = new Entry
                    {
                        Kind = KindMcq,
                        UnitId = unitId,
                        Subject = subj,
                        Term = term,
                        FromWeek = fromW,
                        ToWeek = toW,
                        Prompt = prompt,
                        Options = new[] { p[7].Trim(), p[8].Trim(), p[9].Trim(), p[10].Trim() },
                        Explanation = p.Length > 11 ? p[11].Trim() : "",
                    };
                }
                else if (kind == KindTrueFalse && p.Length >= 8)
                {
                    bool isTrue = p[7].Trim().Equals("T", StringComparison.OrdinalIgnoreCase) ||
                                  p[7].Trim().Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                  p[7].Trim() == "1";
                    entry = new Entry
                    {
                        Kind = KindTrueFalse,
                        UnitId = unitId,
                        Subject = subj,
                        Term = term,
                        FromWeek = fromW,
                        ToWeek = toW,
                        Prompt = prompt,
                        TrueIsCorrect = isTrue,
                        Explanation = p.Length > 8 ? p[8].Trim() : "",
                    };
                }
                else if (kind == KindDecision && p.Length >= 16)
                {
                    entry = new Entry
                    {
                        Kind = KindDecision,
                        UnitId = unitId,
                        Subject = subj,
                        Term = term,
                        FromWeek = fromW,
                        ToWeek = toW,
                        Prompt = prompt,
                        Options = new[] { p[7].Trim(), p[10].Trim(), p[13].Trim() },
                        DecisionScores = new[] { ParseInt(p[8], 6), ParseInt(p[11], 5), ParseInt(p[14], 3) },
                        DecisionEffects = new[] { p[9].Trim(), p[12].Trim(), p[15].Trim() },
                    };
                }

                if (entry == null) continue;
                if (!bank.BySubject.TryGetValue(subj, out var list))
                {
                    list = new List<Entry>();
                    bank.BySubject[subj] = list;
                }
                list.Add(entry);
            }
            return bank;
        }

        public List<Entry> PoolFor(string subjectId, int term, int minWeek, int maxWeek, string kindFilter = null, string preferUnitId = null)
        {
            if (!BySubject.TryGetValue(subjectId, out var all) || all.Count == 0)
                return new List<Entry>();

            IEnumerable<Entry> q = all;
            if (!string.IsNullOrEmpty(kindFilter))
                q = q.Where(e => e.Kind == kindFilter);

            var filtered = q.ToList();
            if (filtered.Count == 0) filtered = all;

            // 1) พยายามดึงให้ตรงหน่วยเรียนเป๊ะก่อน
            if (!string.IsNullOrEmpty(preferUnitId))
            {
                var exactUnit = filtered.Where(e => e.UnitId == preferUnitId).ToList();
                if (exactUnit.Count > 0) return exactUnit;
            }

            // 2) ดึงตามเทอมและช่วงสัปดาห์ที่ซ้อนทับ
            var inRange = filtered.Where(e => e.Term == term && e.FromWeek <= maxWeek && e.ToWeek >= minWeek).ToList();
            if (inRange.Count > 0) return inRange;

            // 3) ดึงในเทอมเดียวกัน
            var inTerm = filtered.Where(e => e.Term == term).ToList();
            if (inTerm.Count > 0) return inTerm;

            return filtered;
        }

        public ActiveChallenge BuildChallenge(
            Entry entry,
            int taskId,
            int subjectIndex,
            string unitTitle,
            int elimTarget,
            bool showTfHint,
            bool fromTeacherHint,
            bool fromPreStudy,
            System.Random rng)
        {
            if (entry == null) return null;
            string subjId = GameCatalog.Subjects[Math.Max(0, Math.Min(GameCatalog.Subjects.Length - 1, subjectIndex))];

            if (entry.Kind == KindTrueFalse)
            {
                string yesTxt = Loc.Get("game.study.quiz.tf_yes");
                string noTxt = Loc.Get("game.study.quiz.tf_no");
                if (string.IsNullOrEmpty(yesTxt) || yesTxt == "game.study.quiz.tf_yes") yesTxt = "ใช่ / ถูกต้อง";
                if (string.IsNullOrEmpty(noTxt) || noTxt == "game.study.quiz.tf_no") noTxt = "ไม่ใช่ / ไม่ถูกต้อง";
                return new ActiveChallenge
                {
                    Kind = KindTrueFalse,
                    TaskId = taskId,
                    SubjectIndex = subjectIndex,
                    SubjectId = subjId,
                    UnitId = entry.UnitId,
                    UnitTitle = unitTitle,
                    Prompt = entry.Prompt,
                    Choices = new[] { yesTxt, noTxt },
                    AnswerIndex = entry.TrueIsCorrect ? 0 : 1,
                    Eliminated = new bool[2],
                    EliminatedCount = 0,
                    HintText = showTfHint ? entry.Explanation : "",
                    Explanation = entry.Explanation,
                    FromTeacherHint = fromTeacherHint,
                    FromPreStudy = fromPreStudy,
                };
            }

            if (entry.Kind == KindDecision)
            {
                var order = Enumerable.Range(0, entry.Options.Length).OrderBy(_ => rng.Next()).ToArray();
                return new ActiveChallenge
                {
                    Kind = KindDecision,
                    TaskId = taskId,
                    SubjectIndex = subjectIndex,
                    SubjectId = subjId,
                    UnitId = entry.UnitId,
                    UnitTitle = unitTitle,
                    Prompt = entry.Prompt,
                    Choices = order.Select(i => entry.Options[i]).ToArray(),
                    AnswerIndex = -1,
                    Eliminated = new bool[entry.Options.Length],
                    EliminatedCount = 0,
                    DecisionScores = order.Select(i => entry.DecisionScores[i]).ToArray(),
                    DecisionEffects = order.Select(i => entry.DecisionEffects[i]).ToArray(),
                    FromTeacherHint = fromTeacherHint,
                    FromPreStudy = fromPreStudy,
                };
            }

            // ปรนัย 4 ตัวเลือก (M)
            var mcqOrder = Enumerable.Range(0, entry.Options.Length).OrderBy(_ => rng.Next()).ToArray();
            int ans = Array.IndexOf(mcqOrder, 0);
            var elim = new bool[entry.Options.Length];
            int takeElim = Math.Max(0, Math.Min(2, elimTarget));
            var wrongIndices = Enumerable.Range(0, entry.Options.Length)
                .Where(i => i != ans)
                .OrderBy(_ => rng.Next())
                .Take(takeElim)
                .ToArray();
            foreach (int wi in wrongIndices) elim[wi] = true;

            return new ActiveChallenge
            {
                Kind = KindMcq,
                TaskId = taskId,
                SubjectIndex = subjectIndex,
                SubjectId = subjId,
                UnitId = entry.UnitId,
                UnitTitle = unitTitle,
                Prompt = entry.Prompt,
                Choices = mcqOrder.Select(i => entry.Options[i]).ToArray(),
                AnswerIndex = ans,
                Eliminated = elim,
                EliminatedCount = wrongIndices.Length,
                Explanation = entry.Explanation,
                FromTeacherHint = fromTeacherHint,
                FromPreStudy = fromPreStudy,
            };
        }

        static int ParseInt(string s, int fallback) =>
            int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
    }
}
