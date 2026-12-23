using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>กิจกรรมหนึ่งอย่างที่ทำกับเพื่อนคนนี้ได้ โดยใช้ของในห้อง</summary>
    public sealed class RoomMateOption
    {
        public string ItemId = "";
        /// <summary>ชิ้นย่อยของของรายคน (โต๊ะหรือเก้าอี้ของเพื่อนคนนั้น) · -1 = ของส่วนกลาง</summary>
        public int Unit = -1;
        public RoomDamageCatalog.InteractDef Def;
        /// <summary>เข้ากับสิ่งที่เพื่อนกำลังทำอยู่ตอนนี้</summary>
        public bool Fits;
        /// <summary>ทำกับเพื่อนคนนี้ไปแล้วในเทิร์นนี้ (ใช้ภายในตอนจัดเมนู ไม่ส่งออกไปแสดง)</summary>
        internal bool Done;
    }

    /// <summary>
    /// กิจกรรมที่ทำกับเพื่อนแต่ละคนในห้องเรียนของผู้เล่น (docs/classroom-items.md ส่วนที่ 3.7)
    /// ใช้การโต้ตอบกับสิ่งของชุดเดิม (RoomInteractSystem) แต่เลือกเฉพาะอย่างที่ทำกันสองคนได้ และผลลงที่เพื่อนที่เลือก
    /// เพื่อนแต่ละคนได้ไม่เกิน MaxOptions อย่าง ของละอย่าง · อย่างที่เข้ากับสิ่งที่เพื่อนกำลังทำขึ้นก่อน · เทิร์นเดียวกันได้ชุดเดิม อย่างที่ทำกับคนนั้นแล้วหายไปจนถึงเทิร์นหน้า
    /// </summary>
    public static class RoomMateSystem
    {
        public const int MaxOptions = 4;
        /// <summary>เพื่อนที่เกลียดผู้เล่นตั้งแต่ระดับนี้ มีตัวเลือกแกล้งขึ้นมา</summary>
        public const int PrankHateAt = 25;

        enum Rule { Any, OnlyWhenFits, WhenBroken, Prank }

        sealed class Pick
        {
            public readonly string Id;
            public readonly Rule Rule;
            public readonly int MinClose;
            public readonly string[] Doings;
            public Pick(string id, Rule rule, int minClose, params string[] doings) { Id = id; Rule = rule; MinClose = minClose; Doings = doings; }
        }

        static Pick P(string id, params string[] doings) => new Pick(id, Rule.Any, 0, doings);

        /// <summary>การโต้ตอบที่ทำกันสองคนได้จริง คู่กับสิ่งที่เพื่อนกำลังทำ (SchoolRoomsSystem.Activities) ที่ทำให้ขึ้นก่อน</summary>
        static readonly Pick[] Picks =
        {
            // โต๊ะและเก้าอี้ของเพื่อนคนนั้น
            P("peer_desk_cheer_note", "sulk", "cram"),
            P("peer_desk_borrow_notes", "review", "tutor", "study_group", "read"),
            P("peer_desk_help_tidy", "nap", "tidy"),
            P("peer_desk_study_pair", "cram", "review", "study_group", "tutor"),
            P("peer_desk_share_snack", "snack", "sulk", "chat"),
            P("peer_desk_chat_lean", "chat", "gossip", "phone"),
            P("peer_chair_sit_chat", "chat", "gossip", "phone", "sport_talk"),
            P("peer_chair_study_beside", "cram", "review", "study_group"),
            new Pick("peer_chair_swap_seat", Rule.Any, 20, "chat", "gossip"),
            new Pick("peer_chair_check_wobble", Rule.WhenBroken, 0),
            new Pick("peer_desk_hide_pen", Rule.Prank, 0, "prank"),
            new Pick("peer_chair_spin_prank", Rule.Prank, 0, "prank"),
            // ของส่วนกลางของห้อง
            P("board_mindmap", "review", "study_group", "tutor", "draw"),
            P("board_riddle", "chat", "prank", "board_game"),
            P("chalk_share_mate", "draw", "club_prep", "organize"),
            P("geo_tutor_mate", "cram", "tutor", "experiment"),
            P("shrine_pray_with_mate", "cram", "sulk"),
            P("drawer_share_stationery", "draw", "review", "club_prep"),
            P("floor_sit_circle", "gossip", "chat", "make_up"),
            P("floor_board_game", "board_game", "chat", "prank"),
            P("outlet_share_charger", "phone"),
            P("notice_discuss_events", "organize", "club_prep", "sport_talk"),
            P("shelf_recommend_book", "read", "map"),
            P("tray_remind_mate_hw", "phone", "cram"),
            P("fan_chat_under_fan", "nap", "chat", "sport_talk"),
            P("light_photo_corner", "draw", "phone", "sing"),
            new Pick("window_chat_by_sill", Rule.Any, 30, "sulk", "make_up", "argue"),
            P("curtain_prep_movie", "sing", "snack"),
            P("rack_chat_outside", "sport_talk", "gossip"),
            P("pa_discuss_policy", "organize", "argue"),
            P("recycle_invite_eco", "tidy", "snack", "organize"),
            P("trash_take_out_with_mate", "tidy", "snack"),
            P("plant_talk_with_mate", "water_plants", "watch_fish", "sulk"),
            P("fund_suggest_spend", "organize", "map"),
            new Pick("hygiene_share_tissue", Rule.OnlyWhenFits, 0, "sulk", "argue"),
            new Pick("broom_help_duty_mate", Rule.OnlyWhenFits, 0, "tidy"),
            new Pick("mop_help_mate_mop", Rule.OnlyWhenFits, 0, "tidy"),
            new Pick("bucket_help_carry", Rule.OnlyWhenFits, 0, "tidy", "water_plants"),
        };

        /// <summary>กิจกรรมกับคนในห้องสมุด คู่กับสิ่งที่คนนั้นกำลังทำ (PlaceNpcPresence.BuildLibrary: lib_novel lib_focus lib_read)</summary>
        static readonly Pick[] LibraryPicks =
        {
            P("ltext_mate", "lib_focus", "lib_read"),
            P("lfic_recommend", "lib_novel"),
            P("lcomic_share", "lib_novel"),
            P("lskill_talk", "lib_read"),
            P("lmag_match", "lib_read", "lib_novel"),
            P("ltable_mate", "lib_focus", "lib_read"),
            P("ltable_whisper", "lib_novel"),
            P("ltut_board_write", "lib_focus"),
            P("lsofa_chat", "lib_novel"),
            P("lchair_offer", "lib_read"),
            P("lcat_teach", "lib_read"),
            P("lprint_share", "lib_focus"),
            P("lhead_pair", "lib_novel"),
            P("lplug_lend", "lib_focus"),
        };

        public static IEnumerable<string> LibraryTable => LibraryPicks.Select(p => p.Id);

        /// <summary>กิจกรรมกับคนในแล็บ คู่กับสิ่งที่คนนั้นกำลังทำ (PlaceNpcPresence.BuildLab: lab_ep lab_exp)</summary>
        static readonly Pick[] LabPicks =
        {
            P("labbench_mate", "lab_exp"),
            P("labburn_teach", "lab_exp"),
            P("labglass_sort"),
            P("labdraw_lend", "lab_exp"),
            P("labmicro_share", "lab_exp"),
            P("labmeter_teach", "lab_exp"),
            P("labthermo_race"),
            P("labcirc_pair", "lab_exp"),
            P("labpc_mate", "lab_ep", "lab_exp"),
            P("labrobo_team", "lab_exp"),
            P("labhead_pair", "lab_ep"),
            P("labgog_remind", "lab_exp"),
            P("labaid_friend"),
            P("labrule_quiz", "lab_ep"),
        };

        public static IEnumerable<string> LabTable => LabPicks.Select(p => p.Id);

        /// <summary>รหัสการโต้ตอบทั้งหมดในตาราง คู่กับสิ่งที่เพื่อนกำลังทำ (ใช้ตรวจใน SchoolRoomsChecks)</summary>
        public static IEnumerable<(string id, string[] doings)> Table => Picks.Select(p => (p.Id, p.Doings));

        /// <summary>เพื่อนคนนี้อยู่ห้องเดียวกับผู้เล่น จึงทำกิจกรรมในห้องด้วยกันได้</summary>
        public static bool IsClassmate(GameState s, Student friend)
            => s?.world != null && s.player != null && friend != null && friend.id != s.player.studentId && friend.room == s.world.playerRoom;

        public static List<RoomMateOption> Options(GameState s, Student friend)
        {
            var inv = IsClassmate(s, friend) ? RoomItemSystem.EnsureOwn(s) : null;
            return inv == null ? new List<RoomMateOption>() : Build(s, friend, inv, Picks, SchoolRoomsSystem.ActivityOf(s, friend, inv));
        }

        /// <summary>กิจกรรมกับคนที่อยู่ในห้องสมุดตอนนี้ · doingKey = สิ่งที่คนนั้นกำลังทำ (PlaceOccupant.DoingKey)</summary>
        public static List<RoomMateOption> LibraryOptions(GameState s, Student friend, string doingKey)
        {
            var inv = friend == null ? null : RoomItemSystem.EnsureOwn(s, PlaceCatalog.PlaceLibrary);
            return inv == null ? new List<RoomMateOption>() : Build(s, friend, inv, LibraryPicks, (doingKey ?? "").Split('.').Last());
        }

        public static List<RoomMateOption> LabOptions(GameState s, Student friend, string doingKey)
        {
            var inv = friend == null ? null : RoomItemSystem.EnsureOwn(s, PlaceCatalog.PlaceLab);
            return inv == null ? new List<RoomMateOption>() : Build(s, friend, inv, LabPicks, (doingKey ?? "").Split('.').Last());
        }

        static List<RoomMateOption> Build(GameState s, Student friend, RoomInventory inv, Pick[] picks, string doing)
        {
            var list = new List<RoomMateOption>();
            var rel = PeopleSystem.FindStudentRelation(s, friend.id);
            int close = rel != null && rel.known ? rel.close : 0;
            bool prank = doing == "prank" || (rel != null && rel.hate >= PrankHateAt);
            int turn = s.clock.Turn;

            var scored = new List<(RoomMateOption opt, int score)>();
            for (int i = 0; i < picks.Length; i++)
            {
                var pick = picks[i];
                var def = RoomDamageCatalog.InteractAction(pick.Id);
                var item = def == null ? null : inv.items.Find(x => x.id == def.Item);
                if (item == null) continue;
                int unit = -1;
                if (RoomItemSystem.HasUnits(item))
                {
                    unit = def.Scope == "peer" ? item.units.FindIndex(u => u.studentId == friend.id) : -1;
                    if (unit < 0) continue;
                }
                var target = RoomItemSystem.Target(item, unit);
                bool fits = Array.IndexOf(pick.Doings, doing) >= 0;
                // อย่างที่ทำกับคนนี้ไปแล้วยังนับช่องไว้ แล้วค่อยตัดออกตอนท้าย เมนูจึงสั้นลงโดยไม่มีของใหม่เข้ามาแทน
                bool done = RoomInteractSystem.DoneWith(target, turn, pick.Id, friend);
                if (!done)
                {
                    if (target.condition < def.MinCond || close < pick.MinClose) continue;
                    if (pick.Rule == Rule.OnlyWhenFits && !fits) continue;
                    if (pick.Rule == Rule.WhenBroken && !RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(item), target.condition)) continue;
                    if (pick.Rule == Rule.Prank && !prank) continue;
                }
                int score = (int)(Hash(s.seed, turn * 131 + i, friend.id) % 100u) + (fits || pick.Rule == Rule.WhenBroken ? 100 : 0);
                scored.Add((new RoomMateOption { ItemId = item.id, Unit = unit, Def = def, Fits = fits, Done = done }, score));
            }

            var usedItems = new HashSet<string>();
            foreach (var (opt, _) in scored.OrderByDescending(x => x.score).ThenBy(x => x.opt.Def.Id, StringComparer.Ordinal))
            {
                if (!usedItems.Add(opt.ItemId)) continue;
                list.Add(opt);
                if (list.Count >= MaxOptions) break;
            }
            list.RemoveAll(o => o.Done);
            return list;
        }

        static uint Hash(int seed, int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u ^ (uint)a * 40503u ^ (uint)b * 2246822519u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return h;
            }
        }
    }
}
