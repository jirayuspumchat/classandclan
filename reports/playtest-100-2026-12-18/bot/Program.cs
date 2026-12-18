using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;

// บอทเล่นเกมอัตโนมัติ: เล่นจริงผ่าน API เดียวกับ UI ทีละเทิร์นจนจบเกม แล้วตรวจ invariant ทุกเทิร์น
public static class Program
{
    static readonly string[] Langs = { "th", "en", "id", "zh-TW", "fil" };
    static readonly string[] Styles = { "studious", "social", "balanced", "lazy", "troublemaker", "chaos" };

    // ---------- บันทึกความผิดปกติ ----------
    sealed class Bucket { public string Cat, Sig; public int Count; public HashSet<int> Runs = new HashSet<int>(); public string Example; }
    static readonly Dictionary<string, Bucket> Issues = new Dictionary<string, Bucket>();
    static int CurRun;
    static void Issue(string cat, string sig, string example)
    {
        string k = cat + "|" + sig;
        if (!Issues.TryGetValue(k, out var b)) Issues[k] = b = new Bucket { Cat = cat, Sig = sig, Example = example };
        b.Count++; b.Runs.Add(CurRun);
    }

    static readonly Dictionary<string, int> ActionOk = new Dictionary<string, int>();
    static readonly Dictionary<string, int> ActionTry = new Dictionary<string, int>();
    static void Tally(string a, bool ok) { ActionTry[a] = ActionTry.GetValueOrDefault(a) + 1; if (ok) ActionOk[a] = ActionOk.GetValueOrDefault(a) + 1; }
    static readonly Dictionary<string, int> FailKeys = new Dictionary<string, int>();
    static void FailKey(string a, string key) { var k = a + " -> " + key; FailKeys[k] = FailKeys.GetValueOrDefault(k) + 1; }

    static bool _selfSeen; static readonly bool Maintain = Environment.GetEnvironmentVariable("CC_MAINTAIN") == "1";
    static void SelfProbe(string where)
    {
        if (S == null || _selfSeen || S.player == null) return;
        int me = S.player.studentId;
        foreach (var r in S.relations) if (r.student == me && r.student >= 0) { _selfSeen = true; Issue("STATE", "relation with self first created by: " + where, "turn " + _turn); return; }
    }
    static bool Try(string where, Action a)
    {
        try { a(); SelfProbe(where); return true; }
        catch (Exception e)
        {
            var frame = (e.StackTrace ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("ClassAndClan")) ?? "";
            frame = Regex.Replace(frame, @" in .*\\", " in ");
            Issue("EXCEPTION", where + ": " + e.GetType().Name + ": " + e.Message + " @ " + frame, "turn " + _turn);
            return false;
        }
    }
    static int _turn; static int _lastGrade; static StreamWriter Trace; static int _traceFeed;

    static readonly Regex RawKey = new Regex(@"\bgame\.[a-z0-9_]+\.[a-z0-9_.]+");
    static readonly Regex Placeholder = new Regex(@"\{\d+(:[^}]*)?\}");
    static readonly Regex RawArg = new Regex(@"(^|\s)(k|n|s|t|r):[A-Za-z0-9_.]+");
    static void CheckText(string where, string text, string key = "")
    {
        if (text == null) { Issue("TEXT", where + " null text " + key, ""); return; }
        if (string.IsNullOrWhiteSpace(text)) { Issue("TEXT", where + " empty text " + key, ""); return; }
        var m = RawKey.Match(text);
        if (m.Success) Issue("TEXT", where + " raw key shown: " + m.Value, Lang + ": " + Trim(text));
        if (Placeholder.IsMatch(text)) Issue("TEXT", where + " unfilled placeholder in " + key, Lang + ": " + Trim(text));
        if (text.Contains("·")) Issue("TEXT", where + " middle dot in " + key, Lang + ": " + Trim(text));
        var ra = RawArg.Match(text);
        if (ra.Success) Issue("TEXT", where + " raw arg token " + ra.Value.Trim() + " in " + key, Lang + ": " + Trim(text));
        if (text.Contains("NaN") || text.Contains("Infinity")) Issue("TEXT", where + " NaN/Infinity in " + key, Lang + ": " + Trim(text));
    }
    static string Trim(string s) => s.Length > 160 ? s.Substring(0, 160) + "…" : s;
    static string Lang = "th";

    // ---------- สรุปต่อรอบ ----------
    sealed class RunResult
    {
        public int Run, Seed; public string Style, Lang, Ending = ""; public int Turns, Grade;
        public int Study, Hap, Health, Money, Conduct, Suspicion, Probation, Friends, Dating;
        public string Club = ""; public int Reports; public double LastGpa = -1; public long Ms;
        public bool Graduated; public int FeedSeen; public int Exceptions; public string Gender = "", Traits = "", Room = "", StartStats = "";
        public int MinHap = 100, MinHealth = 100, MinStudy = 100, MaxMoney; public string Gpas = ""; public string Timeline = ""; public int ZeroHealthTurns; public int FirstZeroHealth = -1; public int DepressedTurns;
    }

