using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>ทางเลือกหนึ่งข้อของเรื่องในห้อง ผลเป็นคำสั่งสั้น เช่น close:3 trust:2 hap:1</summary>
    public sealed class RoomSceneChoice
    {
        public int Index, Energy, Money;
        public (string key, int value)[] Effects = Array.Empty<(string, int)>();
    }

    /// <summary>
    /// เรื่องหนึ่งเรื่องในห้องโซน 2 กับ 3 · Kind: friends group garden corner (โต๊ะโรงอาหาร) bed (ข้างเตียง) stands (อัฒจันทร์)
    /// customer (ลูกค้าสหกรณ์) event (เหตุการณ์ของห้อง) · Topic คือเงื่อนไขจากชีวิตจริงของคนในเกม
    /// </summary>
    public sealed class RoomSceneDef
    {
        public string Id = "", Place = "", Kind = "", Topic = "", Look = "";
        public readonly List<RoomSceneChoice> Choices = new List<RoomSceneChoice>();
        public string Key => "game.scene." + Id + ".";
    }

    /// <summary>ตารางเรื่องใน Resources/Data/CommonRooms/scenes.txt เพิ่มเรื่องใหม่ได้โดยไม่ต้องแก้โค้ด</summary>
    public static class RoomSceneCatalog
    {
        public const string Event = "event";
        static List<RoomSceneDef> s_all;

        public static IReadOnlyList<RoomSceneDef> All => s_all ??= Load();
        public static RoomSceneDef Find(string id) => string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(x => x.Id == id);
        public static IEnumerable<RoomSceneDef> Of(string kind) => All.Where(x => x.Kind == kind);

        static List<RoomSceneDef> Load()
        {
            var text = Resources.Load<TextAsset>("Data/CommonRooms/scenes");
            return Parse(text != null ? text.text : "");
        }

        /// <summary>S|รหัส|ห้อง|ชนิด|เงื่อนไข|หน้าตา แล้วตามด้วย C|พลังงาน|เงิน|ผล ทีละทางเลือก</summary>
        internal static List<RoomSceneDef> Parse(string text)
        {
            var list = new List<RoomSceneDef>();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var c = line.Split('|');
                if (c[0] == "S" && c.Length >= 6)
                    list.Add(new RoomSceneDef { Id = c[1], Place = c[2], Kind = c[3], Topic = c[4], Look = c[5] });
                else if (c[0] == "C" && c.Length >= 4 && list.Count > 0)
                {
                    var def = list[list.Count - 1];
                    def.Choices.Add(new RoomSceneChoice
                    {
                        Index = def.Choices.Count,
                        Energy = Int(c[1]),
                        Money = Int(c[2]),
                        Effects = c[3].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Effect).ToArray(),
                    });
                }
                else Debug.LogError("[RoomSceneCatalog] อ่านบรรทัดนี้ไม่ได้: " + line);
            }
            return list;
        }

        static (string, int) Effect(string token)
        {
            int at = token.IndexOf(':');
            return at < 0 ? (token, 1) : (token.Substring(0, at), Int(token.Substring(at + 1)));
        }

        static int Int(string t) => int.TryParse(t.Trim(), out int v) ? v : 0;
    }
}
