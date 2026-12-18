using System;
using UnityEngine.UIElements;

namespace ClassAndClan.Game.Minigames
{
    public enum MinigameKind
    {
        None = 0,
        RpsFlick,
        Charades,
        RubberJump,
        PenBattle,
        PaperPlane,
        Badminton,
        MarblePingPong,
        LunchHoops,
        MiniUno,
        MiniCheckers,
    }

    public enum MinigameOutcome
    {
        Skipped = 0,
        Win,
        Draw,
        Loss,
    }

    public enum NpcPlaystyle
    {
        Balanced = 0,
        Bluffer,
        Strategist,
        Competitive,
        Gentle,
        Chaotic,
    }

    public enum NpcMoodFx
    {
        Neutral = 0,
        Happy,
        Smug,
        Shocked,
        Flustered,
        Tilted,
        Cheering,
    }

    /// <summary>
    /// ผลลัพธ์จากมินิเกมที่ส่งกลับเข้า SocialSystem.ResolveActivity
    /// </summary>
    public sealed class MinigameResult
    {
        public MinigameKind Kind;
        public MinigameOutcome Outcome;
        public int PlayerScore;
        public int NpcScore;
        public int RollBonus;
        public int ExtraClose;
        public int ExtraTrust;
        public int ExtraRespect;
        public int ExtraHappy;
        public string HighlightText = "";
        /// <summary>หน้าต่างมินิเกมถูกถอดออกโดยไม่ได้ปิดเอง (ออกจากหน้าเกม ฯลฯ): สรุปผลแบบข้าม แต่ไม่ต้องเปิดการ์ดผลลัพธ์</summary>
        public bool Aborted;
        // ข้อมูลระหว่างเล่นสำหรับความทรงจำกิจกรรม (ActivityMemorySystem)
        public string DilemmaTag = "";     // undo · mercy · hype · slip ("" = ไม่ได้เจอจังหวะวัดใจ)
        public int DilemmaPick = -1;       // ตัวเลือกที่ผู้เล่นกดในจังหวะวัดใจ
        public bool NpcMercy;              // NPC ออมมือให้ (ดีดเบา ถือยางต่ำลง)
        public int PlayerHarsh;            // ผู้เล่นจัดหนักใส่ NPC (เช่น ลง +2/ข้ามตาในอูโน่)

        public static MinigameResult Skipped(MinigameKind kind) => new MinigameResult
        {
            Kind = kind,
            Outcome = MinigameOutcome.Skipped,
        };
    }

    /// <summary>
    /// ตัวกลางให้มินิเกมแต่ละตัวสื่อสารกับ MinigameModal (อัปเดตสกอร์, บับเบิ้ล NPC, จังหวะวัดใจ, จบเกม)
    /// </summary>
    public sealed class MinigameHost
    {
        public readonly GameState State;
        public readonly Student Npc;
        public readonly Relation Rel;
        public readonly SocialCatalog.ActivityDef Activity;
        public readonly NpcMinigameProfile Profile;
        public readonly System.Random Rng;

        public Action<int, int, string> SetScore;
        public Action<string, NpcMoodFx> Say;
        public Action<DilemmaPrompt, Action<int>> ShowDilemma;
        public Action<MinigameResult> Complete;

        public MinigameHost(
            GameState state,
            Student npc,
            Relation rel,
            SocialCatalog.ActivityDef activity,
            NpcMinigameProfile profile,
            System.Random rng)
        {
            State = state;
            Npc = npc;
            Rel = rel;
            Activity = activity;
            Profile = profile;
            Rng = rng;
        }
    }

    public sealed class DilemmaPrompt
    {
        /// <summary>ชนิดเทมเพลต: undo / mercy / hype / slip (เกมใช้ตัดสินผลพิเศษ เช่น หมากฮอสคืนตาเดิน)</summary>
        public string Tag = "";
        public string Question;
        public string[] Options;
        public int[] CloseDelta;
        public int[] TrustDelta;
        public int[] RespectDelta;
        public int[] HappyDelta;
        public string[] ReplyLines;
        public NpcMoodFx[] ReplyMoods;
    }

    public interface IMinigameView
    {
        VisualElement Root { get; }
        void Start();
        void Dispose();
    }

    /// <summary>
    /// ลงทะเบียนกิจกรรมทั้ง 10 เกมที่มีมินิเกมให้เล่นจริง
    /// </summary>
    public static class MinigameRegistry
    {
        public static MinigameKind KindOf(string activityId)
        {
            switch (activityId)
            {
                case "rps_flick": return MinigameKind.RpsFlick;
                case "charades": return MinigameKind.Charades;
                case "rubber_jump": return MinigameKind.RubberJump;
                case "pen_battle": return MinigameKind.PenBattle;
                case "paper_plane": return MinigameKind.PaperPlane;
                case "badminton": return MinigameKind.Badminton;
                case "marble_pingpong": return MinigameKind.MarblePingPong;
                case "lunch_hoops": return MinigameKind.LunchHoops;
                case "uno_cards": return MinigameKind.MiniUno;
                case "checkers": return MinigameKind.MiniCheckers;
                default: return MinigameKind.None;
            }
        }

        public static bool HasMinigame(string activityId) => KindOf(activityId) != MinigameKind.None;
    }
}