    public static int Main(string[] args)
    {
        string repo = "C:/Users/watas/Documents/FlashthinkProject/SchoolStateProject/unity/Assets";
        Environment.SetEnvironmentVariable("CC_RES_DIR", repo + "/Resources");
        Environment.SetEnvironmentVariable("CC_LOC_DIR", repo + "/Resources/Localization");
        int from = args.Length > 0 ? int.Parse(args[0]) : 0;
        int to = args.Length > 1 ? int.Parse(args[1]) : 100;
        string outDir = args.Length > 2 ? args[2] : ".";
        int maxTurns = args.Length > 3 ? int.Parse(args[3]) : 900;
        if (args.Length > 4) Trace = new StreamWriter(args[4], false, new UTF8Encoding(false)) { AutoFlush = true };

        var results = new List<RunResult>();
        for (int run = from; run < to; run++)
        {
            CurRun = run;
            var sw = Stopwatch.StartNew();
            var r = PlayOne(run, maxTurns);
            r.Ms = sw.ElapsedMilliseconds;
            results.Add(r);
            Console.WriteLine($"run {run,3} {r.Style,-12} {r.Lang,-5} turns {r.Turns,4} grade {r.Grade} end '{r.Ending}' study {r.Study} hap {r.Hap} hp {r.Health} $ {r.Money} gpa {r.LastGpa:0.00} club {r.Club} {r.Ms / 1000.0:0.0}s");
        }

        // เขียนผลเป็น TSV ให้รวมภายหลัง
        using (var w = new StreamWriter(Path.Combine(outDir, $"runs_{from}_{to}.tsv"), false, new UTF8Encoding(false)))
        {
            w.WriteLine("run\tseed\tstyle\tlang\tturns\tgrade\tending\tgraduated\tstudy\thap\thealth\tmoney\tconduct\tsuspicion\tprobation\tfriends\tdating\tclub\treports\tgpa\tminHap\tminHealth\tminStudy\tmaxMoney\tfeed\tms\tgpas\tzeroHpTurns\tfirstZeroHp\tdepressedTurns\ttimeline\tgender\ttraits\troom\tstart");
            foreach (var r in results)
                w.WriteLine(string.Join("\t", r.Run, r.Seed, r.Style, r.Lang, r.Turns, r.Grade, r.Ending, r.Graduated, r.Study, r.Hap, r.Health, r.Money, r.Conduct, r.Suspicion, r.Probation, r.Friends, r.Dating, r.Club, r.Reports, r.LastGpa.ToString("0.00"), r.MinHap, r.MinHealth, r.MinStudy, r.MaxMoney, r.FeedSeen, r.Ms, r.Gpas, r.ZeroHealthTurns, r.FirstZeroHealth, r.DepressedTurns, r.Timeline, r.Gender, r.Traits, r.Room, r.StartStats));
        }
        using (var w = new StreamWriter(Path.Combine(outDir, $"issues_{from}_{to}.tsv"), false, new UTF8Encoding(false)))
        {
            foreach (var b in Issues.Values.OrderBy(b => b.Cat).ThenByDescending(b => b.Count))
                w.WriteLine(string.Join("\t", b.Cat, b.Count, b.Runs.Count, string.Join(",", b.Runs.Take(12)), b.Sig.Replace("\t", " ").Replace("\n", " "), (b.Example ?? "").Replace("\t", " ").Replace("\n", " ")));
        }
        using (var w = new StreamWriter(Path.Combine(outDir, $"actions_{from}_{to}.tsv"), false, new UTF8Encoding(false)))
        {
            foreach (var kv in ActionTry.OrderBy(k => k.Key)) w.WriteLine(kv.Key + "\t" + kv.Value + "\t" + ActionOk.GetValueOrDefault(kv.Key));
            w.WriteLine("---");
            foreach (var kv in FailKeys.OrderByDescending(k => k.Value)) w.WriteLine(kv.Key + "\t" + kv.Value);
        }
        Console.WriteLine("issues: " + Issues.Count);
        return 0;
    }

    static CharacterData MakeCharacter(Random rng, int run)
    {
        var c = CharacterData.CreateDefault();
        bool male = rng.Next(2) == 0;
        c.gender = male ? "male" : "female";
        c.firstName = male ? "ภูมิ" : "พลอย"; c.lastName = "ทดสอบ"; c.nickname = male ? "ภูมิ" : "พลอย";
        c.groupPoints = new int[CreationCatalog.Groups.Length];
        c.groupPoints[rng.Next(c.groupPoints.Length)] = 6;
        var all = CreationCatalog.AllTraits.ToList();
        c.traits = all.OrderBy(_ => rng.Next()).Take(4 + rng.Next(3)).ToList();
        c.zodiacGuide = SocialCatalog.ZodiacIds[rng.Next(SocialCatalog.ZodiacIds.Length)];
        c.blood = new[] { "A", "B", "O", "AB" }[rng.Next(4)];
        c.birthDay = 1 + rng.Next(28); c.birthMonth = 1 + rng.Next(12);
        c.school = ClassAndClan.School.SchoolSettings.CreateDefault();
        return c;
    }

    static GameState S;
    static Random R;
    static string Style;
    static HashSet<FeedEntry> SeenFeed;
    static RunResult Res;

