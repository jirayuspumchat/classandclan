using System;
using System.Collections.Generic;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.UI
{
    /// <summary>
    /// หน้าโหลดเกม (ผู้ออกแบบเลือก 2026-11-14): เซฟล่าสุด 2 อันเป็นการ์ดแนวตั้งคู่กันด้านบน
    /// เซฟที่เก่ากว่าเป็นแถวแนวนอนเรียงลงมา · ทุกอันบอกชื่อจริง-นามสกุล ตำแหน่งในโรงเรียน ห้อง และวันที่บันทึก
    /// </summary>
    public sealed class LoadGameScreen
    {
        const int TopCount = 2;

        readonly Action<GameState> _onLoad;
        readonly Action _onBack;
        List<SaveHeader> _saves;
        bool _closed;
        bool _delMode;

        public VisualElement Root { get; }

        public LoadGameScreen(VisualElement host, Action<GameState> onLoad, Action onBack)
        {
            _onLoad = onLoad;
            _onBack = onBack;
            Root = Box("lg-screen");
            Root.name = "load-screen";
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/CharacterCreation"));
            Root.styleSheets.Add(Resources.Load<StyleSheet>("UI/LoadGame"));
            host.Add(Root);
            _saves = SaveSlots.List();
            Build();
            Loc.Changed += Build;
            Root.RegisterCallback<DetachFromPanelEvent>(_ => Loc.Changed -= Build);
            Root.RegisterCallback<GeometryChangedEvent>(_ => SafeArea());
            Tween.Run(Root, 0.3f, t => 1 - (1 - t) * (1 - t), t =>
            {
                Root.style.opacity = t;
                Root.style.translate = new Translate(0, 16 * (1 - t));
            });
        }

        void Build()
        {
            Root.Clear();
            var paper = new NotebookBackground();
            paper.AddToClassList("lg-paper");
            Root.Add(paper);

            var header = Box("lg-header");
            var back = Box("lg-icon-button");
            back.name = "lg-back";
            back.Add(Icon(LineIconKind.ChevronLeft, "cc-icon"));
            Tap(back, Back, SfxId.None);
            header.Add(back);
            header.Add(Text(Loc.Get("menu.load"), "lg-title", "bold"));
            var del = Box("lg-icon-button", "lg-del-toggle");
            del.EnableInClassList("on", _delMode);
            del.Add(Icon(LineIconKind.ItemTrashBin, "cc-icon"));
            Tap(del, () => { _delMode = !_delMode; Build(); }, SfxId.Select);
            header.Add(del);
            Root.Add(header);

            if (_delMode && _saves.Count > 0)
                Root.Add(Text(Loc.Get("load.delete_hint"), "lg-del-hint", "medium"));

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("lg-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            ScrollGestures.Attach(scroll);
            Root.Add(scroll);

            if (_saves.Count == 0)
            {
                scroll.Add(Text(Loc.Get("load.empty"), "lg-empty"));
                SafeArea();
                return;
            }

            var top = Box("lg-top");
            for (int i = 0; i < TopCount; i++)
            {
                if (i > 0) top.Add(Box("lg-top-gap"));
                top.Add(i < _saves.Count ? TopCard(_saves[i]) : Box("lg-top-card", "empty"));
            }
            scroll.Add(top);

            for (int i = TopCount; i < _saves.Count; i++) scroll.Add(Row(_saves[i]));
            scroll.Add(Box("lg-end"));
            SafeArea();
        }

        // ---------- การ์ดแนวตั้ง: เซฟล่าสุด 2 อัน ----------

        VisualElement TopCard(SaveHeader save)
        {
            var card = Box("lg-top-card");
            card.Add(Avatar(save, "lg-top-ring"));
            card.Add(Text(Name(save), "lg-top-name", "bold"));
            card.Add(Text(Loc.Get(save.role), "lg-top-role"));
            card.Add(Text(Room(save), "lg-top-room"));
            card.Add(Box("lg-top-rule"));
            card.Add(Text(Date(save), "lg-top-date"));
            if (save.auto) card.Add(Text(Loc.Get("load.auto"), "lg-auto"));
            card.EnableInClassList("del", _delMode);
            Tap(card, () => Pick(save), SfxId.None);
            return card;
        }

        // ---------- แถวแนวนอน: เซฟที่เก่ากว่า ----------

        VisualElement Row(SaveHeader save)
        {
            var row = Box("lg-row");
            row.Add(Avatar(save, "lg-row-ring"));
            var text = Box("lg-row-text");
            text.Add(Text(Name(save), "lg-row-name", "bold"));
            var meta = Box("lg-row-meta");
            meta.Add(Text(Loc.Get(save.role), "lg-row-meta-text"));
            meta.Add(Text(Room(save), "lg-row-meta-text", "gap"));
            text.Add(meta);
            row.Add(text);
            var right = Box("lg-row-right");
            right.Add(Text(Date(save), "lg-row-date"));
            if (save.auto) right.Add(Text(Loc.Get("load.auto"), "lg-auto"));
            row.Add(right);
            row.EnableInClassList("del", _delMode);
            Tap(row, () => Pick(save), SfxId.None);
            return row;
        }

        static VisualElement Avatar(SaveHeader save, string ringClass)
        {
            var ring = Box("lg-ring", ringClass);
            var avatar = Box("lg-avatar");
            var chibi = new ChibiView { HeadOnly = true };
            chibi.AddToClassList("lg-avatar-chibi");
            chibi.Data = save.character;
            avatar.Add(chibi);
            ring.Add(avatar);
            return ring;
        }

        static string Name(SaveHeader save) => save.character.FullName;

        static string Room(SaveHeader save) =>
            save.placed ? GameText.RoomLabel(save.grade, save.room) : Loc.Format("cc.sum.class", save.grade);

        /// <summary>วัน/เดือน/ปี เวลา · ภาษาไทยใช้ปี พ.ศ.</summary>
        static string Date(SaveHeader save)
        {
            var d = save.SavedLocal;
            int year = Loc.Current == "th" ? d.Year + 543 : d.Year;
            return $"{d.Day:00}/{d.Month:00}/{year} {d.Hour:00}:{d.Minute:00}";
        }

        // ---------- โหลดและออก ----------

        void Pick(SaveHeader save)
        {
            if (_closed) return;
            if (_delMode) { Confirm(save); return; }
            var state = SaveSlots.Load(save);
            if (state == null)
            {
                // เซฟเสียหรือเป็นรุ่นเก่า ตัดออกจากรายการ
                _saves.Remove(save);
                Build();
                return;
            }
            _closed = true;
            Root.RemoveFromHierarchy();
            _onLoad(state);
        }

        void Confirm(SaveHeader save)
        {
            Root.Q("lg-confirm")?.RemoveFromHierarchy();
            var scrim = Box("lg-confirm");
            scrim.name = "lg-confirm";
            Tap(scrim, () => scrim.RemoveFromHierarchy(), SfxId.SheetClose);
            var card = Box("lg-confirm-card");
            card.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            card.Add(Text(Loc.Get("load.delete_title"), "lg-confirm-title", "bold"));
            card.Add(Text(Name(save) + "  " + Date(save), "lg-confirm-sub", "medium"));
            card.Add(Text(Loc.Get("load.delete_warn"), "lg-confirm-warn"));
            var btns = Box("lg-confirm-btns");
            var no = Box("lg-confirm-btn");
            no.Add(Text(Loc.Get("load.delete_cancel"), "lg-confirm-btn-txt", "bold"));
            Tap(no, () => scrim.RemoveFromHierarchy(), SfxId.SheetClose);
            var yes = Box("lg-confirm-btn", "danger");
            yes.Add(Text(Loc.Get("load.delete_do"), "lg-confirm-btn-txt", "bold"));
            Tap(yes, () =>
            {
                scrim.RemoveFromHierarchy();
                if (SaveSlots.Delete(save)) _saves.Remove(save);
                if (_saves.Count == 0) _delMode = false;
                Build();
            }, SfxId.Select);
            btns.Add(no);
            btns.Add(yes);
            card.Add(btns);
            scrim.Add(card);
            Root.Add(scrim);
        }

        /// <summary>กลับหน้าเปิดเกม · ใช้กับปุ่ม Esc และปุ่มย้อนกลับของ Android ด้วย</summary>
        public void Back()
        {
            if (_closed) return;
            SfxPlayer.Play(SfxId.SheetClose);
            _closed = true;
            Root.RemoveFromHierarchy();
            _onBack();
        }

        void SafeArea()
        {
            if (Screen.width <= 0 || Root.panel == null) return;
            float scale = Root.panel.visualTree.layout.width / Screen.width;
            Root.style.paddingTop = Mathf.Max(12, (Screen.height - Screen.safeArea.yMax) * scale);
            Root.style.paddingBottom = Mathf.Max(8, Screen.safeArea.yMin * scale);
        }
    }
}
