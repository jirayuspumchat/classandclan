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
    /// ชุด UI และ Modal ทั้งหมดของระบบความสัมพันธ์โฉมใหม่:
    /// - Status Grid 3 ช่อง (15 สถานะ/มิติ) + Social Battery + แผ่นรายละเอียด
    /// - การ์ดข้อดี-ข้อเสียแถวเดียวซ้ายขวา + สภาวะจิตใจ NPC + Family Tree + Relationship Tree + Memories
    /// - 7 Modal โต้ตอบหลัก (คุย 200 หัวข้อ/192 ประเทศ/3 Sliders, ซื้อของ, ให้ของ, ทำกิจกรรม 20+12, ยืมเงิน, ลอกการบ้าน, ให้เพื่อนติว)
    /// - Random Event Modal 5 เหตุการณ์หลังกดปุ่ม "ต่อไป" (Slide + 3 ชอยส์)
    /// </summary>
    public static partial class SocialModals
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _personScrim = null;
            _personSheet = null;
            _personState = null;
            _personStudent = null;
        }

        static Label Emoji(string s, string cls) => EmojiGlyph(s, cls);

        static void SaveQuiet(GameState state)
        {
            try { GameSave.Save(state); }
            catch (Exception ex) { Debug.LogWarning(ex.Message); }
        }

        // ===== การ์ดคนที่เปิดอยู่ (R17): หน้าย่อยจะเลื่อนเข้ามาในการ์ดนี้แทนการเปิดหน้าต่างกลางจอ =====
        static VisualElement _personScrim;
        static VisualElement _personSheet;
        static GameState _personState;
        static Student _personStudent;

        /// <summary>ผูกการ์ดคนที่เพิ่งเปิด ให้หน้าย่อยทุกหน้าเปิดซ้อนในการ์ดนี้ ปิดการ์ดเมื่อไรก็เลิกผูกเอง</summary>
        public static void AttachPersonSheet(VisualElement scrim, VisualElement sheet, GameState state, Student s)
        {
            _personScrim = scrim;
            _personSheet = sheet;
            _personState = state;
            _personStudent = s;
            scrim.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (_personScrim != scrim) return;
                _personScrim = null;
                _personSheet = null;
                _personState = null;
                _personStudent = null;
            });
        }

        sealed class PageStamp { public string Title; public float OpenedAt; }

        static bool InPersonSheet => _personSheet != null && _personSheet.panel != null && _personStudent != null;

        /// <summary>
        /// กรอบหน้าย่อย R17
        /// ถ้าเปิดจากการ์ดคน: หน้าใหม่เลื่อนเข้าจากขวาในการ์ดเดิม หัวหน้ามีปุ่มย้อนกลับ รูปเล็กกับชื่อเรื่อง และปุ่มปิดการ์ด
        /// ถ้าเปิดจากที่อื่น: หน้าต่างเลื่อนขึ้นจากขอบล่างหน้าตาเดียวกัน
        /// ค่าที่คืน: scrim = ตัวที่เอาออกแล้วหน้านี้ปิด (ในการ์ดคนคือย้อนกลับ) · card = กรอบไว้วางปุ่มค้างล่างสุด · body = เนื้อหาที่เลื่อนได้
        /// sub ไม่ว่างจะขึ้นเป็นบรรทัดคำแนะนำบนสุดของเนื้อหา
        /// </summary>
        /// forceStandalone: เปิดเป็นหน้าต่างของตัวเองแม้การ์ดคนเปิดอยู่ (เรื่องที่ต้องตอบ ห้ามกดย้อนหนี)
        static (VisualElement scrim, VisualElement card, ScrollView body) OpenCenterDialog(VisualElement host, string title, string sub, string emoji, bool allowScrimClose = true, bool forceStandalone = false,
            GameState avatarState = null, Student avatar = null)
        {
            bool inSheet = InPersonSheet && !forceStandalone;
            VisualElement closeTarget;
            VisualElement page;

            if (inSheet)
            {
                // กดเบิ้ล: ถ้าหน้าเดียวกันเพิ่งเปิดไม่ถึงครึ่งวินาที ให้แทนที่หน้าเดิม ไม่ซ้อนสองชั้น
                foreach (var old in _personSheet.Query("gm-social-page").ToList())
                    if (old.userData is PageStamp ps && ps.Title == title && Time.realtimeSinceStartup - ps.OpenedAt < 0.5f)
                        old.RemoveFromHierarchy();
                page = Box("soc-page", "in-sheet");
                page.name = "gm-social-page";
                page.userData = new PageStamp { Title = title, OpenedAt = Time.realtimeSinceStartup };
                closeTarget = page;
            }
            else
            {
                var scrim = Box("gm-modal-scrim", "sheet");
                scrim.name = "gm-social-modal";
                if (allowScrimClose) Tap(scrim, () => { if (!scrim.ClassListContains("soc-result-scrim")) scrim.RemoveFromHierarchy(); });
                page = Box("gm-person-sheet", "soc-page", "standalone");
                page.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
                scrim.Add(page);
                closeTarget = scrim;
            }

            var head = Box("soc-page-head");
            if (inSheet)
            {
                var back = Box("gm-sheet-icon-btn", "back");
                back.Add(Icon(LineIconKind.ChevronLeft, "gm-sheet-icon"));
                Tap(back, () => page.RemoveFromHierarchy());
                head.Add(back);
            }
            var titleRow = Box("soc-page-title");
            if (inSheet)
            {
                var mini = Box("soc-page-av");
                var chibi = new ChibiView { HeadOnly = true, Data = PeopleSystem.AppearanceOf(_personState, _personStudent) };
                chibi.AddToClassList("gm-avatar-chibi");
                mini.Add(chibi);
                titleRow.Add(mini);
            }
            else if (avatar != null && avatarState != null)
            {
                // การ์ดผลลัพธ์ของคนหนึ่งคน: รูปหัวของคนนั้นแทนไอคอน
                var mini = Box("soc-page-av");
                var chibi = new ChibiView { HeadOnly = true, Data = PeopleSystem.AppearanceOf(avatarState, avatar) };
                chibi.AddToClassList("gm-avatar-chibi");
                mini.Add(chibi);
                titleRow.Add(mini);
            }
            else if (!string.IsNullOrEmpty(emoji))
            {
                var badge = Box("soc-page-av", "emoji");
                badge.Add(Emoji(emoji, "soc-page-emoji"));
                titleRow.Add(badge);
            }
            titleRow.Add(Text(title, "soc-page-title-txt", "bold"));
            head.Add(titleRow);
            if (allowScrimClose || inSheet)
            {
                var close = Box("gm-sheet-icon-btn");
                close.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
                var personScrim = _personScrim;
                Tap(close, () => (inSheet ? personScrim : closeTarget).RemoveFromHierarchy(), SfxId.SheetClose);
                head.Add(close);
            }
            page.Add(head);

            var body = new ScrollView(ScrollViewMode.Vertical);
            body.AddToClassList("gm-modal-body");
            body.AddToClassList("soc-dlg-body");
            body.AddToClassList("soc-page-body");
            body.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            page.Add(body);
            ScrollGestures.Attach(body);
            if (!string.IsNullOrEmpty(sub)) body.Add(Text(sub, "soc-page-hint"));

            if (inSheet)
            {
                _personSheet.Add(page);
                FitSheetToPage(_personSheet, page, body);
                SfxPlayer.Play(SfxId.SheetOpen);
                Tween.Run(page, 0.3f, Easing.OutCubic, t => page.style.translate = new Translate(Length.Percent(100f * (1f - t)), 0));
            }
            else
            {
                host.Add(closeTarget);
                SfxPlayer.Play(SfxId.SheetOpen);
                closeTarget.style.opacity = 0;
                Tween.Run(page, 0.3f, Easing.OutCubic, t =>
                {
                    closeTarget.style.opacity = Mathf.Clamp01(t * 1.6f);
                    page.style.translate = new Translate(0, 160f * (1f - t));
                });
            }
            return (closeTarget, page, body);
        }

        /// <summary>
        /// หน้าย่อยวางทับการ์ดคนแบบ absolute จึงดันความสูงเองไม่ได้: วัดความสูงที่หน้าย่อยต้องใช้จริงแล้วให้การ์ดคนยืดหดตาม
        /// เพดานยังเป็น max-height ของการ์ดคน เนื้อหายาวกว่านั้นเลื่อนในหน้า · ปิดหน้าย่อยแล้วการ์ดกลับไปสูงตามเนื้อหาของตัวเอง
        /// </summary>
        static void FitSheetToPage(VisualElement sheet, VisualElement page, ScrollView body)
        {
            float target = -1f;
            IVisualElementScheduledItem tween = null;

            void Fit()
            {
                // หน้าย่อยซ้อนกันได้ เฉพาะหน้าบนสุดเป็นตัวกำหนดความสูง
                if (page.panel == null || page.parent != sheet || sheet.IndexOf(page) != sheet.childCount - 1) return;
                float content = body.contentContainer.layout.height;
                if (float.IsNaN(content) || content <= 0f) return;
                float need = 0f;
                foreach (var child in page.Children())
                {
                    var rs = child.resolvedStyle;
                    if (rs.display == DisplayStyle.None || rs.position == Position.Absolute) continue;
                    need += (child == body ? content : child.layout.height) + rs.marginTop + rs.marginBottom;
                }
                need = Mathf.Ceil(need);
                if (float.IsNaN(need)) return;
                // หน้าย่อยที่เคยซ้อนอยู่ข้างบนอาจคืนความสูงเป็นอัตโนมัติไปแล้ว ต้องตั้งใหม่แม้ค่าที่ต้องใช้เท่าเดิม
                bool released = sheet.style.height.keyword == StyleKeyword.Null;
                if (!released && Mathf.Abs(need - target) < 1f) return;
                target = need;
                tween?.Pause();
                float from = sheet.layout.height;
                float to = need;
                tween = Tween.Run(page, 0.22f, Easing.OutCubic, t => sheet.style.height = Mathf.Lerp(from, to, t));
            }

            page.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            body.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            body.contentContainer.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            page.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                tween?.Pause();
                target = -1f;
                // คืนความสูงอัตโนมัติ ถ้ายังมีหน้าย่อยอื่นค้างอยู่ การเปลี่ยนขนาดนี้จะสั่งให้หน้านั้นวัดใหม่เอง
                sheet.style.height = StyleKeyword.Null;
            });
        }

        // ================= การ์ดผลลัพธ์ (ผู้ออกแบบสั่ง 2026-12-06) =================
        // ผลของทุกการกระทำขึ้นเป็นการ์ดลอยแบบเดียวกับผลเหตุการณ์หลังกดเทิร์น: สูงตามเนื้อหา หัวมีรูปหรือไอคอนกับชื่อเรื่อง ปุ่มไปต่อท้ายสุด
        // เปิดแยกจากการ์ดคนเสมอ (forceStandalone) จึงไม่ยืดเต็มความสูงของการ์ดคนอีก

        /// <summary>เปิดการ์ดผลลัพธ์ fill ใส่เนื้อหา แล้วต่อท้ายด้วยปุ่มไปต่อ (หรือ ctaText)</summary>
        /// ปุ่มย้อนกลับของเครื่องเทียบเท่ากดไปต่อ (GameScreen.Back อ่าน userData ของกรอบที่มีคลาส soc-result-scrim) ขั้นถัดไปจึงไม่หลุด
        internal static VisualElement OpenResultCard(VisualElement host, GameState state, string title, string emoji, Student who,
            Action<ScrollView> fill, Action onContinue, string ctaText = null, Teacher teacher = null, int tone = 0,
            ChibiEmotion? face = null)
        {
            if (host == null) { onContinue?.Invoke(); return null; }
            var (scrim, _, body) = OpenCenterDialog(host, title, "", who != null || teacher != null ? null : emoji,
                allowScrimClose: false, forceStandalone: true, avatarState: state, avatar: who);
            var scene = InteractionDialog.Mount(body.parent, state, who, teacher: teacher);
            scene?.React(tone, scripted: face);
            if (scene != null)
            {
                var mood = who != null ? PeopleSystem.MoodOf(state, who) : PeopleSystem.MoodOf(state, teacher);
                if (tone < 0) mood = PeopleSystem.MoodAfterBad(mood, scene.Resting);
                body.parent.Q(className: "soc-page-head").Add(MoodTagOf(mood));
            }
            return FinishCard(scrim, body, fill, onContinue, ctaText);
        }

        static void Respond(VisualElement scrim, int tone, Action<ScrollView> fill, Action onContinue,
            List<(int who, string dim, int delta)> effects = null, bool declined = false, ChibiEmotion? scripted = null)
        {
            if (scrim.ClassListContains("soc-result-scrim")) return;
            var body = scrim.Q<ScrollView>(className: "soc-page-body");
            var page = body.parent;
            page.Q<InteractionSceneView>()?.React(tone, effects, scripted: scripted, declined: declined);
            page.Q(className: "soc-footer")?.RemoveFromHierarchy();
            foreach (var btn in page.Query(className: "gm-sheet-icon-btn").ToList())
            {
                btn.SetEnabled(false);
                btn.style.visibility = Visibility.Hidden;
            }
            body.SetEnabled(true);
            body.Clear();
            body.scrollOffset = Vector2.zero;
            FinishCard(scrim, body, fill, onContinue);
        }

        static void RespondMessage(VisualElement scrim, bool acted, string message, bool good, Action<bool, string, bool> done)
        {
            Respond(scrim, good ? 1 : -1, b => b.Add(Text(message, "soc-fx-headline", "bold")),
                () => done?.Invoke(acted, "", good));
        }

        static VisualElement FinishCard(VisualElement scrim, ScrollView body, Action<ScrollView> fill,
            Action onContinue, string ctaText = null)
        {
            body.AddToClassList("soc-result-body");
            fill?.Invoke(body);
            // ข้อความเนื้อหาจัดกึ่งกลาง และตัดบรรทัดให้ยาวใกล้เคียงกัน ไม่ทิ้งคำเดียวค้างบรรทัดสุดท้าย
            foreach (var lb in body.Query<Label>().ToList())
                if (lb.ClassListContains("soc-fx-headline") || lb.ClassListContains("soc-page-hint")
                    || lb.ClassListContains("soc-out-reply") || lb.ClassListContains("st-quiz-q"))
                    BalanceLines(lb);
            var cont = Box("st-modal-cta", "soc-out-cta");
            cont.Add(Text(string.IsNullOrEmpty(ctaText) ? Loc.Get("game.cev.continue") : ctaText, "st-modal-cta-label", "bold"));
            bool closed = false;
            void Continue()
            {
                if (closed) return;
                closed = true;
                scrim.RemoveFromHierarchy();
                onContinue?.Invoke();
            }
            Tap(cont, Continue);
            if (body.parent.ClassListContains("vn-card"))
            {
                cont.AddToClassList("vn-next");
                body.parent.Add(cont);
            }
            else body.Add(cont);
            scrim.AddToClassList("soc-result-scrim");
            scrim.userData = (Action)Continue;
            return scrim;
        }

        /// <summary>
        /// ช่องผลของเหตุการณ์และกิจกรรม (ผู้ออกแบบสั่ง 2026-12-09): ไอคอนใหญ่ชิดซ้าย · ขวาเป็นชื่อค่าตัวใหญ่ แล้วคำบอกผลตัวเล็กกว่าใต้ชื่อ
        /// พื้นสีเข้มขึ้นตามผลดีหรือร้าย · ใช้ร่วมกันทั้งเหตุการณ์ในห้องเรียนและเหตุการณ์ชมรม
        /// </summary>
        public static VisualElement StatTile(LineIconKind icon, string label, string value, bool positive)
        {
            var tile = Box("st-cev-tile", positive ? "up" : "down");
            tile.Add(Icon(icon, "st-cev-tile-icon"));
            var txt = Box("st-cev-tile-txt");
            txt.Add(Text(label, "st-cev-tile-label", "bold"));
            txt.Add(Text(value, "st-cev-tile-val", "medium"));
            tile.Add(txt);
            return tile;
        }

        /// <summary>
        /// ตารางช่องผล แถวละ 2 ช่อง · ถ้าเหลือช่องเดียวในแถวสุดท้าย ช่องนั้นกว้างเท่าช่องอื่นและอยู่กึ่งกลาง ไม่ยืดเต็มแถว (ผู้ออกแบบสั่ง 2026-12-09)
        /// </summary>
        public static VisualElement StatGrid(IList<VisualElement> tiles)
        {
            var grid = Box("st-cev-grid");
            foreach (var t in tiles) grid.Add(t);
            if (tiles.Count >= 3 && tiles.Count % 2 == 1)
            {
                var first = tiles[0];
                var last = tiles[tiles.Count - 1];
                last.AddToClassList("solo");
                // ความกว้างจริงของช่องในแถวเต็มรู้หลังจัดหน้า จึงตั้งความกว้างช่องเดี่ยวตามหลังจัดหน้าเสร็จ
                grid.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    float w = first.resolvedStyle.width;
                    if (w > 0f && Mathf.Abs(last.resolvedStyle.width - w) > 0.5f) last.style.width = w;
                });
            }
            return grid;
        }

        /// <summary>
        /// การ์ดผลการกระทำกับครู แบบเดียวกับผลของนักเรียน: รูปหัวกับชื่อครู อารมณ์ขวาสุด ประโยคผลกึ่งกลาง แล้วกล่องผลแยกครูกับคุณ
        /// d* = ค่าที่เปลี่ยนจริงของความสัมพันธ์กับครู · energySpent = พลังงานที่ใช้ (ผู้ออกแบบสั่ง 2026-12-11)
        /// </summary>
        public static void OpenTeacherResultCard(VisualElement host, GameState state, Teacher t, string message,
            int dClose, int dTrust, int dRespect, int energySpent, Action onContinue = null, ScrollView inline = null)
        {
            if (string.IsNullOrEmpty(message) || t == null) { onContinue?.Invoke(); return; }
            var items = new List<(int who, string labelKey, string word, bool up, bool good)>();
            void Rel(string dim, int d) { if (d != 0) items.Add((-2, EffectLabelKey(dim), EffectWord(dim, d), d > 0, d > 0)); }
            Rel("close", dClose);
            Rel("trust", dTrust);
            Rel("respect", dRespect);
            if (energySpent > 0) items.Add((-1, EnergyLabelKey, Loc.Format("game.soc.out.energy", energySpent, state.player.energy), false, false));
            void Fill(ScrollView body)
            {
                body.Add(Text(message, "soc-fx-headline", "bold"));
                if (items.Count > 0) body.Add(EffectBox(state, items, t));
            }
            int score = dClose + dTrust + dRespect;
            if (inline == null)
            {
                OpenResultCard(host, state, GameText.TeacherName(t), null, null, Fill, onContinue, null, t, score);
                return;
            }
            inline.parent.Q<InteractionSceneView>()?.React(score);
            inline.Clear();
            inline.scrollOffset = Vector2.zero;
            Fill(inline);
            var next = Box("st-modal-cta");
            next.Add(Text(Loc.Get("game.cev.continue"), "st-modal-cta-label", "bold"));
            Tap(next, () => { if (next.panel != null) onContinue?.Invoke(); });
            inline.Add(next);
        }

        /// <summary>
        /// ตารางสถานะ 3 ช่องของครู หน้าตาเดียวกับของนักเรียน (ผู้ออกแบบสั่ง 2026-12-11)
        /// ความเชื่อใจกับความนับถือใช้ชื่อสถานะหลักตามค่า (ไม่มีสถานะพิเศษที่ผูกกับนิสัยนักเรียน)
        /// ความสนิทใช้คำของครู (ยังไม่รู้จัก เฉยๆ รู้จักกัน สนิท สนิทมาก) แตะแล้วบอกความประทับใจที่ครูมีต่อคุณ
        /// </summary>
        public static VisualElement BuildTeacherStatusGrid(GameState state, Teacher t, Relation rel)
        {
            var wrap = Box("soc-status-wrap");
            var desc = Box("soc-st-desc");
            desc.style.display = DisplayStyle.None;
            var descTitle = Text("", "soc-st-desc-title", "bold");
            var descText = Text("", "soc-st-desc-txt");
            desc.Add(descTitle);
            desc.Add(descText);
            var cells = new List<VisualElement>();
            var grid = Box("soc-status-grid");
            bool known = rel != null && rel.known;

            void AddCell(string dim, string value, string tone, string detail)
            {
                var cell = StatusCell(Loc.Get("game.people.bar." + dim), value, tone, false);
                Tap(cell, () =>
                {
                    bool was = cell.ClassListContains("selected");
                    foreach (var c in cells) c.RemoveFromClassList("selected");
                    if (was) { desc.style.display = DisplayStyle.None; return; }
                    cell.AddToClassList("selected");
                    descTitle.text = value.Replace('\n', ' ');
                    descText.text = detail;
                    desc.style.display = DisplayStyle.Flex;
                });
                cells.Add(cell);
                grid.Add(cell);
            }

            int close = rel?.close ?? 0;
            string tier = !known ? "unknown" : close >= 70 ? "very_close" : close >= 45 ? "close" : close >= 20 ? "known" : "neutral";
            string closeTone = !known ? "neutral" : close >= 45 ? "good" : close >= 20 ? "neutral" : "warn";
            AddCell("close", Loc.Get("game.people.tier." + tier), closeTone, Loc.Get(StudyPlan.ImpressionKey(state, t)));

            int trust = rel?.trust ?? 0;
            int ti = !known ? 1 : trust >= 91 ? 6 : trust >= 78 ? 5 : trust >= 62 ? 4 : trust >= 45 ? 3 : trust >= 27 ? 2 : trust >= 13 ? 1 : 0;
            var tSt = SocialCatalog.TrustStatuses[ti];
            AddCell("trust", Loc.Get("game.soc.st.trust." + tSt.Id), tSt.Tone, Loc.Get("game.soc.st.trust." + tSt.Id + ".desc"));

            int resp = rel?.respect ?? 0;
            int ri = !known ? 2 : resp >= 91 ? 6 : resp >= 78 ? 5 : resp >= 62 ? 4 : resp >= 45 ? 3 : resp >= 27 ? 2 : resp >= 13 ? 1 : 0;
            var rSt = SocialCatalog.RespectStatuses[ri];
            AddCell("respect", Loc.Get("game.soc.st.respect." + rSt.Id), rSt.Tone, Loc.Get("game.soc.st.respect." + rSt.Id + ".desc"));

            wrap.Add(grid);
            wrap.Add(desc);
            return wrap;
        }

        /// <summary>ป้ายอารมณ์บนหัวการ์ดผลลัพธ์: อีโมจิ + ชื่ออารมณ์ สีตามกลุ่มอารมณ์</summary>
        static VisualElement MoodTagOf(PeopleSystem.MoodInfo mood)
        {
            var tag = Box("soc-res-mood", MoodTone(mood.Id));
            tag.Add(Emoji(mood.Emoji, "soc-res-mood-em"));
            tag.Add(Text(Loc.Get("game.people.mood." + mood.Id), "soc-res-mood-txt", "bold"));
            return tag;
        }

        /// <summary>กลุ่มสีของอารมณ์: good เขียว · calm เทา · tense ส้ม · angry แดง · sad เขียวน้ำทะเลเข้ม</summary>
        static string MoodTone(string id)
        {
            switch (id)
            {
                case "happy": case "excited": case "focused": case "fired_up": case "calm": return "good";
                case "stressed": case "annoyed": return "tense";
                case "angry": case "furious": return "angry";
                case "hurt": case "down": case "anxious_fear": case "depressed": return "sad";
                default: return "calm";
            }
        }

        /// <summary>
        /// เคาะบรรทัดให้สมดุล (ผู้ออกแบบสั่ง 2026-12-11 แทนแบบตัดที่ช่องว่าง ซึ่งทิ้งคำเดียวค้างบรรทัดเมื่อวลีไทยยาวไม่มีช่องว่าง)
        /// ไม่แทรกตัวขึ้นบรรทัดเอง แต่หาความกว้างแคบสุดที่ข้อความยังได้จำนวนบรรทัดเท่าเดิม แล้วบีบป้ายให้กว้างเท่านั้นและวางกึ่งกลาง
        /// ทำงานร่วมกับ ThaiWordWrap (U+200B) จึงเลือกจุดตัดระหว่างคำไทยเท่านั้น บรรทัดยาวใกล้เคียงกัน ไม่ตัดกลางคำ และไม่เหลือคำเดียวค้าง
        /// คำนวณใหม่เมื่อพื้นที่ของกล่องแม่เปลี่ยน · ใช้กับข้อความจัดกึ่งกลาง
        /// </summary>
        public static void BalanceLines(Label label)
        {
            if (label == null) return;
            float lastAvail = -1f;
            string lastText = null;
            label.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var parent = label.parent;
                if (parent == null || string.IsNullOrEmpty(label.text)) return;
                string wrapped = ThaiWordWrap.Wrap(label.text);
                if (!ReferenceEquals(wrapped, label.text) && !string.Equals(wrapped, label.text, StringComparison.Ordinal))
                    ((INotifyValueChanged<string>)label).SetValueWithoutNotify(wrapped);
                float padBorder = label.resolvedStyle.paddingLeft + label.resolvedStyle.paddingRight
                    + label.resolvedStyle.borderLeftWidth + label.resolvedStyle.borderRightWidth;
                float avail = parent.contentRect.width - label.resolvedStyle.marginLeft - label.resolvedStyle.marginRight - padBorder;
                if (avail <= 1f || (Mathf.Abs(avail - lastAvail) < 1f && lastText == label.text)) return;
                lastAvail = avail;
                lastText = label.text;
                string text = label.text;
                float Height(float w) => label.MeasureTextSize(text, w, VisualElement.MeasureMode.AtMost, 0, VisualElement.MeasureMode.Undefined).y;
                float full = Height(avail);
                float oneLine = label.MeasureTextSize("ก", 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).y;
                if (oneLine <= 0f || full <= oneLine * 1.5f)
                {
                    // บรรทัดเดียวพอดี ไม่ต้องบีบ
                    label.style.maxWidth = StyleKeyword.Null;
                    return;
                }
                float lo = avail * 0.45f, hi = avail;
                for (int it = 0; it < 10; it++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Height(mid) <= full + 0.5f) hi = mid; else lo = mid;
                }
                label.style.maxWidth = Mathf.Ceil(hi + padBorder) + 2f;
                label.style.alignSelf = Align.Center;
            });
        }

        /// <summary>การ์ดผลลัพธ์แบบข้อความเดียว (ผลให้ของ ชวนเล่น ยืมเงิน ติว ลอกการบ้าน การกระทำกับครู)</summary>
        public static void OpenMessageResultCard(VisualElement host, GameState state, string title, Student who, string message, Action onContinue = null)
        {
            if (string.IsNullOrEmpty(message)) { onContinue?.Invoke(); return; }
            OpenResultCard(host, state, title, null, who,
                body => body.Add(Text(message, "soc-fx-headline", "bold")), onContinue, tone: 1);
        }

        /// <summary>ปุ่มหลักค้างล่างสุดของหน้าย่อย (น้ำเงินดำ) ข้อความซ้าย ค่าใช้จ่ายขวา</summary>
        static (VisualElement bar, VisualElement btn, Label label) AddFooterButton(VisualElement card, string text, LineIconKind? costIcon = null, string cost = null)
        {
            var bar = Box("soc-footer");
            var btn = Box("soc-cta");
            var label = Text(text, "soc-cta-label", "bold");
            btn.Add(label);
            if (costIcon.HasValue && !string.IsNullOrEmpty(cost))
            {
                var c = Box("soc-cta-cost");
                c.Add(Icon(costIcon.Value, "soc-cta-cost-icon"));
                c.Add(Text(cost, "soc-cta-cost-txt", "medium"));
                btn.Add(c);
            }
            bar.Add(btn);
            card.Add(bar);
            return (bar, btn, label);
        }

        /// <summary>ชิปค่าใช้จ่ายแบบไอคอนเส้น + ตัวเลข หรือข้อความล้วน (tone: free · hot · ว่าง)</summary>
        static VisualElement CostChip(LineIconKind? icon, string text, string tone = null)
        {
            var chip = Box("soc-chip");
            if (!string.IsNullOrEmpty(tone)) chip.AddToClassList(tone);
            if (icon.HasValue) chip.Add(Icon(icon.Value, "soc-chip-icon"));
            chip.Add(Text(text, "soc-chip-txt", "bold"));
            return chip;
        }

        /// <summary>ตารางการ์ด 2 คอลัมน์ (เติมช่องว่างให้แถวสุดท้ายถ้าเป็นเลขคี่)</summary>
        static VisualElement CardGrid(IList<VisualElement> cards)
        {
            var grid = Box("soc-card-grid");
            for (int i = 0; i < cards.Count; i += 2)
            {
                var row = Box("soc-card-row");
                cards[i].AddToClassList("l");
                row.Add(cards[i]);
                var right = i + 1 < cards.Count ? cards[i + 1] : Box("soc-card", "spacer");
                right.AddToClassList("r");
                row.Add(right);
                grid.Add(row);
            }
            return grid;
        }

        static VisualElement EmptyState(string emoji, string title, string desc)
        {
            var empty = Box("soc-empty-box");
            empty.Add(Emoji(emoji, "soc-empty-emoji"));
            empty.Add(Text(title, "soc-empty-title", "bold"));
            if (!string.IsNullOrEmpty(desc)) empty.Add(Text(desc, "soc-empty-desc"));
            return empty;
        }

        // ================= 1. Status Grid 3 ช่อง (จัดกึ่งกลาง แสดงสถานะอย่างเดียว ไม่มี Modal ซ้อน) =================

        public static VisualElement BuildStatusGrid(VisualElement modalHost, GameState state, Student s, Relation rel)
        {
            var wrap = Box("soc-status-wrap");
            var cSt = SocialSystem.EvaluateCloseStatus(state, s, rel);
            var tSt = SocialSystem.EvaluateTrustStatus(state, s, rel);
            var rSt = SocialSystem.EvaluateRespectStatus(state, s, rel);

            // แตะช่องเพื่อดูว่าสถานะนั้นหมายความว่าอะไร แตะซ้ำเพื่อซ่อน
            var desc = Box("soc-st-desc");
            desc.style.display = DisplayStyle.None;
            var descTitle = Text("", "soc-st-desc-title", "bold");
            var descText = Text("", "soc-st-desc-txt");
            desc.Add(descTitle);
            desc.Add(descText);
            var cells = new List<VisualElement>();

            var grid = Box("soc-status-grid");
            void AddCell(string dim, SocialCatalog.StatusDef st, SocialCatalog.StatusDef[] statuses, int unlocked)
            {
                string label = SocialSystem.StatusName(dim, st.Id);
                var cell = StatusCell(Loc.Get("game.people.bar." + dim), Loc.Get("game.soc.st." + dim + "." + st.Id), st.Tone, st.IsSpecial);
                Tap(cell, () =>
                {
                    bool was = cell.ClassListContains("selected");
                    foreach (var c in cells) c.RemoveFromClassList("selected");
                    if (was) { desc.style.display = DisplayStyle.None; return; }
                    cell.AddToClassList("selected");
                    descTitle.text = label;
                    descText.text = Loc.Get("game.soc.st." + dim + "." + st.Id + ".desc");
                    if (rel?.known == true)
                    {
                        var past = statuses.Where((item, i) => item.Id != st.Id && (unlocked & (1 << i)) != 0)
                            .Select(item => SocialSystem.StatusName(dim, item.Id)).ToArray();
                        if (past.Length > 0)
                            descText.text += "\n" + Loc.Format("game.soc.mem.past", string.Join(", ", past));
                    }
                    desc.style.display = DisplayStyle.Flex;
                });
                cells.Add(cell);
                grid.Add(cell);
            }
            AddCell("close", cSt, SocialCatalog.CloseStatuses, rel?.unlockedCloseMask ?? 0);
            AddCell("trust", tSt, SocialCatalog.TrustStatuses, rel?.unlockedTrustMask ?? 0);
            AddCell("respect", rSt, SocialCatalog.RespectStatuses, rel?.unlockedRespectMask ?? 0);
            if (rel != null && (rel.hate >= HostilityCatalog.HateTiers[1].MinHate || rel.tagBurned))
            {
                var hSt = HostilitySystem.ViewOf(state, s, rel);
                var hCell = StatusCell(Loc.Get("game.hos.bar.hate"), hSt.Name, hSt.Tone, hSt.IsTag);
                Tap(hCell, () =>
                {
                    bool was = hCell.ClassListContains("selected");
                    foreach (var c in cells) c.RemoveFromClassList("selected");
                    if (was) { desc.style.display = DisplayStyle.None; return; }
                    hCell.AddToClassList("selected");
                    descTitle.text = Loc.Format("game.hos.st.title_val", hSt.Name, rel.hate);
                    descText.text = hSt.Desc;
                    desc.style.display = DisplayStyle.Flex;
                });
                cells.Add(hCell);
                grid.Add(hCell);
            }
            wrap.Add(grid);
            wrap.Add(desc);
            return wrap;
        }

        static VisualElement StatusCell(string dimLabel, string statusText, string tone, bool isSpecial)
        {
            var cell = Box("soc-st-cell", tone);
            if (isSpecial) cell.AddToClassList("special-mark");
            var top = Box("soc-st-cell-top");
            top.Add(Text(dimLabel, "soc-st-dim"));
            // สถานะพิเศษมีดาวเล็กแยกเป็นตัวของมันเอง ระยะห่างคุมด้วย margin ไม่ใช้ช่องว่าง
            if (isSpecial) top.Add(Text("✦", "soc-st-star", "bold"));
            cell.Add(top);
            var value = Text(statusText, "soc-st-val", "bold");
            value.tooltip = statusText;
            cell.Add(value);
            return cell;
        }

        // ================= 2. แถบจิตใจและสถานการณ์ของ NPC =================

        public static VisualElement BuildNpcMindStrip(GameState state, Student s, Relation rel)
        {
            var (hap, pain, stress, sitId) = SocialSystem.PeekNpcMind(state, s, rel);
            bool known = rel != null && rel.known;
            var box = Box("soc-mind-box");

            var head = Box("soc-mind-head");
            head.Add(Text(Loc.Get("game.soc.mind.situation_label"), "soc-mind-kicker", "bold"));
            head.Add(Text(Loc.Get("game.soc.sit." + sitId), "soc-mind-sit", "medium"));
            box.Add(head);

            var chips = Box("soc-mind-chips");
            string hapTag = hap >= 72 ? "high" : hap <= 38 ? "low" : "mid";
            string painTag = pain >= 55 ? "high" : pain >= 28 ? "mid" : "low";
            string stressTag = stress >= 62 ? "high" : stress >= 35 ? "mid" : "low";
            chips.Add(MindChip("😊", Loc.Get("game.soc.mind.hap." + hapTag), hapTag == "high" ? "good" : hapTag == "low" ? "warn" : "neutral"));
            chips.Add(MindChip("🩹", known ? Loc.Get("game.soc.mind.pain." + painTag) : Loc.Get("game.people.locked_val"), painTag == "high" ? "bad" : painTag == "mid" ? "warn" : "neutral"));
            chips.Add(MindChip("⚡", known ? Loc.Get("game.soc.mind.stress." + stressTag) : Loc.Get("game.people.locked_val"), stressTag == "high" ? "bad" : stressTag == "mid" ? "warn" : "neutral"));
            box.Add(chips);
            return box;
        }

        static VisualElement MindChip(string em, string text, string tone)
        {
            var c = Box("soc-mind-chip", tone);
            c.Add(Emoji(em, "soc-mind-chip-em"));
            c.Add(Text(text, "soc-mind-chip-txt", "medium"));
            return c;
        }

        // ================= 3. การ์ดข้อดี-ข้อเสียแถวเดียวแบ่งซ้ายขวา พร้อมหัวข้อนิสัยสั้น ๆ =================

        // ================= 4. ผังครอบครัว NPC (Family Tree — เพื่อนสนิทขึ้นไปเท่านั้น) =================

        public static VisualElement BuildFamilyTreeCard(GameState state, Student s, Relation rel, bool isMe)
        {
            // R17: ส่วนเรียบในข้อมูลตัวละคร แถวละคน (ชื่อความสัมพันธ์กับอายุ บรรทัดรองเป็นอาชีพและความใกล้ชิด)
            var sec = Box("pf-sec");
            sec.Add(Text(Loc.Get("game.people.profile.family"), "pf-title", "medium"));
            bool unlocked = SocialSystem.CanViewFamilyTree(state, s, rel, isMe);
            if (!unlocked)
            {
                sec.Add(LockedRow(Loc.Get("game.soc.fam.locked_hint")));
                return sec;
            }

            var fam = SocialSystem.BuildFamilyTree(state, s);
            int i = 0;
            foreach (var m in fam.Members)
            {
                var row = Box("pf-person");
                if (i++ == 0) row.AddToClassList("first");
                var t = Box("pf-person-text");
                t.Add(Text(Loc.Format("game.soc.fam.row_title", Loc.Get("game.soc.fam.rel." + m.RelationKey), m.Age), "pf-person-name", "medium"));
                t.Add(Text(Loc.Format("game.soc.fam.row_sub", Loc.Get("cc.job." + m.JobId), Loc.Get("game.soc.fam.tone." + m.BondTone)), "pf-person-sub"));
                row.Add(t);
                sec.Add(row);
            }
            return sec;
        }

        // ================= 5. คนสำคัญ (2–3 คนในข้อมูลตัวละคร + ปุ่มข้อความ "ดูทั้งหมด" เปิดผังเส้นโยง) =================

        public static VisualElement BuildRelationshipTreeCard(VisualElement modalHost, GameState state, Student s, Relation rel, bool isMe, Action<Student> onJumpStudent)
        {
            var sec = Box("pf-sec");
            string nick = !string.IsNullOrEmpty(GameText.Nick(s)) ? GameText.Nick(s) : GameText.First(s);
            sec.Add(Text(Loc.Format("game.people.profile.important_people", nick), "pf-title", "medium"));
            int tier = SocialSystem.RelationshipTreeTier(state, s, rel, isMe);
            if (tier == 0)
            {
                sec.Add(LockedRow(Loc.Get("game.soc.tree.locked_0")));
                return sec;
            }

            var tree = SocialSystem.BuildRelationshipTree(state, s, rel);
            var unlocked = tree.Nodes
                .Where(n => n.UnlockTier <= tier && n.StudentId >= 0 && n.StudentId < state.world.students.Count)
                .ToList();

            int previewMax = Math.Min(3, unlocked.Count);
            for (int i = 0; i < previewMax; i++)
            {
                var node = unlocked[i];
                var target = state.world.students[node.StudentId];
                var row = Box("pf-person", "tap");
                if (i == 0) row.AddToClassList("first");
                var av = Box("pf-person-av");
                var chibi = new ChibiView { HeadOnly = true, Data = PeopleSystem.AppearanceOf(state, target) };
                chibi.AddToClassList("gm-avatar-chibi");
                av.Add(chibi);
                row.Add(av);
                var t = Box("pf-person-text");
                t.Add(Text(GameText.FullName(target), "pf-person-name", "medium"));
                t.Add(Text(Loc.Get("game.soc.tree.link." + node.LinkKind), "pf-person-sub"));
                row.Add(t);
                row.Add(Icon(LineIconKind.ChevronRight, "pf-person-chev"));
                var picked = target;
                Tap(row, () => onJumpStudent?.Invoke(picked));
                sec.Add(row);
            }

            var viewAllBtn = Box("soc-link-btn");
            viewAllBtn.Add(Text(Loc.Get("game.soc.tree.view_all"), "soc-link-txt", "bold"));
            viewAllBtn.Add(Icon(LineIconKind.ChevronRight, "soc-link-icon"));
            Tap(viewAllBtn, () => OpenRelationshipGraphModal(modalHost, state, s, rel, isMe, onJumpStudent));
            sec.Add(viewAllBtn);
            return sec;
        }

        static VisualElement LockedRow(string text)
        {
            var row = Box("pf-locked");
            row.Add(Icon(LineIconKind.Lock, "pf-locked-icon"));
            row.Add(Text(text, "pf-locked-txt"));
            return row;
        }

        // ================= หน้าต่าง Clique Hub (จัดการแก๊งหลัก/สำรอง/อิสระ, ก่อตั้งแก๊ง, ดูแก๊งในห้อง) =================

        public static void OpenCliqueHubModal(VisualElement host, GameState state, int roomId, Action<Student> onJumpStudent, Action onChanged)
        {
            if (host == null || state == null) return;
            CliqueSystem.Ensure(state);
            var soc = state.social;
            var rm = roomId >= 0 && roomId < state.world.rooms.Count ? state.world.rooms[roomId] : null;
            string roomName = rm != null ? GameText.RoomLabel(rm) : "";

            var (scrim, _, body) = OpenCenterDialog(host,
                Loc.Get("game.soc.clique.ui.hub_title"),
                Loc.Format("game.soc.clique.ui.hub_sub", roomName),
                "🤝");

            void RefreshHub()
            {
                scrim.RemoveFromHierarchy();
                onChanged?.Invoke();
                OpenCliqueHubModal(host, state, roomId, onJumpStudent, onChanged);
            }

            // 1. สถานะแก๊งของฉัน (Primary + Secondary / Floater + Double-Agent Suspicion)
            var myBox = Box("gm-modal-box");
            myBox.Add(Text(Loc.Get("game.soc.clique.ui.my_section"), "gm-modal-section-title", "bold"));

            var myIds = CliqueSystem.PlayerCliqueIds(state);
            if (myIds.Count == 0)
            {
                myBox.Add(Text(Loc.Get("game.soc.clique.ui.floater_status"), "gm-modal-detail", "bold"));
                myBox.Add(Text(Loc.Get("game.soc.clique.perk.floater"), "gm-modal-locked-hint"));
            }
            else
            {
                foreach (int cid in myIds)
                {
                    var c = CliqueSystem.FindClique(state, cid);
                    if (c == null) continue;
                    bool isPrim = cid == soc.playerPrimaryCliqueId;
                    var up = CliqueSystem.FindOrCreateUpkeep(state, cid);
                    bool isLeader = c.leaderId == state.player.studentId;

                    var card = Box("soc-tree-link-row", isPrim ? "bestie" : "clique");
                    var col = Box("soc-tree-link-left");
                    string roleBadge = isPrim
                        ? Loc.Get("game.soc.clique.ui.primary_badge")
                        : Loc.Get("game.soc.clique.ui.secondary_badge");
                    if (isLeader) roleBadge += " / " + Loc.Get("game.soc.clique.role.leader");
                    col.Add(Text(CliqueSystem.CliqueDisplayName(state, c) + " (" + roleBadge + ")", "soc-tree-name", "bold"));
                    col.Add(Text(Loc.Format("game.soc.clique.ui.standing_line", up.standing, c.cohesion, c.memberIds.Count), "soc-act-meta"));
                    col.Add(Text(Loc.Get("game.soc.clique.perk." + (c.dominantGroup == "mixed" ? "ordinary" : c.dominantGroup)), "gm-modal-locked-hint"));
                    card.Add(col);
                    myBox.Add(card);

                    var btnRow = Box("gm-modal-tabs");
                    int targetCid = cid;
                    if (!isPrim)
                    {
                        var swBtn = Box("gm-modal-tab");
                        swBtn.Add(Text(Loc.Get("game.soc.clique.ui.set_primary"), "gm-modal-tab-label", "bold"));
                        Tap(swBtn, () => { CliqueSystem.TrySwitchPrimaryClique(state, targetCid); SaveQuiet(state); RefreshHub(); });
                        btnRow.Add(swBtn);
                    }
                    if (!isLeader && up.standing >= 76)
                    {
                        var ldrBtn = Box("gm-modal-tab");
                        ldrBtn.Add(Text(Loc.Get("game.soc.clique.ui.challenge_leader"), "gm-modal-tab-label", "bold"));
                        Tap(ldrBtn, () => { CliqueSystem.TryChallengeCliqueLeadership(state, targetCid); SaveQuiet(state); RefreshHub(); });
                        btnRow.Add(ldrBtn);
                    }
                    var lvBtn = Box("gm-modal-tab");
                    lvBtn.Add(Text(Loc.Get("game.soc.clique.ui.leave_btn"), "gm-modal-tab-label", "bold"));
                    Tap(lvBtn, () => { CliqueSystem.LeaveClique(state, targetCid); SaveQuiet(state); RefreshHub(); });
                    btnRow.Add(lvBtn);
                    myBox.Add(btnRow);
                }
            }

            if (soc.doubleAgentSuspicion > 0)
            {
                var warn = Box("soc-mem-banner", "warn");
                warn.Add(Text(Loc.Format("game.soc.clique.ui.suspicion_warn", soc.doubleAgentSuspicion), "soc-mem-banner-txt", "medium"));
                myBox.Add(warn);
            }

            // ปุ่มก่อตั้งแก๊งใหม่
            var foundBtn = Box("soc-tree-all-btn");
            foundBtn.Add(Text(Loc.Get("game.soc.clique.ui.found_btn"), "soc-tree-all-label", "bold"));
            foundBtn.Add(Icon(LineIconKind.ChevronRight, "soc-tree-all-arrow"));
            Tap(foundBtn, () =>
            {
                scrim.RemoveFromHierarchy();
                OpenFoundCliqueModal(host, state, () =>
                {
                    SaveQuiet(state);
                    onChanged?.Invoke();
                    OpenCliqueHubModal(host, state, roomId, onJumpStudent, onChanged);
                });
            });
            myBox.Add(foundBtn);
            body.Add(myBox);

            // 2. แก๊งทั้งหมดในห้องนี้
            var roomBox = Box("gm-modal-box");
            roomBox.Add(Text(Loc.Format("game.soc.clique.ui.room_section", roomName), "gm-modal-section-title", "bold"));
            var cliques = CliqueSystem.CliquesInRoom(state, roomId);
            if (cliques.Count == 0)
            {
                roomBox.Add(Text(Loc.Get("game.soc.clique.ui.none_in_room"), "gm-modal-locked-hint"));
            }
            else
            {
                foreach (var c in cliques)
                {
                    var card = Box("soc-act-row");
                    var info = Box("soc-act-info");
                    string ldrName = c.leaderId >= 0 && c.leaderId < state.world.students.Count
                        ? GameText.Nick(state.world.students[c.leaderId]) : "-";
                    string domLabel = c.dominantGroup == "mixed"
                        ? Loc.Get("game.soc.clique.ui.mixed_group")
                        : Loc.Get("cc.group." + c.dominantGroup);
                    info.Add(Text(CliqueSystem.CliqueDisplayName(state, c) + " (" + domLabel + ")", "soc-act-name", "bold"));
                    info.Add(Text(Loc.Format("game.soc.clique.ui.clique_meta", ldrName, c.memberIds.Count, c.cohesion, c.status), "soc-act-meta"));
                    if (!string.IsNullOrEmpty(c.lastActivityKey))
                        info.Add(Text(Loc.Get("game.soc.clique.act." + c.lastActivityKey), "gm-modal-locked-hint"));

                    // แสดงสมาชิกย่อยที่คลิกข้ามไปดูโปรไฟล์ได้
                    var memWrap = Box("gm-trait-chips");
                    foreach (int mid in c.memberIds)
                    {
                        if (mid < 0 || mid >= state.world.students.Count) continue;
                        var ms = state.world.students[mid];
                        var chip = Box("gm-trait-chip", mid == c.leaderId ? "pro" : "neutral");
                        chip.Add(Text(GameText.Nick(ms), "gm-trait-chip-text", "medium"));
                        var picked = ms;
                        Tap(chip, () => { scrim.RemoveFromHierarchy(); onJumpStudent?.Invoke(picked); });
                        memWrap.Add(chip);
                    }
                    info.Add(memWrap);

                    if (!CliqueSystem.IsPlayerInClique(state, c.id) && CliqueSystem.CanJoinClique(state, c, out _))
                    {
                        var jRow = Box("gm-modal-tabs");
                        int jCid = c.id;
                        var jPrim = Box("gm-modal-tab");
                        jPrim.Add(Text(Loc.Get("game.soc.clique.ui.join_primary_short"), "gm-modal-tab-label", "bold"));
                        Tap(jPrim, () => { CliqueSystem.TryJoinClique(state, jCid, asPrimary: true); SaveQuiet(state); RefreshHub(); });
                        jRow.Add(jPrim);

                        if (!CliqueSystem.IsPlayerFloater(state))
                        {
                            var jSec = Box("gm-modal-tab");
                            jSec.Add(Text(Loc.Get("game.soc.clique.ui.join_secondary_short"), "gm-modal-tab-label", "bold"));
                            Tap(jSec, () => { CliqueSystem.TryJoinClique(state, jCid, asPrimary: false); SaveQuiet(state); RefreshHub(); });
                            jRow.Add(jSec);
                        }
                        info.Add(jRow);
                    }

                    card.Add(info);
                    roomBox.Add(card);
                }
            }
            body.Add(roomBox);
        }

        static void OpenFoundCliqueModal(VisualElement host, GameState state, Action onDone)
        {
            var (scrim, _, body) = OpenCenterDialog(host,
                Loc.Get("game.soc.clique.ui.found_title"),
                Loc.Get("game.soc.clique.ui.found_desc"),
                "👑");

            int myId = state.player.studentId;
            var eligible = state.relations
                .Where(r => r != null && r.known && r.student >= 0 && r.student != myId && r.student < state.world.students.Count
                    && r.close >= 58 && r.trust >= 50 && !SocialSystem.IsGraduatedOrInactive(state.world.students[r.student]))
                .OrderByDescending(r => r.close + r.trust)
                .Select(r => state.world.students[r.student])
                .Take(12)
                .ToList();

            var selected = new HashSet<int>();
            string pickedGroup = CliqueSystem.GroupNameOf(state.Me);

            var grpBox = Box("gm-modal-box");
            grpBox.Add(Text(Loc.Get("game.soc.clique.ui.pick_group"), "gm-modal-section-title", "bold"));
            var grpChips = Box("gm-trait-chips");
            var grpEls = new Dictionary<string, VisualElement>();
            foreach (string g in CreationCatalog.Groups)
            {
                string gg = g;
                var ch = Box("gm-trait-chip", gg == pickedGroup ? "pro" : "neutral");
                ch.Add(Text(Loc.Get("cc.group." + gg), "gm-trait-chip-text", "medium"));
                Tap(ch, () =>
                {
                    pickedGroup = gg;
                    foreach (var kv in grpEls)
                    {
                        kv.Value.EnableInClassList("pro", kv.Key == pickedGroup);
                        kv.Value.EnableInClassList("neutral", kv.Key != pickedGroup);
                    }
                });
                grpEls[gg] = ch;
                grpChips.Add(ch);
            }
            grpBox.Add(grpChips);
            body.Add(grpBox);

            var memBox = Box("gm-modal-box");
            memBox.Add(Text(Loc.Get("game.soc.clique.ui.pick_members"), "gm-modal-section-title", "bold"));
            if (eligible.Count < 2)
            {
                memBox.Add(Text(Loc.Get("game.soc.clique.err.found_need_2"), "gm-modal-locked-hint"));
            }
            else
            {
                foreach (var fs in eligible)
                {
                    int fid = fs.id;
                    var row = Box("soc-act-row");
                    var inf = Box("soc-act-info");
                    inf.Add(Text(GameText.FullName(fs), "soc-act-name", "bold"));
                    inf.Add(Text(Loc.Get("cc.group." + CliqueSystem.GroupNameOf(fs)), "soc-act-meta"));
                    row.Add(inf);
                    Tap(row, () =>
                    {
                        if (selected.Contains(fid)) selected.Remove(fid);
                        else if (selected.Count < 5) selected.Add(fid);
                        row.EnableInClassList("selected", selected.Contains(fid));
                    });
                    memBox.Add(row);
                }
            }
            body.Add(memBox);

            var confirmBtn = Box("soc-tree-all-btn");
            confirmBtn.Add(Text(Loc.Get("game.soc.clique.ui.found_confirm"), "soc-tree-all-label", "bold"));
            Tap(confirmBtn, () =>
            {
                var res = CliqueSystem.TryFoundCustomClique(state, "", pickedGroup, selected.ToList());
                if (res.Ok)
                {
                    scrim.RemoveFromHierarchy();
                    onDone?.Invoke();
                }
            });
            body.Add(confirmBtn);
        }

        sealed class GraphLinesCanvas : VisualElement
        {
            public readonly List<(Vector2 from, Vector2 to, Color color, float width, bool dashed)> Edges = new List<(Vector2, Vector2, Color, float, bool)>();

            public GraphLinesCanvas()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext ctx)
            {
                var p = ctx.painter2D;
                p.lineCap = LineCap.Round;
                foreach (var e in Edges)
                {
                    p.strokeColor = e.color;
                    p.lineWidth = e.width;
                    if (!e.dashed)
                    {
                        p.BeginPath();
                        p.MoveTo(e.from);
                        p.LineTo(e.to);
                        p.Stroke();
                    }
                    else
                    {
                        Vector2 diff = e.to - e.from;
                        float len = diff.magnitude;
                        if (len < 1f) continue;
                        Vector2 dir = diff / len;
                        const float dash = 6f, gap = 5f;
                        for (float d = 0f; d < len; d += dash + gap)
                        {
                            float d2 = Mathf.Min(len, d + dash);
                            p.BeginPath();
                            p.MoveTo(e.from + dir * d);
                            p.LineTo(e.from + dir * d2);
                            p.Stroke();
                        }
                    }
                }
            }
        }

        public static void OpenRelationshipGraphModal(VisualElement host, GameState state, Student s, Relation rel, bool isMe, Action<Student> onJumpStudent)
        {
            int tier = SocialSystem.RelationshipTreeTier(state, s, rel, isMe);
            var tree = SocialSystem.BuildRelationshipTree(state, s, rel);
            string nick = GameText.Nick(s);

            var (scrim, _, body) = OpenCenterDialog(host,
                Loc.Format("game.soc.tree.modal_title", nick),
                Loc.Format("game.soc.tree.circle_line", Loc.Get(tree.CircleArchetypeKey)),
                "🕸️");

            if (!isMe)
            {
                var posBanner = Box("soc-mem-banner", "info");
                posBanner.Add(Text(Loc.Format("game.soc.tree.pos_line", Loc.Get(tree.PlayerPositionKey)), "soc-mem-banner-txt", "medium"));
                body.Add(posBanner);
            }

            var unlocked = tree.Nodes
                .Where(n => n.UnlockTier <= tier && n.StudentId >= 0 && n.StudentId < state.world.students.Count)
                .ToList();

            // เวทีผังเส้นยืดโยง (300 x 300) แสดงตัวละครหลักตรงกลางและเส้นโยงไปยังทุกคนรอบข้างรวมถึงผู้เล่น
            const float stageW = 312f;
            const float stageH = 312f;
            var stage = Box("soc-graph-stage");
            stage.style.width = stageW;
            stage.style.height = stageH;

            var canvas = new GraphLinesCanvas();
            canvas.style.position = Position.Absolute;
            canvas.style.left = 0;
            canvas.style.top = 0;
            canvas.style.right = 0;
            canvas.style.bottom = 0;
            stage.Add(canvas);

            Vector2 center = new Vector2(stageW * 0.5f, stageH * 0.5f);

            // รวมโหนดทั้งหมดรอบวง: ผู้เล่น (ถ้าไม่ได้ดูตัวเอง) + โหนด NPC ที่ปลดล็อก
            var ringItems = new List<(Student st, string kind, bool isPlayerNode)>();
            if (!isMe && state.Me != null)
            {
                string playerKind = rel != null && rel.close >= 68 ? "bestie"
                    : (rel != null && (rel.hadRift || rel.npcPain >= 45) ? "tension" : "clique");
                ringItems.Add((state.Me, playerKind, true));
            }
            foreach (var n in unlocked)
                ringItems.Add((state.world.students[n.StudentId], n.LinkKind, false));

            float radius = 110f;
            int total = Math.Max(1, ringItems.Count);
            for (int i = 0; i < ringItems.Count; i++)
            {
                var (target, kind, isPlayerNode) = ringItems[i];
                float angle = -Mathf.PI * 0.5f + (2f * Mathf.PI * i / total);
                Vector2 pos = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                Color lineCol = isPlayerNode ? ChibiView.Hex("#00803C")
                    : kind == "bestie" ? ChibiView.Hex("#00DB66")
                    : kind == "clique" ? ChibiView.Hex("#00D1A3")
                    : (kind == "rival" || kind == "tension") ? ChibiView.Hex("#B3261E")
                    : ChibiView.Hex("#94A3B8");
                float lineW = (isPlayerNode || kind == "bestie") ? 3f : (kind == "rival" || kind == "tension") ? 2.4f : 1.8f;
                bool dashed = kind == "study_mate" || kind == "acquaintance" || kind == "tension";
                canvas.Edges.Add((center, pos, lineCol, lineW, dashed));

                var nodeEl = Box("soc-graph-node", isPlayerNode ? "player" : kind);
                nodeEl.style.left = pos.x - 38f;
                nodeEl.style.top = pos.y - 30f;

                var av = Box("soc-graph-av");
                var ch = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(state, target) };
                ch.AddToClassList("gm-avatar-chibi");
                av.Add(ch);
                nodeEl.Add(av);

                string shortName = isPlayerNode ? Loc.Get("game.people.tier.me") : GameText.Nick(target);
                nodeEl.Add(Text(shortName, "soc-graph-name", "bold"));
                string tagText = isPlayerNode
                    ? SocialSystem.StatusName("close", SocialSystem.EvaluateCloseStatus(state, s, rel).Id)
                    : Loc.Get("game.soc.tree.link_short." + kind);
                nodeEl.Add(Text(tagText, "soc-graph-tag"));

                if (!isPlayerNode)
                {
                    var picked = target;
                    Tap(nodeEl, () =>
                    {
                        scrim.RemoveFromHierarchy();
                        onJumpStudent?.Invoke(picked);
                    });
                }
                stage.Add(nodeEl);
            }

            // โหนดกลาง (ตัวละครหลักที่กำลังเปิดดู)
            var centerEl = Box("soc-graph-node", "center");
            centerEl.style.left = center.x - 42f;
            centerEl.style.top = center.y - 34f;
            var cav = Box("soc-graph-av", "center");
            var cch = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(state, s) };
            cch.AddToClassList("gm-avatar-chibi");
            cav.Add(cch);
            centerEl.Add(cav);
            centerEl.Add(Text(nick, "soc-graph-name", "bold"));
            stage.Add(centerEl);

            var stageWrap = Box("soc-graph-wrap");
            stageWrap.Add(stage);
            body.Add(stageWrap);

            // คำอธิบายสีเส้นโยง (Legend)
            var legend = Box("soc-graph-legend");
            legend.Add(GraphLegendItem("#00DB66", Loc.Get("game.soc.tree.link_short.bestie")));
            legend.Add(GraphLegendItem("#00D1A3", Loc.Get("game.soc.tree.link_short.clique")));
            legend.Add(GraphLegendItem("#94A3B8", Loc.Get("game.soc.tree.link_short.acquaintance")));
            legend.Add(GraphLegendItem("#B3261E", Loc.Get("game.soc.tree.link_short.rival")));
            body.Add(legend);

            // รายชื่อแบบแตะไปดูต่อได้ครบทุกคน
            var listBox = Box("gm-modal-box");
            foreach (var node in unlocked)
            {
                var target = state.world.students[node.StudentId];
                var row = Box("soc-tree-link-row", node.LinkKind);
                var left = Box("soc-tree-link-left");
                left.Add(Text(GameText.FullName(target), "soc-tree-name", "bold"));
                left.Add(Text(Loc.Get("game.soc.tree.link." + node.LinkKind), "soc-tree-tag", node.LinkKind));
                row.Add(left);
                row.Add(Icon(LineIconKind.ChevronRight, "gm-modal-action-arrow"));
                var picked = target;
                Tap(row, () =>
                {
                    scrim.RemoveFromHierarchy();
                    onJumpStudent?.Invoke(picked);
                });
                listBox.Add(row);
            }
            if (tier < 2)
                listBox.Add(Text(Loc.Get("game.soc.tree.hint_t2"), "gm-modal-locked-hint"));
            else if (tier < 3)
                listBox.Add(Text(Loc.Get("game.soc.tree.hint_t3"), "gm-modal-locked-hint"));
            body.Add(listBox);
        }

        static VisualElement GraphLegendItem(string hex, string label)
        {
            var item = Box("soc-legend-item");
            var dot = Box("soc-legend-dot");
            dot.style.backgroundColor = ChibiView.Hex(hex);
            item.Add(dot);
            item.Add(Text(label, "soc-legend-txt"));
            return item;
        }

        // ================= 6. ความทรงจำร่วมกันและคำสัญญา (Memories & Promises) =================

        public static VisualElement BuildMemoriesCard(GameState state, Student s, Relation rel)
        {
            var box = Box("gm-modal-box");
            if (rel != null && (rel.giftsGiven > 0 || rel.activityMercy > 0))
                box.Add(Text(Loc.Format("game.soc.mem.pair", rel.giftsGiven, rel.activityMercy), "soc-mem-desc"));
            if (rel?.apologyForgiven == true)
                box.Add(Text(Loc.Get("game.soc.mem.forgiven"), "soc-mem-desc"));

            var activeLoan = SocialSystem.ActiveLoanWith(state, s.id);
            if (activeLoan != null)
            {
                var debt = Box("soc-mem-banner", "warn");
                debt.Add(Text(Loc.Format("game.soc.mem.debt_active", GameText.Number(activeLoan.amount)), "soc-mem-banner-txt", "bold"));
                box.Add(debt);
            }
            if (rel != null && rel.hasFavorOwed)
            {
                var fav = Box("soc-mem-banner", "info");
                fav.Add(Text(Loc.Get("game.soc.mem.favor_active"), "soc-mem-banner-txt", "medium"));
                box.Add(fav);
            }

            // กิจกรรมที่ทำด้วยกันบ่อยที่สุด: ชื่อ สถิติ และป้ายของคู่ (ประจำคู่ คู่ปรับ ที่พักใจ เล่นทีไรตีกัน)
            foreach (var (name, detail, bond) in ActivityMemorySystem.PairSummary(rel))
            {
                var row = Box("soc-mem-row");
                var head = Box("soc-st-detail-head");
                head.Add(Text(name, "soc-mem-desc", "bold"));
                if (bond.Length > 0) head.Add(Text(bond, "soc-mini-pill", "good"));
                row.Add(head);
                row.Add(Text(detail, "soc-mem-date"));
                box.Add(row);
            }

            if (rel?.memories == null || rel.memories.Count == 0)
            {
                box.Add(Text(Loc.Get("game.soc.mem.empty"), "gm-modal-locked-hint"));
                return box;
            }

            // แสดง 8 ความทรงจำล่าสุดเรียงจากใหม่ไปเก่า
            int shown = 0;
            for (int i = rel.memories.Count - 1; i >= 0 && shown < 8; i--, shown++)
            {
                var m = rel.memories[i];
                if (m == null) continue;
                var row = Box("soc-mem-row");
                string dateText = GameText.DayTitle(m.week, m.day);
                string desc = !string.IsNullOrEmpty(m.summaryKey)
                    ? GameText.Feed(state, new FeedEntry { key = m.summaryKey, args = m.summaryArgs ?? Array.Empty<string>() })
                    : m.topicId;
                var top = Box("soc-st-detail-head");
                top.Add(Text(dateText, "soc-mem-date"));
                string heartTag = RomanceSystem.MemoryTag(m);
                if (heartTag.Length > 0) top.Add(Text(heartTag, "soc-mini-pill", "good"));
                else if (ActivityMemorySystem.Intensity(m) >= 3) top.Add(Text(Loc.Get("game.act.mem.pinned_tag"), "soc-mini-pill", "good"));
                else if (m.recalled) top.Add(Text(Loc.Get("game.soc.mem.echoed_tag"), "soc-mini-pill", "good"));
                else if (m.longImpact) top.Add(Text(Loc.Get("game.soc.mem.deep_tag"), "soc-mini-pill", "neutral"));
                row.Add(top);
                // ความทรงจำหัวใจหลังเลิกกันไม่หาย แต่ถูกเติมประโยคต่อท้ายที่พลิกอารมณ์
                string tail = RomanceSystem.MemoryTail(state, s, m);
                row.Add(Text(tail.Length > 0 ? desc + " " + tail : desc, "soc-mem-desc"));
                box.Add(row);
            }
            return box;
        }

        // ================= 7. Modal 1: คุยกับเพื่อน (180+20 หัวข้อ, 192 ประเทศ, ค้นหา, หัวข้อสุ่ม, หัวข้อโปรด, 3 Sliders + กล่าวถึง) =================

        /// <summary>
        /// หน้าคุย R17: เลือกหัวข้อก่อน (การ์ด 2 คอลัมน์) ส่วนน้ำเสียง วิธีพูด และการพูดถึงเพื่อนหุบไว้ใต้ "ปรับแนวการคุย"
        /// ปุ่ม "เริ่มคุยเรื่อง..." ค้างล่างสุด ชื่อหัวข้อบนปุ่มเปลี่ยนตามที่เลือก
        /// </summary>
        public static void OpenTalkModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            SocialSystem.Ensure(state);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            var ep = SocialSystem.EvaluateTalkEnergy(state, s, rel);
            string nick = GameText.Nick(s);

            var (scrim, card, body) = OpenCenterDialog(host, Loc.Format("game.soc.talk.title", nick), "", "💬");
            InteractionDialog.Mount(body.parent, state, s);

            string searchQuery = "";
            int randomSalt = 0;
            int toneVal = 40;      // น้ำเสียง: 0 นุ่มนวล .. 100 จริงจัง
            int styleVal = 30;     // รูปแบบ: 0 สุภาพมาก .. 100 หยาบโลน
            int mentionId = -1;    // เพื่อนที่กล่าวถึง
            int mentionSlant = 50; // 0 นินทา .. 100 ชื่นชม

            // รายชื่อเพื่อนที่รู้จักสำหรับตัวเลือก "พูดถึงเพื่อน"
            var knownFriends = new List<Student>();
            if (state.relations != null)
            {
                foreach (var r in state.relations)
                {
                    if (r != null && r.known && r.student >= 0 && r.student != s.id && r.student != state.player.studentId && r.student < state.world.students.Count)
                        knownFriends.Add(state.world.students[r.student]);
                }
            }
            knownFriends.Sort((a, b) => PeopleSystem.RelScore(PeopleSystem.FindStudentRelation(state, b.id), false)
                .CompareTo(PeopleSystem.RelScore(PeopleSystem.FindStudentRelation(state, a.id), false)));

            bool favUnlocked = SocialSystem.AreFavoritesUnlocked(rel);
            var favIds = favUnlocked ? SocialSystem.FavoriteTopicIdsOf(state, s, 16) : new HashSet<string>();
            // หัวข้อทั่วไป (กลาง) เรื่องรัก (หวาน) และคำพูดทางลบ (ร้อน) ปนกันในตารางเดียว เลื่อนดูได้จนหมด (ผู้ออกแบบสั่ง 2026-12-06)
            // ลำดับสุ่มถ่วงน้ำหนักตามแนวที่ผู้เล่นกดบ่อย (TalkDeck) · ไม่เลือกหัวข้อทางลบหรือเรื่องรักไว้ให้ล่วงหน้า
            var heartTopics = RomanceSystem.HeartTopicsFor(state, s);
            var allDeck = TalkDeck.Build(state, s, heartTopics, randomSalt);
            TalkOption selected = allDeck.FirstOrDefault(o => o.Tone == TalkTone.Neutral) ?? allDeck.FirstOrDefault();
            string selectedSubParam = "";

            VisualElement topicListHost = null;
            VisualElement subPickHost = null;
            VisualElement foldRef = null;
            Label ctaLabel = null;
            Label toneValLabel = null, styleValLabel = null, slantValLabel = null;
            VisualElement slantBlock = null;
            Label mentionBtnLabel = null;
            var cells = new Dictionary<string, VisualElement>();

            int CostOf(TalkOption o) => o != null && o.Tone == TalkTone.Hot ? Math.Max(1, ep.TalkEnergy) : ep.TalkEnergy;

            VisualElement footer = null, goBtn = null, costBox = null, freeChip = null;
            Label costTxt = null, whyLabel = null;

            void RefreshSelectedSummary()
            {
                var t = selected?.Topic;
                if (ctaLabel != null)
                    ctaLabel.text = selected == null ? ""
                        : selected.Tone == TalkTone.Hot ? Loc.Format("game.hos.nt.send_btn", selected.Label)
                        : Loc.Format("game.soc.talk.start_topic", SocialSystem.FormatTopicWithSub(t, selectedSubParam));
                // คำพูดทางลบไม่ใช้น้ำเสียง วิธีพูด หรือการพูดถึงเพื่อน
                if (foldRef != null) foldRef.style.display = selected != null && selected.Tone == TalkTone.Hot ? DisplayStyle.None : DisplayStyle.Flex;
                if (goBtn != null)
                {
                    int cost = CostOf(selected);
                    costBox.style.display = cost > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    freeChip.style.display = cost > 0 ? DisplayStyle.None : DisplayStyle.Flex;
                    costTxt.text = GameText.Number(cost);
                    bool ok = state.player.energy >= cost && selected != null;
                    goBtn.EnableInClassList("off", !ok);
                    whyLabel.text = ok ? "" : Loc.Format("game.people.act.no_energy", cost);
                    whyLabel.style.display = ok ? DisplayStyle.None : DisplayStyle.Flex;
                }
                if (subPickHost != null)
                {
                    subPickHost.Clear();
                    if (t != null && t.IsSpecific)
                    {
                        if (string.IsNullOrEmpty(selectedSubParam))
                        {
                            var opts = SocialCatalog.SubOptionsFor(t.SubKind);
                            if (opts.Count > 0) selectedSubParam = opts[0].id;
                        }
                        // หัวข้อเจาะจง: แถวเลือกเป้าหมาย (เช่น ประเทศ) แตะเพื่อค้นหา
                        var subBtn = Box("soc-picker-row");
                        subBtn.Add(Icon(LineIconKind.Flag, "soc-picker-icon"));
                        subBtn.Add(Text(Loc.Get("game.soc.talk.sub_label"), "soc-picker-label", "medium"));
                        subBtn.Add(Text(SocialCatalog.SubOptionLabel(t.SubKind, selectedSubParam), "soc-picker-value"));
                        subBtn.Add(Icon(LineIconKind.ChevronRight, "soc-picker-chev"));
                        Tap(subBtn, () => OpenSubOptionSearchSheet(host, t, selectedSubParam, picked =>
                        {
                            selectedSubParam = picked;
                            RefreshSelectedSummary();
                        }));
                        subPickHost.Add(subBtn);
                    }
                    // ช่องว่างไม่กินที่: ซ่อนเมื่อหัวข้อที่เลือกไม่ต้องเลือกเป้าหมาย
                    subPickHost.style.display = subPickHost.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }

            void MarkSelected(VisualElement cell, bool on)
            {
                if (cell == null) return;
                cell.EnableInClassList("selected", on);
                var lb = cell.Q<Label>(className: "soc-topic-txt");
                lb?.EnableInClassList("bold", on);
                lb?.EnableInClassList("medium", !on);
            }

            VisualElement TopicCard(TalkOption o)
            {
                bool isSel = selected != null && o.Id == selected.Id;
                bool isFav = o.Topic != null && o.Tone == TalkTone.Neutral && favUnlocked && favIds.Contains(o.Id);
                var cell = Box("soc-topic-card");
                if (o.Tone == TalkTone.Sweet) cell.AddToClassList("sweet");
                if (o.Tone == TalkTone.Hot) cell.AddToClassList(o.Severity >= 3 ? "hot-strong" : "hot");
                if (isFav) cell.Add(Text("★", "soc-topic-star", "bold"));
                else if (o.Topic != null && o.Topic.IsSpecific) cell.Add(Icon(LineIconKind.Flag, "soc-topic-icon"));
                cell.Add(Text(o.Label, "soc-topic-txt", "medium"));
                MarkSelected(cell, isSel);
                var captured = o;
                Tap(cell, () =>
                {
                    // เปลี่ยนแค่สถานะของการ์ดสองใบ ไม่สร้างตารางใหม่ทั้งหมด
                    if (selected != null && cells.TryGetValue(selected.Id, out var prev)) MarkSelected(prev, false);
                    selected = captured;
                    MarkSelected(cell, true);
                    selectedSubParam = "";
                    if (captured.Topic != null && captured.Topic.IsSpecific)
                    {
                        var opts = SocialCatalog.SubOptionsFor(captured.Topic.SubKind);
                        if (opts.Count > 0) selectedSubParam = opts[0].id;
                    }
                    RefreshSelectedSummary();
                });
                cells[o.Id] = cell;
                return cell;
            }

            void RefreshTopicList()
            {
                if (topicListHost == null) return;
                topicListHost.Clear();
                cells.Clear();
                var items = string.IsNullOrWhiteSpace(searchQuery)
                    ? allDeck
                    : allDeck.Where(o => TalkDeck.Matches(o, searchQuery.Trim())).ToList();
                if (items.Count == 0)
                {
                    topicListHost.Add(Text(Loc.Get("game.people.empty"), "gm-modal-locked-hint"));
                    return;
                }
                // แสดงครบทุกใบ เลื่อนลงไปได้จนหมด ไม่มีปุ่มดูเพิ่ม
                topicListHost.Add(CardGrid(items.Select(TopicCard).ToList()));
            }

            bool talked = false, reported = false;
            SocialSystem.TalkOutcome lastRes = default;

            // ช่องค้นหาหัวข้อ
            var searchBox = Box("gm-people-search", "soc-search");
            searchBox.Add(Icon(LineIconKind.Search, "gm-people-search-icon"));
            var sf = new TextField { value = "" };
            sf.AddToClassList("gm-people-search-input");
            sf.textEdition.placeholder = Loc.Get("game.soc.talk.search_ph");
            sf.RegisterValueChangedCallback(e =>
            {
                searchQuery = e.newValue ?? "";
                RefreshTopicList();
            });
            searchBox.Add(sf);
            body.Add(searchBox);

            // หัวข้อส่วน "เลือกหัวข้อ" + ปุ่มสุ่มใหม่ (เรียงใหม่ทั้งตาราง แนวที่กดบ่อยยังมีแนวโน้มขึ้นก่อน)
            var secHead = Box("soc-sec-head");
            secHead.Add(Text(Loc.Get("game.soc.talk.pick_title"), "soc-sec-title", "bold"));
            var rerollBtn = Box("soc-ghost-btn");
            rerollBtn.Add(Icon(LineIconKind.Dice, "soc-ghost-icon"));
            rerollBtn.Add(Text(Loc.Get("game.soc.talk.reroll"), "soc-ghost-txt", "medium"));
            Tap(rerollBtn, () =>
            {
                randomSalt++;
                allDeck = TalkDeck.Build(state, s, heartTopics, randomSalt);
                RefreshTopicList();
                body.scrollOffset = Vector2.zero;
            });
            secHead.Add(rerollBtn);
            body.Add(secHead);

            // แถวเลือกเป้าหมายเมื่อเลือกหัวข้อเจาะจง อยู่เหนือตารางหัวข้อให้เห็นทันที
            subPickHost = Box("soc-sub-host");
            body.Add(subPickHost);

            // ---------- แถวหุบ "ปรับแนวการคุย": น้ำเสียง วิธีพูด และการพูดถึงเพื่อน ----------
            var fold = Box("soc-fold");
            var foldHead = Box("soc-fold-head");
            foldHead.Add(Icon(LineIconKind.Sliders, "soc-fold-icon"));
            foldHead.Add(Text(Loc.Get("game.soc.talk.adjust_title"), "soc-fold-title", "medium"));
            foldHead.Add(Icon(LineIconKind.ChevronRight, "soc-fold-chev"));
            fold.Add(foldHead);
            var slidersBox = Box("soc-fold-body");
            slidersBox.style.display = DisplayStyle.None;
            Tap(foldHead, () =>
            {
                bool open = !fold.ClassListContains("open");
                fold.EnableInClassList("open", open);
                slidersBox.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                if (open)
                    Tween.Run(slidersBox, 0.24f, Easing.OutCubic, t =>
                    {
                        slidersBox.style.opacity = t;
                        slidersBox.style.translate = new Translate(0, -6f * (1f - t));
                    });
            });

            string ToneLabel(int v) => v <= 30 ? Loc.Get("game.soc.tone.soft") : v <= 68 ? Loc.Get("game.soc.tone.casual") : Loc.Get("game.soc.tone.firm");
            slidersBox.Add(BuildSliderRow(Loc.Get("game.soc.talk.tone_short"), ToneLabel(toneVal), toneVal / 100f, out toneValLabel, f =>
            {
                toneVal = Mathf.RoundToInt(f * 100f);
                toneValLabel.text = ToneLabel(toneVal);
            }));

            string StyleLabel(int v) => v <= 22 ? Loc.Get("game.soc.style.very_polite")
                : v <= 52 ? Loc.Get("game.soc.style.normal")
                : v <= 77 ? Loc.Get("game.soc.style.casual_bro")
                : Loc.Get("game.soc.style.vulgar");
            slidersBox.Add(BuildSliderRow(Loc.Get("game.soc.talk.style_short"), StyleLabel(styleVal), styleVal / 100f, out styleValLabel, f =>
            {
                styleVal = Mathf.RoundToInt(f * 100f);
                styleValLabel.text = StyleLabel(styleVal);
            }));

            var mentionPicker = Box("soc-picker-row", "on-surface");
            mentionPicker.Add(Icon(LineIconKind.User, "soc-picker-icon"));
            mentionPicker.Add(Text(Loc.Get("game.soc.talk.mention_short"), "soc-picker-label", "medium"));
            mentionBtnLabel = Text(Loc.Get("game.soc.talk.mention_none"), "soc-picker-value");
            mentionPicker.Add(mentionBtnLabel);
            mentionPicker.Add(Icon(LineIconKind.ChevronRight, "soc-picker-chev"));
            Tap(mentionPicker, () =>
            {
                var sheet = new Sheet(host, Loc.Get("game.soc.talk.mention_pick_title"));
                sheet.Body.Add(Sheet.Row(Loc.Get("game.soc.talk.mention_none"), "", mentionId < 0, () =>
                {
                    mentionId = -1;
                    mentionBtnLabel.text = Loc.Get("game.soc.talk.mention_none");
                    slantBlock.style.display = DisplayStyle.None;
                    sheet.Close();
                }));
                foreach (var f in knownFriends)
                {
                    var capturedF = f;
                    var fRel = PeopleSystem.FindStudentRelation(state, f.id);
                    var fSt = SocialSystem.EvaluateCloseStatus(state, f, fRel);
                    sheet.Body.Add(Sheet.Row(GameText.FullName(f), SocialSystem.StatusName("close", fSt.Id), mentionId == f.id, () =>
                    {
                        mentionId = capturedF.id;
                        mentionBtnLabel.text = GameText.Nick(capturedF);
                        slantBlock.style.display = DisplayStyle.Flex;
                        sheet.Close();
                    }));
                }
            });
            slidersBox.Add(mentionPicker);

            string SlantLabel(int v) => v <= 30 ? Loc.Get("game.soc.slant.gossip") : v <= 68 ? Loc.Get("game.soc.slant.neutral") : Loc.Get("game.soc.slant.praise");
            slantBlock = BuildSliderRow(Loc.Get("game.soc.talk.slider_mention"), SlantLabel(mentionSlant), mentionSlant / 100f, out slantValLabel, f =>
            {
                mentionSlant = Mathf.RoundToInt(f * 100f);
                slantValLabel.text = SlantLabel(mentionSlant);
            });
            slantBlock.style.display = DisplayStyle.None;
            slidersBox.Add(slantBlock);
            // ชื่อแถบในแถวหุบใช้น้ำหนักกลาง ไม่แย่งสายตาจากค่าที่เลือก
            foreach (var t in slidersBox.Query<Label>(className: "soc-slider-title").ToList())
            {
                t.RemoveFromClassList("bold");
                t.AddToClassList("medium");
            }
            fold.Add(slidersBox);
            foldRef = fold;
            // แถวหุบอยู่ใต้ช่องค้นหา เหนือหัว "เลือกหัวข้อ" หัวข้อจึงติดกับตารางหัวข้อของตัวเอง (แก้การวางผิดที่ 2026-12-09)
            body.Insert(body.IndexOf(searchBox) + 1, fold);

            topicListHost = Box("soc-topic-list");
            body.Add(topicListHost);

            // ปุ่ม "เริ่มคุยเรื่อง..." ค้างล่างสุด · ค่าพลังงานเปลี่ยนตามหัวข้อที่เลือก (ทักครั้งแรกฟรี ยกเว้นคำพูดทางลบ)
            var footerParts = AddFooterButton(card, "", LineIconKind.Bolt, GameText.Number(ep.TalkEnergy));
            footer = footerParts.bar;
            goBtn = footerParts.btn;
            ctaLabel = footerParts.label;
            costBox = goBtn.Q(className: "soc-cta-cost");
            costTxt = goBtn.Q<Label>(className: "soc-cta-cost-txt");
            freeChip = CostChip(null, Loc.Get("game.people.act.free"), "free");
            goBtn.Add(freeChip);
            whyLabel = Text("", "soc-footer-why");
            footer.Insert(0, whyLabel);

            RefreshTopicList();
            RefreshSelectedSummary();

            // คุยแล้วต้องรีเฟรชการ์ดคนเสมอ ไม่ว่าจะปิดด้วยปุ่มล่าง ปุ่มย้อนกลับ ปุ่มปิด หรือแตะฉากหลัง
            void Report()
            {
                if (!talked || reported) return;
                reported = true;
                // คำตอบของเพื่อนขึ้นในการ์ดผลลัพธ์แล้ว ไม่ส่งข้อความซ้ำไปที่การ์ดคน
                if (lastRes.Acted) onDone?.Invoke(lastRes.Acted, "", lastRes.Ok);
            }
            scrim.RegisterCallback<DetachFromPanelEvent>(_ => Report());

            Tap(goBtn, () =>
            {
                if (talked || selected == null || goBtn.ClassListContains("off")) return;
                var chosen = selected;
                if (chosen.Tone == TalkTone.Hot)
                {
                    var hres = HostilitySystem.DoNegativeTalk(state, s, chosen.Neg);
                    if (!hres.Ok)
                    {
                        whyLabel.text = hres.Headline;
                        whyLabel.style.display = DisplayStyle.Flex;
                        return;
                    }
                    talked = true;
                    TalkDeck.RecordUse(state, chosen);
                    SaveQuiet(state);
                    ShowHostilityOutcome(host, scrim, state, s, hres,
                        () => onDone?.Invoke(true, "", false));
                    return;
                }
                var res = SocialSystem.ExecuteTalk(state, s, chosen.Id, selectedSubParam, toneVal, styleVal, mentionId, mentionSlant);
                if (!res.Acted)
                {
                    // ระบบปฏิเสธก่อนได้คุย (เช่น พลังงานไม่พอ) ข้อความนี้ไม่ใช่คำพูดของเพื่อน จึงขึ้นเหนือปุ่มแทน
                    goBtn.AddToClassList("off");
                    whyLabel.text = res.Reply ?? "";
                    whyLabel.style.display = DisplayStyle.Flex;
                    return;
                }
                talked = true;
                lastRes = res;
                TalkDeck.RecordUse(state, chosen);
                SaveQuiet(state);
                ShowTalkOutcome(host, scrim, state, s, res, null);
            });
        }

        const int TopicPage = 12;

        /// <summary>
        /// ผลการคุย (#240): ฉากก่อน ตัวเลขทีหลัง
        /// รูปเพื่อนตัวใหญ่ + อารมณ์ → คำพูดในกล่องเทา → กล่องสถานะใหม่หรือข้อมูลที่ค้นพบ → ค่าที่เปลี่ยน
        /// ปุ่มล่างสุดเปลี่ยนเป็น "กลับไปที่การ์ด" (หรือ "ตกลง" ถ้าไม่ได้เปิดจากการ์ดคน)
        /// </summary>
        static void ShowTalkOutcome(VisualElement host, VisualElement scrim, GameState state, Student s, SocialSystem.TalkOutcome res, Action onFinish)
        {
            if (res.Ok) SfxPlayer.Play(SfxId.Positive);
            int feeling = res.DeltaNpcHap - res.DeltaNpcPain;
            if (feeling == 0) feeling = res.Ok ? (res.TopicAffinity >= 30 ? 4 : 1) : -1;
            Respond(scrim, feeling, body => FillTalkOutcome(body, state, s, res), onFinish,
                new List<(int, string, int)> { (s.id, "happiness", feeling) }, scripted: res.Reaction);
        }

        static void FillTalkOutcome(ScrollView body, GameState state, Student s, SocialSystem.TalkOutcome res)
        {

            var speech = Box("soc-out-speech");
            speech.Add(Text(res.Reply, "soc-out-reply"));
            // เพื่อนชอบหัวข้อนี้แค่ไหน ช่วยเลือกหัวข้อครั้งหน้า
            if (res.Acted && res.HasTopic)
            {
                string topicKey = res.TopicAffinity >= 30 ? "love" : res.TopicAffinity >= 14 ? "like" : res.TopicAffinity >= 0 ? "meh" : "dislike";
                var topicRow = Box("soc-out-topic", topicKey);
                topicRow.Add(Icon(res.TopicAffinity >= 0 ? LineIconKind.Smile : LineIconKind.FaceWarn, "soc-out-topic-icon"));
                topicRow.Add(Text(Loc.Format("game.soc.out.topic." + topicKey, GameText.Nick(s)), "soc-out-topic-txt", "medium"));
                speech.Add(topicRow);
            }
            body.Add(speech);

            bool hasStatus = !string.IsNullOrEmpty(res.StatusChangeNote);
            bool hasUnlock = !string.IsNullOrEmpty(res.UnlockedLabel);
            if (hasStatus || hasUnlock)
            {
                var metaCard = Box("soc-out-meta-card", res.Ok ? "ok" : "bad");
                if (hasStatus)
                {
                    var row = Box("soc-out-meta-row");
                    row.Add(Icon(LineIconKind.Star, "soc-out-meta-icon"));
                    row.Add(Text(res.StatusChangeNote, "soc-out-meta-txt", "bold"));
                    metaCard.Add(row);
                }
                if (hasUnlock)
                {
                    var row = Box("soc-out-meta-row");
                    if (hasStatus) row.AddToClassList("sep");
                    row.Add(Icon(LineIconKind.Search, "soc-out-meta-icon"));
                    row.Add(Text(Loc.Format("game.people.act.unlocked_notice", res.UnlockedLabel), "soc-out-meta-txt", "medium"));
                    metaCard.Add(row);
                }
                body.Add(metaCard);
            }

            if (res.Acted)
            {
                var items = new List<(int who, string labelKey, string word, bool up, bool good)>();
                void AddRel(string dim, int delta)
                {
                    if (delta == 0) return;
                    items.Add((s.id, EffectLabelKey(dim), EffectWord(dim, delta), delta > 0, delta > 0));
                }
                AddRel("close", res.DeltaClose);
                AddRel("trust", res.DeltaTrust);
                AddRel("respect", res.DeltaRespect);
                if (res.DeltaNpcHap != 0)
                    items.Add((s.id, EffectLabelKey("happiness"), EffectWord("happiness", res.DeltaNpcHap), res.DeltaNpcHap > 0, res.DeltaNpcHap > 0));
                AddStressEffect(items, s.id, res.DeltaNpcStress);
                // ผลต่อตัวผู้เล่น: ความสุขที่ได้จริง และชื่อเสียงกับกลุ่มของเพื่อน
                if (res.PlayerHapDelta != 0)
                    items.Add((-1, EffectLabelKey("happiness"), EffectWord("happiness", res.PlayerHapDelta), res.PlayerHapDelta > 0, res.PlayerHapDelta > 0));
                if (res.RepDelta != 0 && s.group >= 0 && s.group < CreationCatalog.Groups.Length)
                    items.Add((-1, LiteralLabel(Loc.Format("game.soc.out.rep_with", Loc.Get("cc.group." + CreationCatalog.Groups[s.group]))),
                        EffectWord("popularity", res.RepDelta), res.RepDelta > 0, res.RepDelta > 0));
                // ความเหนื่อยของผู้เล่น: เพิ่มขึ้น = แย่ (ลูกศรขึ้นสีแดง)
                if (Math.Abs(res.FatigueDelta) >= 2)
                {
                    bool good = res.FatigueDelta < 0;
                    int mag = Math.Abs(res.FatigueDelta);
                    string word = Loc.Get("game.soc.feel.fatigue." + (good ? (mag >= 5 ? "up_big" : "up") : (mag >= 5 ? "down_big" : "down")));
                    items.Add((-1, "game.soc.fx.fatigue", word, res.FatigueDelta > 0, good));
                }
                // พลังงานที่ใช้คุยครั้งนี้ อยู่ท้ายส่วนของคุณ (ทรัพยากรแสดงเป็นตัวเลขเหมือนการ์ดวันนี้ ไม่ใช่ผลดีหรือร้าย)
                if (res.EnergySpent > 0)
                    items.Add((-1, EnergyLabelKey, Loc.Format("game.soc.out.energy", res.EnergySpent, state.player.energy), false, false));
                if (items.Count > 0) body.Add(EffectBox(state, items, speaker: s, reaction: res.Reaction));
            }
        }

        static void OpenSubOptionSearchSheet(VisualElement host, SocialCatalog.TalkTopic topic, string currentId, Action<string> onPick)
        {
            var opts = SocialCatalog.SubOptionsFor(topic.SubKind);
            var sheet = new Sheet(host, topic.Label());
            string q = "";

            void Fill()
            {
                sheet.Body.Clear();
                string needle = (q ?? "").Trim();
                int count = 0;
                foreach (var (id, label) in opts)
                {
                    if (!string.IsNullOrEmpty(needle) && label.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 && id.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    string optId = id;
                    sheet.Body.Add(Sheet.Row(label, "", optId == currentId, () =>
                    {
                        sheet.Close();
                        onPick?.Invoke(optId);
                    }));
                    count++;
                }
                if (count == 0)
                    sheet.Body.Add(Text(Loc.Get("game.people.empty"), "gm-modal-locked-hint"));
            }

            sheet.AddSearch(Loc.Get("game.soc.talk.sub_search_ph"), val => { q = val; Fill(); });
            Fill();
        }

        static bool MatchesTopic(SocialCatalog.TalkTopic t, string q)
        {
            return t.Th.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                || t.En.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                || t.Label().IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ================= 8. ซื้อของ (ยังไม่มีของให้ซื้อ) =================

        public static void OpenShopModal(VisualElement host, GameState state)
        {
            var (_, _, body) = OpenCenterDialog(host,
                Loc.Get("game.soc.shop.title"),
                Loc.Format("game.soc.shop.money_now", GameText.Number(state.player.money)),
                "🛒");
            body.Add(EmptyState("🏪", Loc.Get("game.soc.shop.empty_title"), Loc.Get("game.soc.shop.empty_desc")));
        }

        // ================= 9. ให้ของเพื่อน: การ์ดของในกระเป๋า 2 คอลัมน์ =================

        public static void OpenGiftModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            var soc = SocialSystem.Ensure(state);
            var (scrim, _, body) = OpenCenterDialog(host,
                Loc.Format("game.soc.gift.title", GameText.Nick(s)),
                Loc.Get("game.soc.gift.sub"), "🎁");
            InteractionDialog.Mount(body.parent, state, s, SceneTone.Friend);
            bool committed = false;

            var cards = new List<VisualElement>();
            foreach (var stack in soc.inventory)
            {
                if (stack.count <= 0) continue;
                string itemId = stack.itemId;
                // ของค้างจากเซฟเก่าที่ไม่มีในแคตตาล็อกแล้วให้ไม่ได้ ไม่ต้องโชว์
                if (!SocialCatalog.Items.Any(i => i.Id == itemId)) continue;
                var c = Box("soc-card");
                c.Add(Emoji("🎁", "soc-card-emoji"));
                c.Add(Text(Loc.Get("game.soc.item." + itemId), "soc-card-name", "bold"));
                var chips = Box("soc-chips");
                chips.Add(CostChip(null, Loc.Format("game.soc.btn.bag_count", stack.count)));
                c.Add(chips);
                Tap(c, () =>
                {
                    if (committed) return;
                    committed = true;
                    var res = SocialSystem.TryGiveGift(state, s, itemId);
                    if (res.Acted) SaveQuiet(state);
                    if (res.Ok) SfxPlayer.Play(SfxId.Sparkle);
                    RespondMessage(scrim, res.Acted, res.Message, res.Ok, onDone);
                });
                cards.Add(c);
            }

            if (cards.Count == 0)
                body.Add(EmptyState("🎒", Loc.Get("game.soc.gift.empty_title"), Loc.Get("game.soc.gift.empty_desc")));
            else
                body.Add(CardGrid(cards));
        }

        // ================= 10. ทำกิจกรรม: แท็บย่อย ใน/นอกโรงเรียน + การ์ดกิจกรรม 2 คอลัมน์ =================

        public static void OpenActivityModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            SocialSystem.Ensure(state);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            var ep = SocialSystem.EvaluateTalkEnergy(state, s, rel);
            string nick = GameText.Nick(s);

            var (scrim, _, body) = OpenCenterDialog(host, Loc.Format("game.soc.act.modal_title", nick), "", "🎮");
            InteractionDialog.Mount(body.parent, state, s, SceneTone.Joy);
            bool committed = false;

            // แบนเนอร์นัดนอกโรงเรียนโผล่เฉพาะตอนอยู่แท็บนอกโรงเรียน
            bool outBooked = SocialSystem.HasScheduledOutOfSchoolActivity(state);
            VisualElement bookedNote = null;
            if (outBooked)
            {
                var bookedWithStudent = SocialSystem.ScheduledActivityWith(state, s.id);
                string message = bookedWithStudent != null && bookedWithStudent.isOutOfSchool
                    ? Loc.Format("game.soc.act.already_booked_detail", nick, Loc.Get("game.soc.act." + bookedWithStudent.activityId))
                    : Loc.Get("game.soc.act.out_already_booked");
                bookedNote = Box("soc-mem-banner", "info");
                bookedNote.Add(Text(message, "soc-mem-banner-txt", "medium"));
            }

            bool isGraduated = SocialSystem.IsGraduatedOrInactive(s);
            bool showOut = isGraduated;
            // นอกโรงเรียนเลือกได้ว่าจะไปแบบเพื่อน หรือ "ไปกันสองคน" (เดต) · ทางเลือกเสริมของระบบความรัก
            bool canDate = RomanceSystem.CanAskDate(state, s);
            bool asDate = canDate && RomanceSystem.IsDating(state, s.id);
            var dateRow = Box("soc-subtabs");
            var tabs = Box("soc-subtabs");
            VisualElement tabIn = null, tabOut = null;
            var hint = Text("", "soc-page-hint", "tab");
            var listHost = Box("soc-act-list");

            void Fill()
            {
                listHost.Clear();
                body.scrollOffset = Vector2.zero;
                tabIn.EnableInClassList("selected", !showOut);
                tabOut.EnableInClassList("selected", showOut);
                // แท็บที่เลือกตัวหนา (สลับคลาสฟอนต์)
                foreach (var (tab, on) in new[] { (tabIn, !showOut), (tabOut, showOut) })
                {
                    var lb = tab.Q<Label>(className: "soc-subtab-txt");
                    lb.EnableInClassList("bold", on);
                    lb.EnableInClassList("medium", !on);
                }
                hint.text = Loc.Get(showOut ? (canDate && asDate ? "game.rom.date.hint" : "game.soc.act.hint_out") : "game.soc.act.hint_in");
                dateRow.style.display = showOut && canDate ? DisplayStyle.Flex : DisplayStyle.None;
                for (int di = 0; di < dateRow.childCount; di++)
                {
                    bool on = (di == 1) == asDate;
                    var dTab = dateRow.ElementAt(di);
                    dTab.EnableInClassList("selected", on);
                    var dLb = dTab.Q<Label>(className: "soc-subtab-txt");
                    dLb.EnableInClassList("bold", on);
                    dLb.EnableInClassList("medium", !on);
                }
                if (bookedNote != null)
                {
                    if (showOut) listHost.Add(bookedNote);
                    else bookedNote.RemoveFromHierarchy();
                }
                var src = showOut ? SocialCatalog.OutSchoolActivities : SocialCatalog.InSchoolActivities;
                var cards = new List<VisualElement>();
                foreach (var act in src)
                {
                    int costE = SocialSystem.ActivityEnergyCostFor(state, s, ep, act);
                    bool dateMode = asDate && canDate && act.IsOutOfSchool;
                    // เช็กเงื่อนไขเดียวกับตอนกดจริง การ์ดที่ชวนไม่ได้จางลงพร้อมบอกเหตุผล
                    string blockReason = SocialSystem.ActivityBlockReason(state, s, act) ?? (dateMode ? RomanceSystem.DateBlockReason(state, s) : null);
                    bool blocked = blockReason != null;
                    // เพื่อนขอพักกิจกรรมนี้ (เข็ดจากรอบก่อน): การ์ดไม่จาง มีปุ่มง้อให้หายเคืองแทน
                    bool sulking = blocked && blockReason == ActivityMemorySystem.AvoidReason(state, s, rel, act);
                    var c = Box("soc-card");
                    if (blocked && !sulking) c.AddToClassList("off");
                    c.Add(Emoji(act.Emoji, "soc-card-emoji"));
                    c.Add(Text(Loc.Get("game.soc.act." + act.Id), "soc-card-name", "bold"));
                    if (blocked) c.Add(Text(blockReason, "soc-card-why"));
                    if (sulking) c.Add(MakeUpButton(act));
                    // เหลือแค่ค่าใช้จ่ายจริง: พลังงาน และเงินเฉพาะกิจกรรมที่ต้องจ่าย (ผู้ออกแบบสั่งตัดชิป ฟรี มินิเกม ลุ้นเดือด 2026-12-11)
                    // ส่วนลดของกิจกรรมประจำคู่สะท้อนอยู่ในตัวเลขพลังงานแล้ว
                    var chips = Box("soc-chips");
                    chips.Add(CostChip(LineIconKind.Bolt, costE.ToString()));
                    if (act.MoneyCost > 0)
                        chips.Add(CostChip(null, Loc.Format("game.soc.money_baht", GameText.Number(act.MoneyCost))));
                    if (RomanceSystem.RitualDiscountFor(state, s, act) > 0) chips.Add(CostChip(LineIconKind.Heart, Loc.Get("game.rom.ritual_chip"), "free"));
                    c.Add(chips);
                    if (!blocked)
                    {
                        var capturedAct = act;
                        Tap(c, () =>
                        {
                            // ภาพก่อนเล่น ใช้หาค่าที่เปลี่ยนจริงไปแสดงในการ์ดผลลัพธ์
                            var r0 = PeopleSystem.FindOrCreateStudentRelation(state, s);
                            int e0 = state.player.energy, m0 = state.player.money, h0 = state.player.happiness;
                            int c0 = r0.close, t0 = r0.trust, p0 = r0.respect;

                            bool hasMg = !capturedAct.IsOutOfSchool && Minigames.MinigameRegistry.HasMinigame(capturedAct.Id);
                            if (committed) return;
                            committed = true;
                            var res = SocialSystem.TryScheduleActivity(state, s, capturedAct.Id, dateMode, out var played, deferInSchoolResolve: hasMg);
                            if (!res.Acted && !res.Ok)
                            {
                                committed = false;
                                // ทำไม่ได้ (ไม่น่าเกิดเพราะเช็กก่อนแล้ว) บอกเหตุผลบนการ์ดกิจกรรม
                                c.AddToClassList("off");
                                c.Add(Text(res.Message, "soc-card-why"));
                                return;
                            }

                            void ShowActivityResult(SocialSystem.ActivityOutcome outcome, string extraHighlight)
                            {
                                SaveQuiet(state);

                                // การ์ดผลตอบรับด้านล่าง ทั้งเล่นในโรงเรียน นัดนอกโรงเรียน และโดนปฏิเสธ (ผู้ออกแบบสั่ง 2026-12-09)
                                string actName = Loc.Get("game.soc.act." + capturedAct.Id);
                                string headline = outcome != null ? Loc.Format(outcome.FeedKey, nick, actName) : res.Message;
                                var r1 = PeopleSystem.FindOrCreateStudentRelation(state, s);
                                var items = new List<(int who, string labelKey, string word, bool up, bool good)>();
                                void Rel(string dim, int d) { if (d != 0) items.Add((s.id, EffectLabelKey(dim), EffectWord(dim, d), d > 0, d > 0)); }
                                Rel("close", r1.close - c0);
                                Rel("trust", r1.trust - t0);
                                Rel("respect", r1.respect - p0);
                                if (outcome != null)
                                {
                                    Rel("happiness", outcome.DeltaNpcHappiness);
                                    AddStressEffect(items, s.id, outcome.DeltaNpcStress);
                                }
                                int dh = state.player.happiness - h0;
                                if (dh != 0) items.Add((-1, EffectLabelKey("happiness"), EffectWord("happiness", dh), dh > 0, dh > 0));
                                int dm = state.player.money - m0;
                                if (dm != 0) items.Add((-1, EffectLabelKey("money"), Loc.Format("game.soc.money_baht", GameText.Number(Math.Abs(dm))), dm > 0, dm > 0));
                                int de = e0 - state.player.energy;
                                if (de > 0) items.Add((-1, EnergyLabelKey, Loc.Format("game.soc.out.energy", de, state.player.energy), false, false));
                                Respond(scrim, res.Ok ? 1 : -1, b =>
                                {
                                    if (!string.IsNullOrEmpty(extraHighlight))
                                        b.Add(Text(extraHighlight, "soc-mem-banner-txt", "medium"));
                                    b.Add(Text(headline, "soc-fx-headline", "bold"));
                                    if (items.Count > 0) b.Add(EffectBox(state, items));
                                }, () => onDone?.Invoke(true, "", res.Ok));
                            }

                            if (hasMg && res.Ok)
                            {
                                body.SetEnabled(false);
                                Minigames.MinigameModal.Open(host, state, s, capturedAct, mgRes =>
                                {
                                    // พลังงานหักไปแล้วตอนตอบรับ: สรุปผลกิจกรรมเสมอ ไม่ว่าจะเล่นจบ กดข้าม หรือหน้าต่างถูกปิดไปเอง
                                    var outcome = SocialSystem.CompleteDeferredInSchoolActivity(state, s, capturedAct.Id, mgRes);
                                    if (mgRes != null && mgRes.Aborted)
                                    {
                                        // หน้าต่างถูกถอดออกจากจอ (ออกจากหน้าเกม ล้างหน้าจอ) บันทึกผลอย่างเดียว ไม่เปิดการ์ดบนหน้าที่กำลังปิด
                                        SaveQuiet(state);
                                        return;
                                    }
                                    ShowActivityResult(outcome, mgRes != null ? mgRes.HighlightText : "");
                                });
                                return;
                            }
                            ShowActivityResult(played, "");
                        });
                    }
                    cards.Add(c);
                }
                listHost.Add(CardGrid(cards));
            }

            // ปุ่มง้อบนการ์ดกิจกรรมที่เพื่อนขอพัก: ใช้พลังงานเท่าคุย ง้อได้วันละครั้ง ผลขึ้นการ์ดผลลัพธ์
            VisualElement MakeUpButton(SocialCatalog.ActivityDef act)
            {
                string why = ActivityMemorySystem.MakeUpBlockReason(state, s, rel, act);
                var btn = Box("soc-card-makeup");
                if (why != null)
                {
                    btn.AddToClassList("disabled");
                    btn.Add(Text(why, "soc-card-makeup-txt", "bold"));
                    return btn;
                }
                btn.Add(Text(Loc.Get("game.act.makeup.btn"), "soc-card-makeup-txt", "bold"));
                btn.Add(Icon(LineIconKind.Bolt, "soc-card-makeup-icon"));
                btn.Add(Text(ActivityMemorySystem.MakeUpEnergy(state, s, rel).ToString(), "soc-card-makeup-txt", "bold"));
                Tap(btn, () =>
                {
                    var r1 = PeopleSystem.FindOrCreateStudentRelation(state, s);
                    if (committed) return;
                    committed = true;
                    var mk = ActivityMemorySystem.MakeUp(state, s, r1, act);
                    if (mk.Energy == 0) { committed = false; return; }
                    SaveQuiet(state);
                    var items = new List<(int who, string labelKey, string word, bool up, bool good)>();
                    if (mk.DClose != 0) items.Add((s.id, EffectLabelKey("close"), EffectWord("close", mk.DClose), mk.DClose > 0, mk.DClose > 0));
                    if (mk.DTrust != 0) items.Add((s.id, EffectLabelKey("trust"), EffectWord("trust", mk.DTrust), mk.DTrust > 0, mk.DTrust > 0));
                    items.Add((-1, EnergyLabelKey, Loc.Format("game.soc.out.energy", mk.Energy, state.player.energy), false, false));
                    Respond(scrim, mk.Ok ? 1 : -1, b =>
                    {
                        b.Add(Text(mk.Headline, "soc-fx-headline", "bold"));
                        b.Add(EffectBox(state, items));
                    }, () => onDone?.Invoke(true, "", mk.Ok));
                });
                return btn;
            }

            VisualElement SubTab(string labelKey, int count)
            {
                var t = Box("soc-subtab");
                t.Add(Text(Loc.Get(labelKey), "soc-subtab-txt", "medium"));
                t.Add(Text(count.ToString(), "soc-subtab-count"));
                return t;
            }

            tabIn = SubTab("game.soc.act.tab_in_short", SocialCatalog.InSchoolActivities.Count());
            if (isGraduated) tabIn.AddToClassList("disabled");
            Tap(tabIn, () => { if (!isGraduated) { showOut = false; Fill(); } });
            tabs.Add(tabIn);

            tabOut = SubTab("game.soc.act.tab_out_short", SocialCatalog.OutSchoolActivities.Count());
            Tap(tabOut, () => { showOut = true; Fill(); });
            tabs.Add(tabOut);

            VisualElement DateTab(string labelKey, bool date)
            {
                var t = Box("soc-subtab");
                t.Add(Text(Loc.Get(labelKey), "soc-subtab-txt", "medium"));
                Tap(t, () => { asDate = date; Fill(); });
                return t;
            }
            dateRow.Add(DateTab("game.rom.date.friend", false));
            dateRow.Add(DateTab("game.rom.date.date", true));

            body.Add(tabs);
            body.Add(dateRow);
            body.Add(hint);
            body.Add(listHost);
            Fill();
        }

        // ================= 11. ยืมเงินเพื่อน (ระบุจำนวน -> เต็ม / ต่อรองให้น้อยลง / ปฏิเสธ + คืนเงิน) =================

        public static void OpenBorrowModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            SocialSystem.Ensure(state);
            string nick = GameText.Nick(s);
            var (scrim, card, body) = OpenCenterDialog(host,
                Loc.Format("game.soc.loan.title", nick),
                Loc.Format("game.soc.shop.money_now", GameText.Number(state.player.money)), "💸");
            InteractionDialog.Mount(body.parent, state, s);
            bool committed = false;

            var activeLoan = SocialSystem.ActiveLoanWith(state, s.id);
            if (activeLoan != null)
            {
                var debtBox = Box("soc-plain-box");
                debtBox.Add(Text(Loc.Format("game.soc.loan.owed_banner", nick, GameText.Number(activeLoan.amount)), "soc-plain-title", "bold"));
                int leftTurns = activeLoan.dueTurn - state.clock.Turn;
                // เลยกำหนดแล้วบอกตรงๆ ไม่ขึ้นว่าเหลือ 0 วัน
                debtBox.Add(Text(leftTurns > 0
                    ? Loc.Format("game.soc.loan.due_hint", leftTurns)
                    : Loc.Get("game.soc.loan.overdue"), "soc-plain-desc", leftTurns > 0 ? "" : "warn"));
                body.Add(debtBox);

                var (repayBar, repayBtn, _) = AddFooterButton(card, Loc.Format("game.soc.loan.repay_btn", GameText.Number(activeLoan.amount)));
                if (state.player.money < activeLoan.amount)
                {
                    repayBtn.AddToClassList("off");
                    repayBar.Insert(0, Text(Loc.Format("game.soc.loan.repay_no_money", GameText.Number(activeLoan.amount)), "soc-footer-why"));
                }
                else
                    Tap(repayBtn, () =>
                    {
                        if (committed) return;
                        committed = true;
                        var res = SocialSystem.TryRepayLoan(state, s);
                        if (res.Acted) SaveQuiet(state);
                        if (res.Ok) SfxPlayer.Play(SfxId.Money);
                        RespondMessage(scrim, res.Acted, res.Message, res.Ok, onDone);
                    });
                return;
            }

            int amount = 50;
            var inputBox = Box("soc-plain-box");
            inputBox.Add(Text(Loc.Get("game.soc.loan.amount_label"), "soc-plain-title", "bold"));
            var tf = new TextField { value = amount.ToString() };
            tf.AddToClassList("cc-input");
            tf.AddToClassList("soc-amount-input");
            tf.maxLength = 6;
            inputBox.Add(tf);

            var quickRow = Box("soc-quick-row");
            foreach (int preset in new[] { 20, 50, 100, 200, 500 })
            {
                int val = preset;
                var chip = Box("soc-quick-btn");
                chip.Add(Text(GameText.Number(val), "soc-quick-txt", "medium"));
                Tap(chip, () => { tf.value = val.ToString(); });
                quickRow.Add(chip);
            }
            inputBox.Add(quickRow);
            body.Add(inputBox);

            var evalHost = Box("soc-loan-eval");
            body.Add(evalHost);

            var (askBar, askBtn, _) = AddFooterButton(card, Loc.Get("game.soc.loan.ask_btn"));
            var askWhy = Text("", "soc-footer-why");
            askBar.Insert(0, askWhy);
            string askedBlock = SocialSystem.LoanAskBlockReason(state, s);

            void SyncAsk()
            {
                // ลบเลขจนว่างหรือใส่ 0 ถือว่ายังไม่ได้ระบุจำนวน
                string block = askedBlock ?? (amount <= 0 ? Loc.Get("game.soc.loan.enter_amount") : null);
                askBtn.EnableInClassList("off", block != null);
                askWhy.text = block ?? "";
                askWhy.style.display = block != null ? DisplayStyle.Flex : DisplayStyle.None;
            }
            tf.RegisterValueChangedCallback(e =>
            {
                amount = int.TryParse(e.newValue, out int parsed) ? Math.Max(0, parsed) : 0;
                evalHost.Clear(); // เปลี่ยนจำนวนแล้วข้อเสนอเดิมไม่ใช้แล้ว
                SyncAsk();
            });
            SyncAsk();

            Tap(askBtn, () =>
            {
                if (askBtn.ClassListContains("off")) return;
                if (committed) return;
                committed = true;
                int requested = amount; // จำยอดที่ขอตอนกด ข้อเสนอบางส่วนใช้ยอดนี้เสมอ
                var eval = SocialSystem.EvaluateLoanRequest(state, s, requested);
                evalHost.Clear();
                if (eval.Decision == "full")
                {
                    var res = SocialSystem.CommitLoan(state, s, requested, eval.OfferedAmount, refused: false);
                    SaveQuiet(state);
                    SfxPlayer.Play(SfxId.Money);
                    RespondMessage(scrim, true, res.Message, true, onDone);
                }
                else if (eval.Decision == "partial")
                {
                    committed = false;
                    scrim.Q<InteractionSceneView>()?.React(0);
                    var offerCard = Box("soc-echo-card");
                    offerCard.Add(Text(Loc.Format("game.soc.loan.partial_offer", nick, GameText.Number(eval.OfferedAmount), GameText.Number(requested)), "soc-echo-txt", "bold"));
                    var acceptBtn = Box("soc-cta", "inline");
                    acceptBtn.Add(Text(Loc.Format("game.soc.loan.accept_partial", GameText.Number(eval.OfferedAmount)), "soc-cta-label", "bold"));
                    Tap(acceptBtn, () =>
                    {
                        if (committed || acceptBtn.panel == null) return;
                        committed = true;
                        var res = SocialSystem.CommitLoan(state, s, requested, eval.OfferedAmount, refused: false);
                        SaveQuiet(state);
                        RespondMessage(scrim, true, res.Message, true, onDone);
                    });
                    offerCard.Add(acceptBtn);
                    evalHost.Add(offerCard);
                }
                else
                {
                    var res = SocialSystem.CommitLoan(state, s, requested, 0, refused: true);
                    if (res.Acted) SaveQuiet(state);
                    RespondMessage(scrim, res.Acted, Loc.Format(eval.ReasonKey, nick), false, onDone);
                }
            });
        }

        // ================= 12. ลอกการบ้านเพื่อน: การ์ดวิชา 2 คอลัมน์ บอกว่าเพื่อนเก่งวิชานั้นแค่ไหน =================

        public static void OpenCopyHomeworkModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            var st = StudyPlan.Ensure(state);
            string nick = GameText.Nick(s);
            var (scrim, _, body) = OpenCenterDialog(host, Loc.Format("game.soc.copy.title", nick), "", "📝");
            InteractionDialog.Mount(body.parent, state, s, SceneTone.Mystery);
            bool committed = false;

            var risk = Box("soc-note", "warn");
            risk.Add(Icon(LineIconKind.Info, "soc-note-icon"));
            risk.Add(Text(Loc.Get("game.soc.copy.risk"), "soc-note-txt"));
            body.Add(risk);

            var hwTasks = st.tasks.Where(t => t.kind == StudyPlan.KindHomework && !t.waitingGrade).ToList();
            if (hwTasks.Count == 0)
            {
                body.Add(EmptyState("✅", Loc.Get("game.soc.copy.no_hw"), null));
                return;
            }

            // เช็กก่อนกดว่าลอกจากคนนี้ได้ไหม และพลังงานพอไหม (เงื่อนไขเดียวกับตอนลอกจริง)
            string blockAll = null;
            if (!StudyPlan.CanCopyHomeworkFrom(state, s, out string reasonKey, out int minClose))
                blockAll = StudyPlan.FormatTaskResult(state, new StudyPlan.TaskResult(false, reasonKey ?? "", "", minClose));
            else if (state.player.energy < GameCatalog.CopyHomeworkEnergyCost)
                blockAll = Loc.Format("game.people.act.no_energy", GameCatalog.CopyHomeworkEnergyCost);
            if (!string.IsNullOrEmpty(blockAll))
            {
                var lockNote = Box("soc-note", "warn");
                lockNote.Add(Icon(LineIconKind.Lock, "soc-note-icon"));
                lockNote.Add(Text(blockAll, "soc-note-txt"));
                body.Add(lockNote);
            }

            var secHead = Box("soc-sec-head");
            secHead.Add(Text(Loc.Get("game.soc.copy.list_title"), "soc-sec-title", "bold"));
            body.Add(secHead);

            var cards = new List<VisualElement>();
            foreach (var task in hwTasks)
            {
                string subjId = GameCatalog.Subjects[Mathf.Clamp(task.subject, 0, GameCatalog.Subjects.Length - 1)];
                int fScore = StudyPlan.NpcSubjectScore(state, s, task.subject);
                var c = Box("soc-card");
                bool off = !string.IsNullOrEmpty(blockAll);
                if (off) c.AddToClassList("off");
                c.Add(SubjectTile(subjId));
                c.Add(Text(StudyPlan.SubjectName(subjId), "soc-card-name", "bold"));
                // กำหนดส่งช่วยแยกงานวิชาเดียวกันหลายชิ้น
                c.Add(Text(StudyPlan.TaskDueText(task, state.clock), "soc-card-why"));
                c.Add(SkillBar(fScore, subjId));
                var chips = Box("soc-chips");
                chips.Add(CostChip(LineIconKind.Bolt, GameCatalog.CopyHomeworkEnergyCost.ToString()));
                c.Add(chips);
                int taskId = task.id;
                if (!off) Tap(c, () =>
                {
                    if (committed) return;
                    committed = true;
                    var res = StudyPlan.TryCopyHomework(state, s.id, taskId);
                    string msg = StudyPlan.FormatTaskResult(state, res);
                    if (res.Ok) SaveQuiet(state);
                    RespondMessage(scrim, res.Ok, msg, res.Ok && res.Key != "game.study.copy.caught", onDone);
                });
                cards.Add(c);
            }
            body.Add(CardGrid(cards));
        }

        /// <summary>ไอคอนทึบสีวิชา (ชุดสีเดียวกับหน้าการเรียน R17) พร้อมอีโมจิวิชา</summary>
        static VisualElement SubjectTile(string subjId)
        {
            var tile = Box("soc-subj-tile", "subj-" + subjId);
            tile.Add(Emoji(StudyPlan.SubjectEmoji(subjId), "soc-subj-emoji"));
            return tile;
        }

        /// <summary>แถบความเก่ง 0–100 สีวิชา มีคำนำหน้าสั้นๆ เช่น "เต้ยเก่ง"</summary>
        /// <summary>คำบอกระดับความเก่งของเพื่อนจากคะแนนวิชา 0-100 (หัวหน้าต่างบอกชื่อเพื่อนอยู่แล้ว จึงไม่ซ้ำชื่อ)</summary>
        static string SkillLevelText(int score) =>
            Loc.Get("game.soc.skill_lv." + (score >= 85 ? 3 : score >= 70 ? 2 : score >= 55 ? 1 : 0));

        static VisualElement SkillBar(int score, string subjId)
        {
            var row = Box("soc-skill");
            row.Add(Text(SkillLevelText(score), "soc-skill-txt"));
            var track = Box("soc-skill-track");
            var fill = Box("soc-skill-fill", "subj-" + subjId);
            fill.style.width = Length.Percent(Mathf.Clamp(score, 0, 100));
            track.Add(fill);
            row.Add(track);
            return row;
        }

        // ================= 13. ให้เพื่อนติว: เลือกวิชา (การ์ด 2 คอลัมน์) + เลือกค่าตอบแทน + ปุ่มค้างล่างสุด =================

        public static void OpenTutorModal(VisualElement host, GameState state, Student s, Action<bool, string, bool> onDone)
        {
            var st = StudyPlan.Ensure(state);
            var rel = PeopleSystem.FindStudentRelation(state, s.id);
            string nick = GameText.Nick(s);
            bool freeOk = SocialSystem.CanAskFreeTutor(state, s, rel);

            var (scrim, card, body) = OpenCenterDialog(host,
                Loc.Format("game.soc.tutor.title", nick),
                Loc.Get(freeOk ? "game.soc.tutor.sub_free" : "game.soc.tutor.sub_offer"), "📚");
            InteractionDialog.Mount(body.parent, state, s, SceneTone.Friend);
            bool committed = false;

            // คนที่ขอให้ติวไม่ได้เลย (ยังไม่รู้จัก ศิษย์เก่าที่สนิทไม่พอ) บอกเหตุผลบนสุด
            string personBlock = SocialSystem.TutorPersonBlockReason(state, s);
            if (personBlock != null)
            {
                var note = Box("soc-note", "warn");
                note.Add(Icon(LineIconKind.Lock, "soc-note-icon"));
                note.Add(Text(personBlock, "soc-note-txt"));
                body.Add(note);
            }

            // วิชาที่ติวได้: พ้น cooldown ของเพื่อนคนนี้กับวิชานี้แล้ว และเพื่อนเก่งพอ · เลือกตั้งต้นเป็นวิชาที่เพื่อนเก่งกว่าเรามากที่สุด
            string SubjectBlock(int i) =>
                StudyPlan.TutorCooldownText(state, s.id, i)
                ?? (!SocialSystem.FriendCanTutor(state, s, i) ? Loc.Get("game.soc.tutor.friend_low_short") : null);

            int selectedSubj = -1;
            int bestGap = int.MinValue;
            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                if (SubjectBlock(i) != null) continue;
                int gap = StudyPlan.NpcSubjectScore(state, s, i) - st.understanding[i];
                if (gap > bestGap) { bestGap = gap; selectedSubj = i; }
            }

            // ค่าตอบแทนตั้งต้น: ติวฟรีได้ใช้ "ไม่เสนออะไร" ไม่อย่างนั้นเลือกข้อเสนอแรกที่จ่ายไหว
            bool OfferAffordable(SocialCatalog.TutorOfferDef o) => o.MoneyCost <= 0 || state.player.money >= o.MoneyCost;
            string selectedOffer = freeOk ? "none"
                : (SocialCatalog.TutorOffers.FirstOrDefault(o => o.Id == "snack" && OfferAffordable(o))
                   ?? SocialCatalog.TutorOffers.FirstOrDefault(o => o.Id != "none" && OfferAffordable(o))
                   ?? SocialCatalog.TutorOffers[0]).Id;

            var subjHead = Box("soc-sec-head");
            subjHead.Add(Text(Loc.Get("game.soc.tutor.pick_subj"), "soc-sec-title", "bold"));
            body.Add(subjHead);

            Label ctaLabel = null;
            Label mainCostTxt = null, studyCostTxt = null;
            VisualElement goBtn = null;
            Label why = null;

            var subjEls = new List<VisualElement>();
            void Sync()
            {
                for (int i = 0; i < subjEls.Count; i++)
                    subjEls[i].EnableInClassList("selected", i == selectedSubj);
                if (goBtn == null) return;
                string block = personBlock
                    ?? (selectedSubj < 0 ? Loc.Get("game.soc.tutor.none_available") : null);
                int mainCost = 0, studyCost = 0;
                if (selectedSubj >= 0) SocialSystem.TutorCosts(state, s, selectedSubj, out mainCost, out studyCost);
                mainCostTxt.text = mainCost.ToString();
                studyCostTxt.text = studyCost.ToString();
                if (block == null && state.player.energy < mainCost) block = Loc.Format("game.people.act.no_energy", mainCost);
                if (block == null && st.studyEnergy < studyCost) block = Loc.Format("game.study.task.no_study_energy", studyCost);
                var offer = SocialCatalog.FindTutorOffer(selectedOffer);
                if (block == null && offer != null && !OfferAffordable(offer))
                    block = Loc.Format("game.soc.act.no_money", GameText.Number(offer.MoneyCost));
                goBtn.EnableInClassList("off", block != null);
                why.text = block ?? "";
                why.style.display = block != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            for (int i = 0; i < GameCatalog.Subjects.Length; i++)
            {
                int idx = i;
                string subjId = GameCatalog.Subjects[i];
                int score = StudyPlan.NpcSubjectScore(state, s, i);
                string block = SubjectBlock(i);
                var c = Box("soc-card", "pick");
                if (block != null) c.AddToClassList("off");
                var top = Box("soc-card-top");
                top.Add(SubjectTile(subjId));
                var check = Box("soc-check");
                check.Add(Icon(LineIconKind.Check, "soc-check-icon"));
                top.Add(check);
                c.Add(top);
                c.Add(Text(StudyPlan.SubjectName(subjId), "soc-card-name", "bold"));
                c.Add(block != null
                    ? Text(block, "soc-card-why")
                    : SkillBar(score, subjId));
                if (block == null) Tap(c, () => { selectedSubj = idx; Sync(); });
                subjEls.Add(c);
            }
            body.Add(CardGrid(subjEls));

            // ค่าตอบแทน: แถวตัวเลือก แบบที่เลือกมีพื้นมิ้นต์อ่อนกับวงติ๊กเขียว · จ่ายไม่ไหวจางลงพร้อมเหตุผล
            var offerHead = Box("soc-sec-head");
            offerHead.Add(Text(Loc.Get("game.soc.tutor.pick_offer"), "soc-sec-title", "bold"));
            body.Add(offerHead);
            var offerEls = new List<(string id, VisualElement el)>();
            void SyncOffers()
            {
                foreach (var pair in offerEls)
                    pair.el.EnableInClassList("selected", pair.id == selectedOffer);
                Sync();
            }

            foreach (var offer in SocialCatalog.TutorOffers)
            {
                string oid = offer.Id;
                bool affordable = OfferAffordable(offer);
                var row = Box("soc-option-row");
                if (!affordable) row.AddToClassList("off");
                var left = Box("soc-option-text");
                string title = Loc.Get("game.soc.tutor.offer." + oid);
                if (oid == "none" && freeOk) title += " ★";
                left.Add(Text(title, "soc-option-title", "bold"));
                left.Add(Text(affordable
                    ? Loc.Get("game.soc.tutor.offer." + oid + ".desc")
                    : Loc.Format("game.soc.act.no_money", GameText.Number(offer.MoneyCost)), "soc-option-sub"));
                row.Add(left);
                row.Add(offer.MoneyCost > 0
                    ? CostChip(null, Loc.Format("game.soc.money_baht", GameText.Number(offer.MoneyCost)))
                    : CostChip(null, Loc.Get("game.people.act.free"), "free"));
                var check = Box("soc-option-check");
                check.Add(Icon(LineIconKind.Check, "soc-option-check-icon"));
                row.Add(check);
                if (affordable) Tap(row, () => { selectedOffer = oid; SyncOffers(); });
                offerEls.Add((oid, row));
                body.Add(row);
            }

            // ปุ่มค้างล่างสุด: ค่าพลังงานจริงของวิชาที่เลือก (พลังงานหลัก + พลังงานการเรียน)
            var (footer, go, label) = AddFooterButton(card, Loc.Get("game.soc.tutor.confirm_short"), LineIconKind.Bolt, "0");
            goBtn = go;
            ctaLabel = label;
            mainCostTxt = go.Q<Label>(className: "soc-cta-cost-txt");
            var studyCost = Box("soc-cta-cost");
            studyCost.Add(Icon(LineIconKind.Book, "soc-cta-cost-icon"));
            studyCostTxt = Text("0", "soc-cta-cost-txt", "medium");
            studyCost.Add(studyCostTxt);
            go.Add(studyCost);
            why = Text("", "soc-footer-why");
            footer.Insert(0, why);
            SyncOffers();

            Tap(go, () =>
            {
                if (go.ClassListContains("off") || selectedSubj < 0) return;
                if (committed) return;
                committed = true;
                var res = SocialSystem.TryTutorWithOffer(state, s, selectedSubj, selectedOffer);
                if (res.Acted) SaveQuiet(state);
                RespondMessage(scrim, res.Acted, res.Message, res.Ok, onDone);
            });
        }

        // ================= 14. Post-Turn Random Social Event Modal (5 เหตุการณ์: Slide + 3 ชอยส์) =================

        public static void OpenPostTurnEventModal(VisualElement host, GameState state, Action onDone)
        {
            if (!SocialSystem.HasPendingEvent(state)) { onDone?.Invoke(); return; }
            var ev = state.social.pendingEvent;
            if (DailyStoryCatalog.Find(ev.eventId) is StoryDef story) { OpenStoryModal(host, state, ev, story, onDone); return; }
            var def = SocialCatalog.FindEvent(ev.eventId);
            if (def == null) { ev.active = false; onDone?.Invoke(); return; }

            int myStudentId = state.player?.studentId ?? -1;
            var s1 = ev.primaryStudentId >= 0 && ev.primaryStudentId < state.world.students.Count && ev.primaryStudentId != myStudentId
                ? state.world.students[ev.primaryStudentId] : null;
            var s2 = ev.secondaryStudentId >= 0 && ev.secondaryStudentId < state.world.students.Count && ev.secondaryStudentId != myStudentId
                ? state.world.students[ev.secondaryStudentId] : null;
            if (s1 == null && def.Id != "hos_depression_support") { ev.active = false; onDone?.Invoke(); return; }

            string n1 = s1 != null ? GameText.Nick(s1) : "";
            string n2 = s2 != null ? GameText.Nick(s2) : "";
            // การ์ดตัวเลือกไม่มีบรรทัดคำนำใต้หัว (ผู้ออกแบบสั่ง 2026-12-09) หัวเรื่องกับกล่องเล่าเรื่องพอแล้ว
            var (scrim, _, body) = OpenCenterDialog(host,
                Loc.Get("game.soc.ev." + def.Id + ".title"),
                "", def.Emoji, allowScrimClose: false);
            // Some event records carry a placeholder student even though the story has no student speaker.
            var theme = InteractionSceneTheme.EventTone(def.Id);
            if (def.Id == "react_teacher_warning")
            {
                int room = state.world.playerRoom;
                int teacherId = room >= 0 && room < state.world.rooms.Count ? state.world.rooms[room].homeroomTeacher : -1;
                if (teacherId >= 0 && teacherId < state.world.teachers.Count)
                    InteractionDialog.Mount(body.parent, state, null, theme, teacher: state.world.teachers[teacherId])?.Begin(ChibiEmotion.Thinking);
            }
            else if (def.Id == "hos_depression_support")
            {
                if (s1 != null)
                    InteractionDialog.Mount(body.parent, state, s1, theme)?.Begin(ChibiEmotion.Nervous);
                else
                {
                    var guidance = state.world.teachers?.FirstOrDefault(t => t != null && t.role == "guidance");
                    if (guidance != null)
                        InteractionDialog.Mount(body.parent, state, null, theme, teacher: guidance)?.Begin(ChibiEmotion.Thinking);
                }
            }
            else if (def.NeedsFriend)
            {
                var scene = InteractionDialog.Mount(body.parent, state, s1, theme, def.NeedsTwoFriends ? s2 : null);
                switch (def.Id)
                {
                    case "dilemma_night_before_due": scene.Begin(ChibiEmotion.Crying); break;
                    case "react_gratitude_return": scene.Begin(ChibiEmotion.Happy); break;
                    case "sol_forgot_pe_kit": scene.Begin(ChibiEmotion.Surprised); break;
                    case "npc_crisis_reachout":
                    case "react_strict_family_warn":
                    case "dilemma_exam_cheat_whisper": scene.Begin(ChibiEmotion.Nervous); break;
                    case "hos_witness_bully":
                        scene.Begin(ChibiEmotion.Nervous);
                        scene.Begin(ChibiEmotion.Angry, 1);
                        break;
                    case "hos_toxic_provoke": scene.Begin(ChibiEmotion.Angry); break;
                }
            }

            var descBox = Box("st-quiz-box");
            descBox.Add(Text(Loc.Format("game.soc.ev." + def.Id + ".desc", n1, n2), "st-quiz-q", "medium"));
            body.Add(descBox);

            int sliderVal = 50;
            if (def.HasSlider)
            {
                string sliderKey = "game.soc.ev." + def.Id + ".slider";
                string SliderLevel(int value) => Loc.Get(sliderKey + (value <= 33 ? ".low" : value <= 66 ? ".mid" : ".high"));

                Label sliderLbl = null;
                var slCard = Box("gm-modal-box");
                slCard.Add(BuildSliderRow(
                    Loc.Get(sliderKey),
                    SliderLevel(sliderVal),
                    0.5f,
                    out sliderLbl,
                    f => { sliderVal = Mathf.RoundToInt(f * 100f); sliderLbl.text = SliderLevel(sliderVal); }));
                slCard.Add(Text(Loc.Get("game.soc.ev." + def.Id + ".slider_hint"), "gm-modal-detail"));
                body.Add(slCard);
            }

            void ShowEventResult(SocialSystem.SocialEventOutcome o)
            {
                bool anyGood = o.Effects != null && o.Effects.Any(e => e.dim == "fatigue" ? e.delta < 0 : e.delta > 0);
                if (anyGood) SfxPlayer.Play(SfxId.Positive);
                Respond(scrim, o.Tone, b =>
                {
                    // ฉากก่อน ตัวเลขทีหลัง (#240): ประโยคสรุปตัวหนา แล้วค่อยเป็นกล่องเทาเดียวแยกตามคน ใส่สีแค่ลูกศรกับคำ (ผู้ออกแบบเลือก 2026-11-30)
                    b.Add(Text(o.Headline, "soc-fx-headline", "bold"));
                    if (!string.IsNullOrEmpty(o.Detail)) b.Add(Text(o.Detail, "soc-page-hint"));
                    if (o.Effects != null && o.Effects.Count > 0)
                    {
                        // ความเหนื่อยเพิ่ม = แย่ ค่าอื่นเพิ่ม = ดี
                        var items = o.Effects.Select(e => (e.who, EffectLabelKey(e.dim), EffectWord(e.dim, e.delta), e.delta > 0,
                            e.dim == "fatigue" ? e.delta < 0 : e.delta > 0)).ToList();
                        b.Add(EffectBox(state, items));
                    }
                    if (!string.IsNullOrEmpty(o.LongTermNote)) b.Add(Text(o.LongTermNote, "soc-page-hint"));
                }, () =>
                {
                    SaveQuiet(state);
                    onDone?.Invoke();
                }, o.Effects, scripted: InteractionReactionResolver.SpeakerForResult(o.ResultKey));
            }

            bool resolved = false;
            foreach (string choiceId in def.Choices)
            {
                string cid = choiceId;
                // ตัวเลือกที่ทำไม่ได้ตอนนี้ (เช่น เงินไม่พอคืนหนี้) จางลงพร้อมเหตุผล ไม่ให้กดแล้วโดนลงโทษ
                string choiceBlock = SocialSystem.EventChoiceBlockReason(state, ev, cid);
                // ปุ่มทึบสีประจำหัวข้อ: เหตุการณ์ความขัดแย้งสีแดง เหตุการณ์ทั่วไปสีเขียว CI (ผู้ออกแบบสั่ง 2026-12-11)
                var row = ChoiceButton(Loc.Format("game.soc.ev." + def.Id + ".c." + cid, n1, n2),
                    def.Id.StartsWith("hos_") ? "hot" : "mint", null, ChoiceSkills(def.Id + "." + cid), choiceBlock);
                if (choiceBlock != null)
                {
                    body.Add(row);
                    continue;
                }
                Tap(row, () =>
                {
                    if (resolved) return;
                    resolved = true;
                    var outcome = SocialSystem.ResolvePostTurnEvent(state, cid, sliderVal);
                    SaveQuiet(state);
                    ShowEventResult(outcome);
                });
                body.Add(row);
            }
        }

        // ================= 15. คำชวนจาก NPC ตอนเริ่มเทิร์น (ผู้ออกแบบสั่ง 2026-12-02) =================
        // ฉากก่อน: คำพูดของคนชวนในกล่องเทา → ตัวเลือก 2 แถว (ตอบรับพร้อมค่าใช้จ่าย · ไว้คราวหน้า)
        // ตอบรับแล้ว: ชวนคุยใช้หน้าผลการคุยเดิม แบบอื่นใช้ประโยคสรุปตัวหนา + กล่องผล + ปุ่มไปต่อ

        public static void OpenInviteModal(VisualElement host, GameState state, Action onDone)
        {
            var inv = NpcInviteSystem.Current(state);
            var s = NpcInviteSystem.StudentOf(state, inv);
            if (inv == null || s == null)
            {
                if (inv != null) NpcInviteSystem.Decline(state, inv);
                onDone?.Invoke();
                return;
            }
            string nick = GameText.Nick(s);
            var act = inv.kind == "activity" ? SocialCatalog.FindActivity(inv.activityId) : null;
            string subj = inv.arg >= 0 && inv.arg < GameCatalog.Subjects.Length && inv.kind == "tutor"
                ? StudyPlan.SubjectName(GameCatalog.Subjects[inv.arg]) : "";
            string actName = act != null ? Loc.Get("game.soc.act." + act.Id) : "";

            bool heartInv = RomanceCatalog.IsRomanceInvite(inv.kind);
            var (scrim, card, body) = OpenCenterDialog(host,
                heartInv ? RomanceSystem.InviteTitle(state, inv, s) : Loc.Format("game.soc.invite.title." + inv.kind, nick, actName),
                "", heartInv ? RomanceSystem.InviteEmoji(inv) : act?.Emoji ?? InviteEmoji(inv.kind), allowScrimClose: false);
            InteractionDialog.Mount(body.parent, state, s, heartInv ? SceneTone.Heart : SceneTone.Friend);

            // คำพูดของคนชวน
            if (!heartInv && (inv.reason == "friend_of" || inv.reason == "needs_tutor" || inv.reason == "fame" || inv.reason == "random"))
            {
                string reason = inv.reason;
                string friend = "";
                if (reason == "friend_of")
                {
                    if (inv.reasonArg >= 0 && inv.reasonArg < state.world.students.Count
                        && PeopleSystem.FindStudentRelation(state, inv.reasonArg)?.known == true)
                        friend = GameText.Nick(state.world.students[inv.reasonArg]);
                    else reason = "random";
                }
                body.Add(Text(Loc.Format("game.soc.invite.reason." + reason, NpcLifeSystem.RoomLabel(state, s), friend), "vn-context"));
            }
            var say = Box("st-quiz-box");
            say.Add(Text(heartInv ? RomanceSystem.InviteSpeech(state, inv, s) : InviteSpeech(state, inv, s, subj, actName), "st-quiz-q", "medium"));
            body.Add(say);

            // ตอบรับ
            string block = NpcInviteSystem.BlockReason(state, inv);
            int energy = NpcInviteSystem.EnergyCost(state, inv);
            int money = NpcInviteSystem.MoneyCost(inv);
            // ปุ่มทึบสีประจำหัวข้อ ค่าใช้จ่ายเป็นไอคอนใต้ชื่อ (ผู้ออกแบบสั่ง 2026-12-11)
            string inviteTone = heartInv ? "heart" : "mint";
            var yesCosts = new List<(LineIconKind, string)>();
            if (energy > 0) yesCosts.Add((LineIconKind.Bolt, GameText.Number(energy)));
            if (money > 0) yesCosts.Add((LineIconKind.Coin, GameText.Number(money)));
            // กิจกรรมในโรงเรียนที่มีมินิเกม: ปุ่มตอบรับแยกเป็น "เล่นด้วยกัน" (เปิดมินิเกม) กับ "รู้ผลเลย" (สรุปผลทันทีแบบเดิม)
            bool mgInvite = !heartInv && act != null && !act.IsOutOfSchool && Minigames.MinigameRegistry.HasMinigame(act.Id);
            var yes = ChoiceButton(Loc.Get(mgInvite ? "game.soc.invite.accept.activity_play" : "game.soc.invite.accept." + inv.kind), inviteTone, yesCosts, null, block);
            body.Add(yes);
            VisualElement quick = null;
            if (mgInvite)
            {
                quick = ChoiceButton(Loc.Get("game.soc.invite.accept.activity_quick"), inviteTone, yesCosts, null, block);
                body.Add(quick);
            }

            // ไว้คราวหน้า
            var no = ChoiceButton(Loc.Get("game.soc.invite.decline"), inviteTone);
            body.Add(no);

            bool done = false;
            Tap(no, () =>
            {
                if (done) return;
                done = true;
                var relation = PeopleSystem.FindStudentRelation(state, s.id);
                int before = relation?.close ?? 0;
                NpcInviteSystem.Decline(state, inv);
                SaveQuiet(state);
                Respond(scrim, -1, b =>
                {
                    b.Add(Text(Loc.Format(relation?.known == true ? "game.soc.invite.decline_desc" :
                        "game.soc.invite.decline_desc_new", nick), "soc-fx-headline", "bold"));
                    int delta = (relation?.close ?? 0) - before;
                    if (delta != 0) b.Add(EffectBox(state, new List<(int, string, string, bool, bool)> {
                        (s.id, EffectLabelKey("close"), EffectWord("close", delta), delta > 0, delta > 0)
                    }));
                }, onDone, declined: true);
            });

            if (block != null) return;

            void AcceptNow()
            {
                if (done) return;
                var res = NpcInviteSystem.Accept(state, inv);
                if (!res.Ok) return;
                done = true;
                SaveQuiet(state);
                if (res.IsTalk)
                {
                    ShowTalkOutcome(host, scrim, state, s, res.Talk, onDone);
                    return;
                }
                ShowInviteResult(host, scrim, state, s, res, onDone);
            }

            Tap(yes, () =>
            {
                if (done) return;
                if (!mgInvite) { AcceptNow(); return; }
                done = true;
                body.SetEnabled(false);
                // ยังไม่หักพลังงานระหว่างเล่น: คำชวนค้างในคิวจนมินิเกมจบ แล้วค่อยตอบรับพร้อมผลเกมครั้งเดียว
                Minigames.MinigameModal.Open(host, state, s, act, mgRes =>
                {
                    var res = NpcInviteSystem.Accept(state, inv, mgRes);
                    SaveQuiet(state);
                    // หน้าต่างถูกถอดออกจากจอ (ออกจากหน้าเกม ล้างหน้าจอ): บันทึกผลอย่างเดียว คิวที่เหลือขึ้นตอนสร้างหน้าใหม่
                    if (mgRes != null && mgRes.Aborted) return;
                    if (!res.Ok)
                    {
                        scrim.RemoveFromHierarchy();
                        onDone?.Invoke();
                        return;
                    }
                    ShowInviteResult(host, scrim, state, s, res, onDone);
                });
            });
            if (quick != null) Tap(quick, AcceptNow);
        }

        static void ShowInviteResult(VisualElement host, VisualElement scrim, GameState state, Student s, NpcInviteSystem.InviteResult res, Action onDone)
        {
            if (res.Ok) SfxPlayer.Play(SfxId.Positive);
            Respond(scrim, 1, body => FillInviteResult(body, state, res), onDone, res.Effects);
        }

        static void FillInviteResult(ScrollView body, GameState state, NpcInviteSystem.InviteResult res)
        {
            body.Add(Text(res.Headline, "soc-fx-headline", "bold"));
            if (!string.IsNullOrEmpty(res.Detail))
            {
                var tale = Box("st-quiz-box");
                tale.Add(Text(res.Detail, "st-quiz-q", "medium"));
                body.Add(tale);
            }
            var items = new List<(int who, string labelKey, string word, bool up, bool good)>();
            foreach (var (who, dim, delta) in res.Effects)
            {
                if (dim == "energy")
                    items.Add((who, EnergyLabelKey, Loc.Format("game.soc.out.energy", -delta, state.player.energy), false, false));
                else if (dim == "money")
                    items.Add((who, EffectLabelKey("money"), Loc.Format("game.soc.money_baht", GameText.Number(Math.Abs(delta))), delta > 0, delta > 0));
                else
                    items.Add((who, EffectLabelKey(dim), EffectWord(dim, delta), delta > 0, delta > 0));
            }
            if (items.Count > 0) body.Add(EffectBox(state, items));
        }

        static string InviteSpeech(GameState state, NpcInvite inv, Student s, string subj, string actName)
        {
            switch (inv.kind)
            {
                case "help":
                    string other = s.problemArg >= 0 && s.problemArg < state.world.students.Count && (s.problem == "fight" || s.problem == "left_out" || s.problem == "heartbroken" || s.problem == "bullied")
                        ? GameText.Nick(state.world.students[s.problemArg])
                        : s.problemArg >= 0 && s.problemArg < GameCatalog.Subjects.Length ? StudyPlan.SubjectName(GameCatalog.Subjects[s.problemArg]) : "";
                    return Loc.Format("game.soc.invite.say.help." + (string.IsNullOrEmpty(s.problem) ? "lonely" : s.problem), other);
                case "gossip":
                    var pool = state.social.gossipPool;
                    var g = inv.arg >= 0 && inv.arg < pool.Count ? pool[inv.arg] : null;
                    var who = g != null && g.a >= 0 && g.a < state.world.students.Count ? state.world.students[g.a] : null;
                    return Loc.Format("game.soc.invite.say.gossip", who != null ? NpcLifeSystem.RoomLabel(state, who) : "");
                case "tutor": return Loc.Format("game.soc.invite.say.tutor", subj);
                case "room_visit": return Loc.Format("game.soc.invite.say.room_visit", NpcLifeSystem.RoomLabel(state, s));
                case "activity":
                    if (inv.reason == "rematch") return Loc.Format("game.soc.invite.say.rematch", actName);
                    if (inv.reason == "ritual") return Loc.Format("game.soc.invite.say.ritual", actName);
                    return Loc.Format("game.soc.invite.say.activity", actName);
                default: return Loc.Get("game.soc.invite.say.chat");
            }
        }

        static string InviteEmoji(string kind) =>
            kind == "tutor" ? "📚" : kind == "help" ? "🫂" : kind == "gossip" ? "🤫" : kind == "room_visit" ? "🏫" : "💬";

        // ================= Helper UI =================

        static VisualElement BuildSliderRow(string label, string initialVal, float initialNorm, out Label valLabel, Action<float> onChange)
        {
            var wrap = Box("soc-slider-row");
            var head = Box("soc-st-detail-head");
            head.Add(Text(label, "soc-slider-title", "bold"));
            valLabel = Text(initialVal, "soc-slider-val", "bold");
            head.Add(valLabel);
            wrap.Add(head);
            var sl = new CcSlider(initialNorm);
            sl.Changed += onChange;
            wrap.Add(sl);
            return wrap;
        }

        /// <summary>แปลงตัวเลขผลเหตุการณ์ (+1.0, +3, -4 ฯลฯ) เป็นคำตอบรับเชิงความรู้สึกที่สื่ออารมณ์กว่า</summary>
        public static string QualitativeClassEffect(string rawVal, bool positive)
        {
            string s = (rawVal ?? "").Trim();
            if (s.IndexOfAny(new[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' }) < 0)
                return s; // เป็นข้อความอยู่แล้ว เช่น "ติวเสริม"
            string numStr = new string(s.Where(c => char.IsDigit(c) || c == '.').ToArray());
            double mag = 1.0;
            double.TryParse(numStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out mag);
            bool isDecimal = s.Contains(".");
            bool big = isDecimal ? mag >= 1.5 : mag >= 6.0;
            bool mid = isDecimal ? mag >= 0.8 : mag >= 3.0;
            if (positive)
                return Loc.Get(big ? "game.soc.feel.pos_big" : mid ? "game.soc.feel.pos_mid" : "game.soc.feel.pos_small");
            return Loc.Get(big ? "game.soc.feel.neg_big" : mid ? "game.soc.feel.neg_mid" : "game.soc.feel.neg_small");
        }

        /// <summary>
        /// กล่องเทาเดียวแสดงผลแยกตามคน (#240 ผู้ออกแบบเลือก 2026-11-30): หัวกลุ่มเป็นหน้าการ์ตูนตามด้วยชื่อ
        /// แถวละค่า: ชื่อค่า ซ้าย · ลูกศรกับคำ ขวา (ลูกศรตามทิศของค่า สีตามดีหรือแย่) · who = -1 คือตัวผู้เล่น ไว้ท้ายสุด
        /// </summary>
        /// who: studentId · -1 = ผู้เล่น · -2 = ครู (ต้องส่ง teacher มาด้วย)
        static VisualElement EffectBox(GameState state, List<(int who, string labelKey, string word, bool up, bool good)> items, Teacher teacher = null,
            Student speaker = null, ChibiEmotion? reaction = null)
        {
            // แบบใหม่ (ผู้ออกแบบสั่ง 2026-12-11): ต่อคน 1 แถว · ซ้ายเป็นรูปครึ่งตัวในกรอบ 1 : 1.5 พื้นขาว
            // ขวาเป็นชื่อชิดซ้ายบนสุด แล้วตารางช่องสถานะ 2 คอลัมน์ (4 ช่องต่อบล็อก เกินนั้นเพิ่มแถว)
            // ช่องสถานะ: ไอคอน + ชื่อสถานะ แล้วลูกศรกับคำ · พื้นทึบตามผล (ดีเขียวเข้ม แย่แดง พลังงานที่ใช้เทาเข้ม) ตัวขาว
            var box = Box("soc-fx-box");
            var order = items.Select(e => e.who).Distinct().Where(w => w != -2 || teacher != null).OrderBy(w => w == -1 ? 1 : 0).ToList();
            int shown = 0;
            foreach (int who in order)
            {
                if (who >= state.world.students.Count) continue;
                if (shown++ > 0) box.Add(Box("soc-fx-divider"));

                var person = Box("soc-fx-person");
                var portrait = Box("soc-fx-portrait");
                var chibi = new ChibiView
                {
                    Animate = false,
                    ScenePortrait = true,
                    Data = who == -1
                        ? state.character.WithEmotion(PeopleSystem.EmotionOf(state, state.Me))
                        : who < 0 ? PeopleSystem.AppearanceOf(state, teacher) : PeopleSystem.AppearanceOf(state, state.world.students[who]),
                };
                if (who == speaker?.id && reaction.HasValue) chibi.SetEmotion(reaction.Value, true);
                chibi.AddToClassList("soc-fx-portrait-chibi");
                portrait.Add(chibi);
                person.Add(portrait);

                var side = Box("soc-fx-side");
                string name = who == -1 ? Loc.Get("game.soc.fx.you") : who < 0 ? GameText.TeacherName(teacher) : GameText.Nick(state.world.students[who]);
                side.Add(Text(name, "soc-fx-who", "bold"));

                var cells = new List<VisualElement>();
                foreach (var e in items.Where(x => x.who == who))
                {
                    bool isEnergy = e.labelKey == EnergyLabelKey;
                    // ไอคอนใหญ่อยู่กลางแนวตั้งด้านซ้าย · ขวาเป็นชื่อสถานะตัวใหญ่ แล้วลูกศรกับคำบรรทัดล่าง ชิดซ้ายแนวเดียวกับชื่อ (ผู้ออกแบบสั่ง 2026-12-11)
                    var cell = Box("soc-fx-cell", isEnergy ? "neutral" : e.good ? "up" : "down");
                    cell.Add(Icon(EffectIcon(e.labelKey), "soc-fx-cell-icon"));
                    var txt = Box("soc-fx-cell-txt");
                    var label = Text(e.labelKey.StartsWith(LiteralPrefix) ? e.labelKey.Substring(LiteralPrefix.Length) : Loc.Get(e.labelKey), "soc-fx-cell-label", "bold");
                    FitOneLine(label, 15f, 11f);
                    txt.Add(label);
                    var bottom = Box("soc-fx-cell-bottom");
                    if (!isEnergy) bottom.Add(Icon(e.up ? LineIconKind.ArrowUp : LineIconKind.ArrowDown, "soc-fx-cell-arrow"));
                    var word = Text(e.word, "soc-fx-cell-word", "medium");
                    FitOneLine(word, 13f, 10f); // คำยาวเกินช่องให้ตัวเล็กลง ไม่ตัดขึ้นบรรทัดใหม่กลางคำ (ผู้ออกแบบสั่ง 2026-12-11)
                    bottom.Add(word);
                    txt.Add(bottom);
                    cell.Add(txt);
                    cells.Add(cell);
                }
                side.Add(EffectGrid(cells));
                person.Add(side);
                box.Add(person);
            }
            return box;
        }

        /// <summary>
        /// ข้อความบรรทัดเดียวที่ย่อขนาดเองเมื่อยาวเกินพื้นที่ (ผู้ออกแบบสั่ง 2026-12-11): ไม่ขึ้นบรรทัดใหม่กลางคำ
        /// ขนาดตัวอักษรลดตามสัดส่วนความกว้างที่เหลือ ระหว่าง maxSize ถึง minSize
        /// เล็กสุดแล้วยังไม่พอ: ขึ้นบรรทัดใหม่ได้ ตรงช่องว่างหรือจุดตัดคำที่มองไม่เห็น (U+200B) ในข้อความไทยเท่านั้น ไม่ตัดกลางคำ
        /// </summary>
        public static void FitOneLine(Label label, float maxSize, float minSize)
        {
            if (label == null) return;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.fontSize = maxSize;
            float lastAvail = -1f;
            label.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var parent = label.parent;
                if (parent == null || string.IsNullOrEmpty(label.text)) return;
                float used = 0f;
                var dir = parent.resolvedStyle.flexDirection;
                if (dir == FlexDirection.Row || dir == FlexDirection.RowReverse)
                    foreach (var c in parent.Children())
                        if (c != label) used += c.layout.width + c.resolvedStyle.marginLeft + c.resolvedStyle.marginRight;
                float avail = parent.contentRect.width - used - label.resolvedStyle.marginLeft - label.resolvedStyle.marginRight;
                if (avail <= 1f || Mathf.Abs(avail - lastAvail) < 0.5f) return;
                lastAvail = avail;
                float size = label.resolvedStyle.fontSize;
                float w = label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (size <= 0f || w <= 0f) return;
                // ความกว้างแปรตามขนาดตัวอักษร: หาขนาดที่พอดีพื้นที่ แล้วจำกัดในช่วงที่กำหนด
                float target = Mathf.Clamp(Mathf.Floor(size * avail / w * 2f) / 2f, minSize, maxSize);
                if (Mathf.Abs(target - size) >= 0.5f) label.style.fontSize = target;
                bool tooLong = target <= minSize && w * target / size > avail;
                label.style.whiteSpace = tooLong ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            });
        }

        /// <summary>ตารางช่องสถานะ 2 คอลัมน์ · ช่องเดี่ยวแถวสุดท้ายกว้างเท่าช่องอื่น (ตั้งความกว้างจริงหลังจัดหน้า)</summary>
        static VisualElement EffectGrid(IList<VisualElement> cells)
        {
            var grid = Box("soc-fx-grid");
            foreach (var c in cells) grid.Add(c);
            if (cells.Count >= 3 && cells.Count % 2 == 1)
            {
                var first = cells[0];
                var last = cells[cells.Count - 1];
                last.AddToClassList("solo");
                grid.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    float w = first.resolvedStyle.width;
                    if (w > 0f && Mathf.Abs(last.resolvedStyle.width - w) > 0.5f) last.style.width = w;
                });
            }
            return grid;
        }

        /// <summary>ไอคอนประจำสถานะในช่องผล</summary>
        static void AddStressEffect(List<(int who, string labelKey, string word, bool up, bool good)> items, int id, int delta)
        {
            if (delta == 0) return;
            items.Add((id, "game.soc.fx.stress", Loc.Get(delta < 0 ? "game.soc.fx.relaxed" : "game.soc.fx.tense"), delta > 0, delta < 0));
        }

        static LineIconKind EffectIcon(string labelKey)
        {
            if (labelKey == null || labelKey.StartsWith(LiteralPrefix)) return LineIconKind.Users;
            switch (labelKey)
            {
                case "game.people.bar.close": return LineIconKind.Heart;
                case "game.people.bar.trust": return LineIconKind.Shield;
                case "game.people.bar.respect": return LineIconKind.Star;
                case "game.stat.happiness": return LineIconKind.Smile;
                case "game.soc.fx.stress": return LineIconKind.FaceWarn;
                case "game.soc.fx.fatigue": return LineIconKind.Moon;
                case EnergyLabelKey: return LineIconKind.Bolt;
                case "game.stat.money": return LineIconKind.Coin;
                case "game.stat.study": return LineIconKind.Book;
                case "game.stat.conduct": return LineIconKind.Flag;
                case "game.stat.health": return LineIconKind.MedicalCross;
                case "game.stat.popularity": return LineIconKind.Users;
                case "game.hos.bar.hate": return LineIconKind.HeartCrit;
                default: return labelKey.StartsWith("game.skill.") ? ClubStorySystem.SkillIcon(labelKey.Substring(11)) : LineIconKind.Info;
            }
        }

        /// <summary>ป้ายในกล่องผลที่ประกอบข้อความเสร็จแล้ว (เช่น "ชื่อเสียงกับเด็กศิลป์") ไม่ต้องแปลคีย์ซ้ำ</summary>
        const string LiteralPrefix = "\u0001";
        static string LiteralLabel(string text) => LiteralPrefix + text;
        /// <summary>แถวพลังงานที่ใช้ในกล่องผล: ไอคอนสายฟ้าสีเทา ไม่ใช่ลูกศรผลดีหรือร้าย</summary>
        const string EnergyLabelKey = "game.stat.energy";

        static string EffectLabelKey(string dim) =>
            dim == "close" || dim == "trust" || dim == "respect" ? "game.people.bar." + dim
            : dim == "fatigue" ? "game.soc.fx.fatigue"
            : dim == "hate" ? "game.hos.bar.hate"
            : dim == "stress" ? "game.soc.fx.stress"
            : dim.StartsWith("skill.") ? "game." + dim
            : "game.stat." + dim;

        /// <summary>คำบอกขนาดผล ไม่มีตัวเลข: ความสัมพันธ์ใช้คำเฉพาะของแต่ละด้าน ค่าของผู้เล่นใช้ เพิ่มขึ้น/ลดลง 3 ระดับ</summary>
        static string EffectWord(string dim, int delta)
        {
            int mag = Math.Abs(delta);
            bool up = delta > 0;
            if (dim == "close" || dim == "trust" || dim == "respect")
                return Loc.Get("game.soc.feel." + dim + "." + (up ? (mag >= 5 ? "up_big" : "up") : (mag >= 5 ? "down_big" : "down")));
            string size = mag >= 6 ? "_big" : mag >= 3 ? "" : "_small";
            return Loc.Get("game.soc.fx.stat." + (up ? "up" : "down") + size);
        }

        static void AddFeelingPill(VisualElement host, string dim, int delta, bool invertColor = false)
        {
            if (delta == 0) return;
            bool good = invertColor ? delta < 0 : delta > 0;
            int mag = Math.Abs(delta);
            string key = "game.soc.feel." + dim + "." + (good ? (mag >= 5 ? "up_big" : "up") : (mag >= 5 ? "down_big" : "down"));
            var p = Box("soc-delta-pill", good ? "up" : "down");
            p.Add(Text(Loc.Get(key), "soc-delta-txt", "bold"));
            host.Add(p);
        }

        static int CountBits(int mask, int maxBits)
        {
            int c = 0;
            for (int i = 0; i < maxBits; i++) if ((mask & (1 << i)) != 0) c++;
            return c;
        }
    }
}