    static RunResult PlayOne(int run, int maxTurns)
    {
        Style = Styles[run % Styles.Length];
        Lang = Langs[(run / Styles.Length) % Langs.Length];
        Loc.SetLanguage(Lang);
        R = new Random(1000 + run * 7919);
        Res = new RunResult { Run = run, Style = Style, Lang = Lang, Seed = 5000 + run * 37 };
        SeenFeed = new HashSet<FeedEntry>(ReferenceEqualityComparer.Instance);
        _turn = 0; _lastGrade = -99; _selfSeen = false;
        GameState state = null;
        if (!Try("Generate", () => { state = WorldGenerator.Generate(MakeCharacter(R, run), Res.Seed); })) return Res;
        S = state;
        // จัดห้อง: สุ่มตามโอกาสจริงของ PlacementScreen
        Try("Place", () =>
        {
            var odds = ClassPlacement.RandomOdds(S.character);
            int room = ClassPlacement.Roll(odds, R);
            ClassPlacement.RecordRandom(S, room, odds);
            WorldGenerator.Place(S, room);
        });
        if (!S.placed) Issue("STATE", "placed flag false after Place()", "");
        Res.Gender = S.character.gender; Res.Traits = string.Join(",", S.character.traits);
        Res.Room = (S.MyRoom?.number ?? -1) + "/" + (S.MyRoom?.kind ?? "") + "/" + (S.Me?.trackId ?? "");
        Res.StartStats = $"study {S.player.study} hap {S.player.happiness} hp {S.player.health} money {S.player.money}";

        int lastTurn = S.clock.Turn;
        int stuckSame = 0;
        while (true)
        {
            _turn = S.clock.Turn;
            if (S.player.ended || (S.study != null && S.study.graduated)) break;
            if (_turn >= maxTurns) { Issue("FLOW", "game did not end within " + maxTurns + " turns", "week " + S.clock.week); break; }

            ResolvePending("start");
            PlayTurn();
            ResolvePending("after-actions");
            CheckInvariants("pre-advance");
            ScanFeed();

            // ปุ่มเดินวันของ UI: เหตุการณ์ในห้องเรียนก่อน แล้วค่อยเดิน
            bool rolled = false;
            Try("ClassroomEventSystem.TryRoll", () => rolled = ClassroomEventSystem.TryRoll(S));
            if (rolled) ResolveClassEvent();
            int before = S.clock.Turn;
            Try("TurnEngine.Advance", () => TurnEngine.Advance(S));
            if (S.player.ended || S.study.graduated) { ScanFeed(); break; }
            if (Maintain && S.clock.day == 0) Try("maintain", () =>
            {
                var inv = RoomItemSystem.Ensure(S);
                foreach (var x in inv.items) { x.causes.Clear(); x.condition = 90; foreach (var u in x.units) { u.causes.Clear(); u.condition = 90; } }
            });
            if (S.clock.Turn != before + 1)
            {
                Issue("FLOW", "Advance moved clock by " + (S.clock.Turn - before), "turn " + before);
                if (S.clock.Turn == before && ++stuckSame > 3) break;
            }
            ScanFeed();
            CheckInvariants("post-advance");
            if (S.player.health <= 0) { Res.ZeroHealthTurns++; if (Res.FirstZeroHealth < 0) Res.FirstZeroHealth = S.clock.Turn; }
            if (S.player.depressed) Res.DepressedTurns++;
            if (Trace != null)
            {
                var pp = S.player;
                int clean = RoomPillarSystem.ZoneScore(S, RoomSubZone.Cleaning), util = RoomPillarSystem.ZoneScore(S, RoomSubZone.Utilities);
                var keys = S.feed.Skip(_traceFeed).Select(e => e.key.Replace("game.", "")).ToList(); _traceFeed = S.feed.Count;
                Trace.WriteLine($"{S.clock.Turn}\tw{S.clock.week}d{S.clock.day}\thap {pp.happiness}\thp {pp.health}\tfat {pp.fatigue}\tstudy {pp.study}\tE {pp.energyMax}\tdep {pp.depressed}\tcrit {pp.critHapStreak}\tclean {clean}\tutil {util}\tiso {S.social.socialIsolationStreak}\tburn {S.social.burnoutActive}\ttasks {S.study.tasks.Count}\t{string.Join(",", keys)}");
            }
            int g = S.MyRoom?.grade ?? -1;
            if (g != _lastGrade) { Res.Timeline += "g" + g + "@" + S.clock.Turn + " "; _lastGrade = g; }
        }

        // หน้าจบ ม.6: ฉากหัวใจวันจบ
        if (S.study.graduated)
        {
            bool q = false;
            Try("TryQueueGraduationFinale", () => q = RomanceSystem.HasPendingScene(S) || RomanceSystem.TryQueueGraduationFinale(S));
            if (q) ResolveRomance();
        }
        ScanFeed();

        var p = S.player;
        Res.Turns = S.clock.Turn; Res.Grade = S.MyRoom?.grade ?? -1;
        Res.Ending = p.ended ? p.endingId : (S.study.graduated ? "graduated(study)" : "unfinished");
        Res.Graduated = S.study.graduated;
        Res.Study = p.study; Res.Hap = p.happiness; Res.Health = p.health; Res.Money = p.money; Res.Conduct = p.conduct;
        Res.Suspicion = p.suspicion; Res.Probation = p.probationPoints;
        Res.Friends = S.relations.Count(x => x.student >= 0 && x.close >= 60);
        Res.Dating = S.romance?.links?.Count(l => l.stage == "dating") ?? 0;
        Res.Club = S.clubs?.playerClubId ?? "";
        Res.Reports = S.study.reports?.Count ?? 0;
        var last = S.study.reports?.LastOrDefault();
        if (last != null) Res.LastGpa = last.gpaX100 / 100.0;
        Res.Gpas = string.Join(" ", (S.study.reports ?? new List<TermReport>()).Select(x => "T" + x.term + "=" + (x.gpaX100 / 100.0).ToString("0.00")));
        return Res;
    }

    // ================= การตัดสินใจรายเทิร์น =================
    static int Budget() => Style switch { "lazy" => 0, "chaos" => 14, _ => 10 };

    static void PlayTurn()
    {
        if (Style == "lazy" && R.Next(10) > 0) return; // ขี้เกียจเกือบสุด ให้ระบบ auto ทำงานแทน
        Clubs();
        int n = Budget();
        for (int i = 0; i < n; i++)
        {
            if (S.player.ended || S.study.graduated) return;
            string a = PickAction();
            DoAction(a);
            ResolvePending("mid-" + a);
        }
    }

    static string PickAction()
    {
        string[] pool = Style switch
        {
            "studious" => new[] { "task", "task", "task", "prestudy", "review", "place", "talk", "clinic" },
            "social" => new[] { "talk", "talk", "talk", "activity", "gift", "place", "task", "clique", "confess" },
            "balanced" => new[] { "task", "task", "talk", "talk", "activity", "place", "prestudy", "clique", "confess" },
            "troublemaker" => new[] { "negtalk", "bully", "talk", "task", "place", "apologize", "activity" },
            "chaos" => new[] { "task", "prestudy", "review", "clinic", "talk", "activity", "gift", "place", "clique", "negtalk", "bully", "apologize", "confess", "breakup", "found_clique", "tutor", "copy", "hint", "grace", "teacher" },
            _ => new[] { "task" },
        };
        return pool[R.Next(pool.Length)];
    }

