using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ClassAndClan.Game
{
    public sealed class DutyEffect
    {
        /// <summary>คำสั่ง (close trust hap ...) หรือรหัสสาเหตุความเสียหาย</summary>
        public string Key;
        public int Value;
        public bool ByPlayer;
    }

    public sealed class DutyChoiceDef
    {
        public int Index, Energy, Fund;
        /// <summary>ทักษะที่เช็ก (ว่าง = ไม่เช็กทักษะ) และโอกาสคงที่ (0 = ไม่มี)</summary>
        public string Skill = "";
        public int Chance;
        public List<DutyEffect> Pass = new List<DutyEffect>(), Fail = new List<DutyEffect>();
        public bool HasCheck => Skill.Length > 0 || Chance > 0;
    }

    public sealed class DutyEventDef
    {
        public string Id, Group;
        public string[] Tasks, Traits;
        public string NeedCause = "";
        public int MinTask, Weight;
        public List<DutyEffect> Start = new List<DutyEffect>();
        public List<DutyChoiceDef> Choices = new List<DutyChoiceDef>();
        public bool FitsTask(string task) => Tasks.Length == 0 || Array.IndexOf(Tasks, task) >= 0;
    }

    /// <summary>ตารางเหตุการณ์ตอนทำเวร อ่านจาก Data/RoomItems/duty_events.txt (รูปแบบอยู่หัวไฟล์)</summary>
    public static class DutyEventCatalog
    {
        static List<DutyEventDef> _all;

        public static IReadOnlyList<DutyEventDef> All
        {
            get
            {
                if (_all == null)
                {
                    var asset = Resources.Load<TextAsset>("Data/RoomItems/duty_events");
                    _all = Parse(asset != null ? asset.text : "");
                }
                return _all;
            }
        }

        public static DutyEventDef Find(string id) => string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(e => e.Id == id);

        public static List<DutyEventDef> Parse(string text)
        {
            var list = new List<DutyEventDef>();
            foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var p = line.Split('|').Select(x => x.Trim()).ToArray();
                if (p[0] == "E" && p.Length >= 9)
                    list.Add(new DutyEventDef
                    {
                        Id = p[1], Group = p[2], Tasks = Names(p[3]), NeedCause = p[4] == "-" ? "" : p[4], Traits = Names(p[5]),
                        MinTask = Int(p[6]), Weight = Int(p[7]), Start = Effects(p[8]),
                    });
                else if (p[0] == "C" && p.Length >= 6 && list.Count > 0)
                {
                    var e = list[list.Count - 1];
                    var c = new DutyChoiceDef { Index = e.Choices.Count, Energy = Int(p[1]), Fund = Int(p[2]), Pass = Effects(p[4]), Fail = Effects(p[5]) };
                    if (Array.IndexOf(GameCatalog.Skills, p[3]) >= 0) c.Skill = p[3];
                    else if (p[3].Length > 1 && p[3][0] == 'p') c.Chance = Int(p[3].Substring(1));
                    e.Choices.Add(c);
                }
            }
            return list;
        }

        static string[] Names(string s) => s == "-" || s == "*" ? Array.Empty<string>() : s.Split(',').Select(x => x.Trim()).ToArray();
        static int Int(string s) => int.TryParse(s, out int v) ? v : 0;

        static List<DutyEffect> Effects(string s)
        {
            var list = new List<DutyEffect>();
            if (s == "-") return list;
            foreach (string part in s.Split(','))
            {
                var kv = part.Split(':');
                if (kv.Length != 2) continue;
                string key = kv[0].Trim();
                bool mine = key.StartsWith("!", StringComparison.Ordinal);
                list.Add(new DutyEffect { Key = mine ? key.Substring(1) : key, Value = Int(kv[1]), ByPlayer = mine });
            }
            return list;
        }
    }
}
