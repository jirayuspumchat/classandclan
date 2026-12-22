using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าจอระบบชุมนุม:
    /// ① แถววิชาชุมนุมในหน้าการเรียน + แบนเนอร์แจ้งเตือนลงทะเบียน/เช็คชื่อวันจันทร์/รอบ Add-Drop สัปดาห์ 2
    /// ② หน้าต่างลงทะเบียนสด: สำรวจ 5 วินาที แล้วจับเวลา 30 วินาที ที่ NPC 3,600 คนทยอยตัดสินใจและกดเข้าชุมนุมแบบเรียลไทม์
    ///    พร้อมหมวด "เหมาะกับคุณ" 5 ชุมนุม, แถบแท็บหมวด (#247), แตะสองครั้งเพื่อยืนยัน, กดค้างดูรายละเอียด,
    ///    ป๊อปอัปถามลงชื่อสำรอง (Waitlist) + ขอขยายโควตาพิเศษ (#237) และระบบเข้าชุมนุมกลางอัตโนมัติเมื่อหมดเวลา
    /// ③ หน้ารายละเอียดชุมนุมปัจจุบัน: สถิติเข้าเรียน 80% (ผ/มผ), ครูที่ปรึกษา, ประธานชมรม, เพื่อนร่วมชุมนุม, ปุ่มเช็คชื่อ/กิจกรรมพิเศษ
    /// </summary>
    public sealed class ClubView
    {
        readonly GameState _state;
        readonly VisualElement _overlayHost;
        readonly Action<Teacher> _inspectTeacher;
        readonly Action<Student> _inspectStudent;
        readonly Action<string> _toast;
        readonly Action _refreshStudy;

        VisualElement _overlay;
        IVisualElementScheduledItem _liveTicker;

        // สถานะการลงทะเบียนสด
        ClubSystem.LiveRegistrationSession _session;
        readonly ClubSystem.RegistrationTapState _tapState = new ClubSystem.RegistrationTapState();
        bool _isAddDrop;
        bool _rushRunning;
        bool _rushPaused;
        float _rushElapsed;
        double _lastTickRealtime;
        string _selectedCategory = "all";
        string _searchText = "";

        // อ้างอิง element รายชุมนุมเพื่ออัปเดตตัวเลขที่นั่งสดแบบไม่รีเซ็ตตำแหน่งสกรอลล์
        readonly Dictionary<string, LiveRowRefs> _liveCards = new Dictionary<string, LiveRowRefs>();
        VisualElement _regSheet;
        VisualElement _closeRegBtn;
        bool _previewRunning;
        int _lastCountdownSec;
        ScrollView _listScroll;
        Label _timerLabel;
        VisualElement _timerFill;
        Label _tickerLabel;
        VisualElement _subDialogHost;

        // อ้างอิงแผ่นรายละเอียด (อัปเดตที่นั่งสดขณะที่เวลายังเดินต่อ)
        string _detailClubId;
        Label _detailSeatsLabel;
        Label _detailFriendsLabel;
        VisualElement _detailCtaBtn;
        Label _detailCtaLabel;

        sealed class LiveRowRefs
        {
            public ClubCatalog.ClubDef Def;
            public VisualElement Row;
            public Label SubLabel;
            public string BaseSubText;
            public bool ReasonShowsFriend;
            public Label FriendLabel;
            public Label ConfirmLabel;
            public VisualElement SeatCol;
            public Label SeatNumLabel;
            public Label SeatSubLabel;
            public int LastCount = -1;
            public bool LastSelected;
            public bool LastFull;
        }

        public ClubView(
            GameState state,
            VisualElement overlayHost,
            Action<Teacher> inspectTeacher,
            Action<Student> inspectStudent,
            Action<string> toast,
            Action refreshStudy)
        {
            _state = state;
            _overlayHost = overlayHost;
            _inspectTeacher = inspectTeacher;
            _inspectStudent = inspectStudent;
            _toast = toast;
            _refreshStudy = refreshStudy;
        }

        /// <summary>กำลังจับเวลาลงทะเบียนอยู่: ปุ่มย้อนกลับปิดหน้านี้ไม่ได้ (ไม่งั้นเปิดใหม่แล้วได้เวลาเต็ม)</summary>
        public bool RushRunning => _rushRunning && _overlay != null;

        public bool CloseOverlay()
        {
            // ปิดระหว่างเวลาสำรวจ: จำเวลาที่ใช้ไปแล้วลงเซฟ เปิดใหม่จะนับต่อ
            if (_previewRunning) SaveQuiet();
            StopLiveTicker();
            _tapState.Clear();
            ClearDetailRefs();
            if (_overlay == null) return false;
            _overlay.RemoveFromHierarchy();
            _overlay = null;
            _regSheet = null;
            _closeRegBtn = null;
            _listScroll = null;
            _timerLabel = null;
            _timerFill = null;
            _tickerLabel = null;
            _subDialogHost = null;
            _liveCards.Clear();
            return true;
        }

        void ClearDetailRefs()
        {
            _detailClubId = null;
            _detailSeatsLabel = null;
            _detailFriendsLabel = null;
            _detailCtaBtn = null;
            _detailCtaLabel = null;
        }

        void StopLiveTicker()
        {
            if (_liveTicker != null)
            {
                _liveTicker.Pause();
                _liveTicker = null;
            }
            _rushRunning = false;
            _rushPaused = false;
            _previewRunning = false;
        }

        // ================= ส่วนแทรกในหน้าการเรียน (StudyView) =================

        /// <summary>แบนเนอร์แจ้งเตือนใน Hero Card เมื่อต้องลงทะเบียน, มีสิทธิ์รุ่นพี่ต่ออายุ, ที่นั่งสำรองหลุดว่าง หรือเปิด Add/Drop W2</summary>
        public VisualElement BuildHeroBannerOrNull()
        {
            var cs = ClubSystem.Ensure(_state);
            if (cs == null) return null;

            if (cs.renewalPromptPending && !string.IsNullOrEmpty(cs.prevYearClubId))
            {
                var btn = Box("cl-banner", "sea");
                btn.name = "cl-banner-renewal";
                btn.Add(EmojiLabel("🎖️", "cl-banner-emoji"));
                var info = Box("cl-banner-info");
                info.Add(Text(Loc.Get("game.club.banner.renewal.title"), "cl-banner-title", "bold"));
                info.Add(Text(Loc.Format("game.club.banner.renewal.sub", ClubCatalog.DisplayName(cs.prevYearClubId)), "cl-banner-sub"));
                btn.Add(info);
                btn.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(btn, OpenRenewalModal);
                return btn;
            }

            if (ClubSystem.NeedsRegistrationNow(_state))
            {
                var btn = Box("cl-banner", "warn");
                btn.name = "cl-banner-register";
                btn.Add(EmojiLabel("⏱️", "cl-banner-emoji"));
                var info = Box("cl-banner-info");
                info.Add(Text(Loc.Get("game.club.banner.register.title"), "cl-banner-title", "bold"));
                info.Add(Text(Loc.Get("game.club.banner.register.sub"), "cl-banner-sub"));
                btn.Add(info);
                btn.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(btn, () => OpenRegistrationModal(isAddDrop: false));
                return btn;
            }

            if (cs.waitlistOfferReady && !string.IsNullOrEmpty(cs.waitlistClubId))
            {
                var btn = Box("cl-banner", "mint");
                btn.name = "cl-banner-waitlist";
                btn.Add(EmojiLabel("🎉", "cl-banner-emoji"));
                var info = Box("cl-banner-info");
                info.Add(Text(Loc.Get("game.club.banner.waitlist.title"), "cl-banner-title", "bold"));
                info.Add(Text(Loc.Format("game.club.banner.waitlist.sub", ClubCatalog.DisplayName(cs.waitlistClubId)), "cl-banner-sub"));
                btn.Add(info);
                btn.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(btn, OpenClubDetailSheet);
                return btn;
            }

            if (ClubSystem.IsAddDropWindowOpen(_state))
            {
                var btn = Box("cl-banner", cs.timedOutToCentral ? "warn" : "sea");
                btn.name = "cl-banner-adddrop";
                btn.Add(EmojiLabel("🔄", "cl-banner-emoji"));
                var info = Box("cl-banner-info");
                info.Add(Text(Loc.Get(cs.timedOutToCentral ? "game.club.banner.central_retry.title" : "game.club.banner.adddrop.title"), "cl-banner-title", "bold"));
                info.Add(Text(Loc.Get(cs.timedOutToCentral ? "game.club.banner.central_retry.sub" : "game.club.banner.adddrop.sub"), "cl-banner-sub"));
                btn.Add(info);
                btn.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(btn, () => OpenRegistrationModal(isAddDrop: true));
                return btn;
            }

            return null;
        }

        /// <summary>แถววิชาชุมนุม (กิจกรรมพัฒนาผู้เรียน) ในส่วนรายวิชาของหน้าการเรียน</summary>
        public VisualElement BuildStudyClubSection()
        {
            var cs = ClubSystem.Ensure(_state);
            var wrap = Box("st-section", "cl-study-section");
            wrap.name = "cl-study-section";

            var head = Box("st-section-head");
            head.Add(Text(Loc.Get("game.club.subject_heading"), "st-section-title", "bold"));
            head.Add(Text(Loc.Format("game.club.pass_rule_short", GameCatalog.ClubPassMinSessions, GameCatalog.ClubSessionsPerTerm), "st-avg-label", "medium"));
            wrap.Add(head);

            var card = Box("st-subj-list");
            var row = Box("st-subj-row", "first", "cl-study-row");
            row.name = "cl-study-row";

            bool hasClub = !string.IsNullOrEmpty(cs.playerClubId);
            var def = hasClub ? ClubCatalog.Find(cs.playerClubId) : null;
            bool canCheck = ClubSystem.CanCheckInToday(_state);
            bool checkedIn = ClubSystem.CheckedInThisWeek(_state);
            bool isStoryDay = ClubStorySystem.HasStoryEventToday(_state);
            bool unanswered = ClubStorySystem.HasUnansweredEventToday(_state);
            bool lockedFail = ClubSystem.IsLockedFailThisTerm(_state);
            int remAbs = ClubSystem.RemainingAbsencesAllowed(_state);
            int pct = ClubSystem.AttendancePercent(_state);

            var icon = Box("st-subj-icon", "cl-icon-bg");
            icon.Add(EmojiLabel(hasClub ? EmojiForClub(def) : "🏫", "st-subj-emoji"));
            if (lockedFail || (canCheck && remAbs <= 1)) icon.Add(Box("st-subj-dot", "warn"));
            else if (canCheck) icon.Add(Box("st-subj-dot"));
            row.Add(icon);

            var main = Box("st-subj-main");
            var line1 = Box("st-subj-line1");
            var nameWrap = Box("st-subj-name-wrap");
            nameWrap.Add(Text(hasClub ? def.LocalizedName : Loc.Get("game.club.unregistered"), "st-subj-name", "bold"));

            // ยังไม่มีชุมนุม: ไม่ใส่ป้าย "ต้องลงทะเบียน" ซ้ำ เพราะชื่อแถวและปุ่มด้านขวาบอกอยู่แล้ว (ป้ายทำให้ชื่อถูกตัด)
            if (!hasClub) { }
            else if (lockedFail)
                nameWrap.Add(Text(Loc.Get("game.club.tag.fail_mp"), "st-subj-tag", "crit", "bold"));
            else if (canCheck && isStoryDay)
                nameWrap.Add(Text(Loc.Get("game.club.tag.event_day"), "st-subj-tag", "bold"));
            else if (checkedIn && _state.clock.day == 0 && ClubSystem.IsActiveClubWeek(ClubSystem.CurrentWeekInTerm(_state)))
                nameWrap.Add(Text(Loc.Get("game.club.tag.checked"), "st-subj-tag", "done", "bold"));
            else if (remAbs <= 1)
                nameWrap.Add(Text(Loc.Get("game.club.tag.risk_mp"), "st-subj-tag", "crit", "bold"));
            line1.Add(nameWrap);

            if (hasClub)
            {
                var scoreBox = Box("st-score-box");
                scoreBox.Add(Text(pct + "%", "st-score-num", "bold"));
                line1.Add(scoreBox);
            }
            main.Add(line1);

            var line2 = Box("st-subj-line2");
            if (hasClub)
            {
                var track = Box("st-score-track");
                var fill = Box("st-score-fill", lockedFail ? "cl-fill-crit" : (cs.attendedCount >= GameCatalog.ClubPassMinSessions ? "cl-fill-pass" : "cl-fill-norm"));
                fill.style.width = Length.Percent(Mathf.Clamp(pct, 0, 100));
                track.Add(fill);
                line2.Add(track);

                string meta = Loc.Format("game.club.att_short", cs.attendedCount, GameCatalog.ClubSessionsPerTerm, remAbs);
                var mTag = Text(meta, "st-subj-mastery", "cl-study-meta");
                if (lockedFail || remAbs <= 1) mTag.AddToClassList("warn");
                line2.Add(mTag);
            }
            else
            {
                line2.Add(Text(Loc.Get("game.club.tap_to_register"), "st-subj-mastery", "cl-study-sub", "warn"));
            }
            main.Add(line2);
            row.Add(main);

            // ปุ่มทางลัดด้านขวา: ลงทะเบียน / เช็กชื่อวันจันทร์ (1📘 ทั้งสัปดาห์ปกติและสัปดาห์มีเหตุการณ์) / ดูรายละเอียด
            if (!hasClub)
            {
                var cta = Box("cl-row-cta", "warn");
                cta.Add(Text(Loc.Get("game.club.btn.register"), "cl-row-cta-txt", "bold"));
                Tap(cta, () => OpenRegistrationModal(isAddDrop: false));
                row.Add(cta);
            }
            else if (unanswered)
            {
                // เช็กชื่อแล้วแต่ยังไม่ได้ตอบเหตุการณ์ (เช่น ปิดเกมกลางคัน) เปิดกลับมาตอบได้ภายในวันจันทร์นี้
                var cta = Box("cl-row-cta", "special");
                cta.Add(Text(Loc.Get("game.club.btn.event_resume"), "cl-row-cta-txt", "bold"));
                Tap(cta, () =>
                {
                    var ev = ClubStorySystem.UnansweredEvent(_state);
                    if (ev != null) OpenStoryEventModal(ev, null);
                });
                row.Add(cta);
            }
            else if (canCheck)
            {
                var cta = Box("cl-row-cta", isStoryDay ? "special" : "ready");
                cta.name = "cl-btn-checkin";
                string label = isStoryDay
                    ? Loc.Format("game.club.btn.event_short", GameCatalog.ClubCheckInStudyCost)
                    : Loc.Format("game.club.btn.checkin_short", GameCatalog.ClubCheckInStudyCost);
                cta.Add(Text(label, "cl-row-cta-txt", "bold"));
                Tap(cta, DoCheckIn);
                row.Add(cta);
            }
            else
            {
                row.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
            }

            Tap(row, () =>
            {
                if (!hasClub) OpenRegistrationModal(isAddDrop: false);
                else OpenClubDetailSheet();
            });

            card.Add(row);
            wrap.Add(card);
            return wrap;
        }

        // ================= เช็กชื่อวันจันทร์ + หน้าต่างเหตุการณ์ชุมนุม + บทสรุปปลายเทอม =================

        void DoCheckIn()
        {
            if (!ClubSystem.CheckInToday(_state, out var outcome))
            {
                string msg = outcome.FailReason == "no_study_energy"
                    ? Loc.Format("game.club.toast.no_energy", outcome.StudyCost)
                    : Loc.Get("game.club.toast.cant_checkin");
                _toast?.Invoke(msg);
                return;
            }

            CloseOverlay();
            SaveQuiet();

            if (outcome.TriggersStoryEvent && outcome.PendingEvent != null)
            {
                OpenStoryEventModal(outcome.PendingEvent, outcome.AbsentNotes);
                return;
            }

            if (outcome.AbsentNotes != null && outcome.AbsentNotes.Count > 0)
            {
                OpenAbsentRecapModal(outcome.AbsentNotes, () =>
                {
                    _toast?.Invoke(Loc.Format("game.club.toast.checkin_ok",
                        _state.clubs.attendedCount, GameCatalog.ClubSessionsPerTerm));
                    _refreshStudy?.Invoke();
                });
                return;
            }

            _toast?.Invoke(Loc.Format("game.club.toast.checkin_ok",
                _state.clubs.attendedCount, GameCatalog.ClubSessionsPerTerm));
            _refreshStudy?.Invoke();
        }

        void OpenAbsentRecapModal(List<string> notes, Action onDone)
        {
            CloseOverlay();
            var (_, card) = CreateCenterModal(allowScrimClose: false);
            card.AddToClassList("cl-modal-card");
            card.AddToClassList("cl-story-card");

            var def = ClubCatalog.Find(_state.clubs.playerClubId);
            card.Add(Text(Loc.Get("game.club.story.absent_title"), "cl-modal-title", "bold"));
            if (def != null) card.Add(Text(def.LocalizedName, "cl-modal-sub"));

            var list = Box("cl-absent-box");
            foreach (var n in notes)
                list.Add(Text(n, "cl-absent-line"));
            card.Add(list);

            var ok = Box("st-modal-cta");
            ok.Add(Text(Loc.Get("game.cev.continue"), "st-modal-cta-label", "bold"));
            Tap(ok, () =>
            {
                CloseOverlay();
                SaveQuiet();
                onDone?.Invoke();
            });
            card.Add(ok);
        }

        void OpenStoryEventModal(ClubStoryCatalog.EventDef ev, List<string> absentNotes)
        {
            CloseOverlay();
            var cs = ClubSystem.Ensure(_state);
            var def = ClubCatalog.Find(cs.playerClubId);
            var prog = ClubStorySystem.EnsureProgress(_state, cs.playerClubId);

            var (_, card) = CreateCenterModal(allowScrimClose: false);
            card.AddToClassList("cl-modal-card");
            card.AddToClassList("cl-story-card");

            int termInYear = ev.Index <= 8 ? 1 : 2;
            int stepInTerm = ev.Index <= 8 ? ev.Index : ev.Index - 8;

            void BuildHeader()
            {
                var head = Box("cl-sheet-head");
                var badge = Box("st-sheet-subj-badge", "cl-icon-bg");
                badge.Add(EmojiLabel(EmojiForClub(def), "st-sheet-subj-emoji"));
                head.Add(badge);

                var titles = Box("cl-head-titles");
                titles.Add(Text(
                    Loc.Format("game.club.story.kicker", def?.LocalizedName ?? "", termInYear, stepInTerm, GameCatalog.ClubEventsPerTerm),
                    "st-sheet-sub"));
                titles.Add(Text(ClubStorySystem.FormatStoryText(_state, prog, ev.Title), "st-sheet-title", "bold"));
                head.Add(titles);
                card.Add(head);
            }

            BuildHeader();
            var bodyScroll = VerticalScroll("cl-story-scroll");
            card.AddToClassList("vn-required");
            bool decided = false;
            ClubStorySystem.ResolveSpeaker(_state, prog, ev.SpeakerRole,
                out string spName, out Student spStudent, out Teacher spTeacher, out bool roleExists);
            if (!roleExists && prog.clubYear > 1)
                ClubStorySystem.ResolveSpeaker(_state, prog, "advisor", out spName, out spStudent, out spTeacher, out _);
            string speechText = ClubStorySystem.ResolveNpcSpeech(_state, prog, ev, roleExists);

            var guests = new List<Student>();
            var sceneTeacher = spTeacher;
            string castText = ev.Scene + " " + ev.Title + " " + ev.Speech;
            if (roleExists)
                foreach (string role in new[] { "advisor", "captain", "buddy", "senior", "junior" })
                {
                    if (role == ev.SpeakerRole || !castText.Contains("{" + role + "}")) continue;
                    ClubStorySystem.ResolveSpeaker(_state, prog, role, out _, out var guest, out var adult, out _);
                    if (guest != null) guests.Add(guest);
                    if (adult != null) sceneTeacher = adult;
                }
            var scene = InteractionDialog.Mount(card, _state, spStudent, SceneTone.Friend, teacher: sceneTeacher,
                teacherFirst: ev.SpeakerRole == "advisor", additional: guests);

            void ShowResolution(ClubStorySystem.EventResolution res)
            {
                bodyScroll.RemoveFromHierarchy();
                scene?.React(res.WasSkillCheck ? (res.Passed ? 1 : -1) : 0);

                var scroll = VerticalScroll("cl-story-scroll");

                // ปฏิกิริยาของคนก่อน (#240 ผลของการกระทำ)
                var reactBox = Box("cl-speech-box", "result");
                var spHead = Box("cl-speech-head");
                if (res.SpeakerStudent != null)
                {
                    var av = Box("cl-speech-av");
                    var chibi = new ChibiView { HeadOnly = true, Data = PeopleSystem.AppearanceOf(_state, res.SpeakerStudent) };
                    chibi.AddToClassList("gm-avatar-chibi");
                    av.Add(chibi);
                    spHead.Add(av);
                }
                else if (res.SpeakerTeacher != null)
                {
                    var av = Box("cl-speech-av", "emoji");
                    av.Add(EmojiLabel("👩‍🏫", "cl-speech-emoji"));
                    spHead.Add(av);
                }
                var spMeta = Box("cl-speech-meta");
                spMeta.Add(Text(res.SpeakerName, "cl-speech-name", "bold"));
                if (res.WasSkillCheck)
                {
                    var tag = Text(
                        Loc.Get(res.Passed ? "game.club.story.check_pass" : "game.club.story.check_fail"),
                        "cl-check-tag", res.Passed ? "pass" : "fail", "bold");
                    spMeta.Add(tag);
                }
                spHead.Add(spMeta);
                reactBox.Add(spHead);
                var reactTxt = Text(res.NpcReaction, "cl-speech-text");
                SocialModals.BalanceLines(reactTxt); // เคาะบรรทัดให้สมดุล ข้อความจัดกึ่งกลาง (ผู้ออกแบบสั่ง 2026-12-11)
                reactBox.Add(reactTxt);
                scroll.Add(reactBox);

                // กล่องผลเฉพาะค่าที่เปลี่ยน (ไม่แสดงค่า 0)
                if (res.Deltas.Count > 0)
                {
                    scroll.Add(SocialModals.StatGrid(res.Deltas
                        .Select(d => SocialModals.StatTile(d.Icon, d.Label, (d.Delta > 0 ? "+" : "") + d.Delta, d.Positive))
                        .ToList()));
                }

                card.Add(scroll);

                var ok = Box("st-modal-cta");
                ok.Add(Text(Loc.Get("game.cev.continue"), "st-modal-cta-label", "bold"));
                InteractionDialog.BindContinue(card, ok, () =>
                {
                    SaveQuiet();
                    CloseOverlay();
                    _refreshStudy?.Invoke();
                });
                card.Add(ok);
            }



            // หากขาดสัปดาห์เหตุการณ์ครั้งก่อน แสดงบรรทัด "ระหว่างที่คุณไม่อยู่" ด้านบนก่อนเข้าฉาก
            if (absentNotes != null && absentNotes.Count > 0)
            {
                var ab = Box("cl-absent-box");
                ab.Add(Text(Loc.Get("game.club.story.absent_title"), "cl-absent-head", "bold"));
                foreach (var n in absentNotes)
                    ab.Add(Text(n, "cl-absent-line"));
                bodyScroll.Add(ab);
            }

            // บรรยายฉาก (โทนเป็นกลาง 2–3 ประโยค)
            var sceneBox = Box("st-quiz-box", "cl-scene-box");
            sceneBox.Add(Text(ClubStorySystem.FormatStoryText(_state, prog, ev.Scene), "st-quiz-q"));
            bodyScroll.Add(sceneBox);

            // คำพูด NPC ประจำฉาก (ใช้คนจริงในเซฟหรือคำสำรองถ้าบทบาทนั้นไม่มีคน)
            var speechBox = Box("cl-speech-box");
            var spRow = Box("cl-speech-head");
            if (spStudent != null)
            {
                var av = Box("cl-speech-av");
                var chibi = new ChibiView { HeadOnly = true, Data = PeopleSystem.AppearanceOf(_state, spStudent) };
                chibi.AddToClassList("gm-avatar-chibi");
                av.Add(chibi);
                spRow.Add(av);
            }
            else if (spTeacher != null)
            {
                var av = Box("cl-speech-av", "emoji");
                av.Add(EmojiLabel("👩‍🏫", "cl-speech-emoji"));
                spRow.Add(av);
            }
            var spInfo = Box("cl-speech-meta");
            spInfo.Add(Text(spName, "cl-speech-name", "bold"));
            if (roleExists)
                spInfo.Add(Text(Loc.Get("game.club.story.role." + ev.SpeakerRole), "cl-speech-role"));
            spRow.Add(spInfo);
            speechBox.Add(spRow);
            speechBox.Add(Text(speechText, "cl-speech-text"));
            bodyScroll.Add(speechBox);

            // ตัวเลือก 3–4 ตัว (ไม่บอกตัวเลขเกณฑ์ทักษะ · บอกไอคอนและชื่อทักษะใต้ชื่อตัวเลือก)
            var choicesWrap = Box("cl-choices-wrap");
            for (int i = 0; i < ev.Choices.Count; i++)
            {
                int idx = i;
                var ch = ev.Choices[i];
                if (!ClubStorySystem.Available(_state, prog, ev, ch)) continue;
                bool canAfford = ClubStorySystem.CanAffordChoice(_state, ch);

                // ปุ่มทึบสีประจำชุมนุม ชื่อใหญ่กึ่งกลาง แต้มเรียนกับทักษะที่ใช้เป็นไอคอนใต้ชื่อ ไม่มีคำอธิบายย่อย (ผู้ออกแบบสั่ง 2026-12-11)
                var costs = new List<(LineIconKind, string)>();
                if (ch.ExtraEnergy > 0) costs.Add((LineIconKind.Book, ch.ExtraEnergy.ToString()));
                if (ch.Requirement == "bond") costs.Add((LineIconKind.Users, Loc.Get("game.club.bond.label")));
                var opt = SocialModals.ChoiceButton(ClubStorySystem.FormatStoryText(_state, prog, ch.Label), "sea", costs,
                    string.IsNullOrEmpty(ch.Skill) ? null : new[] { ClubStorySystem.SkillFor(prog, ch.Skill) },
                    canAfford ? null : Loc.Format("game.club.story.need_extra_energy", ch.ExtraEnergy));

                if (ch.Requirement == "rel")
                {
                    ClubStorySystem.ResolveSpeaker(_state, prog, ch.Role, out string name, out var person, out _, out bool exists);
                    var tag = Box("soc-choice-need");
                    if (person != null)
                    {
                        var avatar = new ChibiView { HeadOnly = true, Data = PeopleSystem.AppearanceOf(_state, person) };
                        avatar.AddToClassList("soc-choice-need-icon");
                        tag.Add(avatar);
                    }
                    else tag.Add(Icon(LineIconKind.User, "soc-choice-need-icon"));
                    tag.Add(Text(exists ? name : Loc.Get("game.club.story.role." + ch.Role), "soc-choice-need-txt", "bold"));
                    opt.Add(tag);
                }
                if (canAfford)
                {
                    Tap(opt, () =>
                    {
                        if (decided) return;
                        decided = true;
                        var res = ClubStorySystem.ResolveChoice(_state, ev, idx);
                        if (!res.Success)
                        {
                            decided = false;
                            _toast?.Invoke(Loc.Format("game.club.toast.no_energy", ch.ExtraEnergy));
                            return;
                        }
                        SaveQuiet();
                        ShowResolution(res);
                    });
                }
                choicesWrap.Add(opt);
            }
            bodyScroll.Add(choicesWrap);
            card.Add(bodyScroll);
        }

        /// <summary>การ์ดบทสรุปปลายเทอม "เทอมนี้ในชุมนุม..." แสดงหลังปิดสมุดพก</summary>
        public void OpenTermSummaryModal(Action onDone = null)
        {
            var sum = _state?.clubs?.pendingTermSummary;
            if (sum == null || !sum.active)
            {
                onDone?.Invoke();
                return;
            }
            CloseOverlay();

            var def = ClubCatalog.Find(sum.clubId);
            string clubName = ClubCatalog.DisplayName(sum.clubId);
            string summaryBody = ClubStorySystem.BuildTermSummaryText(_state, sum, out string flagAddOn);

            var (_, card) = CreateCenterModal(allowScrimClose: false);
            card.AddToClassList("cl-modal-card");
            card.AddToClassList("cl-story-card");

            var head = Box("cl-sheet-head");
            var badge = Box("st-sheet-subj-badge", "cl-icon-bg");
            badge.Add(EmojiLabel(EmojiForClub(def), "st-sheet-subj-emoji"));
            head.Add(badge);

            var titles = Box("cl-head-titles");
            titles.Add(Text(
                Loc.Get(sum.termInYear >= 2 ? "game.club.summary.kicker_year" : "game.club.summary.kicker_term"),
                "st-sheet-sub"));
            titles.Add(Text(Loc.Format("game.club.summary.title", clubName), "st-sheet-title", "bold"));
            head.Add(titles);
            card.Add(head);

            var scroll = VerticalScroll("cl-story-scroll");

            // แถบความผูกพันและการเข้าเรียน
            var metaBox = Box("cl-bond-box");
            var bondRow = Box("cl-bond-head");
            bondRow.Add(Text(Loc.Get("game.club.bond.label"), "cl-bond-label", "medium"));
            bondRow.Add(Text(sum.bond + "/100", "cl-bond-val", "bold"));
            metaBox.Add(bondRow);
            var track = Box("cl-bond-track");
            var fill = Box("cl-bond-fill", sum.bond >= 70 ? "high" : sum.bond >= 40 ? "mid" : "low");
            fill.style.width = Length.Percent(Mathf.Clamp(sum.bond, 0, 100));
            track.Add(fill);
            metaBox.Add(track);

            string passStr = Loc.Get(sum.passed ? "game.report.grade.pass" : "game.report.grade.fail_act");
            metaBox.Add(Text(
                Loc.Format("game.club.summary.attendance", sum.attendedCount, sum.totalSessions, passStr),
                "cl-bond-sub"));
            scroll.Add(metaBox);

            // ย่อหน้าบทสรุปตามระดับความผูกพัน
            var bodyBox = Box("st-quiz-box", "cl-scene-box");
            bodyBox.Add(Text(summaryBody, "st-quiz-q"));
            if (!string.IsNullOrEmpty(flagAddOn))
                bodyBox.Add(Text(flagAddOn, "cl-summary-flag-note", "medium"));
            scroll.Add(bodyBox);

            card.Add(scroll);

            var ok = Box("st-modal-cta");
            ok.Add(Text(Loc.Get("game.cev.continue"), "st-modal-cta-label", "bold"));
            Tap(ok, () =>
            {
                ClubStorySystem.DismissTermSummary(_state);
                SaveQuiet();
                CloseOverlay();
                onDone?.Invoke();
            });
            card.Add(ok);
        }

        // ================= หน้าต่างรุ่นพี่ต่ออายุชุมนุมเดิม (Priority Renewal) =================

        /// <summary>เลือกชุมนุมประจำปี: มีสิทธิ์อยู่ต่อให้ถามก่อน ไม่มีก็เปิดหน้าลงทะเบียน</summary>
        public void OpenYearlyChoice()
        {
            var cs = ClubSystem.Ensure(_state);
            if (cs == null) return;
            if (cs.renewalPromptPending && !string.IsNullOrEmpty(cs.prevYearClubId)) OpenRenewalModal();
            else if (ClubSystem.NeedsRegistrationNow(_state)) OpenRegistrationModal(isAddDrop: false);
            else _refreshStudy?.Invoke();
        }

        void OpenRenewalModal()
        {
            CloseOverlay();
            var cs = ClubSystem.Ensure(_state);
            var (_, card) = CreateCenterModal(allowScrimClose: true);
            card.AddToClassList("cl-modal-card");

            string clubName = ClubCatalog.DisplayName(cs.prevYearClubId);
            card.Add(Text(Loc.Get("game.club.renewal.title"), "cl-modal-title", "bold"));
            card.Add(Text(Loc.Format("game.club.renewal.desc", clubName), "cl-modal-sub"));

            var keepBtn = Box("soc-cta", "inline");
            keepBtn.Add(Text(Loc.Format("game.club.renewal.keep", clubName), "soc-cta-label", "bold"));
            Tap(keepBtn, () =>
            {
                ClubSystem.ConfirmPriorityRenewal(_state, keepCurrent: true);
                CloseOverlay();
                SaveQuiet();
                _toast?.Invoke(Loc.Format("game.club.toast.renewed", clubName));
                _refreshStudy?.Invoke();
            });
            card.Add(keepBtn);

            var changeBtn = Box("cl-ghost-btn");
            changeBtn.Add(Text(Loc.Get("game.club.renewal.change"), "cl-ghost-txt", "bold"));
            Tap(changeBtn, () =>
            {
                ClubSystem.ConfirmPriorityRenewal(_state, keepCurrent: false);
                SaveQuiet();
                OpenRegistrationModal(isAddDrop: false);
            });
            card.Add(changeBtn);
        }

        // ================= หน้ารายละเอียดชุมนุมปัจจุบัน (Club Detail Sheet) =================

        public void OpenClubDetailSheet()
        {
            CloseOverlay();
            var cs = ClubSystem.Ensure(_state);
            var def = ClubCatalog.Find(cs.playerClubId);
            var rt = ClubSystem.RuntimeOf(_state, cs.playerClubId);
            if (def == null || rt == null)
            {
                OpenRegistrationModal(isAddDrop: false);
                return;
            }

            var (_, sheet) = CreateBottomSheet();
            sheet.AddToClassList("cl-detail-sheet");

            // หัวการ์ด
            var top = Box("cl-sheet-head");
            var badge = Box("st-sheet-subj-badge", "cl-icon-bg");
            badge.Add(EmojiLabel(EmojiForClub(def), "st-sheet-subj-emoji"));
            top.Add(badge);

            var titles = Box("cl-head-titles");
            titles.Add(Text(def.LocalizedName, "st-sheet-title", "bold"));
            string subLine = ClubCatalog.CategoryLabel(def.Category) + " | " + GradeBandLabel(def.GradeBand)
                + (def.HasAirCon ? " | " + Loc.Get("game.club.badge.aircon") : "");
            titles.Add(Text(subLine, "st-sheet-sub"));
            top.Add(titles);

            var closeBtn = Box("gm-sheet-icon-btn");
            closeBtn.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(closeBtn, () => CloseOverlay());
            top.Add(closeBtn);
            sheet.Add(top);

            var scroll = VerticalScroll("cl-detail-scroll");
            sheet.Add(scroll);

            scroll.Add(Text(def.LocalizedDesc, "cl-desc"));

            // กล่องสรุปการเข้าเรียน 80% (17 คาบ)
            int att = cs.attendedCount;
            int abs = cs.absentCount;
            int rem = ClubSystem.RemainingAbsencesAllowed(_state);
            int pct = ClubSystem.AttendancePercent(_state);
            bool lockedFail = ClubSystem.IsLockedFailThisTerm(_state);

            var statBox = Box("st-bucket-box");
            AddStatCol(statBox, Loc.Get("game.club.stat.attended"), att + "/" + GameCatalog.ClubSessionsPerTerm, first: true);
            AddStatCol(statBox, Loc.Get("game.club.stat.absent"), abs.ToString(), first: false);
            AddStatCol(statBox, Loc.Get("game.club.stat.left_abs"), lockedFail ? Loc.Get("game.club.tag.fail_mp") : rem.ToString(), first: false, crit: lockedFail || rem <= 1);
            AddStatCol(statBox, Loc.Get("game.club.stat.members"), rt.memberCount + "/" + ClubSystem.EffectiveCapacity(def, rt), first: false);
            scroll.Add(statBox);

            // แจ้งเตือน Waitlist ถ้ามี
            if (!string.IsNullOrEmpty(cs.waitlistClubId))
            {
                var wBox = Box("cl-waitlist-card", cs.waitlistOfferReady ? "ready" : "waiting");
                string wName = ClubCatalog.DisplayName(cs.waitlistClubId);
                wBox.Add(Text(
                    cs.waitlistOfferReady
                        ? Loc.Format("game.club.waitlist.offer_desc", wName)
                        : Loc.Format("game.club.waitlist.waiting_desc", wName, GameCatalog.ClubWaitlistLastWeek),
                    "cl-waitlist-txt", "medium"));
                if (cs.waitlistOfferReady)
                {
                    var accBtn = Box("soc-cta", "inline");
                    accBtn.Add(Text(Loc.Format("game.club.waitlist.accept", wName), "soc-cta-label", "bold"));
                    Tap(accBtn, () =>
                    {
                        if (ClubSystem.AcceptWaitlistOffer(_state, out string wFail))
                        {
                            CloseOverlay();
                            SaveQuiet();
                            _toast?.Invoke(Loc.Format("game.club.toast.transferred", wName));
                            _refreshStudy?.Invoke();
                        }
                        else
                        {
                            _toast?.Invoke(wFail == "audition_failed"
                                ? Loc.Format("game.club.dialog.audition_title", wName)
                                : Loc.Get("game.club.err.generic"));
                        }
                    });
                    wBox.Add(accBtn);
                }

                // ยกเลิกรายชื่อสำรอง (เดิมไม่มีทางออก การ์ดค้างทั้งปี)
                var wCancel = Box("cl-ghost-btn");
                wCancel.Add(Text(Loc.Get("game.club.waitlist.cancel"), "cl-ghost-txt", "medium"));
                Tap(wCancel, () =>
                {
                    ClubSystem.CancelWaitlist(_state);
                    SaveQuiet();
                    _toast?.Invoke(Loc.Format("game.club.toast.waitlist_cancelled", wName));
                    _refreshStudy?.Invoke();
                    OpenClubDetailSheet();
                });
                wBox.Add(wCancel);
                scroll.Add(wBox);
            }

            // แถบความผูกพันกับชุมนุม (0–100)
            var storyProg = ClubStorySystem.FindProgress(_state, def.Id);
            if (storyProg == null && ClubStorySystem.IsEligibleForStory(_state))
                storyProg = ClubStorySystem.EnsureProgress(_state, def.Id);
            int bondVal = storyProg != null ? storyProg.bond : GameCatalog.ClubStartBond;
            var bondBox = Box("cl-bond-box");
            var bHead = Box("cl-bond-head");
            bHead.Add(Text(Loc.Get("game.club.bond.label"), "cl-bond-label", "medium"));
            bHead.Add(Text(bondVal + "/100", "cl-bond-val", "bold"));
            bondBox.Add(bHead);
            var bTrack = Box("cl-bond-track");
            var bFill = Box("cl-bond-fill", bondVal >= 70 ? "high" : bondVal >= 40 ? "mid" : "low");
            bFill.style.width = Length.Percent(Mathf.Clamp(bondVal, 0, 100));
            bTrack.Add(bFill);
            bondBox.Add(bTrack);
            if (storyProg != null && storyProg.clubYear > 1 && !string.IsNullOrEmpty(storyProg.standing))
                bondBox.Add(Text(Loc.Format("game.club.story.year", storyProg.clubYear,
                    Loc.Get("game.club.story.role." + storyProg.standing)), "cl-bond-label"));
            scroll.Add(bondBox);

            // ปุ่มเช็กชื่อวันจันทร์ (1📘 ทั้งสัปดาห์ปกติและสัปดาห์มีเหตุการณ์)
            if (ClubSystem.CanCheckInToday(_state))
            {
                bool isStoryDay = ClubStorySystem.HasStoryEventToday(_state);
                var checkBtn = Box("soc-cta", "inline");
                checkBtn.Add(Text(
                    isStoryDay
                        ? Loc.Format("game.club.btn.event_cta", GameCatalog.ClubCheckInStudyCost)
                        : Loc.Format("game.club.btn.checkin_cta", GameCatalog.ClubCheckInStudyCost),
                    "soc-cta-label", "bold"));
                Tap(checkBtn, DoCheckIn);
                scroll.Add(checkBtn);
            }

            // ปุ่มย้ายชุมนุมในรอบ Add/Drop สัปดาห์ที่ 2
            if (ClubSystem.IsAddDropWindowOpen(_state))
            {
                var swapBtn = Box("cl-ghost-btn");
                swapBtn.Add(Text(Loc.Get("game.club.btn.open_adddrop"), "cl-ghost-txt", "bold"));
                Tap(swapBtn, () => OpenRegistrationModal(isAddDrop: true));
                scroll.Add(swapBtn);
            }

            // แสดงสัปดาห์ที่มีเหตุการณ์สำหรับปีปัจจุบัน
            if (ClubStorySystem.IsEligibleForStory(_state) && cs.activityWeeks.Count > 0)
            {
                string weeksStr = string.Join(", ", cs.activityWeeks.Select(w => "W" + w));
                scroll.Add(Text(Loc.Format("game.club.event_schedule", weeksStr), "cl-schedule-hint"));
            }

            // ครูที่ปรึกษา + ประธานชมรม + คู่หู + รุ่นพี่
            var advisor = ClubSystem.AdvisorOf(_state, def.Id);
            if (advisor != null)
            {
                var tRow = Box("st-sheet-teacher");
                tRow.Add(EmojiLabel("👩‍🏫", "cl-person-emoji"));
                var tInfo = Box("cl-person-info");
                tInfo.Add(Text(Loc.Format("game.club.advisor_label", GameText.TeacherName(advisor)), "st-sheet-teacher-name", "bold"));
                tInfo.Add(Text(Loc.Get("game.people.temper." + advisor.temper), "st-unit-card-sub"));
                tRow.Add(tInfo);
                tRow.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(tRow, () => { CloseOverlay(); _inspectTeacher?.Invoke(advisor); });
                scroll.Add(tRow);
            }

            var captain = ClubSystem.CaptainOf(_state, def.Id);
            if (captain != null)
            {
                var cRow = Box("st-sheet-teacher");
                cRow.Add(EmojiLabel("⭐", "cl-person-emoji"));
                var cInfo = Box("cl-person-info");
                bool isMe = captain.id == _state.player.studentId;
                cInfo.Add(Text(isMe
                    ? Loc.Format("game.club.captain_you", ClubSystem.PlayerGrade(_state))
                    : Loc.Format("game.club.captain_label", GameText.Nick(captain), captain.grade), "st-sheet-teacher-name", "bold"));
                cInfo.Add(Text(Loc.Format("game.club.captain_room", RoomLabel(captain)), "st-unit-card-sub"));
                cRow.Add(cInfo);
                if (!isMe)
                {
                    cRow.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                    Tap(cRow, () => { CloseOverlay(); _inspectStudent?.Invoke(captain); });
                }
                scroll.Add(cRow);
            }

            var buddy = ClubStorySystem.BuddyOf(_state, storyProg);
            if (buddy != null)
            {
                var bRow = Box("st-sheet-teacher");
                bRow.Add(EmojiLabel("🤝", "cl-person-emoji"));
                var bInfo = Box("cl-person-info");
                bInfo.Add(Text(Loc.Format("game.club.buddy_label", GameText.Nick(buddy), buddy.grade), "st-sheet-teacher-name", "bold"));
                bInfo.Add(Text(Loc.Format("game.club.captain_room", RoomLabel(buddy)), "st-unit-card-sub"));
                bRow.Add(bInfo);
                bRow.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(bRow, () => { CloseOverlay(); _inspectStudent?.Invoke(buddy); });
                scroll.Add(bRow);
            }

            var junior = storyProg?.clubYear > 1 ? ClubStorySystem.JuniorOf(_state, storyProg) : null;
            if (junior != null)
            {
                var row = Box("cl-member-row");
                row.Add(Text(Loc.Get("game.club.story.role.junior") + "  " + GameText.Nick(junior), "cl-member-name", "medium"));
                row.Add(Text(RoomLabel(junior), "cl-member-room"));
                Tap(row, () => { CloseOverlay(); _inspectStudent?.Invoke(junior); });
                scroll.Add(row);
            }

            var senior = ClubStorySystem.SeniorOf(_state, storyProg);
            if (senior != null)
            {
                var sRow = Box("st-sheet-teacher");
                sRow.Add(EmojiLabel("🎓", "cl-person-emoji"));
                var sInfo = Box("cl-person-info");
                sInfo.Add(Text(Loc.Format("game.club.senior_label", GameText.Nick(senior), senior.grade), "st-sheet-teacher-name", "bold"));
                sInfo.Add(Text(Loc.Format("game.club.captain_room", RoomLabel(senior)), "st-unit-card-sub"));
                sRow.Add(sInfo);
                sRow.Add(Icon(LineIconKind.ChevronRight, "st-mate-chev"));
                Tap(sRow, () => { CloseOverlay(); _inspectStudent?.Invoke(senior); });
                scroll.Add(sRow);
            }

            // รายชื่อสมาชิกในชุมนุม
            var members = ClubSystem.MembersOf(_state, def.Id, max: 30);
            scroll.Add(Text(Loc.Format("game.club.members_head", rt.memberCount), "cl-sec-title", "bold"));
            foreach (var m in members)
            {
                if (m.id == _state.player.studentId) continue;
                var mRow = Box("cl-member-row");
                mRow.Add(Text(GameText.Nick(m), "cl-member-name", "medium"));
                mRow.Add(Text(RoomLabel(m), "cl-member-room"));
                Tap(mRow, () => { CloseOverlay(); _inspectStudent?.Invoke(m); });
                scroll.Add(mRow);
            }
        }

        // ================= หน้าต่างลงทะเบียนชุมนุมสด (สำรวจ 5 วินาที + ลงทะเบียน 30 วินาที + แตะสองครั้งเพื่อยืนยัน + กดค้างดูรายละเอียด) =================

        public void OpenRegistrationModal(bool isAddDrop)
        {
            CloseOverlay();
            ClubSystem.Ensure(_state);

            _isAddDrop = isAddDrop;
            _selectedCategory = "all";
            _searchText = "";
            _tapState.Clear();
            _rushRunning = false;
            _rushPaused = false;
            _rushElapsed = 0f;
            _lastCountdownSec = -1;

            // เตรียมคิวคลื่น NPC สด (เฉพาะรอบลงทะเบียนจริง ไม่ใช่ Add/Drop สัปดาห์ที่ 2)
            _session = isAddDrop ? null : ClubSystem.BeginLiveRegistration(_state);

            var scrim = Box("st-sheet-scrim", "cl-reg-scrim");
            Tap(scrim, () =>
            {
                if (_isAddDrop || !_rushRunning) CloseOverlay();
            });

            var sheet = Box("st-sheet", "cl-reg-sheet");
            sheet.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.Add(sheet);
            _overlayHost.Add(scrim);
            _overlay = scrim;
            _regSheet = sheet;

            BuildRegistrationSheetContents(sheet, isAddDrop);
            if (!isAddDrop) StartPreview(sheet);
        }

        void BuildRegistrationSheetContents(VisualElement sheet, bool isAddDrop)
        {
            sheet.Clear();
            _liveCards.Clear();
            ClearDetailRefs();

            int myGrade = ClubSystem.PlayerGrade(_state);

            // 1. หัวหน้าต่าง (ชื่อหน้าบรรทัดเดียว ไม่มีคำอธิบาย 2 บรรทัด)
            var header = Box("cl-reg-head");
            header.Add(Text(
                Loc.Get(isAddDrop ? "game.club.reg.title_adddrop" : "game.club.reg.title"),
                "cl-reg-title", "bold"));

            _closeRegBtn = Box("gm-sheet-icon-btn", "cl-reg-close");
            _closeRegBtn.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(_closeRegBtn, () => CloseOverlay());
            if (!isAddDrop && _rushRunning) _closeRegBtn.style.display = DisplayStyle.None;
            header.Add(_closeRegBtn);
            sheet.Add(header);

            // 2. กล่องจับเวลากลางจอ (ตัวเลขใหญ่ + แถบ 6px เปลี่ยนเป็นส้ม #D97706 เมื่อเหลือ ≤10 วิ + อัปเดตสด 1 บรรทัด)
            //    เปิดมาเป็นเวลาสำรวจ 5 วินาที แล้วเริ่มลงทะเบียน 30 วินาทีเอง
            //    รอบ Add/Drop สัปดาห์ที่ 2 ใช้หน้าจอเดียวกันโดยไม่แสดงตัวจับเวลา
            if (!isAddDrop)
            {
                var timerBlock = Box("cl-timer-block");
                var timerHead = Box("cl-timer-head");
                float previewLeft = Math.Max(0f, GameCatalog.ClubPreviewSeconds - _state.clubs.previewSpentSec);
                _timerLabel = Text(FormatCountdown(previewLeft), "cl-timer-big", "preview", "bold");
                timerHead.Add(_timerLabel);
                timerBlock.Add(timerHead);

                var track = Box("cl-timer-track");
                _timerFill = Box("cl-timer-fill", "preview");
                _timerFill.style.width = Length.Percent(previewLeft / GameCatalog.ClubPreviewSeconds * 100f);
                track.Add(_timerFill);
                timerBlock.Add(track);

                _tickerLabel = Text(Loc.Get("game.club.reg.ticker_prep"), "cl-ticker-line");
                timerBlock.Add(_tickerLabel);
                sheet.Add(timerBlock);
            }
            else
            {
                _timerLabel = null;
                _timerFill = null;
                _tickerLabel = null;
            }

            // 3. ช่องค้นหา
            var searchBox = Box("gm-people-search", "cl-search-box");
            searchBox.Add(Icon(LineIconKind.Search, "gm-people-search-icon"));
            var searchField = new TextField { value = _searchText };
            searchField.AddToClassList("gm-people-search-input");
            searchField.maxLength = 40;
            searchField.textEdition.placeholder = Loc.Get("game.club.reg.search_ph");
            searchField.textSelection.selectAllOnFocus = false;

            var clearBtn = Box("cl-search-clear");
            clearBtn.Add(Icon(LineIconKind.Close, "cl-search-clear-icon"));
            clearBtn.style.display = string.IsNullOrEmpty(_searchText) ? DisplayStyle.None : DisplayStyle.Flex;
            Tap(clearBtn, () =>
            {
                searchField.value = "";
            });

            searchField.RegisterValueChangedCallback(evt =>
            {
                _searchText = evt.newValue ?? "";
                clearBtn.style.display = string.IsNullOrEmpty(_searchText) ? DisplayStyle.None : DisplayStyle.Flex;
                _tapState.Clear();
                RebuildClubList();
            });
            searchBox.Add(searchField);
            searchBox.Add(clearBtn);
            sheet.Add(searchBox);

            // 4. แถบแท็บหมวดสีเทาตามแบบในเกม (#247 · มุมโค้ง 14px ตาม #250 · สูงอย่างน้อย 44px)
            var catTray = Box("cl-cat-tray");
            var catScroll = new ScrollView(ScrollViewMode.Horizontal);
            catScroll.AddToClassList("cl-cat-scroll");
            catScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            catScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;

            var catKeys = new List<string> { "all" };
            catKeys.AddRange(ClubCatalog.Categories);
            foreach (string cat in catKeys)
            {
                if (cat == ClubCatalog.CatHsElective && myGrade < 4) continue;
                bool isSel = _selectedCategory == cat;
                var tab = Box("cl-cat-tab");
                if (isSel) tab.AddToClassList("selected");
                string lbl = cat == "all" ? Loc.Get("game.club.cat.all") : ClubCatalog.CategoryLabel(cat);
                var txt = Text(lbl, "cl-cat-txt", isSel ? "bold" : "medium");
                tab.Add(txt);
                string captured = cat;
                Tap(tab, () =>
                {
                    if (_selectedCategory == captured) return;
                    _selectedCategory = captured;
                    _tapState.Clear();
                    foreach (var ch in catScroll.contentContainer.Children())
                    {
                        bool on = ch == tab;
                        ch.EnableInClassList("selected", on);
                        var lb = ch.Q<Label>();
                        if (lb != null)
                        {
                            lb.EnableInClassList("bold", on);
                            lb.EnableInClassList("medium", !on);
                        }
                    }
                    RebuildClubList();
                });
                catScroll.Add(tab);
            }
            catTray.Add(catScroll);
            sheet.Add(catTray);

            // 5. รายการชุมนุม (2 หมวดเมื่ออยู่แท็บ "ทั้งหมด" และไม่ได้ค้นหา: "เหมาะกับคุณ" 5 ชุมนุม + รายการที่เหลือไม่ซ้ำ)
            _listScroll = VerticalScroll("cl-list-scroll");
            sheet.Add(_listScroll);
            RebuildClubList();

            // 6. โฮสต์หน้าต่างย่อยซ้อนด้านใน (แผ่นรายละเอียด / ป๊อปอัปสำรอง / หมดเวลา)
            _subDialogHost = Box("cl-sub-host");
            _subDialogHost.style.display = DisplayStyle.None;
            sheet.Add(_subDialogHost);
        }

        /// <summary>เวลาสำรวจก่อนเปิดลงทะเบียน: แตะดูรายละเอียดได้แต่ยังเข้าชุมนุมไม่ได้ ครบแล้วเริ่มลงทะเบียนเอง</summary>
        void StartPreview(VisualElement sheet)
        {
            bool firstTick = true;
            _previewRunning = true;
            var cs = _state.clubs;
            _liveTicker = sheet.schedule.Execute(() =>
            {
                if (_rushRunning || _overlay == null) return;
                double now = Time.realtimeSinceStartupAsDouble;
                // เริ่มนับหลังวาดหน้าจอเสร็จ ผู้เล่นจะได้เวลาครบ
                float dt = firstTick ? 0f : (float)Math.Max(0, Math.Min(0.5, now - _lastTickRealtime));
                firstTick = false;
                _lastTickRealtime = now;
                cs.previewSpentSec += dt;

                float remain = Math.Max(0f, GameCatalog.ClubPreviewSeconds - cs.previewSpentSec);
                if (remain <= 0f) StartLiveRush(sheet);
                else ShowCountdown(remain, GameCatalog.ClubPreviewSeconds, urgent: false, beat: true);
            }).Every(100);
        }

        /// <summary>อัปเดตตัวเลขและแถบเวลา · beat = เด้งตัวเลขพร้อมเสียงติ๊กทุกวินาที</summary>
        void ShowCountdown(float remain, float total, bool urgent, bool beat)
        {
            if (_timerFill != null)
            {
                _timerFill.style.width = Length.Percent(Mathf.Clamp01(remain / total) * 100f);
                _timerFill.EnableInClassList("urgent", urgent);
            }
            int sec = Mathf.CeilToInt(remain);
            if (_timerLabel == null || sec == _lastCountdownSec) return;
            _lastCountdownSec = sec;
            _timerLabel.text = FormatCountdown(remain);
            _timerLabel.EnableInClassList("urgent", urgent);
            if (!beat || sec <= 0) return;
            Pop(_timerLabel, 1.16f);
            SfxPlayer.Play(SfxId.Click);
        }

        /// <summary>เด้งขยายแล้วกลับขนาดเดิม บอกว่าตัวเลขเพิ่งเปลี่ยน</summary>
        static void Pop(VisualElement el, float peak)
        {
            Tween.Run(el, 0.28f, t => t, t =>
            {
                float s = Mathf.Lerp(peak, 1f, t);
                el.style.scale = new Scale(new Vector3(s, s, 1f));
            }, () => el.style.scale = StyleKeyword.Null);
        }

        void StartLiveRush(VisualElement sheet)
        {
            if (_rushRunning) return;
            _liveTicker?.Pause();
            _previewRunning = false;
            _rushRunning = true;
            _rushPaused = false;
            _rushElapsed = 0f;
            _lastTickRealtime = Time.realtimeSinceStartupAsDouble;
            _tapState.Clear();

            // ใช้โครงจอเดิมต่อเนื่อง ไม่รีสร้างรายการเพื่อไม่ให้ตำแหน่งสกรอลล์กระโดด
            _lastCountdownSec = -1;
            _timerLabel?.RemoveFromClassList("preview");
            _timerFill?.RemoveFromClassList("preview");
            ShowCountdown(GameCatalog.ClubRegistrationSeconds, GameCatalog.ClubRegistrationSeconds, urgent: false, beat: false);
            if (_timerLabel != null) Pop(_timerLabel, 1.3f);
            SfxPlayer.Play(SfxId.Positive);
            if (_closeRegBtn != null) _closeRegBtn.style.display = DisplayStyle.None;
            if (_tickerLabel != null) _tickerLabel.text = Loc.Get("game.club.reg.ticker_start");
            UpdateLiveCardsInPlace();

            var events = new List<ClubSystem.LiveTickerEvent>();
            _liveTicker = sheet.schedule.Execute(() =>
            {
                if (!_rushRunning || _overlay == null) return;
                double now = Time.realtimeSinceStartupAsDouble;
                float dt = (float)Math.Max(0, Math.Min(0.5, now - _lastTickRealtime));
                _lastTickRealtime = now;
                if (_rushPaused) return;

                _rushElapsed += dt;
                float remain = Math.Max(0f, GameCatalog.ClubRegistrationSeconds - _rushElapsed);

                // เดินคลื่น NPC แบบเรียลไทม์
                events.Clear();
                ClubSystem.TickLiveRegistration(_state, _session, _rushElapsed, events);
                UpdateLiveCardsInPlace();

                bool urgent = remain <= 10f;
                ShowCountdown(remain, GameCatalog.ClubRegistrationSeconds, urgent, beat: urgent);

                if (events.Count > 0 && _tickerLabel != null)
                {
                    var ev = events[events.Count - 1];
                    string cName = ClubCatalog.DisplayName(ev.ClubId);
                    if (ev.Kind == "friend_joined" && ev.StudentId >= 0 && ev.StudentId < _state.world.students.Count)
                        _tickerLabel.text = Loc.Format("game.club.ticker.friend", GameText.Nick(_state.world.students[ev.StudentId]), cName);
                    else if (ev.Kind == "full")
                        _tickerLabel.text = Loc.Format("game.club.ticker.full", cName);
                    else
                        _tickerLabel.text = Loc.Format("game.club.ticker.near_full", cName, ev.SeatsLeft);
                }

                // หมดเวลา → เข้าชุมนุมกลางอัตโนมัติ + ให้โอกาสเลือกใหม่ในสัปดาห์หน้า
                if (_rushElapsed >= GameCatalog.ClubRegistrationSeconds)
                {
                    StopLiveTicker();
                    ClubSystem.AssignTimeoutCentralClub(_state, _session);
                    SaveQuiet();
                    // ได้ชุมนุมแล้วตั้งแต่ตรงนี้ หน้าที่อยู่ข้างหลังต้องอัปเดตทันที เผื่อผู้เล่นปิดด้วยการแตะพื้นหลังหรือปุ่มย้อนกลับ
                    _refreshStudy?.Invoke();
                    ShowTimeoutDialog();
                }
            }).Every(100);
        }

        void RebuildClubList()
        {
            if (_listScroll == null) return;
            _listScroll.Clear();
            _liveCards.Clear();

            int myGrade = ClubSystem.PlayerGrade(_state);
            string myTrack = CurriculumCatalog.EffectiveTrack(_state);
            string q = (_searchText ?? "").Trim();

            bool showRecommended = _selectedCategory == "all" && q.Length == 0;
            var excludedFromAll = new HashSet<string>();

            if (showRecommended)
            {
                var recs = ClubSystem.RecommendClubsForPlayer(_state, _session, maxCount: 5);
                if (recs.Count > 0)
                {
                    _listScroll.Add(Text(Loc.Get("game.club.reg.sec_for_you"), "cl-list-sec-title", "bold"));
                    var recGroup = Box("cl-row-group");
                    for (int i = 0; i < recs.Count; i++)
                    {
                        var rec = recs[i];
                        excludedFromAll.Add(rec.Def.Id);
                        string reason = ClubSystem.FormatRecommendReason(rec);
                        bool reasonShowsFriend = rec.ReasonKey == "game.club.rec.reason_friend_eyeing"
                            || rec.ReasonKey == "game.club.rec.reason_friend_in";
                        var rowRef = BuildClubRow(rec.Def, reason, reasonShowsFriend, isFirst: i == 0);
                        _liveCards[rec.Def.Id] = rowRef;
                        recGroup.Add(rowRef.Row);
                    }
                    _listScroll.Add(recGroup);
                }
            }

            var eligible = ClubCatalog.EligibleForGrade(myGrade);
            var filtered = new List<ClubCatalog.ClubDef>(eligible.Count);
            foreach (var def in eligible)
            {
                var rt = ClubSystem.RuntimeOf(_state, def.Id);
                if (rt == null || rt.dissolved) continue;
                if (excludedFromAll.Contains(def.Id)) continue;
                if (_selectedCategory != "all" && def.Category != _selectedCategory) continue;
                if (q.Length > 0 &&
                    def.NameTh.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    def.NameEn.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    def.LocalizedName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    def.DescTh.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    def.LocalizedDesc.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                filtered.Add(def);
            }

            // เรียงลำดับ: ตรงสาย ม.4–6 > เพื่อนสนิทเล็ง/อยู่ > ความนิยม
            filtered.Sort((a, b) =>
            {
                int trkA = (a.Category == ClubCatalog.CatHsElective && a.MatchesTrack(myTrack)) ? 1 : 0;
                int trkB = (b.Category == ClubCatalog.CatHsElective && b.MatchesTrack(myTrack)) ? 1 : 0;
                if (trkA != trkB) return trkB.CompareTo(trkA);

                int frA = FriendCountForClub(a.Id);
                int frB = FriendCountForClub(b.Id);
                if (frA != frB) return frB.CompareTo(frA);

                int pop = b.Popularity.CompareTo(a.Popularity);
                return pop != 0 ? pop : string.CompareOrdinal(a.Id, b.Id);
            });

            if (filtered.Count == 0 && excludedFromAll.Count == 0)
            {
                var empty = Box("soc-empty-box");
                empty.Add(Text(Loc.Get("game.club.reg.empty"), "soc-empty-title", "bold"));
                _listScroll.Add(empty);
                return;
            }

            if (filtered.Count > 0)
            {
                if (showRecommended && excludedFromAll.Count > 0)
                    _listScroll.Add(Text(Loc.Get("game.club.reg.sec_all"), "cl-list-sec-title", "bold"));

                var allGroup = Box("cl-row-group");
                for (int i = 0; i < filtered.Count; i++)
                {
                    var def = filtered[i];
                    var rowRef = BuildClubRow(def, reasonText: null, reasonShowsFriend: false, isFirst: i == 0);
                    _liveCards[def.Id] = rowRef;
                    allGroup.Add(rowRef.Row);
                }
                _listScroll.Add(allGroup);
            }

            UpdateLiveCardsInPlace();
        }

        LiveRowRefs BuildClubRow(ClubCatalog.ClubDef def, string reasonText, bool reasonShowsFriend, bool isFirst)
        {
            var row = Box("cl-row");
            if (isFirst) row.AddToClassList("first");

            var iconWrap = Box("cl-row-icon");
            iconWrap.Add(EmojiLabel(EmojiForClub(def), "cl-row-emoji"));
            iconWrap.pickingMode = PickingMode.Ignore;
            row.Add(iconWrap);

            var main = Box("cl-row-main");
            main.pickingMode = PickingMode.Ignore;

            var nameLbl = Text(def.LocalizedName, "cl-row-name", "bold");
            nameLbl.pickingMode = PickingMode.Ignore;
            main.Add(nameLbl);

            string baseSub = !string.IsNullOrEmpty(reasonText) ? reasonText : def.LocalizedDesc;
            var subLbl = Text(baseSub, !string.IsNullOrEmpty(reasonText) ? "cl-row-reason" : "cl-row-desc");
            if (!string.IsNullOrEmpty(reasonText)) subLbl.AddToClassList("medium");
            subLbl.pickingMode = PickingMode.Ignore;
            main.Add(subLbl);

            var friendLbl = Text("", "cl-row-friend", "medium");
            friendLbl.style.display = DisplayStyle.None;
            friendLbl.pickingMode = PickingMode.Ignore;
            main.Add(friendLbl);

            var confirmLbl = Text(Loc.Get("game.club.reg.tap_confirm"), "cl-row-confirm", "bold");
            confirmLbl.style.display = DisplayStyle.None;
            confirmLbl.pickingMode = PickingMode.Ignore;
            main.Add(confirmLbl);

            row.Add(main);

            var seatCol = Box("cl-row-seat");
            seatCol.pickingMode = PickingMode.Ignore;
            var seatNum = Text("", "cl-seat-num", "bold");
            seatNum.pickingMode = PickingMode.Ignore;
            var seatSub = Text("", "cl-seat-sub");
            seatSub.pickingMode = PickingMode.Ignore;
            seatCol.Add(seatNum);
            seatCol.Add(seatSub);
            row.Add(seatCol);

            // แตะและกดค้างโดยไม่จับ pointer บนแถว เพื่อไม่ให้ขัดการเลื่อน ScrollView
            AttachRowTapAndLongPress(
                row,
                onTap: () => OnTapClubRow(def),
                onLongPress: () => ShowClubDetailModal(def));

            return new LiveRowRefs
            {
                Def = def,
                Row = row,
                SubLabel = subLbl,
                BaseSubText = baseSub,
                ReasonShowsFriend = reasonShowsFriend,
                FriendLabel = friendLbl,
                ConfirmLabel = confirmLbl,
                SeatCol = seatCol,
                SeatNumLabel = seatNum,
                SeatSubLabel = seatSub,
            };
        }

        /// <summary>
        /// จัดการแตะสั้นและกดค้าง (450ms) บนแถวใน ScrollView โดยไม่ใช้ CapturePointer
        /// จึงไม่ขวางการลากเลื่อนของ ScrollGestures และยกเลิกทันทีเมื่อมีการขยับนิ้ว/เมาส์หรือสกรอลล์
        /// </summary>
        void AttachRowTapAndLongPress(VisualElement row, Action onTap, Action onLongPress)
        {
            const float MoveCancelPx = 10f;
            const float ScrollCancelPx = 6f;
            const long LongPressMs = 450;

            int activePointer = -1;
            Vector2 startPos = default;
            float startScrollY = 0f;
            bool cancelled = false;
            bool longPressFired = false;
            IVisualElementScheduledItem holdTimer = null;

            void CancelPress()
            {
                cancelled = true;
                activePointer = -1;
                row.RemoveFromClassList("pressed");
                if (holdTimer != null)
                {
                    holdTimer.Pause();
                    holdTimer = null;
                }
            }

            row.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.pointerType == UnityEngine.UIElements.PointerType.mouse && e.button != 0) return;
                CancelPress();
                cancelled = false;
                longPressFired = false;
                activePointer = e.pointerId;
                startPos = (Vector2)e.position;
                startScrollY = _listScroll != null ? _listScroll.scrollOffset.y : 0f;
                row.AddToClassList("pressed");

                int capturedPointer = activePointer;
                holdTimer = row.schedule.Execute(() =>
                {
                    holdTimer = null;
                    if (cancelled || activePointer != capturedPointer || row.panel == null) return;

                    // หาก ScrollGestures หรือ ScrollView ยึด pointer ไปเลื่อนหน้าจอแล้ว ให้ยกเลิกทันที
                    var capturer = row.panel.GetCapturingElement(capturedPointer);
                    if (capturer != null && capturer != row)
                    {
                        CancelPress();
                        return;
                    }
                    float curScrollY = _listScroll != null ? _listScroll.scrollOffset.y : 0f;
                    if (Mathf.Abs(curScrollY - startScrollY) > ScrollCancelPx)
                    {
                        CancelPress();
                        return;
                    }

                    longPressFired = true;
                    activePointer = -1;
                    row.RemoveFromClassList("pressed");
                    onLongPress?.Invoke();
                }).StartingIn(LongPressMs);
            });

            row.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (cancelled || e.pointerId != activePointer) return;
                if (e.pointerType == UnityEngine.UIElements.PointerType.mouse && e.pressedButtons == 0)
                {
                    CancelPress();
                    return;
                }
                float curScrollY = _listScroll != null ? _listScroll.scrollOffset.y : 0f;
                if (((Vector2)e.position - startPos).magnitude > MoveCancelPx ||
                    Mathf.Abs(curScrollY - startScrollY) > ScrollCancelPx)
                {
                    CancelPress();
                }
            });

            row.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.pointerId != activePointer) return;
                float curScrollY = _listScroll != null ? _listScroll.scrollOffset.y : 0f;
                bool validTap = !cancelled && !longPressFired
                    && Mathf.Abs(curScrollY - startScrollY) <= ScrollCancelPx
                    && ((Vector2)e.position - startPos).magnitude <= MoveCancelPx + 2f
                    && row.worldBound.Contains(e.position);
                CancelPress();
                if (validTap) onTap?.Invoke();
            });

            row.RegisterCallback<PointerLeaveEvent>(_ => CancelPress());
            row.RegisterCallback<PointerCancelEvent>(_ => CancelPress());
            row.RegisterCallback<PointerCaptureOutEvent>(_ => CancelPress());
            row.RegisterCallback<DetachFromPanelEvent>(_ => CancelPress());
        }

        void OnTapClubRow(ClubCatalog.ClubDef def)
        {
            var cs = _state.clubs;
            var rt = ClubSystem.RuntimeOf(_state, def.Id);
            int cap = rt != null ? ClubSystem.EffectiveCapacity(def, rt) : def.BaseCapacity;
            int count = ClubSystem.DisplayedMemberCount(_session, rt, cap, _rushElapsed, _rushRunning);
            bool isFull = Math.Max(0, cap - count) == 0;
            bool isCurrent = cs.playerClubId == def.Id && cs.registeredYear == cs.academicYear;
            bool canEnroll = _isAddDrop || _rushRunning;

            var action = _tapState.HandleTap(def.Id, canEnroll, isFull, isCurrent);
            UpdateLiveCardsInPlace();

            switch (action)
            {
                case ClubSystem.RegistrationTapAction.OpenDetails:
                    ShowClubDetailModal(def);
                    break;
                case ClubSystem.RegistrationTapAction.SelectRow:
                    // แสดงกรอบเลือกและข้อความ "แตะอีกครั้งเพื่อยืนยัน" บนแถวแล้ว
                    break;
                case ClubSystem.RegistrationTapAction.ConfirmEnroll:
                    OnConfirmJoinClub(def, _isAddDrop);
                    break;
                case ClubSystem.RegistrationTapAction.OpenWaitlist:
                    OnConfirmJoinClub(def, _isAddDrop);
                    break;
                case ClubSystem.RegistrationTapAction.AlreadyIn:
                    _toast?.Invoke(Loc.Get("game.club.toast.already_in"));
                    break;
            }
        }

        void UpdateLiveCardsInPlace()
        {
            var cs = _state.clubs;
            string selectedId = _tapState.SelectedClubId;

            foreach (var kv in _liveCards)
            {
                var r = kv.Value;
                var rt = ClubSystem.RuntimeOf(_state, r.Def.Id);
                if (rt == null) continue;

                int cap = ClubSystem.EffectiveCapacity(r.Def, rt);
                int count = ClubSystem.DisplayedMemberCount(_session, rt, cap, _rushElapsed, _rushRunning);
                int left = Math.Max(0, cap - count);
                bool full = left == 0;
                bool low = !full && left <= 5;
                bool mid = !full && !low && left * 3 <= cap;   // เหลือไม่ถึง 1 ใน 3: ตัวเลขเริ่มเป็นสีเตือน
                bool isCurrent = cs.playerClubId == r.Def.Id && cs.registeredYear == cs.academicYear;

                // ถ้าชุมนุมที่กำลังเลือกอยู่เต็มกลางคัน ให้ยกเลิกสถานะเลือก
                if (full && _tapState.ClearIfSelected(r.Def.Id))
                    selectedId = _tapState.SelectedClubId;

                bool isSelected = !full && !isCurrent && selectedId == r.Def.Id;

                if (r.LastCount != count || r.LastFull != full)
                {
                    // ใกล้เต็มหรือเพิ่งเต็ม: ตัวเลขเด้งทุกครั้งที่มีคนแย่งไป
                    if (_rushRunning && r.LastCount >= 0 && (low || full)) Pop(r.SeatCol, 1.2f);
                    r.LastCount = count;
                    r.LastFull = full;
                    r.SeatCol.EnableInClassList("low", low && !isCurrent);
                    r.SeatNumLabel.EnableInClassList("mid", mid && !isCurrent);

                    r.Row.EnableInClassList("full", full);
                    r.Row.EnableInClassList("current", isCurrent);

                    if (isCurrent)
                    {
                        r.SeatNumLabel.text = Loc.Get("game.club.row.current_short");
                        r.SeatSubLabel.text = Loc.Format("game.club.seats_of_cap", cap);
                        r.SeatNumLabel.RemoveFromClassList("low");
                        r.SeatNumLabel.RemoveFromClassList("full");
                        r.SeatNumLabel.AddToClassList("current");
                        r.SeatSubLabel.RemoveFromClassList("low");
                        r.SeatSubLabel.RemoveFromClassList("full");
                    }
                    else if (full)
                    {
                        r.SeatNumLabel.text = Loc.Get("game.club.seats_full_short");
                        r.SeatSubLabel.text = Loc.Get("game.club.seats_join_waitlist");
                        r.SeatNumLabel.RemoveFromClassList("low");
                        r.SeatNumLabel.RemoveFromClassList("current");
                        r.SeatNumLabel.AddToClassList("full");
                        r.SeatSubLabel.RemoveFromClassList("low");
                        r.SeatSubLabel.AddToClassList("full");
                    }
                    else
                    {
                        r.SeatNumLabel.text = left.ToString();
                        r.SeatSubLabel.text = low
                            ? Loc.Get("game.club.seats_last")
                            : Loc.Format("game.club.seats_of_cap", cap);
                        r.SeatNumLabel.EnableInClassList("low", low);
                        r.SeatNumLabel.RemoveFromClassList("full");
                        r.SeatNumLabel.RemoveFromClassList("current");
                        r.SeatSubLabel.EnableInClassList("low", low);
                        r.SeatSubLabel.RemoveFromClassList("full");
                    }
                }

                if (r.LastSelected != isSelected)
                {
                    r.LastSelected = isSelected;
                    r.Row.EnableInClassList("selected", isSelected);
                    r.ConfirmLabel.style.display = isSelected ? DisplayStyle.Flex : DisplayStyle.None;
                }

                // แสดงชื่อเพื่อนที่เล็ง/อยู่ (ไม่ซ้ำถ้าแถว "เหมาะกับคุณ" ใช้เหตุผลเพื่อนอยู่แล้ว)
                string fText = r.ReasonShowsFriend ? "" : FriendTextForClub(r.Def.Id);
                if (!string.IsNullOrEmpty(fText))
                {
                    r.FriendLabel.text = fText;
                    r.FriendLabel.style.display = DisplayStyle.Flex;
                }
                else
                {
                    r.FriendLabel.style.display = DisplayStyle.None;
                }
            }

            // อัปเดตแผ่นรายละเอียดสดขณะที่เปิดอ่านอยู่ (เวลายังเดินต่อ)
            RefreshOpenDetailLive();
        }

        void RefreshOpenDetailLive()
        {
            if (string.IsNullOrEmpty(_detailClubId) || _detailSeatsLabel == null) return;
            var def = ClubCatalog.Find(_detailClubId);
            var rt = ClubSystem.RuntimeOf(_state, _detailClubId);
            if (def == null || rt == null) return;

            int cap = ClubSystem.EffectiveCapacity(def, rt);
            int count = ClubSystem.DisplayedMemberCount(_session, rt, cap, _rushElapsed, _rushRunning);
            int left = Math.Max(0, cap - count);
            bool full = left == 0;
            bool low = !full && left <= 5;
            bool isCurrent = _state.clubs.playerClubId == def.Id && _state.clubs.registeredYear == _state.clubs.academicYear;

            _detailSeatsLabel.text = full
                ? Loc.Format("game.club.detail.seats_full", cap)
                : (low
                    ? Loc.Format("game.club.detail.seats_low", left, cap)
                    : Loc.Format("game.club.detail.seats_avail", left, cap));
            _detailSeatsLabel.EnableInClassList("low", low);
            _detailSeatsLabel.EnableInClassList("full", full);

            if (_detailFriendsLabel != null)
            {
                string fText = DetailedFriendsForClub(def.Id);
                _detailFriendsLabel.text = string.IsNullOrEmpty(fText) ? Loc.Get("game.club.detail.friends_none") : fText;
            }

            if (_detailCtaLabel != null && (_isAddDrop || _rushRunning))
            {
                if (isCurrent) _detailCtaLabel.text = Loc.Get("game.club.btn.current");
                else if (full) _detailCtaLabel.text = Loc.Get("game.club.detail.btn_waitlist");
                else _detailCtaLabel.text = Loc.Get("game.club.detail.btn_join");
            }
        }

        /// <summary>
        /// แผ่นรายละเอียดชุมนุม (เปิดเมื่อแตะก่อนเริ่ม หรือกดค้างระหว่างนับถอยหลัง/Add-Drop)
        /// แสดงครูที่ปรึกษา เกณฑ์คัดตัว แอร์ ช่วงชั้น ที่นั่ง และเพื่อน — ตัวจับเวลายังเดินต่อขณะเปิดอ่าน
        /// </summary>
        void ShowClubDetailModal(ClubCatalog.ClubDef def)
        {
            if (_subDialogHost == null || def == null) return;
            _tapState.Clear();
            UpdateLiveCardsInPlace();

            // สำคัญ: ไม่หยุดตัวจับเวลา (_rushPaused คงเดิม) ให้เวลาเดินต่อระหว่างอ่านรายละเอียด
            _subDialogHost.Clear();
            _subDialogHost.style.display = DisplayStyle.Flex;
            ClearDetailRefs();
            _detailClubId = def.Id;

            var backdropTap = Box("cl-sub-backdrop");
            Tap(backdropTap, DismissDetailModal);
            _subDialogHost.Add(backdropTap);

            var card = Box("cl-detail-modal");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

            // หัวแผ่นรายละเอียด
            var head = Box("cl-sheet-head");
            var badge = Box("cl-row-icon", "lg");
            badge.Add(EmojiLabel(EmojiForClub(def), "cl-detail-emoji"));
            head.Add(badge);

            var titles = Box("cl-head-titles");
            titles.Add(Text(def.LocalizedName, "cl-detail-title", "bold"));
            titles.Add(Text(ClubCatalog.CategoryLabel(def.Category), "cl-detail-cat"));
            head.Add(titles);

            var closeBtn = Box("gm-sheet-icon-btn");
            closeBtn.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(closeBtn, DismissDetailModal);
            head.Add(closeBtn);
            card.Add(head);

            card.Add(Text(def.LocalizedDesc, "cl-desc"));

            // ตารางข้อมูลสำคัญ 6 แถว: ที่นั่ง · ครูที่ปรึกษา · เกณฑ์คัดตัว · แอร์ · ระดับชั้น · เพื่อน
            var infoBox = Box("cl-info-box");

            _detailSeatsLabel = AddDetailInfoRow(infoBox, Loc.Get("game.club.detail.seats"), "", first: true);

            var advisor = ClubSystem.AdvisorOf(_state, def.Id);
            string advisorVal = advisor != null
                ? Loc.Format("game.club.detail.advisor_val", GameText.TeacherName(advisor), Loc.Get("game.people.temper." + advisor.temper))
                : Loc.Get("game.club.detail.advisor_none");
            AddDetailInfoRow(infoBox, Loc.Get("game.club.detail.advisor"), advisorVal, first: false);

            string auditionVal;
            string auditionTone = "";
            if (def.AccessKind == ClubCatalog.AccessAudition)
            {
                bool pass = ClubSystem.CheckAudition(_state, def, out string hint);
                auditionVal = pass
                    ? Loc.Get("game.club.detail.audition_pass")
                    : Loc.Format("game.club.detail.audition_req", hint);
                auditionTone = pass ? "pass" : "warn";
            }
            else
            {
                auditionVal = Loc.Get("game.club.detail.audition_none");
            }
            var audLbl = AddDetailInfoRow(infoBox, Loc.Get("game.club.detail.audition"), auditionVal, first: false);
            if (!string.IsNullOrEmpty(auditionTone)) audLbl.AddToClassList(auditionTone);

            AddDetailInfoRow(
                infoBox,
                Loc.Get("game.club.detail.aircon"),
                Loc.Get(def.HasAirCon ? "game.club.detail.aircon_yes" : "game.club.detail.aircon_no"),
                first: false);

            AddDetailInfoRow(infoBox, Loc.Get("game.club.detail.grades"), GradeBandLabel(def.GradeBand), first: false);

            string friendsVal = DetailedFriendsForClub(def.Id);
            _detailFriendsLabel = AddDetailInfoRow(
                infoBox,
                Loc.Get("game.club.detail.friends"),
                string.IsNullOrEmpty(friendsVal) ? Loc.Get("game.club.detail.friends_none") : friendsVal,
                first: false);

            card.Add(infoBox);

            // ปุ่มล่าง: "ตกลง" ก่อนนับถอยหลัง · "เข้าชุมนุมนี้" ระหว่างนับถอยหลังหรือ Add/Drop
            bool canEnroll = _isAddDrop || _rushRunning;
            _detailCtaBtn = Box("cl-detail-cta");
            _detailCtaLabel = Text(
                Loc.Get(canEnroll ? "game.club.detail.btn_join" : "game.club.detail.btn_ok"),
                "cl-detail-cta-txt", "bold");
            _detailCtaBtn.Add(_detailCtaLabel);
            Tap(_detailCtaBtn, () =>
            {
                // เวลาสำรวจหมดพอดีตอนกำลังกด "ตกลง": ไม่นับเป็นการเข้าชุมนุม
                bool liveNow = _isAddDrop || (_rushRunning && _rushElapsed > 0.6f);
                DismissDetailModal();
                if (!liveNow) return;
                bool isCurrent = _state.clubs.playerClubId == def.Id && _state.clubs.registeredYear == _state.clubs.academicYear;
                if (isCurrent) return;
                OnConfirmJoinClub(def, _isAddDrop);
            });
            card.Add(_detailCtaBtn);

            _subDialogHost.Add(card);
            RefreshOpenDetailLive();
        }

        static Label AddDetailInfoRow(VisualElement box, string label, string value, bool first)
        {
            var row = Box("cl-info-row");
            if (first) row.AddToClassList("first");
            row.Add(Text(label, "cl-info-key", "medium"));
            var val = Text(value, "cl-info-val");
            row.Add(val);
            box.Add(row);
            return val;
        }

        void DismissDetailModal()
        {
            ClearDetailRefs();
            if (_subDialogHost != null)
            {
                _subDialogHost.Clear();
                _subDialogHost.style.display = DisplayStyle.None;
            }
        }

        void OnConfirmJoinClub(ClubCatalog.ClubDef def, bool isAddDrop)
        {
            if (!isAddDrop && !_rushRunning) return;

            if (ClubSystem.TryEnrollPlayer(_state, def.Id, out string failReason, out string failDetail, isAddDrop))
            {
                SfxPlayer.Play(isAddDrop ? SfxId.Positive : SfxId.Sparkle);
                StopLiveTicker();
                if (!isAddDrop) ClubSystem.FinalizeLiveRegistration(_state, _session);
                CloseOverlay();
                SaveQuiet();
                // หลังปิดคลื่น NPC ที่เหลือเลือกเสร็จทันที บอกจำนวนสมาชิกสุดท้ายให้ผู้เล่นเห็น (หน้าลงทะเบียนปิดไปก่อนตัวเลขจะขึ้น)
                int members = ClubSystem.RuntimeOf(_state, def.Id)?.memberCount ?? 0;
                _toast?.Invoke(isAddDrop
                    ? Loc.Format("game.club.toast.transferred", def.LocalizedName)
                    : Loc.Format("game.club.toast.enrolled_count", def.LocalizedName, members));
                _refreshStudy?.Invoke();
                return;
            }

            if (failReason == "full" || failReason == "audition_failed")
            {
                ShowWaitlistOrOverrideDialog(def, failReason, failDetail, isAddDrop);
            }
            else if (failReason == "already_in")
            {
                _toast?.Invoke(Loc.Get("game.club.toast.already_in"));
            }
            else
            {
                _toast?.Invoke(Loc.Get("game.club.err.generic"));
            }
        }

        /// <summary>ป๊อปอัปเมื่อชุมนุมเต็มหรือคัดตัวไม่ผ่าน: ใช้รูปแบบการ์ดตัดสินใจใหญ่ (#237) น้ำหนักเท่ากัน</summary>
        void ShowWaitlistOrOverrideDialog(ClubCatalog.ClubDef def, string failReason, string failDetail, bool isAddDrop)
        {
            if (_subDialogHost == null) return;
            ClearDetailRefs();
            _rushPaused = true; // หยุดเวลาชั่วคราวขณะผู้เล่นตัดสินใจเรื่องสำรอง/ขอโควตา
            _subDialogHost.Clear();
            _subDialogHost.style.display = DisplayStyle.Flex;

            var box = Box("cl-dec-modal");
            bool isFull = failReason == "full";

            var badge = Box("cl-dec-badge");
            badge.Add(Icon(isFull ? LineIconKind.Users : LineIconKind.Lock, "cl-dec-badge-icon"));
            box.Add(badge);

            box.Add(Text(
                Loc.Format(isFull ? "game.club.dialog.full_title" : "game.club.dialog.audition_title", def.LocalizedName),
                "cl-dec-title", "bold"));
            box.Add(Box("cl-dec-rule"));

            var explain = Box("cl-dec-explain");
            string desc = isFull
                ? Loc.Get("game.club.dialog.full_ask_waitlist")
                : (failDetail + "\n" + Loc.Get("game.club.dialog.audition_ask_waitlist"));
            explain.Add(Text(desc, "cl-dec-body"));
            box.Add(explain);

            var choices = Box("cl-dec-choices");

            // 1. ลงชื่อเป็นชุมนุมสำรอง (Waitlist)
            choices.Add(BuildDecisionCard(
                LineIconKind.Clock,
                Loc.Get("game.club.dialog.btn_waitlist"),
                Loc.Get("game.club.dialog.waitlist_sub"),
                () =>
                {
                    ClubSystem.SetWaitlist(_state, def.Id);
                    SaveQuiet();
                    _toast?.Invoke(Loc.Format("game.club.toast.waitlist_set", def.LocalizedName));
                    DismissSubDialog();
                }));

            // 2. ขอครูที่ปรึกษาขยายโควตาพิเศษ (เมื่อเต็มและยังไม่เคยขอ)
            var rt = ClubSystem.RuntimeOf(_state, def.Id);
            if (isFull && rt != null && rt.extraCapacity < GameCatalog.ClubMaxOverrideSeats && !_state.clubs.overrideTriedClubs.Contains(def.Id))
            {
                VisualElement ovCard = null;
                ovCard = BuildDecisionCard(
                    LineIconKind.Chat,
                    Loc.Get("game.club.dialog.btn_override"),
                    Loc.Get("game.club.dialog.override_sub"),
                    () =>
                    {
                        bool ok = ClubSystem.TryQuotaOverride(_state, def.Id, out string msgKey);
                        SaveQuiet();
                        if (ok)
                        {
                            StopLiveTicker();
                            if (!isAddDrop) ClubSystem.FinalizeLiveRegistration(_state, _session);
                            CloseOverlay();
                            _toast?.Invoke(Loc.Format(msgKey, def.LocalizedName));
                            _refreshStudy?.Invoke();
                        }
                        else
                        {
                            _toast?.Invoke(Loc.Get(msgKey));
                            if (ovCard != null) ovCard.style.display = DisplayStyle.None;
                        }
                    });
                choices.Add(ovCard);
            }

            // 3. กลับไปเลือกชุมนุมอื่น
            choices.Add(BuildDecisionCard(
                LineIconKind.ChevronLeft,
                Loc.Get("game.club.dialog.btn_pick_other"),
                Loc.Get("game.club.dialog.pick_other_sub"),
                DismissSubDialog));

            box.Add(choices);
            _subDialogHost.Add(box);
        }

        static VisualElement BuildDecisionCard(LineIconKind icon, string title, string sub, Action action)
        {
            var card = Box("cl-dec-card");
            var iconWrap = Box("cl-dec-icon-wrap");
            iconWrap.Add(Icon(icon, "cl-dec-icon"));
            card.Add(iconWrap);

            var copy = Box("cl-dec-copy");
            copy.Add(Text(title, "cl-dec-card-title", "bold"));
            copy.Add(Text(sub, "cl-dec-card-sub"));
            card.Add(copy);

            card.Add(Icon(LineIconKind.ChevronRight, "cl-dec-arrow"));
            Tap(card, action);
            return card;
        }

        void ShowTimeoutDialog()
        {
            if (_subDialogHost == null) return;
            ClearDetailRefs();
            _subDialogHost.Clear();
            _subDialogHost.style.display = DisplayStyle.Flex;

            var central = ClubCatalog.CentralClub;
            var box = Box("cl-dec-modal");
            var badge = Box("cl-dec-badge");
            badge.Add(Icon(LineIconKind.Clock, "cl-dec-badge-icon"));
            box.Add(badge);

            box.Add(Text(Loc.Get("game.club.timeout.title"), "cl-dec-title", "bold"));
            box.Add(Box("cl-dec-rule"));

            var explain = Box("cl-dec-explain");
            explain.Add(Text(Loc.Format("game.club.timeout.desc", central?.LocalizedName ?? ""), "cl-dec-body"));
            box.Add(explain);

            var okBtn = Box("cl-detail-cta");
            okBtn.Add(Text(Loc.Get("game.club.timeout.ok"), "cl-detail-cta-txt", "bold"));
            Tap(okBtn, () =>
            {
                CloseOverlay();
                _refreshStudy?.Invoke();
            });
            box.Add(okBtn);
            _subDialogHost.Add(box);
        }

        void DismissSubDialog()
        {
            ClearDetailRefs();
            if (_subDialogHost != null)
            {
                _subDialogHost.Clear();
                _subDialogHost.style.display = DisplayStyle.None;
            }
            _lastTickRealtime = Time.realtimeSinceStartupAsDouble;
            _rushPaused = false;
        }

        // ================= Helpers =================

        int FriendCountForClub(string clubId)
        {
            if (_session != null)
            {
                int n = 0;
                if (_session.FriendJoined.TryGetValue(clubId, out var j)) n += j.Count;
                if (_session.FriendTargets.TryGetValue(clubId, out var t)) n += t.Count;
                return n;
            }
            return CloseFriendsInClub(clubId).Count;
        }

        List<int> CloseFriendsInClub(string clubId)
        {
            var res = new List<int>();
            var students = _state?.world?.students;
            if (students == null || string.IsNullOrEmpty(clubId)) return res;
            int myId = _state.player?.studentId ?? -1;
            var seen = new HashSet<int>();
            if (_state.Me != null && _state.Me.friend >= 0 && _state.Me.friend < students.Count && _state.Me.friend != myId)
            {
                if (students[_state.Me.friend]?.club == clubId && seen.Add(_state.Me.friend))
                    res.Add(_state.Me.friend);
            }
            if (_state.relations != null)
            {
                foreach (var r in _state.relations)
                {
                    if (r == null || r.teacher >= 0 || r.student < 0 || r.student == myId || r.student >= students.Count) continue;
                    if (r.close >= 20 && students[r.student]?.club == clubId && seen.Add(r.student))
                        res.Add(r.student);
                }
            }
            return res;
        }

        string FriendTextForClub(string clubId)
        {
            var students = _state?.world?.students;
            if (students == null) return "";
            if (_session != null)
            {
                if (_session.FriendJoined.TryGetValue(clubId, out var joined) && joined.Count > 0)
                {
                    var names = joined.Take(2).Where(id => id >= 0 && id < students.Count)
                        .Select(id => GameText.Nick(students[id])).ToArray();
                    if (names.Length > 0)
                        return Loc.Format("game.club.friend_in", string.Join(", ", names));
                }
                if (_session.FriendTargets.TryGetValue(clubId, out var eyeing) && eyeing.Count > 0)
                {
                    var names = eyeing.Take(2).Where(id => id >= 0 && id < students.Count)
                        .Select(id => GameText.Nick(students[id])).ToArray();
                    if (names.Length > 0)
                        return Loc.Format("game.club.friend_eyeing", string.Join(", ", names));
                }
                return "";
            }
            var inClub = CloseFriendsInClub(clubId);
            if (inClub.Count > 0)
            {
                var names = inClub.Take(2).Select(id => GameText.Nick(students[id])).ToArray();
                return Loc.Format("game.club.friend_in", string.Join(", ", names));
            }
            return "";
        }

        string DetailedFriendsForClub(string clubId)
        {
            var students = _state?.world?.students;
            if (students == null) return "";
            var parts = new List<string>();
            if (_session != null)
            {
                var joinedSet = new HashSet<int>();
                if (_session.FriendJoined.TryGetValue(clubId, out var joined) && joined.Count > 0)
                {
                    var names = joined.Take(4).Where(id => id >= 0 && id < students.Count && joinedSet.Add(id))
                        .Select(id => GameText.Nick(students[id])).ToArray();
                    if (names.Length > 0)
                        parts.Add(Loc.Format("game.club.friend_in", string.Join(", ", names)));
                }
                if (_session.FriendTargets.TryGetValue(clubId, out var eyeing) && eyeing.Count > 0)
                {
                    var names = eyeing.Where(id => id >= 0 && id < students.Count && !joinedSet.Contains(id))
                        .Take(4).Select(id => GameText.Nick(students[id])).ToArray();
                    if (names.Length > 0)
                        parts.Add(Loc.Format("game.club.friend_eyeing", string.Join(", ", names)));
                }
            }
            else
            {
                var inClub = CloseFriendsInClub(clubId);
                if (inClub.Count > 0)
                {
                    var names = inClub.Take(4).Select(id => GameText.Nick(students[id])).ToArray();
                    parts.Add(Loc.Format("game.club.friend_in", string.Join(", ", names)));
                }
            }
            return string.Join("\n", parts);
        }

        static void AddStatCol(VisualElement box, string label, string val, bool first, bool crit = false)
        {
            var col = Box("st-bucket-col");
            if (first) col.AddToClassList("first");
            col.Add(Text(label, "st-bucket-label"));
            var v = Text(val, "st-bucket-num", "bold");
            if (crit) v.AddToClassList("cl-crit-txt");
            col.Add(v);
            box.Add(col);
        }

        string RoomLabel(Student s)
        {
            if (s == null || _state?.world?.rooms == null || s.room < 0 || s.room >= _state.world.rooms.Count)
                return "ม." + (s?.grade ?? 1);
            var r = _state.world.rooms[s.room];
            return "ม." + r.grade + "/" + r.number;
        }

        static string FormatCountdown(float sec)
        {
            int s = Math.Max(0, Mathf.CeilToInt(sec));
            int mm = s / 60;
            int ss = s % 60;
            return mm.ToString("00") + ":" + ss.ToString("00");
        }

        static string GradeBandLabel(string band)
        {
            if (band == ClubCatalog.BandLower) return Loc.Get("game.club.band.lower");
            if (band == ClubCatalog.BandUpper) return Loc.Get("game.club.band.upper");
            return Loc.Get("game.club.band.all");
        }

        /// <summary>ไอคอนเฉพาะรายชุมนุมครบทั้ง 90 ชุมนุม อิงตามเนื้อหาและชื่อชุมนุม (วาดเป็น Duolingo Cozy Flat Solid ผ่าน EmojiGlyph)</summary>
        static string EmojiForClub(ClubCatalog.ClubDef def)
        {
            if (def == null) return "🏫";
            switch (def.Id)
            {
                // 1. ภาษาไทย (8)
                case "th_library": return "📚";
                case "th_calligraphy": return "✍️";
                case "th_chant": return "🎵";
                case "th_literature": return "📝";
                case "th_debate": return "🗣️";
                case "th_broadcast": return "📻";
                case "th_critique": return "🔍";
                case "th_drama": return "🎭";

                // 2. คณิตศาสตร์ (8)
                case "ma_speed": return "⚡";
                case "ma_origami": return "📐";
                case "ma_puzzle": return "🧩";
                case "ma_amath": return "🧮";
                case "ma_chess": return "♟️";
                case "ma_boardgame": return "🎲";
                case "ma_olympiad": return "🏆";
                case "ma_stats": return "📊";

                // 3. วิทยาศาสตร์และเทคโนโลยี (10)
                case "sc_jrlab": return "🧪";
                case "sc_maker": return "💡";
                case "sc_nature": return "🔬";
                case "sc_env": return "🌳";
                case "sc_astro": return "🔭";
                case "sc_robot": return "🤖";
                case "sc_esports": return "🎮";
                case "sc_research": return "🔬";
                case "sc_drone": return "🚁";
                case "sc_cyber": return "💻";

                // 4. สังคมศึกษาฯ (9)
                case "so_guide": return "🧭";
                case "so_ethics": return "🙏";
                case "so_scout": return "🚩";
                case "so_volunteer": return "🤝";
                case "so_yc": return "💬";
                case "so_prefect": return "🛡️";
                case "so_geo": return "🌏";
                case "so_civic": return "📣";
                case "so_geopol": return "🌐";

                // 5. ภาษาต่างประเทศ (8)
                case "en_fun": return "🎉";
                case "en_scrabble": return "🔤";
                case "en_asiapop": return "🏮";
                case "en_speaking": return "🎤";
                case "en_movie": return "🎬";
                case "en_dub": return "🎧";
                case "en_mun": return "🌐";
                case "en_korean": return "💬";

                // 6. สุขศึกษาและพลศึกษา (12)
                case "hl_rec": return "🤸";
                case "hl_petanque": return "🎯";
                case "hl_futsal": return "⚽";
                case "hl_football": return "🏟️";
                case "hl_basket": return "🏀";
                case "hl_volley": return "🏐";
                case "hl_badminton": return "🏸";
                case "hl_pingpong": return "🏓";
                case "hl_track": return "👟";
                case "hl_martial": return "🥋";
                case "hl_cheer": return "📣";
                case "hl_fitness": return "🩺";

                // 7. ศิลปะ (11)
                case "ar_water": return "🎨";
                case "ar_sculpt": return "🏺";
                case "ar_choir": return "🎤";
                case "ar_band": return "🎺";
                case "ar_thaimusic": return "🥁";
                case "ar_dance": return "👑";
                case "ar_popband": return "🎸";
                case "ar_cover": return "🎵";
                case "ar_manga": return "🖊️";
                case "ar_portfolio": return "📐";
                case "ar_cosplay": return "🧵";

                // 8. การงานอาชีพ (9)
                case "ca_agri": return "🌱";
                case "ca_diy": return "🧵";
                case "ca_floral": return "🌸";
                case "ca_cooking": return "🍳";
                case "ca_bakery": return "🧁";
                case "ca_av": return "📷";
                case "ca_repair": return "🛠️";
                case "ca_barista": return "☕";
                case "ca_coop": return "🏪";

                // 9. กลุ่มวิชาเสริมและเฉพาะสาย ม.4-6 (15)
                case "hs_bio": return "🩺";
                case "hs_chem": return "🧪";
                case "hs_phys": return "🚀";
                case "hs_ai": return "🤖";
                case "hs_finance": return "📊";
                case "hs_startup": return "🚀";
                case "hs_zh": return "🏮";
                case "hs_ja": return "🌸";
                case "hs_fr": return "🗼";
                case "hs_euro": return "🌐";
                case "hs_epmedia": return "📻";
                case "hs_law": return "⚖️";
                case "hs_journal": return "🗞️";
                case "hs_film": return "🎬";
                case "hs_graphic": return "💻";

                default:
                    return EmojiForCategory(def.Category);
            }
        }

        static string EmojiForCategory(string category)
        {
            switch (category)
            {
                case ClubCatalog.CatThai: return "📖";
                case ClubCatalog.CatMath: return "♟️";
                case ClubCatalog.CatScience: return "🔬";
                case ClubCatalog.CatSocial: return "🤝";
                case ClubCatalog.CatEnglish: return "🌐";
                case ClubCatalog.CatHealth: return "⚽";
                case ClubCatalog.CatArts: return "🎨";
                case ClubCatalog.CatCareer: return "🧁";
                case ClubCatalog.CatHsElective: return "🎓";
                default: return "🏫";
            }
        }

        static ScrollView VerticalScroll(params string[] classes)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            foreach (var c in classes)
                if (!string.IsNullOrEmpty(c)) scroll.AddToClassList(c);
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            return scroll;
        }

        static Label EmojiLabel(string emoji, string cls) => EmojiGlyph(emoji, cls);

        (VisualElement scrim, VisualElement sheet) CreateBottomSheet()
        {
            var scrim = Box("st-sheet-scrim");
            Tap(scrim, () => CloseOverlay());

            var sheet = Box("st-sheet");
            sheet.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.Add(sheet);
            _overlayHost.Add(scrim);
            _overlay = scrim;

            sheet.style.opacity = 0;
            scrim.style.opacity = 0;
            Tween.Run(sheet, 0.28f, Easing.OutCubic, t =>
            {
                scrim.style.opacity = Mathf.Clamp01(t * 1.6f);
                sheet.style.opacity = Mathf.Clamp01(t * 2f);
                sheet.style.translate = new Translate(0, 100f * (1f - t));
            });
            return (scrim, sheet);
        }

        (VisualElement scrim, VisualElement card) CreateCenterModal(bool allowScrimClose)
        {
            var scrim = Box("st-modal-scrim", "mid");   // หน้าต่างเรื่องราวชมรมอยู่กลางจอ ไม่ติดขอบล่าง
            if (allowScrimClose) Tap(scrim, () => { SfxPlayer.Play(SfxId.SheetClose); CloseOverlay(); }, SfxId.None);

            var card = Box("st-modal-card", "mid");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.Add(card);
            _overlayHost.Add(scrim);
            _overlay = scrim;
            SfxPlayer.Play(SfxId.SheetOpen);

            // หน้าต่างลอยขึ้นจากขอบล่างแบบเดียวกับหน้าตัดสินใจและหน้าคุย (ผู้ออกแบบสั่ง 2026-12-09)
            scrim.style.opacity = 0;
            Tween.Run(card, 0.3f, Easing.OutCubic, t =>
            {
                scrim.style.opacity = Mathf.Clamp01(t * 1.6f);
                card.style.translate = new Translate(0, 40f * (1f - t));
            });
            return (scrim, card);
        }

        void SaveQuiet()
        {
            try { GameSave.Save(_state); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
