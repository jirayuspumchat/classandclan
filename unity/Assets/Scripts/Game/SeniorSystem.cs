using System;
using System.Collections.Generic;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// เหตุการณ์ประจำปี ม.6: ปฐมนิเทศ งานแนะแนว สอบจำลอง คุยกับผู้ปกครอง กีฬาสีครั้งสุดท้าย รอผลจนเครียด
    /// ขอจดหมายแนะนำ ปัจฉิมนิเทศ ส่งไม้ต่อรุ่นน้อง และเซ็นสมุดเยี่ยม · ทุกด่านเป็นด่านใน FutureSystem (รหัสขึ้นต้น sn_)
    /// เลือกได้ 3 ทาง แต่ละทางให้ผลต่อสถานะ พอร์ต สอบ หรือสัมภาษณ์ และถูกจดลงสมุดรุ่น
    /// </summary>
    public static class SeniorSystem
    {
        public const int Choices = 3;

        /// <summary>จำนวนทางเลือกของด่าน: สอบจำลองมี 4 ทาง (ทางที่ 4 คือไม่เข้าสอบ)</summary>
        public static int ChoiceCount(string stageId) => IsMock(stageId) ? 4 : Choices;
        public static bool IsMock(string stageId) => stageId == "sn_mock";
        public const int SkipChoice = 3;

        // ผล: study hap health rec conduct money · sk0..sk4 (ทักษะ) · exam port int (โบนัส TCAS)
        static readonly Dictionary<string, string[]> Fx = new Dictionary<string, string[]>
        {
            ["sn_open"] = new[] { "port+3,study+2", "study+4,hap-2,exam+2", "hap+5,rec+2" },
            ["sn_fair"] = new[] { "port+3,int+2", "hap+4,rec+2", "health+4,hap+1" },
            ["sn_mock"] = new[] { "study+2,hap-2", "hap+1", "conduct-6", "hap+4,health+2" },   // โบนัสสอบมาจากคะแนนสอบจำลองจริง ดู MockResult · ทางที่ 4 = ไม่เข้าสอบ
            ["sn_parents"] = new[] { "hap+3,int+3", "hap-4,study+3,conduct+2", "port+1" },
            ["sn_lastsport"] = new[] { "rec+4,hap+3,health-2,sk2+2", "sk1+3,rec+3", "hap+2" },
            ["sn_slump"] = new[] { "hap+4,rec+1", "health+4,hap+2", "hap-4,study-1" },
            ["sn_rec"] = new[] { "port+4,rec+2", "port+2", "hap+1" },
            ["sn_prom"] = new[] { "rec+4,sk0+2,hap+3", "sk1+2,conduct+3,hap+2", "hap+4" },
            ["sn_pass"] = new[] { "conduct+4,rec+3,hap+2", "money-100,hap+3", "hap+1" },
            ["sn_sign"] = new[] { "hap+4,rec+3", "hap+5", "conduct+3,hap+2" },
            ["sn_clean"] = new[] { "hap+4,rec+1", "conduct+3,hap+2", "hap+3" },
            ["sn_rehearse"] = new[] { "conduct+3,rec+2", "hap+5", "hap+3,health+2" },
        };

        public static bool IsSenior(string stageId) => stageId != null && stageId.StartsWith("sn_");

        public static void Choose(GameState state, string stageId, int choice)
        {
            if (!Fx.TryGetValue(stageId, out var arr)) return;
            choice = Mathf.Clamp(choice, 0, arr.Length - 1);
            var f = FutureSystem.Ensure(state);
            var p = state.player;
            foreach (var part in arr[choice].Split(','))
            {
                int k = part.LastIndexOfAny(new[] { '+', '-' });
                if (k <= 0) continue;
                string name = part.Substring(0, k);
                if (!int.TryParse(part.Substring(k), out int v)) continue;
                switch (name)
                {
                    case "study": p.study = Mathf.Clamp(p.study + v, 0, 100); break;
                    case "hap": p.happiness = Mathf.Clamp(p.happiness + v, 0, 100); break;
                    case "health": p.health = Mathf.Clamp(p.health + v, 0, 100); break;
                    case "rec": p.recognition = Mathf.Clamp(p.recognition + v, 0, 100); break;
                    case "conduct": p.conduct = Mathf.Clamp(p.conduct + v, 0, 100); break;
                    case "money": p.money = Mathf.Max(0, p.money + v); break;
                    case "exam": f.examBoost = Mathf.Clamp(f.examBoost + v, 0, 12); break;
                    case "port": f.portBoost = Mathf.Clamp(f.portBoost + v, 0, 12); break;
                    case "int": f.intBoost = Mathf.Clamp(f.intBoost + v, 0, 12); break;
                    default:
                        if (name.StartsWith("sk") && int.TryParse(name.Substring(2), out int si) && p.skills != null && si >= 0 && si < p.skills.Length)
                            p.skills[si] = Mathf.Clamp(p.skills[si] + v, 0, 100);
                        break;
                }
            }
            f.moments.RemoveAll(m => m.StartsWith(stageId + ":"));
            f.moments.Add(stageId + ":" + choice);
            TurnEngine.AddFeed(state, "Flag", "game.sn.feed", "k:game.sn." + stageId + ".r" + choice);
        }

        /// <summary>ปล่อยผ่านโดยไม่เลือก (ข้ามเวลาหรือไม่ได้เปิดดู): เลือกทางกลางๆ ทางที่ 2</summary>
        public static void AutoChoose(GameState state, string stageId)
        {
            Choose(state, stageId, 1);
            if (IsMock(stageId)) MockResult(state, 50);   // ข้ามไม่ได้ลงสนาม: ได้ผลสอบจำลองระดับกลาง
        }

        /// <summary>ผลสอบจำลอง TCAS (คะแนนเต็ม 100) แปลงเป็นโบนัสสอบจริง: ยิ่งทำได้ดีก็ยิ่งรู้แนวข้อสอบ</summary>
        public static int MockResult(GameState state, int perf)
        {
            int bonus = perf >= 80 ? 5 : perf >= 60 ? 4 : perf >= 40 ? 2 : 1;
            var f = FutureSystem.Ensure(state);
            f.examBoost = Mathf.Clamp(f.examBoost + bonus, 0, 12);
            return bonus;
        }
    }
}
