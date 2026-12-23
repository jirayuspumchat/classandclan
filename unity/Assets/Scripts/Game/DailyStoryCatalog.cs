using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ClassAndClan.Game
{
    public sealed class StoryEffect
    {
        public string Key;
        public int Value;
    }

    public sealed class StoryChoiceDef
    {
        public int Index, Energy, Money;
        /// <summary>ทักษะที่เช็ก (ว่าง = ไม่เช็ก) และโอกาสคงที่ (0 = ไม่มี)</summary>
        public string Skill = "";
        public int Chance;
        public List<StoryEffect> Pass = new List<StoryEffect>(), Fail = new List<StoryEffect>();
        /// <summary>ผลที่ตามมาภายหลัง (0 = ไม่มี)</summary>
        public int AfterTurns;
        public List<StoryEffect> After = new List<StoryEffect>();
        public bool HasCheck => Skill.Length > 0 || Chance > 0;
    }

    public sealed class StoryDef
    {
        public string Id, Kind, Source, Cast, Topic, Scene, Face, Emoji;
        public int Rest, Weight;
        /// <summary>ต้องครบทุกกลุ่ม แต่ละกลุ่มผ่านข้อเดียวก็พอ</summary>
        public List<string[]> Conditions = new List<string[]>();
        public List<StoryChoiceDef> Choices = new List<StoryChoiceDef>();
        /// <summary>แม่แบบในรูปเดียวกับเหตุการณ์สังคมอื่น ให้คิวการ์ดใบเดิมใช้ได้</summary>
        public SocialCatalog.SocialEventDef Event;

        public bool HasStudent => Cast == "student" || Cast == "hidden";
        public bool HasTeacher => !HasStudent;
        /// <summary>เรื่องหนัก: กระทบชีวิตหรือยาวหลายเทิร์น เว้นระยะจากกัน</summary>
        public bool Heavy => Kind == "life" || Kind == "chain";
        public string Key(string part) => "game.story." + Id + "." + part;
    }

    /// <summary>ตารางเรื่องประจำวัน อ่านจาก Data/DailyStories/stories.txt (รูปแบบอยู่หัวไฟล์)</summary>
    public static class DailyStoryCatalog
    {
        public static readonly string[] Kinds = { "daily", "life", "rare", "chain", "part" };
        public static readonly string[] Casts = { "student", "hidden", "homeroom", "today", "strict" };

        static List<StoryDef> _all;
        static Dictionary<string, StoryDef> _map;

        public static IReadOnlyList<StoryDef> All
        {
            get
            {
                if (_all == null)
                {
                    var asset = Resources.Load<TextAsset>("Data/DailyStories/stories");
                    var list = Parse(asset != null ? asset.text : "");
                    _map = list.ToDictionary(d => d.Id, StringComparer.Ordinal);
                    _all = list;
                }
                return _all;
            }
        }

        public static StoryDef Find(string id)
        {
            if (string.IsNullOrEmpty(id) || All.Count == 0) return null;
            return _map.TryGetValue(id, out var def) ? def : null;
        }

        public static List<StoryDef> Parse(string text)
        {
            var list = new List<StoryDef>();
            foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var p = line.Split('|').Select(x => x.Trim()).ToArray();
                var last = list.Count > 0 ? list[list.Count - 1] : null;
                if (p[0] == "S" && p.Length >= 12)
                {
                    var d = new StoryDef
                    {
                        Id = p[1], Kind = p[2], Source = p[3], Cast = p[4], Rest = Int(p[5]), Weight = Int(p[6]),
                        Topic = p[7] == "-" ? p[1] : p[7], Scene = p[9], Face = p[10], Emoji = p[11],
                    };
                    if (p[8] != "-")
                        d.Conditions = p[8].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('/')).ToList();
                    list.Add(d);
                }
                else if (p[0] == "C" && p.Length >= 6 && last != null)
                {
                    var c = new StoryChoiceDef { Index = last.Choices.Count, Energy = Int(p[1]), Money = Int(p[2]), Pass = Effects(p[4]), Fail = Effects(p[5]) };
                    if (Array.IndexOf(GameCatalog.Skills, p[3]) >= 0) c.Skill = p[3];
                    else if (p[3].Length > 1 && p[3][0] == 'p') c.Chance = Int(p[3].Substring(1));
                    last.Choices.Add(c);
                }
                else if (p[0] == "A" && p.Length >= 3 && last != null && last.Choices.Count > 0)
                {
                    var c = last.Choices[last.Choices.Count - 1];
                    c.AfterTurns = Int(p[1]);
                    c.After = Effects(p[2]);
                }
            }
            foreach (var d in list)
                d.Event = new SocialCatalog.SocialEventDef(d.Id, d.Emoji, "daily", d.HasStudent, false, false, 1, 20, d.Rest, "", 0,
                    d.Choices.Select(c => c.Index.ToString(CultureInfo.InvariantCulture)).ToArray());
            return list;
        }

        static List<StoryEffect> Effects(string s)
        {
            var list = new List<StoryEffect>();
            if (s == "-") return list;
            foreach (string part in s.Split(','))
            {
                int i = part.LastIndexOf(':');
                if (i > 0) list.Add(new StoryEffect { Key = part.Substring(0, i).Trim(), Value = Int(part.Substring(i + 1)) });
            }
            return list;
        }

        static int Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
    }
}
