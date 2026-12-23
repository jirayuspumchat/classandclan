using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ฐานข้อมูลหลังบ้านของสิ่งของในห้องเรียน (docs/classroom-items-damage-plan.md ส่วนที่ 2)
    /// อ่านจาก Resources/Data/RoomItems/*.txt แถวละรายการ คั่นด้วย | บรรทัดที่ขึ้นต้นด้วย // เป็นหมายเหตุ
    /// ข้อความที่ผู้เล่นเห็นอยู่ใน game.json: game.room.cause.{id} · game.room.repair.{id} · game.room.risky.{id}
    /// </summary>
    public static class RoomDamageCatalog
    {
        public const int SkillNone = -1, SkillLines = 4;

        public sealed class CauseDef
        {
            public string Id, Item, Kind, Repair;
            /// <summary>ข้อความที่ใช้ (game.room.cause.*) ของหลายชิ้นเสียแบบเดียวกันใช้ข้อความร่วมกันได้ ไม่ระบุ = ใช้ id</summary>
            public string Text;
            public int WeeklyChance, DamageMin, DamageMax;
            public bool IsWear => Kind == "wear";
        }

        public sealed class RepairDef
        {
            public string Id;
            /// <summary>สายช่าง 0–3 · -1 = งานทั่วไปที่ทุกคนทำได้</summary>
            public int Skill, MinSkill, SafeSkill, Parts, Labor, Turns, EnergyPerTurn, Restore, FailDamage;
            /// <summary>นักเรียนลงมือเองได้ (ทำเองหรือจ้างภารโรง) · false = ต้องรอสภานักเรียนอนุมัติ</summary>
            public bool SelfRepairable;
            public bool Basic => Skill == SkillNone && SelfRepairable;
            public bool Hireable => SelfRepairable && Labor > 0;
        }

        public sealed class RiskyDef
        {
            public string Id, Item, Cause;
            public int DamageChance, WitnessChance, Severity;
            public int Happiness, Popularity, Fatigue;
        }

        /// <summary>แผนปรับปรุงคุณภาพ: โครงข้อมูลรอระบบสภานักเรียน ยังไม่มีปุ่มในเกม</summary>
        public sealed class UpgradeDef
        {
            public string Id, Item, Approval, Effect;
            public int FromTier, ToTier, Cost;
        }

        /// <summary>การโต้ตอบปกติกับสิ่งของ (Resources/Data/RoomItems/interactions.txt) ข้อความ: game.room.int.{id}</summary>
        public sealed class InteractDef
        {
            public string Id, Item, Scope, Tone;
            /// <summary>ข้อความที่ใช้ (game.room.int.*) ไม่ระบุ = ใช้ id</summary>
            public string Text;
            public int Energy, Money, MinCond;
            public int Happiness, Fatigue, Health, Popularity, Conduct, Study, Mastery, StudyEnergy, MoneyGain, FundGain, Suspicion;
            public int[] Skills = new int[5];
            public int[] Craft = new int[4];
            public int RepTeacher, RepClass;
            public int MateClose, MateTrust, MateRespect, MateHate;
            public int TeacherRel;
            public int Care, Wear;
            public bool InvolvesMate => MateClose != 0 || MateTrust != 0 || MateRespect != 0 || MateHate != 0 || Scope == "peer";
            public bool InvolvesTeacher => TeacherRel != 0 || RepTeacher != 0;
        }

        static List<CauseDef> _causes;
        static List<RepairDef> _repairs;
        static List<RiskyDef> _risky;
        static List<UpgradeDef> _upgrades;
        static List<InteractDef> _interactions;
        static Dictionary<string, CauseDef> _causeById;
        static Dictionary<string, RepairDef> _repairById;
        static Dictionary<string, RiskyDef> _riskyById;
        static Dictionary<string, InteractDef> _interactById;
        static ILookup<string, CauseDef> _causesByItem;
        static ILookup<string, InteractDef> _interactsByItem;

        static string Load(string name)
        {
            var asset = Resources.Load<TextAsset>("Data/RoomItems/" + name);
            return asset != null ? asset.text : "";
        }

        static IEnumerable<string[]> Rows(string text, int minCols)
        {
            foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var p = line.Split('|').Select(x => x.Trim()).ToArray();
                if (p.Length >= minCols) yield return p;
            }
        }

        static int Int(string s) => int.TryParse(s, out int v) ? v : 0;

        /// <summary>โหลดจากข้อความโดยตรง (ใช้ตอนทดสอบนอก Unity)</summary>
        public static void LoadFromText(string causes, string repairs, string risky, string upgrades, string interactions = null)
        {
            _causes = Rows(causes, 7).Select(p => new CauseDef
            {
                Id = p[0], Item = p[1], Kind = p[2], WeeklyChance = Int(p[3]),
                DamageMin = Int(p[4]), DamageMax = Math.Max(Int(p[4]), Int(p[5])), Repair = p[6],
                Text = p.Length > 7 && p[7].Length > 0 ? p[7] : p[0],
            }).ToList();
            _repairs = Rows(repairs, 11).Select(p => new RepairDef
            {
                Id = p[0], Skill = Int(p[1]), MinSkill = Int(p[2]), SafeSkill = Int(p[3]), Parts = Int(p[4]),
                Labor = Int(p[5]), Turns = Math.Max(1, Int(p[6])), EnergyPerTurn = Int(p[7]), Restore = Int(p[8]),
                FailDamage = Int(p[9]), SelfRepairable = Int(p[10]) != 0,
            }).ToList();
            _risky = Rows(risky, 7).Select(p =>
            {
                var r = new RiskyDef { Id = p[0], Item = p[1], DamageChance = Int(p[3]), Cause = p[4],
                    WitnessChance = Int(p[5]), Severity = Math.Max(1, Math.Min(3, Int(p[6]))) };
                foreach (var kv in p[2].Split(','))
                {
                    var pair = kv.Split(':');
                    if (pair.Length != 2) continue;
                    int v = Int(pair[1]);
                    switch (pair[0].Trim())
                    {
                        case "hap": r.Happiness = v; break;
                        case "pop": r.Popularity = v; break;
                        case "fat": r.Fatigue = v; break;
                    }
                }
                return r;
            }).ToList();
            _upgrades = Rows(upgrades, 7).Select(p => new UpgradeDef
            {
                Id = p[0], Item = p[1], FromTier = Int(p[2]), ToTier = Int(p[3]), Cost = Int(p[4]), Approval = p[5], Effect = p[6],
            }).ToList();
            _interactions = Rows(interactions ?? "", 8).Select(p =>
            {
                var d = new InteractDef
                {
                    Id = p[0], Item = p[1], Scope = p[2], Energy = Int(p[3]), Money = Int(p[4]),
                    Tone = p[5], MinCond = Int(p[6]), Text = p.Length > 8 && p[8].Length > 0 ? p[8] : p[0],
                };
                foreach (var kv in p[7].Split(','))
                {
                    var pair = kv.Split(':');
                    if (pair.Length != 2) continue;
                    int v = Int(pair[1]);
                    switch (pair[0].Trim())
                    {
                        case "hap": d.Happiness = v; break;
                        case "fat": d.Fatigue = v; break;
                        case "hlt": d.Health = v; break;
                        case "pop": d.Popularity = v; break;
                        case "con": d.Conduct = v; break;
                        case "stu": d.Study = v; break;
                        case "mst": d.Mastery = v; break;
                        case "se": d.StudyEnergy = v; break;
                        case "mon": d.MoneyGain = v; break;
                        case "fund": d.FundGain = v; break;
                        case "susp": d.Suspicion = v; break;
                        case "sk0": d.Skills[0] = v; break;
                        case "sk1": d.Skills[1] = v; break;
                        case "sk2": d.Skills[2] = v; break;
                        case "sk3": d.Skills[3] = v; break;
                        case "sk4": d.Skills[4] = v; break;
                        case "cr0": d.Craft[0] = v; break;
                        case "cr1": d.Craft[1] = v; break;
                        case "cr2": d.Craft[2] = v; break;
                        case "cr3": d.Craft[3] = v; break;
                        case "repT": d.RepTeacher = v; break;
                        case "repC": d.RepClass = v; break;
                        case "mate": d.MateClose = v; break;
                        case "mTrust": d.MateTrust = v; break;
                        case "mResp": d.MateRespect = v; break;
                        case "mHate": d.MateHate = v; break;
                        case "teach": d.TeacherRel = v; break;
                        case "care": d.Care = v; break;
                        case "wear": d.Wear = v; break;
                    }
                }
                return d;
            }).ToList();
            _causeById = _causes.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            _repairById = _repairs.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            _riskyById = _risky.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            _interactById = _interactions.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
            _causesByItem = _causes.ToLookup(c => c.Item);
            _interactsByItem = _interactions.ToLookup(c => c.Item);
        }

        static void Ensure()
        {
            if (_causes != null) return;
            LoadFromText(Load("causes"), Load("repairs"), Load("risky"), Load("upgrades"), Load("interactions"));
        }

        public static IReadOnlyList<CauseDef> Causes { get { Ensure(); return _causes; } }
        public static IReadOnlyList<RepairDef> Repairs { get { Ensure(); return _repairs; } }
        public static IReadOnlyList<RiskyDef> Risky { get { Ensure(); return _risky; } }
        public static IReadOnlyList<UpgradeDef> Upgrades { get { Ensure(); return _upgrades; } }
        public static IReadOnlyList<InteractDef> Interactions { get { Ensure(); return _interactions; } }

        public static CauseDef Cause(string id) { Ensure(); return id != null && _causeById.TryGetValue(id, out var c) ? c : null; }
        public static RepairDef Repair(string id) { Ensure(); return id != null && _repairById.TryGetValue(id, out var r) ? r : null; }
        public static RiskyDef RiskyAction(string id) { Ensure(); return id != null && _riskyById.TryGetValue(id, out var r) ? r : null; }
        public static InteractDef InteractAction(string id) { Ensure(); return id != null && _interactById.TryGetValue(id, out var r) ? r : null; }

        public static IEnumerable<CauseDef> CausesOf(string item) { Ensure(); return _causesByItem[item]; }
        public static IEnumerable<RiskyDef> RiskyOf(string item) => Risky.Where(r => r.Item == item);
        public static IEnumerable<InteractDef> InteractionsOf(string item) { Ensure(); return _interactsByItem[item]; }
        /// <summary>สาเหตุสึกตามเวลาของของชิ้นนี้ (ทุกชิ้นมีหนึ่งสาเหตุ เช็กใน PlaceSystemChecks)</summary>
        public static CauseDef WearOf(string item) => CausesOf(item).FirstOrDefault(c => c.IsWear);
        public static RepairDef RepairFor(string causeId) => Repair(Cause(causeId)?.Repair);
        /// <summary>คีย์ข้อความของสาเหตุและการโต้ตอบ (หลายรายการใช้ข้อความเดียวกันได้)</summary>
        public static string CauseKey(string causeId) => "game.room.cause." + (Cause(causeId)?.Text ?? causeId);
        public static string InteractKey(InteractDef d) => "game.room.int." + d.Text;
    }
}
