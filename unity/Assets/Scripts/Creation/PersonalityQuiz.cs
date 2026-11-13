using System;
using System.Collections.Generic;
using System.Linq;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// แบบทดสอบ 16 บุคลิก 50 ข้อ (docs/personality-quiz.md) · คิดไทป์ ความเข้มแต่ละด้าน และนิสัยที่ได้
    /// คำถามอยู่ในไฟล์ภาษา คีย์ cc.pq.q01 ถึง cc.pq.q50 · ไม่มีโค้ด Unity จึงทดสอบนอก Unity ได้
    /// </summary>
    public static class PersonalityQuiz
    {
        public const int Count = 50;
        public const int PerPage = 5;
        public const int Pages = Count / PerPage;
        public const int Levels = 5;            // ไม่เห็นด้วยมาก 0 · ไม่ค่อยเห็นด้วย 1 · เฉยๆ 2 · ค่อนข้างเห็นด้วย 3 · เห็นด้วยมาก 4
        public const int Unanswered = -1;
        public const int StrongPercent = 65;    // ด้านที่เข้มตั้งแต่เท่านี้ได้นิสัยเพิ่มอีกข้อ (ส่วนที่ 6 ของเอกสาร)

        /// <summary>คู่ตัวอักษรของ 4 ด้าน ตัวแรกคือฝั่งซ้ายของแถบความเข้ม</summary>
        public static readonly string[] Axes = { "EI", "SN", "TF", "JP" };

        /// <summary>
        /// ตอบเห็นด้วยแล้วเอียงไปตัวอักษรไหน เรียงตามลำดับที่ผู้เล่นเห็น
        /// สลับด้านทีละข้อ E S T J I N F P วนไป 6 รอบ แล้วจบด้วย E S (E/I กับ S/N ด้านละ 13 ข้อ T/F กับ J/P ด้านละ 12 ข้อ)
        /// </summary>
        public static readonly char[] AgreeLetter =
            string.Concat(Enumerable.Repeat("ESTJINFP", 6)).Concat("ES").ToArray();

        /// <summary>นิสัยที่ตัวอักษรนั้นให้เสมอ</summary>
        public static readonly Dictionary<char, string> BaseTrait = new Dictionary<char, string>
        {
            ['E'] = "sociable", ['I'] = "quiet", ['N'] = "curious", ['S'] = "observant",
            ['T'] = "fair", ['F'] = "kind", ['J'] = "planner", ['P'] = "pragmatic",
        };

        /// <summary>นิสัยที่ได้เพิ่มเมื่อด้านนั้นเข้มตั้งแต่ StrongPercent</summary>
        public static readonly Dictionary<char, string> StrongTrait = new Dictionary<char, string>
        {
            ['E'] = "expressive", ['I'] = "loner", ['N'] = "theorist", ['S'] = "hands_on",
            ['T'] = "serious", ['F'] = "emotional", ['J'] = "rule_follower", ['P'] = "impulsive",
        };

        public static string QuestionKey(int index) => "cc.pq.q" + (index + 1).ToString("00");

        public static int[] NewAnswers() => Enumerable.Repeat(Unanswered, Count).ToArray();

        public static int AnsweredCount(int[] answers) => answers.Count(a => a != Unanswered);

        public static bool PageDone(int[] answers, int page)
        {
            for (int i = page * PerPage; i < (page + 1) * PerPage; i++)
                if (answers[i] == Unanswered) return false;
            return true;
        }

        /// <summary>หน้าแรกที่ยังตอบไม่ครบ ตอบครบทุกหน้าแล้วได้หน้าสุดท้าย</summary>
        public static int FirstOpenPage(int[] answers)
        {
            for (int p = 0; p < Pages; p++)
                if (!PageDone(answers, p)) return p;
            return Pages - 1;
        }

        public struct Axis
        {
            public char left;        // ตัวแรกของคู่ เช่น E
            public char right;       // ตัวหลังของคู่ เช่น I
            public int leftPercent;  // ความเข้มของฝั่งซ้าย 0–100 ฝั่งขวาได้ 100 ลบค่านี้
            public char winner;      // ตัวอักษรที่เข้าไทป์
            public int WinnerPercent => winner == left ? leftPercent : 100 - leftPercent;
        }

        public class Result
        {
            public string type;               // เช่น INFP (เรียงแบบวงล้อ I/E N/S F/T P/J)
            public Axis[] axes;               // ตามลำดับใน Axes
            public List<string> traits;
        }

        /// <summary>
        /// คิดผลจากคำตอบที่ครบ 50 ข้อ · ด้านที่เสมอกันพอดีใช้ตัวอักษรใน tieType (ไทป์ที่วงล้อแสดงอยู่ตอนเปิดแบบทดสอบ)
        /// </summary>
        public static Result Score(int[] answers, string tieType)
        {
            if (answers == null || answers.Length != Count || answers.Any(a => a < 0 || a >= Levels))
                throw new ArgumentException("ต้องตอบครบ " + Count + " ข้อ ค่าละ 0 ถึง " + (Levels - 1));
            string tie = C.Mbti.Contains(tieType) ? tieType : "INFP";
            var axes = new Axis[Axes.Length];
            for (int a = 0; a < Axes.Length; a++)
            {
                char left = Axes[a][0], right = Axes[a][1];
                int sum = 0, count = 0;
                for (int i = 0; i < Count; i++)
                {
                    char agree = AgreeLetter[i];
                    if (agree != left && agree != right) continue;
                    int score = answers[i] - (Levels - 1) / 2;   // -2 ถึง +2
                    sum += agree == left ? score : -score;
                    count++;
                }
                int max = count * ((Levels - 1) / 2);
                int leftPercent = (int)Math.Round(50.0 + 50.0 * sum / max, MidpointRounding.AwayFromZero);
                char winner = sum > 0 ? left : sum < 0 ? right : (tie.IndexOf(left) >= 0 ? left : right);
                axes[a] = new Axis { left = left, right = right, leftPercent = leftPercent, winner = winner };
            }
            // เรียงตัวอักษรแบบเดียวกับวงล้อและรายการ C.Mbti: E/I · S/N · T/F · J/P
            string type = new string(axes.Select(x => x.winner).ToArray());
            return new Result { type = type, axes = axes, traits = Traits(axes) };
        }

        /// <summary>นิสัยพื้นฐานของทั้ง 4 ด้านก่อน แล้วจึงเติมนิสัยของด้านที่เข้ม · ตัดตัวซ้ำและตัวที่ขัดกัน</summary>
        public static List<string> Traits(Axis[] axes)
        {
            var candidates = axes.Select(x => BaseTrait[x.winner])
                .Concat(axes.Where(x => x.WinnerPercent >= StrongPercent).Select(x => StrongTrait[x.winner]));
            var result = new List<string>();
            foreach (string t in candidates)
                if (result.Count < C.MaxTraits && !result.Contains(t) && CreationRules.OppositeOf(t, result) == null)
                    result.Add(t);
            return result;
        }
    }
}
