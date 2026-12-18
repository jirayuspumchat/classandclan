using System;
using System.Collections.Generic;
using System.Globalization;
using ClassAndClan.Localization;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ตัวอ่านไฟล์เส้นเรื่องชุมนุมจาก Resources/Data/ClubStories/{lang}/{clubId}.txt
    /// ถ้าภาษานั้นยังไม่มีไฟล์ จะใช้ภาษาไทย (th) แทนโดยอัตโนมัติ
    /// </summary>
    public static class ClubStoryCatalog
    {
        public sealed class ClubStoryFile
        {
            public string ClubId;
            public string Lang;
            public readonly Dictionary<string, RouteDef> Routes = new Dictionary<string, RouteDef>();
        }

        public sealed class RouteDef
        {
            public string Id; // "A", "B", "C"
            public string MainSkill = ""; // ทักษะหลักของเส้นเรื่อง (ROUTE|A|skill=speech) ใช้กับเช็กชื่อธรรมดาในปีแรก
            public readonly List<EventDef> Events = new List<EventDef>();
            // key: "1_low", "1_mid", "1_high", "2_low", "2_mid", "2_high"
            public readonly Dictionary<string, string> Summaries = new Dictionary<string, string>();
            // key: flagId -> ประโยคเสริมในบทสรุปปลายเทอม
            public readonly Dictionary<string, string> FlagSummaries = new Dictionary<string, string>();

            public EventDef GetEvent(int index1Based)
            {
                if (index1Based < 1 || index1Based > Events.Count) return null;
                var ev = Events[index1Based - 1];
                if (ev != null && ev.Index == index1Based) return ev;
                for (int i = 0; i < Events.Count; i++)
                    if (Events[i].Index == index1Based) return Events[i];
                return null;
            }
        }

        public sealed class FlagSpeechOverride
        {
            public string Flag;
            public string Speech;
            public string Fallback;
        }

        public sealed class EventDef
        {
            public string Slot = "", Standing = "", Variant = "";
            public int Index;               // 1..16
            public bool Skippable;          // เหตุการณ์ที่ 3, 5 (เทอม 1) และ 11, 13 (เทอม 2)
            public string SpeakerRole;      // "advisor", "captain", "buddy", "senior"
            public string Title;
            public string Scene;
            public string Speech;
            public string SpeechFallback;
            public readonly List<FlagSpeechOverride> SpeechOverrides = new List<FlagSpeechOverride>();
            public string AbsentLine;
            public readonly List<ChoiceDef> Choices = new List<ChoiceDef>();
        }

        public sealed class ChoiceDef
        {
            public bool Reserve;
            public string Requirement = "", Role = "", Successor = "";
            public int Index;               // 1..4
            public string Skill;            // "", "speech", "leadership", "sports", "arts", "cunning"
            public int Threshold;           // ระดับทักษะที่ต้องถึง (0 = ไม่ตรวจทักษะ สำเร็จเสมอ)
            public int ExtraEnergy;         // 0 หรือ 1 (ใช้ 📘 เพิ่มอีก 1)
            public string Label;
            public string Desc;
            public OutcomeDef Pass;
            public OutcomeDef Fail;         // ใช้เมื่อ Skill ไม่ว่างและทักษะไม่ถึง Threshold
        }

        public sealed class OutcomeDef
        {
            public string NpcLine;
            public string FlagSet;
            public readonly List<EffectDef> Effects = new List<EffectDef>();
        }

        public struct EffectDef
        {
            public string Kind;   // "skill", "study", "hap", "pop", "health", "rel", "bond"
            public string Target; // ชื่อทักษะ หรือบทบาท NPC (advisor/captain/buddy/senior)
            public int Delta;
        }

        static readonly Dictionary<string, ClubStoryFile> _cache = new Dictionary<string, ClubStoryFile>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _cache.Clear();

        public static ClubStoryFile Load(string clubId, string lang = null)
        {
            if (string.IsNullOrEmpty(clubId)) return null;
            string code = string.IsNullOrEmpty(lang) ? (Loc.Current ?? "th") : lang;
            string cacheKey = code + "/" + clubId;
            if (_cache.TryGetValue(cacheKey, out var cached)) return cached;

            var asset = Resources.Load<TextAsset>("Data/ClubStories/" + code + "/" + clubId);
            if (asset == null && code != "th")
            {
                var th = Load(clubId, "th");
                _cache[cacheKey] = th;
                return th;
            }
            if (asset == null)
            {
                _cache[cacheKey] = null;
                return null;
            }

            var parsed = Parse(clubId, code, asset.text);
            _cache[cacheKey] = parsed;
            return parsed;
        }

        public static RouteDef LoadRoute(string clubId, string routeId, string lang = null)
        {
            var file = Load(clubId, lang);
            if (file == null || string.IsNullOrEmpty(routeId)) return null;
            return file.Routes.TryGetValue(routeId, out var r) ? r : null;
        }

        public static RouteDef YearRoute(string club, string route, int year) =>
            LoadRoute(year <= 1 ? club : club + "_y" + year, route);

        public static EventDef EventFor(ClubStoryProgress p, int index, bool farewell)
        {
            if (p.clubYear <= 1) return LoadRoute(p.clubId, p.route)?.GetEvent(index);
            bool returning = index == 1 && p.returnYear == p.storyYear;
            string variant = returning ? "return" : index != 16 ? "" : farewell ? "farewell" : "close";
            int year = returning ? 2 : p.clubYear;
            var route = YearRoute(p.clubId, p.route, year);
            return route?.Events.Find(e => e.Index == index && e.Variant == variant)
                ?? YearRoute(p.clubId, "*", year)?.Events.Find(e => e.Index == index && e.Standing == p.standing);
        }

        public static ClubStoryFile Parse(string clubId, string lang, string text)
        {
            var file = new ClubStoryFile { ClubId = clubId, Lang = lang };
            if (string.IsNullOrEmpty(text)) return file;

            RouteDef curRoute = null;
            EventDef curEvent = null;
            ChoiceDef curChoice = null;

            string[] lines = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;

                int bar = line.IndexOf('|');
                if (bar < 0) continue;
                string tag = line.Substring(0, bar);
                string rest = line.Substring(bar + 1);

                switch (tag)
                {
                    case "ROUTE":
                    {
                        var rp = rest.Split('|');
                        string rId = rp[0].Trim();
                        curRoute = new RouteDef { Id = rId };
                        for (int k = 1; k < rp.Length; k++)
                        {
                            ParseKv(rp[k], out string rk, out string rv);
                            if (rk == "skill") curRoute.MainSkill = rv;
                        }
                        file.Routes[rId] = curRoute;
                        curEvent = null;
                        curChoice = null;
                        break;
                    }
                    case "SUMMARY":
                    {
                        if (curRoute == null) break;
                        var p = SplitN(rest, 3);
                        if (p.Length == 3)
                            curRoute.Summaries[p[0].Trim() + "_" + p[1].Trim()] = p[2].Trim();
                        break;
                    }
                    case "FLAG_SUMMARY":
                    {
                        if (curRoute == null) break;
                        var p = SplitN(rest, 2);
                        if (p.Length == 2)
                            curRoute.FlagSummaries[p[0].Trim()] = p[1].Trim();
                        break;
                    }
                    case "EVENT":
                    {
                        if (curRoute == null) break;
                        var parts = rest.Split('|');
                        var ev = new EventDef
                        {
                            Index = parts.Length > 0 ? ParseInt(parts[0], curRoute.Events.Count + 1) : curRoute.Events.Count + 1,
                            SpeakerRole = "advisor"
                        };
                        for (int k = 1; k < parts.Length; k++)
                        {
                            ParseKv(parts[k], out string key, out string val);
                            if (key == "skippable") ev.Skippable = val == "1" || val == "true";
                            else if (key == "speaker") ev.SpeakerRole = val;
                        }
                        curRoute.Events.Add(ev);
                        curEvent = ev;
                        curChoice = null;
                        break;
                    }
                    case "SLOT":
                        if (curEvent != null) curEvent.Slot = rest.Trim();
                        break;
                    case "STANDING":
                        if (curEvent != null) curEvent.Standing = rest.Trim();
                        break;
                    case "VARIANT":
                        if (curEvent != null) curEvent.Variant = rest.Trim();
                        break;
                    case "TITLE":
                        if (curEvent != null) curEvent.Title = rest.Trim();
                        break;
                    case "SCENE":
                        if (curEvent != null) curEvent.Scene = rest.Trim();
                        break;
                    case "SPEECH":
                        if (curEvent != null) curEvent.Speech = rest.Trim();
                        break;
                    case "SPEECH_FALLBACK":
                        if (curEvent != null) curEvent.SpeechFallback = rest.Trim();
                        break;
                    case "SPEECH_IF":
                    {
                        if (curEvent == null) break;
                        var p = SplitN(rest, 2);
                        if (p.Length == 2)
                        {
                            var ov = FindOrCreateOverride(curEvent, p[0].Trim());
                            ov.Speech = p[1].Trim();
                        }
                        break;
                    }
                    case "SPEECH_IF_FALLBACK":
                    {
                        if (curEvent == null) break;
                        var p = SplitN(rest, 2);
                        if (p.Length == 2)
                        {
                            var ov = FindOrCreateOverride(curEvent, p[0].Trim());
                            ov.Fallback = p[1].Trim();
                        }
                        break;
                    }
                    case "ABSENT":
                        if (curEvent != null) curEvent.AbsentLine = rest.Trim();
                        break;
                    case "RESERVE":
                    case "CHOICE":
                    {
                        if (curEvent == null) break;
                        var parts = rest.Split('|');
                        var ch = new ChoiceDef
                        {
                            Index = parts.Length > 0 ? ParseInt(parts[0], curEvent.Choices.Count + 1) : curEvent.Choices.Count + 1,
                            Reserve = tag == "RESERVE",
                            Skill = "",
                        };
                        for (int k = 1; k < parts.Length; k++)
                        {
                            ParseKv(parts[k], out string key, out string val);
                            if (key == "skill") ch.Skill = val;
                            else if (key == "successor") ch.Successor = val;
                            else if (key == "req")
                            {
                                var req = val.Split(':');
                                ch.Threshold = ParseInt(req[req.Length - 1], 0);
                                if (req.Length > 1) ch.Requirement = req[0];
                                if (req.Length == 3) ch.Role = req[1];
                            }
                            else if (key == "extra") ch.ExtraEnergy = ParseInt(val, 0);
                            else if (key == "label") ch.Label = val;
                            else if (key == "desc") ch.Desc = val;
                        }
                        curEvent.Choices.Add(ch);
                        curChoice = ch;
                        break;
                    }
                    case "PASS":
                        if (curChoice != null) curChoice.Pass = ParseOutcome(rest);
                        break;
                    case "FAIL":
                        if (curChoice != null) curChoice.Fail = ParseOutcome(rest);
                        break;
                }
            }

            return file;
        }

        static FlagSpeechOverride FindOrCreateOverride(EventDef ev, string flag)
        {
            for (int i = 0; i < ev.SpeechOverrides.Count; i++)
                if (ev.SpeechOverrides[i].Flag == flag) return ev.SpeechOverrides[i];
            var ov = new FlagSpeechOverride { Flag = flag };
            ev.SpeechOverrides.Add(ov);
            return ov;
        }

        static OutcomeDef ParseOutcome(string rest)
        {
            var o = new OutcomeDef();
            var parts = rest.Split('|');
            for (int k = 0; k < parts.Length; k++)
            {
                ParseKv(parts[k], out string key, out string val);
                if (key == "npc") o.NpcLine = val;
                else if (key == "flag") o.FlagSet = val;
                else if (key == "fx") ParseEffects(val, o.Effects);
            }
            return o;
        }

        static void ParseEffects(string fxStr, List<EffectDef> list)
        {
            if (string.IsNullOrEmpty(fxStr)) return;
            var items = fxStr.Split(',');
            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i].Trim();
                if (item.Length == 0) continue;
                int signPos = item.LastIndexOf('+');
                int negPos = item.LastIndexOf('-');
                int pos = Math.Max(signPos, negPos);
                if (pos <= 0) continue;

                string head = item.Substring(0, pos).Trim();
                int delta = ParseInt(item.Substring(pos).Trim(), 0);
                if (delta == 0) continue;

                int colon = head.IndexOf(':');
                if (colon > 0)
                {
                    list.Add(new EffectDef
                    {
                        Kind = head.Substring(0, colon).Trim(),
                        Target = head.Substring(colon + 1).Trim(),
                        Delta = delta
                    });
                }
                else
                {
                    list.Add(new EffectDef
                    {
                        Kind = head,
                        Target = "",
                        Delta = delta
                    });
                }
            }
        }

        static string[] SplitN(string s, int maxParts)
        {
            var res = new List<string>(maxParts);
            int start = 0;
            for (int n = 0; n < maxParts - 1; n++)
            {
                int idx = s.IndexOf('|', start);
                if (idx < 0) break;
                res.Add(s.Substring(start, idx - start));
                start = idx + 1;
            }
            res.Add(s.Substring(start));
            return res.ToArray();
        }

        static void ParseKv(string token, out string key, out string val)
        {
            int eq = token.IndexOf('=');
            if (eq < 0) { key = token.Trim(); val = ""; return; }
            key = token.Substring(0, eq).Trim();
            val = token.Substring(eq + 1).Trim();
        }

        static int ParseInt(string s, int fallback) =>
            int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
    }
}
