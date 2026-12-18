using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

namespace ClassAndClan.Game.Minigames
{
    /// <summary>
    /// โปรไฟล์ความท้าทายและนิสัยของ NPC สำหรับมินิเกมหนึ่งรอบ
    /// คำนวณจากข้อมูลจริงของ Student, Relation, MBTI, Traits, Study, Aptitudes, Club, BullyArchetype และ Romance
    /// </summary>
    public sealed class NpcMinigameProfile
    {
        public int Reflex;       // 0..100: จังหวะ ร่างกาย กีฬา
        public int Tactics;      // 0..100: ตรรกะ อ่านเกม คำนวณ
        public int WordSense;    // 0..100: ภาษา การสื่อสาร การใบ้
        public int MindGame;     // 0..100: จิตวิทยา บลัฟ อ่านใจ
        public int DomainSkill;  // 0..100: ค่าทักษะหลักของเกมที่กำลังเล่น
        public int DifficultyStars; // 1..5 ดาว

        public NpcPlaystyle Playstyle;
        public bool IsRomanticOrWarm;
        public bool IsRivalOrTense;
        public bool PrefersAbstractHints; // MBTI N
        public bool IsTerseIntrovert;     // MBTI I + quiet/shy
        public float BluffChance;         // 0..0.85
        public float MercyChance;         // 0..0.70
        public float TiltSensitivity;     // 0..1.0

        public readonly List<string> TraitBadgeKeys = new List<string>();
        public readonly HashSet<string> Traits = new HashSet<string>();
        public string Mbti = "";
        public string IntroLine = "";      // บทเปิดเกมที่อ้างประวัติคู่เรา (ว่าง = ใช้บทตามนิสัย)
        public bool Trained;               // แพ้ผู้เล่นติดกันแล้วไปซุ่มซ้อมมา (ฝีมือเกมนี้ +4 ต่อครั้งที่แพ้ติด สูงสุด +12)
    }

