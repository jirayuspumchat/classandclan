using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ClassAndClan.Localization
{
    [Serializable]
    public class LanguageInfo
    {
        public string code;     // เช่น th, en, id, zh-TW, fil
        public string native;   // ชื่อภาษาในภาษาตัวเอง เช่น English
        public string english;  // ชื่อภาษาอังกฤษ ใช้เมื่อชื่อแปลซ้ำกับชื่อตัวเอง
        public string flag;     // ชื่อภาพธงวงกลมใน Resources/Flags เช่น th, us, id, tw, ph
    }

    /// <summary>
    /// ระบบภาษา: อ่านรายการภาษาจาก Resources/Localization/languages.json
    /// และข้อความของแต่ละภาษาจาก Resources/Localization/{code}.json (JSON แบบ "คีย์": "ข้อความ" ชั้นเดียว แก้ง่ายสำหรับคนช่วยแปล)
    /// ถ้าภาษาที่เลือกไม่มีคีย์ไหน จะใช้ภาษาไทยแทน · ภาษาที่เลือกเก็บใน PlayerPrefs
    /// </summary>
    public static class Loc
    {
        public const string DefaultCode = "th";
        const string PrefKey = "cc.language";

        static List<LanguageInfo> s_languages;
        static readonly Dictionary<string, Dictionary<string, string>> s_tables = new Dictionary<string, Dictionary<string, string>>();
        static string s_current;

        /// <summary>เปลี่ยนภาษาแล้ว ทุกหน้าจอที่ฟังอยู่ต้องเขียนข้อความใหม่</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_languages = null;
            s_tables.Clear();
            s_current = null;
            Changed = null;
        }

        public static IReadOnlyList<LanguageInfo> Languages
        {
            get
            {
                if (s_languages == null) LoadLanguages();
                return s_languages;
            }
        }

        public static string Current
        {
            get
            {
                if (s_current == null)
                {
                    string saved = PlayerPrefs.GetString(PrefKey, DefaultCode);
                    s_current = Languages.Any(l => l.code == saved) ? saved : DefaultCode;
                }
                return s_current;
            }
        }

        public static LanguageInfo CurrentInfo => Find(Current);

        public static LanguageInfo Find(string code) => Languages.FirstOrDefault(l => l.code == code);

        public static void SetLanguage(string code)
        {
            if (Find(code) == null || code == Current) return;
            s_current = code;
            PlayerPrefs.SetString(PrefKey, code);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>ข้อความของคีย์ในภาษาปัจจุบัน ไม่มีก็ใช้ภาษาไทย ไม่มีอีกก็คืนคีย์</summary>
        public static string Get(string key)
        {
            if (Table(Current).TryGetValue(key, out var v)) return v;
            if (Table(DefaultCode).TryGetValue(key, out v)) return v;
            return key;
        }

        public static string Format(string key, params object[] args) => string.Format(Get(key), args);

        /// <summary>ข้อความในภาษาที่ระบุ (ใช้ค้นชื่อภาษาข้ามทุกภาษา)</summary>
        public static bool TryGetIn(string code, string key, out string value) => Table(code).TryGetValue(key, out value);

        /// <summary>ทุกข้อความที่คีย์ขึ้นต้นด้วย prefix เรียงตามคีย์ เช่น slogan.01 ถึง slogan.10</summary>
        public static List<string> GetList(string prefix)
        {
            var table = Table(Current);
            var keys = table.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            if (keys.Count == 0)
            {
                table = Table(DefaultCode);
                keys = table.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            }
            keys.Sort(StringComparer.Ordinal);
            return keys.Select(k => table[k]).ToList();
        }

        /// <summary>ชื่อภาษาที่แปลเป็นภาษาปัจจุบัน ถ้าซ้ำกับชื่อตัวเองให้ใช้ชื่อภาษาอังกฤษ ถ้ายังซ้ำอีกคืนค่าว่าง</summary>
        public static string TranslatedName(LanguageInfo lang)
        {
            string name = Get("lang." + lang.code);
            if (name != lang.native) return name;
            return lang.english != lang.native ? lang.english : "";
        }

        // ---------- โหลดไฟล์ ----------

        [Serializable]
        class LanguageFile
        {
            public LanguageInfo[] languages;
        }

        static void LoadLanguages()
        {
            var asset = Resources.Load<TextAsset>("Localization/languages");
            var file = asset != null ? JsonUtility.FromJson<LanguageFile>(asset.text) : null;
            s_languages = file?.languages?.ToList() ?? new List<LanguageInfo>();
            if (s_languages.Count == 0)
                s_languages.Add(new LanguageInfo { code = DefaultCode, native = "ไทย", english = "Thai", flag = "th" });
        }

        static Dictionary<string, string> Table(string code)
        {
            if (s_tables.TryGetValue(code, out var table)) return table;

            var asset = Resources.Load<TextAsset>("Localization/" + code);
            table = asset != null ? FlatJson.Parse(asset.text) : new Dictionary<string, string>();
            if (asset == null) Debug.LogWarning($"[Loc] Missing string table Localization/{code}.json");

            // ไฟล์เพิ่มเติมของแต่ละหน้าจอ อยู่ในโฟลเดอร์ Localization/{code}/ เช่น creation.json
            foreach (var extra in Resources.LoadAll<TextAsset>("Localization/" + code))
            {
                if (extra == asset) continue;
                foreach (var kv in FlatJson.Parse(extra.text)) table[kv.Key] = kv.Value;
            }
            s_tables[code] = table;
            return table;
        }
    }

    /// <summary>อ่าน JSON object ชั้นเดียวที่ค่าเป็น string ทั้งหมด เช่น { "menu.start": "เริ่มเกม" }</summary>
    public static class FlatJson
    {
        public static Dictionary<string, string> Parse(string json)
        {
            var result = new Dictionary<string, string>();
            int i = 0;
            Skip(json, ref i);
            Expect(json, ref i, '{');
            Skip(json, ref i);
            if (Peek(json, i) == '}') return result;

            while (true)
            {
                Skip(json, ref i);
                string key = ReadString(json, ref i);
                Skip(json, ref i);
                Expect(json, ref i, ':');
                Skip(json, ref i);
                string value = ReadString(json, ref i);
                result[key] = value;
                Skip(json, ref i);
                char c = Peek(json, i);
                i++;
                if (c == '}') break;
                if (c != ',') throw new FormatException($"Expected , or }} at {i - 1}");
            }
            return result;
        }

        static char Peek(string s, int i) => i < s.Length ? s[i] : '\0';

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static void Expect(string s, ref int i, char c)
        {
            if (Peek(s, i) != c) throw new FormatException($"Expected '{c}' at {i}");
            i++;
        }

        static string ReadString(string s, ref int i)
        {
            Expect(s, ref i, '"');
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("Unterminated string");
        }
    }
}
