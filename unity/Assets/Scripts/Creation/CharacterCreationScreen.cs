using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Localization;
using ClassAndClan.School;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using C = ClassAndClan.Creation.CreationCatalog;
using R = ClassAndClan.Creation.CreationRules;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// หน้าสร้างตัวละคร: หัวจอ (ย้อนกลับ · ชื่อหน้า · สุ่ม · ถัดไป) → ภาพตัวละครครึ่งตัว → แถบแท็บ 5 หมวด → เนื้อหาของแท็บ
    /// กดถัดไปที่แท็บสุดท้ายแล้วไปการ์ดสรุป (ปพ.) ก่อนเริ่มเกม
    /// สร้างจากโค้ดทั้งหมด สไตล์อยู่ใน Resources/UI/CharacterCreation.uss
    /// </summary>
    public class CharacterCreationScreen
    {
        static readonly string[] Tabs = { "basic", "looks", "outfit", "personality", "ideology" };

        readonly VisualElement _host;
        readonly VisualElement _root;
        readonly Action _onCancel;
        readonly Action<CharacterData> _onDone;
        readonly CharacterData _c;
        readonly bool _wardrobe;
        readonly System.Random _rng = new System.Random();

        VisualElement _editor;
        VisualElement _preview;
        ChibiView _chibi;
        VisualElement _bodyStats;
        Label _heightValue;
        Label _weightValue;
        VisualElement _tabBar;
        readonly List<VisualElement> _tabButtons = new List<VisualElement>();
        ScrollView _content;
        int _contentRevision;
        IVisualElementScheduledItem _restoreContentScroll;
        Label _error;
        VisualElement _backBtn;
        Label _title;
        int _tab;
        string _part = "face";   // หน้าในแท็บรูปลักษณ์ (id ใน CreationCatalog.LookPages)
        bool _looksOpened;     // เคยเปิดแท็บรูปลักษณ์แล้ว: แท็บแสดงชื่อหน้าที่กำลังปรับแทนชื่อแท็บ
        readonly HashSet<string> _tuneOpen = new HashSet<string>();   // ส่วนรูปลักษณ์ที่กางกรอบปรับแต่งอยู่
        readonly HashSet<string> _colorOpen = new HashSet<string>();   // แถบกำหนดสีเองที่เปิดอยู่: hair · eyes · item.{ช่อง}
        readonly Dictionary<string, float> _stripX = new Dictionary<string, float>();   // ระยะเลื่อนแถวตัวอย่างของเครื่องแต่งกายแต่ละช่อง
        readonly List<ChibiView> _liveViews = new List<ChibiView>();   // ภาพตัวอย่างที่ใช้ค่าร่วมกับตัวจริง วาดใหม่เมื่อลากแถบหรือเปลี่ยนสี
        string _hairFilter = "all";   // ตัวกรองทรงผม: all · male · female
        float _hairStripX = -1f;      // ระยะที่เลื่อนแถวตัวอย่างทรงผมไว้ (พิกเซล) · -1 = ยังไม่เลื่อน ให้เลื่อนไปหาทรงที่เลือก
        string _traitCat = "";
        float _traitTabsX;
        bool _leaveArmed;
        IVisualElementScheduledItem _disarm;
        bool _summary;
        SchoolSettingsScreen _schoolScreen;
        IVisualElementScheduledItem _schoolTransition;
        public SchoolSettingsScreen SchoolScreen => _schoolScreen;

        // แบบทดสอบ: ข้อที่ข้ามในรอบนี้
        readonly HashSet<int> _skipped = new HashSet<int>();

        // แบบทดสอบ 16 บุคลิก (docs/personality-quiz.md): คำตอบและหน้าที่ค้างไว้ อยู่จนกว่าจะออกจากหน้าสร้างตัวละครหรือใช้ผล
        int[] _pqAnswers = PersonalityQuiz.NewAnswers();
        int _pqPage;

        public CharacterCreationScreen(VisualElement host, Action onCancel, Action<CharacterData> onDone,
            CharacterData wardrobeFor = null)
        {
            _host = host;
            _onCancel = onCancel;
            _onDone = onDone;
            _wardrobe = wardrobeFor != null;
            _c = wardrobeFor?.OutfitDraft() ?? CharacterData.CreateDefault();
            if (_wardrobe) _tab = Array.IndexOf(Tabs, "outfit");

            _root = Box("cc-screen");
            if (_wardrobe) _root.name = "game-wardrobe";
            var sheet = Resources.Load<StyleSheet>("UI/CharacterCreation");
            if (sheet != null) _root.styleSheets.Add(sheet);
            host.Add(_root);

            BuildEditor();
            Loc.Changed += Rebuild;
            _root.RegisterCallback<DetachFromPanelEvent>(_ => Loc.Changed -= Rebuild);

            _root.style.opacity = 0;
            Tween.Run(_root, 0.28f, t => 1f - (1f - t) * (1f - t), t =>
            {
                _root.style.opacity = t;
                _root.style.translate = new Translate(0, 24f * (1f - t));
            });
        }

        public VisualElement Root => _root;
        public CharacterData Data => _c;

        void Close(Action after)
        {
            _schoolTransition?.Pause();
            _schoolScreen?.Root.RemoveFromHierarchy();
            _schoolScreen = null;
            Tween.Run(_root, 0.2f, t => t * t, t =>
            {
                _root.style.opacity = 1f - t;
                _root.style.translate = new Translate(0, 24f * t);
            }, () =>
            {
                _root.RemoveFromHierarchy();
                after();
            });
        }

        // ================= โครงหน้า =================

        void BuildEditor()
        {
            _root.Clear();
            _summary = false;
            _tabButtons.Clear();

            // หัวจอ
            var header = Box("cc-header");
            _backBtn = Box("cc-icon-btn");
            _backBtn.Add(Icon(LineIconKind.ChevronLeft, "cc-icon"));
            Tap(_backBtn, Back);
            _title = Text(T(_wardrobe ? "game.menu.wardrobe" : "cc.title"), "cc-title", "bold");
            var dice = Box("cc-icon-btn");
            dice.Add(Icon(LineIconKind.Dice, "cc-icon"));
            Tap(dice, () => OpenDiceMenu(dice));
            var next = Box("cc-icon-btn", "cc-next");
            next.Add(Icon(_wardrobe ? LineIconKind.Check : LineIconKind.ArrowRight, "cc-icon-next"));
            if (_wardrobe) next.tooltip = T("cc.tune.done");
            Tap(next, Next);
            header.Add(_backBtn);
            header.Add(_title);
            if (!_wardrobe) header.Add(dice);
            header.Add(next);
            _root.Add(header);

            _editor = Box("cc-editor");
            _root.Add(_editor);

            // กรอบ 1: ภาพตัวละคร
            _preview = Box("cc-preview");
            _chibi = new ChibiView { ScenePortrait = true, Data = _c };
            _chibi.AddToClassList("cc-chibi");
            _preview.Add(_chibi);
            _bodyStats = Box("cc-body-stats");
            _bodyStats.pickingMode = PickingMode.Ignore;
            _bodyStats.Add(Text(T("cc.sum.height"), "cc-body-stat-name"));
            _heightValue = Text("", "cc-body-stat-value", "bold");
            _bodyStats.Add(_heightValue);
            var weight = Box("cc-body-stat-weight");
            weight.Add(Text(T("cc.sum.weight"), "cc-body-stat-name"));
            _weightValue = Text("", "cc-body-stat-value", "bold");
            weight.Add(_weightValue);
            _bodyStats.Add(weight);
            _preview.Add(_bodyStats);
            _editor.Add(_preview);

            // กรอบ 2: แถบแท็บ
            var barScroll = new ScrollView(ScrollViewMode.Horizontal);
            barScroll.AddToClassList("cc-tabbar-scroll");
            barScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            barScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _tabBar = Box("cc-tabbar");
            for (int i = 0; i < Tabs.Length; i++)
            {
                var b = Box("cc-tab");
                b.Add(Text(TabLabel(i), "cc-tab-label", "medium"));
                if (Tabs[i] == "looks") b.Add(Icon(LineIconKind.ChevronDown, "cc-tab-icon"));
                int idx = i;
                Tap(b, () => OnTabTap(idx, b));
                _tabButtons.Add(b);
                _tabBar.Add(b);
            }
            barScroll.Add(_tabBar);
            if (!_wardrobe) _editor.Add(barScroll);

            // กรอบ 3: เนื้อหา
            _content = new ScrollView(ScrollViewMode.Vertical);
            _content.AddToClassList("cc-content");
            _content.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _content.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            // Keep the viewport stable while scrolling. Collapsing the preview from the
            // scroll offset changes the viewport height, clamps that offset, then expands
            // the preview again: a layout/scroll feedback loop on short and long tabs alike.
            // Explicit changes (tab reset / text-field focus) still control compact mode.
            Pad(_content);
            _editor.Add(_content);
            ScrollGestures.Attach(_content);

            ShowTab(_tab, false);
        }

        static void Pad(ScrollView sv)
        {
            var c = sv.contentContainer.style;
            c.paddingLeft = 16;
            c.paddingRight = 16;
            c.paddingTop = 8;
        }

        void Rebuild()
        {
            if (_summary) BuildSummary();
            else BuildEditor();
        }

        void OnTabTap(int idx, VisualElement button)
        {
            if (Tabs[idx] == "looks") OpenPartMenu(button);
            ShowTab(idx, true);
        }

        string TabLabel(int i) =>
            Tabs[i] == "looks" && _looksOpened ? T("cc.part." + _part) : T("cc.tab." + Tabs[i]);

        void ShowTab(int idx, bool resetScroll)
        {
            _tab = idx;
            _orders.Clear();   // เข้าแท็บใหม่: คิดลำดับของที่เข้ากันใหม่จากสิ่งที่เลือกไว้ตอนนี้ (#259)
            if (Tabs[idx] == "looks") _looksOpened = true;
            for (int i = 0; i < _tabButtons.Count; i++)
            {
                _tabButtons[i].EnableInClassList("selected", i == idx);
                var l = _tabButtons[i].Q<Label>();
                l.text = TabLabel(i);
                l.EnableInClassList("bold", i == idx);
                l.EnableInClassList("medium", i != idx);
            }
            RefreshContent(resetScroll);
        }

        /// <summary>สร้างเนื้อหาแท็บใหม่ จำตำแหน่งเลื่อนไว้</summary>
        void RefreshContent(bool resetScroll = false, string anchorName = null)
        {
            var offset = _content.scrollOffset;
            var previousAnchor = anchorName == null ? null : _content.Q(anchorName);
            float anchorY = previousAnchor != null ? previousAnchor.layout.y : 0f;
            int revision = ++_contentRevision;
            _restoreContentScroll?.Pause();
            _content.Clear();
            _presetViews.Clear();
            _liveViews.Clear();
            _error = Text("", "cc-error");
            _error.style.display = DisplayStyle.None;
            _content.Add(_error);

            switch (Tabs[_tab])
            {
                case "basic": BuildBasic(); break;
                case "looks": BuildLooks(); break;
                case "outfit": BuildOutfit(); break;
                case "personality": BuildPersonality(); break;
                case "ideology": BuildIdeology(); break;
            }
            _content.Add(Box("cc-bottom-space"));

            if (resetScroll)
            {
                _content.scrollOffset = Vector2.zero;
                _preview.RemoveFromClassList("compact");
            }
            else
            {
                // Rebuilds can resize sections above the clicked control (e.g. a head
                // covering hides the hair picker). Preserve that section's screen position,
                // rather than reusing an offset that now points at a different section.
                var anchor = previousAnchor != null ? _content.Q(anchorName) : null;
                void RestoreScroll()
                {
                    if (revision != _contentRevision) return;
                    float delta = anchor != null ? anchor.layout.y - anchorY : 0f;
                    float max = Mathf.Max(0f, _content.verticalScroller.highValue);
                    _content.scrollOffset = new Vector2(offset.x, Mathf.Clamp(offset.y + delta, 0f, max));
                }
                if (anchor != null)
                {
                    // Wait for the replacement section to be measured; its initial layout
                    // is not valid yet. Then allow the ScrollView to update its bounds.
                    EventCallback<GeometryChangedEvent> measured = null;
                    measured = _ =>
                    {
                        anchor.UnregisterCallback(measured);
                        if (revision == _contentRevision)
                            _restoreContentScroll = _content.schedule.Execute(RestoreScroll);
                    };
                    anchor.RegisterCallback(measured);
                }
                else _restoreContentScroll = _content.schedule.Execute(RestoreScroll);
            }
            UpdatePreview();
        }

        void UpdatePreview()
        {
            foreach (var (view, part, index) in _presetViews) view.Data = _c.WithPreset(part, index);
            foreach (var view in _liveViews) view.Redraw();
            bool showHeight = Tabs[_tab] == "looks" && _part == "body";
            _chibi.ScenePortrait = !showHeight;
            _chibi.Redraw();
            _heightValue.text = F("cc.height.cm", _c.HeightCm);
            _weightValue.text = F("cc.weight.kg", _c.WeightKg);
            _bodyStats.style.display = showHeight ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ================= ปุ่มหัวจอ =================

        void Back()
        {
            if (_wardrobe)
            {
                _root.RemoveFromHierarchy();
                _onCancel?.Invoke();
                return;
            }
            if (_summary)
            {
                BuildEditor();
                return;
            }
            if (_tab > 0)
            {
                ShowTab(_tab - 1, true);
                return;
            }
            // ทิ้งตัวละคร: แตะ 2 ครั้ง (#236)
            if (!_leaveArmed)
            {
                _leaveArmed = true;
                _backBtn.AddToClassList("armed");
                _title.text = T("cc.leave");
                _title.AddToClassList("warn");
                _disarm?.Pause();
                _disarm = _root.schedule.Execute(DisarmLeave).StartingIn(3000);
                return;
            }
            DisarmLeave();
            Close(_onCancel);
        }

        void DisarmLeave()
        {
            _leaveArmed = false;
            _disarm?.Pause();
            _backBtn.RemoveFromClassList("armed");
            _title.text = T("cc.title");
            _title.RemoveFromClassList("warn");
        }

        void Next()
        {
            if (_wardrobe)
            {
                _root.RemoveFromHierarchy();
                _onDone(_c);
                return;
            }
            if (_summary)
            {
                Finish();
                return;
            }
            string missing = R.MissingIn(_c, _tab);
            if (missing != null)
            {
                ShowError(missing);
                return;
            }
            if (_tab < Tabs.Length - 1)
            {
                ShowTab(_tab + 1, true);
                return;
            }
            // แท็บสุดท้าย: ตรวจทุกแท็บอีกรอบ
            for (int i = 0; i < Tabs.Length; i++)
            {
                missing = R.MissingIn(_c, i);
                if (missing == null) continue;
                ShowTab(i, true);
                ShowError(missing);
                return;
            }
            R.ComputeIdeology(_c);
            BuildSummary();
        }

        void ShowError(string key)
        {
            _error.text = T(key);
            _error.style.display = DisplayStyle.Flex;
            _content.scrollOffset = Vector2.zero;
            _error.style.translate = new Translate(8, 0);
            Tween.Run(_error, 0.35f, t => t, t => _error.style.translate = new Translate(Mathf.Sin(t * 18f) * 6f * (1f - t), 0));
        }

        void OpenDiceMenu(VisualElement anchor)
        {
            FloatMenu.Open(_root, anchor, new List<(string, string, bool, Action)>
            {
                (T("cc.dice.all"), T("cc.dice.all.sub"), false, () => RandomizeTab(-1)),
                (T("cc.dice.tab"), F("cc.dice.tab.sub", T("cc.tab." + Tabs[_tab])), false, () => RandomizeTab(_tab)),
            });
        }

        void RandomizeTab(int tab)
        {
            SfxPlayer.Play(SfxId.PageShuffle);
            R.Randomize(_c, _rng, tab, Loc.Current == "th");
            _skipped.Clear();
            _orders.Clear();
            if (_summary) BuildSummary();
            else RefreshContent();
        }

        void OpenPartMenu(VisualElement anchor)
        {
            var items = C.LookPages.Select(p => (T("cc.part." + p.id), (string)null, _looksOpened && p.id == _part, (Action)(() =>
            {
                _part = p.id;
                _looksOpened = true;
                ShowTab(1, true);
            }))).ToList();
            FloatMenu.Open(_root, anchor, items);
        }

        // ================= แท็บ 1: ข้อมูลสังเขป =================

        void BuildBasic()
        {
            // แถว 1: ชื่อจริง ชื่อกลาง นามสกุล
            var row1 = Box("cc-row");
            row1.Add(Labeled(T("cc.f.first"), Field(_c.firstName, "", v => _c.firstName = v), "grow"));
            row1.Add(Labeled(T("cc.f.middle"), Field(_c.middleName, T("cc.f.middle.hint"), v => _c.middleName = v), "grow"));
            row1.Add(Labeled(T("cc.f.last"), Field(_c.lastName, "", v => _c.lastName = v), "grow"));
            _content.Add(row1);
            WatchFocus(row1);

            // แถว 2: ชื่อเล่น จังหวัดเกิด
            var row2 = Box("cc-row");
            row2.Add(Labeled(T("cc.f.nick"), Field(_c.nickname, "", v => _c.nickname = v), "grow"));
            row2.Add(Labeled(T("cc.f.province"), Picker(T("cc.prov." + _c.province), OpenProvince), "grow"));
            _content.Add(row2);
            WatchFocus(row2);

            // แถว 3: เพศกำเนิด เลือกได้แค่ชายหรือหญิง (ตัวละครใหม่ยังไม่ได้เลือก)
            var row3 = Box("cc-row");
            var genderSeg = Segmented(C.Genders.Select(g => (g, T("cc.gender." + g))).ToList(), _c.gender, g =>
            {
                if (g == _c.gender) return;
                string oldGender = _c.gender, oldLgbtq = _c.lgbtq;
                _c.gender = g;
                // ตัวเลือก LGBTQ+ ที่ใช้กับเพศกำเนิดใหม่ไม่ได้ (เช่น ผู้หญิงข้ามเพศเมื่อเปลี่ยนเป็นหญิง) ล้างออก
                if (_c.IsLgbtq && !C.LgbtqFor(g).Contains(_c.lgbtq)) _c.lgbtq = "";
                _c.pronoun = R.DefaultPronoun(_c);
                CreationMatch.UniformFollowsGender(_c, oldGender, oldLgbtq);   // เสื้อนักเรียนตามเพศ (#259)
                RefreshContent();
            });
            // ชายที่เลือกแล้วเป็นสีฟ้า หญิงเป็นสีชมพู
            if (_c.gender == "male" || _c.gender == "female")
                genderSeg[C.Genders.ToList().IndexOf(_c.gender)].AddToClassList(_c.gender);
            row3.Add(Labeled(T("cc.f.birthSex"), genderSeg, "grow"));
            _content.Add(row3);

            // แถว 3 ต่อ: LGBTQ+ (ไม่บังคับ) โผล่หลังเลือกเพศกำเนิดแล้วเท่านั้น
            if (_c.gender == "male" || _c.gender == "female")
            {
                var lgbtq = Picker(_c.IsLgbtq ? T("cc.lgbtq." + _c.lgbtq) : T("cc.lgbtq.none"), OpenLgbtq, !_c.IsLgbtq);
                // เลือกแล้ว ช่องเปลี่ยนเป็นธงของเพศนั้น ตัวอักษรกับลูกศรใช้สีตัดกับพื้น
                if (_c.IsLgbtq && C.LgbtqFlags.TryGetValue(_c.lgbtq, out var flag))
                {
                    lgbtq.AddToClassList("flagged");
                    lgbtq.Insert(0, Flag(flag, "cc-picker-flag"));
                    lgbtq.Q<Label>().style.color = InkOn(flag[1]);
                    lgbtq.Q<LineIcon>().style.color = InkOn(flag[2]);
                }
                var row3a = Box("cc-row");
                row3a.Add(Labeled(T("cc.f.lgbtq"), lgbtq, "grow"));
                _content.Add(row3a);
            }
            AddBackNotes(_content, false);   // ของที่ใส่อยู่ขัดกับเพศ (#259)
            var row3b = Box("cc-row");
            var pronounSeg = Segmented(C.Pronouns.Select(p => (p, T("cc.pronoun." + p))).ToList(), _c.pronoun, p =>
            {
                _c.pronoun = p;
                RefreshContent();
            });
            // ปุ่มที่ 4 สี่เหลี่ยมจัตุรัส (สัดส่วนเดียวกับปุ่มลูกเต๋า): ตั้งสรรพนามเอง
            var custom = Box("cc-seg-item", "cc-seg-square");
            custom.EnableInClassList("selected", _c.pronoun == C.CustomPronoun);
            custom.Add(Icon(LineIconKind.Pencil, "cc-seg-icon"));
            Tap(custom, OpenCustomPronoun);
            pronounSeg.Add(custom);
            pronounSeg.AddToClassList("cc-seg-ink");   // ช่องที่เลือกเป็นน้ำเงินดำ ตัวขาว แบบช่องสมาชิกครอบครัว
            var pronounField = Labeled(T("cc.f.pronoun"), pronounSeg, "grow");
            if (_c.pronoun == C.CustomPronoun)
                pronounField.Add(Text(F("cc.pronoun.custom.line", _c.customPronoun), "cc-note", "cc-pronoun-line"));
            row3b.Add(pronounField);
            _content.Add(row3b);

            // แถว 4: ศาสนา ตาราง 4 ช่อง ไอคอนกับชื่อ พุทธอยู่ช่องแรก
            var rel = Box("cc-tiles");
            foreach (var r in C.MainReligions)
                rel.Add(Tile(ReligionIcon(r), T("cc.rel." + r), _c.religion == r, () => SetReligion(r),
                    C.ReligionColors.TryGetValue(r, out var hex) ? hex : null));
            bool other = C.OtherReligions.Contains(_c.religion);
            rel.Add(Tile(other ? ReligionIcon(_c.religion) : LineIconKind.More,
                other ? T("cc.rel." + _c.religion) : T("cc.rel.more"), other, OpenOtherReligions));
            _content.Add(Labeled(T("cc.f.religion"), rel));
            AddBackNotes(_content, true);   // ของที่ใส่อยู่หรือของที่ชอบขัดกับศาสนา (#259)

            // แถว 5: ครอบครัว ช่องสมาชิก 4 ช่อง → การ์ดของคนที่มี → ฐานะกับค่าขนม
            var fam = Box("cc-family");
            var members = Box("cc-tiles");
            foreach (var m in C.FamilyMembers)
            {
                bool has = _c.Member(m) != null;
                var cell = Box("cc-tile-cell");
                var t = Box("cc-family-tile");
                t.EnableInClassList("selected", has);
                if (has) t.Add(Icon(LineIconKind.Check, "cc-family-check"));
                t.Add(Text(T("cc.fam." + m), "cc-family-label", has ? "bold" : "medium"));
                var mm = m;
                Tap(t, () => ToggleMember(mm));
                cell.Add(t);
                members.Add(cell);
            }
            fam.Add(members);
            _famHint = Text(T("cc.fam.min"), "cc-warn-note", "cc-fam-hint");
            _famHint.style.display = DisplayStyle.None;
            fam.Add(_famHint);
            foreach (var member in _c.family) fam.Add(MemberCard(member));
            _justAdded = null;
            fam.Add(WealthRow());
            _content.Add(Labeled(T("cc.f.family"), fam));
        }

        static LineIconKind ReligionIcon(string id)
        {
            switch (id)
            {
                case "buddhism": return LineIconKind.Dharma;
                case "christianity": return LineIconKind.Cross;
                case "islam": return LineIconKind.CrescentStar;
                case "sikhism": return LineIconKind.Khanda;
                case "hinduism": return LineIconKind.Om;
                case "bacon": return LineIconKind.Bacon;
                case "none": return LineIconKind.NoReligion;
                case "pastafarian": return LineIconKind.Pastafarian;
                case "jediism": return LineIconKind.Jedi;
                case "dudeism": return LineIconKind.Dudeism;
                case "kopimism": return LineIconKind.Kopimism;
                case "caodaism": return LineIconKind.Caodaism;
                case "bahai": return LineIconKind.Bahai;
                case "tenrikyo": return LineIconKind.Tenrikyo;
                case "rastafari": return LineIconKind.Rastafari;
                case "zoroastrianism": return LineIconKind.Zoroastrianism;
                case "jainism": return LineIconKind.Jainism;
                default: return LineIconKind.More;
            }
        }

        // ---------- ครอบครัว ----------

        Label _famHint;
        Label _wealthName;
        Label _allowance;
        int _allowanceShown;
        IVisualElementScheduledItem _allowanceTween;
        string _justAdded;

        VisualElement MemberCard(FamilyMember member)
        {
            var card = Box("cc-group", "cc-member-card");
            card.Add(Text(T("cc.fam." + member.member), "cc-group-title", "bold"));
            card.Add(Labeled(T("cc.f.occupation"), Picker(T("cc.job." + member.job), () => OpenJob(member))));

            if (C.JobIncome(member.job) > 0)
            {
                var head = Box("cc-slider-head");
                head.Add(Text(T("cc.f.income"), "cc-slider-name", "medium"));
                var val = Text(T("cc.income." + member.income), "cc-level-value", "bold");
                head.Add(val);
                card.Add(head);
                var s = new CcLevelSlider(5, member.income - 1);
                s.Changed += lv =>
                {
                    member.income = lv + 1;
                    val.text = T("cc.income." + member.income);
                    UpdateWealth();
                };
                card.Add(s);
            }
            else card.Add(Text(T("cc.income.0"), "cc-note", "cc-no-income"));

            // คนที่เพิ่งเพิ่ม ค่อยๆ โผล่ขึ้นมา (ใช้แค่ความจางกับตำแหน่ง ห้ามย่อขยายใต้ ScrollView)
            if (member.member == _justAdded)
            {
                card.style.opacity = 0;
                Tween.Run(card, 0.28f, t => 1f - (1f - t) * (1f - t), t =>
                {
                    card.style.opacity = t;
                    card.style.translate = new Translate(0, 12f * (1f - t));
                });
            }
            return card;
        }

        VisualElement WealthRow()
        {
            var row = Box("cc-wealth");
            var left = Box("cc-wealth-col");
            left.Add(Text(T("cc.sum.wealth"), "cc-wealth-label"));
            _wealthName = Text(T("cc.wealth." + R.Wealth(_c)), "cc-wealth-name", "bold");
            left.Add(_wealthName);
            row.Add(left);

            var right = Box("cc-wealth-col", "end");
            right.Add(Text(T("cc.allowance.week"), "cc-wealth-label"));
            var money = Box("cc-money-row");
            _allowanceShown = R.Allowance(_c);
            _allowance = Text(_allowanceShown.ToString("N0"), "cc-money", "bold");
            money.Add(_allowance);
            money.Add(Text(T("cc.baht"), "cc-money-unit", "medium"));
            right.Add(money);
            row.Add(right);
            return row;
        }

        /// <summary>ปรับรายได้แล้ว อัปเดตฐานะกับค่าขนมทันที ตัวเลขค่าขนมนับขึ้นลงให้เห็นว่าเปลี่ยน</summary>
        void UpdateWealth()
        {
            if (_wealthName == null) return;
            _wealthName.text = T("cc.wealth." + R.Wealth(_c));
            int from = _allowanceShown, to = R.Allowance(_c);
            if (from == to) return;
            _allowanceShown = to;
            _allowanceTween?.Pause();
            _allowanceTween = Tween.Run(_allowance, 0.3f, t => 1f - (1f - t) * (1f - t),
                t => _allowance.text = Mathf.RoundToInt(Mathf.Lerp(from, to, t)).ToString("N0"));
        }

        void ShowFamilyHint()
        {
            _famHint.style.display = DisplayStyle.Flex;
            Tween.Run(_famHint, 0.35f, t => t, t => _famHint.style.translate = new Translate(Mathf.Sin(t * 18f) * 6f * (1f - t), 0));
        }

        void WatchFocus(VisualElement scope)
        {
            scope.Query<TextField>().ForEach(f =>
            {
                f.RegisterCallback<FocusInEvent>(_ => _preview.AddToClassList("compact"));
            });
        }

        void SetReligion(string r)
        {
            _c.religion = r;
            RefreshContent();
        }

        void ToggleMember(string m)
        {
            var member = _c.Member(m);
            if (member != null)
            {
                // ต้องมีอย่างน้อย 1 คน: บอกเหตุผลแทนการกดแล้วเงียบ
                if (_c.family.Count == 1)
                {
                    ShowFamilyHint();
                    return;
                }
                _c.family.Remove(member);
            }
            else
            {
                var job = m == "sister" ? "student" : "office_worker";
                _c.family.Add(new FamilyMember { member = m, job = job, income = C.JobIncome(job) });
                _c.family.Sort((a, b) => Array.IndexOf(C.FamilyMembers, a.member) - Array.IndexOf(C.FamilyMembers, b.member));
                _justAdded = m;
            }
            RefreshContent();
        }

        void OpenProvince()
        {
            var sheet = new Sheet(_root, T("cc.f.province"));
            string query = "";
            string only = "";   // ภาคที่กรองไว้ ว่าง = ทั้งหมด
            void Fill(string q)
            {
                query = q;
                sheet.Body.Clear();
                q = (q ?? "").Trim().ToLowerInvariant();
                foreach (var region in C.Regions)
                {
                    if (only != "" && region != only) continue;
                    var list = C.Provinces.Where(p => p.region == region)
                        .Where(p => q == "" || T("cc.prov." + p.id).ToLowerInvariant().Contains(q) || p.id.Replace('_', ' ').Contains(q))
                        .OrderBy(p => T("cc.prov." + p.id)).ToList();
                    if (list.Count == 0) continue;
                    if (only == "") sheet.Body.Add(Sheet.Header(T("cc.region." + region)));   // กรองภาคเดียวแล้ว หัวข้อภาคซ้ำกับแคปซูล
                    foreach (var p in list)
                    {
                        var id = p.id;
                        sheet.Body.Add(Sheet.Row(T("cc.prov." + id), null, _c.province == id, () =>
                        {
                            _c.province = id;
                            sheet.Close();
                            RefreshContent();
                        }));
                    }
                }
                if (sheet.Body.childCount == 0) sheet.Body.Add(Text(T("cc.empty"), "cc-note", "center"));
            }
            sheet.AddSearch(T("cc.search"), Fill);

            // แคปซูลเลือกภาค เลื่อนแนวนอนได้ ตัวที่เลือกเป็นน้ำเงินดำ
            var bar = new ScrollView(ScrollViewMode.Horizontal);
            bar.AddToClassList("cc-filter-scroll");
            bar.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            bar.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            sheet.Top.Add(bar);
            void Chips()
            {
                bar.Clear();
                foreach (var r in new[] { "" }.Concat(C.Regions))
                {
                    var id = r;
                    var chip = Chip(r == "" ? T("cc.all") : T("cc.region.short." + r), only == r, () =>
                    {
                        only = id;
                        Chips();
                        Fill(query);
                        sheet.Body.scrollOffset = Vector2.zero;
                    });
                    bar.Add(chip);
                }
            }
            Chips();
            Fill("");
        }

        void OpenLgbtq()
        {
            var sheet = new Sheet(_root, T("cc.lgbtq.title"));
            void Pick(string id)
            {
                string oldGender = _c.gender, oldLgbtq = _c.lgbtq;
                _c.lgbtq = id;
                _c.pronoun = R.DefaultPronoun(_c);
                CreationMatch.UniformFollowsGender(_c, oldGender, oldLgbtq);
                sheet.Close();
                RefreshContent();
            }
            // แถวแรก: ไม่ระบุ (LGBTQ+ ไม่บังคับ)
            sheet.Body.Add(Sheet.Row(T("cc.lgbtq.none"), null, !_c.IsLgbtq, () => Pick("")));
            // ตัวเลือกที่ใช้กับเพศกำเนิดนี้ได้เท่านั้น (เช่น ผู้หญิงข้ามเพศมีเฉพาะเพศกำเนิดชาย)
            foreach (var id in C.LgbtqFor(_c.gender))
            {
                var pick = id;
                var row = Sheet.Row(T("cc.lgbtq." + id), T("cc.lgbtq.desc." + id), _c.lgbtq == id, () => Pick(pick));
                // ทั้งแถวเป็นธงของเพศนั้น ตัวอักษรกับติ๊กใช้สีตัดกับพื้นแต่ละตำแหน่ง
                var flag = C.LgbtqFlags[id];
                var ink = InkOn(flag[1]);
                row.AddToClassList("flag-row");
                row.Insert(0, Flag(flag, "cc-row-flag"));
                row.Query<Label>().ForEach(l => l.style.color = ink);
                row.Query<LineIcon>().ForEach(i => i.style.color = InkOn(flag[2]));
                sheet.Body.Add(row);
            }
        }

        /// <summary>ตั้งสรรพนามเอง: ช่องพิมพ์กับปุ่มตกลง ปิดด้วย × หรือแตะพื้นหลัง = ไม่เปลี่ยน</summary>
        void OpenCustomPronoun()
        {
            var sheet = new Sheet(_root, T("cc.pronoun.custom.title"));
            sheet.Top.Add(Text(T("cc.pronoun.custom.note"), "cc-note"));
            string value = _c.customPronoun;
            var field = Field(value, T("cc.pronoun.custom.hint"), v => value = v);
            field.maxLength = C.CustomPronounMax;
            field.AddToClassList("cc-sheet-search");
            sheet.Top.Add(field);
            var ok = Box("cc-btn-primary", "cc-sheet-ok");
            ok.Add(Text(T("cc.ok"), "cc-btn-primary-label", "bold"));
            Tap(ok, () =>
            {
                value = (value ?? "").Trim();
                if (value == "")
                {
                    field.Focus();
                    return;
                }
                _c.customPronoun = value;
                _c.pronoun = C.CustomPronoun;
                sheet.Close();
                RefreshContent();
            });
            sheet.Top.Add(ok);
            field.schedule.Execute(() => field.Focus()).StartingIn(380);
        }

        void OpenOtherReligions()
        {
            var sheet = new Sheet(_root, T("cc.rel.more"));
            foreach (var id in C.OtherReligions)
            {
                var pick = id;
                var row = Sheet.Row(T("cc.rel." + id), T("cc.rel.desc." + id), _c.religion == id, () =>
                {
                    sheet.Close();
                    SetReligion(pick);
                }, Icon(ReligionIcon(id), "cc-religion-icon"));
                row.AddToClassList("cc-religion-row");
                sheet.Body.Add(row);
            }
        }

        void OpenJob(FamilyMember member)
        {
            var sheet = new Sheet(_root, F("cc.f.job", T("cc.fam." + member.member)));
            var jobMatch = CreationMatch.For(_c, "job." + member.member);
            void Fill(string q)
            {
                sheet.Body.Clear();
                q = (q ?? "").Trim().ToLowerInvariant();
                // อาชีพที่เข้ากับสมาชิกคนนี้ขึ้นก่อน (เช่น พี่สาวเห็นนักเรียนนักศึกษาแรก #259) แล้วเรียงตามชื่อ
                foreach (var job in C.Jobs.OrderByDescending(j => jobMatch.Score(j.id)).ThenBy(j => T("cc.job." + j.id)))
                {
                    if (q != "" && !T("cc.job." + job.id).ToLowerInvariant().Contains(q)) continue;
                    var j = job;
                    string income = j.income > 0 ? T("cc.income." + j.income) : T("cc.income.0");
                    var row = Sheet.Row(T("cc.job." + j.id), T("cc.job.desc." + j.id), member.job == j.id, () =>
                    {
                        member.job = j.id;
                        member.income = j.income;
                        sheet.Close();
                        RefreshContent();
                    }, Icon(JobIcon(j.id), "cc-religion-icon"));
                    row.AddToClassList("cc-job-row");
                    var tag = Text(income, "cc-job-income");
                    int idx = row.childCount - (member.job == j.id ? 1 : 0);
                    row.Insert(idx, tag);
                    sheet.Body.Add(row);
                }
                if (sheet.Body.childCount == 0) sheet.Body.Add(Text(T("cc.empty"), "cc-note", "center"));
            }
            sheet.AddSearch(T("cc.search"), Fill);
            Fill("");
        }

        static LineIconKind JobIcon(string id)
        {
            switch (id)
            {
                case "teacher": return LineIconKind.Book;
                case "teacher_here": return LineIconKind.School;
                case "lecturer":
                case "student": return LineIconKind.GraduationCap;
                case "business_owner":
                case "civil_servant":
                case "local_politician":
                case "office_worker": return LineIconKind.Briefcase;
                case "merchant":
                case "shop_owner":
                case "store_staff": return LineIconKind.Store;
                case "police":
                case "soldier":
                case "security_guard": return LineIconKind.Shield;
                case "doctor":
                case "nurse":
                case "pharmacist":
                case "dentist":
                case "vet": return LineIconKind.MedicalCross;
                case "engineer": return LineIconKind.Gear;
                case "programmer": return LineIconKind.Code;
                case "accountant":
                case "bank_staff": return LineIconKind.Calculator;
                case "lawyer": return LineIconKind.Scale;
                case "factory_worker":
                case "laborer":
                case "mechanic":
                case "construction": return LineIconKind.Wrench;
                case "farmer": return LineIconKind.Sprout;
                case "fisher": return LineIconKind.Fish;
                case "rider":
                case "motorbike_taxi": return LineIconKind.Bike;
                case "taxi_driver": return LineIconKind.Car;
                case "cook":
                case "restaurant_owner": return LineIconKind.Utensils;
                case "barber": return LineIconKind.Scissors;
                case "designer":
                case "artist":
                case "architect": return LineIconKind.Palette;
                case "musician": return LineIconKind.MusicNote;
                case "influencer":
                case "journalist": return LineIconKind.Mic;
                case "pilot":
                case "flight_attendant": return LineIconKind.Plane;
                case "scientist": return LineIconKind.Flask;
                case "tour_guide":
                case "hotel_staff": return LineIconKind.Globe;
                case "athlete": return LineIconKind.Trophy;
                case "homemaker": return LineIconKind.Home;
                case "unemployed": return LineIconKind.Clock;
                default: return LineIconKind.Briefcase;
            }
        }

        // ================= แท็บ 2: รูปลักษณ์หน้าตา =================

        void BuildLooks()
        {
            // id เก่าที่เป็นชื่อส่วน (เช่นจากเครื่องมือทดสอบ) → หน้าที่มีส่วนนั้น
            if (!C.LookPages.Any(p => p.id == _part))
                _part = C.LookPages.FirstOrDefault(p => p.parts.Contains(_part)).id ?? "face";
            var page = C.LookPages.First(p => p.id == _part);

            // หน้าที่มีส่วนเดียว ชื่อส่วนอยู่บนแท็บแล้ว ไม่ต้องมีหัวข้อซ้ำ · หน้าหลายส่วนมีหัวข้อทุกกรอบ
            bool titled = page.parts.Length > 1;
            foreach (var id in page.parts)
                _content.Add(BuildPartGroup(C.Parts.First(p => p.id == id), titled));
        }

        // พื้นที่ซูมของภาพตัวอย่างแต่ละส่วน (ตาราง 200 x 200 ของ ChibiView) · ไม่มีในนี้ = เห็นทั้งตัว (หุ่น ส่วนสูง)
        static readonly Dictionary<string, Rect> PartCrops = new Dictionary<string, Rect>
        {
            ["eyes"] = new Rect(62, 64, 76, 76),
            ["brows"] = new Rect(62, 52, 76, 76),
            ["nose"] = new Rect(70, 80, 60, 60),
            ["mouth"] = new Rect(70, 90, 60, 60),
            ["marks"] = new Rect(54, 70, 92, 92),
        };

        /// <summary>
        /// หัวกรอบ: ชื่อซ้าย ปุ่มตัวอักษร "ปรับแต่ง" สีเขียวเข้มขวาบน (#258) กดแล้วกางแถบใต้แถวตัวอย่าง ตอนกางอยู่เปลี่ยนเป็น "เสร็จ"
        /// tuneKey = null คือไม่มีปุ่ม (ยังไม่ได้เลือกของ หรือส่วนที่แถบอยู่ใต้แถวตลอด) · beforeToggle จำระยะเลื่อนแถวก่อนสร้างหน้าใหม่
        /// </summary>
        VisualElement GroupHead(string title, string tuneKey, Action beforeToggle = null, string anchorName = null)
        {
            var head = Box("cc-group-head");
            head.Add(Text(title ?? "", "cc-group-title", "bold"));
            if (tuneKey == null) return head;
            bool open = _tuneOpen.Contains(tuneKey);
            var link = Box("cc-tune-link");
            link.Add(Text(T(open ? "cc.tune.done" : "cc.tune"), "cc-tune-link-label", "bold"));
            Tap(link, () =>
            {
                beforeToggle?.Invoke();
                if (!_tuneOpen.Remove(tuneKey)) _tuneOpen.Add(tuneKey);
                RefreshContent(anchorName: anchorName);
            });
            head.Add(link);
            return head;
        }

        // ส่วนที่ไม่มีช่องปรับแต่ง: แถบเลื่อนอยู่ใต้แถวตัวอย่างตลอด (สีผิว โครงหน้า ส่วนสูง)
        static readonly HashSet<string> DirectParts = new HashSet<string> { "skin", "face", "height" };

        // ภาพตัวอย่าง Preset ในหน้ารูปลักษณ์ที่เปิดอยู่: ลากแถบเลื่อนส่วนอื่นแล้ววาดใหม่ตาม (ส่วนที่ไม่ใช่ Preset นั้นเป็นค่าปัจจุบัน)
        readonly List<(ChibiView view, C.Part part, int index)> _presetViews = new List<(ChibiView, C.Part, int)>();

        /// <summary>
        /// กรอบของส่วนรูปลักษณ์ แบบเดียวกับกรอบทรงผม: แถวภาพตัวอย่าง Preset (ตัวละครคนนี้ใช้ Preset นั้น ซูมที่ส่วนนั้น)
        /// แตะเลือก · ปุ่ม "ปรับแต่ง" ขวาบนของกรอบ กดแล้วกางแถบเลื่อนกับสี (ตา ปาก) · ลากแถบแล้วไม่มี Preset ไหนถูกเลือก
        /// </summary>
        VisualElement BuildPartGroup(C.Part part, bool titled)
        {
            var g = Box("cc-group");
            // สีผิว โครงหน้า ส่วนสูง ไม่มีปุ่มปรับแต่ง แถบเลื่อนอยู่ใต้แถวตลอด
            bool direct = DirectParts.Contains(part.id);
            bool open = direct || _tuneOpen.Contains(part.id);
            if (titled || !direct) g.Add(GroupHead(titled ? T("cc.part." + part.id) : "", direct ? null : part.id));

            int current = _c.looks.PresetOf(part.id);
            var strip = new CcHStrip(0f);
            for (int i = 0; i < part.presetIds.Length; i++)
            {
                int idx = i;
                bool selected = current == i;
                var cell = Box("cc-hair-cell");
                var tile = Box("cc-hair-tile");
                tile.EnableInClassList("selected", selected);
                var view = new ChibiView { Data = _c.WithPreset(part, i), Animate = false };
                if (PartCrops.TryGetValue(part.id, out var crop)) view.Crop = crop;
                else if (part.id == "build") view.ScenePortrait = true;
                else if (part.id != "height") view.HeadOnly = true;
                view.AddToClassList("cc-hair-view");
                _presetViews.Add((view, part, i));
                tile.Add(view);
                cell.Add(tile);
                cell.Add(Text(T($"cc.preset.{part.id}.{part.presetIds[i]}"), "cc-hair-name", selected ? "bold" : "medium"));
                Tap(cell, () =>
                {
                    if (strip.Dragged) return;   // เพิ่งลากแถว ไม่ใช่การแตะ
                    _c.looks.ApplyPreset(part, idx);
                    RefreshContent();
                });
                strip.Row.Add(cell);
            }
            g.Add(strip);
            if (!open) return g;

            var more = Box("cc-hair-more");
            var tune = Box("cc-hair-tune");
            foreach (var key in part.sliders)
            {
                var k = key;
                tune.Add(SliderRow(T("cc.slider." + k), _c.looks.Get(k), () => SliderValue(k), v =>
                {
                    _c.looks.Set(k, v);
                    _c.looks.SetPreset(part.id, -1);
                    strip.Query(className: "cc-hair-tile").ForEach(t => t.RemoveFromClassList("selected"));
                    strip.Query<Label>(className: "cc-hair-name").ForEach(l =>
                    {
                        l.RemoveFromClassList("bold");
                        l.AddToClassList("medium");
                    });
                    UpdatePreview();
                }));
            }
            more.Add(tune);

            // สีตาและสีริมฝีปาก: แถวสีให้แตะเลือก ต่อจากแถบเลื่อน
            if (part.id == "eyes")
                more.Add(CustomColors(T("cc.sec.eyeColor"), C.EyeColors.Select(e => (e.id, e.hex)).ToList(),
                    () => _c.eyeColor, v => _c.eyeColor = v, C.EyeHex, id => T("cc.eyeColor." + id), R.EyeColorBreaks, "eyes"));
            else if (part.id == "mouth")
                more.Add(ColorGroup("lipColor", C.LipColors, _c.lipColor, id =>
                {
                    _c.lipColor = id;
                    // สีจางจนมองไม่เห็น: ดันให้เห็นสีที่เพิ่งเลือก
                    if (_c.looks.Get("lips") < 0.2f)
                    {
                        _c.looks.Set("lips", 0.5f);
                        _c.looks.SetPreset(part.id, -1);
                    }
                }));
            g.Add(more);
            return g;
        }

        /// <summary>
        /// แถวแถบเลื่อน: ชื่อซ้าย ค่าขวา แถบด้านล่าง · ค่าที่แสดงอัปเดตทุกครั้งที่ลาก
        /// warn คืน true เมื่อค่าผิดระเบียบ ข้อความค่าจะเป็นสีเตือน
        /// </summary>
        VisualElement SliderRow(string label, float value, Func<string> valueText, Action<float> onChange, Func<bool> warn = null)
        {
            var line = Box("cc-slider-row");
            var head = Box("cc-slider-head");
            head.Add(Text(label, "cc-slider-name", "medium"));
            var val = Text("", "cc-slider-value");
            void Paint()
            {
                val.text = valueText();
                bool w = warn != null && warn();
                val.EnableInClassList("cc-warn-value", w);
            }
            Paint();
            head.Add(val);
            line.Add(head);
            var s = new CcSlider(value);
            s.Changed += v =>
            {
                onChange(v);
                Paint();
            };
            line.Add(s);
            return line;
        }

        string SliderValue(string key)
        {
            if (key == "height") return F("cc.height.cm", _c.HeightCm);
            if (key == "mole" && _c.looks.Get("mole") <= 0.04f) return T("cc.none");
            if (key == "lips" && _c.looks.Get("lips") <= 0.02f) return T("cc.none");
            return Mathf.RoundToInt(_c.looks.Get(key) * 100f).ToString();
        }

        // ================= แท็บ 3: การแต่งกาย =================

        void BuildOutfit()
        {
            if (R.BreaksRules(_c)) _content.Add(Text(T("cc.breaks.note"), "cc-warn-note", "cc-outfit-warning"));
            _content.Add(BuildHairGroup());

            _c.ApplySchoolUniform();
            var uniform = Box("cc-group", "cc-outfit-group");
            uniform.name = "outfit.shirt";
            uniform.Add(Text(T("cc.sec.shirt"), "cc-group-title", "bold"));
            uniform.Add(Segmented(_c.UniformOptions.Select(id => (id, T("cc.shirt." + id))).ToList(),
                _c.shirt, id =>
                {
                    _c.SetItem("shirt", id);
                    RefreshContent(anchorName: uniform.name);
                }));
            _content.Add(uniform);

            if (_wardrobe)
                _content.Add(BuildItemGroup("sweater", T("cc.sec.sweater"),
                    Ordered("sweater", "sweater", C.Sweaters.Select(w => w.id)),
                    id => T("cc.sweater." + id), id => R.DressViolation(_c.school?.DressCode, "sweater", id)));

            foreach (var (slot, items) in C.AccessorySlots)
            {
                _content.Add(BuildItemGroup(slot, T("cc.slot." + slot), Ordered(slot, slot, items.Select(i => i.id)),
                    id => T($"cc.acc.{slot}.{id}"), id => R.DressViolation(_c.school?.DressCode, slot, id)));
            }
        }

        // พื้นที่ซูมของภาพตัวอย่างเครื่องแต่งกาย (ตาราง 200 x 200 ของ ChibiView)
        static readonly Dictionary<string, Rect> ItemCrops = new Dictionary<string, Rect>
        {
            ["head"] = new Rect(18, -8, 164, 164),
            ["glasses"] = new Rect(57, 51, 86, 86),
            ["neck"] = new Rect(55, 122, 90, 90),
            ["ears"] = new Rect(30, 48, 140, 140),
            ["sweater"] = new Rect(10, 98, 180, 180),
        };

        /// <summary>
        /// กรอบเครื่องแต่งกายหนึ่งช่อง (#257) แบบเดียวกับหน้าใบหน้า: แถวภาพตัวอย่างตัวละครคนนี้ใส่ของแต่ละชิ้น ซูมที่ช่องนั้น
        /// แตะเลือก ใต้ภาพบอกชื่อ ผิดระเบียบ หรือเข้ากับคุณ (#259) · รายละเอียดที่ไม่เข้ากันอยู่กลางบนของกรอบ
        /// ปุ่ม "ปรับแต่ง" ขวาบนของกรอบ ขึ้นเมื่อใส่ของอยู่แล้วเท่านั้น (เฉพาะช่องใน TunableSlots) กดแล้วกางแถบขนาดกับสีของชิ้นที่ใส่อยู่
        /// </summary>
        VisualElement BuildItemGroup(string slot, string title, List<string> ids, Func<string, string> name, Func<string, bool> breaks)
        {
            var g = Box("cc-group", "cc-outfit-group");
            g.name = "outfit." + slot;

            const float step = 84f;   // ช่องกว้าง 76 + ห่าง 8
            string cur = _c.Item(slot);
            var match = CreationMatch.For(_c, slot);
            float start = _stripX.TryGetValue(slot, out var x) ? x : Mathf.Max(0f, ids.IndexOf(cur) * step - 127f);
            var strip = new CcHStrip(start, showScrollHint: true);
            strip.OffsetChanged += v => _stripX[slot] = v;
            foreach (var id in ids)
            {
                var iid = id;
                bool selected = iid == cur;
                var cell = Box("cc-hair-cell");
                var tile = Box("cc-hair-tile");
                tile.EnableInClassList("selected", selected);
                var view = new ChibiView { Data = _c.WithItem(slot, iid), Animate = false, Crop = ItemCrops[slot] };
                view.AddToClassList("cc-hair-view");
                _liveViews.Add(view);
                tile.Add(view);
                cell.Add(tile);
                cell.Add(Text(name(iid), "cc-hair-name", selected ? "bold" : "medium"));
                AddMatchLabel(cell, match, iid, breaks(iid));
                Tap(cell, () =>
                {
                    if (strip.Dragged) return;   // เพิ่งลากแถว ไม่ใช่การแตะ
                    _c.SetItem(slot, iid);
                    _stripX[slot] = strip.Offset;
                    RefreshContent(anchorName: g.name);
                });
                strip.Row.Add(cell);
            }

            string key = "item." + slot;
            bool tunable = C.TunableSlots.Contains(slot) && cur != "none";
            bool open = tunable && _tuneOpen.Contains(key);
            g.Add(GroupHead(title, tunable ? key : null, () => _stripX[slot] = strip.Offset, g.name));
            AddMatchNote(g, match, cur, name(cur));
            g.Add(strip);
            if (!open) return g;

            var more = Box("cc-hair-more");
            var tune = Box("cc-hair-tune");
            tune.Add(SliderRow(T("cc.itemSize." + slot), _c.ItemSize(slot, cur),
                () => Mathf.RoundToInt(_c.ItemSize(slot, cur) * 100f).ToString(),
                v =>
                {
                    _c.SetItemSize(slot, cur, v);
                    UpdatePreview();
                }));
            more.Add(tune);

            // แถวสีของช่องนี้ (สีตั้งต้นของชิ้นอยู่ในแถวเสมอ) + กำหนดสีเอง · สีที่ชอบขึ้นก่อน สีที่ไม่ชอบอยู่ท้าย (#259)
            var palette = C.SlotPalette[slot].ToList();
            string def = C.ItemDefaultColor(slot, cur);
            if (!palette.Contains(def)) palette.Insert(0, def);
            palette = CreationMatch.For(_c, "itemcolor").Order(palette);
            more.Add(CustomColors(T("cc.sec.itemColor"), palette.Select(p => (p, C.ItemHex(p))).ToList(),
                () => _c.ItemColor(slot, cur), v => _c.SetItemColor(slot, cur, v), C.ItemHex,
                p => T("cc.itemColor." + p), null, key));
            g.Add(more);
            return g;
        }

        /// <summary>
        /// กรอบทรงผม (#255): ตัวกรอง ทั้งหมด ชาย หญิง → แถวตัวอย่างทรงผมเลื่อนแนวนอน แตะเลือก · ปุ่ม "ปรับแต่ง" ขวาบนของกรอบ (#258)
        /// กดแล้วกรอบกางลง เห็นแถบปรับทรงของทรงที่เลือกกับสีผม · ผ้าคลุมผมบังผมอยู่ = มีแค่ข้อความบอก
        /// </summary>
        VisualElement BuildHairGroup()
        {
            var g = Box("cc-group", "cc-outfit-group");
            g.name = "outfit.hair";
            if (_c.head == "hijab" || _c.head == "patka")
            {
                g.Add(Text(T("cc.sec.hair"), "cc-group-title", "bold"));
                g.Add(Text(T("cc.hair.covered"), "cc-note"));
                return g;
            }
            CcHStrip strip = null;
            g.Add(GroupHead(T("cc.sec.hair"), "hair", () => _hairStripX = strip.Offset, g.name));

            var filter = Segmented(new List<(string id, string label)>
            {
                ("all", T("cc.all")), ("male", T("cc.gender.male")), ("female", T("cc.gender.female")),
            }, _hairFilter, id =>
            {
                _hairFilter = id;
                _hairStripX = -1f;   // เลื่อนแถวกลับไปหาทรงที่เลือก (ถ้าอยู่ในตัวกรองนี้)
                RefreshContent(anchorName: g.name);
            });
            filter.AddToClassList("cc-hair-filter");
            g.Add(filter);

            // แถวตัวอย่าง: ภาพตัวละครคนนี้ใส่ทรงนั้น ตัวที่เลือกมีขอบน้ำเงินดำ · ทรงในกลุ่มการแต่งกายของคุณขึ้นก่อน (#259)
            const float step = 84f;   // ช่องกว้าง 76 + ห่าง 8
            var match = CreationMatch.For(_c, "hair");
            var ids = Ordered("hair." + _hairFilter, "hair", C.HairFor(_hairFilter));
            float start = _hairStripX >= 0f ? _hairStripX : Mathf.Max(0f, ids.IndexOf(_c.hair) * step - 127f);
            strip = new CcHStrip(start, showScrollHint: true);
            strip.OffsetChanged += x => _hairStripX = x;
            foreach (var id in ids)
            {
                var hid = id;
                bool selected = hid == _c.hair;
                var cell = Box("cc-hair-cell");
                var tile = Box("cc-hair-tile");
                tile.EnableInClassList("selected", selected);
                var view = new ChibiView { Data = _c.WithHair(hid), HairTile = true, Animate = false };
                view.AddToClassList("cc-hair-view");
                tile.Add(view);
                cell.Add(tile);
                cell.Add(Text(T("cc.hair." + hid), "cc-hair-name", selected ? "bold" : "medium"));
                bool breaks = R.DressViolation(_c.school?.DressCode, "hair", hid) || (selected && R.HairTooLong(_c));
                AddMatchLabel(cell, match, hid, breaks);
                Tap(cell, () =>
                {
                    if (strip.Dragged) return;   // เพิ่งลากแถว ไม่ใช่การแตะ
                    _c.hair = hid;
                    _hairStripX = strip.Offset;
                    RefreshContent(anchorName: g.name);
                });
                strip.Row.Add(cell);
            }
            AddMatchNote(g, match, _c.hair, T("cc.hair." + _c.hair));
            g.Add(strip);

            if (_tuneOpen.Contains("hair"))
            {
                var more = Box("cc-hair-more");
                var tune = Box("cc-hair-tune");
                foreach (var key in C.HairSliders[_c.hair])
                {
                    var k = key;
                    bool isLength = k == "length";
                    tune.Add(SliderRow(T("cc.hairSlider." + k), _c.HairTune(k),
                        () => Mathf.RoundToInt(_c.HairTune(k) * 100f) + (isLength && R.HairTooLong(_c) ? "  " + T("cc.breaks") : ""),
                        v =>
                        {
                            _c.SetHairTune(k, v);
                            UpdatePreview();
                        },
                        isLength ? () => R.HairTooLong(_c) : (Func<bool>)null));
                }
                more.Add(tune);
                more.Add(BuildHairColors());
                g.Add(more);
            }
            return g;
        }

        /// <summary>
        /// สีผมในกรอบที่กางออก (#255): 3 สีโทนดำ + ปุ่ม "กำหนดสีเอง" · สีที่กำหนดเองเก็บเป็นรหัส "#RRGGBB" ใน hairColor
        /// </summary>
        VisualElement BuildHairColors() =>
            CustomColors(T("cc.sec.hairColor"), C.HairPresetColors.Select(id => (id, C.HairHex(id))).ToList(),
                () => _c.hairColor, v => _c.hairColor = v, C.HairHex, id => T("cc.hairColor." + id),
                id => R.DressViolation(_c.school?.DressCode, "hairColor", id), "hair");

        /// <summary>
        /// แถวสีแบบสีผม (#255): หัวข้อกับชื่อสีที่ใช้อยู่ (สีที่กำหนดเองแสดงรหัสสี) → วงสีให้แตะ + ปุ่ม "กำหนดสีเอง"
        /// กดแล้วมีแถบ 3 แกนสีกับช่องกรอกรหัสสี · ลากแถบแล้วอัปเดตภาพกับชื่อสีทันที ไม่สร้างหน้าใหม่
        /// ใช้กับสีผม สีตา สีเครื่องแต่งกาย · breaks = null คือสีไม่มีผลกับระเบียบ · openKey = ชื่อที่จำว่าเปิดแถบกำหนดสีอยู่
        /// </summary>
        VisualElement CustomColors(string title, IList<(string id, string hex)> presets, Func<string> get, Action<string> set,
            Func<string, string> hexOf, Func<string, string> presetName, Func<string, bool> breaks, string openKey)
        {
            var box = Box("cc-hair-colors");
            string current = get();
            bool custom = !presets.Any(p => p.id == current);

            var head = Box("cc-slider-head");
            head.Add(Text(title, "cc-slider-name", "medium"));
            var name = Text("", "cc-slider-value");
            head.Add(name);
            box.Add(head);

            void PaintName()
            {
                string v = get();
                bool br = breaks != null && breaks(v);
                string label = presets.Any(p => p.id == v) ? presetName(v) : hexOf(v).ToUpperInvariant();
                name.text = br ? label + "  " + T("cc.breaks") : label;
                name.EnableInClassList("cc-warn-value", br);
            }
            PaintName();

            var row = Box("cc-hair-swatches");
            foreach (var p in presets)
            {
                var pid = p.id;
                var sw = Box("cc-swatch");
                sw.style.backgroundColor = ChibiView.Hex(p.hex);
                sw.EnableInClassList("selected", current == pid);
                Tap(sw, () =>
                {
                    set(pid);
                    _colorOpen.Remove(openKey);
                    RefreshContent();
                });
                row.Add(sw);
            }
            row.Add(Chip(T("cc.hair.customColor"), custom, () =>
            {
                // เริ่มจากสีที่ใช้อยู่ ไม่ให้สีเปลี่ยนเองตอนกดเปิด · กดซ้ำตอนเปิดอยู่ = ปิดตัวเลือก คงสีไว้
                if (!custom)
                {
                    set(hexOf(current));
                    _colorOpen.Add(openKey);
                }
                else if (!_colorOpen.Remove(openKey)) _colorOpen.Add(openKey);
                RefreshContent();
            }));
            box.Add(row);

            if (custom && _colorOpen.Contains(openKey))
                box.Add(new CcColorPicker(hexOf(current), hex =>
                {
                    set(hex);
                    PaintName();
                    UpdatePreview();
                }));
            return box;
        }

        /// <summary>
        /// แถวเลือกสีแบบวงสีในกรอบปรับแต่งที่กางออก (คั่นจากแถบเลื่อนด้วยเส้นบาง แบบสีผม)
        /// หัวข้อ cc.sec.{key} ชื่อสีที่เลือก cc.{key}.{id} สีผิดระเบียบมีป้ายต่อท้าย · ใช้กับสีริมฝีปาก
        /// </summary>
        VisualElement ColorGroup(string key, IList<(string id, string hex, bool breaksRule)> items, string selected, Action<string> pick)
        {
            var colors = Box("cc-swatches");
            foreach (var item in items)
            {
                var sw = Box("cc-swatch");
                sw.style.backgroundColor = ChibiView.Hex(item.hex);
                sw.EnableInClassList("selected", selected == item.id);
                var id = item.id;
                Tap(sw, () =>
                {
                    pick(id);
                    RefreshContent();
                });
                colors.Add(sw);
            }
            var sel = items.FirstOrDefault(i => i.id == selected);
            var box = Box("cc-hair-colors");
            var head = Box("cc-slider-head");
            head.Add(Text(T("cc.sec." + key), "cc-slider-name", "medium"));
            if (sel.id != null)
                head.Add(Text(T($"cc.{key}.{sel.id}") + (sel.breaksRule ? "  " + T("cc.breaks") : ""), sel.breaksRule ? "cc-warn-text" : "cc-slider-value"));
            box.Add(head);
            box.Add(colors);
            return box;
        }

        // ================= ระบบจับคู่ตัวเลือก (#259 · CreationMatch) =================

        // ลำดับของในแถวและรายการ คิดครั้งเดียวต่อการเปิดแท็บ ระหว่างแตะจึงไม่สลับตำแหน่ง · ล้างเมื่อเปลี่ยนแท็บหรือสุ่ม
        readonly Dictionary<string, List<string>> _orders = new Dictionary<string, List<string>>();

        /// <summary>ลำดับของกลุ่มนี้: "ไม่มี" อยู่แรก ของที่เข้ากันขึ้นก่อน ของที่ขัดอยู่ท้าย · key ต้องต่างกันเมื่อรายการต่างกัน (เช่น ตัวกรองทรงผม)</summary>
        List<string> Ordered(string key, string group, IEnumerable<string> ids)
        {
            if (_orders.TryGetValue(key, out var list)) return list;
            return _orders[key] = CreationMatch.For(_c, group).Order(ids);
        }

        /// <summary>
        /// ป้ายใต้ภาพตัวอย่าง: ผิดระเบียบ (สีส้ม มีผลจริง) หรือเข้ากับคุณ (คะแนนถึงเกณฑ์)
        /// รายละเอียดของที่เลือกแล้วไม่เข้ากันอยู่กลางบนของกรอบ แทนการใส่ป้ายซ้ำใต้ภาพ
        /// </summary>
        static void AddMatchLabel(VisualElement cell, CreationMatch.View match, string id, bool breaks)
        {
            if (breaks) cell.Add(Text(T("cc.breaks"), "cc-warn-text"));
            else if (match.Suggested(id)) cell.Add(Text(T("cc.suggested"), "cc-hair-note"));
        }

        /// <summary>คำเตือนเบากลางบนของกรอบ: ของที่เลือกไว้ปกติเป็นของใคร · ไม่ขัด = ไม่เพิ่มอะไร</summary>
        static void AddMatchNote(VisualElement parent, CreationMatch.View match, string id, string itemName)
        {
            string key = match.WarnKey(id);
            if (key != null)
            {
                var note = MatchNote(F(key, itemName));
                note.AddToClassList("cc-outfit-match-note");
                parent.Add(note);
            }
        }

        /// <summary>แถวคำเตือนเบา: ไอคอนเส้นตัว i กับประโยคสีเทา · onTap = แตะแล้วพาไปที่ของชิ้นนั้น</summary>
        static VisualElement MatchNote(string text, Action onTap = null)
        {
            var row = Box("cc-fit-note");
            row.Add(Icon(LineIconKind.Info, "cc-fit-icon"));
            row.Add(Text(text, "cc-fit-text"));
            if (onTap != null)
            {
                row.AddToClassList("tappable");
                Tap(row, onTap);
            }
            return row;
        }

        /// <summary>ชื่อของที่เลือกไว้ในกลุ่มนั้น (ใช้กับข้อความเตือนที่มีชื่อของ เช่น เมนูอาหาร)</summary>
        static string MatchItemName(string group, string id)
        {
            switch (group)
            {
                case "hair": return T("cc.hair." + id);
                case "shirt": return T("cc.shirt." + id);
                case "sweater": return T("cc.sweater." + id);
                case "head":
                case "glasses":
                case "neck":
                case "ears":
                    return T($"cc.acc.{group}.{id}");
                default:
                    // like.{หมวด}
                    return T(C.ItemKey(group.Substring(group.IndexOf('.') + 1), id));
            }
        }

        /// <summary>
        /// บอกย้อนที่แท็บข้อมูลสังเขป: ของในแท็บอื่นที่ขัดกับศาสนา (religion = true) หรือเพศ (false)
        /// คำเตือนที่มาจากทั้งสองอย่างขึ้นใต้แถวศาสนาที่เดียว · แตะแล้วพาไปกรอบของชิ้นนั้น
        /// </summary>
        void AddBackNotes(VisualElement parent, bool religion)
        {
            foreach (var cf in CreationMatch.Conflicts(_c))
            {
                bool here = religion ? cf.fromReligion : cf.fromGender && !cf.fromReligion;
                if (!here) continue;
                var conflict = cf;
                parent.Add(MatchNote(F(cf.key, MatchItemName(cf.group, cf.id)),
                    () => JumpTo(conflict.tab, conflict.tab == 2 ? "outfit." + conflict.group : "personality.likes")));
            }
        }

        /// <summary>เปิดแท็บนั้นแล้วเลื่อนไปที่กรอบชื่อ anchor</summary>
        void JumpTo(int tab, string anchor)
        {
            ShowTab(tab, true);
            var target = _content.Q(anchor);
            if (target == null) return;
            EventCallback<GeometryChangedEvent> measured = null;
            measured = _ =>
            {
                target.UnregisterCallback(measured);
                _content.schedule.Execute(() => _content.ScrollTo(target));
            };
            target.RegisterCallback(measured);
        }

        // ================= แท็บ 4: ลักษณะนิสัย =================

        void BuildPersonality()
        {
            var help = Box("cc-group");
            help.Add(Text(T("cc.sec.helpers"), "cc-group-title", "bold"));
            help.Add(Text(T("cc.helpers.note"), "cc-note"));
            var row = Box("cc-guide-cards");
            void Card(string kind, string title, string value, Action open)
            {
                var card = Box("cc-guide-card");
                bool selected = !string.IsNullOrEmpty(value);
                card.EnableInClassList("selected", selected);
                card.Add(GuideIcon(kind, selected ? value : kind == "zodiac" ? "aries" : "A", false));
                card.Add(Text(title, "cc-guide-card-title", "bold"));
                card.Add(Text(selected ? kind == "zodiac" ? T("cc.zodiac." + value) : value : T("cc.guide.choose"),
                    "cc-guide-card-value"));
                Tap(card, open);
                row.Add(card);
            }
            Card("zodiac", T("cc.f.zodiac"), _c.Zodiac, OpenZodiac);
            Card("mbti", T("cc.f.mbti"), _c.mbti, OpenMbti);
            Card("blood", T("cc.f.blood"), _c.blood, OpenBlood);
            help.Add(row);
            _content.Add(help);

            // นิสัยที่เลือกแล้ว
            var traits = Box("cc-group");
            var th = Box("cc-group-head");
            th.Add(Text(T("cc.sec.traits"), "cc-group-title", "bold"));
            th.Add(Text(F("cc.traits.count", _c.traits.Count, C.MaxTraits), "cc-count", _c.traits.Count >= C.MinTraits ? "medium" : "warn"));
            traits.Add(th);
            if (_c.traits.Count == 0) traits.Add(Text(F("cc.traits.hint", C.MinTraits, C.MaxTraits), "cc-note"));
            foreach (var t in _c.traits.ToList())
            {
                var line = Box("cc-picked");
                var col = Box("cc-picked-text");
                col.Add(Text(T("cc.trait." + t), "cc-picked-name", "bold"));
                if (C.CoreTraits.Contains(t))
                {
                    col.Add(Text("+ " + T("cc.trait.pro." + t), "cc-pro"));
                    col.Add(Text("− " + T("cc.trait.con." + t), "cc-con"));
                }
                line.Add(col);
                var x = Box("cc-picked-x");
                x.Add(Icon(LineIconKind.Close, "cc-picked-x-icon"));
                var id = t;
                Tap(x, () =>
                {
                    _c.traits.Remove(id);
                    RefreshContent();
                });
                line.Add(x);
                traits.Add(line);
            }
            _content.Add(traits);

            // Horizontally scrollable capsule bar above the grouped trait panel.
            // ป้าย "แนะนำสำหรับคุณ" มาจากระบบจับคู่ตัวเลือก (#259): ตัวช่วยนิสัย นิสัยที่ไปด้วยกัน อาชีพและฐานะของครอบครัว
            // การ์ดไม่เรียงใหม่ ตารางยังเป็นกลุ่มย่อยตาม TraitGroups
            var traitMatch = CreationMatch.For(_c, "trait");
            if (!C.TraitCategories.Contains(_traitCat))
                _traitCat = C.TraitCategories.FirstOrDefault(cat => C.TraitsByCategory[cat].Any(traitMatch.Suggested)) ?? C.TraitCategories[0];
            var categories = new ScrollView(ScrollViewMode.Horizontal);
            categories.AddToClassList("cc-trait-tabs");
            categories.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            categories.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            float savedTabsX = _traitTabsX;
            categories.horizontalScroller.valueChanged += value => _traitTabsX = value;
            categories.RegisterCallback<GeometryChangedEvent>(RestoreTraitTabs);
            void RestoreTraitTabs(GeometryChangedEvent e)
            {
                categories.UnregisterCallback<GeometryChangedEvent>(RestoreTraitTabs);
                categories.schedule.Execute(() => categories.scrollOffset = new Vector2(savedTabsX, 0));
            }
            string[] categoryEmoji = { "💬", "📚", "💭", "⚖️", "🌿" };
            foreach (string cat in C.TraitCategories)
            {
                var button = Box("cc-trait-tab");
                button.EnableInClassList("selected", _traitCat == cat);
                var emoji = EmojiGlyph(categoryEmoji[Array.IndexOf(C.TraitCategories, cat)], "cc-trait-tab-emoji");
                button.Add(emoji);
                button.Add(Text(T("cc.traitcat.short." + cat), "cc-trait-tab-label", "medium"));
                button.tooltip = T("cc.traitcat." + cat);
                int picked = C.TraitsByCategory[cat].Count(_c.traits.Contains);
                if (picked > 0) button.Add(Text(picked.ToString(), "cc-trait-tab-count", "bold"));
                var catId = cat;
                Tap(button, () =>
                {
                    if (_traitCat == catId) return;
                    _traitCat = catId;
                    RefreshContent();
                });
                categories.Add(button);
            }
            _content.Add(categories);

            var panel = Box("cc-trait-panel");
            var panelHead = Box("cc-group-head");
            panelHead.Add(Text(T("cc.traitcat." + _traitCat), "cc-group-title", "bold"));
            panelHead.Add(Text(F("cc.picked.n", C.TraitsByCategory[_traitCat].Count(_c.traits.Contains)), "cc-count"));
            panel.Add(panelHead);
            foreach (var group in C.TraitGroups[_traitCat])
            {
                var section = Box("cc-trait-section");
                section.Add(Text(T("cc.traitgroup." + group.id), "cc-trait-section-title", "medium"));
                var grid = Box("cc-trait-grid");
                foreach (var t in group.items)
                {
                    bool sel = _c.traits.Contains(t);
                    string opp = sel ? null : R.OppositeOf(t, _c.traits);
                    bool full = !sel && _c.traits.Count >= C.MaxTraits;
                    var tid = t;
                    var card = Box("cc-trait-card");
                    card.EnableInClassList("selected", sel);
                    card.EnableInClassList("disabled", opp != null || full);
                    var cardHead = Box("cc-trait-card-head");
                    cardHead.Add(Text(T("cc.trait." + t), "cc-trait-card-name", "medium"));
                    if (sel) cardHead.Add(Icon(LineIconKind.Check, "cc-trait-card-check"));
                    card.Add(cardHead);
                    if (opp != null) card.Add(Text(F("cc.trait.conflict", T("cc.trait." + opp)), "cc-trait-card-note"));
                    else if (full) card.Add(Text(T("cc.traits.limit"), "cc-trait-card-note"));
                    else if (traitMatch.Suggested(t)) card.Add(Text(T("cc.traitcat.recommended"), "cc-trait-card-note"));
                    card.SetEnabled(opp == null && !full);
                    Tap(card, () =>
                    {
                        if (sel) _c.traits.Remove(tid);
                        else if (opp == null && !full) _c.traits.Add(tid);
                        else return;
                        RefreshContent();
                    });
                    grid.Add(card);
                }
                section.Add(grid);
                panel.Add(section);
            }
            _content.Add(panel);

            // ชอบ ไม่ชอบ 6 หมวด
            var likes = Box("cc-group", "cc-gap-top");
            likes.name = "personality.likes";   // ที่หมายเมื่อแตะคำเตือนเบาจากแท็บข้อมูลสังเขป (#259)
            var lh = Box("cc-group-head");
            lh.Add(Text(T("cc.sec.likes"), "cc-group-title", "bold"));
            likes.Add(lh);
            var tasteGrid = Box("cc-taste-grid");
            foreach (var cat in C.LikeCategories)
            {
                var tile = Box("cc-taste-tile");
                tile.Add(Text(T("cc.likecat." + cat), "cc-taste-title", "bold"));
                if (C.TasteOptionsEnabled)
                {
                    var taste = _c.Taste(cat);
                    tile.Add(Text(F("cc.like.n", taste.likes.Count, C.MaxLikes), "cc-taste-note"));
                    tile.Add(Text(F("cc.dislike.n", taste.dislikes.Count, C.MaxLikes), "cc-taste-note"));
                }
                else tile.Add(Text(T("cc.likes.pending"), "cc-taste-note"));
                var c = cat;
                Tap(tile, () => OpenTastes(c, true));
                tasteGrid.Add(tile);
            }
            likes.Add(tasteGrid);
            _content.Add(likes);
        }

        string Names(string cat, List<string> ids) =>
            ids.Count == 0 ? T("cc.likes.none") : string.Join(", ", ids.Select(i => T(C.ItemKey(cat, i))));

        VisualElement GuideIcon(string kind, string id, bool hero)
        {
            var box = Box("cc-guide-icon", hero ? "hero" : "small");
            if (kind == "blood") box.AddToClassList("blood");
            if (kind == "mbti") box.Add(Text("Aa", "cc-guide-monogram", "bold"));
            else
            {
                var icon = new GuidanceIcon(kind == "blood" ? "blood" : id);
                icon.AddToClassList("cc-guide-drawing");
                box.Add(icon);
                if (kind == "blood") box.Add(Text(id, "cc-guide-blood-letter", "bold"));
            }
            return box;
        }

        void DrawGuideDetails(VisualElement parent, string kind, string id)
        {
            parent.Clear();
            parent.Add(Text(T("cc.guide.desc." + kind + "." + id), "cc-guide-description"));
            parent.Add(Text(T("cc.guide.receives"), "cc-guide-traits-title", "bold"));
            var wrap = Box("cc-wrap", "cc-guide-traits");
            foreach (string trait in R.GuidanceTraits(kind, id))
                wrap.Add(Text(T("cc.trait." + trait), "cc-guide-trait", "medium"));
            parent.Add(wrap);
            parent.Add(Text(T("cc.guide.replace"), "cc-note"));
        }

        void OpenIconGuidance(string kind, string[] options, string initial)
        {
            string selected = options.Contains(initial) ? initial : options[0];
            var sheet = new Sheet(_root, T(kind == "zodiac" ? "cc.f.zodiac" : "cc.f.blood"),
                T("cc.guide.apply"), null, () =>
                {
                    R.ApplyGuidance(_c, kind, selected);
                    _traitCat = "recommended";
                    RefreshContent();
                });
            var title = Text("", "cc-guide-name", "bold");
            sheet.Body.Add(title);
            var hero = Box("cc-guide-hero");
            sheet.Body.Add(hero);
            var details = Box("cc-guide-details");
            sheet.Body.Add(details);
            var grid = Box("cc-guide-options");
            sheet.Body.Add(grid);
            void Draw()
            {
                title.text = kind == "zodiac" ? T("cc.zodiac." + selected) : F("cc.guide.blood.name", selected);
                hero.Clear();
                hero.Add(GuideIcon(kind, selected, true));
                DrawGuideDetails(details, kind, selected);
                grid.Clear();
                foreach (string id in options)
                {
                    string value = id;
                    var option = Box("cc-guide-option");
                    option.EnableInClassList("selected", selected == id);
                    option.Add(GuideIcon(kind, id, false));
                    if (kind == "zodiac") option.Add(Text(T("cc.zodiac." + id), "cc-guide-option-label"));
                    Tap(option, () => { selected = value; Draw(); });
                    grid.Add(option);
                }
            }
            Draw();
        }

        void OpenZodiac() => OpenIconGuidance("zodiac", C.Zodiac, _c.Zodiac);
        void OpenBlood() => OpenIconGuidance("blood", new[] { "A", "B", "O", "AB" }, _c.blood);

        void OpenMbti()
        {
            char[] letters = (C.Mbti.Contains(_c.mbti) ? _c.mbti : "INFP").ToCharArray();
            var sheet = new Sheet(_root, T("cc.f.mbti"), T("cc.guide.apply"), null, () =>
            {
                R.ApplyGuidance(_c, "mbti", new string(letters));
                _traitCat = "recommended";
                RefreshContent();
            });
            sheet.Panel.AddToClassList("cc-mbti-sheet");
            var name = Text(new string(letters), "cc-guide-name", "bold");
            sheet.Top.Add(name);
            sheet.Top.Add(Text(T("cc.guide.mbti.hint"), "cc-note", "cc-guide-hint"));

            // ปุ่มเข้าแบบทดสอบ อยู่ระหว่างคำแนะนำกับวงล้อ · มีคำตอบค้างอยู่ให้บอกว่าตอบไปแล้วกี่ข้อ
            var entry = Box("cc-pq-entry");
            void DrawEntry()
            {
                entry.Clear();
                entry.Add(Icon(LineIconKind.Pencil, "cc-pq-entry-icon"));
                var col = Box("cc-pq-entry-text");
                int answered = PersonalityQuiz.AnsweredCount(_pqAnswers);
                col.Add(Text(T(answered > 0 ? "cc.pq.resume" : "cc.pq.start"), "cc-pq-entry-title", "bold"));
                col.Add(Text(answered > 0 ? F("cc.pq.answered", answered, PersonalityQuiz.Count) : T("cc.pq.start.sub"),
                    "cc-pq-entry-sub"));
                entry.Add(col);
                entry.Add(Icon(LineIconKind.ChevronRight, "cc-pq-entry-chevron"));
            }
            DrawEntry();
            Tap(entry, () => OpenQuiz(sheet, new string(letters), DrawEntry));
            sheet.Top.Add(entry);

            var wheels = Box("cc-wheels");
            var band = Box("cc-wheel-band");
            band.pickingMode = PickingMode.Ignore;
            wheels.Add(band);
            sheet.Top.Add(wheels);
            var details = Box("cc-guide-details");
            sheet.Body.Add(details);
            string[] pairs = { "IE", "NS", "FT", "PJ" };
            for (int i = 0; i < pairs.Length; i++)
            {
                int column = i;
                string pair = pairs[i];
                var wheel = new CcWheel(pair.Select(c => c.ToString()).ToList(), pair.IndexOf(letters[i]));
                wheel.AddToClassList("cc-guide-wheel");
                wheel.Changed += index =>
                {
                    letters[column] = pair[index];
                    name.text = new string(letters);
                    DrawGuideDetails(details, "mbti", name.text);
                };
                wheels.Add(wheel);
            }
            DrawGuideDetails(details, "mbti", name.text);
        }

        /// <summary>
        /// แบบทดสอบ 50 ข้อ หน้าละ 5 ข้อ เปิดทับหน้าต่าง 16 บุคลิก · ปุ่ม "ต่อไป" ใช้ได้เมื่อตอบครบทั้งหน้า
        /// tieType = ไทป์ที่วงล้อแสดงอยู่ตอนเปิด ใช้ตัดสินด้านที่เสมอกันพอดี · onClosed วาดปุ่มเข้าแบบทดสอบใหม่
        /// </summary>
        void OpenQuiz(Sheet mbtiSheet, string tieType, Action onClosed)
        {
            var sheet = new Sheet(_root, T("cc.pq.title"), null, onClosed);
            sheet.Panel.AddToClassList("cc-pq-sheet");
            _pqPage = Mathf.Clamp(_pqPage, 0, PersonalityQuiz.Pages - 1);

            // หัว: ปุ่มย้อนหน้า (หน้าแรกซ่อน ปิดด้วยปุ่ม × ได้) · หน้าที่เท่าไร · แถบตอบไปแล้วกี่ข้อ
            var nav = Box("cc-pq-nav");
            var back = Box("cc-icon-btn");
            back.Add(Icon(LineIconKind.ChevronLeft, "cc-icon"));
            nav.Add(back);
            var pageLabel = Text("", "cc-pq-page", "medium");
            nav.Add(pageLabel);
            sheet.Top.Add(nav);
            var progress = Box("cc-pq-progress");
            var progressFill = Box("cc-pq-progress-fill");
            progress.Add(progressFill);
            sheet.Top.Add(progress);

            // ปุ่มล่างไม่ใช้ปุ่มตกลงของ Sheet เพราะปุ่มนั้นปิดหน้าต่างทุกครั้ง
            var next = Box("cc-btn-primary", "cc-sheet-ok");
            var nextLabel = Text("", "cc-btn-primary-label", "bold");
            next.Add(nextLabel);
            sheet.Panel.Add(next);

            void Refresh()
            {
                int answered = PersonalityQuiz.AnsweredCount(_pqAnswers);
                progressFill.style.width = Length.Percent(100f * answered / PersonalityQuiz.Count);
                bool last = _pqPage == PersonalityQuiz.Pages - 1;
                nextLabel.text = T(last ? "cc.pq.submit" : "cc.pq.next");
                next.EnableInClassList("disabled", !PersonalityQuiz.PageDone(_pqAnswers, _pqPage));
            }

            void DrawPage()
            {
                pageLabel.text = F("cc.pq.page", _pqPage + 1, PersonalityQuiz.Pages);
                back.style.visibility = _pqPage > 0 ? Visibility.Visible : Visibility.Hidden;
                sheet.Body.Clear();
                int first = _pqPage * PersonalityQuiz.PerPage;
                for (int i = first; i < first + PersonalityQuiz.PerPage; i++)
                {
                    int q = i;
                    var item = Box("cc-pq-item");
                    item.Add(Text(F("cc.pq.no", q + 1), "cc-pq-no"));
                    item.Add(Text(T(PersonalityQuiz.QuestionKey(q)), "cc-pq-question", "medium"));
                    var slider = new CcLevelSlider(PersonalityQuiz.Levels, _pqAnswers[q], true);
                    slider.Changed += level =>
                    {
                        _pqAnswers[q] = level;
                        Refresh();
                    };
                    item.Add(slider);
                    var ends = Box("cc-pq-ends");
                    ends.Add(Text(T("cc.pq.disagree"), "cc-pq-end"));
                    ends.Add(Text(T("cc.pq.agree"), "cc-pq-end"));
                    item.Add(ends);
                    sheet.Body.Add(item);
                }
                sheet.Body.scrollOffset = Vector2.zero;
                Refresh();
            }

            Tap(back, () =>
            {
                if (_pqPage == 0) return;
                _pqPage--;
                DrawPage();
            });
            Tap(next, () =>
            {
                if (!PersonalityQuiz.PageDone(_pqAnswers, _pqPage)) return;
                if (_pqPage < PersonalityQuiz.Pages - 1)
                {
                    _pqPage++;
                    DrawPage();
                    return;
                }
                // กันไว้: ถ้ายังมีหน้าที่ตอบไม่ครบ พากลับไปหน้านั้นแทนการส่ง
                if (PersonalityQuiz.AnsweredCount(_pqAnswers) < PersonalityQuiz.Count)
                {
                    _pqPage = PersonalityQuiz.FirstOpenPage(_pqAnswers);
                    DrawPage();
                    return;
                }
                ShowQuizResult(PersonalityQuiz.Score(_pqAnswers, tieType), sheet, mbtiSheet, DrawPage);
            });
            DrawPage();
        }

        /// <summary>
        /// กล่องผลขนาดตามเนื้อหากลางจอ: รูปตัวละคร · ไทป์ · คำอธิบาย · ความเข้ม 4 ด้าน · นิสัยที่ได้
        /// ปุ่ม "ใช้นิสัยชุดนี้" กับ "ทำใหม่" อยู่ใต้กล่อง · ใช้แล้วปิดแบบทดสอบและหน้าต่าง 16 บุคลิกทั้งหมด
        /// </summary>
        void ShowQuizResult(PersonalityQuiz.Result result, Sheet quizSheet, Sheet mbtiSheet, Action redrawQuiz)
        {
            SfxPlayer.Play(SfxId.Positive);
            var root = Box("cc-sheet-root");
            var scrim = Box("cc-sheet-scrim");
            root.Add(scrim);
            var area = Box("cc-pq-result-area");
            area.pickingMode = PickingMode.Ignore;
            var panel = Box("cc-pq-result");

            var card = Box("cc-pq-card");
            var photo = Box("cc-pq-photo");
            var face = new ChibiView { Data = _c, HeadOnly = true };
            face.AddToClassList("cc-sum-chibi");
            photo.Add(face);
            card.Add(photo);
            card.Add(Text(result.type, "cc-pq-type", "bold"));
            card.Add(Text(T("cc.guide.desc.mbti." + result.type), "cc-pq-desc"));

            var bars = Box("cc-pq-bars");
            foreach (var axis in result.axes)
            {
                bool leftWins = axis.winner == axis.left;
                var cell = Box("cc-pq-bar");
                var head = Box("cc-pq-bar-head");
                head.Add(Text(axis.left + " " + axis.leftPercent + "%", "cc-pq-bar-label", leftWins ? "bold" : "lose"));
                head.Add(Text(axis.right + " " + (100 - axis.leftPercent) + "%", "cc-pq-bar-label", leftWins ? "lose" : "bold"));
                cell.Add(head);
                // แถบเติมจากฝั่งที่ชนะ ยาวเท่าความเข้มของฝั่งนั้น
                var track = Box("cc-pq-bar-track");
                track.EnableInClassList("right", !leftWins);
                var fill = Box("cc-pq-bar-fill");
                fill.style.width = Length.Percent(axis.WinnerPercent);
                track.Add(fill);
                cell.Add(track);
                bars.Add(cell);
            }
            card.Add(bars);

            var traits = Box("cc-wrap", "cc-pq-traits");
            foreach (string trait in result.traits)
                traits.Add(Text(T("cc.trait." + trait), "cc-guide-trait", "medium"));
            card.Add(traits);
            panel.Add(card);

            var apply = Box("cc-pq-apply");
            apply.Add(Text(T("cc.guide.apply"), "cc-pq-apply-label", "bold"));
            panel.Add(apply);
            var again = Box("cc-pq-again");
            again.Add(Text(T("cc.pq.retake"), "cc-pq-again-label", "medium"));
            panel.Add(again);

            area.Add(panel);
            root.Add(area);
            _root.Add(root);

            Tween.Run(root, 0.32f, t => 1f - (1f - t) * (1f - t), t =>
            {
                scrim.style.opacity = t;
                panel.style.opacity = t;
                float s = 0.94f + 0.06f * t;
                panel.style.scale = new Scale(new Vector2(s, s));
            });

            bool closing = false;
            void Close(Action after)
            {
                if (closing) return;
                closing = true;
                after?.Invoke();
                Tween.Run(root, 0.16f, t => t * t, t =>
                {
                    scrim.style.opacity = 1f - t;
                    panel.style.opacity = 1f - t;
                }, root.RemoveFromHierarchy);
            }

            Tap(scrim, () => Close(null));
            Tap(apply, () => Close(() =>
            {
                R.ApplyQuiz(_c, result);
                _pqAnswers = PersonalityQuiz.NewAnswers();
                _pqPage = 0;
                _traitCat = "recommended";
                RefreshContent();
                quizSheet.Close();
                mbtiSheet.Close();
            }));
            Tap(again, () => Close(() =>
            {
                _pqAnswers = PersonalityQuiz.NewAnswers();
                _pqPage = 0;
                redrawQuiz();
            }));
        }

        void OpenTastes(string cat, bool likeSide)
        {
            var sheet = new Sheet(_root, T("cc.likecat." + cat), T("cc.ok"), () => RefreshContent());
            if (!C.TasteOptionsEnabled)
            {
                // A navigable shell only; opening or switching sides does not create data.
                void DrawEmpty(bool side)
                {
                    sheet.Top.Clear();
                    sheet.Top.Add(Segmented(new List<(string, string)>
                    {
                        ("like", T("cc.like")), ("dislike", T("cc.dislike"))
                    }, side ? "like" : "dislike", value => DrawEmpty(value == "like")));
                    sheet.Body.Clear();
                    sheet.Body.Add(Text(T("cc.likes.pending"), "cc-taste-empty"));
                }
                DrawEmpty(likeSide);
                return;
            }
            bool like = likeSide;
            void Draw()
            {
                sheet.Top.Clear();
                var t = _c.Taste(cat);
                sheet.Top.Add(Segmented(new List<(string, string)>
                {
                    ("like", F("cc.like.n", t.likes.Count, C.MaxLikes)),
                    ("dislike", F("cc.dislike.n", t.dislikes.Count, C.MaxLikes)),
                }, like ? "like" : "dislike", v =>
                {
                    like = v == "like";
                    Draw();
                }));
                var auto = Box("cc-link", "cc-link-center");
                auto.Add(Text(T("cc.likes.auto"), "cc-link-label", "medium"));
                Tap(auto, () =>
                {
                    R.AutoTastes(_c, _rng, cat);
                    Draw();
                });
                sheet.Top.Add(auto);

                var off = sheet.Body.scrollOffset;
                sheet.Body.Clear();
                var mine = like ? t.likes : t.dislikes;
                var other = like ? t.dislikes : t.likes;
                // ระบบจับคู่ตัวเลือก (#259): ส่วน "แนะนำสำหรับคุณ" = คะแนนบวกและไม่ขัด · ส่วน "ทั้งหมด" ของที่ขัดกับศาสนาอยู่ท้าย
                var match = CreationMatch.For(_c, (like ? "like." : "dislike.") + cat);
                var options = C.ItemsOf(cat);
                var recommended = options.Where(id => match.WarnKey(id) == null && match.Score(id) > 0)
                    .OrderByDescending(match.Score).ToList();
                var rest = match.Order(options.Where(id => !recommended.Contains(id)));

                // ของที่เลือกไว้ชิ้นแรกที่ขัดกับศาสนา: ประโยคเหตุผลบนสุดของรายการ
                string warned = mine.FirstOrDefault(id => match.WarnKey(id) != null);
                if (warned != null) sheet.Body.Add(MatchNote(F(match.WarnKey(warned), T(C.ItemKey(cat, warned)))));

                void Section(string title, List<string> ids)
                {
                    if (ids.Count == 0) return;
                    sheet.Body.Add(Sheet.Header(title));
                    var wrap = Box("cc-wrap");
                    foreach (var id in ids)
                    {
                        bool sel = mine.Contains(id);
                        bool blocked = other.Contains(id) || (!sel && mine.Count >= C.MaxLikes);
                        var item = id;
                        var chip = Chip(T(C.ItemKey(cat, id)), sel, () =>
                        {
                            if (sel) mine.Remove(item);
                            else if (!blocked) mine.Add(item);
                            else return;
                            Draw();
                        }, blocked);
                        if (cat == "color")
                        {
                            var dot = Box("cc-color-dot");
                            dot.style.backgroundColor = ChibiView.Hex(C.Colors.First(c => c.id == id).hex);
                            chip.Insert(0, dot);
                        }
                        if (other.Contains(id)) chip.Add(Text(T(like ? "cc.in.dislike" : "cc.in.like"), "cc-chip-sub"));
                        else if (sel && match.WarnKey(id) != null) chip.Add(Text(T("match.tag"), "cc-chip-sub"));
                        wrap.Add(chip);
                    }
                    sheet.Body.Add(wrap);
                }
                Section(T("cc.recommended"), recommended);
                Section(T("cc.all"), rest);
                sheet.Body.schedule.Execute(() => sheet.Body.scrollOffset = off);
            }
            Draw();
        }

        // ================= แท็บ 5: อุดมการณ์/จุดยืน =================

        // Shared square cards keep both point pickers consistent; only their budgets differ.
        VisualElement PointGrid(string kind, string titleKey, string[] ids, string[] emojis,
            int[] points, int min, int max, int budget)
        {
            var section = Box("cc-group");
            section.name = "point-grid-" + kind;
            var head = Box("cc-group-head");
            head.Add(Text(T(titleKey), "cc-group-title", "bold"));
            var remaining = Text("", "cc-count", "cc-group-budget", "medium");
            head.Add(remaining);
            section.Add(head);
            var match = CreationMatch.For(_c, kind);
            var cards = new List<VisualElement>();
            var values = new List<Label>();
            var minuses = new List<VisualElement>();
            var pluses = new List<VisualElement>();
            void UpdatePoints()
            {
                int left = budget - points.Sum();
                remaining.text = F("cc.points.left", left);
                for (int j = 0; j < cards.Count; j++)
                {
                    values[j].text = points[j].ToString();
                    cards[j].EnableInClassList("allocated", points[j] > min);
                    minuses[j].SetEnabled(points[j] > min);
                    pluses[j].SetEnabled(left > 0 && points[j] < max);
                }
            }
            var grid = Box("cc-student-grid");
            VisualElement row = null;
            for (int i = 0; i < ids.Length; i++)
            {
                int idx = i;
                string id = ids[i];
                if (i % 3 == 0)
                {
                    row = Box("cc-student-grid-row");
                    grid.Add(row);
                }
                var card = Box("cc-student-card", "cc-student-" + C.Groups[i % C.Groups.Length]);
                card.EnableInClassList("cc-issue-card", kind == "issue");
                card.name = "student-" + kind + "-" + id;
                card.RegisterCallback<GeometryChangedEvent>(e =>
                {
                    if (e.newRect.width > 0 && Mathf.Abs(e.newRect.height - e.newRect.width) > 0.5f)
                        card.style.height = e.newRect.width;
                });
                var emoji = EmojiGlyph(emojis[i], "cc-student-emoji");
                card.Add(emoji);
                string label = T("cc." + kind + "." + id);
                card.tooltip = label;
                card.Add(Text(label, "cc-student-name", "bold"));
                card.Add(Text(match.Suggested(id) ? T("cc.suggested") : "", "cc-student-suggestion"));
                var controls = Box("cc-student-controls");
                VisualElement Step(int delta, LineIconKind icon)
                {
                    var button = Box("cc-student-step");
                    button.name = id + (delta < 0 ? "-minus" : "-plus");
                    button.tooltip = label + (delta < 0 ? " −1" : " +1");
                    button.Add(Icon(icon, "cc-step-icon"));
                    Tap(button, () =>
                    {
                        int target = points[idx] + delta;
                        if (target < min || target > max || points.Sum() + delta > budget) return;
                        points[idx] = target;
                        UpdatePoints();
                    });
                    return button;
                }
                var minus = Step(-1, LineIconKind.Minus);
                var plus = Step(1, LineIconKind.Plus);
                var value = Text("", "cc-student-value", "bold");
                controls.Add(minus);
                controls.Add(value);
                controls.Add(plus);
                card.Add(controls);
                row.Add(card);
                cards.Add(card);
                values.Add(value);
                minuses.Add(minus);
                pluses.Add(plus);
            }
            section.Add(grid);
            UpdatePoints();
            return section;
        }

        void BuildIdeology()
        {
            _content.Add(PointGrid("group", "cc.sec.groups", C.Groups,
                new[] { "🤓", "😜", "⚽", "🎨", "📣", "🙂" }, _c.groupPoints, 0, C.GroupPoints, C.GroupPoints));
            _content.Add(PointGrid("issue", "cc.sec.issues", C.Issues,
                new[] { "🧹", "🛡️", "🎉", "📚", "🕊️", "🍱" }, _c.issuePoints, C.IssueMin, C.IssueMax, C.IssuePoints));

            // แบบทดสอบ 7 ข้อ ตอบครบ 6 ข้อแล้วสรุปทันที
            var quiz = Box("cc-group");
            int answered = R.QuizAnswered(_c);
            if (answered >= C.QuizNeeded)
            {
                R.ComputeIdeology(_c);
                quiz.Add(Text(T("cc.ideo.result"), "cc-group-title", "bold"));
                quiz.Add(Text(T("cc.ideo." + _c.ideology), "cc-ideo-name", "bold"));
                quiz.Add(Text(T("cc.ideo.desc." + _c.ideology), "cc-ideo-desc"));
                quiz.Add(Text(T("cc.party.match"), "cc-sub-title", "bold"));
                var match = R.PartyMatch(_c);
                foreach (int p in Enumerable.Range(0, match.Length).OrderByDescending(p => match[p]))
                {
                    var bar = Box("cc-match");
                    var top = Box("cc-match-head");
                    top.Add(Text(T("cc.party." + C.Parties[p]), "cc-match-name", "medium"));
                    top.Add(Text(match[p] + "%", "cc-match-value", "bold"));
                    bar.Add(top);
                    var track = Box("cc-match-track");
                    var fill = Box("cc-match-fill");
                    fill.style.width = Length.Percent(match[p]);
                    track.Add(fill);
                    bar.Add(track);
                    quiz.Add(bar);
                }
                var redo = Box("cc-btn-secondary");
                redo.Add(Text(T("cc.quiz.redo"), "cc-btn-secondary-label", "bold"));
                Tap(redo, () =>
                {
                    _c.quiz = new int[C.QuizCount];
                    _skipped.Clear();
                    RefreshContent();
                });
                quiz.Add(redo);
            }
            else
            {
                int q = Enumerable.Range(0, C.QuizCount).Where(i => _c.quiz[i] == 0 && !_skipped.Contains(i)).DefaultIfEmpty(-1).First();
                if (q < 0)
                {
                    // ข้ามจนหมดแล้วยังตอบไม่ถึง 6 ข้อ: วนกลับไปข้อที่ข้าม
                    _skipped.Clear();
                    q = Enumerable.Range(0, C.QuizCount).First(i => _c.quiz[i] == 0);
                    quiz.Add(Text(F("cc.quiz.needmore", C.QuizNeeded), "cc-warn-note"));
                }
                var qh = Box("cc-group-head");
                qh.Add(Text(T("cc.sec.quiz"), "cc-group-title", "bold"));
                qh.Add(Text(F("cc.quiz.n", answered, C.QuizNeeded), "cc-count", "medium"));
                quiz.Add(qh);
                quiz.Add(Text(T("cc.quiz.lead"), "cc-note"));
                var card = Box("cc-quiz-card");
                card.Add(Text(F("cc.quiz.no", q + 1, C.QuizCount), "cc-quiz-no"));
                card.Add(Text(T("cc.quiz." + (q + 1)), "cc-quiz-text", "bold"));
                quiz.Add(card);
                var btns = Box("cc-quiz-btns");
                var no = Box("cc-btn-secondary", "grow");
                no.Add(Text(T("cc.disagree"), "cc-btn-secondary-label", "bold"));
                Tap(no, () => Answer(q, -1));
                var yes = Box("cc-btn-primary", "grow");
                yes.Add(Text(T("cc.agree"), "cc-btn-primary-label", "bold"));
                Tap(yes, () => Answer(q, 1));
                btns.Add(no);
                btns.Add(yes);
                quiz.Add(btns);
                var skip = Box("cc-link", "cc-link-center");
                skip.Add(Text(T("cc.skip"), "cc-link-label", "medium"));
                Tap(skip, () =>
                {
                    _skipped.Add(q);
                    RefreshContent();
                });
                quiz.Add(skip);
            }
            _content.Add(quiz);
        }

        void Answer(int q, int v)
        {
            _c.quiz[q] = v;
            RefreshContent();
        }

        /// <summary>แถวเพิ่มลดแต้ม · note = ป้ายสั้นสีเทาต่อท้ายชื่อ (เช่น "เข้ากับคุณ" #259) · null = ไม่มีป้าย</summary>
        VisualElement Stepper(string name, int value, int max, bool canMinus, bool canPlus, Action<int> onStep, string note = null)
        {
            var row = Box("cc-step-row");
            var col = Box("cc-step-text");
            var head = Box("cc-step-head");
            head.Add(Text(name, "cc-step-name", "medium"));
            if (note != null) head.Add(Text(note, "cc-step-note"));
            col.Add(head);
            var track = Box("cc-step-track");
            var fill = Box("cc-step-fill");
            fill.style.width = Length.Percent(100f * value / max);
            track.Add(fill);
            col.Add(track);
            row.Add(col);
            var minus = Box("cc-step-btn");
            minus.EnableInClassList("disabled", !canMinus);
            minus.Add(Icon(LineIconKind.Minus, "cc-step-icon"));
            Tap(minus, () =>
            {
                if (canMinus) onStep(-1);
            });
            var plus = Box("cc-step-btn");
            plus.EnableInClassList("disabled", !canPlus);
            plus.Add(Icon(LineIconKind.Plus, "cc-step-icon"));
            Tap(plus, () =>
            {
                if (canPlus) onStep(1);
            });
            row.Add(minus);
            row.Add(Text(value.ToString(), "cc-step-value", "bold"));
            row.Add(plus);
            return row;
        }

        // ================= การ์ดสรุป (ปพ.) =================

        void BuildSummary()
        {
            _summary = true;
            R.ComputeIdeology(_c);
            _root.Clear();

            var header = Box("cc-header");
            var back = Box("cc-icon-btn");
            back.Add(Icon(LineIconKind.ChevronLeft, "cc-icon"));
            Tap(back, Back);
            header.Add(back);
            header.Add(Text(T("cc.sum.title"), "cc-title", "bold"));
            var dice = Box("cc-icon-btn");
            dice.style.visibility = Visibility.Hidden;
            header.Add(dice);
            _root.Add(header);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("cc-content");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _root.Add(scroll);
            ScrollGestures.Attach(scroll);
            Pad(scroll);

            // หัวรายงาน: รูปกับชื่อ แล้วเส้นคั่นหนา
            var id = Box("cc-sum-id");
            var photo = Box("cc-sum-photo");
            var face = new ChibiView { Data = _c, HeadOnly = true };
            face.AddToClassList("cc-sum-chibi");
            photo.Add(face);
            id.Add(photo);
            var names = Box("cc-sum-names");
            names.Add(Text(_c.FullName, "cc-sum-name", "bold"));
            names.Add(Text(F("cc.sum.nick", _c.nickname), "cc-sum-line", "medium"));
            names.Add(Text(F("cc.sum.class", _c.grade), "cc-sum-line"));
            id.Add(names);
            scroll.Add(id);

            // แต่ละหมวดเป็นหัวข้อบนพื้นขาว แถวละรายการคั่นด้วยเส้นบาง (แบบรายงาน ไม่ใช้กล่องเทา)
            VisualElement Section(string title, IEnumerable<(string k, string v)> rows)
            {
                var g = Box("cc-sum-section");
                g.Add(Text(title, "cc-sum-heading", "bold"));
                foreach (var (k, v) in rows)
                {
                    var r = Box("cc-sum-row");
                    r.Add(Text(k, "cc-sum-key"));
                    r.Add(Text(v, "cc-sum-val", "medium"));
                    g.Add(r);
                }
                scroll.Add(g);
                return g;
            }

            // เพศในบันทึกบอกแค่เพศกำเนิด ชายหรือหญิง
            Section(T("cc.tab.basic"), new[]
            {
                (T("cc.f.province"), T("cc.prov." + _c.province)),
                (T("cc.f.gender"), T("cc.gender." + _c.gender)),
                (T("cc.f.religion"), T("cc.rel." + _c.religion)),
            });

            Section(T("cc.sum.looks"), LooksRows());

            var fam = _c.family.Select(f => (T("cc.fam." + f.member), T("cc.job." + f.job))).ToList();
            fam.Add((T("cc.sum.wealth"), T("cc.wealth." + R.Wealth(_c))));
            Section(T("cc.f.family"), fam);

            if (_c.traits.Count > 0)
            {
                var pers = Section(T("cc.tab.personality"), Enumerable.Empty<(string, string)>());
                pers.Add(Text(string.Join(", ", _c.traits.Select(t => T("cc.trait." + t))), "cc-sum-text", "medium"));
            }

            // ความถนัดทางวิชาตั้งต้น (คำนวณจากอาชีพครอบครัว นิสัย บุคลิก และความสนใจ: 0–3 วิชา)
            var aptEval = SubjectAptitude.EvaluateInitial(_c);
            var aptRows = new List<(string, string)>();
            if (aptEval.StrongIndices.Length > 0)
            {
                foreach (int sIdx in aptEval.StrongIndices)
                {
                    string sId = SubjectAptitude.SubjectIds[sIdx];
                    string sName = T("cc.apt.subj." + sId);
                    string rKey = "cc.apt.reason." + aptEval.ReasonKeys[sIdx];
                    aptRows.Add((sName, T(rKey)));
                }
            }
            else
            {
                aptRows.Add((T("cc.apt.none_label"), T("cc.apt.none_desc")));
            }
            Section(T("cc.sum.aptitude"), aptRows);

            if (R.BreaksRules(_c)) scroll.Add(Text(T("cc.breaks.note"), "cc-warn-note"));
            scroll.Add(Box("cc-bottom-space-sm"));

            var bar = Box("cc-sum-bar");
            var edit = Box("cc-btn-secondary", "grow");
            edit.Add(Text(T("cc.sum.back"), "cc-btn-secondary-label", "bold"));
            Tap(edit, BuildEditor);
            var start = Box("cc-btn-primary", "grow2");
            start.Add(Text(T("school.next"), "cc-btn-primary-label", "bold"));
            Tap(start, Finish);
            bar.Add(edit);
            bar.Add(start);
            _root.Add(bar);
        }

        /// <summary>
        /// รูปพรรณสัณฐาน: อธิบายหน้าตาจากค่าที่ปรับไว้ · ส่วนที่ลากแถบเลื่อนเองใช้ชื่อแบบสำเร็จที่ใกล้ที่สุด
        /// สีที่กำหนดเองใช้ชื่อสีที่ใกล้ที่สุด · แถวจุดสังเกตกับของที่ใส่มีเฉพาะเมื่อมี
        /// </summary>
        List<(string, string)> LooksRows()
        {
            string Preset(string part) => T("cc.preset." + part + "." + NearestPreset(part));
            string eyeColor = NearestColor(_c.eyeColor, C.EyeColors.Select(e => (e.id, e.hex)));
            bool lipShows = _c.lipColor != "natural" && _c.looks.Get("lips") >= C.LipRuleMin;

            var rows = new List<(string, string)>
            {
                (T("cc.sum.height"), F("cc.height.cm", _c.HeightCm)),
                (T("cc.sum.weight"), F("cc.weight.kg", _c.WeightKg)),
                (T("cc.part.build"), Preset("build")),
                (T("cc.part.skin"), Preset("skin")),
                (T("cc.part.face"), Preset("face")),
                (T("cc.part.eyes"), F("cc.sum.colored", Preset("eyes"), T("cc.eyeColor." + eyeColor))),
                (T("cc.part.brows"), Preset("brows")),
                (T("cc.part.nose"), Preset("nose")),
                (T("cc.part.mouth"), lipShows ? F("cc.sum.colored", Preset("mouth"), T("cc.lipColor." + _c.lipColor)) : Preset("mouth")),
            };

            // จุดสังเกต: เกณฑ์ตั้งให้เห็นชัดบนภาพ (ไฝใช้เกณฑ์เดียวกับที่ ChibiView เริ่มวาด)
            var marks = new List<string>();
            if (_c.looks.Get("blush", 0f) >= 0.4f) marks.Add(T("cc.preset.marks.rosy"));
            if (_c.looks.Get("freckles", 0f) >= 0.3f) marks.Add(T("cc.preset.marks.freckled"));
            if (_c.looks.Get("mole", 0f) > 0.04f) marks.Add(T("cc.sum.mole"));
            if (marks.Count > 0) rows.Add((T("cc.sum.marks"), string.Join(", ", marks)));

            // ผมที่คลุมใต้ผ้าไม่ต้องบอก ผ้าคลุมขึ้นในแถวของที่ใส่แทน
            if (_c.head != "hijab" && _c.head != "patka")
            {
                string hairColor = NearestColor(_c.hairColor, C.HairColors.Select(h => (h.id, h.hex)));
                rows.Add((T("cc.sec.hair"), F("cc.sum.colored", T("cc.hair." + _c.hair), T("cc.hairColor." + hairColor))));
            }

            rows.Add((T("cc.sec.shirt"), T("cc.shirt." + _c.shirt)));
            var worn = new List<string>();
            foreach (var (slot, _) in C.AccessorySlots)
                if (_c.Item(slot) != "none") worn.Add(T("cc.acc." + slot + "." + _c.Item(slot)));
            if (worn.Count > 0) rows.Add((T("cc.sum.wearing"), string.Join(", ", worn)));

            return rows;
        }

        /// <summary>แบบสำเร็จของส่วนนี้ที่ค่าแถบเลื่อนตอนนี้ใกล้ที่สุด</summary>
        string NearestPreset(string partId)
        {
            var part = C.Parts.First(p => p.id == partId);
            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < part.presets.Length; i++)
            {
                float dist = 0f;
                for (int s = 0; s < part.sliders.Length; s++)
                {
                    float d = _c.looks.Get(part.sliders[s]) - part.presets[i][s];
                    dist += d * d;
                }
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }
            return part.presetIds[best];
        }

        /// <summary>id สีในรายการ: ถ้าเป็นรหัสสีที่กำหนดเอง ใช้สีในรายการที่ใกล้ที่สุด</summary>
        static string NearestColor(string idOrHex, IEnumerable<(string id, string hex)> named)
        {
            var list = named.ToList();
            if (list.Any(n => n.id == idOrHex)) return idOrHex;
            if (string.IsNullOrEmpty(idOrHex) || !ColorUtility.TryParseHtmlString(idOrHex, out var c)) return list[0].id;
            float Dist((string id, string hex) n)
            {
                ColorUtility.TryParseHtmlString(n.hex, out var k);
                return (c.r - k.r) * (c.r - k.r) + (c.g - k.g) * (c.g - k.g) + (c.b - k.b) * (c.b - k.b);
            }
            return list.OrderBy(Dist).First().id;
        }

        void Finish()
        {
            SfxPlayer.Play(SfxId.CameraShutter);
            R.ComputeIdeology(_c);
            _c.firstName = _c.firstName.Trim();
            _c.middleName = _c.middleName.Trim();
            _c.lastName = _c.lastName.Trim();
            _c.nickname = _c.nickname.Trim();
            if (_schoolScreen != null) { _root.style.display = DisplayStyle.None; _schoolScreen.Show(); return; }
            _schoolScreen = new SchoolSettingsScreen(_host, _c, () =>
            {
                _schoolTransition?.Pause();
                _root.style.opacity = 1;
                _root.style.translate = new Translate(0, 0);
                _root.style.display = DisplayStyle.Flex;
                BuildSummary();
            }, settings =>
            {
                _c.school = settings;
                Close(() => _onDone(_c));
            });
            _schoolTransition = Tween.Run(_root, 0.6f, t => t * t, t =>
            {
                _root.style.opacity = 1 - t;
                _root.style.translate = new Translate(0, -_root.resolvedStyle.height * t);
            }, () =>
            {
                _root.style.display = DisplayStyle.None;
                _root.style.opacity = 1;
                _root.style.translate = new Translate(0, 0);
            });
        }

        // ================= ใช้ตอนทดสอบ =================

        public void DevShowTab(int tab, string part = null)
        {
            if (part != null)
            {
                _part = part;   // ชื่อส่วน (เช่น height) แปลงเป็นหน้าที่มีส่วนนั้นใน BuildLooks
                _looksOpened = true;
            }
            if (_summary) BuildEditor();
            ShowTab(tab, true);
        }

        public void DevRandomize() => RandomizeTab(-1);

        public void DevSummary()
        {
            R.ComputeIdeology(_c);
            BuildSummary();
        }

        public void DevSchool() => Finish();

        public void DevScroll(float y) => _content?.schedule.Execute(() => _content.scrollOffset = new Vector2(0, y));

        public ScrollView DevContent => _content;

        public void DevOpenSheet(string name)
        {
            if (name == "birthday" || name == "zodiac") OpenZodiac();
            else if (name == "mbti") OpenMbti();
            else if (name == "blood") OpenBlood();
            else if (name == "religion") OpenOtherReligions();
            else if (name == "lgbtq") OpenLgbtq();
            else if (name == "province") OpenProvince();
        }
    }
}
