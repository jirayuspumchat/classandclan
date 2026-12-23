using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.UI;

namespace ClassAndClan.Game
{
    /// <summary>
    /// อาคารชมรม (docs/zone2-3-rooms.md ส่วนที่ 5.2): ทำป้ายที่เอาไปใช้จริง ซ้อมชมรมนอกวันจันทร์ และแวะไปดูชมรมอื่น
    /// </summary>
    public static class ClubZoneSystem
    {
        const string Place = PlaceCatalog.PlaceClubZone;
        public const string Campaign = "campaign", House = "house", Club = "club", Issue = "issue";
        public static readonly string[] Kinds = { Campaign, House, Club, Issue };
        public const int PosterEnergy = 6, PracticeEnergy = 6, VisitEnergy = 3, MaxWorks = 3, MaxQuality = 3, ArtSkill = 45;
        public const int PracticeBond = 2, PracticeClose = 3;

        public static ClubZoneState Get(GameState s)
        {
            if (s?.places == null) return null;
            var st = s.places.clubZone ??= new ClubZoneState();
            st.works ??= new List<PosterWork>();
            return st;
        }

        static int Term(GameState s) => (s.clock.week - 1) / GameCatalog.TermWeeks + 1;

        // ---------- โต๊ะทำป้าย ----------

        /// <summary>คุณภาพป้ายชนิดนี้ที่ดีที่สุดที่เก็บไว้ · 0 = ไม่มี</summary>
        public static int PosterQuality(GameState s, string kind)
            => Get(s)?.works.Where(w => w.kind == kind).Select(w => w.quality).DefaultIfEmpty(0).Max() ?? 0;

        /// <summary>ใช้ป้ายที่ดีที่สุดของชนิดนี้ไป 1 ชิ้น คืนคุณภาพ</summary>
        public static int TakePoster(GameState s, string kind)
        {
            var best = Get(s)?.works.Where(w => w.kind == kind).OrderByDescending(w => w.quality).FirstOrDefault();
            if (best == null) return 0;
            Get(s).works.Remove(best);
            return best.quality;
        }

        public static int PosterCost(GameState s) => PosterEnergy + (RoomActs.Bad(s, RoomSubZone.ClbStorage) ? 1 : 0);

        public static string PosterBlocker(GameState s, string kind)
        {
            switch (kind)
            {
                case Campaign when StudentCouncilSystem.PlayerParty(s) < 0: return "game.clb.why.no_party";
                case Campaign when !StudentCouncilSystem.CampaignOpen(s): return "game.clb.why.no_campaign";
                case House when !SportsSystem.HouseSeason(s): return "game.spo.why.no_season";
                case Club when !HasClub(s): return "game.clb.why.no_club";
                case Issue when SchoolIssueSystem.Hottest(s)?.stage != SchoolIssueSystem.Open: return "game.clb.why.no_issue";
            }
            if (kind != Club && Get(s).works.Count >= MaxWorks) return "game.clb.why.full";
            if (CoopSystem.Count(s, "posterkit") == 0) return "game.clb.why.no_kit";
            return RoomActs.Blocker(s, PosterCost(s), slot: DaySlot.After);
        }

        /// <summary>คนที่ชวนมาช่วยทำป้ายได้วันนี้</summary>
        public static List<Student> Helpers(GameState s)
            => PlaceNpcPresence.Everyone(s, Place).Where(z => PeopleSystem.FindStudentRelation(s, z.id) is { known: true } r && !HostilitySystem.IsHostileRefusing(r) && r.close >= 15)
                .Concat(SocialSystem.ActiveClassmates(s).Where(z => PeopleSystem.FindStudentRelation(s, z.id) is { known: true } r && r.close >= 35 && !HostilitySystem.IsHostileRefusing(r)))
                .GroupBy(z => z.id).Select(g => g.First()).OrderByDescending(z => Handy(z) ? 1 : 0).ThenByDescending(z => PlaceNpcPresence.RankHere(s, z)).ThenBy(z => z.id).Take(5).ToList();

        /// <summary>คนนี้ถนัดงานศิลปะ ช่วยแล้วป้ายสวยขึ้น</summary>
        public static bool Handy(Student z)
            => z != null && (CliqueSystem.GroupNameOf(z) == "artist" || (z.traits != null && (z.traits.Contains("artsy") || z.traits.Contains("meticulous") || z.traits.Contains("perfectionist") || z.traits.Contains("hands_on"))));

        /// <summary>คุณภาพที่จะได้ 1–3 จากทักษะศิลปะ คนช่วย และโซนศิลปะ</summary>
        public static int QualityWith(GameState s, Student helper)
        {
            int q = 1 + (RoomActs.SkillOf(s, "arts") >= ArtSkill ? 1 : 0) + (Handy(helper) ? 1 : 0) + (RoomActs.Good(s, RoomSubZone.ClbArt) ? 1 : 0);
            return Math.Min(q, RoomActs.Bad(s, RoomSubZone.ClbArt) ? 2 : MaxQuality);
        }