    /// <summary>
    /// สมองประเมินบุคลิก ทักษะ บทพูดโต้ตอบสด และอีเวนต์วัดใจกลางเกมของ NPC
    /// </summary>
    public static class MinigameNpcBrain
    {
        public static NpcMinigameProfile BuildProfile(GameState state, Student s, Relation rel, SocialCatalog.ActivityDef act, MinigameKind kind)
        {
            var p = new NpcMinigameProfile
            {
                Mbti = string.IsNullOrEmpty(s.mbti) ? "ISFJ" : s.mbti.ToUpperInvariant()
            };

            foreach (var t in PeopleSystem.EffectiveTraitsOf(state, s))
                if (!string.IsNullOrEmpty(t)) p.Traits.Add(t);

            string grp = (s.group >= 0 && s.group < CreationCatalog.Groups.Length)
                ? CreationCatalog.Groups[s.group]
                : "ordinary";
            string club = s.club ?? "";
            bool hasE = p.Mbti.Contains("E");
            bool hasI = p.Mbti.Contains("I");
            bool hasN = p.Mbti.Contains("N");
            bool hasT = p.Mbti.Contains("T");
            bool hasF = p.Mbti.Contains("F");
            bool hasJ = p.Mbti.Contains("J");
            bool hasP = p.Mbti.Contains("P");

            int Apt(int idx) => (s.aptitudes != null && idx >= 0 && idx < s.aptitudes.Length) ? s.aptitudes[idx] : 0;
            // GameCatalog.Subjects: 0=thai 1=math 2=science 3=social 4=english 5=health 6=arts 7=career
            int aptThai = Apt(0), aptMath = Apt(1), aptSci = Apt(2), aptSoc = Apt(3), aptEng = Apt(4), aptPe = Apt(5), aptArt = Apt(6);

            // 1) Reflex (จังหวะ/กีฬา)
            int reflex = 42 + aptPe * 16 + (s.grade - 1) * 3;
            if (p.Traits.Contains("sporty")) reflex += 18;
            if (p.Traits.Contains("hyper") || p.Traits.Contains("health_nut")) reflex += 10;
            if (p.Traits.Contains("hands_on") || p.Traits.Contains("quick_witted")) reflex += 9;
            if (p.Traits.Contains("lazy") || p.Traits.Contains("sleepy") || p.Traits.Contains("clumsy")) reflex -= 14;
            if (ContainsAny(club, "sport", "ball", "badminton", "pingpong", "basket", "run", "dance", "cheer", "martial", "swim")) reflex += 14;
            if (grp == "jock" || grp == "athlete" || grp == "sport") reflex += 12;
            reflex += (s.mood - 50) / 5 - Math.Max(0, s.stress - 60) / 4;
            p.Reflex = Clamp(reflex, 15, 96);

            // 2) Tactics (ตรรกะ/กลยุทธ์)
            int tactics = 28 + (int)(s.study * 0.48f) + aptMath * 12 + aptSci * 8 + (s.grade - 1) * 2;
            if (hasT) tactics += 8;
            if (hasJ) tactics += 6;
            if (p.Traits.Contains("planner") || p.Traits.Contains("theorist") || p.Traits.Contains("meticulous")) tactics += 12;
            if (p.Traits.Contains("calm") || p.Traits.Contains("patient") || p.Traits.Contains("observant")) tactics += 8;
            if (p.Traits.Contains("nerd") || p.Traits.Contains("gamer") || p.Traits.Contains("quick_witted")) tactics += 8;
            if (ContainsAny(club, "chess", "board", "math", "robot", "code", "science", "debate")) tactics += 12;
            if (grp == "nerd") tactics += 8;
            tactics -= Math.Max(0, s.stress - 65) / 3;
            p.Tactics = Clamp(tactics, 15, 96);

            // 3) WordSense (ภาษา/สื่อสาร)
            int word = 34 + (int)(s.study * 0.32f) + aptThai * 10 + aptEng * 8 + aptArt * 8 + aptSoc * 6;
            if (hasE) word += 8;
            if (hasN) word += 6;
            if (p.Traits.Contains("expressive") || p.Traits.Contains("talkative") || p.Traits.Contains("sociable")) word += 12;
            if (p.Traits.Contains("funny") || p.Traits.Contains("quick_witted") || p.Traits.Contains("bookworm")) word += 10;
            if (p.Traits.Contains("artsy") || p.Traits.Contains("curious")) word += 7;
            if (p.Traits.Contains("quiet") || p.Traits.Contains("shy")) word -= 10;
            if (ContainsAny(club, "drama", "debate", "art", "music", "book", "media", "mc")) word += 12;
            p.WordSense = Clamp(word, 18, 96);

            // 4) MindGame (จิตวิทยา/บลัฟ)
            int mind = 38 + (hasE ? 7 : 0) + (hasT ? 6 : 0) + (hasP ? 6 : 0) + s.grade * 2;
            if (p.Traits.Contains("sly") || p.Traits.Contains("quick_witted") || p.Traits.Contains("observant")) mind += 14;
            if (p.Traits.Contains("funny") || p.Traits.Contains("confident") || p.Traits.Contains("competitive")) mind += 9;
            if (s.bullyArchetype == 1 || s.bullyArchetype == 2 || s.bullyArchetype == 4) mind += 12;
            if (s.cliqueRole == "leader" || s.cliqueRole == "core") mind += 6;
            if (p.Traits.Contains("honest") || p.Traits.Contains("naive") || p.Traits.Contains("shy")) mind -= 12;
            p.MindGame = Clamp(mind, 15, 96);

            // ความสัมพันธ์พิเศษและเคมี
            bool dating = RomanceSystem.IsDating(state, s.id);
            bool crush = s.crushId == state.player.studentId;
            p.IsRomanticOrWarm = dating || crush || (rel != null && rel.close >= 65 && rel.trust >= 55);
            p.IsRivalOrTense = (rel != null && (rel.respectStatus == "worthy_rival" || rel.closeStatus == "frenemy" || rel.conflictCount >= 2))
                || s.bullyArchetype > 0;

            p.PrefersAbstractHints = hasN;
            p.IsTerseIntrovert = hasI && (p.Traits.Contains("quiet") || p.Traits.Contains("shy") || p.Traits.Contains("calm"));

            // เลือกสไตล์การเล่นหลัก 1 ใน 5 (หรือ Balanced)
            int scBluff = (p.Traits.Contains("sly") ? 3 : 0) + (p.Traits.Contains("funny") ? 2 : 0) + (s.bullyArchetype > 0 ? 3 : 0) + (hasE && hasP ? 2 : 0);
            int scStrat = (p.Traits.Contains("planner") ? 3 : 0) + (p.Traits.Contains("theorist") ? 3 : 0) + (p.Traits.Contains("meticulous") ? 2 : 0) + (hasT && hasJ ? 3 : 0) + (s.study >= 75 ? 2 : 0);
            int scComp = (p.Traits.Contains("competitive") ? 4 : 0) + (p.Traits.Contains("confident") ? 2 : 0) + (p.Traits.Contains("sporty") ? 2 : 0) + (p.IsRivalOrTense ? 2 : 0) + (hasE && hasT ? 2 : 0);
            int scGent = (p.Traits.Contains("kind") ? 3 : 0) + (p.Traits.Contains("considerate") ? 3 : 0) + (p.Traits.Contains("patient") ? 2 : 0) + (hasF ? 2 : 0) + (p.IsRomanticOrWarm ? 3 : 0);
            int scChaos = (p.Traits.Contains("hyper") ? 3 : 0) + (p.Traits.Contains("easygoing") ? 2 : 0) + (p.Traits.Contains("cheerful") ? 2 : 0) + (rel != null && rel.closeStatus == "chaotic_duo" ? 4 : 0) + (hasE && hasF && hasP ? 2 : 0);

            int best = 2;
            p.Playstyle = NpcPlaystyle.Balanced;
            void Pick(int sc, NpcPlaystyle st) { if (sc > best) { best = sc; p.Playstyle = st; } }
            Pick(scStrat, NpcPlaystyle.Strategist);
            Pick(scComp, NpcPlaystyle.Competitive);
            Pick(scBluff, NpcPlaystyle.Bluffer);
            Pick(scGent, NpcPlaystyle.Gentle);
            Pick(scChaos, NpcPlaystyle.Chaotic);

            // DomainSkill ของเกมนี้ + โบนัสถ้า NPC ชอบกิจกรรมนี้จริง (FavGroups/FavTraits)
            int favBonus = 0;
            if (act != null)
            {
                foreach (var fg in act.FavGroups) if (fg == grp) { favBonus += 6; break; }
                foreach (var ft in act.FavTraits) if (p.Traits.Contains(ft)) favBonus += 4;
            }
            int rawDomain = DomainFor(p, kind) + favBonus;
            if (s.depressed) rawDomain -= 10;

            // ประวัติคู่เราในเกมนี้ (ActivityMemorySystem): แพ้ติดกันแล้วไปซุ่มซ้อม · เล่นทีไรตีกันเลยจริงจังขึ้น
            var hist = act != null ? ActivityMemorySystem.Stat(rel, act.Id, false) : null;
            bool trained = hist != null && hist.streak >= 2
                && (s.diligence >= 50 || p.Playstyle == NpcPlaystyle.Competitive || p.Playstyle == NpcPlaystyle.Strategist);
            if (trained) rawDomain += Math.Min(12, hist.streak * 4);
            p.Trained = trained;
            if (hist != null && hist.bondLabel == "cursed") p.Playstyle = NpcPlaystyle.Competitive;
            p.DomainSkill = Clamp(rawDomain, 15, 98);
            p.DifficultyStars = Clamp(1 + (p.DomainSkill - 15) / 18, 1, 5);

            // พารามิเตอร์พฤติกรรมระหว่างเล่น
            p.BluffChance = Clamp01(0.18f + (p.MindGame / 140f)
                + (p.Playstyle == NpcPlaystyle.Bluffer ? 0.28f : 0f)
                + (p.Playstyle == NpcPlaystyle.Chaotic ? 0.14f : 0f)
                - (p.Playstyle == NpcPlaystyle.Gentle ? 0.16f : 0f));

            p.MercyChance = Clamp01(0.10f
                + (p.Playstyle == NpcPlaystyle.Gentle ? 0.35f : 0f)
                + (p.IsRomanticOrWarm ? 0.25f : 0f)
                - (p.Playstyle == NpcPlaystyle.Competitive ? 0.22f : 0f));

            p.TiltSensitivity = Clamp01(0.25f
                + (p.Playstyle == NpcPlaystyle.Competitive ? 0.32f : 0f)
                + (p.Playstyle == NpcPlaystyle.Bluffer ? 0.18f : 0f)
                + (s.stress / 180f)
                - (p.Traits.Contains("calm") || p.Traits.Contains("patient") ? 0.25f : 0f));

            // เคยได้น้ำใจจากผู้เล่นในเกมนี้หลายครั้ง: ใจเย็นลงและออมมือให้บ่อยขึ้น · เคยโดนจับบลัฟได้: หลอกน้อยลง
            if (hist != null && hist.mercyGiven >= 2)
            {
                p.TiltSensitivity *= 0.8f;
                p.MercyChance = Clamp01(p.MercyChance + 0.15f);
            }
            if (act != null && ActivityMemorySystem.HasTag(rel, "bluff_busted", act.Id)) p.BluffChance *= 0.6f;

            // บทเปิดเกมอ้างสถิติคู่เรา (แทนป้ายบนหน้าจอ ให้ NPC พูดเอง)
            if (hist != null && kind != MinigameKind.None)
            {
                int you = hist.wins, them = hist.losses;
                if (trained) p.IntroLine = Loc.Get("game.act.intro.trained");
                else if (you + them + hist.draws > 0)
                    p.IntroLine = Loc.Format(them > you ? "game.act.intro.npc_ahead" : you > them ? "game.act.intro.you_ahead" : "game.act.intro.tied", them, you);
            }

            // ป้ายแท็กให้ผู้เล่นเห็นก่อน/ระหว่างเล่น (สูงสุด 3 แท็ก)
            p.TraitBadgeKeys.Add("game.mg.style." + StyleKey(p.Playstyle));
            if (p.DomainSkill >= 72) p.TraitBadgeKeys.Add("game.mg.tag.high_skill");
            else if (p.DomainSkill <= 38) p.TraitBadgeKeys.Add("game.mg.tag.rookie");
            if (p.IsRomanticOrWarm) p.TraitBadgeKeys.Add("game.mg.tag.warm");
            else if (p.IsRivalOrTense) p.TraitBadgeKeys.Add("game.mg.tag.rival");

            return p;
        }

