using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;
using C = ClassAndClan.Creation.CreationCatalog;
using Q = ClassAndClan.Creation.PersonalityQuiz;
using R = ClassAndClan.Creation.CreationRules;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// ตัวตรวจแบบทดสอบ 16 บุคลิก (docs/personality-quiz.md) เมนู Class and Clan/Validate Personality Quiz
    /// ตรวจจำนวนข้อต่อด้าน การคิดคะแนน นิสัยที่ได้ และข้อความครบทุกภาษา
    /// Failures() ไม่ใช้ UnityEditor จึงรันนอก Unity ได้ด้วย
    /// </summary>
    public static class PersonalityQuizChecks
    {
        [MenuItem("Class and Clan/Validate Personality Quiz")]
        public static void Run()
        {
            var fails = Failures(Path.Combine(Application.dataPath, "Resources", "Localization"), out int passed);
            if (fails.Count == 0)
            {
                Debug.Log($"[PersonalityQuiz] PASS {passed} checks");
                return;
            }
            foreach (var f in fails) Debug.LogError("[PersonalityQuiz] " + f);
            throw new InvalidOperationException($"[PersonalityQuiz] {fails.Count} failed, {passed} passed");
        }

        public static List<string> Failures(string localizationDir, out int passed)
        {
            var fails = new List<string>();
            int ok = 0;
            void Check(bool cond, string what)
            {
                if (cond) ok++;
                else fails.Add(what);
            }

            // ---------- จำนวนข้อ ----------
            Check(Q.AgreeLetter.Length == Q.Count, "question count is " + Q.AgreeLetter.Length);
            Check(Q.Pages * Q.PerPage == Q.Count, "pages do not cover every question");
            var expected = new Dictionary<char, int> { ['E'] = 7, ['I'] = 6, ['S'] = 7, ['N'] = 6, ['T'] = 6, ['F'] = 6, ['J'] = 6, ['P'] = 6 };
            foreach (var kv in expected)
                Check(Q.AgreeLetter.Count(l => l == kv.Key) == kv.Value, $"letter {kv.Key} has {Q.AgreeLetter.Count(l => l == kv.Key)} questions");
            for (int i = 1; i < Q.Count; i++)
                Check(Axis(Q.AgreeLetter[i]) != Axis(Q.AgreeLetter[i - 1]), $"questions {i} and {i + 1} measure the same side");
            foreach (char l in "EISNTFJP")
            {
                Check(C.AllTraits.Contains(Q.BaseTrait[l]), "unknown base trait " + Q.BaseTrait[l]);
                Check(C.AllTraits.Contains(Q.StrongTrait[l]), "unknown strong trait " + Q.StrongTrait[l]);
            }

            // ---------- คำตอบสุดขั้วของทุกไทป์ ได้ไทป์นั้น เข้ม 100% และนิสัยชุดเดียวกับวงล้อ ----------
            foreach (string type in C.Mbti)
            {
                var answers = Enumerable.Range(0, Q.Count).Select(i => type.IndexOf(Q.AgreeLetter[i]) >= 0 ? 4 : 0).ToArray();
                var r = Q.Score(answers, "ESTJ");
                Check(r.type == type, $"extreme answers for {type} gave {r.type}");
                Check(r.axes.All(a => a.WinnerPercent == 100), $"{type} extreme answers not 100%");
                Check(new HashSet<string>(r.traits).SetEquals(R.GuidanceTraits("mbti", type)), $"{type} quiz traits differ from wheel traits");
                var c = CharacterData.CreateDefault();
                c.traits.Add("lazy");
                c.zodiacGuide = "aries";
                R.ApplyQuiz(c, r);
                Check(c.mbti == type && c.zodiacGuide == "" && c.blood == "", $"{type} quiz did not become the only guide");
                Check(c.traits.SequenceEqual(r.traits), $"{type} applied traits differ from result");
                Check(c.traits.Count >= C.MinTraits && c.traits.Count <= C.MaxTraits, $"{type} trait count {c.traits.Count}");
                Check(c.traits.All(t => R.OppositeOf(t, c.traits) == null), $"{type} has conflicting traits");
            }

            // ---------- ตอบเฉยๆ ทุกข้อ: เสมอทุกด้าน ใช้ไทป์ของวงล้อ ได้นิสัยพื้นฐาน 4 ข้อ ----------
            var neutral = Enumerable.Repeat(2, Q.Count).ToArray();
            var tie = Q.Score(neutral, "ENTP");
            Check(tie.type == "ENTP", "tie did not follow the wheel type: " + tie.type);
            Check(tie.axes.All(a => a.leftPercent == 50), "neutral answers not 50%");
            Check(tie.traits.SequenceEqual(new[] { "sociable", "curious", "fair", "pragmatic" }), "neutral traits: " + string.Join(",", tie.traits));

            // ---------- เห็นด้วยมากทุกข้อ ไม่ได้เอียงสุดทางเดียว (มีข้อกลับด้านพอๆ กัน) ----------
            var allAgree = Q.Score(Enumerable.Repeat(4, Q.Count).ToArray(), "INFP");
            Check(allAgree.axes.All(a => a.WinnerPercent <= 55), "agreeing with everything skews an axis");

            // ---------- เส้น 65%: ด้าน T/F 12 ข้อ คะแนนเต็ม 24 ----------
            Check(StrongAt(sum: 8) && !StrongAt(sum: 6), "65% threshold misplaced");

            // ---------- ตอบไม่ครบส่งไม่ได้ ----------
            var partial = Enumerable.Repeat(2, Q.Count).ToArray();
            partial[17] = Q.Unanswered;
            bool threw = false;
            try { Q.Score(partial, "INFP"); }
            catch (ArgumentException) { threw = true; }
            Check(threw, "score accepted unanswered questions");
            Check(!Q.PageDone(partial, 3) && Q.PageDone(partial, 2) && Q.FirstOpenPage(partial) == 3, "page completeness wrong");
            Check(Q.AnsweredCount(partial) == Q.Count - 1, "answered count wrong");

            // ---------- ข้อความครบทุกภาษา ----------
            var keys = new List<string> { "cc.pq.title", "cc.pq.start", "cc.pq.start.sub", "cc.pq.resume", "cc.pq.answered",
                "cc.pq.page", "cc.pq.no", "cc.pq.disagree", "cc.pq.agree", "cc.pq.next", "cc.pq.submit", "cc.pq.retake" };
            keys.AddRange(Enumerable.Range(0, Q.Count).Select(Q.QuestionKey));
            foreach (string file in Directory.GetFiles(localizationDir, "creation.json", SearchOption.AllDirectories))
            {
                var table = FlatJson.Parse(File.ReadAllText(file));
                foreach (string k in keys)
                    Check(table.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v), $"missing {k} in {file}");
                foreach (string k in keys.Where(k => k.StartsWith("cc.pq.") && table.ContainsKey(k)))
                    Check(!table[k].Contains("·"), $"middle dot in {k} of {file}");
            }

            passed = ok;
            return fails;
        }

        static int Axis(char letter) => Array.FindIndex(Q.Axes, a => a.IndexOf(letter) >= 0);

        /// <summary>ให้ด้าน T/F ได้ผลรวม sum (เอียง T) ด้านอื่นเฉยๆ แล้วดูว่า T ได้นิสัยเพิ่มหรือไม่</summary>
        static bool StrongAt(int sum)
        {
            var answers = Enumerable.Repeat(2, Q.Count).ToArray();
            int left = sum;
            for (int i = 0; i < Q.Count && left > 0; i++)
            {
                if (Q.AgreeLetter[i] != 'T') continue;
                int step = Math.Min(2, left);
                answers[i] = 2 + step;
                left -= step;
            }
            var r = Q.Score(answers, "INFP");
            return r.traits.Contains(Q.StrongTrait['T']);
        }
    }
}