        public static RoomOutcome MakePoster(GameState s, string kind, Student helper)
        {
            var o = new RoomOutcome();
            if (PosterBlocker(s, kind) != null) return o;
            int q = QualityWith(s, helper);
            RoomActs.Pay(s, PosterCost(s), 0, DaySlot.After, "clb_poster");
            // ห้องเก็บของเป็นระเบียบ บางครั้งเจอวัสดุเหลือจนไม่ต้องใช้ชุดทำป้าย
            bool saved = RoomActs.Good(s, RoomSubZone.ClbStorage) && RoomActs.Rng(s, "kit", 1).Next(3) == 0;
            if (!saved) CoopSystem.Take(s, "posterkit");
            RoomActs.Tire(s, 2);
            if (helper != null)
            {
                var rel = RoomActs.Meet(s, helper, 3, 1, 0, o);
                SocialSystem.RecordMemory(s, rel, "poster", kind, "", 20, 20, -1, 50, 14, false, "game.clb.mem.poster", "s:" + helper.id);
                if (kind == Campaign && helper.party >= 0 && helper.party != StudentCouncilSystem.PlayerParty(s))
                {
                    helper.stress = RoomActs.Clamp(helper.stress + 8);
                    o.Note = Loc.Format("game.clb.note.rival_helper", GameText.Nick(helper));
                }
            }
            if (saved && o.Note.Length == 0) o.Note = Loc.Get("game.clb.note.kit_saved");
            o.Ok = true;
            if (kind == Club)
            {
                o.Add(LineIconKind.Flag, Loc.Get("game.club.bond.label"), AddBond(s, q));
                o.Text = Loc.Get("game.clb.res.poster_club");
            }
            else
            {
                Get(s).works.Add(new PosterWork { kind = kind, quality = q });
                o.Text = Loc.Format("game.clb.res.poster", Loc.Get("game.clb.poster." + kind + ".name"), Loc.Get("game.clb.quality." + q));
            }
            RoomActs.Finish(s, Place, "clb_poster");
            return o;
        }

        // ---------- ซ้อมชมรมนอกเวลา ----------

        public static bool HasClub(GameState s) => !string.IsNullOrEmpty(s.clubs?.playerClubId) && ClubCatalog.Find(s.clubs.playerClubId) != null;

        static int AddBond(GameState s, int amount)
        {
            var prog = ClubStorySystem.EnsureProgress(s, s.clubs.playerClubId);
            if (prog == null) return 0;
            int before = prog.bond;
            prog.bond = RoomActs.Clamp(before + amount);
            return prog.bond - before;
        }

        /// <summary>โซนที่ชมรมแบบนี้ใช้ซ้อม · null = ห้องไหนก็ได้</summary>
        public static RoomSubZone? ZoneOfClub(ClubCatalog.ClubDef def)
        {
            switch (def?.ActivityKind)
            {
                case "music_stage": case "media": return RoomSubZone.ClbMusic;
                case "academic": case "lab": case "language": case "boardgame": case "politics": return RoomSubZone.ClbMind;
                case "craft_cook": return RoomSubZone.ClbArt;
                default: return null;
            }
        }

        public static int PracticeCost(GameState s)
            => PracticeEnergy + (RoomActs.Bad(s, RoomSubZone.ClbHall) ? 1 : 0) - (StudentCouncilSystem.PolicyActive(s, "club") ? 1 : 0);

        public static string PracticeBlocker(GameState s)
        {
            if (!HasClub(s)) return "game.clb.why.no_club";
            if (s.clock.day == 0) return "game.clb.why.monday";
            return RoomActs.Blocker(s, PracticeCost(s), slot: DaySlot.After, perWeek: "clb_practice");
        }

        /// <summary>เทอมนี้ยังใช้การซ้อมชดเชยคาบที่ขาดได้อีกไหม</summary>
        public static bool CanMakeUp(GameState s)
            => HasClub(s) && s.clubs.absentCount > 0 && s.clubs.attendanceTerm == ClubSystem.CurrentTermNumber(s) && Get(s).makeupTerm != Term(s);