        public static int DomainFor(NpcMinigameProfile p, MinigameKind kind)
        {
            switch (kind)
            {
                case MinigameKind.RpsFlick: return (p.MindGame * 6 + p.Tactics * 4) / 10;
                case MinigameKind.Charades: return p.WordSense;
                case MinigameKind.RubberJump:
                case MinigameKind.Badminton:
                case MinigameKind.MarblePingPong:
                case MinigameKind.LunchHoops: return p.Reflex;
                case MinigameKind.PenBattle:
                case MinigameKind.PaperPlane: return (p.Reflex * 6 + p.Tactics * 4) / 10;
                case MinigameKind.MiniUno: return (p.Tactics * 5 + p.MindGame * 5) / 10;
                case MinigameKind.MiniCheckers: return p.Tactics;
                default: return 50;
            }
        }

        public static string StyleKey(NpcPlaystyle st)
        {
            switch (st)
            {
                case NpcPlaystyle.Bluffer: return "bluffer";
                case NpcPlaystyle.Strategist: return "strategist";
                case NpcPlaystyle.Competitive: return "competitive";
                case NpcPlaystyle.Gentle: return "gentle";
                case NpcPlaystyle.Chaotic: return "chaotic";
                default: return "balanced";
            }
        }

        /// <summary>สร้างคำพูดโต้ตอบสดของ NPC ตามเหตุการณ์ (intro / lead / behind / blunder / win / lose / tease)</summary>
        public static string Line(NpcMinigameProfile p, string eventKey, string npcNick)
        {
            if (eventKey == "intro" && !string.IsNullOrEmpty(p.IntroLine)) return p.IntroLine;
            string style = StyleKey(p.Playstyle);
            string specificKey = $"game.mg.say.{eventKey}.{style}";
            string val = Loc.Get(specificKey);
            if (!string.IsNullOrEmpty(val) && val != specificKey)
                return val.Replace("{0}", npcNick);
            string fallback = $"game.mg.say.{eventKey}.default";
            return Loc.Get(fallback).Replace("{0}", npcNick);
        }