    static List<Student> Mates()
    {
        List<Student> l = null;
        Try("ActiveClassmates", () => l = SocialSystem.ActiveClassmates(S));
        return l ?? new List<Student>();
    }
    static Student RandMate()
    {
        var l = Mates();
        if (l.Count == 0) return null;
        // ชอบคนที่รู้จักแล้ว 60%
        if (R.Next(10) < 6)
        {
            var known = l.Where(s => S.relations.Any(r => r.student == s.id && r.known)).ToList();
            if (known.Count > 0) return known[R.Next(known.Count)];
        }
        return l[R.Next(l.Count)];
    }

    static void DoAction(string a)
    {
        var st = S.study;
        switch (a)
        {
            case "task":
            {
                var tasks = st.tasks.Where(t => !t.waitingGrade).ToList();
                if (tasks.Count == 0) { Tally(a + ":none", true); return; }
                var t = tasks.OrderBy(x => x.dueWeek * 3 + x.dueDay).First();
                StudyPlan.TaskResult res = default;
                bool useMain = R.Next(3) == 0;
                if (t.kind == "homework" && t.hwFormat == "mcq" && R.Next(2) == 0)
                    Try("SubmitQuizHomework", () => res = StudyPlan.SubmitQuizHomework(S, t.id, R.Next(4), R.Next(4), useMain));
                else if (t.kind == "homework" && t.hwFormat == "decision" && R.Next(2) == 0)
                    Try("SubmitHomeworkDecision", () => res = StudyPlan.SubmitHomeworkDecision(S, t.id, R.Next(0, 5), "", useMain));
                else if (t.kind == "redo" && t.isRemedial && R.Next(2) == 0)
                    Try("SubmitRemedialQuiz", () => res = StudyPlan.SubmitRemedialQuiz(S, t.id, R.Next(0, 6), 5, useMain));
                else
                    Try("TryDoTask", () => res = StudyPlan.TryDoTask(S, t.id, useMain));
                Tally("task:" + t.kind, res.Ok);
                if (!res.Ok) FailKey("task:" + t.kind, res.Key);
                else if (!string.IsNullOrEmpty(res.Key) && Loc.Get(res.Key) == res.Key) Issue("TEXT", "task result key missing: " + res.Key, Lang);
                break;
            }
            case "prestudy":
            {
                int subj = R.Next(GameCatalog.Subjects.Length);
                StudyPlan.TaskResult res = default;
                Try("TryPreStudyUnit", () => res = StudyPlan.TryPreStudyUnit(S, subj, R.Next(2) == 0));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Key);
                break;
            }
            case "review":
            {
                int subj = R.Next(GameCatalog.Subjects.Length);
                StudyPlan.TaskResult res = default;
                Try("TryExamReview", () => res = StudyPlan.TryExamReview(S, subj, R.Next(2) == 0));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Key);
                break;
            }
            case "clinic":
            {
                int subj = R.Next(GameCatalog.Subjects.Length);
                StudyPlan.TaskResult res = default;
                Try("TryTeacherClinic", () => res = StudyPlan.TryTeacherClinic(S, subj));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Key);
                break;
            }
            case "hint":
            {
                int subj = R.Next(GameCatalog.Subjects.Length);
                StudyPlan.TaskResult res = default;
                Try("TryAskTeacherExamHint", () => res = StudyPlan.TryAskTeacherExamHint(S, subj));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Key);
                break;
            }
            case "grace":
            {
                var t = st.tasks.FirstOrDefault();
                if (t == null) return;
                StudyPlan.TaskResult res = default;
                Try("TryAskTeacherGrace", () => res = StudyPlan.TryAskTeacherGrace(S, t.id));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Key);
                break;
            }
            case "copy":
            {
                var t = st.tasks.FirstOrDefault(x => x.kind == "homework");
                var m = RandMate();
                if (t == null || m == null) return;
                StudyPlan.TaskResult res = default;
                Try("TryCopyHomework", () => res = StudyPlan.TryCopyHomework(S, m.id, t.id));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Key);
                break;
            }
            case "tutor":
            {
                var m = RandMate(); if (m == null) return;
                StudyPlan.TaskResult res = default;
                Try("TryTutorWithFriend", () => res = StudyPlan.TryTutorWithFriend(S, m.id, R.Next(GameCatalog.Subjects.Length)));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Key);
                break;
            }
            case "talk":
            {
                var m = RandMate(); if (m == null) return;
                var topics = SocialCatalog.RegularTopics.Where(t => string.IsNullOrEmpty(t.SubKind)).ToList();
                var topic = topics[R.Next(topics.Count)];
                SocialSystem.TalkOutcome o = default;
                bool ok = Try("ExecuteTalk", () => o = SocialSystem.ExecuteTalk(S, m, topic.Id, "", R.Next(0, 101), R.Next(0, 101), -1, 50));
                Tally(a, ok);
                break;
            }
            case "activity":
            {
                var m = RandMate(); if (m == null) return;
                var acts = SocialCatalog.InSchoolActivities.Concat(SocialCatalog.OutSchoolActivities).ToList();
                var act = acts[R.Next(acts.Count)];
                if (S.player.money < 50 && Style != "chaos") return;
                PeopleSystem.InteractResult res = default;
                Try("TryScheduleActivity", () => res = SocialSystem.TryScheduleActivity(S, m, act.Id));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Message);
                break;
            }
            case "gift":
            {
                if (SocialCatalog.Items.Length == 0) { Tally("gift:no-items", true); return; }
                break;
            }
            case "teacher":
            {
                if (S.world.teachers.Count == 0) return;
                var t = S.world.teachers[R.Next(S.world.teachers.Count)];
                var ids = new[] { "greet", "talk", "ask", "help", "consult" };
                PeopleSystem.InteractResult res = default;
                string id = ids[R.Next(ids.Length)];
                Try("TryInteractTeacher", () => res = PeopleSystem.TryInteractTeacher(S, t, id));
                Tally(a + ":" + id, res.Ok); if (!res.Ok) FailKey(a + ":" + id, res.Message);
                break;
            }
            case "place": DoPlace(); break;
            case "clique":
            {
                var cl = S.social?.cliques;
                if (cl == null || cl.Count == 0) return;
                var c = cl[R.Next(cl.Count)];
                CliqueSystem.CliqueActionResult res = default;
                Try("TryJoinClique", () => res = CliqueSystem.TryJoinClique(S, c.id, R.Next(2) == 0));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Message);
                break;
            }
            case "found_clique":
            {
                var ms = Mates().Where(s => S.relations.Any(r => r.student == s.id && r.close >= 40)).Take(3).Select(s => s.id).ToList();
                CliqueSystem.CliqueActionResult res = default;
                Try("TryFoundCustomClique", () => res = CliqueSystem.TryFoundCustomClique(S, "Bot" + R.Next(100), "ordinary", ms));
                Tally(a, res.Ok); if (!res.Ok) FailKey(a, res.Message);
                break;
            }
            case "negtalk":
            {
                var m = RandMate(); if (m == null) return;
                var d = HostilityCatalog.NegativeTalks[R.Next(HostilityCatalog.NegativeTalks.Length)];
                HostilitySystem.ActionOutcome o = default;
                Try("DoNegativeTalk", () => o = HostilitySystem.DoNegativeTalk(S, m, d));
                Tally(a, o.Ok);
                break;
            }
            case "bully":
            {
                var m = RandMate(); if (m == null) return;
                var d = HostilityCatalog.BullyActions[R.Next(HostilityCatalog.BullyActions.Length)];
                HostilitySystem.ActionOutcome o = default;
                Try("DoBullyAction", () => o = HostilitySystem.DoBullyAction(S, m, d));
                Tally(a, o.Ok);
                break;
            }
            case "apologize":
            {
                var hurt = S.relations.Where(r => r.student >= 0 && r.lastHurtTurn > S.clock.Turn - 20).ToList();
                if (hurt.Count == 0) return;
                var s = S.world.students[hurt[R.Next(hurt.Count)].student];
                var d = HostilityCatalog.ApologyKinds[R.Next(HostilityCatalog.ApologyKinds.Length)];
                HostilitySystem.ActionOutcome o = default;
                Try("DoApologize", () => o = HostilitySystem.DoApologize(S, s, d));
                Tally(a, o.Ok);
                break;
            }
            case "confess":
            {
                var cands = Mates().Where(s => { bool ok = false; Try("CanConfess", () => ok = RomanceSystem.CanConfess(S, s)); return ok; }).ToList();
                if (cands.Count == 0) return;
                var s = cands[R.Next(cands.Count)];
                RomanceScene sc = null;
                Try("NewCardScene confess", () => sc = RomanceSystem.NewCardScene(S, "confess", s));
                if (sc != null) PlayScene(sc, "confess");
                Tally(a, sc != null);
                break;
            }
            case "breakup":
            {
                var s = Mates().FirstOrDefault(x => { bool ok = false; Try("CanBreakUp", () => ok = RomanceSystem.CanBreakUp(S, x)); return ok; });
                if (s == null || R.Next(5) > 0) return;
                RomanceScene sc = null;
                Try("NewCardScene breakup", () => sc = RomanceSystem.NewCardScene(S, "breakup", s));
                if (sc != null) PlayScene(sc, "breakup");
                Tally(a, sc != null);
                break;
            }
        }
    }

    static void DoPlace()
    {
        var places = PlaceCatalog.Places;
        var place = places[R.Next(places.Length)];
        if (place.Actions == null || place.Actions.Length == 0) return;
        var act = place.Actions[R.Next(place.Actions.Length)];
        List<PlaceOccupant> occ = null;
        Try("GetOccupants", () => occ = PlaceNpcPresence.GetOccupants(S, place.Id));
        PlaceOccupant target = null;
        Try("DefaultTargetFor", () => target = PlaceSystem.DefaultTargetFor(act, occ ?? new List<PlaceOccupant>()));
        bool can = false; string why = "";
        Try("CanRun", () => can = PlaceSystem.CanRun(S, act, target, out why));
        if (!can) { Tally("place:" + act.Id, false); FailKey("place:" + act.Id, why); return; }
        PlaceActionResult res = null;
        Try("PlaceSystem.Run " + act.Id, () => res = PlaceSystem.Run(S, act.Id, target));
        Tally("place:" + act.Id, res?.Ok == true);
        if (res != null && res.Ok)
        {
            if (!string.IsNullOrEmpty(res.Summary)) CheckText("place summary " + act.Id, res.Summary, act.Id);
            foreach (var c in res.Chips) CheckText("place chip " + act.Id, c, act.Id);
        }
        else if (res != null && can) Issue("LOGIC", "PlaceSystem.CanRun true but Run failed: " + act.Id + " -> " + res.ErrorKey, "turn " + _turn);
        // เหตุการณ์สถานที่ที่เด้งตามหลัง
        var pe = S.places?.pendingEvent;
        if (pe != null && pe.Active) ResolvePlaceEvent();
    }

    static void ResolvePlaceEvent()
    {
        var pe = S.places.pendingEvent;
        var spec = PlaceEventSystem.Find(pe.eventId);
        if (spec == null) { Issue("LOGIC", "pending place event without spec " + pe.eventId, ""); return; }
        Try("EventBodyText", () => CheckText("place event body", PlaceEventSystem.EventBodyText(S, pe), pe.eventId));
        var okIdx = Enumerable.Range(0, spec.Choices.Length).Where(i => { bool c = false; string k = ""; Try("CanChoose", () => c = PlaceEventSystem.CanChoose(S, i, out k)); return c; }).ToList();
        if (okIdx.Count == 0) { Issue("LOGIC", "place event with no choosable option: " + pe.eventId, "turn " + _turn); okIdx.Add(0); }
        int pick = okIdx[R.Next(okIdx.Count)];
        PlaceActionResult res = null;
        Try("PlaceEventSystem.ResolveChoice " + pe.eventId, () => res = PlaceEventSystem.ResolveChoice(S, pick));
        if (res != null && !string.IsNullOrEmpty(res.Summary)) CheckText("place event result", res.Summary, pe.eventId);
        if (S.places.pendingEvent != null && S.places.pendingEvent.Active && S.places.pendingEvent.eventId == spec.Id)
            Issue("FLOW", "place event still pending after ResolveChoice: " + spec.Id, "");
    }

    static void Clubs()
    {
        var cs = S.clubs;
        if (cs == null) return;
        bool need = false;
        Try("NeedsRegistrationNow", () => need = ClubSystem.NeedsRegistrationNow(S));
        if (need && Style != "lazy")
        {
            if (cs.renewalPromptPending) Try("ConfirmPriorityRenewal", () => ClubSystem.ConfirmPriorityRenewal(S, R.Next(2) == 0));
            else
            {
                var grade = ClubSystem.PlayerGrade(S);
                var elig = ClubCatalog.EligibleForGrade(grade);
                if (elig.Count > 0)
                {
                    var def = elig[R.Next(elig.Count)];
                    bool ok = false; string fr = "", fd = "";
                    Try("TryEnrollPlayer", () => ok = ClubSystem.TryEnrollPlayer(S, def.Id, out fr, out fd));
                    Tally("club:enroll", ok); if (!ok) FailKey("club:enroll", fr);
                }
            }
        }
        bool canCheck = false;
        Try("CanCheckInToday", () => canCheck = ClubSystem.CanCheckInToday(S));
        if (canCheck && (Style != "troublemaker" || R.Next(3) > 0))
        {
            bool ok = false;
            Try("CheckInToday", () => ok = ClubSystem.CheckInToday(S, out _));
            Tally("club:checkin", ok);
            ClubStoryCatalog.EventDef ev = null;
            Try("UnansweredEvent", () => ev = ClubStorySystem.UnansweredEvent(S));
            if (ev != null && ev.Choices.Count > 0)
            {
                int pick = R.Next(ev.Choices.Count);
                ClubStorySystem.EventResolution res = default;
                Try("ClubStory.ResolveChoice", () => res = ClubStorySystem.ResolveChoice(S, ev, pick));
                Tally("club:story", res.Success);
                ClubStoryCatalog.EventDef again = null;
                Try("UnansweredEvent", () => again = ClubStorySystem.UnansweredEvent(S));
                if (res.Success && again == ev) Issue("FLOW", "club story event still unanswered after success: " + ev.Slot + ev.Index, "");
            }
        }
        if (ClubStorySystem.HasPendingAbsentNotes(S)) Try("ConsumePendingAbsentNotes", () => ClubStorySystem.ConsumePendingAbsentNotes(S));
    }

    // ================= คิวป๊อปอัปตามลำดับของ GameScreen.CheckPendingExamOrReport =================
    static void ResolvePending(string phase)
    {
        for (int guard = 0; guard < 40; guard++)
        {
            if (S.player.ended) return;
            var st = S.study;
            if (InvestigationSystem.HasPending(S))
            {
                var id = HostilityCatalog.DefenseIds[R.Next(HostilityCatalog.DefenseIds.Length)];
                Try("SubmitDefense", () => InvestigationSystem.SubmitDefense(S, id));
                Try("FinishInvestigation", () => InvestigationSystem.FinishInvestigation(S));
                Tally("investigation:" + id, true);
                if (InvestigationSystem.HasPending(S)) { Issue("FLOW", "investigation still pending after Submit+Finish", "turn " + _turn); return; }
                continue;
            }
            if (st.unseenReportTerm > 0) { st.unseenReportTerm = 0; continue; }
            if (ClubStorySystem.HasPendingTermSummary(S))
            {
                Try("BuildTermSummaryText", () => { var t = ClubStorySystem.BuildTermSummaryText(S, S.clubs.pendingTermSummary, out _); CheckText("club term summary", t); });
                ClubStorySystem.DismissTermSummary(S); continue;
            }
            if (st.graduated) return;
            if (st.pendingPromotion != null && st.pendingPromotion.active)
            {
                Try("AutoApplyPendingPromotion", () => GradePromotionSystem.AutoApplyPendingPromotion(S));
                if (st.pendingPromotion != null && st.pendingPromotion.active) { Issue("FLOW", "promotion still pending after AutoApply", ""); return; }
                continue;
            }
            if (st.pendingExamKind != StudyPlan.ExamNone)
            {
                int k = st.pendingExamKind;
                Try("AutoResolvePendingExam", () => StudyPlan.AutoResolvePendingExam(S));
                Tally("exam:" + k, st.pendingExamKind == StudyPlan.ExamNone);
                if (st.pendingExamKind != StudyPlan.ExamNone) { Issue("FLOW", "exam still pending after AutoResolve", ""); return; }
                continue;
            }
            if (ClassroomEventSystem.Pending(S) != null) { ResolveClassEvent(); continue; }
            if (RomanceSystem.HasPendingScene(S)) { if (!ResolveRomance()) return; continue; }
            if (NpcInviteSystem.HasPending(S)) { ResolveInvite(); continue; }
            if (SocialSystem.HasPendingEvent(S)) { ResolveSocialEvent(); continue; }
            if (S.places?.pendingEvent != null && S.places.pendingEvent.Active) { ResolvePlaceEvent(); continue; }
            return;
        }
        Issue("FLOW", "pending queue did not drain in 40 steps (" + phase + ")", "turn " + _turn);
    }

    static void ResolveClassEvent()
    {
        var ev = ClassroomEventSystem.Pending(S);
        if (ev == null) return;
        var def = ClassroomEventSystem.DefOf(ev);
        if (def == null) { Issue("LOGIC", "class event without def", ""); Try("AutoResolvePending", () => ClassroomEventSystem.AutoResolvePending(S)); return; }
        ClassroomEventSystem.Outcome o = null;
        if (def.IsSlider)
        {
            var vals = def.Sliders.Select(_ => R.Next(0, 101)).ToArray();
            Try("ClassEvent.ResolveSliders " + def.Id, () => o = ClassroomEventSystem.ResolveSliders(S, vals));
        }
        else
        {
            var opts = def.Options.Where(op => { bool en = false; Try("OptionEnabled", () => en = ClassroomEventSystem.OptionEnabled(S, ev, op)); return en; }).ToList();
            if (opts.Count == 0) { Issue("LOGIC", "class event with no enabled option: " + def.Id, ""); opts = def.Options.ToList(); }
            var pick = opts[R.Next(opts.Count)];
            Try("ClassEvent.ResolveChoice " + def.Id, () => o = ClassroomEventSystem.ResolveChoice(S, pick));
        }
        Tally("classevent:" + def.Id, o != null);
        if (o != null)
        {
            if (Loc.Get(o.Headline) == o.Headline) Issue("TEXT", "class event headline key missing: " + o.Headline, Lang);
            foreach (var h in o.Highlights) { CheckText("class event hl label", h.Label, def.Id); CheckText("class event hl value", h.Value, def.Id); }
        }
        if (ClassroomEventSystem.Pending(S) == ev) { Issue("FLOW", "class event still pending after resolve: " + def.Id, ""); Try("AutoResolvePending", () => ClassroomEventSystem.AutoResolvePending(S)); }
    }

    static void PlayScene(RomanceScene sc, string tag)
    {
        for (int beat = 0; beat < 8; beat++)
        {
            RomanceSystem.SceneView v = null;
            Try("Romance.ViewOf " + sc.sceneId, () => v = RomanceSystem.ViewOf(S, sc));
            if (v == null) return;
            CheckText("romance title", v.Title, sc.sceneId); CheckText("romance say", v.Say, sc.sceneId);
            foreach (var c in v.Choices) CheckText("romance choice", c.Label, sc.sceneId + "." + c.Id);
            var open = v.Choices.Where(c => c.Block == null).ToList();
            if (open.Count == 0) { Issue("LOGIC", "romance scene with no open choice: " + sc.sceneId + " beat " + beat, "turn " + _turn + " choices " + string.Join(" / ", v.Choices.Select(c => c.Id + "=" + c.Block))); return; }
            var pick = open[R.Next(open.Count)];
            RomanceSystem.SceneOutcome o = null;
            Try("Romance.Choose " + sc.sceneId, () => o = RomanceSystem.Choose(S, sc, pick.Id));
            if (o != null) { Tally("romance:" + sc.sceneId, true); return; }
        }
        Issue("FLOW", "romance scene did not finish in 8 beats: " + sc.sceneId, "");
    }

    static bool ResolveRomance()
    {
        RomanceScene sc = null;
        Try("CurrentScene", () => sc = RomanceSystem.CurrentScene(S));
        if (sc == null) { Issue("FLOW", "HasPendingScene true but CurrentScene null", ""); return false; }
        PlayScene(sc, "pending");
        RomanceScene after = null;
        Try("CurrentScene", () => after = RomanceSystem.CurrentScene(S));
        if (after == sc) { Issue("FLOW", "romance scene still current after outcome: " + sc.sceneId, ""); return false; }
        return true;
    }

    static void ResolveInvite()
    {
        var inv = NpcInviteSystem.Current(S);
        string block = null;
        Try("Invite.BlockReason", () => block = NpcInviteSystem.BlockReason(S, inv));
        bool accept = block == null && (Style == "social" || Style == "balanced" || R.Next(2) == 0);
        int before = S.social.pendingInvites.Count;
        if (accept)
        {
            NpcInviteSystem.InviteResult res = default;
            Try("Invite.Accept " + inv.kind, () => res = NpcInviteSystem.Accept(S, inv));
            Tally("invite:accept:" + inv.kind, true);
        }
        else { Try("Invite.Decline", () => NpcInviteSystem.Decline(S, inv)); Tally("invite:decline", true); }
        if (NpcInviteSystem.Current(S) == inv) { Issue("FLOW", "invite not popped after " + (accept ? "accept" : "decline") + " kind " + inv.kind, ""); NpcInviteSystem.PopCurrent(S); }
    }

    static void ResolveSocialEvent()
    {
        var ev = S.social.pendingEvent;
        var def = SocialCatalog.FindEvent(ev.eventId);
        if (def == null) { Issue("LOGIC", "pending social event without def: " + ev.eventId, ""); ev.active = false; return; }
        var choices = def.Choices.Where(c => { string b = "x"; Try("EventChoiceBlockReason", () => b = SocialSystem.EventChoiceBlockReason(S, ev, c)); return b == null; }).ToList();
        if (choices.Count == 0) { Issue("LOGIC", "social event with every choice blocked: " + def.Id, "turn " + _turn); choices = def.Choices.ToList(); }
        var cid = choices[R.Next(choices.Count)];
        if (Style == "troublemaker" && def.Choices.Length > 0) cid = choices[choices.Count - 1];
        SocialSystem.SocialEventOutcome o = default;
        Try("ResolvePostTurnEvent " + def.Id + "." + cid, () => o = SocialSystem.ResolvePostTurnEvent(S, cid, R.Next(0, 101)));
        Tally("socevent:" + def.Id, true);
        if (o.Headline != null) CheckText("social event headline", o.Headline, def.Id + "." + cid);
        if (!string.IsNullOrEmpty(o.Detail)) CheckText("social event detail", o.Detail, def.Id + "." + cid);
        if (S.social.pendingEvent == ev && ev.active) { Issue("FLOW", "social event still active after resolve: " + def.Id, ""); ev.active = false; }
    }

    // ================= ตรวจ invariant =================
    static void Range(string what, int v, int lo, int hi)
    {
        if (v < lo || v > hi) Issue("RANGE", what + " out of [" + lo + "," + hi + "]", "value " + v + " turn " + _turn);
    }

    static void CheckInvariants(string phase)
    {
        var p = S.player;
        Range("player.study", p.study, 0, 100);
        Range("player.happiness", p.happiness, 0, 100);
        Range("player.health", p.health, 0, 100);
        Range("player.recognition", p.recognition, 0, 100);
        Range("player.conduct", p.conduct, 0, 100);
        Range("player.suspicion", p.suspicion, 0, 100);
        Range("player.probationPoints", p.probationPoints, 0, 5);
        Range("player.fatigue", p.fatigue, 0, 100);
        if (p.money < 0) Issue("RANGE", "player.money negative", "value " + p.money + " turn " + _turn);
        if (p.energy < 0) Issue("RANGE", "player.energy negative (" + phase + ")", "value " + p.energy);
        if (phase == "post-advance" && p.energy > p.energyMax) Issue("RANGE", "energy > energyMax after advance", p.energy + "/" + p.energyMax);
        if (p.energyMax <= 0 && phase == "post-advance") Issue("RANGE", "energyMax <= 0", p.energyMax + " turn " + _turn);
        for (int i = 0; i < p.reputation.Length; i++) Range("player.reputation[" + i + "]", p.reputation[i], 0, 100);
        for (int i = 0; i < p.skills.Length; i++) Range("player.skills[" + i + "]", p.skills[i], 0, 100);
        Res.MinHap = Math.Min(Res.MinHap, p.happiness); Res.MinHealth = Math.Min(Res.MinHealth, p.health);
        Res.MinStudy = Math.Min(Res.MinStudy, p.study); Res.MaxMoney = Math.Max(Res.MaxMoney, p.money);

        // ความสัมพันธ์
        var seenS = new HashSet<int>(); var seenT = new HashSet<int>();
        foreach (var r in S.relations)
        {
            Range("relation.close", r.close, 0, 100); Range("relation.trust", r.trust, 0, 100); Range("relation.respect", r.respect, 0, 100);
            if (r.student >= 0 && !seenS.Add(r.student)) Issue("STATE", "duplicate relation for student", "id " + r.student);
            if (r.teacher >= 0 && !seenT.Add(r.teacher)) Issue("STATE", "duplicate relation for teacher", "id " + r.teacher);
            if (r.student >= S.world.students.Count) Issue("STATE", "relation to non-existent student", "id " + r.student);
            if (r.student == p.studentId) Issue("STATE", "relation with self", "");
        }

        // นักเรียน
        int me = p.studentId;
        var stu = S.world.students;
        for (int i = 0; i < stu.Count; i++)
        {
            var s = stu[i];
            if (s.id != i) { Issue("STATE", "student id != index", s.id + " vs " + i); break; }
            Range("student.mood", s.mood, 0, 100); Range("student.stress", s.stress, 0, 100);
            Range("student.study", s.study, 0, 100);
            if (s.partnerId == s.id) Issue("STATE", "student dating self", "id " + s.id);
            if (s.crushId == s.id) Issue("STATE", "student crush on self", "id " + s.id);
            if (s.partnerId >= 0 && s.partnerId != me)
            {
                if (s.partnerId >= stu.Count) Issue("STATE", "partnerId out of range", "");
                else if (stu[s.partnerId].partnerId != s.id) Issue("STATE", "NPC-NPC partner not mutual", s.id + "->" + s.partnerId + " but back " + stu[s.partnerId].partnerId);
            }
            if (s.partnerId == me)
            {
                var l = S.romance?.links?.FirstOrDefault(x => x.studentId == s.id);
                if (l == null || l.stage != "dating") Issue("STATE", "NPC says partner=player but romance link not dating", "id " + s.id + " stage " + (l?.stage ?? "none"));
            }
            if (s.room == S.world.playerRoom && s.cliqueId > 0 && CliqueSystem.FindClique(S, s.cliqueId) == null)
                Issue("STATE", "student cliqueId points to missing clique", "id " + s.id + " clique " + s.cliqueId);
        }
        if (S.romance?.links != null)
        {
            int datingCount = S.romance.links.Count(l => l.stage == "dating");
            if (datingCount > 1) Issue("STATE", "player dating more than one at once", "count " + datingCount + " turn " + _turn);
            foreach (var l in S.romance.links.Where(l => l.stage == "dating"))
                if (l.studentId >= 0 && l.studentId < stu.Count && stu[l.studentId].partnerId != me)
                    Issue("STATE", "romance link dating but NPC partnerId != player", "id " + l.studentId + " partner " + stu[l.studentId].partnerId);
        }

        // การเรียน
        var st = S.study;
        if (st.tasks.Count > 40) Issue("STATE", "task list > 40 (unbounded growth?)", "count " + st.tasks.Count + " turn " + _turn);
        if (st.tasks.Select(t => t.id).Distinct().Count() != st.tasks.Count) Issue("STATE", "duplicate task ids", "");
        foreach (var t in st.tasks)
        {
            if (t.step < 0 || t.step > t.maxSteps) Issue("STATE", "task step out of range", t.kind + " " + t.step + "/" + t.maxSteps);
            if (t.subject < 0 || t.subject >= GameCatalog.Subjects.Length) if (!t.isActivityRemedial) Issue("STATE", "task subject index out of range", t.kind + " subj " + t.subject);
        }
        if (S.feed.Count > 2000) Issue("STATE", "feed > 2000 entries (unbounded)", "count " + S.feed.Count);

        // ชมรม
        var cs = S.clubs;
        if (cs != null && !string.IsNullOrEmpty(cs.playerClubId) && ClubCatalog.Find(cs.playerClubId) == null)
            Issue("STATE", "player club id not in catalog", cs.playerClubId);
        if (cs != null && cs.absentCount < 0) Issue("RANGE", "club absentCount negative", "");
    }

    static void ScanFeed()
    {
        foreach (var e in S.feed)
        {
            if (!SeenFeed.Add(e)) continue;
            Res.FeedSeen++;
            if (string.IsNullOrEmpty(e.key)) { Issue("TEXT", "feed entry with empty key", ""); continue; }
            string txt = null;
            if (Try("GameText.Feed " + e.key, () => txt = GameText.Feed(S, e)))
                CheckText("feed", txt, e.key);
            if (txt != null && txt == e.key) Issue("TEXT", "feed key missing in loc: " + e.key, Lang);
            if (e.week > S.clock.week + 1) Issue("STATE", "feed entry dated in the future", e.key + " w" + e.week + " now " + S.clock.week);
        }
    }
}