        public static RoomOutcome Practice(GameState s)
        {
            var o = new RoomOutcome();
            if (PracticeBlocker(s) != null) return o;
            var def = ClubCatalog.Find(s.clubs.playerClubId);
            var zone = ZoneOfClub(def);
            int level = zone.HasValue ? RoomActs.Zone(s, zone.Value) : 0;
            RoomActs.Pay(s, PracticeCost(s), 0, DaySlot.After, "clb_practice");
            RoomActs.Tire(s, 3);
            int bond = PracticeBond + (level > 0 ? 1 : level < 0 ? -1 : 0);
            o.Add(LineIconKind.Flag, Loc.Get("game.club.bond.label"), AddBond(s, bond));
            if (level > 0 && !string.IsNullOrEmpty(def.SkillHook)) RoomActs.Skill(s, def.SkillHook, 1, o);
            var mates = ClubSystem.MembersOf(s, def.Id, 30).Where(z => z != null && z.id != s.player.studentId)
                .OrderBy(z => RoomActs.Hash("prac" + z.id + "x" + s.clock.Turn)).Take(2).ToList();
            foreach (var z in mates) RoomActs.Meet(s, z, PracticeClose + (RoomActs.Good(s, RoomSubZone.ClbLounge) ? 1 : 0), 0, 0, o);
            o.Ok = true;
            o.Text = Loc.Get("game.clb.res.practice");
            if (CanMakeUp(s))
            {
                Get(s).makeupTerm = Term(s);
                s.clubs.absentCount--;
                s.clubs.attendedCount++;
                o.Note = Loc.Get("game.clb.note.made_up");
            }
            else if (level < 0) o.Note = Loc.Get("game.clb.note.poor_gear");
            RoomActs.Finish(s, Place, "clb_practice");
            return o;
        }

        // ---------- แวะชมรมอื่น ----------

        public static int VisitCost(GameState s) => VisitEnergy - (RoomActs.Good(s, RoomSubZone.ClbHall) ? 1 : 0);
        public static string VisitBlocker(GameState s) => RoomActs.Blocker(s, VisitCost(s), slot: DaySlot.Lunch);

        /// <summary>ชมรมที่แวะได้วันนี้ ชมรมของคนที่รู้จักหรือติดดาวมาก่อน</summary>
        public static List<(ClubCatalog.ClubDef club, Student friend)> Visits(GameState s)
        {
            var friends = s.relations.Where(r => r != null && r.student >= 0 && r.known && !HostilitySystem.IsHostileRefusing(r))
                .Select(r => (r, z: RoomSceneSystem.StudentById(s, r.student)))
                .Where(x => x.z != null && !SocialSystem.IsGraduatedOrInactive(x.z) && !string.IsNullOrEmpty(x.z.club) && x.z.club != s.clubs?.playerClubId)
                .OrderByDescending(x => (x.r.starred ? 200 : 0) + x.r.close).ThenBy(x => x.z.id);
            var list = new List<(ClubCatalog.ClubDef, Student)>();
            foreach (var (_, z) in friends)
            {
                var def = ClubCatalog.Find(z.club);
                if (def != null && !list.Any(v => v.Item1.Id == def.Id)) list.Add((def, z));
                if (list.Count >= 4) break;
            }
            var rng = RoomActs.Rng(s, "clubs", 2);
            foreach (var def in ClubCatalog.All.Where(d => d.Id != s.clubs?.playerClubId).OrderBy(_ => rng.Next()))
            {
                if (list.Count >= 6) break;
                if (!list.Any(v => v.Item1.Id == def.Id)) list.Add((def, null));
            }
            return list;
        }

        public static RoomOutcome Visit(GameState s, ClubCatalog.ClubDef def, Student friend)
        {
            var o = new RoomOutcome();
            if (def == null || VisitBlocker(s) != null) return o;
            RoomActs.Pay(s, VisitCost(s), 0, DaySlot.Lunch, "clb_visit");
            var members = ClubSystem.MembersOf(s, def.Id, 40).Where(z => z != null && z.id != s.player.studentId && z.id != friend?.id).ToList();
            var fresh = members.Where(z => !(PeopleSystem.FindStudentRelation(s, z.id)?.known ?? false) && z.grade != s.Me.grade)
                .Concat(members).OrderBy(z => (PeopleSystem.FindStudentRelation(s, z.id)?.known ?? false) ? 1 : 0).ThenBy(z => RoomActs.Hash("visit" + z.id + "x" + s.clock.Turn)).FirstOrDefault();
            if (friend != null) RoomActs.Meet(s, friend, 3, 0, 0, o);
            if (fresh != null) RoomActs.Meet(s, fresh, 3, 0, 0, o);
            o.Ok = true;
            o.Text = fresh != null ? Loc.Format("game.clb.res.visit", GameText.Nick(fresh)) : Loc.Get("game.clb.res.visit_quiet");
            var zone = ZoneOfClub(def);
            o.Note = Loc.Get(zone.HasValue && RoomActs.Bad(s, zone.Value) ? "game.clb.trouble." + zone.Value
                : RoomActs.Bad(s, RoomSubZone.ClbHall) ? "game.clb.trouble.ClbHall" : "game.clb.trouble.none");
            RoomActs.Finish(s, Place, "clb_visit");
            return o;
        }
    }
}