        /// <summary>
        /// จังหวะวัดใจกลางเกม (1 ครั้งต่อเกม): ปรับตามนิสัย NPC ให้ผู้เล่นเลือกวิธีโต้ตอบ
        /// </summary>
        public static DilemmaPrompt BuildMidGameDilemma(NpcMinigameProfile p, MinigameKind kind, string npcNick)
        {
            // หมากฮอส: สายขี้แพ้/ขี้เล่นขอเดินใหม่เมื่อลื่นมือ
            if (kind == MinigameKind.MiniCheckers && (p.Playstyle == NpcPlaystyle.Chaotic || p.Playstyle == NpcPlaystyle.Competitive || p.Playstyle == NpcPlaystyle.Bluffer))
            {
                return new DilemmaPrompt
                {
                    Tag = "undo",
                    Question = Loc.Format("game.mg.dil.undo.q", npcNick),
                    Options = new[]
                    {
                        Loc.Get("game.mg.dil.undo.a0"), // ยอมให้เดินใหม่
                        Loc.Get("game.mg.dil.undo.a1"), // แซวแล้วไม่ให้
                        Loc.Get("game.mg.dil.undo.a2"), // ยึดกติกาเป๊ะ
                    },
                    CloseDelta = new[] { 3, 1, -1 },
                    TrustDelta = new[] { 2, 0, 1 },
                    RespectDelta = new[] { 0, 1, 3 },
                    HappyDelta = new[] { 2, 1, 0 },
                    ReplyLines = new[]
                    {
                        Loc.Get("game.mg.dil.undo.r0"),
                        Loc.Get("game.mg.dil.undo.r1"),
                        Loc.Get("game.mg.dil.undo.r2"),
                    },
                    ReplyMoods = new[] { NpcMoodFx.Happy, NpcMoodFx.Tilted, NpcMoodFx.Smug },
                };
            }

            // สายใจดีหรือกำลังแอบชอบ: แอบออมมือให้ผู้เล่น
            if (p.Playstyle == NpcPlaystyle.Gentle || p.IsRomanticOrWarm)
            {
                return new DilemmaPrompt
                {
                    Tag = "mercy",
                    Question = Loc.Format("game.mg.dil.mercy.q", npcNick),
                    Options = new[]
                    {
                        Loc.Get("game.mg.dil.mercy.a0"), // ขอบคุณพร้อมยิ้มให้
                        Loc.Get("game.mg.dil.mercy.a1"), // บอกให้เล่นเต็มที่เลย
                        Loc.Get("game.mg.dil.mercy.a2"), // แกล้งแซวว่าแอบใจดี
                    },
                    CloseDelta = new[] { 3, 1, 2 },
                    TrustDelta = new[] { 2, 2, 1 },
                    RespectDelta = new[] { 0, 3, 0 },
                    HappyDelta = new[] { 3, 1, 2 },
                    ReplyLines = new[]
                    {
                        Loc.Get("game.mg.dil.mercy.r0"),
                        Loc.Get("game.mg.dil.mercy.r1"),
                        Loc.Get("game.mg.dil.mercy.r2"),
                    },
                    ReplyMoods = new[] { NpcMoodFx.Flustered, NpcMoodFx.Cheering, NpcMoodFx.Flustered },
                };
            }

            // สายแข่งขัน/สายปั่น: ท้าเพิ่มเดิมพันความมันส์
            if (p.Playstyle == NpcPlaystyle.Competitive || p.Playstyle == NpcPlaystyle.Bluffer)
            {
                return new DilemmaPrompt
                {
                    Tag = "hype",
                    Question = Loc.Format("game.mg.dil.hype.q", npcNick),
                    Options = new[]
                    {
                        Loc.Get("game.mg.dil.hype.a0"), // รับคำท้าจัดเต็ม!
                        Loc.Get("game.mg.dil.hype.a1"), // แซวกลับขำ ๆ
                        Loc.Get("game.mg.dil.hype.a2"), // ชวนเล่นชิล ๆ พอ
                    },
                    CloseDelta = new[] { 2, 2, 1 },
                    TrustDelta = new[] { 1, 1, 2 },
                    RespectDelta = new[] { 3, 1, -1 },
                    HappyDelta = new[] { 3, 2, 1 },
                    ReplyLines = new[]
                    {
                        Loc.Get("game.mg.dil.hype.r0"),
                        Loc.Get("game.mg.dil.hype.r1"),
                        Loc.Get("game.mg.dil.hype.r2"),
                    },
                    ReplyMoods = new[] { NpcMoodFx.Smug, NpcMoodFx.Happy, NpcMoodFx.Neutral },
                };
            }

            // ค่าเริ่มต้น: จังหวะพลาดแล้วเขิน
            return new DilemmaPrompt
            {
                Tag = "slip",
                Question = Loc.Format("game.mg.dil.slip.q", npcNick),
                Options = new[]
                {
                    Loc.Get("game.mg.dil.slip.a0"), // ปลอบและให้กำลังใจ
                    Loc.Get("game.mg.dil.slip.a1"), // ขำไปด้วยกันแบบเป็นกันเอง
                    Loc.Get("game.mg.dil.slip.a2"), // โฟกัสทำแต้มต่อทันที
                },
                CloseDelta = new[] { 2, 3, 0 },
                TrustDelta = new[] { 3, 1, 0 },
                RespectDelta = new[] { 1, 0, 2 },
                HappyDelta = new[] { 2, 3, 1 },
                ReplyLines = new[]
                {
                    Loc.Get("game.mg.dil.slip.r0"),
                    Loc.Get("game.mg.dil.slip.r1"),
                    Loc.Get("game.mg.dil.slip.r2"),
                },
                ReplyMoods = new[] { NpcMoodFx.Happy, NpcMoodFx.Cheering, NpcMoodFx.Neutral },
            };
        }

        static bool ContainsAny(string hay, params string[] needles)
        {
            if (string.IsNullOrEmpty(hay)) return false;
            string low = hay.ToLowerInvariant();
            for (int i = 0; i < needles.Length; i++)
                if (low.Contains(needles[i])) return true;
            return false;
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
