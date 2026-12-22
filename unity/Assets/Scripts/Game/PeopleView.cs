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
    /// หน้าผู้คน (แท็บ people):
    /// 1. ปุ่มใหญ่ 2 โหมด: ห้องเรียน (15 ห้อง/ชั้น, Grid 3 คอลัมน์) และ สำรวจผู้คน (Browse เพื่อน/ครู, ค้นหา, กรอง/เรียงด้านล่าง)
    /// 2. Card กลางจอเมื่อกดตัวละคร พร้อมโครงปุ่มโต้ตอบสำหรับระบบในอนาคต
    /// </summary>
    public sealed class PeopleView
    {
        const int PageSize = 36;

        readonly GameState _state;
        readonly VisualElement _modalHost;
        readonly VisualElement _page;

        // สถานะโหมดและตัวกรอง (คงอยู่ข้ามเทิร์นและตอนเปลี่ยนภาษา)
        string _mode = "classrooms"; // classrooms · browse
        int _selectedGrade = 1;
        int _selectedRoomId = -1;

        string _category = "students"; // students · teachers
        string _search = "";
        bool _studentStarredOnly;
        string _relFilter = "all";
        string _partyFilter = "all";
        string _roleFilter = "all";
        string _gradeFilter = "all";
        string _groupFilter = "all";
        string _sortBy = "relation";

        bool _teacherStarredOnly;
        string _teacherRelFilter = "all";
        string _teacherRoleFilter = "all";
        string _teacherTemperFilter = "all";
        string _teacherProgFilter = "all";
        string _teacherSortBy = "relation";

        int _visibleCount = PageSize;

        // จุดอัปเดตเฉพาะส่วนเพื่อไม่ให้ช่องค้นหาเสียโฟกัสระหว่างพิมพ์
        VisualElement _browseBodyHost;
        Label _browseCountLabel;
        VisualElement _browseResetBtn;
        ScrollView _browseScroll;

        readonly Action _showActivityFeed;
        readonly Action _showPeopleTab;
        readonly Action _onStateChanged;

        public PeopleView(GameState state, VisualElement modalHost, Action showActivityFeed, Action showPeopleTab = null, Action onStateChanged = null)
        {
            _state = state;
            _modalHost = modalHost;
            _showActivityFeed = showActivityFeed;
            _showPeopleTab = showPeopleTab;
            _onStateChanged = onStateChanged;
            _page = Box("gm-page", "gm-people-page");
            _page.name = "gm-page-people";
            InitDefaultRoom();
        }

        void InitDefaultRoom()
        {
            var rooms = _state?.world?.rooms;
            if (rooms == null || rooms.Count == 0) return;
            if (_selectedRoomId >= 0 && _selectedRoomId < rooms.Count) return;
            int myRoom = _state.world.playerRoom;
            if (myRoom >= 0 && myRoom < rooms.Count)
            {
                _selectedRoomId = myRoom;
                _selectedGrade = rooms[myRoom].grade;
            }
            else
            {
                _selectedRoomId = 0;
                _selectedGrade = rooms[0].grade;
            }
        }

        public VisualElement Build()
        {
            SocialSystem.Ensure(_state);
            InitDefaultRoom();
            // จำตำแหน่งเลื่อนไว้ สร้างหน้าใหม่แล้วคืนตำแหน่งเดิม (เปลี่ยนโหมดเท่านั้นที่กลับไปบนสุด)
            var keepOffsets = _page.Query<ScrollView>().ToList().Select(v => v.scrollOffset).ToList();
            bool sameMode = _lastBuiltMode == _mode;
            _page.Clear();

            _page.Add(BuildModeSwitcher());
            if (_mode == "classrooms")
                _page.Add(BuildClassroomsMode());
            else
                _page.Add(BuildBrowseMode());

            if (sameMode && keepOffsets.Count > 0)
            {
                var views = _page.Query<ScrollView>().ToList();
                _page.schedule.Execute(() =>
                {
                    for (int i = 0; i < views.Count && i < keepOffsets.Count; i++)
                        views[i].scrollOffset = keepOffsets[i];
                });
            }
            _lastBuiltMode = _mode;
            _builtSignature = StateSignature();
            return _page;
        }

        string _lastBuiltMode;
        long _builtSignature;

        /// <summary>ค่าย่อของสถานะที่หน้านี้แสดง ใช้ตัดสินว่าต้องสร้างหน้าใหม่ไหมตอนสลับกลับมาแท็บผู้คน</summary>
        long StateSignature()
        {
            long sig = _state.clock.Turn * 1000003L + _state.player.energy * 7919L + _state.player.money;
            if (_state.relations != null)
                foreach (var r in _state.relations)
                    if (r != null && r.known) sig = sig * 31 + r.close * 3 + r.trust * 5 + r.respect * 7 + (r.starred ? 1 : 0);
            return sig;
        }

        /// <summary>สร้างหน้าใหม่เฉพาะเมื่อข้อมูลเปลี่ยนจากตอนสร้างครั้งก่อน (กันตำแหน่งเลื่อนเด้งโดยไม่จำเป็น)</summary>
        public void RefreshIfStale()
        {
            if (StateSignature() != _builtSignature) Build();
        }

        // ================= ปุ่มใหญ่ 2 โหมดด้านบน =================

        VisualElement BuildModeSwitcher()
        {
            var row = Box("gm-people-modes");
            row.Add(ModeButton("classrooms", LineIconKind.School, Loc.Get("game.people.mode.classrooms")));
            row.Add(ModeButton("browse", LineIconKind.Search, Loc.Get("game.people.mode.browse")));
            return row;
        }

        VisualElement ModeButton(string id, LineIconKind icon, string label)
        {
            bool selected = _mode == id;
            var btn = Box("gm-people-mode-btn");
            btn.name = "gm-people-mode-" + id;
            btn.EnableInClassList("selected", selected);
            var ic = Icon(icon, "gm-people-mode-icon");
            ic.emphasized = selected;
            btn.Add(ic);
            btn.Add(Text(label, "gm-people-mode-label", selected ? "bold" : "medium"));
            Tap(btn, () =>
            {
                if (_mode == id) return;
                _mode = id;
                Build();
            });
            return btn;
        }

        // ================= โหมดห้องเรียน (15 ห้อง/ชั้น) =================

        VisualElement BuildClassroomsMode()
        {
            var wrap = Box("gm-people-content");
            var rooms = _state.world.rooms;
            if (rooms == null || rooms.Count == 0) return wrap;

            // แถบเลือกชั้น ม.1–ม.6 (กระจายเต็มความกว้างเท่ากัน)
            var gradeRow = Box("gm-grade-bar");
            for (int g = 1; g <= GameCatalog.Grades; g++)
            {
                int grade = g;
                bool active = _selectedGrade == grade;
                var chip = Box("gm-grade-chip");
                chip.EnableInClassList("selected", active);
                chip.Add(Text(Loc.Format("game.people.grade_short", grade, grade + 6), "gm-grade-label", active ? "bold" : "medium"));
                Tap(chip, () =>
                {
                    if (_selectedGrade == grade) return;
                    _selectedGrade = grade;
                    var first = rooms.FirstOrDefault(r => r.grade == grade);
                    if (first != null) _selectedRoomId = first.id;
                    Build();
                });
                gradeRow.Add(chip);
            }
            wrap.Add(gradeRow);

            int myRoomIdx = _state.world.playerRoom;

            // แถบสี่เหลี่ยมเรียงยาว 15 ห้องต่อชั้น (แสดงเลขห้องสั้นๆ 1–15)
            var corridor = new ScrollView(ScrollViewMode.Horizontal);
            corridor.AddToClassList("gm-corridor-scroll");
            corridor.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            corridor.verticalScrollerVisibility = ScrollerVisibility.Hidden;

            var gradeRooms = rooms.Where(r => r.grade == _selectedGrade).OrderBy(r => r.number).ToList();
            var strip = Box("gm-corridor-row");
            foreach (var r in gradeRooms)
            {
                bool isSelected = r.id == _selectedRoomId;
                bool isMine = r.id == myRoomIdx;
                var rect = Box("gm-room-rect");
                rect.name = "gm-room-" + r.grade + "-" + r.number;
                rect.EnableInClassList("selected", isSelected);
                rect.EnableInClassList("mine", isMine);
                if (r.kind != "regular") rect.AddToClassList(r.kind);

                rect.Add(Text(r.number.ToString(), "gm-room-rect-num", "bold"));
                if (isMine)
                {
                    var tag = Text(Loc.Get("game.people.my_room_tag"), "gm-room-rect-tag", "bold");
                    tag.AddToClassList("mine-tag");
                    rect.Add(tag);
                }
                else if (r.kind != "regular")
                {
                    var tag = Text(Loc.Get("game.program." + r.kind), "gm-room-rect-tag", "bold");
                    tag.AddToClassList(r.kind);
                    rect.Add(tag);
                }

                int roomId = r.id;
                Tap(rect, () =>
                {
                    if (_selectedRoomId == roomId) return;
                    _selectedRoomId = roomId;
                    Build();
                });
                strip.Add(rect);
            }
            corridor.Add(strip);
            AttachHorizontalDrag(corridor);
            wrap.Add(corridor);

            // ข้อมูลห้องเรียนที่เลือก
            var activeRoom = _selectedRoomId >= 0 && _selectedRoomId < rooms.Count ? rooms[_selectedRoomId] : gradeRooms.FirstOrDefault();
            if (activeRoom == null) return wrap;

            var relMap = PeopleSystem.StudentRelationMap(_state);
            var students = _state.world.students
                .Where(st => st.room == activeRoom.id)
                .ToList();

            var banner = Box("gm-room-banner");
            var bLeft = Box("gm-room-banner-left");
            string title = GameText.RoomLabel(activeRoom);
            if (activeRoom.id == myRoomIdx)
                title += " " + Loc.Get("game.people.room_mine_paren");
            bLeft.Add(Text(title, "gm-room-banner-title", "bold"));

            string sub;
            if (activeRoom.homeroomTeacher >= 0 && activeRoom.homeroomTeacher < _state.world.teachers.Count)
                sub = Loc.Format("game.people.homeroom_info",
                    GameText.TeacherName(_state.world.teachers[activeRoom.homeroomTeacher]),
                    students.Count);
            else
                sub = Loc.Format("game.people.room_info",
                    Loc.Get("game.people.program_desc." + activeRoom.kind),
                    students.Count);
            bLeft.Add(Text(sub, "gm-room-banner-sub"));
            banner.Add(bLeft);

            int knownCount = students.Count(s => s.id == _state.player.studentId || (relMap.TryGetValue(s.id, out var r) && r.known));
            var bRightCol = Box("gm-room-banner-right");
            var bRight = Box("gm-room-banner-stat");
            bRight.Add(Text(Loc.Format("game.people.known_in_room", knownCount, students.Count), "gm-room-banner-known", "medium"));
            bRightCol.Add(bRight);

            // ระบบกลุ่มเพื่อนทำงานเบื้องหลัง ไม่มีปุ่มเปิดหน้าจัดการกลุ่ม (ผู้ออกแบบสั่ง 2026-11-30)

            if (myRoomIdx >= 0 && myRoomIdx < rooms.Count && activeRoom.id != myRoomIdx)
            {
                var myRoom = rooms[myRoomIdx];
                var jump = Box("gm-my-room-btn");
                jump.Add(Text(Loc.Format("game.people.my_room_jump", GameText.RoomLabel(myRoom)), "gm-my-room-label", "bold"));
                Tap(jump, () =>
                {
                    _selectedRoomId = myRoom.id;
                    _selectedGrade = myRoom.grade;
                    Build();
                });
                bRightCol.Add(jump);
            }

            banner.Add(bRightCol);
            wrap.Add(banner);

            // รายชื่อคนในห้องแบบ Grid 3 คอลัมน์
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("gm-people-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            // เรียงให้ตัวผู้เล่นอยู่บนสุด ตามด้วยคนที่สนใจพิเศษ คนที่รู้จัก และเพื่อนในห้อง
            students.Sort((a, b) =>
            {
                bool aMe = a.id == _state.player.studentId;
                bool bMe = b.id == _state.player.studentId;
                if (aMe != bMe) return aMe ? -1 : 1;
                relMap.TryGetValue(a.id, out var ra);
                relMap.TryGetValue(b.id, out var rb);
                bool aStar = ra != null && ra.starred;
                bool bStar = rb != null && rb.starred;
                if (aStar != bStar) return aStar ? -1 : 1;
                int scoreCmp = PeopleSystem.RelScore(rb, bMe).CompareTo(PeopleSystem.RelScore(ra, aMe));
                if (scoreCmp != 0) return scoreCmp;
                return a.id.CompareTo(b.id);
            });

            scroll.Add(BuildStudentGrid(students, relMap, showRoomInSub: false));
            scroll.Add(Box("gm-people-scroll-pad"));
            wrap.Add(scroll);
            ScrollGestures.Attach(scroll);

            return wrap;
        }

        // ================= โหมด Browse (ตามภาพอ้างอิง + Grid 3 ช่อง) =================

        VisualElement BuildBrowseMode()
        {
            var wrap = Box("gm-people-content");

            // ช่องค้นหา
            var searchBox = Box("gm-people-search");
            searchBox.Add(Icon(LineIconKind.Search, "gm-people-search-icon"));
            var field = new TextField { value = _search ?? "" };
            field.AddToClassList("gm-people-search-input");
            field.maxLength = 40;
            field.textEdition.placeholder = Loc.Get("game.people.search");
            field.textSelection.selectAllOnFocus = false;
            field.textSelection.selectAllOnMouseUp = false;
            // ปุ่มล้างคำค้นสร้างไว้เสมอ แล้วซ่อนหรือแสดงตามข้อความที่พิมพ์อยู่
            var clear = Box("gm-people-search-clear");
            clear.Add(Icon(LineIconKind.Close, "gm-people-search-clear-icon"));
            clear.style.display = string.IsNullOrEmpty(_search) ? DisplayStyle.None : DisplayStyle.Flex;
            Tap(clear, () =>
            {
                field.value = ""; // เรียก ValueChanged ต่อเอง: ล้างคำค้น ซ่อนปุ่ม และรีเฟรชรายการ
            });
            field.RegisterValueChangedCallback(e =>
            {
                _search = e.newValue ?? "";
                _visibleCount = PageSize;
                clear.style.display = string.IsNullOrEmpty(_search) ? DisplayStyle.None : DisplayStyle.Flex;
                RefreshBrowseList();
            });
            searchBox.Add(field);
            searchBox.Add(clear);
            wrap.Add(searchBox);

            // สองปุ่มแบ่งแยกด้านบน: เพื่อน กับ ครู (เหมือนภาพอ้างอิง)
            var cats = Box("gm-people-cats");
            cats.Add(CategoryButton("students", LineIconKind.Users, Loc.Get("game.people.cat.students")));
            cats.Add(CategoryButton("teachers", LineIconKind.Book, Loc.Get("game.people.cat.teachers")));
            wrap.Add(cats);

            // หัวข้อหมวดและจำนวนที่พบ
            var secHead = Box("gm-people-sec-head");
            _browseCountLabel = Text("", "gm-people-sec-title", "bold");
            secHead.Add(_browseCountLabel);

            _browseResetBtn = Box("gm-people-reset");
            _browseResetBtn.Add(Text(Loc.Get("game.people.filter.reset"), "gm-people-reset-label", "medium"));
            Tap(_browseResetBtn, ResetBrowseFilters);
            secHead.Add(_browseResetBtn);
            wrap.Add(secHead);

            // พื้นที่เลื่อน Grid 3 คอลัมน์
            _browseScroll = new ScrollView(ScrollViewMode.Vertical);
            _browseScroll.AddToClassList("gm-people-scroll");
            _browseScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _browseScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _browseBodyHost = Box("gm-browse-body");
            _browseScroll.Add(_browseBodyHost);
            wrap.Add(_browseScroll);
            ScrollGestures.Attach(_browseScroll);

            RefreshBrowseList();

            // แถบกรองและ Sort ด้านล่างติดจอเหมือนในภาพ
            wrap.Add(BuildFilterBar());
            return wrap;
        }

        VisualElement CategoryButton(string id, LineIconKind icon, string label)
        {
            bool selected = _category == id;
            var btn = Box("gm-people-cat-btn");
            btn.name = "gm-people-cat-" + id;
            btn.EnableInClassList("selected", selected);
            var ic = Icon(icon, "gm-people-cat-icon");
            ic.emphasized = selected;
            btn.Add(ic);
            btn.Add(Text(label, "gm-people-cat-label", selected ? "bold" : "medium"));
            Tap(btn, () =>
            {
                if (_category == id) return;
                _category = id;
                _visibleCount = PageSize;
                Build();
            });
            return btn;
        }

        void RefreshBrowseList()
        {
            if (_browseBodyHost == null) return;
            _browseBodyHost.Clear();

            if (_category == "students")
                PopulateStudentsBrowse();
            else
                PopulateTeachersBrowse();
        }

        void PopulateStudentsBrowse()
        {
            var relMap = PeopleSystem.StudentRelationMap(_state);
            var list = new List<Student>(_state.world.students.Count);
            int myId = _state.player.studentId;
            int myRoom = _state.world.playerRoom;

            foreach (var s in _state.world.students)
            {
                if (!PeopleSystem.MatchesSearch(_state, s, _search)) continue;

                bool isMe = s.id == myId;
                relMap.TryGetValue(s.id, out var rel);
                if (_studentStarredOnly && (isMe || rel == null || !rel.starred)) continue;
                string tier = PeopleSystem.RelTier(rel, isMe);

                if (!MatchesRelFilter(tier, s.room == myRoom, isMe, rel)) continue;
                if (!MatchesPartyFilter(s)) continue;
                if (!MatchesRoleFilter(s)) continue;
                if (!MatchesGradeFilter(s)) continue;
                if (!MatchesGroupFilter(s)) continue;

                list.Add(s);
            }

            SortStudents(list, relMap);

            string catName = Loc.Get("game.people.cat.students");
            _browseCountLabel.text = Loc.Format("game.people.count_header", catName, GameText.Number(list.Count));
            _browseResetBtn.EnableInClassList("hidden", !HasActiveStudentFilters());

            if (list.Count == 0)
            {
                _browseBodyHost.Add(EmptyState(Loc.Get("game.people.empty")));
                return;
            }

            int show = Math.Min(list.Count, _visibleCount);
            _browseBodyHost.Add(BuildStudentGrid(list.Take(show).ToList(), relMap, showRoomInSub: true));

            if (show < list.Count)
            {
                int remaining = list.Count - show;
                int nextBatch = Math.Min(PageSize, remaining);
                var more = Box("gm-load-more");
                more.Add(Text(Loc.Format("game.people.load_more", nextBatch, GameText.Number(show), GameText.Number(list.Count)), "gm-load-more-label", "bold"));
                Tap(more, () =>
                {
                    _visibleCount += PageSize;
                    RefreshBrowseList();
                });
                _browseBodyHost.Add(more);
            }
            _browseBodyHost.Add(Box("gm-people-scroll-pad"));
        }

        void PopulateTeachersBrowse()
        {
            var relMap = PeopleSystem.TeacherRelationMap(_state);
            var list = new List<Teacher>(_state.world.teachers.Count);
            var myRoom = _state.world.playerRoom >= 0 && _state.world.playerRoom < _state.world.rooms.Count
                ? _state.world.rooms[_state.world.playerRoom]
                : null;
            int homeroomId = myRoom?.homeroomTeacher ?? -1;

            foreach (var t in _state.world.teachers)
            {
                if (!PeopleSystem.MatchesSearch(_state, t, _search)) continue;
                relMap.TryGetValue(t.id, out var rel);
                if (_teacherStarredOnly && (rel == null || !rel.starred)) continue;
                bool known = rel != null && rel.known;
                if (_teacherRelFilter == "known" && !known) continue;
                // เกณฑ์เดียวกับป้าย "สนิท" บนการ์ดครู (ความสนิท 45 ขึ้นไป)
                if (_teacherRelFilter == "close" && (!known || rel.close < 45)) continue;

                if (_teacherRoleFilter == "homeroom" && t.id != homeroomId) continue;
                if (_teacherRoleFilter == "subject" && t.role != "subject") continue;
                if (_teacherRoleFilter == "staff" && t.role == "subject") continue;

                if (_teacherTemperFilter != "all" && t.temper != _teacherTemperFilter) continue;
                if (_teacherProgFilter == "progressive" && t.progressive != 1) continue;
                if (_teacherProgFilter == "conservative" && t.progressive != 0) continue;

                list.Add(t);
            }

            SortTeachers(list, relMap, homeroomId);

            string catName = Loc.Get("game.people.cat.teachers");
            _browseCountLabel.text = Loc.Format("game.people.count_header", catName, GameText.Number(list.Count));
            _browseResetBtn.EnableInClassList("hidden", !HasActiveTeacherFilters());

            if (list.Count == 0)
            {
                _browseBodyHost.Add(EmptyState(Loc.Get("game.people.empty")));
                return;
            }

            _browseBodyHost.Add(BuildTeacherGrid(list, relMap, homeroomId));
            _browseBodyHost.Add(Box("gm-people-scroll-pad"));
        }

        // ================= การกรองและเรียงลำดับ =================

        bool MatchesRelFilter(string tier, bool sameRoom, bool isMe, Relation rel)
        {
            switch (_relFilter)
            {
                case "all": return true;
                case "known_any": return isMe || (rel != null && rel.known);
                case "classmate": return sameRoom;
                case "very_close": return tier == "very_close";
                case "close": return tier == "close" || tier == "very_close";
                case "known": return tier == "known";
                case "neutral": return tier == "neutral";
                case "dislike": return tier == "dislike";
                case "unknown": return tier == "unknown";
                default: return true;
            }
        }

        static string PartyFilterId(int i) => i >= 0 && i < GameCatalog.Parties.Length ? GameCatalog.Parties[i].Id : "p" + i;

        bool MatchesPartyFilter(Student s)
        {
            if (_partyFilter == "all") return true;
            if (_partyFilter == "none") return s.party < 0;
            return s.party >= 0 && PartyFilterId(s.party) == _partyFilter;
        }

        bool MatchesRoleFilter(Student s)
        {
            if (_roleFilter == "all") return true;
            return PeopleSystem.RoleIdOf(_state, s) == _roleFilter;
        }

        bool MatchesGradeFilter(Student s)
        {
            if (_gradeFilter == "all") return true;
            if (_gradeFilter == "ep") return PeopleSystem.RoomOf(_state, s)?.kind == "ep";
            if (_gradeFilter == "stem") return PeopleSystem.RoomOf(_state, s)?.kind == "stem";
            return int.TryParse(_gradeFilter, out int g) && s.grade == g;
        }

        bool MatchesGroupFilter(Student s)
        {
            if (_groupFilter == "all") return true;
            return s.group >= 0 && s.group < CreationCatalog.Groups.Length && CreationCatalog.Groups[s.group] == _groupFilter;
        }

        void SortStudents(List<Student> list, Dictionary<int, Relation> relMap)
        {
            int myId = _state.player.studentId;
            int myRoom = _state.world.playerRoom;
            switch (_sortBy)
            {
                case "compat":
                    // คำนวณความเข้ากันได้ครั้งเดียวต่อคน แล้วค่อยเรียง (ไม่คำนวณซ้ำทุกการเปรียบเทียบ)
                    var compat = new Dictionary<int, int>(list.Count);
                    foreach (var st in list) compat[st.id] = PeopleSystem.Compatibility(_state, st);
                    list.Sort((a, b) =>
                    {
                        int c = compat[b.id].CompareTo(compat[a.id]);
                        return c != 0 ? c : a.id.CompareTo(b.id);
                    });
                    break;
                case "room":
                    list.Sort((a, b) =>
                    {
                        int c = a.room.CompareTo(b.room);
                        return c != 0 ? c : a.id.CompareTo(b.id);
                    });
                    break;
                case "study":
                    list.Sort((a, b) =>
                    {
                        int c = b.study.CompareTo(a.study);
                        return c != 0 ? c : a.id.CompareTo(b.id);
                    });
                    break;
                case "name":
                    list.Sort((a, b) =>
                    {
                        int c = string.Compare(GameText.FullName(a), GameText.FullName(b), StringComparison.CurrentCultureIgnoreCase);
                        return c != 0 ? c : a.id.CompareTo(b.id);
                    });
                    break;
                default: // relation
                    list.Sort((a, b) =>
                    {
                        bool aMe = a.id == myId, bMe = b.id == myId;
                        if (aMe != bMe) return aMe ? -1 : 1;
                        relMap.TryGetValue(a.id, out var ra);
                        relMap.TryGetValue(b.id, out var rb);
                        bool aStar = ra != null && ra.starred, bStar = rb != null && rb.starred;
                        if (aStar != bStar) return aStar ? -1 : 1;
                        int sc = PeopleSystem.RelScore(rb, bMe).CompareTo(PeopleSystem.RelScore(ra, aMe));
                        if (sc != 0) return sc;
                        bool aRoom = a.room == myRoom, bRoom = b.room == myRoom;
                        if (aRoom != bRoom) return aRoom ? -1 : 1;
                        int t = b.tier.CompareTo(a.tier);
                        return t != 0 ? t : a.id.CompareTo(b.id);
                    });
                    break;
            }
        }

        void SortTeachers(List<Teacher> list, Dictionary<int, Relation> relMap, int homeroomId)
        {
            switch (_teacherSortBy)
            {
                case "role":
                    list.Sort((a, b) =>
                    {
                        int c = string.Compare(PeopleSystem.TeacherRoleText(a), PeopleSystem.TeacherRoleText(b), StringComparison.CurrentCultureIgnoreCase);
                        return c != 0 ? c : a.id.CompareTo(b.id);
                    });
                    break;
                case "name":
                    list.Sort((a, b) =>
                    {
                        int c = string.Compare(GameText.TeacherName(a), GameText.TeacherName(b), StringComparison.CurrentCultureIgnoreCase);
                        return c != 0 ? c : a.id.CompareTo(b.id);
                    });
                    break;
                default:
                    // ครูมีราว 150 คนแล้ว (ครูประจำชั้นทุกห้อง 2026-12-02): ครูประจำชั้น → ติดดาว → ครูที่สอนห้องผู้เล่นตอนนี้ → ตามความสัมพันธ์
                    var myRoom = _state.world.playerRoom >= 0 && _state.world.playerRoom < _state.world.rooms.Count ? _state.world.rooms[_state.world.playerRoom] : null;
                    var mine = new HashSet<int>(myRoom?.subjectTeachers ?? new int[0]);
                    list.Sort((a, b) =>
                    {
                        bool aHome = a.id == homeroomId, bHome = b.id == homeroomId;
                        if (aHome != bHome) return aHome ? -1 : 1;
                        relMap.TryGetValue(a.id, out var ra);
                        relMap.TryGetValue(b.id, out var rb);
                        bool aStar = ra != null && ra.starred, bStar = rb != null && rb.starred;
                        if (aStar != bStar) return aStar ? -1 : 1;
                        bool aMine = mine.Contains(a.id), bMine = mine.Contains(b.id);
                        if (aMine != bMine) return aMine ? -1 : 1;
                        int sc = PeopleSystem.RelScore(rb, false).CompareTo(PeopleSystem.RelScore(ra, false));
                        return sc != 0 ? sc : a.id.CompareTo(b.id);
                    });
                    break;
            }
        }

        bool HasActiveStudentFilters() =>
            !string.IsNullOrEmpty(_search) || _studentStarredOnly || _relFilter != "all" || _partyFilter != "all"
            || _roleFilter != "all" || _gradeFilter != "all" || _groupFilter != "all" || _sortBy != "relation";

        bool HasActiveTeacherFilters() =>
            !string.IsNullOrEmpty(_search) || _teacherStarredOnly || _teacherRelFilter != "all" || _teacherRoleFilter != "all"
            || _teacherTemperFilter != "all" || _teacherProgFilter != "all" || _teacherSortBy != "relation";

        void ResetBrowseFilters()
        {
            _search = "";
            if (_category == "students")
            {
                _studentStarredOnly = false;
                _relFilter = "all";
                _partyFilter = "all";
                _roleFilter = "all";
                _gradeFilter = "all";
                _groupFilter = "all";
                _sortBy = "relation";
            }
            else
            {
                _teacherStarredOnly = false;
                _teacherRelFilter = "all";
                _teacherRoleFilter = "all";
                _teacherTemperFilter = "all";
                _teacherProgFilter = "all";
                _teacherSortBy = "relation";
            }
            _visibleCount = PageSize;
            Build();
        }

        // ================= แถบ Filter & Sort ด้านล่าง (เหมือนภาพอ้างอิง) =================

        VisualElement BuildFilterBar()
        {
            var bar = new ScrollView(ScrollViewMode.Horizontal);
            bar.AddToClassList("gm-filter-bar");
            bar.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            bar.verticalScrollerVisibility = ScrollerVisibility.Hidden;

            var row = Box("gm-filter-row");
            if (_category == "students")
            {
                row.Add(StarFilterChip(
                    PeopleSystem.StarredStudentCount(_state),
                    _studentStarredOnly,
                    () => { _studentStarredOnly = !_studentStarredOnly; ApplyFilterChange(); }));

                row.Add(FilterChip(
                    FilterLabel("game.people.filter.relation", "game.people.rel_opt.", _relFilter),
                    _relFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.relation"), StudentRelOptions(), _relFilter, v => { _relFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    PartyChipLabel(),
                    _partyFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.party"), StudentPartyOptions(), _partyFilter, v => { _partyFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    FilterLabel("game.people.filter.role", "game.people.role.", _roleFilter),
                    _roleFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.role"), StudentRoleOptions(), _roleFilter, v => { _roleFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    GradeChipLabel(),
                    _gradeFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.grade"), StudentGradeOptions(), _gradeFilter, v => { _gradeFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    GroupChipLabel(),
                    _groupFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.group"), StudentGroupOptions(), _groupFilter, v => { _groupFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    Loc.Format("game.people.filter.active", Loc.Get("game.people.filter.sort"), Loc.Get("game.people.sort." + _sortBy)),
                    _sortBy != "relation",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.sort"), StudentSortOptions(), _sortBy, v => { _sortBy = v; ApplyFilterChange(); })));
            }
            else
            {
                row.Add(StarFilterChip(
                    PeopleSystem.StarredTeacherCount(_state),
                    _teacherStarredOnly,
                    () => { _teacherStarredOnly = !_teacherStarredOnly; ApplyFilterChange(); }));

                row.Add(FilterChip(
                    FilterLabel("game.people.filter.relation", "game.people.trel.", _teacherRelFilter),
                    _teacherRelFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.relation"), TeacherRelOptions(), _teacherRelFilter, v => { _teacherRelFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    FilterLabel("game.people.filter.trole", "game.people.trole.", _teacherRoleFilter),
                    _teacherRoleFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.trole"), TeacherRoleOptions(), _teacherRoleFilter, v => { _teacherRoleFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    TemperChipLabel(),
                    _teacherTemperFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.temper"), TeacherTemperOptions(), _teacherTemperFilter, v => { _teacherTemperFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    FilterLabel("game.people.filter.prog", "game.people.prog.", _teacherProgFilter),
                    _teacherProgFilter != "all",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.prog"), TeacherProgOptions(), _teacherProgFilter, v => { _teacherProgFilter = v; ApplyFilterChange(); })));

                row.Add(FilterChip(
                    Loc.Format("game.people.filter.active", Loc.Get("game.people.filter.sort"), Loc.Get("game.people.tsort." + _teacherSortBy)),
                    _teacherSortBy != "relation",
                    () => OpenFilterSheet(Loc.Get("game.people.filter.sort"), TeacherSortOptions(), _teacherSortBy, v => { _teacherSortBy = v; ApplyFilterChange(); })));
            }

            bar.Add(row);
            AttachHorizontalDrag(bar);
            return bar;
        }

        void ApplyFilterChange()
        {
            _visibleCount = PageSize;
            Build();
        }

        string FilterLabel(string baseKey, string valPrefix, string current) =>
            current == "all"
                ? Loc.Get(baseKey)
                : Loc.Format("game.people.filter.active", Loc.Get(baseKey), Loc.Get(valPrefix + current));

        string PartyFilterName()
        {
            for (int i = 0; i < _state.world.parties.Count; i++)
                if (PartyFilterId(i) == _partyFilter) return GameText.Party(_state, i);
            return "";
        }

        string PartyChipLabel()
        {
            if (_partyFilter == "all") return Loc.Get("game.people.filter.party");
            string val = _partyFilter == "none"
                ? Loc.Get("game.people.party_none")
                : PartyFilterName();
            return Loc.Format("game.people.filter.active", Loc.Get("game.people.filter.party"), val);
        }

        string GradeChipLabel()
        {
            if (_gradeFilter == "all") return Loc.Get("game.people.filter.grade");
            string val = _gradeFilter == "ep" ? Loc.Get("game.program.ep")
                : _gradeFilter == "stem" ? Loc.Get("game.program.stem")
                : int.TryParse(_gradeFilter, out int g) ? Loc.Format("game.people.grade_short", g, g + 6) : _gradeFilter;
            return Loc.Format("game.people.filter.active", Loc.Get("game.people.filter.grade"), val);
        }

        string GroupChipLabel()
        {
            if (_groupFilter == "all") return Loc.Get("game.people.filter.group");
            return Loc.Format("game.people.filter.active", Loc.Get("game.people.filter.group"), Loc.Get("cc.group." + _groupFilter));
        }

        string TemperChipLabel()
        {
            if (_teacherTemperFilter == "all") return Loc.Get("game.people.filter.temper");
            return Loc.Format("game.people.filter.active", Loc.Get("game.people.filter.temper"), Loc.Get("game.people.temper." + _teacherTemperFilter));
        }

        VisualElement StarFilterChip(int count, bool active, Action onTap)
        {
            var chip = Box("gm-filter-chip", "star-chip");
            chip.name = "gm-filter-starred";
            chip.EnableInClassList("active", active);
            chip.EnableInClassList("has-items", count > 0);
            var ic = Icon(LineIconKind.Star, "gm-filter-chip-star-icon");
            ic.emphasized = active || count > 0;
            chip.Add(ic);
            string label = count > 0
                ? Loc.Format("game.people.filter.starred_count", count)
                : Loc.Get("game.people.filter.starred");
            chip.Add(Text(label, "gm-filter-chip-label", active ? "bold" : "medium"));
            Tap(chip, onTap);
            return chip;
        }

        VisualElement FilterChip(string label, bool active, Action onTap)
        {
            var chip = Box("gm-filter-chip");
            chip.EnableInClassList("active", active);
            chip.Add(Text(label, "gm-filter-chip-label", active ? "bold" : "medium"));
            var icon = Icon(LineIconKind.ChevronDown, "gm-filter-chip-icon");
            icon.style.rotate = new Rotate(new Angle(180f));
            chip.Add(icon);
            Tap(chip, onTap);
            return chip;
        }

        void OpenFilterSheet(string title, List<(string id, string label, string sub)> options, string selected, Action<string> onPick)
        {
            var sheet = new Sheet(_modalHost, title);
            foreach (var (id, label, sub) in options)
            {
                string optId = id;
                sheet.Body.Add(Sheet.Row(label, sub, optId == selected, () =>
                {
                    sheet.Close();
                    onPick(optId);
                }));
            }
        }

        List<(string, string, string)> StudentRelOptions() => new List<(string, string, string)>
        {
            ("all", Loc.Get("game.people.rel_opt.all"), ""),
            ("known_any", Loc.Get("game.people.rel_opt.known_any"), ""),
            ("classmate", Loc.Get("game.people.rel_opt.classmate"), ""),
            ("very_close", Loc.Get("game.people.rel_opt.very_close"), ""),
            ("close", Loc.Get("game.people.rel_opt.close"), ""),
            ("known", Loc.Get("game.people.rel_opt.known"), ""),
            ("neutral", Loc.Get("game.people.rel_opt.neutral"), ""),
            ("dislike", Loc.Get("game.people.rel_opt.dislike"), ""),
            ("unknown", Loc.Get("game.people.rel_opt.unknown"), ""),
        };

        List<(string, string, string)> StudentPartyOptions()
        {
            var opts = new List<(string, string, string)>
            {
                ("all", Loc.Get("game.people.party_all"), ""),
            };
            for (int i = 0; i < _state.world.parties.Count; i++)
            {
                if (_state.world.parties[i] == null || _state.world.parties[i].disbanded) continue;
                opts.Add((PartyFilterId(i), GameText.Party(_state, i), ""));
            }
            opts.Add(("none", Loc.Get("game.people.party_none"), ""));
            return opts;
        }

        List<(string, string, string)> StudentRoleOptions() => new List<(string, string, string)>
        {
            ("all", Loc.Get("game.people.role.all"), ""),
            ("acting_president", Loc.Get("game.people.role.acting_president"), ""),
            ("party_leader", Loc.Get("game.people.role.party_leader"), ""),
            ("class_head", Loc.Get("game.people.role.class_head"), ""),
            ("mentor", Loc.Get("game.people.role.mentor"), ""),
            ("deep", Loc.Get("game.people.role.deep"), ""),
            ("regular", Loc.Get("game.people.role.regular"), ""),
        };

        List<(string, string, string)> StudentGradeOptions()
        {
            var opts = new List<(string, string, string)>
            {
                ("all", Loc.Get("game.people.grade_all"), ""),
            };
            for (int g = 1; g <= GameCatalog.Grades; g++)
                opts.Add((g.ToString(), Loc.Format("game.people.grade_short", g, g + 6), ""));
            opts.Add(("ep", Loc.Get("game.program.ep"), Loc.Get("game.people.grade_ep_sub")));
            opts.Add(("stem", Loc.Get("game.program.stem"), Loc.Get("game.people.grade_stem_sub")));
            return opts;
        }

        List<(string, string, string)> StudentGroupOptions()
        {
            var opts = new List<(string, string, string)>
            {
                ("all", Loc.Get("game.people.group_all"), ""),
            };
            foreach (var g in CreationCatalog.Groups)
                opts.Add((g, Loc.Get("cc.group." + g), ""));
            return opts;
        }

        List<(string, string, string)> StudentSortOptions() => new List<(string, string, string)>
        {
            ("relation", Loc.Get("game.people.sort.relation"), ""),
            ("compat", Loc.Get("game.people.sort.compat"), ""),
            ("room", Loc.Get("game.people.sort.room"), ""),
            ("study", Loc.Get("game.people.sort.study"), ""),
            ("name", Loc.Get("game.people.sort.name"), ""),
        };

        List<(string, string, string)> TeacherRelOptions() => new List<(string, string, string)>
        {
            ("all", Loc.Get("game.people.trel.all"), ""),
            ("known", Loc.Get("game.people.trel.known"), ""),
            ("close", Loc.Get("game.people.trel.close"), ""),
        };

        List<(string, string, string)> TeacherRoleOptions() => new List<(string, string, string)>
        {
            ("all", Loc.Get("game.people.trole.all"), ""),
            ("homeroom", Loc.Get("game.people.trole.homeroom"), ""),
            ("subject", Loc.Get("game.people.trole.subject"), ""),
            ("staff", Loc.Get("game.people.trole.staff"), ""),
        };

        List<(string, string, string)> TeacherTemperOptions()
        {
            var opts = new List<(string, string, string)>
            {
                ("all", Loc.Get("game.people.temper.all"), ""),
            };
            foreach (var t in GameCatalog.Tempers)
                opts.Add((t, Loc.Get("game.people.temper." + t), ""));
            return opts;
        }

        List<(string, string, string)> TeacherProgOptions() => new List<(string, string, string)>
        {
            ("all", Loc.Get("game.people.prog.all"), ""),
            ("progressive", Loc.Get("game.people.prog.progressive"), ""),
            ("conservative", Loc.Get("game.people.prog.conservative"), ""),
        };

        List<(string, string, string)> TeacherSortOptions() => new List<(string, string, string)>
        {
            ("relation", Loc.Get("game.people.tsort.relation"), ""),
            ("role", Loc.Get("game.people.tsort.role"), ""),
            ("name", Loc.Get("game.people.tsort.name"), ""),
        };

        // ================= Grid 3 คอลัมน์ =================

        VisualElement BuildStudentGrid(IList<Student> students, Dictionary<int, Relation> relMap, bool showRoomInSub)
        {
            var grid = Box("gm-person-grid");
            int myId = _state.player.studentId;
            for (int i = 0; i < students.Count; i += 3)
            {
                var row = Box("gm-person-row");
                for (int c = 0; c < 3; c++)
                {
                    if (i + c < students.Count)
                    {
                        var s = students[i + c];
                        relMap.TryGetValue(s.id, out var rel);
                        row.Add(StudentCard(s, rel, s.id == myId, showRoomInSub));
                    }
                    else
                    {
                        row.Add(Box("gm-person-cell", "empty"));
                    }
                }
                grid.Add(row);
            }
            return grid;
        }

        VisualElement StudentCard(Student s, Relation rel, bool isMe, bool showRoomInSub)
        {
            var cell = Box("gm-person-cell");
            var card = Box("gm-person-card");
            bool starred = !isMe && rel != null && rel.starred;
            if (starred) card.AddToClassList("starred");
            if (isMe) card.AddToClassList("mine");

            var mood = PeopleSystem.MoodOf(_state, s);
            var avatarWrap = Box("gm-person-avatar-wrap");
            var ring = Box("gm-person-avatar-ring");
            string ringHex = PeopleSystem.PartyRingHex(s, isMe, _state);
            if (!string.IsNullOrEmpty(ringHex))
            {
                var col = ChibiView.Hex(ringHex);
                ring.style.borderTopColor = col;
                ring.style.borderBottomColor = col;
                ring.style.borderLeftColor = col;
                ring.style.borderRightColor = col;
            }

            var avatar = Box("gm-person-avatar");
            var chibi = new ChibiView
            {
                HeadOnly = true,
                Animate = false,
                Data = PeopleSystem.AppearanceOf(_state, s),
            };
            chibi.AddToClassList("gm-avatar-chibi");
            avatar.Add(chibi);
            ring.Add(avatar);
            avatarWrap.Add(ring);

            if (starred)
            {
                var starBadge = Box("gm-person-star-badge");
                var starIc = Icon(LineIconKind.Star, "gm-person-star-icon");
                starIc.emphasized = true;
                starBadge.Add(starIc);
                avatarWrap.Add(starBadge);
            }

            var moodBadge = Box("gm-person-mood-badge");
            moodBadge.Add(EmojiLabel(mood.Emoji, "gm-person-mood-emoji"));
            avatarWrap.Add(moodBadge);
            card.Add(avatarWrap);

            // ชื่อจริง (ตามคำขอ)
            string fullName = isMe && _state.character != null && _state.character.FullName.Length > 0
                ? _state.character.FullName
                : GameText.FullName(s);
            card.Add(Text(fullName, "gm-person-name", "bold"));

            string nick = isMe && _state.character != null && !string.IsNullOrWhiteSpace(_state.character.nickname)
                ? _state.character.nickname.Trim()
                : GameText.Nick(s);
            var sRoom = PeopleSystem.RoomOf(_state, s);
            string sub = showRoomInSub && sRoom != null
                ? nick + " " + GameText.RoomLabel(sRoom)
                : nick;
            card.Add(Text(sub, "gm-person-sub"));

            // สีป้ายมาจากน้ำเสียงของสถานะเดียวกับข้อความ (ดี เฉยๆ พิเศษ เตือน แย่)
            var closeSt = isMe ? null : SocialSystem.EvaluateCloseStatus(_state, s, rel);
            string relLabel = isMe
                ? Loc.Get("game.people.tier.me")
                : SocialSystem.StatusName("close", closeSt.Id);
            var relText = Text(relLabel, "gm-person-rel", isMe ? "me" : "tone-" + closeSt.Tone);
            card.Add(relText);

            Tap(card, () => OpenStudentModal(s));
            cell.Add(card);
            return cell;
        }

        VisualElement BuildTeacherGrid(IList<Teacher> teachers, Dictionary<int, Relation> relMap, int homeroomId)
        {
            var grid = Box("gm-person-grid");
            for (int i = 0; i < teachers.Count; i += 3)
            {
                var row = Box("gm-person-row");
                for (int c = 0; c < 3; c++)
                {
                    if (i + c < teachers.Count)
                    {
                        var t = teachers[i + c];
                        relMap.TryGetValue(t.id, out var rel);
                        row.Add(TeacherCard(t, rel, t.id == homeroomId));
                    }
                    else
                    {
                        row.Add(Box("gm-person-cell", "empty"));
                    }
                }
                grid.Add(row);
            }
            return grid;
        }

        VisualElement TeacherCard(Teacher t, Relation rel, bool isHomeroom)
        {
            var cell = Box("gm-person-cell");
            var card = Box("gm-person-card");
            bool starred = rel != null && rel.starred;
            if (starred) card.AddToClassList("starred");
            if (isHomeroom) card.AddToClassList("mine");

            var mood = PeopleSystem.MoodOf(_state, t);
            var avatarWrap = Box("gm-person-avatar-wrap");
            var ring = Box("gm-person-avatar-ring");
            string hex = isHomeroom ? "#00803C" : t.progressive == 1 ? "#0EA5E9" : "#64748B";
            var col = ChibiView.Hex(hex);
            ring.style.borderTopColor = col;
            ring.style.borderBottomColor = col;
            ring.style.borderLeftColor = col;
            ring.style.borderRightColor = col;

            var avatar = Box("gm-person-avatar");
            var chibi = new ChibiView
            {
                HeadOnly = true,
                Animate = false,
                Data = PeopleSystem.AppearanceOf(_state, t),
            };
            chibi.AddToClassList("gm-avatar-chibi");
            avatar.Add(chibi);
            ring.Add(avatar);
            avatarWrap.Add(ring);

            if (starred)
            {
                var starBadge = Box("gm-person-star-badge");
                var starIc = Icon(LineIconKind.Star, "gm-person-star-icon");
                starIc.emphasized = true;
                starBadge.Add(starIc);
                avatarWrap.Add(starBadge);
            }

            var moodBadge = Box("gm-person-mood-badge");
            moodBadge.Add(EmojiLabel(mood.Emoji, "gm-person-mood-emoji"));
            avatarWrap.Add(moodBadge);
            card.Add(avatarWrap);

            string fullName = Loc.Current == "th" ? t.firstTh + " " + t.lastTh : t.firstEn + " " + t.lastEn;
            card.Add(Text(fullName.Trim(), "gm-person-name", "bold"));

            string roleSub = isHomeroom
                ? Loc.Get("game.people.homeroom_short")
                : PeopleSystem.TeacherRoleText(t);
            card.Add(Text(roleSub, "gm-person-sub"));

            bool known = rel != null && rel.known;
            string tier = !known ? "unknown" : rel.close >= 45 ? "close" : rel.close >= 20 ? "known" : "neutral";
            card.Add(Text(Loc.Get("game.people.tier." + tier), "gm-person-rel", tier));

            Tap(card, () => OpenTeacherModal(t, isHomeroom));
            cell.Add(card);
            return cell;
        }

        // ================= Card กลางจอเมื่อกดตัวละคร (3 แถบ: การกระทำ · ข้อมูลตัวละคร · กิจกรรม) =================

        /// <summary>เปิดหน้าข้อมูลครูผู้สอนจากหน้าอื่น (เช่น แท็บการเรียน) พร้อม callback ซิงก์หน้าจอเมื่อโต้ตอบหรือปิด</summary>
        public void OpenTeacherProfile(Teacher t, Action onChanged = null)
        {
            if (t == null) return;
            bool isHomeroom = _state?.MyRoom != null && _state.MyRoom.homeroomTeacher == t.id;
            OpenTeacherModal(t, isHomeroom, "actions", onChanged);
        }

        /// <summary>เปิดหน้าข้อมูลนักเรียนจากหน้าอื่น (เช่น เพื่อนข้างโต๊ะในแท็บการเรียน)</summary>
        public void OpenStudentProfile(Student s, Action onChanged = null)
        {
            if (s == null) return;
            OpenStudentModal(s, "actions", onChanged);
        }

        /// <summary>
        /// การ์ดคน R17 แบบ A: หน้าเดียวไม่มีแท็บ เรียงตาม #234
        /// หัวการ์ด → คำพูด → ผลล่าสุด/นัด → ความสัมพันธ์ 3 ช่อง → ปุ่มคุย + ตารางไอคอน → แถวหุบ (ข้อมูลตัวละคร กิจกรรม ไปดูห้อง)
        /// initialTab "profile" หรือ "activity" จะเปิดแถวหุบนั้นไว้ตั้งแต่แรก
        /// </summary>
        void OpenStudentModal(Student s, string initialTab = "actions", Action onChanged = null)
        {
            var (scrim, topBar, closeBtn, body) = CreatePersonSheet();
            if (onChanged != null) scrim.RegisterCallback<DetachFromPanelEvent>(_ => onChanged());
            // หน้าย่อย (คุย ทำกิจกรรม ลอกการบ้าน ฯลฯ) จะเลื่อนเข้ามาในการ์ดนี้แทนการเปิดหน้าต่างซ้อน
            SocialModals.AttachPersonSheet(scrim, topBar.parent, _state, s);
            string openFold = initialTab == "profile" || initialTab == "activity" ? initialTab : null;
            string[] shownStatus = null;

            bool isMe = s.id == _state.player.studentId;
            if (!isMe)
                AttachIconStar(topBar, () => PeopleSystem.IsStudentStarred(_state, s.id), () => PeopleSystem.ToggleStudentStar(_state, s));

            void RenderModal()
            {
                body.Clear();
                var rel = PeopleSystem.FindStudentRelation(_state, s.id);
                var mood = PeopleSystem.MoodOf(_state, s);
                var room = PeopleSystem.RoomOf(_state, s);
                string roleId = PeopleSystem.RoleIdOf(_state, s);
                bool canActivity = PeopleSystem.CanViewActivity(rel, isMe);

                // ===== หัวการ์ด: รูปพร้อมขอบสีพรรค + ชื่อ + ประโยคแนะนำตัว + อารมณ์ ประเภท ความเข้ากันได้ =====
                var top = Box("gm-modal-top");
                var ring = Box("gm-modal-avatar-ring");
                string ringHex = PeopleSystem.PartyRingHex(s, isMe, _state);
                if (!string.IsNullOrEmpty(ringHex))
                {
                    var col = ChibiView.Hex(ringHex);
                    ring.style.borderTopColor = col;
                    ring.style.borderBottomColor = col;
                    ring.style.borderLeftColor = col;
                    ring.style.borderRightColor = col;
                }
                var av = Box("gm-modal-avatar");
                var chibi = new ChibiView
                {
                    ScenePortrait = true,
                    Animate = true,
                    Data = PeopleSystem.AppearanceOf(_state, s),
                };
                chibi.AddToClassList("gm-avatar-chibi");
                av.Add(chibi);
                ring.Add(av);
                top.Add(ring);

                var info = Box("gm-modal-info");
                string fullName = isMe && _state.character != null && _state.character.FullName.Length > 0
                    ? _state.character.FullName
                    : GameText.FullName(s);
                string nick = isMe && _state.character != null && !string.IsNullOrWhiteSpace(_state.character.nickname)
                    ? _state.character.nickname.Trim()
                    : GameText.Nick(s);
                info.Add(Text(fullName, "gm-modal-name", "bold"));

                // บรรทัดใต้ชื่อเขียนเป็นประโยค ไม่ใช้ตัวคั่นต่อกัน (กติกาภาษาข้อ 6)
                string roomLabel = room != null ? GameText.RoomLabel(room) : "";
                bool hasParty = s.party >= 0 && s.party < _state.world.parties.Count;
                // คนที่เรียนจบหรือไม่มีห้องแล้ว ไม่ขึ้นประโยค "อยู่ห้อง ..." ที่แหว่ง
                string subLine = room == null || SocialSystem.IsGraduatedOrInactive(s)
                    ? Loc.Format("game.people.modal.sub_graduated", nick)
                    : hasParty
                        ? Loc.Format("game.people.modal.sub_party", nick, roomLabel, GameText.Party(_state, s.party))
                        : Loc.Format("game.people.modal.sub_noparty", nick, roomLabel);
                info.Add(Text(subLine, "gm-modal-sub"));
                info.Add(Text(GameText.Measurements(chibi.Data), "gm-modal-sub"));

                var meta = Box("gm-modal-meta");
                var moodInline = Box("gm-modal-mood-inline");
                moodInline.Add(EmojiLabel(mood.Emoji, "gm-modal-mood-emoji"));
                moodInline.Add(Text(Loc.Get("game.people.mood." + mood.Id), "gm-modal-meta-text"));
                meta.Add(moodInline);
                if (s.group >= 0 && s.group < CreationCatalog.Groups.Length)
                    meta.Add(Text(Loc.Get("cc.group." + CreationCatalog.Groups[s.group]), "gm-modal-meta-text"));
                if (!isMe)
                    meta.Add(Text(Loc.Format("game.people.modal.compat_short", PeopleSystem.Compatibility(_state, s)), "gm-modal-meta-text", "strong", "bold"));
                else
                    meta.Add(Text(Loc.Get("game.people.role." + roleId), "gm-modal-meta-text", "strong", "bold"));
                info.Add(meta);
                top.Add(info);
                body.Add(top);
                body.Add(YearbookView.Entry(_modalHost, _state, s));

                // ===== กล่องเทาบอกชีวิตตอนนี้ของคนนี้ แบบคนเล่าบรรยาย (ผู้ออกแบบสั่ง 2026-12-02 แทนประโยคประจำวัน)
                // เลือกเรื่องสำคัญที่สุด: ปัญหาพร้อมใบ้ว่าผู้เล่นช่วยอะไรได้ → ความรู้สึกพร้อมเหตุผล → กำลังทำอะไร → เป้าหมาย
                var quote = Box("gm-modal-quote-box");
                quote.Add(Text(NpcLifeSystem.NarrativeOf(_state, s, mood.Id), "gm-modal-quote"));
                if (!isMe && s.style?.lastInfluenceWeek > 0 && !string.IsNullOrEmpty(s.style.lastInfluence))
                {
                    var p = s.style;
                    quote.Add(Text(Loc.Format("game.fashion." + p.lastInfluence, p.lastInfluenceWeek,
                        string.IsNullOrEmpty(p.lastFashionItem) ? "" : Loc.Get(p.lastFashionItem)), "gm-modal-quote"));
                }
                string goalText = isMe ? "" : NpcLifeSystem.GoalText(_state, s);
                if (goalText.Length > 0) quote.Add(Text(goalText, "gm-modal-quote"));
                // อ่านใจจากท่าทีเมื่อไม่มีตัวเลขบอก (ความรู้สึกพิเศษซ่อนเสมอ #277)
                string heartSignal = isMe ? "" : RomanceSystem.CardSignal(_state, s);
                if (heartSignal.Length > 0) quote.Add(Text(heartSignal, "gm-modal-quote", "rom"));
                body.Add(quote);

                if (!isMe)
                {
                    var booked = SocialSystem.ScheduledActivityWith(_state, s.id);
                    if (booked != null)
                    {
                        var bNote = Box("soc-mem-banner", "info");
                        bNote.Add(Text(Loc.Format("game.soc.act.already_booked_detail", nick, Loc.Get("game.soc.act." + booked.activityId)), "soc-mem-banner-txt", "medium"));
                        body.Add(bNote);
                    }

                    // ===== ความสัมพันธ์ 3 ช่อง สีสดเต็มตามน้ำเสียงสถานะ ช่องที่เพิ่งเปลี่ยนจะเด้ง =====
                    var statusGrid = SocialModals.BuildStatusGrid(_modalHost, _state, s, rel);
                    statusGrid.AddToClassList("gm-modal-rel");
                    var cells = statusGrid.Query(className: "soc-st-cell").ToList();
                    var nowStatus = cells.Select(c => c.Q<Label>(className: "soc-st-val")?.text ?? "").ToArray();
                    if (shownStatus != null)
                        for (int i = 0; i < cells.Count && i < shownStatus.Length; i++)
                            if (shownStatus[i] != nowStatus[i]) PopElement(cells[i]);
                    shownStatus = nowStatus;
                    body.Add(statusGrid);
                }
                else
                {
                    // การ์ดของตัวเอง: ค่าสถานะ 4 ค่าแทนความสัมพันธ์
                    var box = Box("gm-modal-box", "me");
                    var p = _state.player;
                    int pop = TurnEngine.Popularity(_state);
                    string StatColor(int val, string normal) =>
                        val < GameCatalog.StatCritBelow ? "--down" :
                        val < GameCatalog.StatWarnBelow ? "--warn" : normal;
                    box.Add(RelBar(Loc.Get("game.stat.study"), p.study, StatColor(p.study, "--sea")));
                    box.Add(RelBar(Loc.Get("game.stat.happiness"), p.happiness, StatColor(p.happiness, "--lime")));
                    box.Add(RelBar(Loc.Get("game.stat.popularity"), pop, StatColor(pop, "--mint")));
                    box.Add(RelBar(Loc.Get("game.stat.health"), p.health, StatColor(p.health, "--leaf")));
                    var stMe = StudyPlan.Ensure(_state);
                    box.Add(Text(Loc.Format("game.people.modal.study_energy_now", stMe.studyEnergy, stMe.studyEnergyMax), "gm-modal-sub", "medium"));
                    if (_state.social != null && (_state.social.totalMemoriesCreated > 0 || _state.social.totalRepaidLoans > 0))
                        box.Add(Text(Loc.Format("game.soc.mem.totals", _state.social.totalMemoriesCreated,
                            _state.social.totalRepaidLoans), "gm-modal-sub"));
                    var meImpact = TurnEngine.EvaluateEffects(_state);
                    if (meImpact.HasAnyWarning)
                    {
                        var warnNote = Text(Loc.Get("game.people.me.effects_warn"), "gm-modal-penalty");
                        if (meImpact.MaxTier >= 2) warnNote.AddToClassList("crit");
                        box.Add(warnNote);
                    }
                    body.Add(box);

                    // หลอดทักษะ 5 อย่าง (ข้อ 1.4.2): ไอคอนเส้น · ชื่อ · ตัวเลข 0–100 · แถบ 6px (ไม่เรียง)
                    var skillsBox = Box("gm-modal-box", "me", "me-skills");
                    skillsBox.Add(Text(Loc.Get("game.people.me.skills_title"), "gm-skill-sec-title", "bold"));
                    var skillsArr = p.skills;
                    for (int k = 0; k < GameCatalog.Skills.Length; k++)
                    {
                        string skKey = GameCatalog.Skills[k];
                        int skVal = skillsArr != null && k < skillsArr.Length ? Math.Max(0, Math.Min(100, skillsArr[k])) : GameCatalog.StartSkill;
                        var sRow = Box("gm-skill-row");
                        var sHead = Box("gm-skill-head");
                        var sLeft = Box("gm-skill-left");
                        sLeft.Add(Icon(ClubStorySystem.SkillIcon(skKey), "gm-skill-icon"));
                        sLeft.Add(Text(Loc.Get("game.cev.skill." + skKey), "gm-skill-name", "medium"));
                        sHead.Add(sLeft);
                        sHead.Add(Text(skVal.ToString(), "gm-skill-num", "bold"));
                        sRow.Add(sHead);
                        var sTrack = Box("gm-skill-track");
                        var sFill = Box("gm-skill-fill");
                        sFill.style.width = Length.Percent(skVal);
                        sTrack.Add(sFill);
                        sRow.Add(sTrack);
                        skillsBox.Add(sRow);
                    }
                    body.Add(skillsBox);
                }

                // ===== การกระทำ: ปุ่มคุยใหญ่ + ตารางไอคอน 4 ช่อง (ด้านมืดอยู่ใต้ "ทำอย่างอื่น") =====
                if (!isMe)
                {
                    // acted = ใช้พลังงานหรือค่าความสัมพันธ์เปลี่ยนแล้ว (ต้องรีเฟรช) · good = ผลออกมาดีไหม (คุมสีแบนเนอร์)
                    // ข้อความผลขึ้นเป็นการ์ดผลลัพธ์ลอยเหนือการ์ดคน ไม่ฝังเป็นแถบในการ์ดคนอีก (ผู้ออกแบบสั่ง 2026-12-06)
                    void OnSocialDone(bool acted, string msg, bool good)
                    {
                        if (acted)
                        {
                            Build();
                            (onChanged ?? _onStateChanged)?.Invoke();
                        }
                        RenderModal();
                        SocialModals.OpenMessageResultCard(_modalHost, _state, nick, s, msg);
                    }

                    // ค่าพลังงานที่ต้องใช้ บอกล่วงหน้าบนปุ่ม และปิดปุ่มที่พลังงานไม่พอพร้อมเหตุผล
                    var ep = SocialSystem.EvaluateTalkEnergy(_state, s, rel);
                    int energyNow = _state.player.energy;
                    bool canTalk = energyNow >= ep.TalkEnergy;
                    const int minActivityEnergy = 3; // กิจกรรมถูกสุดใช้ 3 (ดู OpenActivityModal)

                    var actHead = Box("gm-modal-actions-head");
                    actHead.Add(Text(Loc.Format("game.people.modal.what_to_do", nick), "gm-modal-actions-title", "bold"));
                    var energyPill = Box("gm-modal-energy-pill");
                    if (!canTalk || energyNow < minActivityEnergy) energyPill.AddToClassList("warn");
                    energyPill.Add(Icon(LineIconKind.Bolt, "gm-modal-energy-icon"));
                    energyPill.Add(Text(_state.player.energy.ToString(), "gm-modal-energy-txt", "bold"));
                    energyPill.Add(Text("/" + _state.player.energyMax, "gm-modal-energy-max"));
                    actHead.Add(energyPill);
                    body.Add(actHead);

                    var talk = Box("gm-modal-talk-btn");
                    talk.name = "gm-modal-talk";
                    talk.Add(Icon(LineIconKind.Chat, "gm-modal-talk-icon"));
                    var talkText = Box("gm-modal-talk-text");
                    talkText.Add(Text(Loc.Format("game.people.modal.talk_with", nick), "gm-modal-talk-label", "bold"));
                    if (!canTalk) talkText.Add(Text(Loc.Format("game.people.act.no_energy", ep.TalkEnergy), "gm-modal-talk-sub"));
                    talk.Add(talkText);
                    var talkCost = Box("gm-modal-talk-cost");
                    if (ep.TalkEnergy > 0)
                    {
                        talkCost.Add(Icon(LineIconKind.Bolt, "gm-modal-talk-cost-icon"));
                        talkCost.Add(Text(ep.TalkEnergy.ToString(), "gm-modal-talk-cost-txt", "medium"));
                    }
                    else talkCost.Add(Text(Loc.Get("game.people.act.free"), "gm-modal-talk-cost-txt", "medium"));
                    talk.Add(talkCost);
                    if (canTalk)
                        Tap(talk, () => SocialModals.OpenTalkModal(_modalHost, _state, s, OnSocialDone));
                    else
                        talk.AddToClassList("off");
                    body.Add(talk);

                    var grid = Box("gm-modal-act-grid");
                    grid.Add(ActionTile(LineIconKind.Gamepad, "activity", Loc.Get("game.soc.btn.activity"), 0, energyNow >= minActivityEnergy,
                        () => SocialModals.OpenActivityModal(_modalHost, _state, s, OnSocialDone)));

                    // ซ่อนปุ่มให้ของจนกว่าแคตตาล็อกจะมีของ หรือกระเป๋ามีของค้างจากเซฟเก่า
                    // นับเฉพาะของที่ยังมีในแคตตาล็อก (ของค้างจากเซฟเก่าให้ไม่ได้)
                    int bagCount = SocialSystem.Ensure(_state).inventory.Count(x => x.count > 0 && SocialCatalog.Items.Any(i => i.Id == x.itemId));
                    if (SocialCatalog.Items.Length > 0 && bagCount > 0)
                        grid.Add(ActionTile(LineIconKind.Gift, "gift", Loc.Get("game.soc.btn.gift"), bagCount, true,
                            () => SocialModals.OpenGiftModal(_modalHost, _state, s, OnSocialDone)));

                    grid.Add(ActionTile(LineIconKind.Book, "tutor", Loc.Get("game.soc.btn.tutor"), 0, energyNow >= GameCatalog.TutorMainEnergyCost,
                        () => SocialModals.OpenTutorModal(_modalHost, _state, s, OnSocialDone)));

                    // ปุ่ม "ความรัก" รวมสิ่งที่ทำได้ตอนนี้ (บอกความในใจ เปิดตัว ชวนคุยกันอีกครั้ง ขอเลิก) มาแทนช่องกลั่นแกล้ง
                    // ให้ผู้เล่นเห็นทันที ส่วนกลั่นแกล้งย้ายไปอยู่ใน "ทำอย่างอื่น" · มีอย่างเดียวกดแล้วเข้าเลย มีหลายอย่างเปิดเมนูลอย
                    var loveItems = new List<(LineIconKind, string, string, string, Action)>();
                    bool showConfess = RomanceSystem.CanShowConfess(_state, s);
                    string confessBlock = showConfess ? RomanceSystem.ConfessBlockReason(_state, s) : null;
                    if (showConfess && confessBlock == null)
                        loveItems.Add((LineIconKind.Heart, "confess", Loc.Get("game.rom.menu.confess"), Loc.Get("game.rom.menu.confess.desc"),
                            () => SocialModals.OpenRomanceCardScene(_modalHost, _state, s, "confess", OnSocialDone)));
                    if (RomanceSystem.CanGoPublic(_state, s))
                        loveItems.Add((LineIconKind.Heart, "public", Loc.Get("game.rom.menu.public"), Loc.Get("game.rom.menu.public.desc"),
                            () => OnSocialDone(true, SocialModals.RomanceGoPublic(_state, s), true)));
                    if (RomanceSystem.CanReunite(_state, s))
                        loveItems.Add((LineIconKind.Heart, "reunion", Loc.Get("game.rom.menu.reunion"), Loc.Get("game.rom.menu.reunion.desc"),
                            () => SocialModals.OpenRomanceCardScene(_modalHost, _state, s, "ex_reunion", OnSocialDone)));
                    if (RomanceSystem.CanBreakUp(_state, s))
                        loveItems.Add((LineIconKind.HeartWarn, "breakup", Loc.Get("game.rom.menu.breakup"), Loc.Get("game.rom.menu.breakup.desc"),
                            () => SocialModals.OpenRomanceCardScene(_modalHost, _state, s, "breakup", OnSocialDone)));
                    bool hasLove = loveItems.Count > 0 || showConfess;
                    if (loveItems.Count > 0)
                    {
                        VisualElement loveTile = null;
                        loveTile = ActionTile(LineIconKind.Heart, "love", Loc.Get("game.rom.btn.love"), 0, true, () =>
                        {
                            if (loveItems.Count == 1) loveItems[0].Item5();
                            else FloatMenu.OpenWithIcons(_modalHost, loveTile, loveItems);
                        });
                        grid.Add(loveTile);
                    }
                    else if (showConfess)
                    {
                        int confessCost = RomanceSystem.ConfessEnergyCost(_state, s);
                        grid.Add(ActionTile(LineIconKind.Heart, "love", Loc.Get("game.rom.menu.confess"), confessCost, false, null));
                    }
                    else
                        grid.Add(ActionTile(LineIconKind.Bolt, "bully", Loc.Get("game.hos.btn.bully"), 1, energyNow >= 1,
                            () => SocialModals.OpenBullyModal(_modalHost, _state, s, OnSocialDone)));

                    if (HostilitySystem.CanShowApology(rel))
                        grid.Add(ActionTile(LineIconKind.Heart, "apologize", Loc.Get("game.hos.btn.apologize"), 0, energyNow >= 1,
                            () => SocialModals.OpenApologyModal(_modalHost, _state, s, OnSocialDone)));

                    VisualElement moreTile = null;
                    moreTile = ActionTile(LineIconKind.More, "more", Loc.Get("game.people.act.more"), 0, true, () =>
                    {
                        var activeLoan = SocialSystem.ActiveLoanWith(_state, s.id);
                        var items = new List<(LineIconKind, string, string, string, Action)>();
                        // ร้านยังไม่มีของขาย ไม่ต้องโชว์ตัวเลือกที่เปิดไปเจอหน้าว่าง
                        if (SocialCatalog.Items.Length > 0)
                            items.Add((LineIconKind.Cart, "shop", Loc.Get("game.soc.btn.shop"), Loc.Get("game.people.more.shop.desc"),
                                () => SocialModals.OpenShopModal(_modalHost, _state)));
                        // ปุ่มความรักขึ้นแทนกลั่นแกล้งบนตาราง กลั่นแกล้งจึงย้ายมาอยู่ตรงนี้ชั่วคราว
                        if (hasLove)
                            items.Add((LineIconKind.Bolt, "bully", Loc.Get("game.hos.btn.bully"), Loc.Get("game.hos.more.bully.desc"),
                                () => SocialModals.OpenBullyModal(_modalHost, _state, s, OnSocialDone)));
                        items.AddRange(new List<(LineIconKind, string, string, string, Action)>
                        {
                            (LineIconKind.Coin, "borrow",
                                Loc.Get(activeLoan != null ? "game.soc.btn.repay" : "game.soc.btn.borrow"),
                                Loc.Get(activeLoan != null ? "game.people.more.repay.desc" : "game.people.more.borrow.desc"),
                                () => SocialModals.OpenBorrowModal(_modalHost, _state, s, OnSocialDone)),
                            (LineIconKind.Pencil, "copy", Loc.Get("game.soc.btn.copy_hw"), Loc.Get("game.people.more.copy.desc"),
                                () => SocialModals.OpenCopyHomeworkModal(_modalHost, _state, s, OnSocialDone)),
                        });
                        FloatMenu.OpenWithIcons(_modalHost, moreTile, items);
                    });
                    grid.Add(moreTile);
                    body.Add(grid);
                    if (showConfess && confessBlock != null)
                        body.Add(Text(confessBlock, "soc-page-hint"));
                }

                // ===== แถวหุบ: แตะเพื่อเปิด เปิดได้ทีละแถว (#238) ไม่มีบรรทัดสรุปใต้หัวแถว =====
                var folds = Box("gm-fold-box");
                var foldBodies = new Dictionary<string, VisualElement>();
                var foldRows = new Dictionary<string, VisualElement>();

                void AddFold(string id, LineIconKind icon, string title, Action<VisualElement> fill)
                {
                    var fold = Box("gm-fold");
                    fold.name = "gm-fold-" + id;
                    fold.EnableInClassList("first", folds.childCount == 0);
                    var head = Box("gm-fold-head");
                    head.Add(Icon(icon, "gm-fold-icon"));
                    head.Add(Text(title, "gm-fold-title", "medium"));
                    head.Add(Icon(LineIconKind.ChevronRight, "gm-fold-chev"));
                    fold.Add(head);
                    var content = Box("gm-fold-body");
                    fold.Add(content);
                    foldBodies[id] = content;
                    foldRows[id] = fold;

                    void SetOpen(bool open)
                    {
                        fold.EnableInClassList("open", open);
                        if (open && content.childCount == 0) fill(content);
                        content.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                        if (open)
                            Tween.Run(content, 0.24f, Easing.OutCubic, t =>
                            {
                                content.style.opacity = t;
                                content.style.translate = new Translate(0, -6f * (1f - t));
                            });
                    }

                    SetOpen(openFold == id);
                    Tap(head, () =>
                    {
                        bool willOpen = openFold != id;
                        foreach (var kv in foldRows)
                            if (kv.Key != id && kv.Value.ClassListContains("open"))
                            {
                                kv.Value.RemoveFromClassList("open");
                                foldBodies[kv.Key].style.display = DisplayStyle.None;
                            }
                        openFold = willOpen ? id : null;
                        SetOpen(willOpen);
                    });
                    folds.Add(fold);
                }

                AddFold("profile", LineIconKind.User, Loc.Get("game.people.tab.profile"), host => BuildStudentProfile(host, s, rel, isMe, scrim, onChanged));
                // การ์ดของตัวเองไม่ต้องมีแถว "วันนี้ทำอะไรอยู่" (วันของผู้เล่นอยู่ในแท็บฉันแล้ว)
                if (!isMe)
                    AddFold("activity", LineIconKind.Clock, Loc.Format("game.people.fold.today", nick),
                        host => BuildStudentActivity(host, s, rel, canActivity));
                if (!isMe && rel?.known == true)
                    AddFold("memories", LineIconKind.Book, Loc.Get("game.soc.mem.title"),
                        host => host.Add(SocialModals.BuildMemoriesCard(_state, s, rel)));

                if (room != null && (_mode != "classrooms" || _selectedRoomId != room.id))
                {
                    var visit = Box("gm-fold");
                    visit.EnableInClassList("first", folds.childCount == 0);
                    var vHead = Box("gm-fold-head");
                    vHead.Add(Icon(LineIconKind.School, "gm-fold-icon"));
                    vHead.Add(Text(Loc.Format("game.people.act.visit_room", GameText.RoomLabel(room)), "gm-fold-title", "medium"));
                    vHead.Add(Icon(LineIconKind.ChevronRight, "gm-fold-chev"));
                    Tap(vHead, () =>
                    {
                        scrim.RemoveFromHierarchy();
                        _mode = "classrooms";
                        _selectedGrade = room.grade;
                        _selectedRoomId = room.id;
                        Build();
                        _showPeopleTab?.Invoke();
                    });
                    visit.Add(vHead);
                    folds.Add(visit);
                }
                body.Add(folds);
            }

            RenderModal();
            Tap(closeBtn, () => scrim.RemoveFromHierarchy());
        }

        /// <summary>
        /// เนื้อหาแถวหุบ "ข้อมูลตัวละคร" (R17): ส่วนเรียบคั่นด้วยเส้น ไม่มีกล่องซ้อน
        /// ข้อมูลพื้นฐาน (ชื่อกับค่า 2 คอลัมน์) → นิสัย (รวมข้อดีข้อเสียเป็นชิปชุดเดียว มี + −) → คนสำคัญ → ครอบครัว → อุดมการณ์
        /// </summary>
        void BuildStudentProfile(VisualElement body, Student s, Relation rel, bool isMe, VisualElement scrim, Action onChanged)
        {
            bool hasTraits = PeopleSystem.IsBitUnlocked(rel, isMe, PeopleSystem.BitTraits);
            bool hasPros = PeopleSystem.IsBitUnlocked(rel, isMe, PeopleSystem.BitPros);
            bool hasCons = PeopleSystem.IsBitUnlocked(rel, isMe, PeopleSystem.BitCons);
            bool hasMotive = PeopleSystem.IsBitUnlocked(rel, isMe, PeopleSystem.BitMotive);
            bool hasSecret = PeopleSystem.IsBitUnlocked(rel, isMe, PeopleSystem.BitSecret);
            string nick = !string.IsNullOrEmpty(GameText.Nick(s)) ? GameText.Nick(s) : GameText.First(s);

            VisualElement Section(string title)
            {
                var sec = Box("pf-sec");
                sec.Add(Text(title, "pf-title", "medium"));
                body.Add(sec);
                return sec;
            }

            // ===== ข้อมูลพื้นฐาน =====
            var basics = Section(Loc.Get("game.people.profile.basics"));
            var grid = Box("pf-kv");
            string locked = Loc.Get("game.people.locked_val");
            grid.Add(SpecCell(Loc.Get("game.people.profile.mbti"),
                hasTraits || isMe ? PeopleSystem.EffectiveMbtiOf(_state, s) : locked, emptySlot: !(hasTraits || isMe)));
            bool wealthOk = hasPros || hasSecret || isMe;
            grid.Add(SpecCell(Loc.Get("game.people.profile.wealth"),
                wealthOk ? Loc.Get("game.people.wealth." + Math.Max(1, Math.Min(5, s.wealth))) : locked, emptySlot: !wealthOk));
            string clubId = PeopleSystem.EffectiveClubOf(_state, s);
            grid.Add(SpecCell(Loc.Get("game.people.profile.club"),
                !string.IsNullOrEmpty(clubId) ? ClubCatalog.DisplayName(clubId) : Loc.Get("game.people.profile.none_yet"), emptySlot: string.IsNullOrEmpty(clubId)));
            string partyVal = s.party >= 0 && s.party < _state.world.parties.Count ? GameText.Party(_state, s.party) : Loc.Get("game.people.profile.none_yet");
            grid.Add(SpecCell(Loc.Get("game.people.filter.party"), partyVal, emptySlot: s.party < 0));
            string colorVal = Loc.Get("game.people.sport_color." + SchoolEventSystem.HouseOf(_state, s.id));
            grid.Add(SpecCell(Loc.Get("game.people.profile.color"), colorVal, emptySlot: false));
            string grpBase = s.group >= 0 && s.group < CreationCatalog.Groups.Length
                ? Loc.Get("cc.group." + CreationCatalog.Groups[s.group]) : "-";
            // แสดงแค่กลุ่มหลัก ไม่แสดงประเภทย่อยและแก๊งที่สังกัด (ผู้ออกแบบสั่งซ่อน 2026-11-30)
            grid.Add(SpecCell(Loc.Get("game.people.filter.group"), grpBase));

            if (s.groupHistory != null && s.groupHistory.Count > 0 && (hasTraits || isMe))
            {
                string lastShift = s.groupHistory[s.groupHistory.Count - 1];
                var sp = lastShift.Split(new[] { '>', '@' });
                if (sp.Length >= 2)
                    grid.Add(SpecCell(Loc.Get("game.soc.clique.ui.field_prev_group"), Loc.Get("cc.group." + sp[0])));
            }

            // กลุ่มเพื่อนทำงานเบื้องหลัง: บอกแค่ว่ามักอยู่กับใคร ไม่มีชื่อกลุ่ม
            string oftenWith = CliqueSystem.OftenWithText(_state, s, 3);
            if (!string.IsNullOrEmpty(oftenWith))
            {
                var withCell = SpecCell(Loc.Get("game.people.profile.often_with"), oftenWith);
                withCell.AddToClassList("wide");
                grid.Add(withCell);
            }
            // ค่าในข้อมูลพื้นฐานใช้น้ำหนักกลาง (น้ำหนักตัวอักษรคุมด้วยคลาสฟอนต์ ไม่ใช่ -unity-font-style)
            foreach (var v in grid.Query<Label>(className: "gm-spec-val").ToList())
            {
                v.RemoveFromClassList("bold");
                v.AddToClassList("medium");
            }
            basics.Add(grid);

            // ===== นิสัย: ชิปชุดเดียว + ข้อดี − ข้อเสีย • เฉยๆ แตะเพื่อดูว่าส่งผลยังไง =====
            string[] traits = PeopleSystem.EffectiveTraitsOf(_state, s);
            var traitSec = Section(Loc.Get("game.people.profile.traits_short"));
            if (hasTraits && traits.Length > 0)
            {
                var chipWrap = Box("pf-traits");
                var desc = Text(Loc.Get("game.people.profile.trait_tap"), "pf-trait-desc");
                var chips = new List<VisualElement>();

                void AddChip(string label, string kind, string description)
                {
                    // เครื่องหมายบอกข้อดีข้อเสียเฉพาะเมื่อปลดล็อกด้านนั้นแล้ว
                    string sign = kind == "pros" && hasPros ? "+" : kind == "cons" && hasCons ? "−" : "•";
                    string tone = sign == "+" ? "pro" : sign == "−" ? "con" : "mid";
                    var chip = Box("pf-trait", tone);
                    chip.Add(Text(sign, "pf-trait-sign", "bold"));
                    chip.Add(Text(label, "pf-trait-txt", "medium"));
                    Tap(chip, () =>
                    {
                        bool was = chip.ClassListContains("selected");
                        foreach (var c in chips) c.RemoveFromClassList("selected");
                        chip.EnableInClassList("selected", !was);
                        desc.text = was ? Loc.Get("game.people.profile.trait_tap") : description;
                    });
                    chips.Add(chip);
                    chipWrap.Add(chip);
                }

                foreach (string tr in traits)
                {
                    var detail = PeopleSystem.DescribeTrait(tr);
                    AddChip(Loc.Get("cc.trait." + tr), detail.Kind, Loc.Get(detail.DomainKey));
                }
                // ข้อดีที่ไม่ได้มาจากนิสัย: เรียนเก่ง (คะแนนเรียน 75 ขึ้นไป)
                if (hasPros && s.study >= 75)
                    AddChip(Loc.Get("game.soc.pro_smart_short"), "pros", Loc.Get("game.people.profile.smart_desc"));

                traitSec.Add(chipWrap);
                traitSec.Add(desc);
            }
            else
            {
                traitSec.Add(LockedLine(Loc.Get("game.people.profile.traits_locked")));
            }

            if (hasTraits && s.growth?.personality is PersonalityProfile personality)
            {
                var growth = Section(Loc.Get("game.personality.title"));
                var values = Box("pf-kv", "pf-growth");
                void AddAxis(string name, PersonalityAxis axis)
                {
                    var cell = SpecCell(Loc.Get("game.personality." + name), axis.change.ToString("+0;-0;0"));
                    if (!string.IsNullOrEmpty(axis.habit))
                        cell.Add(Text(Loc.Format("game.personality.learned", Loc.Get("cc.trait." + axis.habit)),
                            "pf-habit", "medium"));
                    values.Add(cell);
                }
                AddAxis("confidence", personality.confidence);
                AddAxis("discipline", personality.discipline);
                AddAxis("cooperation", personality.cooperation);
                AddAxis("composure", personality.composure);
                growth.Add(values);
                growth.Add(Text(Loc.Get("game.personality.hint"), "pf-trait-desc"));
            }

            // ===== คนสำคัญ =====
            body.Add(SocialModals.BuildRelationshipTreeCard(_modalHost, _state, s, rel, isMe, nextStudent =>
            {
                scrim.RemoveFromHierarchy();
                OpenStudentModal(nextStudent, "actions", onChanged);
            }));

            // ===== ครอบครัว (ต้องเป็นเพื่อนสนิทขึ้นไป) =====
            body.Add(SocialModals.BuildFamilyTreeCard(_state, s, rel, isMe));

            // ===== อุดมการณ์ + เกร็ดลับ =====
            var mind = Section(Loc.Format("game.people.profile.ideology_title", nick));
            if (hasMotive)
            {
                if (!isMe && s.motives != null && s.motives.Length > 0)
                {
                    string motiveNames = string.Join(", ", s.motives
                        .Where(m => m >= 0 && m < GameCatalog.Motives.Length)
                        .Select(m => Loc.Get("game.people.motive." + GameCatalog.Motives[m])));
                    if (!string.IsNullOrEmpty(motiveNames))
                        mind.Add(Text(Loc.Format("game.people.modal.motives", motiveNames), "pf-line"));
                }
                if (!isMe && s.brain != null && s.brain.aspiration != NpcGoalKind.None && !SocialSystem.IsGraduatedOrInactive(s))
                    mind.Add(Text(Loc.Get("game.npc.aspiration." + s.brain.aspiration.ToString().ToLowerInvariant()), "pf-line"));
                mind.Add(StanceRow(s.liberty, s.activity, s.equality));
            }
            else
            {
                mind.Add(LockedLine(Loc.Get("game.people.profile.mind_locked")));
            }

            if (hasSecret)
            {
                var secretNote = Box("gm-secret-box");
                secretNote.Add(Text(PeopleSystem.SecretQuirkOf(_state, s), "gm-secret-text"));
                mind.Add(secretNote);
            }
        }

        /// <summary>บรรทัดบอกเหตุผลที่ยังล็อก: ไอคอนกุญแจ + ข้อความเทา</summary>
        static VisualElement LockedLine(string text)
        {
            var row = Box("pf-locked");
            row.Add(Icon(LineIconKind.Lock, "pf-locked-icon"));
            row.Add(Text(text, "pf-locked-txt"));
            return row;
        }

        /// <summary>เนื้อหาแถวหุบ "วันนี้...ทำอะไรอยู่" (เดิมคือแท็บกิจกรรม) ถ้ายังล็อกจะบอกเหตุผลข้างใน</summary>
        void BuildStudentActivity(VisualElement body, Student s, Relation rel, bool canActivity)
        {
            // คนที่เรียนจบแล้วไม่มีตารางชีวิตในโรงเรียนให้ดู
            if (SocialSystem.IsGraduatedOrInactive(s))
            {
                body.Add(Text(Loc.Get("game.people.fold.graduated_day"), "gm-act-peek"));
                return;
            }
            var stats = PeopleSystem.NpcDailyStatsOf(_state, s);
            if (!canActivity)
            {
                var lockBox = Box("gm-act-lock-box");
                lockBox.Add(Text(Loc.Format("game.people.act_tab.peek", stats.DoingNow), "gm-act-peek"));
                var lockRow = Box("gm-act-lock-row");
                lockRow.Add(Icon(LineIconKind.Lock, "gm-act-lock-icon"));
                int curClose = rel?.close ?? 0;
                lockRow.Add(Text(Loc.Format("game.people.act_tab.locked_desc", curClose, 45), "gm-act-lock-desc"));
                lockBox.Add(lockRow);
                lockBox.Add(RelBar(Loc.Get("game.people.bar.close"), Math.Min(45, curClose) * 100 / 45, "--mint"));
                body.Add(lockBox);
                return;
            }

            // การ์ดสรุปวันนี้แบบเดียวกับหน้าแรก ("ฉัน") ขนาดกะทัดรัด
            var todayCard = Box("gm-npc-today-card");
            var tHead = Box("gm-npc-today-head");
            tHead.Add(Text(GameText.DayTitle(_state.clock.week, _state.clock.day), "gm-npc-day-title", "bold"));
            tHead.Add(Text(stats.DoingNow, "gm-npc-doing"));
            todayCard.Add(tHead);
            todayCard.Add(Box("gm-rule"));

            var statRow = Box("gm-npc-stats");
            statRow.Add(NpcMiniStat(GameScreen.StatIcon("study", stats.Study), Loc.Get("game.stat.study"), stats.Study));
            statRow.Add(NpcMiniStat(GameScreen.StatIcon("happiness", stats.Happiness), Loc.Get("game.stat.happiness"), stats.Happiness));
            statRow.Add(NpcMiniStat(GameScreen.StatIcon("popularity", stats.Popularity), Loc.Get("game.stat.popularity"), stats.Popularity));
            statRow.Add(NpcMiniStat(LineIconKind.Bolt, Loc.Get("game.stat.energy"), stats.Energy));
            todayCard.Add(statRow);
            body.Add(todayCard);

            // ฟีดกิจกรรมรายวันแบบหน้าแรก
            var feedWrap = Box("gm-npc-feed");
            var days = PeopleSystem.BuildNpcActivityDays(_state, s, rel);
            foreach (var d in days)
            {
                var div = Box("gm-divider");
                div.EnableInClassList("today", d.IsToday);
                div.Add(Box("gm-divider-line"));
                div.Add(Text(d.IsToday ? Loc.Get("game.today") : GameText.DayTitle(d.Week, d.Day), "gm-divider-label", "bold"));
                div.Add(Box("gm-divider-line"));
                feedWrap.Add(div);

                foreach (var item in d.Items)
                {
                    var row = Box("gm-entry");
                    if (item.Highlight) row.AddToClassList("highlight");
                    var kind = Enum.TryParse(item.Icon, out LineIconKind parsed) ? parsed : LineIconKind.Info;
                    row.Add(Icon(kind, "gm-entry-icon"));
                    row.Add(Text(item.Text, "gm-entry-text"));
                    feedWrap.Add(row);
                }
            }
            body.Add(feedWrap);
        }

        /// <summary>ช่องในตารางไอคอน: ไอคอนเส้นขาวบนสี่เหลี่ยมสีสด + ชื่อใต้ไอคอน + ตัวเลขมุมขวาบน (ถ้ามี)</summary>
        VisualElement ActionTile(LineIconKind icon, string tone, string label, int badge, bool enabled, Action onTap)
        {
            var tile = Box("gm-act-tile");
            if (!enabled) tile.AddToClassList("off");
            tile.name = "gm-act-" + tone;
            var sq = Box("gm-act-square", tone);
            sq.Add(Icon(icon, "gm-act-icon"));
            if (badge > 0) sq.Add(Text(badge.ToString(), "gm-act-badge", "bold"));
            tile.Add(sq);
            tile.Add(Text(label, "gm-act-label", "medium"));
            if (enabled) Tap(tile, onTap);
            return tile;
        }

        /// <summary>ปุ่มดาววงกลม 44px มีแต่ไอคอน (เลิกใช้ปุ่มแคปซูลที่มีตัวอักษร #250)</summary>
        void AttachIconStar(VisualElement topBar, Func<bool> getStarred, Func<bool> onToggle)
        {
            var btn = Box("gm-sheet-icon-btn", "star");
            btn.name = "gm-modal-star-btn";
            var icon = Icon(LineIconKind.Star, "gm-sheet-icon");
            btn.Add(icon);

            void Sync(bool starred)
            {
                btn.EnableInClassList("active", starred);
                icon.emphasized = starred;
            }

            Sync(getStarred());
            Tap(btn, () =>
            {
                bool nowStarred = onToggle();
                Sync(nowStarred);
                PopElement(btn);
                try { GameSave.Save(_state); } catch (Exception ex) { Debug.LogWarning(ex.Message); }
                Build();
            });
            topBar.Insert(0, btn);
        }

        /// <summary>หน้าต่างการ์ดคนแบบเลื่อนขึ้นจากขอบล่าง แถวบนมีปุ่มดาวกับปุ่มปิดชิดขวา</summary>
        (VisualElement scrim, VisualElement topBar, VisualElement closeBtn, ScrollView body) CreatePersonSheet()
        {
            var root = Box("gm-modal-scrim", "sheet");
            root.name = "gm-people-modal";
            Tap(root, () => root.RemoveFromHierarchy());

            var card = Box("gm-person-sheet");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

            var topBar = Box("gm-sheet-topbar");
            var closeBtn = Box("gm-sheet-icon-btn");
            closeBtn.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            topBar.Add(closeBtn);

            var body = new ScrollView(ScrollViewMode.Vertical);
            body.AddToClassList("gm-modal-body");
            body.AddToClassList("gm-person-body");
            body.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            // แถวปุ่มดาวกับปุ่มปิดเป็นหัวการ์ดของตัวเอง ไม่ลอยทับเนื้อหาตอนเลื่อน
            card.Insert(0, topBar);
            card.Add(body);
            ScrollGestures.Attach(body);

            root.Add(card);
            _modalHost.Add(root);

            root.style.opacity = 0;
            card.style.translate = new Translate(0, 160f);
            Tween.Run(card, 0.32f, Easing.OutCubic, t =>
            {
                root.style.opacity = Mathf.Clamp01(t * 1.6f);
                card.style.translate = new Translate(0, 160f * (1f - t));
            });

            return (root, topBar, closeBtn, body);
        }

        /// <summary>เด้งขยายแล้วกลับขนาดเดิม ใช้บอกว่าค่าเพิ่งเปลี่ยน</summary>
        static void PopElement(VisualElement el)
        {
            Tween.Run(el, 0.42f, t => t, t =>
            {
                float s = t < 0.35f ? Mathf.Lerp(1f, 1.08f, t / 0.35f) : Mathf.Lerp(1.08f, 1f, (t - 0.35f) / 0.65f);
                el.style.scale = new Scale(new Vector3(s, s, 1f));
            }, () => el.style.scale = StyleKeyword.Null);
        }

        /// <summary>
        /// การ์ดครู หน้าตาเดียวกับการ์ดนักเรียน (ผู้ออกแบบสั่ง 2026-12-11): แผ่นเลื่อนขึ้นจากขอบล่าง ปุ่มดาวกับปุ่มปิดบนหัว
        /// หัวการ์ด (รูป ชื่อ ประโยคแนะนำ อารมณ์ นิสัย ความเข้ากันได้) → กล่องเทาเล่าวันนี้ของครู → สถานะ 3 ช่อง
        /// → ปุ่มใหญ่ "ทักทายคุณครู" + ช่องไอคอน (ขอคำปรึกษา สังเกตการสอน) → แถวหุบ ข้อมูลตัวละคร / วันนี้
        /// การกระทำเป็นของครูตามเดิม ผลขึ้นเป็นการ์ดผลลัพธ์แบบเดียวกับนักเรียน
        /// </summary>
        void OpenTeacherModal(Teacher t, bool isHomeroom, string initialTab = "actions", Action onChanged = null)
        {
            var (scrim, topBar, closeBtn, body) = CreatePersonSheet();
            if (onChanged != null) scrim.RegisterCallback<DetachFromPanelEvent>(_ => onChanged());
            AttachIconStar(topBar, () => PeopleSystem.IsTeacherStarred(_state, t.id), () => PeopleSystem.ToggleTeacherStar(_state, t));
            string openFold = initialTab == "profile" || initialTab == "activity" ? initialTab : null;
            string[] shownStatus = null;
            string name = GameText.TeacherName(t);

            InteractionDialog.Mount(body.parent, _state, null, teacher: t);
            body.AddToClassList("vn-scroll");
            void RenderModal()
            {
                body.Clear();
                var rel = PeopleSystem.FindTeacherRelation(_state, t.id);
                var mood = PeopleSystem.MoodOf(_state, t);
                bool canActivity = PeopleSystem.CanViewActivity(rel, false);

                // ===== หัวการ์ด: รูปพร้อมขอบสี (ครูประจำชั้นเขียว หัวก้าวหน้าฟ้า หัวอนุรักษ์เทา) + ชื่อ + ประโยคแนะนำ + อารมณ์ นิสัย ความเข้ากันได้ =====
                var top = Box("gm-modal-top");
                var info = Box("gm-modal-info");
                string fullName = (Loc.Current == "th" ? t.firstTh + " " + t.lastTh : t.firstEn + " " + t.lastEn).Trim();
                info.Add(Text(fullName + " " + PeopleSystem.TeacherRoleText(t), "gm-modal-sub"));
                var meta = Box("gm-modal-meta");
                var moodInline = Box("gm-modal-mood-inline");
                moodInline.Add(EmojiLabel(mood.Emoji, "gm-modal-mood-emoji"));
                moodInline.Add(Text(Loc.Get("game.people.mood." + mood.Id), "gm-modal-meta-text"));
                meta.Add(moodInline);
                meta.Add(Text(Loc.Get("game.people.temper." + t.temper), "gm-modal-meta-text"));
                meta.Add(Text(isHomeroom ? Loc.Get("game.people.homeroom_short")
                    : Loc.Get(t.progressive == 1 ? "game.people.prog.progressive" : "game.people.prog.conservative"), "gm-modal-meta-text"));
                meta.Add(Text(Loc.Format("game.people.modal.compat_short", PeopleSystem.Compatibility(_state, t)), "gm-modal-meta-text", "strong", "bold"));
                info.Add(meta);
                top.Add(info);
                body.Add(top);

                // ===== กล่องเทา: วันนี้ครูพูดหรือทำอะไรอยู่ =====
                var quote = Box("gm-modal-quote-box");
                quote.Add(Text(PeopleSystem.DailyQuoteOf(_state, t), "gm-modal-quote"));
                body.Add(quote);

                // ===== สถานะ 3 ช่อง สีตามน้ำเสียงสถานะ ช่องที่เพิ่งเปลี่ยนจะเด้ง =====
                var statusGrid = SocialModals.BuildTeacherStatusGrid(_state, t, rel);
                statusGrid.AddToClassList("gm-modal-rel");
                var cells = statusGrid.Query(className: "soc-st-cell").ToList();
                var nowStatus = cells.Select(c => c.Q<Label>(className: "soc-st-val")?.text ?? "").ToArray();
                if (shownStatus != null)
                    for (int i = 0; i < cells.Count && i < shownStatus.Length; i++)
                        if (shownStatus[i] != nowStatus[i]) PopElement(cells[i]);
                shownStatus = nowStatus;
                body.Add(statusGrid);

                // ===== การกระทำของครู (ฟีเจอร์เดิม): ปุ่มใหญ่ทักทาย + ช่องไอคอน =====
                int energyNow = _state.player.energy;
                int greetCost = PeopleSystem.ActionCost(_state, rel, "greet_teacher");
                int adviceCost = PeopleSystem.ActionCost(_state, rel, "ask_advice");
                int observeCost = PeopleSystem.ActionCost(_state, rel, "observe_teacher");

                bool committed = false;
                void RunT(string id)
                {
                    if (committed) return;
                    committed = true;
                    var r0 = PeopleSystem.FindTeacherRelation(_state, t.id);
                    int c0 = r0?.close ?? 0, tr0 = r0?.trust ?? 0, p0 = r0?.respect ?? 0, e0 = _state.player.energy;
                    var res = PeopleSystem.TryInteractTeacher(_state, t, id);
                    string msg = res.Message ?? "";
                    if (res.Ok && !string.IsNullOrEmpty(res.UnlockedLabel))
                        msg += "\n" + Loc.Format("game.people.act.unlocked_notice", res.UnlockedLabel);
                    if (res.Acted)
                    {
                        try { GameSave.Save(_state); } catch (Exception ex) { Debug.LogWarning(ex.Message); }
                        Build();
                    }
                    if (res.Acted && onChanged == null) _onStateChanged?.Invoke();
                    var r1 = PeopleSystem.FindTeacherRelation(_state, t.id);
                    SocialModals.OpenTeacherResultCard(_modalHost, _state, t, msg,
                        (r1?.close ?? 0) - c0, (r1?.trust ?? 0) - tr0, (r1?.respect ?? 0) - p0, e0 - _state.player.energy, RenderModal, body);
                }

                var actHead = Box("gm-modal-actions-head");
                actHead.Add(Text(Loc.Format("game.people.modal.what_to_do", name), "gm-modal-actions-title", "bold"));
                var energyPill = Box("gm-modal-energy-pill");
                if (energyNow < greetCost) energyPill.AddToClassList("warn");
                energyPill.Add(Icon(LineIconKind.Bolt, "gm-modal-energy-icon"));
                energyPill.Add(Text(energyNow.ToString(), "gm-modal-energy-txt", "bold"));
                energyPill.Add(Text("/" + _state.player.energyMax, "gm-modal-energy-max"));
                actHead.Add(energyPill);
                body.Add(actHead);

                bool canGreet = energyNow >= greetCost;
                var greet = Box("gm-modal-talk-btn");
                greet.Add(Icon(LineIconKind.Chat, "gm-modal-talk-icon"));
                var greetText = Box("gm-modal-talk-text");
                greetText.Add(Text(Loc.Get("game.people.act.greet_teacher"), "gm-modal-talk-label", "bold"));
                if (!canGreet) greetText.Add(Text(Loc.Format("game.people.act.no_energy", greetCost), "gm-modal-talk-sub"));
                greet.Add(greetText);
                var greetCostBox = Box("gm-modal-talk-cost");
                if (greetCost > 0)
                {
                    greetCostBox.Add(Icon(LineIconKind.Bolt, "gm-modal-talk-cost-icon"));
                    greetCostBox.Add(Text(greetCost.ToString(), "gm-modal-talk-cost-txt", "medium"));
                }
                else greetCostBox.Add(Text(Loc.Get("game.people.act.free"), "gm-modal-talk-cost-txt", "medium"));
                greet.Add(greetCostBox);
                if (canGreet) Tap(greet, () => RunT("greet_teacher"));
                else greet.AddToClassList("off");
                body.Add(greet);

                var grid = Box("gm-modal-act-grid");
                grid.Add(ActionTile(LineIconKind.Book, "tutor", Loc.Get("game.people.act.ask_advice_short"), 0, energyNow >= adviceCost, () => RunT("ask_advice")));
                grid.Add(ActionTile(LineIconKind.Search, "activity", Loc.Get("game.people.act.observe_teacher_short"), 0, energyNow >= observeCost, () => RunT("observe_teacher")));
                body.Add(grid);

                // ===== แถวหุบ: แตะเพื่อเปิด เปิดได้ทีละแถว (แบบเดียวกับการ์ดนักเรียน) =====
                var folds = Box("gm-fold-box");
                var foldBodies = new Dictionary<string, VisualElement>();
                var foldRows = new Dictionary<string, VisualElement>();

                void AddFold(string id, LineIconKind icon, string title, Action<VisualElement> fill)
                {
                    var fold = Box("gm-fold");
                    fold.EnableInClassList("first", folds.childCount == 0);
                    var head = Box("gm-fold-head");
                    head.Add(Icon(icon, "gm-fold-icon"));
                    head.Add(Text(title, "gm-fold-title", "medium"));
                    head.Add(Icon(LineIconKind.ChevronRight, "gm-fold-chev"));
                    fold.Add(head);
                    var content = Box("gm-fold-body");
                    fold.Add(content);
                    foldBodies[id] = content;
                    foldRows[id] = fold;

                    void SetOpen(bool open)
                    {
                        fold.EnableInClassList("open", open);
                        if (open && content.childCount == 0) fill(content);
                        content.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                        if (open)
                            Tween.Run(content, 0.24f, Easing.OutCubic, k =>
                            {
                                content.style.opacity = k;
                                content.style.translate = new Translate(0, -6f * (1f - k));
                            });
                    }

                    SetOpen(openFold == id);
                    Tap(head, () =>
                    {
                        bool willOpen = openFold != id;
                        foreach (var kv in foldRows)
                            if (kv.Key != id && kv.Value.ClassListContains("open"))
                            {
                                kv.Value.RemoveFromClassList("open");
                                foldBodies[kv.Key].style.display = DisplayStyle.None;
                            }
                        openFold = willOpen ? id : null;
                        SetOpen(willOpen);
                    });
                    folds.Add(fold);
                }

                AddFold("profile", LineIconKind.User, Loc.Get("game.people.tab.profile"), host => BuildTeacherProfile(host, t, rel));
                AddFold("activity", LineIconKind.Clock, Loc.Format("game.people.fold.today", name), host =>
                {
                    if (!canActivity)
                    {
                        int curClose = rel?.close ?? 0;
                        host.Add(Text(Loc.Format("game.people.act_tab.locked_desc", curClose, 45), "gm-modal-locked-hint"));
                        host.Add(RelBar(Loc.Get("game.people.bar.close"), Math.Min(45, curClose) * 100 / 45, "--mint"));
                    }
                    else
                    {
                        var tHead = Box("gm-npc-today-head");
                        tHead.Add(Text(GameText.DayTitle(_state.clock.week, _state.clock.day), "gm-npc-day-title", "bold"));
                        tHead.Add(Text(PeopleSystem.DailyQuoteOf(_state, t), "gm-npc-doing"));
                        host.Add(tHead);
                    }
                });
                body.Add(folds);
            }

            RenderModal();
            Tap(closeBtn, () => scrim.RemoveFromHierarchy());
        }

        /// <summary>เนื้อหาแถวหุบ "ข้อมูลตัวละคร" ของครู: ข้อมูลพื้นฐาน แล้วอุดมการณ์กับเกร็ดลับ (ปลดล็อกตามเดิม)</summary>
        void BuildTeacherProfile(VisualElement host, Teacher t, Relation rel)
        {
            var grid = Box("gm-specs-grid");
            grid.Add(SpecCell(Loc.Get("game.people.filter.trole"), PeopleSystem.TeacherRoleText(t)));
            grid.Add(SpecCell(Loc.Get("game.people.filter.temper"), Loc.Get("game.people.temper." + t.temper)));
            grid.Add(SpecCell(Loc.Get("game.people.filter.prog"), Loc.Get(t.progressive == 1 ? "game.people.prog.progressive" : "game.people.prog.conservative")));
            // ครูประจำชั้นห้องอื่นก็บอกห้องของเขา ไม่ใช่ขีด "-"
            var homeRoom = _state.world.rooms.FirstOrDefault(r => r != null && r.homeroomTeacher == t.id);
            grid.Add(SpecCell(Loc.Get("game.people.profile.homeroom"),
                homeRoom != null ? GameText.RoomLabel(homeRoom) : Loc.Get("game.people.profile.not_homeroom"), emptySlot: homeRoom == null));
            host.Add(grid);

            host.Add(Text(Loc.Format("game.people.profile.ideology_title", GameText.TeacherName(t)), "gm-modal-section-title", "bold"));
            // อุดมการณ์ต้องปลดล็อกด้านแรงจูงใจ ส่วนเกร็ดลับต้องปลดล็อกด้านความลับแยกกัน
            if (PeopleSystem.IsBitUnlocked(rel, false, PeopleSystem.BitMotive))
            {
                host.Add(StanceRow(t.liberty, t.activity, t.equality));
                if (PeopleSystem.IsBitUnlocked(rel, false, PeopleSystem.BitSecret))
                {
                    var secretNote = Box("gm-secret-box");
                    secretNote.Add(Text(PeopleSystem.SecretQuirkOf(_state, t), "gm-secret-text"));
                    host.Add(secretNote);
                }
            }
            else host.Add(Text(Loc.Get("game.people.profile.teacher_locked"), "gm-modal-locked-hint"));
        }

        static VisualElement SpecCell(string label, string value, bool emptySlot = false)
        {
            var cell = Box("gm-spec-cell");
            if (emptySlot) cell.AddToClassList("empty-slot");
            cell.Add(Text(label, "gm-spec-label"));
            cell.Add(Text(value, "gm-spec-val", emptySlot ? "medium" : "bold"));
            return cell;
        }

        static VisualElement ProConCard(string title, List<(string label, string desc)> items, bool unlocked, string lockedHint, bool isPro)
        {
            string side = isPro ? "pro" : "con";
            var card = Box("gm-procon-card", side);
            var head = Box("gm-procon-head", side);
            head.Add(Text(title, "gm-procon-title", "bold"));
            card.Add(head);

            var body = Box("gm-procon-body", side);
            if (unlocked)
            {
                foreach (var (label, desc) in items)
                {
                    var bar = Box("gm-procon-bar", side);
                    bar.Add(Text(label, "gm-procon-label", "bold"));
                    if (!string.IsNullOrEmpty(desc))
                        bar.Add(Text(desc, "gm-procon-desc", side));
                    body.Add(bar);
                }
            }
            else
            {
                body.Add(Text(lockedHint, "gm-procon-locked"));
            }
            card.Add(body);
            return card;
        }

        static VisualElement NpcMiniStat(LineIconKind icon, string label, int value)
        {
            var cell = Box("gm-npc-stat");
            var top = Box("gm-npc-stat-top");
            top.Add(Icon(icon, "gm-npc-stat-icon"));
            top.Add(Text(value.ToString(), "gm-npc-stat-val", "bold"));
            cell.Add(top);
            cell.Add(Text(label, "gm-npc-stat-label"));
            return cell;
        }

        static VisualElement StanceRow(int liberty, int activity, int equality)
        {
            var row = Box("gm-stance-row");
            row.Add(StanceBlock("liberty", liberty));
            row.Add(StanceBlock("activity", activity));
            row.Add(StanceBlock("equality", equality));
            return row;
        }

        static VisualElement StanceBlock(string axis, int value)
        {
            var block = Box("gm-stance-block");
            block.AddToClassList(axis);
            block.Add(Text(Loc.Get("game.people.axis." + axis), "gm-stance-axis"));
            string direction = value > 0 ? "positive" : value < 0 ? "negative" : "balanced";
            block.Add(Text(Loc.Get("game.people.stance." + axis + "." + direction), "gm-stance-direction", "bold"));
            return block;
        }

        VisualElement RelBar(string label, int val, string colorVar)
        {
            int clamped = Math.Max(0, Math.Min(100, val));
            var row = Box("gm-rel-row");
            var head = Box("gm-rel-head");
            head.Add(Text(label, "gm-rel-label"));
            head.Add(Text(clamped + "/100", "gm-rel-val", "bold"));
            row.Add(head);

            var track = Box("gm-rel-track");
            var fill = Box("gm-rel-fill");
            string fillClass = colorVar == "--sea" ? "sea"
                : colorVar == "--lime" ? "lime"
                : colorVar == "--leaf" ? "leaf"
                : colorVar == "--warn" ? "warn"
                : colorVar == "--down" ? "crit"
                : "mint";
            fill.AddToClassList(fillClass);
            fill.style.width = Length.Percent(clamped);
            track.Add(fill);
            row.Add(track);
            return row;
        }

        VisualElement EmptyState(string message)
        {
            var empty = Box("gm-people-empty");
            empty.Add(Icon(LineIconKind.Users, "gm-people-empty-icon"));
            empty.Add(Text(message, "gm-people-empty-text"));
            return empty;
        }

        static Label EmojiLabel(string emoji, string cls) => EmojiGlyph(emoji, cls);

        /// <summary>รองรับการลากแนวนอนทั้งเมาส์และจอสัมผัสบน ScrollView แนวนอน (แถบ 15 ห้องและแถบ Filter ล่าง)</summary>
        static void AttachHorizontalDrag(ScrollView sv) => ScrollGestures.AttachHorizontal(sv);

        int PickBestTutorSubject(Student friend)
        {
            var st = StudyPlan.Ensure(_state);
            int bestIdx = -1;
            int lowestMyScore = int.MaxValue;
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                if (!StudyPlan.CanTutorWithFriend(_state, friend, i, out _, out _)) continue;
                if (st.understanding[i] < lowestMyScore)
                {
                    lowestMyScore = st.understanding[i];
                    bestIdx = i;
                }
            }
            return bestIdx;
        }
    }
}
