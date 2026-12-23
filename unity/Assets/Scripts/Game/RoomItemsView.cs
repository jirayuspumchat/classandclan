using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.School;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// หน้าสิ่งของในห้องเรียน (docs/classroom-items.md ส่วนที่ 3 · docs/classroom-items-damage-plan.md ส่วนที่ 4)
    /// Grid 3 ช่อง: รูปของในวงกลมขาว ชื่อ และคำบอกสภาพ · แตะช่องเพื่อเปิดการ์ดสิ่งของ (ซ่อมตามสาเหตุ หรือทำอย่างอื่น)
    /// ของรายคน (โต๊ะ เก้าอี้) แตะแล้วเข้าไปเป็น Grid รายคนในหน้าเดิม ปุ่มย้อนกลับพากลับมา
    /// </summary>
    public sealed partial class PlaceView
    {
        VisualElement _itemsOverlay, _itemCard;
        Action _itemsBack;
        // เหตุการณ์สดที่แสดงอยู่บนแผ่นสิ่งของที่เปิดอยู่ · ผู้เล่นปิดแผ่นไปโดยไม่เลือก = ระบบเลือกให้ (_walkAway)
        RoomLiveTrace _shownTrace;
        Func<bool> _walkAway;

        static string RoomText(string key, params object[] args) => Loc.Format("game.room." + key, args);

        /// <summary>ข้อความที่ห้องส่วนกลางใช้คำต่างจากห้องเรียน: game.room.common.{key}</summary>
        static string PlaceText(RoomInventory inv, string key, params object[] args)
            => RoomText((CommonRoomSystem.IsCommon(inv.placeId) ? "common." : "") + key, args);

        static int FundOf(RoomInventory inv) => CommonRoomSystem.IsCommon(inv.placeId) ? inv.careBudget : inv.classFund;

        static string ItemName(RoomItemRuntime x) => RoomText("item." + x.id);

        /// <summary>ชื่อชิ้นย่อยรายคน "โต๊ะของมีน" · ของผู้เล่นเป็น "โต๊ะของคุณ" (รูปแบบชื่อรอผู้ออกแบบ 💡)</summary>
        string UnitName(RoomItemRuntime x, int unit)
        {
            var u = x.units[unit];
            if (u.studentId == _state.player.studentId) return RoomText("unit.mine." + x.id);
            var st = _state.world.students.Find(z => z != null && z.id == u.studentId);
            return RoomText("unit." + x.id, st != null ? GameText.Nick(st) : (unit + 1).ToString());
        }

        /// <summary>หน้าเจ้าของชิ้นรายคน (โต๊ะ เก้าอี้) วงกลมเล็กติดมุมขวาล่างของรูปของ ให้รู้ทันทีว่าเป็นของใคร
        /// ไม่ขยับเพราะ Grid มีได้หลายสิบช่อง คืน null เมื่อหาเจ้าของไม่เจอ</summary>
        VisualElement OwnerFace(RoomItemRuntime x, int unit, string cls)
        {
            var st = _state.world.students.Find(z => z != null && z.id == x.units[unit].studentId);
            if (st == null) return null;
            var face = Box(cls);
            face.pickingMode = PickingMode.Ignore;
            var chibi = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, st) };
            chibi.pickingMode = PickingMode.Ignore;
            chibi.AddToClassList("gm-avatar-chibi");
            face.Add(chibi);
            return face;
        }

        static string Word(RoomItemRuntime x, int condition) => Loc.Get(RoomItemSystem.WordKey(RoomItemSystem.DefOf(x), condition));
        static bool Warn(RoomItemRuntime x, int condition) => RoomItemSystem.NeedsCare(RoomItemSystem.DefOf(x), condition);

        /// <summary>ผลของชิ้นนี้กับผู้เล่น (docs/classroom-items.md ส่วนที่ 5) · null = ไม่มีผล · ของรายคนมีผลเฉพาะชิ้นของผู้เล่น</summary>
        (RoomEffectDef def, int level)? EffectFor(RoomItemRuntime x, int unit)
        {
            var e = RoomItemEffects.Of(x.id);
            if (e == null || !RoomItemEffects.Affects(_state, x, unit)) return null;
            int c = unit >= 0 ? x.units[unit].condition
                : e.MineOnly && RoomItemSystem.HasUnits(x) ? x.units[RoomItemEffects.MyUnit(_state, x)].condition : x.condition;
            return (e, RoomItemEffects.Level(RoomItemSystem.DefOf(x), c));
        }

        static string EffectText(RoomEffectDef e, int level)
        {
            if (level == 0) return RoomText("effect." + e.Kind + ".idle");
            int amount = level * e.PerLevel;
            string n = e.Kind == RoomEffectKind.ClassScore
                ? (amount / 10.0).ToString("0.0", CultureInfo.InvariantCulture) : amount.ToString();
            return RoomText("effect." + e.Kind + ".on", n);
        }

        int EffectRank(RoomItemRuntime x) => EffectFor(x, -1) is { } fx && fx.level > 0 ? 0 : 1;

        void AddRoomOverview(VisualElement box)
        {
            var inv = RoomItemSystem.EnsureOwn(_state);
            if (inv == null) return;
            var alerts = Box("ri-wrap");
            foreach (var x in inv.items.Where(x => Warn(x, x.condition)).OrderBy(EffectRank).ThenBy(x => x.condition).Take(3))
            {
                var chip = Box("ri-alert");
                chip.Add(Icon(LineIconKind.Info, "ri-info"));
                chip.Add(Text(ItemName(x) + " " + Word(x, x.condition), "ri-warning"));
                alerts.Add(chip);
            }
            if (alerts.childCount == 0) alerts.Add(Text(RoomText("ready"), "ri-good"));
            box.Add(alerts);
            box.Add(Text(RoomText("fund", inv.classFund), "pl-cond-box-lbl", "bold"));
            var open = Box("ri-button", "primary");
            open.Add(Text(RoomText("open", inv.items.Count + (inv.decor?.Count ?? 0)), "ri-label", "bold"));
            Tap(open, () => { _itemsTitle = null; SchoolRoomsSystem.Leave(_state); OpenRoomItems(inv); });
            box.Add(open);
        }

        /// <summary>ปุ่มย้อนกลับของเครื่องปิดทีละชั้น: การ์ดสิ่งของ → Grid รายคน → หน้าสิ่งของ</summary>
        public bool CloseRoomItems()
        {
            if (_itemCard != null)
            {
                CloseItemCard();
                return true;
            }
            if (_itemsBack != null)
            {
                var back = _itemsBack;
                _itemsBack = null;
                back();
                return true;
            }
            if (_itemsOverlay == null) return false;
            _itemsOverlay.RemoveFromHierarchy();
            _itemsOverlay = null;
            AfterItemsClosed();
            return true;
        }

        /// <summary>ปิดทุกชั้นของหน้าสิ่งของพร้อมกัน (ปุ่มปิด แตะนอกหน้า หรือปิดหน้าสถานที่)</summary>
        void CloseAllRoomItems()
        {
            WalkAwayFromTrace();
            _itemCard?.RemoveFromHierarchy();
            _itemCard = null;
            _itemsBack = null;
            bool had = _itemsOverlay != null;
            _itemsOverlay?.RemoveFromHierarchy();
            _itemsOverlay = null;
            if (had) AfterItemsClosed();
        }

        // ---------- หน้าสิ่งของ ----------

        void OpenRoomItems(RoomInventory inv)
        {
            _itemsBack = null;
            var scrim = _itemsOverlay = Box("gm-modal-scrim", "sheet");
            scrim.name = "gm-room-items";
            var sheet = Box("gm-person-sheet", "soc-page", "standalone", "pl-place-sheet");
            var head = Box("soc-page-head");
            var back = Box("gm-sheet-icon-btn", "back");
            back.Add(Icon(LineIconKind.ChevronLeft, "gm-sheet-icon"));
            Tap(back, () => CloseRoomItems());
            head.Add(back);
            var title = Box("soc-page-title");
            string mainTitle = _itemsTitle ?? PlaceText(inv, "title");
            var zones = CommonRoomZones.Of(inv.placeId);
            var titleText = Text(mainTitle, "soc-page-title-txt", "bold");
            title.Add(titleText);
            head.Add(title);
            var close = Box("gm-sheet-icon-btn");
            close.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(close, CloseAllRoomItems);
            scrim.RegisterCallback<ClickEvent>(e => { if (e.target == scrim) CloseAllRoomItems(); });
            head.Add(close);
            sheet.Add(head);
            var summary = Text("", "ri-summary", "bold");
            sheet.Add(summary);
            var zoneStrip = Box("ri-zone-strip");
            sheet.Add(zoneStrip);
            var filters = new ScrollView(ScrollViewMode.Horizontal);
            filters.horizontalScrollerVisibility = filters.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            filters.AddToClassList("gm-filter-bar");
            var pills = Box("gm-filter-row");
            filters.Add(pills);
            ScrollGestures.AttachHorizontal(filters);
            sheet.Add(filters);
            var body = VerticalScroll("soc-page-body");
            sheet.Add(body);
            scrim.Add(sheet);
            _overlayHost.Add(scrim);

            RoomLiveSystem.EnsureTraces(_state, inv);
            int filter = (RoomLiveSystem.ActiveTraces(_state).Count > 0 || inv.items.Any(x => Warn(x, x.condition))) ? -2 : -1;
            string drill = null;   // id ของของรายคนที่กำลังเปิดดูรายคน · null = Grid รวม

            void Render(bool reset = false)
            {
                RoomLiveSystem.EnsureTraces(_state, inv);
                int condition = RoomItemSystem.ComputeRoomCondition(_state);
                int liveCount = RoomLiveSystem.ActiveTraces(_state).Count;
                int budgetLeft = RoomInteractSystem.RemainingBudget(_state);
                var open = drill == null ? null : inv.items.Find(x => x.id == drill);
                if (drill != null && open == null) drill = null;
                bool inside = open != null;
                titleText.text = inside ? ItemName(open) : mainTitle;
                back.style.display = inside ? DisplayStyle.Flex : DisplayStyle.None;
                summary.style.display = filters.style.display = zoneStrip.style.display = inside ? DisplayStyle.None : DisplayStyle.Flex;
                summary.text = PlaceText(inv, "summary_v2", condition, liveCount, budgetLeft, RoomInteractSystem.MaxFor(_state), FundOf(inv));

                // แถบ 7 เสาหลักประจำโซน (แตะเพื่อกรองตรงโซนได้ทันที)
                zoneStrip.Clear();
                foreach (RoomSubZone z in zones)
                {
                    var capturedZone = z;
                    int zScore = RoomPillarSystem.ZoneScore(_state, z);
                    int zTier = RoomPillarSystem.ZoneTier(zScore);
                    string cls = zTier > 0 ? "good" : zTier == -2 ? "bad" : zTier < 0 ? "warn" : "ok";
                    var zp = Box("ri-zone-chip", cls);
                    zp.EnableInClassList("sel", filter == (int)z);
                    var zic = Icon(RoomPillarSystem.ZoneIcon(z), "ri-zone-ic");
                    zic.emphasized = true;
                    zp.Add(zic);
                    zp.Add(Text(zScore.ToString(), "ri-zone-num", "bold"));
                    Tap(zp, () => { filter = (int)capturedZone; Render(true); });
                    zoneStrip.Add(zp);
                }

                foreach (var pill in pills.Children())
                    pill.EnableInClassList("primary", (int)pill.userData == filter);
                var offset = body.scrollOffset;
                body.Clear();
                body.Add(BuildResourceBar(compact: true));

                var tiles = new List<VisualElement>();
                if (inside)
                {
                    for (int i = 0; i < open.units.Count; i++)
                    {
                        int unit = i;
                        int c = open.units[i].condition;
                        bool hasLive = RoomLiveSystem.TraceOn(_state, open.id, unit) != null;
                        tiles.Add(Tile(RoomItemSystem.DefOf(open), UnitName(open, unit), Word(open, c), c, Warn(open, c),
                            () => OpenItemCard(inv, open, unit, () => Render()), EffectFor(open, unit),
                            OwnerFace(open, unit, "ri-tile-face"), hasLive));
                    }
                }
                else
                {
                    var items = inv.items.AsEnumerable();
                    if (filter == -2)
                        items = items
                            .Where(x => RoomLiveSystem.HasActiveTrace(_state, x.id) || Warn(x, x.condition))
                            .OrderBy(x => RoomLiveSystem.HasActiveTrace(_state, x.id) ? 0 : 1)
                            .ThenBy(EffectRank).ThenBy(x => x.condition);
                    if (filter >= 0) items = items.Where(x => (int)RoomItemCatalog.Get(x.id).SubZone == filter);
                    // ของประจำห้องอยู่ต้นรายการ "ทั้งหมด" และโซนของใช้ร่วม
                    if ((filter == -1 || filter == (int)RoomSubZone.Shared) && inv.decor != null)
                    {
                        int roomIndex = RoomIndexOf(inv);
                        foreach (var d in inv.decor)
                            if (SchoolRoomsCatalog.DecorOf(d.id) != null) tiles.Add(DecorTile(roomIndex, d, () => Render()));
                    }
                    foreach (var x in items)
                    {
                        var item = x;
                        bool hasLive = RoomLiveSystem.HasActiveTrace(_state, x.id);
                        tiles.Add(Tile(RoomItemSystem.DefOf(x), ItemName(x), Word(x, x.condition), x.condition, Warn(x, x.condition),
                            RoomItemSystem.HasUnits(x)
                                ? () => EnterUnits(item.id)
                                : (Action)(() => OpenItemCard(inv, item, -1, () => Render())), EffectFor(x, -1), null, hasLive));
                        // ห้องพักครู: ของในเขตที่ยังไม่มีสิทธิ์มีกุญแจ เหตุผลอยู่ในการ์ดของชิ้นนั้น
                        if (inv.placeId == PlaceCatalog.PlaceTeachersRoom && StaffRoomSystem.ItemLock(_state, x.id) != null)
                        {
                            var tile = tiles[tiles.Count - 1];
                            tile.Q(className: "ri-tile-fx")?.RemoveFromHierarchy();
                            var mark = Icon(LineIconKind.Lock, "ri-tile-fx");
                            mark.pickingMode = PickingMode.Ignore;
                            tile.Add(mark);
                        }
                    }
                }
                if (tiles.Count == 0) body.Add(Text(RoomText("ready"), "ri-good", "ri-empty"));
                AddGrid(body, tiles);
                body.schedule.Execute(() => body.scrollOffset = reset ? UnityEngine.Vector2.zero : offset);
            }

            void EnterUnits(string id)
            {
                drill = id;
                _itemsBack = () =>
                {
                    drill = null;
                    Render(true);
                };
                Render(true);
            }

            void Filter(int value, string label)
            {
                var pill = Box("ri-button");
                pill.userData = value;
                pill.Add(Text(label, "ri-label", "bold"));
                Tap(pill, () =>
                {
                    filter = value;
                    Render(true);
                });
                pills.Add(pill);
            }
            Filter(-2, RoomText("urgent"));
            Filter(-1, RoomText("all", inv.items.Count + (inv.decor?.Count ?? 0)));
            foreach (RoomSubZone zone in zones)
                Filter((int)zone, RoomText("zone." + zone));
            Render();
        }

        /// <summary>วาง Grid แถวละ 3 ช่องเท่ากัน · แถวสุดท้ายที่ไม่เต็มเติมช่องว่างให้ช่องจริงกว้างเท่าแถวอื่น</summary>
        static void AddGrid(VisualElement parent, IList<VisualElement> tiles)
        {
            for (int i = 0; i < tiles.Count; i += 3)
            {
                var row = Box("ri-grid-row");
                for (int k = 0; k < 3; k++)
                    row.Add(i + k < tiles.Count ? tiles[i + k] : Box("ri-tile", "blank"));
                parent.Add(row);
            }
        }

        static string CondTierClass(RoomItemDef d, int condition)
            => condition < RoomItemEffects.BrokenBelow ? "bad"
            : RoomItemSystem.NeedsCare(d, condition) ? "warn"
            : condition >= 60 ? "good" : "mid";

        /// <summary>ช่องใน Grid · แสดงแถบสภาพขนาดย่อ ไอคอนผลหลัก และป้ายจุดสีเมื่อมี Live Trace เกิดขึ้น</summary>
        static VisualElement Tile(RoomItemDef d, string name, string word, int condition, bool warn, Action tap,
            (RoomEffectDef def, int level)? effect = null, VisualElement owner = null, bool hasLive = false)
        {
            var tile = Box("ri-tile");
            if (hasLive)
            {
                var live = Box("ri-tile-live");
                live.pickingMode = PickingMode.Ignore;
                var lic = Icon(LineIconKind.Star, "ri-tile-live-ic");
                lic.emphasized = true;
                live.Add(lic);
                tile.Add(live);
            }
            if (effect is { } fx)
            {
                var mark = Icon(fx.def.Icon, "ri-tile-fx");
                mark.EnableInClassList("on", fx.level > 0);
                mark.pickingMode = PickingMode.Ignore;
                tile.Add(mark);
            }
            var circle = Box("ri-tile-circle");
            var ic = Icon(d.Icon, "ri-tile-icon");
            ic.emphasized = true;
            circle.Add(ic);
            if (owner != null) circle.Add(owner);
            tile.Add(circle);
            tile.Add(Text(name, "ri-tile-name", "bold"));
            var w = Text(RoomText("cond.tile", word, condition), "ri-tile-word", "medium");
            w.EnableInClassList("warn", warn);
            tile.Add(w);
            var bar = Box("ri-tile-bar");
            var fill = Box("ri-tile-fill", CondTierClass(d, condition));
            fill.style.width = Length.Percent(Math.Max(0, Math.Min(100, condition)));
            bar.Add(fill);
            tile.Add(bar);
            Tap(tile, tap);
            return tile;
        }

        // ---------- การ์ดสิ่งของ ----------

        static string SkillName(int line) => RoomText("skill." + line);
        string DayAfter(int turns) => Loc.Get("game.day." + ((_state.clock.Turn + turns) % SchoolProfile.TurnsPerWeek));

        /// <summary>
        /// การ์ดสิ่งของหนึ่งชิ้น (หรือชิ้นย่อยของคนหนึ่งคน)
        /// รูปใหญ่ ชื่อ แถบสภาพพร้อมตัวเลข อาการเสียหายและผลกระทบ แล้วแท็บย่อย 2 แท็บ:
        /// แท็บหลัก (0) = โต้ตอบ (ใช้งาน สังคม การเรียน ทักษะ และทำอะไรเสี่ยงๆ) · แท็บรอง (1) = ซ่อม
        /// </summary>
        void OpenItemCard(RoomInventory inv, RoomItemRuntime x, int unit, Action rerender, int tab = 0)
        {
            var d = RoomItemSystem.DefOf(x);
            var t = RoomItemSystem.Target(x, unit);
            string name = unit >= 0 ? UnitName(x, unit) : ItemName(x);
            if (_itemCard == null)
            {
                _shownTrace = null;
                _walkAway = null;
                // เคยเห็นเหตุการณ์สดนี้แล้วออกไปโดยไม่เลือก (เช่นปิดเกมกลางคัน) = ระบบตัดสินใจให้ทันทีที่กลับเข้ามา
                var seen = RoomLiveSystem.TraceOn(_state, x.id, unit);
                if (seen != null && seen.seen && AutoResolveTrace(inv, x, unit, seen, name, rerender)) return;
            }
            _itemCard?.RemoveFromHierarchy();
            var causes = (t.causes ?? new List<RoomCauseRuntime>()).OrderByDescending(k => k.damage).ToList();

            var scrim = _itemCard = Box("gm-modal-scrim", "sheet");
            scrim.name = "gm-room-item-card";
            var sheet = Box("gm-person-sheet", "soc-page", "standalone", "ri-item-sheet");
            sheet.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            scrim.RegisterCallback<ClickEvent>(e => { if (e.target == scrim) CloseItemCard(); });
            var head = Box("soc-page-head");
            head.Add(Box("soc-page-title"));
            var close = Box("gm-sheet-icon-btn");
            close.Add(Icon(LineIconKind.Close, "gm-sheet-icon"));
            Tap(close, CloseItemCard);
            head.Add(close);
            sheet.Add(head);
            var body = VerticalScroll("ri-item-body");
            sheet.Add(body);

            var hero = Box("ri-hero");
            var circle = Box("ri-hero-circle");
            var ic = Icon(d.Icon, "ri-hero-icon");
            ic.emphasized = true;
            circle.Add(ic);
            if (unit >= 0 && OwnerFace(x, unit, "ri-hero-face") is { } face) circle.Add(face);
            hero.Add(circle);
            hero.Add(Text(name, "ri-hero-name", "bold"));

            // แถบสภาพ + ตัวเลข + คำบอกสภาพ
            string tierCls = CondTierClass(d, t.condition);
            var condWrap = Box("ri-cond-wrap");
            var condHead = Box("ri-cond-row");
            var word = Text(Word(x, t.condition), "ri-cond-word", "bold");
            word.AddToClassList(tierCls);
            condHead.Add(word);
            var num = Text(RoomText("cond.num", t.condition), "ri-cond-num", "bold");
            num.AddToClassList(tierCls);
            condHead.Add(num);
            condWrap.Add(condHead);
            var condBar = Box("ri-cond-bar");
            var condFill = Box("ri-cond-fill", tierCls);
            condFill.style.width = Length.Percent(Math.Max(0, Math.Min(100, t.condition)));
            condBar.Add(condFill);
            condWrap.Add(condBar);
            hero.Add(condWrap);
            body.Add(hero);

            // กล่องอาการเสียหาย ผลกระทบของเสาหลัก 7 โซน และงานซ่อมที่กำลังทำ
            var effect = EffectFor(x, unit);
            int zoneScore = RoomPillarSystem.ZoneScore(_state, d.SubZone);
            int zoneTier = RoomPillarSystem.ZoneTier(zoneScore);
            var notes = new List<string>();
            if (t.HasJob)
                notes.Add(t.jobHired ? RoomText("status.hired", DayAfter(t.jobTurnsLeft)) : RoomText("status.self", t.jobTurnsLeft));
            if (RoomItemSystem.CouncilEnabled && x.councilFlagged) notes.Add(RoomText("status.council"));
            {
                var box = Box("ri-note");
                if (causes.Count > 0)
                {
                    box.Add(Text(RoomText("dmg.head", causes.Count), "ri-dmg-head", "bold"));
                    foreach (var k in causes)
                    {
                        var row = Box("ri-dmg-row");
                        var dot = Icon(LineIconKind.Info, "ri-dmg-icon");
                        dot.EnableInClassList("warn", Warn(x, t.condition) || k.damage >= 15 || k.escalated);
                        row.Add(dot);
                        string label = Loc.Get(RoomDamageCatalog.CauseKey(k.id));
                        if (k.culpritId >= 0)
                        {
                            var culprit = _state.world.students.Find(z => z != null && z.id == k.culpritId);
                            if (culprit != null) label += " (" + RoomText("dmg.culprit", GameText.Nick(culprit)) + ")";
                        }
                        row.Add(Text(label, "ri-dmg-txt", "medium"));
                        if (k.patched) row.Add(Text(RoomText("dmg.patched"), "ri-dmg-tag", "bold"));
                        if (k.escalated) row.Add(Text(RoomText("dmg.escalated"), "ri-dmg-tag", "bad", "bold"));
                        box.Add(row);
                    }
                }
                box.Add(Text(RoomText("impact.head"), "ri-dmg-head", "bold"));
                var pillarRow = Box("ri-effect");
                pillarRow.EnableInClassList("on", zoneTier < 0);
                pillarRow.EnableInClassList("good", zoneTier > 0);
                pillarRow.Add(Icon(RoomPillarSystem.ZoneIcon(d.SubZone), "ri-effect-icon"));
                pillarRow.Add(Text(RoomText("pillar.line", RoomText("zone." + d.SubZone),
                    Loc.Get(RoomPillarSystem.ZoneEffectKey(d.SubZone, zoneTier))), "ri-effect-txt", zoneTier != 0 ? "bold" : "medium"));
                box.Add(pillarRow);

                if (effect is { } fx)
                {
                    var row = Box("ri-effect");
                    row.EnableInClassList("on", fx.level > 0);
                    row.Add(Icon(fx.def.Icon, "ri-effect-icon"));
                    row.Add(Text(EffectText(fx.def, fx.level), "ri-effect-txt", fx.level > 0 ? "bold" : "medium"));
                    box.Add(row);
                }
                if (causes.Count > 0)
                {
                    var useRow = Box("ri-effect");
                    bool severe = Warn(x, t.condition);
                    useRow.EnableInClassList("on", severe);
                    useRow.Add(Icon(LineIconKind.Wrench, "ri-effect-icon"));
                    string impactKey = RoomInteractSystem.UsabilityImpactKey(d, t.condition);
                    if (CommonRoomSystem.IsCommon(inv.placeId)) impactKey = impactKey.Replace("game.room.", "game.room.common.");
                    useRow.Add(Text(Loc.Get(impactKey), "ri-effect-txt", severe ? "bold" : "medium"));
                    box.Add(useRow);
                }
                foreach (var n in notes) box.Add(Text(n, "ri-note-txt"));
                body.Add(box);
            }

            // แถบแท็บย่อย 2 ส่วน: แท็บหลัก = โต้ตอบ (0) · แท็บรอง = ซ่อม (1)
            var tabs = Box("ri-tabs");
            void Tab(int index, string label)
            {
                var b = Box("ri-tab");
                b.EnableInClassList("on", index == tab);
                b.Add(Text(label, "ri-tab-label", index == tab ? "bold" : "medium"));
                Tap(b, () => { if (index != tab) OpenItemCard(inv, x, unit, rerender, index); });
                tabs.Add(b);
            }
            // ห้องคนอื่น: ไม่มีแท็บซ่อม (ซ่อมและใช้เงินกองกลางห้องนั้นไม่ได้)
            bool visiting = RoomItemSystem.Visiting(_state);
            Tab(0, RoomText("tab.interact"));
            bool common = CommonRoomSystem.IsCommon(inv.placeId);
            if (!visiting) Tab(1, causes.Count > 0 ? PlaceText(inv, "tab.fix_n", causes.Count) : PlaceText(inv, "tab.fix"));
            body.Add(tabs);

            if (tab == 0 || visiting) FillInteract(body, inv, x, unit, t, name, rerender);
            else if (common) FillCare(body, inv, x, name, rerender);
            else FillRepairs(body, inv, x, unit, t, name, rerender);

            scrim.Add(sheet);
            _overlayHost.Add(scrim);
        }

        /// <summary>แถวตัวเลือก: ชื่อตัวหนา บรรทัดรอง (ข้อความหรือแถบไอคอน) ลูกศรขวา = ทำทันที (#239)</summary>
        VisualElement Option(VisualElement parent, string label, string sub, string blockerText, Action run, VisualElement badges = null)
            => OptionRow(parent, label, sub, blockerText, run, _toast, badges);

        internal static VisualElement OptionRow(VisualElement parent, string label, string sub, string blockerText, Action run, Action<string> toast, VisualElement badges = null)
        {
            var row = Box("ri-opt");
            row.EnableInClassList("off", blockerText != null);
            var txt = Box("ri-opt-txt");
            txt.Add(Text(label, "ri-opt-label", "bold"));
            if (blockerText != null)
            {
                var s = Text(blockerText, "ri-opt-sub", "warn");
                txt.Add(s);
            }
            else if (badges != null)
            {
                txt.Add(badges);
            }
            else if (!string.IsNullOrEmpty(sub))
            {
                txt.Add(Text(sub, "ri-opt-sub"));
            }
            row.Add(txt);
            row.Add(Icon(LineIconKind.ChevronRight, "ri-opt-chev"));
            Tap(row, () =>
            {
                if (blockerText != null) { toast?.Invoke(blockerText); return; }
                run();
            });
            parent.Add(row);
            return row;
        }

        string WhyText(string key, RoomDamageCatalog.RepairDef r)
        {
            if (key == null) return null;
            if (key == "game.room.why.skill")
                return RoomText("why.skill", SkillName(r.Skill), r.MinSkill, RoomRepairSystem.Skills(_state)[r.Skill]);
            return Loc.Get(key);
        }

        static string Join(params string[] parts) => string.Join("  ", parts.Where(p => !string.IsNullOrEmpty(p)));

        string SelfCost(RoomDamageCatalog.RepairDef r, bool escalated, int effectiveSkill = -1)
        {
            string energy = r.EnergyPerTurn > 0
                ? (r.Turns > 1 ? RoomText("cost.energy_days", r.EnergyPerTurn, r.Turns) : RoomText("cost.energy", r.EnergyPerTurn))
                : "";
            int partsCost = RoomRepairSystem.Cost(r, RepairMode.Self, escalated);
            string parts = partsCost > 0 ? RoomText("cost.parts", partsCost) : "";
            int fail = RoomRepairSystem.FailChance(_state, r, effectiveSkill);
            string risky = fail > 0 ? RoomText("cost.fail_pct", fail) : "";
            return Join(energy, parts, risky);
        }

        void FillRepairs(VisualElement body, RoomInventory inv, RoomItemRuntime x, int unit, RoomCareRuntime t, string name, Action rerender)
        {
            body.Add(Text(RoomText("pay_note", inv.classFund), "ri-pay-note"));
            if (t.HasJob && t.jobHired)
                Option(body, RoomText("help"), RoomText("cost.energy", RoomRepairSystem.HelpEnergy),
                    WhyText(RoomRepairSystem.Blocker(_state, x.id, unit, null, RepairMode.Help), null),
                    () => RunRepair(inv, x, unit, null, RepairMode.Help, name, rerender));

            var causes = (t.causes ?? new List<RoomCauseRuntime>()).OrderByDescending(k => k.damage).ToList();
            foreach (var k in causes)
            {
                var r = RoomDamageCatalog.RepairFor(k.id);
                if (r == null) continue;
                var group = Box("ri-cause");
                string headTxt = Loc.Get(RoomDamageCatalog.CauseKey(k.id));
                if (k.escalated) headTxt += "  " + RoomText("dmg.escalated");
                else if (k.patched) headTxt += "  " + RoomText("dmg.patched");
                group.Add(Text(headTxt, "ri-cause-name", "bold"));
                string causeId = k.id;
                bool esc = k.escalated;

                // 1. ซ่อมประทังชั่วคราว (Patch — ทุกคนทำได้ เร็ว ถูก แต่เสื่อมเร็ว/อาจหลุด)
                if (!k.patched && k.damage >= 10)
                {
                    int pCost = RoomRepairSystem.Cost(r, RepairMode.Patch, esc);
                    string pSub = Join(RoomText("cost.energy", RoomRepairSystem.PatchEnergy),
                        pCost > 0 ? RoomText("cost.parts", pCost) : "", RoomText("patch.warn"));
                    Option(group, RoomText("repair.patch_now"), pSub,
                        WhyText(RoomRepairSystem.Blocker(_state, x.id, unit, causeId, RepairMode.Patch), r),
                        () => RunRepair(inv, x, unit, causeId, RepairMode.Patch, name, rerender));
                }

                if (!r.SelfRepairable)
                    Option(group, RoomText("repair." + r.Id), null, Loc.Get("game.room.why.council"), () => { });
                else
                {
                    // 2. ซ่อมถาวรด้วยตัวเอง
                    Option(group, RoomText("repair." + r.Id), SelfCost(r, esc),
                        WhyText(RoomRepairSystem.Blocker(_state, x.id, unit, causeId, RepairMode.Self), r),
                        () => RunRepair(inv, x, unit, causeId, RepairMode.Self, name, rerender));

                    // 3. ชวนเพื่อนสายช่างช่วยซ่อม (งานช่างที่มีทักษะ)
                    if (r.Skill >= 0)
                    {
                        var (helper, helperSkill) = RoomRepairSystem.FindCoRepairHelper(_state, r);
                        string coLabel = helper != null
                            ? RoomText("repair.co_with", GameText.Nick(helper))
                            : RoomText("repair.co_none");
                        int eff = Math.Max(RoomRepairSystem.Skills(_state)[r.Skill], helperSkill);
                        string coSub = Join(SelfCost(r, esc, eff), RoomText("repair.co_favor"));
                        WithFace(Option(group, coLabel, coSub,
                            WhyText(RoomRepairSystem.Blocker(_state, x.id, unit, causeId, RepairMode.CoRepair), r),
                            () => RunRepair(inv, x, unit, causeId, RepairMode.CoRepair, name, rerender)), helper);
                    }

                    // 4. จ้างภารโรง (ใช้เงินห้อง) + ตัวเลือกควักเงินตัวเองจ่ายเพื่อได้ชื่อเสียง/ความประพฤติ
                    if (r.Hireable)
                    {
                        int hCost = RoomRepairSystem.Cost(r, RepairMode.Hire, esc);
                        Option(group, RoomText("hire"), RoomText("cost.hire", hCost, r.Turns),
                            WhyText(RoomRepairSystem.Blocker(_state, x.id, unit, causeId, RepairMode.Hire, paySelf: false), r),
                            () => RunRepair(inv, x, unit, causeId, RepairMode.Hire, name, rerender, paySelf: false));
                        if (inv.classFund > 0 && hCost > 0)
                        {
                            Option(group, RoomText("hire.self_pay"), Join(RoomText("cost.hire_self", hCost, r.Turns), RoomText("hire.self_perk")),
                                WhyText(RoomRepairSystem.Blocker(_state, x.id, unit, causeId, RepairMode.Hire, paySelf: true), r),
                                () => RunRepair(inv, x, unit, causeId, RepairMode.Hire, name, rerender, paySelf: true));
                        }
                    }
                }
                body.Add(group);
            }
            if (causes.Count == 0) body.Add(Text(RoomText("nothing"), "ri-good", "ri-empty"));
        }

        static VisualElement CostBadge(LineIconKind icon, string value, string tone)
        {
            var chip = Box("ri-chip", tone);
            var ic = Icon(icon, "ri-chip-icon");
            ic.emphasized = true;
            chip.Add(ic);
            chip.Add(Text(value, "ri-chip-txt", "bold"));
            return chip;
        }

        static VisualElement FxBadge(LineIconKind icon, string tone)
        {
            var chip = Box("ri-fx-chip", tone);
            var ic = Icon(icon, "ri-fx-icon");
            ic.emphasized = true;
            chip.Add(ic);
            return chip;
        }

        static VisualElement InteractBadges(RoomDamageCatalog.InteractDef d)
        {
            var row = Box("ri-chip-row");
            if (d.Energy > 0) row.Add(CostBadge(LineIconKind.Bolt, "-" + d.Energy, "energy"));
            if (d.Money > 0) row.Add(CostBadge(LineIconKind.Coin, "-฿" + d.Money, "money"));
            if (d.Energy <= 0 && d.Money <= 0) row.Add(CostBadge(LineIconKind.Bolt, "0", "free"));

            var seen = new HashSet<LineIconKind>();
            int added = 0;
            void AddFx(LineIconKind icon, string tone)
            {
                if (added >= 4 || !seen.Add(icon)) return;
                row.Add(FxBadge(icon, tone));
                added++;
            }

            if (d.Study > 0 || d.Mastery > 0 || d.StudyEnergy > 0) AddFx(LineIconKind.Book, "sea");
            if (d.MateClose > 0 || d.MateTrust > 0 || d.MateRespect > 0) AddFx(LineIconKind.Users, "mint");
            if (d.TeacherRel > 0 || d.RepTeacher > 0) AddFx(LineIconKind.GraduationCap, "sea");
            if (d.Skills[0] > 0) AddFx(LineIconKind.Mic, "ink");
            if (d.Skills[1] > 0) AddFx(LineIconKind.Flag, "ink");
            if (d.Skills[2] > 0) AddFx(LineIconKind.Trophy, "leaf");
            if (d.Skills[3] > 0) AddFx(LineIconKind.Palette, "ink");
            if (d.Skills[4] > 0) AddFx(LineIconKind.Dice, "warn");
            if (d.Craft.Any(v => v > 0)) AddFx(LineIconKind.Wrench, "ink");
            if (d.Care > 0) AddFx(LineIconKind.Check, "mint");
            if (d.FundGain > 0 || d.MoneyGain > 0) AddFx(LineIconKind.Coin, "money");
            if (d.Health > 0) AddFx(LineIconKind.Heart, "leaf");
            if (d.Fatigue < 0) AddFx(LineIconKind.Moon, "sea");
            if (d.Conduct > 0) AddFx(LineIconKind.Shield, "mint");
            if (d.Happiness > 0) AddFx(LineIconKind.Smile, "lime");
            if (d.Popularity > 0 || d.RepClass > 0) AddFx(LineIconKind.Star, "money");
            if (d.MateHate > 0 || d.Suspicion > 0) AddFx(LineIconKind.HeartWarn, "warn");
            if (RoomInteractSystem.HasSkillCheck(d)) AddFx(LineIconKind.Dice, "ink");
            return row;
        }

        static VisualElement SpecialBadges(RoomAction sp)
        {
            var row = Box("ri-chip-row");
            if (sp == RoomAction.Donate)
            {
                row.Add(CostBadge(LineIconKind.Coin, "-฿" + RoomItemSystem.DonateAmount, "money"));
                row.Add(FxBadge(LineIconKind.Coin, "money"));
                row.Add(FxBadge(LineIconKind.Shield, "mint"));
                row.Add(FxBadge(LineIconKind.Star, "money"));
            }
            else
            {
                int e = RoomItemSystem.EnergyCost(sp);
                row.Add(CostBadge(LineIconKind.Bolt, e > 0 ? "-" + e : "0", e > 0 ? "energy" : "free"));
                if (sp == RoomAction.Recycle)
                {
                    row.Add(FxBadge(LineIconKind.Coin, "money"));
                    row.Add(FxBadge(LineIconKind.Check, "mint"));
                }
                else row.Add(FxBadge(LineIconKind.Wrench, "mint"));
            }
            return row;
        }

        static VisualElement TraceChoiceBadges(TraceChoiceDef c)
        {
            var row = Box("ri-chip-row");
            if (c.Energy > 0) row.Add(CostBadge(LineIconKind.Bolt, "-" + c.Energy, "energy"));
            if (c.Money > 0) row.Add(CostBadge(LineIconKind.Coin, "-฿" + c.Money, "money"));
            if (c.Energy <= 0 && c.Money <= 0) row.Add(CostBadge(LineIconKind.Bolt, "0", "free"));
            if (c.HasCheck) row.Add(FxBadge(LineIconKind.Dice, "warn"));
            return row;
        }

        void FillInteract(VisualElement body, RoomInventory inv, RoomItemRuntime x, int unit, RoomCareRuntime t, string name, Action rerender)
        {
            // 1. ถ้ามี Live Trace / เหตุการณ์สดบนสิ่งของนี้ แสดงบนสุดก่อนเลย! (ไม่หักโควต้าปกติ)
            var trace = RoomLiveSystem.TraceOn(_state, x.id, unit);
            if (trace != null)
            {
                var actor = _state.world.students.Find(z => z != null && z.id == trace.actorId);
                var rival = trace.rivalId >= 0 ? _state.world.students.Find(z => z != null && z.id == trace.rivalId) : null;
                TraceNicks(trace, out string aNick, out string rNick);
                trace.seen = true;
                _shownTrace = trace;
                _walkAway = () => AutoResolveTrace(inv, x, unit, trace, name, rerender);

                var card = Box("ri-trace-card");
                var top = Box("ri-trace-top");
                if (actor != null)
                {
                    var face = Box("ri-trace-face");
                    var ch = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(_state, actor) };
                    ch.pickingMode = PickingMode.Ignore;
                    ch.AddToClassList("gm-avatar-chibi");
                    face.Add(ch);
                    top.Add(face);
                }
                var copy = Box("ri-trace-copy");
                copy.Add(Text(RoomText("trace.badge"), "ri-trace-badge", "bold"));
                copy.Add(Text(RoomText("trace." + trace.id + ".body", aNick, rNick, name), "ri-trace-body", "medium"));
                top.Add(copy);
                card.Add(top);

                foreach (var chDef in RoomLiveSystem.ChoicesFor(trace))
                {
                    var captured = chDef;
                    string why = RoomLiveSystem.Blocker(_state, trace, captured.Index);
                    Option(card, TraceLabel(inv, captured, aNick, rNick), null, why != null ? Loc.Get(why) : null,
                        () => RunTrace(inv, x, unit, trace, captured.Index, name, aNick, rNick, rerender),
                        TraceChoiceBadges(captured));
                }
                body.Add(card);
            }

            // 2. กิจกรรมโต้ตอบปกติ (มีโควต้า 3 ครั้ง/เทิร์น)
            string locked = inv.placeId == PlaceCatalog.PlaceTeachersRoom ? StaffRoomSystem.ItemLock(_state, x.id) : null;
            if (locked != null) body.Add(Text(Loc.Get(locked), "lib-note", "warn", "medium"));
            var interactions = RoomInteractSystem.InteractionsFor(_state, x, unit);
            if (locked != null) interactions = interactions.GetRange(0, 0);
            var special = unit < 0 ? RoomItemSystem.SpecialAction(x) : null;
            if (locked == null) body.Add(Text(RoomText("sec.interact_use"), "ri-sec-head", "bold"));

            if (special is { } sp)
            {
                string why = RoomItemSystem.Blocker(_state, sp, x.id);
                Option(body, RoomText((sp == RoomAction.Patch ? "patch." : "act.") + x.id), null, why != null ? Loc.Get(why) : null,
                    () => RunSpecial(inv, x, sp, name, rerender), SpecialBadges(sp));
            }

            foreach (var def in interactions)
            {
                var captured = def;
                string why = RoomInteractSystem.Blocker(_state, x.id, unit, captured.Id);
                Option(body, Loc.Get(RoomDamageCatalog.InteractKey(captured)), null, why != null ? Loc.Get(why) : null,
                    () => RunInteract(inv, x, unit, captured, name, rerender), InteractBadges(captured));
            }

            var risky = RoomDamageCatalog.RiskyOf(x.id).ToList();
            bool riskyAllowed = unit < 0 || x.units[unit].studentId == _state.player.studentId;
            if (risky.Count > 0 && riskyAllowed)
            {
                body.Add(Text(RoomText("sec.risky"), "ri-sec-head", "warn", "bold"));
                foreach (var k in risky)
                {
                    string id = k.Id;
                    string why = RoomRiskSystem.Blocker(_state, x.id, unit, id);
                    var row = Option(body, RoomText("risky." + id), null, why != null ? Loc.Get(why) : null,
                        () => RunRisky(inv, x, unit, id, name, rerender));
                    row.AddToClassList("risky");
                }
            }
        }

        /// <summary>ผู้เล่นปิดแผ่นสิ่งของเอง (ปุ่มปิด แตะนอกแผ่น ปุ่มย้อนกลับ) · ถ้ามีเหตุการณ์สดที่เห็นแล้วแต่ยังไม่เลือก ระบบเลือกให้</summary>
        void CloseItemCard()
        {
            if (WalkAwayFromTrace()) return;
            DropItemCard();
        }

        /// <summary>ปิดแผ่นจากในระบบหลังทำอย่างอื่นสำเร็จ (ไม่นับว่าเดินหนีเหตุการณ์สด) · เหตุการณ์ที่ยังไม่เลือกจะกลับมาให้เลือกได้อีก</summary>
        void DropItemCard()
        {
            if (_shownTrace != null && !_shownTrace.resolved) _shownTrace.seen = false;
            _shownTrace = null;
            _walkAway = null;
            _itemCard?.RemoveFromHierarchy();
            _itemCard = null;
        }

        bool WalkAwayFromTrace()
        {
            var go = _walkAway;
            var trace = _shownTrace;
            _walkAway = null;
            _shownTrace = null;
            if (go == null || trace == null || trace.resolved) return false;
            return go();
        }

        /// <summary>แจ้งครู: ห้องเรียนคือครูประจำชั้น ห้องส่วนกลางคือครูผู้ดูแลห้อง</summary>
        static string TraceLabel(RoomInventory inv, TraceChoiceDef c, string aNick, string rNick)
            => c.LabelKey == "trace.culprit_vandal.c1" ? PlaceText(inv, c.LabelKey) : RoomText(c.LabelKey, aNick, rNick);

        void TraceNicks(RoomLiveTrace trace, out string aNick, out string rNick)
        {
            var actor = _state.world.students.Find(z => z != null && z.id == trace.actorId);
            var rival = trace.rivalId >= 0 ? _state.world.students.Find(z => z != null && z.id == trace.rivalId) : null;
            aNick = actor != null ? GameText.Nick(actor) : RoomText("tag.mate");
            rNick = rival != null ? GameText.Nick(rival) : RoomText("tag.mate");
        }

        /// <summary>
        /// ระบบตัดสินใจแทนผู้เล่นที่เห็นเหตุการณ์สดแล้วออกไปโดยไม่เลือก: สุ่มจากข้อที่จ่ายไหว แล้วขึ้นการ์ดผลลัพธ์ทันที
        /// ไม่มีข้อที่ทำได้ = เหตุการณ์ผ่านไปเฉยๆ · คืน true เมื่อระบบเลือกและแสดงผลแล้ว
        /// </summary>
        bool AutoResolveTrace(RoomInventory inv, RoomItemRuntime x, int unit, RoomLiveTrace trace, string name, Action rerender)
        {
            if (trace == null || trace.resolved || !RoomLiveSystem.ActiveTraces(_state).Contains(trace)) return false;
            int choice = RoomLiveSystem.AutoChoice(_state, trace);
            TraceNicks(trace, out string aNick, out string rNick);
            if (choice < 0)
            {
                trace.resolved = true;
                AfterAction(rerender);
                return true;
            }
            var def = RoomLiveSystem.ChoicesFor(trace).First(c => c.Index == choice);
            string picked = RoomText("trace.auto", TraceLabel(inv, def, aNick, rNick));
            return RunTrace(inv, x, unit, trace, choice, name, aNick, rNick, rerender, picked);
        }

        // ---------- ผลของการกระทำ ----------

        sealed class Snapshot
        {
            public int Energy, Money, Conduct, Happy, Pop, Fatigue, Fund, Condition;
            public int[] Craft;
            public (RoomEffectDef def, int level)? Effect;
        }

        Snapshot Take(RoomInventory inv, RoomItemRuntime x, int unit)
        {
            var p = _state.player;
            return new Snapshot
            {
                Energy = p.energy, Money = p.money, Conduct = p.conduct, Happy = p.happiness, Pop = p.recognition,
                Fatigue = p.fatigue, Fund = FundOf(inv), Condition = RoomItemSystem.Target(x, unit).condition,
                Craft = (int[])RoomRepairSystem.Skills(_state).Clone(), Effect = EffectFor(x, unit),
            };
        }

        /// <summary>ช่องค่าที่เปลี่ยน แสดงเฉพาะค่าที่ไม่ใช่ 0 · ผลเสียของของหลักที่หายขึ้นก่อน (#240 กับกติกาการ์ดผลลัพธ์)</summary>
        List<VisualElement> Deltas(Snapshot b, RoomInventory inv, RoomItemRuntime x, int unit, InteractOutcome io = null)
        {
            var p = _state.player;
            var t = RoomItemSystem.Target(x, unit);
            var tiles = new List<VisualElement>();
            var after = EffectFor(x, unit);
            if (b.Effect is { } fb && after is { } fa && fa.level != fb.level)
                tiles.Add(SocialModals.StatTile(fb.def.Icon, RoomText("effect." + fb.def.Kind + ".name"),
                    fa.level < fb.level ? RoomText(fa.level == 0 ? "fx.cleared" : "fx.eased") : EffectText(fa.def, fa.level), fa.level < fb.level));
            if (t.condition != b.Condition)
            {
                int diff = t.condition - b.Condition;
                tiles.Add(SocialModals.StatTile(LineIconKind.Wrench, RoomText("fx.condition"),
                    (diff > 0 ? "+" : "-") + Math.Abs(diff) + " (" + t.condition + "/100)", diff > 0));
            }
            void Delta(LineIconKind icon, string label, int delta, string prefix = "", bool lowerIsGood = false)
            {
                if (delta == 0) return;
                tiles.Add(SocialModals.StatTile(icon, label, (delta > 0 ? "+" : "-") + prefix + Math.Abs(delta), lowerIsGood ? delta < 0 : delta > 0));
            }
            if (io != null)
            {
                if (io.Mate != null)
                {
                    string mName = GameText.Nick(io.Mate);
                    Delta(LineIconKind.Heart, RoomText("fx.mate_close", mName), io.MateCloseDelta);
                    Delta(LineIconKind.Shield, RoomText("fx.mate_trust", mName), io.MateTrustDelta);
                    Delta(LineIconKind.Star, RoomText("fx.mate_resp", mName), io.MateRespectDelta);
                    Delta(LineIconKind.HeartWarn, RoomText("fx.mate_hate", mName), io.MateHateDelta, lowerIsGood: true);
                }
                if (io.Teacher != null && io.TeacherRelDelta != 0)
                    Delta(LineIconKind.Users, RoomText("fx.teacher_rel", GameText.TeacherName(io.Teacher)), io.TeacherRelDelta);
                if (io.MasteryDelta != 0 && io.MasterySubject >= 0 && io.MasterySubject < GameCatalog.Subjects.Length)
                    Delta(LineIconKind.Book, RoomText("fx.mastery", Loc.Get("game.subject." + GameCatalog.Subjects[io.MasterySubject])), io.MasteryDelta);
                Delta(LineIconKind.Book, Loc.Get("game.stat.study"), io.StudyDelta);
                Delta(LineIconKind.Bolt, RoomText("fx.study_energy"), io.StudyEnergyDelta);
                Delta(LineIconKind.Heart, Loc.Get("game.stat.health"), io.HealthDelta);
                for (int i = 0; i < io.SkillDeltas.Length && i < GameCatalog.Skills.Length; i++)
                    Delta(LineIconKind.Star, RoomText("gskill." + i), io.SkillDeltas[i]);
                Delta(LineIconKind.Users, RoomText("fx.rep_teacher"), io.RepTeacherDelta);
                Delta(LineIconKind.Users, RoomText("fx.rep_class"), io.RepClassDelta);
                Delta(LineIconKind.Info, RoomText("fx.suspicion"), io.SuspicionDelta, lowerIsGood: true);
            }
            var craft = RoomRepairSystem.Skills(_state);
            for (int i = 0; i < craft.Length; i++)
                Delta(LineIconKind.Wrench, RoomText("skill." + i), craft[i] - b.Craft[i]);
            Delta(LineIconKind.Coin, PlaceText(inv, "fx.fund"), FundOf(inv) - b.Fund, "฿");
            Delta(LineIconKind.Coin, Loc.Get("game.stat.money"), p.money - b.Money, "฿");
            Delta(LineIconKind.Bolt, Loc.Get("game.stat.energy"), p.energy - b.Energy);
            Delta(LineIconKind.Shield, Loc.Get("game.stat.conduct"), p.conduct - b.Conduct);
            Delta(LineIconKind.Smile, Loc.Get("game.stat.happiness"), p.happiness - b.Happy);
            Delta(LineIconKind.Star, Loc.Get("game.stat.popularity"), p.recognition - b.Pop);
            Delta(LineIconKind.Moon, RoomText("effect.Fatigue.name"), p.fatigue - b.Fatigue, lowerIsGood: true);
            return tiles;
        }

        void ShowResult(string title, string headline, List<VisualElement> tiles, Action onContinue = null, Student who = null, string note = null,
            int tone = 0, bool irritated = false)
        {
            // เรื่องที่ทำให้ไม่พอใจตรง ๆ แสดงหน้าหงุดหงิด (คนใจร้อนโกรธ) ไม่ใช่หน้าเศร้า
            ClassAndClan.Creation.ChibiEmotion? face = who == null || !irritated ? null
                : who.traits != null && Array.IndexOf(who.traits, "hot_headed") >= 0 ? ClassAndClan.Creation.ChibiEmotion.Angry
                : ClassAndClan.Creation.ChibiEmotion.Annoyed;
            SocialModals.OpenResultCard(_overlayHost, _state, title, null, who, body =>
            {
                if (!string.IsNullOrEmpty(note)) body.Add(Text(note, "soc-fx-note", "medium"));
                body.Add(Text(headline, "soc-fx-headline", "bold"));
                if (tiles != null && tiles.Count > 0) body.Add(SocialModals.StatGrid(tiles));
            }, onContinue, tone: irritated ? -1 : tone, face: face);
        }

        void AfterAction(Action rerender)
        {
            DropItemCard();
            _onStateChanged?.Invoke();
            Refresh();
            rerender?.Invoke();
        }

        void RunRepair(RoomInventory inv, RoomItemRuntime x, int unit, string causeId, RepairMode mode, string name, Action rerender, bool paySelf = false)
        {
            var before = Take(inv, x, unit);
            var t = RoomItemSystem.Target(x, unit);
            var o = RoomRepairSystem.TryRepair(_state, x.id, unit, causeId, mode, paySelf);
            if (!o.Ok)
            {
                _toast?.Invoke(Loc.Get(RoomRepairSystem.Blocker(_state, x.id, unit, causeId, mode, paySelf) ?? "game.room.why.none"));
                return;
            }
            AfterAction(rerender);
            string headline = mode == RepairMode.Help ? RoomText("res.help", name)
                : mode == RepairMode.Patch ? RoomText("res.patched", name)
                : mode == RepairMode.Hire ? RoomText(paySelf ? "res.hired_self" : "res.hired", name, DayAfter(t.jobTurnsLeft))
                : mode == RepairMode.CoRepair && o.Helper != null
                    ? RoomText(o.Started ? "res.co_started" : o.Failed ? "res.failed" : "res.co_fixed", name, GameText.Nick(o.Helper), t.jobTurnsLeft)
                : o.Started ? RoomText("res.started", name, t.jobTurnsLeft)
                : o.Failed ? RoomText("res.failed", name)
                : RoomText("res.fixed", name);
            var tiles = Deltas(before, inv, x, unit);
            if (o.Helper != null)
            {
                string hName = GameText.Nick(o.Helper);
                if (o.HelperCloseDelta != 0) tiles.Insert(0, SocialModals.StatTile(LineIconKind.Heart, RoomText("fx.mate_close", hName), "+" + o.HelperCloseDelta, true));
                if (o.HelperTrustDelta != 0) tiles.Insert(0, SocialModals.StatTile(LineIconKind.Shield, RoomText("fx.mate_trust", hName), "+" + o.HelperTrustDelta, true));
            }
            SfxPlayer.Play(o.Failed ? SfxId.None : SfxId.Positive);
            ShowResult(name, headline, tiles, null, o.Helper, tone: o.Failed ? -1 : 1);
        }

        bool RunTrace(RoomInventory inv, RoomItemRuntime x, int unit, RoomLiveTrace trace, int choice, string name, string aNick, string rNick, Action rerender, string autoNote = null)
        {
            var before = Take(inv, x, unit);
            var o = RoomLiveSystem.TryResolve(_state, trace, choice);
            if (!o.Ok)
            {
                _toast?.Invoke(Loc.Get(RoomLiveSystem.Blocker(_state, trace, choice) ?? "game.room.why.none"));
                return false;
            }
            AfterAction(rerender);
            var tiles = Deltas(before, inv, x, unit);
            void AddD(LineIconKind ic, string lbl, int d, bool lowerGood = false)
            {
                if (d == 0) return;
                tiles.Add(SocialModals.StatTile(ic, lbl, (d > 0 ? "+" : "-") + Math.Abs(d), lowerGood ? d < 0 : d > 0));
            }
            if (o.Actor != null)
            {
                string an = GameText.Nick(o.Actor);
                AddD(LineIconKind.Heart, RoomText("fx.mate_close", an), o.ActorClose);
                AddD(LineIconKind.Shield, RoomText("fx.mate_trust", an), o.ActorTrust);
                AddD(LineIconKind.Star, RoomText("fx.mate_resp", an), o.ActorRespect);
                AddD(LineIconKind.HeartWarn, RoomText("fx.mate_hate", an), o.ActorHate, lowerGood: true);
            }
            if (o.Rival != null)
            {
                string rn = GameText.Nick(o.Rival);
                AddD(LineIconKind.Heart, RoomText("fx.mate_close", rn), o.RivalClose);
                AddD(LineIconKind.HeartWarn, RoomText("fx.mate_hate", rn), o.RivalHate, lowerGood: true);
            }
            if (o.MasteryDelta != 0 && o.MasterySubject >= 0 && o.MasterySubject < GameCatalog.Subjects.Length)
                AddD(LineIconKind.Book, RoomText("fx.mastery", Loc.Get("game.subject." + GameCatalog.Subjects[o.MasterySubject])), o.MasteryDelta);
            AddD(LineIconKind.Book, Loc.Get("game.stat.study"), o.StudyDelta);
            AddD(LineIconKind.Bolt, RoomText("fx.study_energy"), o.StudyEnergyDelta);
            if (o.SkillIdx >= 0 && o.SkillDelta != 0) AddD(LineIconKind.Star, RoomText("gskill." + o.SkillIdx), o.SkillDelta);
            AddD(LineIconKind.Users, RoomText("fx.rep_teacher"), o.RepTeacher);
            AddD(LineIconKind.Users, RoomText("fx.rep_class"), o.RepClass);
            AddD(LineIconKind.Info, RoomText("fx.suspicion"), o.Suspicion, lowerGood: true);

            string headline = RoomText(o.HeadlineKey, aNick, rNick, name);
            SfxPlayer.Play(o.ActorHate > 0 || o.Suspicion > 0 ? SfxId.None : SfxId.Positive);
            ShowResult(name, headline, tiles, null, o.Actor, autoNote,
                o.ActorClose + o.ActorTrust + o.ActorRespect - o.ActorHate, o.ActorHate > 0);
            return true;
        }

        void RunSpecial(RoomInventory inv, RoomItemRuntime x, RoomAction action, string name, Action rerender)
        {
            var before = Take(inv, x, -1);
            if (!RoomItemSystem.TryAct(_state, action, x.id))
            {
                _toast?.Invoke(Loc.Get(RoomItemSystem.Blocker(_state, action, x.id) ?? "game.room.why.none"));
                return;
            }
            AfterAction(rerender);
            string headline = action == RoomAction.Recycle ? RoomText("res.Recycle", inv.classFund - before.Fund)
                : action == RoomAction.Donate ? RoomText("res.Donate", RoomItemSystem.DonateAmount)
                : RoomText("res." + action, name);
            SfxPlayer.Play(SfxId.Positive);
            ShowResult(name, headline, Deltas(before, inv, x, -1));
        }

        void RunInteract(RoomInventory inv, RoomItemRuntime x, int unit, RoomDamageCatalog.InteractDef def, string name, Action rerender, Student with = null)
        {
            var before = Take(inv, x, unit);
            var o = RoomInteractSystem.TryInteract(_state, x.id, unit, def.Id, with);
            if (!o.Ok)
            {
                _toast?.Invoke(Loc.Get(RoomInteractSystem.Blocker(_state, x.id, unit, def.Id, with) ?? "game.room.why.none"));
                return;
            }
            AfterAction(rerender);
            string partner = o.Mate != null ? GameText.Nick(o.Mate)
                : o.Teacher != null ? GameText.TeacherName(o.Teacher)
                : o.Tone == "teacher" ? RoomText("tag.teacher") : RoomText("tag.mate");
            string headline = o.Tone == "care" ? PlaceText(inv, "int_res.care", name) : RoomText("int_res." + o.Tone, name, partner);
            if (o.UsedCheck && o.CheckGrade > 0) headline += " " + RoomText("int_res.great");
            else if (o.UsedCheck && o.CheckGrade < 0) headline += " " + RoomText("int_res.slip");
            if (o.Diminished) headline += " " + RoomText("int_res.diminished");
            SfxPlayer.Play(o.MateHateDelta > 0 ? SfxId.None : SfxId.Positive);
            ShowResult(Loc.Get(RoomDamageCatalog.InteractKey(def)), headline, Deltas(before, inv, x, unit, o), ShowLibraryNotice, o.Mate,
                tone: o.MateCloseDelta + o.MateTrustDelta + o.MateRespectDelta - o.MateHateDelta, irritated: o.MateHateDelta > 0);
        }

        void RunRisky(RoomInventory inv, RoomItemRuntime x, int unit, string riskyId, string name, Action rerender)
        {
            var before = Take(inv, x, unit);
            var o = RoomRiskSystem.TryRisky(_state, x.id, unit, riskyId);
            if (!o.Ok)
            {
                _toast?.Invoke(Loc.Get(RoomRiskSystem.Blocker(_state, x.id, unit, riskyId) ?? "game.room.why.none"));
                return;
            }
            AfterAction(rerender);
            string headline = o.Damaged ? RoomText("res.risky_broke", Loc.Get(RoomDamageCatalog.CauseKey(o.CauseId))) : RoomText("res.risky_safe");
            if (o.CaughtBy != null) headline = Loc.Format(o.Paid > 0 ? "game.staff.res.caught_paid" : "game.staff.res.caught", GameText.TeacherName(o.CaughtBy));
            var who = o.ConfrontId >= 0 ? _state.world.students.Find(s => s != null && s.id == o.ConfrontId) : null;
            SfxPlayer.Play(o.Damaged || o.CaughtBy != null ? SfxId.None : SfxId.Positive);
            var tiles = Deltas(before, inv, x, unit);
            if (o.SuspicionDelta > 0) tiles.Add(SocialModals.StatTile(LineIconKind.Info, RoomText("fx.suspicion"), "+" + o.SuspicionDelta, false));
            ShowResult(RoomText("risky." + riskyId), headline, tiles,
                who != null ? () => OpenWitnessCard(inv, who, name) : ShowLibraryNotice);
        }

        /// <summary>
        /// เพื่อนที่เห็นมาบอกตรงๆ (docs/classroom-items-damage-plan.md ส่วนที่ 5)
        /// ขอร้อง · ติดสินบน · ปล่อยไป (ปุ่มไปต่อของการ์ด) · ผลของการปล่อยไปไม่บอก เพราะถ้าฟ้อง ครูจะสืบเงียบ
        /// </summary>
        void OpenWitnessCard(RoomInventory inv, Student who, string itemName)
        {
            VisualElement card = null;
            string nick = GameText.Nick(who);
            int price = RoomRiskSystem.BribePrice(inv);
            void Choose(WitnessChoice choice)
            {
                string why = RoomRiskSystem.WitnessBlocker(_state, choice);
                if (why != null) { _toast?.Invoke(Loc.Get(why)); return; }
                card?.RemoveFromHierarchy();
                int money = _state.player.money;
                bool kept = RoomRiskSystem.ResolveWitness(_state, choice);
                _onStateChanged?.Invoke();
                Refresh();
                if (choice == WitnessChoice.LetGo) { ShowLibraryNotice(); return; }
                var tiles = new List<VisualElement>();
                if (_state.player.money != money)
                    tiles.Add(SocialModals.StatTile(LineIconKind.Coin, Loc.Get("game.stat.money"), "-฿" + (money - _state.player.money), false));
                string key = choice == WitnessChoice.Plead ? (kept ? "witness.plead_ok" : "witness.plead_fail")
                    : kept ? "witness.bribe_ok" : "witness.bribe_fail";
                ShowResult(nick, RoomText(key, nick), tiles, ShowLibraryNotice, who, tone: kept ? 1 : -1);
            }
            card = SocialModals.OpenResultCard(_overlayHost, _state, nick, null, who, body =>
            {
                body.Add(Text(RoomText("witness.body", nick, itemName), "soc-fx-headline", "bold"));
                Option(body, RoomText("witness.plead"), null, null, () => Choose(WitnessChoice.Plead));
                string bribeWhy = RoomRiskSystem.WitnessBlocker(_state, WitnessChoice.Bribe);
                Option(body, RoomText("witness.bribe", price), null, bribeWhy != null ? Loc.Get(bribeWhy) : null, () => Choose(WitnessChoice.Bribe));
            }, () => Choose(WitnessChoice.LetGo), RoomText("witness.letgo"), tone: -1);
        }
    }
}
