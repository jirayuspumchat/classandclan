using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>
    /// คลังข้อสอบวัดระดับ (Resources/Data/placement_th.txt) วิชาละ 20 ชุด ชุดละ 3 ข้อ
    /// รูปแบบไฟล์: "@วิชา" ขึ้นวิชาใหม่ · "# เลขชุด" ขึ้นชุดใหม่ · ข้อละบรรทัด "คำถาม|คำตอบที่ถูก|ผิด|ผิด|ผิด"
    /// บรรทัดว่างและบรรทัดที่ขึ้นต้นด้วย "//" ข้ามไป · ตัวเลือกสลับที่ทุกครั้งที่สุ่มชุด
    /// </summary>
    public sealed class QuestionBank
    {
        public sealed class Question
        {
            public string Text;
            public string[] Choices;   // ในไฟล์ตัวแรกคือคำตอบที่ถูก
        }

        public sealed class Set
        {
            public int Number;
            public List<Question> Questions = new List<Question>();
        }

        /// <summary>ข้อที่พร้อมให้ทำ: ตัวเลือกสลับแล้ว รู้ว่าตัวไหนถูก</summary>
        public sealed class Item
        {
            public string Subject;
            public int Set;
            public string Text;
            public string[] Choices;
            public int Answer;
        }

        public readonly Dictionary<string, List<Set>> Subjects = new Dictionary<string, List<Set>>();

        public static QuestionBank Parse(string text)
        {
            var bank = new QuestionBank();
            List<Set> sets = null;
            Set set = null;
            int lineNo = 0;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                lineNo++;
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                if (line[0] == '@')
                {
                    sets = new List<Set>();
                    bank.Subjects[line.Substring(1).Trim()] = sets;
                    set = null;
                }
                else if (line[0] == '#')
                {
                    if (sets == null) throw new FormatException($"line {lineNo}: set before subject");
                    set = new Set { Number = int.Parse(line.Substring(1).Trim()) };
                    sets.Add(set);
                }
                else
                {
                    if (set == null) throw new FormatException($"line {lineNo}: question before set");
                    var parts = line.Split('|').Select(p => p.Trim()).ToArray();
                    if (parts.Length != 5) throw new FormatException($"line {lineNo}: expected 5 parts, got {parts.Length}");
                    set.Questions.Add(new Question { Text = parts[0].Replace("\\n", "\n"), Choices = parts.Skip(1).ToArray() });
                }
            }
            return bank;
        }

        /// <summary>
        /// สุ่มชุดของแต่ละวิชาแยกกัน (เลขชุดของแต่ละวิชาไม่ผูกกัน) เลี่ยงชุดที่เคยได้ไปแล้ว
        /// ใช้ครบทุกชุดของวิชาไหนแล้ว เริ่มนับวิชานั้นใหม่ · used ถูกแก้ให้รวมชุดที่เพิ่งได้
        /// </summary>
        public List<Item> Draw(IEnumerable<string> subjects, Dictionary<string, HashSet<int>> used, Random rng)
        {
            var items = new List<Item>();
            foreach (string subject in subjects)
            {
                if (!Subjects.TryGetValue(subject, out var sets) || sets.Count == 0) continue;
                if (!used.TryGetValue(subject, out var seen)) used[subject] = seen = new HashSet<int>();
                var pickedTexts = new HashSet<string>();
                int picked = 0, attempts = 0, maxAttempts = sets.Count * 2 + 10;
                while (picked < GameCatalog.QuizPerSubject && attempts++ < maxAttempts)
                {
                    var fresh = sets.Where(s => !seen.Contains(s.Number) && s.Questions.Any(q => !pickedTexts.Contains(q.Text))).ToList();
                    if (fresh.Count == 0)
                    {
                        fresh = sets.Where(s => s.Questions.Any(q => !pickedTexts.Contains(q.Text))).ToList();
                        if (fresh.Count > 0) seen.Clear();
                        else fresh = sets;
                    }
                    var set = fresh[rng.Next(fresh.Count)];
                    seen.Add(set.Number);
                    foreach (var q in set.Questions)
                    {
                        if (pickedTexts.Contains(q.Text) && attempts < sets.Count) continue;
                        pickedTexts.Add(q.Text);
                        var order = Enumerable.Range(0, q.Choices.Length).OrderBy(_ => rng.Next()).ToArray();
                        items.Add(new Item
                        {
                            Subject = subject, Set = set.Number, Text = q.Text,
                            Choices = order.Select(i => q.Choices[i]).ToArray(),
                            Answer = Array.IndexOf(order, 0),
                        });
                        picked++;
                        if (picked >= GameCatalog.QuizPerSubject) break;
                    }
                }
            }
            return items;
        }

        /// <summary>เลขชุดที่เคยได้ เก็บเป็นข้อความ "thai:3,7;math:1" (PlayerPrefs)</summary>
        public static Dictionary<string, HashSet<int>> ParseUsed(string text)
        {
            var used = new Dictionary<string, HashSet<int>>();
            if (string.IsNullOrEmpty(text)) return used;
            foreach (string part in text.Split(';'))
            {
                int colon = part.IndexOf(':');
                if (colon <= 0) continue;
                var set = new HashSet<int>();
                foreach (string n in part.Substring(colon + 1).Split(','))
                    if (int.TryParse(n, out int v)) set.Add(v);
                used[part.Substring(0, colon)] = set;
            }
            return used;
        }

        public static string FormatUsed(Dictionary<string, HashSet<int>> used) =>
            string.Join(";", used.Select(kv => kv.Key + ":" + string.Join(",", kv.Value.OrderBy(v => v))));
    }
}
