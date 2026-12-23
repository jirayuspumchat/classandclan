using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>การ์ดเลือกวันเวรที่ต้องตอบภายใน 5 วินาที (ข้อตัดสินใจ 326) ปิดเองไม่ได้ หมดเวลาแล้วสุ่มให้</summary>
    public static class DutyPickModal
    {
        const float MaxTick = 0.2f;      // จอค้างหรือสลับแอปไม่กินเวลาเลือก
        const int StartDelayMs = 600;    // รอหน้าจอเปิดเสร็จก่อนเริ่มนับ

        public static void Open(VisualElement host, GameState state, Action onDone)
        {
            if (host == null || host.Q("gm-duty-modal") != null) return;
            var scrim = Box("gm-modal-scrim");
            scrim.name = "gm-duty-modal";
            var card = Box("gm-modal-card", "vn-required", "duty-card");
            scrim.Add(card);

            card.Add(Text(Loc.Get("game.duty.pick.title"), "duty-title", "bold"));
            var clock = Text(ClassDutySystem.PickSeconds.ToString(), "cl-timer-big", "bold");
            card.Add(clock);
            var track = Box("cl-timer-track");
            var fill = Box("cl-timer-fill");
            fill.style.width = Length.Percent(100f);
            track.Add(fill);
            card.Add(track);

            int picked = -1;
            bool done = false;
            var rows = new List<VisualElement>();
            var confirm = Box("st-modal-cta", "duty-confirm", "disabled");
            for (int i = 0; i < ClassDutySystem.Days; i++)
            {
                int day = i;
                var row = Box("duty-day");
                row.name = "duty-day-" + day;
                row.Add(Text(Loc.Get("game.day." + day), "duty-day-name", "bold"));
                var faces = Box("duty-faces");
                foreach (var who in ClassDutySystem.CrewFor(state, day)) faces.Add(Face(state, who));
                row.Add(faces);
                Tap(row, () =>
                {
                    if (done) return;
                    picked = day;
                    for (int k = 0; k < rows.Count; k++) rows[k].EnableInClassList("selected", k == day);
                    confirm.RemoveFromClassList("disabled");
                }, SfxId.Select);
                rows.Add(row);
                card.Add(row);
            }
            confirm.name = "duty-confirm";
            confirm.Add(Text(Loc.Get("game.duty.pick.confirm"), "st-modal-cta-label", "bold"));
            card.Add(confirm);

            IVisualElementScheduledItem tick = null;
            void Close(bool late)
            {
                if (done) return;
                done = true;
                tick?.Pause();
                if (late) ClassDutySystem.PickRandom(state);
                else ClassDutySystem.Pick(state, picked);
                try { GameSave.Save(state); }
                catch (Exception e) { Debug.LogException(e); }
                scrim.RemoveFromHierarchy();
                ShowPicked(host, state, late, onDone);
            }
            Tap(confirm, () => { if (picked >= 0) Close(false); });

            host.Add(scrim);
            SfxPlayer.Play(SfxId.SheetOpen);
            float left = ClassDutySystem.PickSeconds, last = -1f;
            tick = scrim.schedule.Execute(() =>
            {
                if (done || scrim.panel == null) return;
                float now = Time.realtimeSinceStartup;
                if (last >= 0f) left -= Mathf.Min(MaxTick, now - last);
                last = now;
                if (left <= 0f) { Close(true); return; }
                clock.text = Mathf.CeilToInt(left).ToString();
                fill.style.width = Length.Percent(left / ClassDutySystem.PickSeconds * 100f);
                clock.EnableInClassList("urgent", left <= 2f);
                fill.EnableInClassList("urgent", left <= 2f);
            }).Every(50).StartingIn(StartDelayMs);
        }

        static void ShowPicked(VisualElement host, GameState state, bool late, Action onDone)
        {
            string day = Loc.Get("game.day." + ClassDutySystem.Get(state).day);
            SocialModals.OpenResultCard(host, state, Loc.Get("game.duty.card"), null, null, body =>
            {
                body.Add(Text(Loc.Format(late ? "game.duty.pick.late" : "game.duty.pick.done", day), "soc-fx-headline", "bold"));
                body.Add(CrewRow(state));
                body.Add(Text(Loc.Get(ClassDutySystem.IsToday(state) ? "game.duty.pick.today" : "game.duty.pick.next"), "soc-page-hint"));
            }, onDone);
        }

        internal static VisualElement CrewRow(GameState state)
        {
            var row = Box("duty-crew");
            foreach (var who in ClassDutySystem.Crew(state))
            {
                var cell = Box("duty-crew-cell");
                cell.Add(Face(state, who));
                cell.Add(Text(GameText.Nick(who), "duty-crew-name", "medium"));
                row.Add(cell);
            }
            return row;
        }

        static VisualElement Face(GameState state, Student who)
        {
            var frame = Box("duty-face");
            var chibi = new ChibiView { HeadOnly = true, Animate = false, Data = PeopleSystem.AppearanceOf(state, who) };
            chibi.pickingMode = PickingMode.Ignore;
            chibi.AddToClassList("gm-avatar-chibi");
            frame.Add(chibi);
            return frame;
        }
    }

    /// <summary>เวรของผู้เล่นในหน้าห้องเรียน: การ์ดเปิดแผ่นงานเวร</summary>
    public sealed partial class PlaceView
    {
        static string DutyText(string key, params object[] args) => Loc.Format("game.duty." + key, args);

        VisualElement BuildDutyCard()
        {
            bool today = ClassDutySystem.IsToday(_state), finished = ClassDutySystem.Finished(_state);
            string status = finished ? DutyText("status.done")
                : today ? DutyText("status.today", ClassDutySystem.DoneCount(_state), ClassDutySystem.TasksNeeded)
                : Loc.Get("game.day." + ClassDutySystem.Get(_state).day);
            var wrap = Box("lib-cards");
            var row = Box("lib-card-row");
            row.Add(RoomCard("pl-duty", LineIconKind.ItemBroom, DutyText("card"), status, today && !finished, () =>
            {
                _paperOpen = null;
                OpenRoomSheet(DutyText("card"), FillDuty);
            }));
            wrap.Add(row);
            return wrap;
        }

        void FillDuty(VisualElement body)
        {
            var duty = ClassDutySystem.Get(_state);
            bool today = ClassDutySystem.IsToday(_state), finished = ClassDutySystem.Finished(_state);
            string day = Loc.Get("game.day." + duty.day);
            if (ClassDutySystem.Crew(_state).Count > 0)
            {
                body.Add(Text(DutyText("crew"), "ri-sec-head", "bold"));
                body.Add(DutyPickModal.CrewRow(_state));
            }
            body.Add(Text(finished ? DutyText("note.done") : today ? DutyText("note.today", ClassDutySystem.TasksNeeded) : DutyText("note.wait", day), "lib-note"));
            if (today) body.Add(Text(DutyText("note.bonus", ClassDutySystem.ExtraInteractions), "lib-note"));
            if (duty.streak > 1) body.Add(Text(DutyText("note.streak", duty.streak), "lib-note"));
            if (!today || finished) return;

            body.Add(Text(DutyText("tasks", ClassDutySystem.DoneCount(_state), ClassDutySystem.TasksNeeded), "ri-sec-head", "bold"));
            foreach (var def in ClassDutySystem.Tasks)
            {
                var task = def;
                bool did = ClassDutySystem.Done(_state, task.Id);
                body.Add(PaperCard("duty:" + task.Id, DutyText("task." + task.Id), DutyText(did ? "task_done" : "task." + task.Id + ".sub"), menu =>
                {
                    if (did) { menu.Add(Text(DutyText("task_done"), "lib-note")); return; }
                    string why = ClassDutySystem.Blocker(_state, task.Id);
                    if (why != null) why = Loc.Get(why);
                    foreach (var z in ClassDutySystem.Crew(_state))
                    {
                        var who = z;
                        WithFace(Option(menu, DutyText("with", GameText.Nick(who)), null, why, () => RunDuty(task, who), EnergyBadge(ClassDutySystem.CostOf(_state, task))), who);
                    }
                    Option(menu, DutyText("alone"), null, why, () => RunDuty(task, null), EnergyBadge(ClassDutySystem.CostOf(_state, task)));
                }));
            }
        }

        void RunDuty(DutyTaskDef task, Student who)
        {
            var before = LibSnap();
            var o = ClassDutySystem.Do(_state, task.Id, who);
            if (!o.Ok) return;
            _paperOpen = null;
            PlaceSystem.NoteVisit(_state, PlaceCatalog.PlaceClassroom);
            try { GameSave.Save(_state); }
            catch (Exception e) { Debug.LogException(e); }
            AfterLibrary();
            if (o.Event == null) { ShowDutyResult(before, task, who, o, null, null); return; }
            SocialModals.OpenDutyEventModal(_overlayHost, _state, ev =>
            {
                AfterLibrary();
                ShowDutyResult(before, task, who, o, ev, null);
            });
        }

        /// <summary>เปิดเกมมาเจอเหตุการณ์ที่ยังไม่ได้ตอบ (GameScreen)</summary>
        public void ResumeDutyEvent(Action onDone)
        {
            var before = LibSnap();
            SocialModals.OpenDutyEventModal(_overlayHost, _state, ev =>
            {
                AfterLibrary();
                ShowDutyResult(before, null, null, null, ev, onDone);
            });
        }

        /// <summary>การ์ดผลใบเดียว รวมผลของงานเวรกับผลของเหตุการณ์ · o หรือ ev เป็น null ได้อย่างใดอย่างหนึ่ง</summary>
        void ShowDutyResult((int energy, int study, int money, int conduct, int happy, int fatigue, int health, int known) before,
            DutyTaskDef task, Student who, DutyOutcome o, DutyEventOutcome ev, Action onDone)
        {
            var tiles = LibDeltas(before);
            var close = new List<(Student who, int delta)>();
            void Close(Student z, int delta)
            {
                if (z == null || delta == 0) return;
                int i = close.FindIndex(c => c.who.id == z.id);
                if (i < 0) close.Add((z, delta));
                else close[i] = (z, close[i].delta + delta);
            }
            Close(who, o?.MateClose ?? 0);
            Close(o?.FoundOwner, o?.FoundClose ?? 0);
            Close(ev?.Mate, ev?.Close ?? 0);
            Close(ev?.Third, ev?.ThirdClose ?? 0);
            foreach (var (z, delta) in close) AddDelta(tiles, LineIconKind.Heart, RoomText("fx.mate_close", GameText.Nick(z)), delta);
            if (ev?.Mate != null)
            {
                string nick = GameText.Nick(ev.Mate);
                AddDelta(tiles, LineIconKind.Shield, RoomText("fx.mate_trust", nick), ev.Trust);
                AddDelta(tiles, LineIconKind.Star, RoomText("fx.mate_resp", nick), ev.Respect);
                AddDelta(tiles, LineIconKind.HeartWarn, RoomText("fx.mate_hate", nick), ev.Hate, lowerIsGood: true);
            }
            AddDelta(tiles, LineIconKind.Wrench, RoomText("fx.condition"), (o?.ConditionDelta ?? 0) + (ev?.ConditionDelta ?? 0));
            AddDelta(tiles, LineIconKind.Coin, RoomText("fx.fund"), (o?.FundDelta ?? 0) + (ev?.FundDelta ?? 0));
            AddDelta(tiles, LineIconKind.Info, RoomText("fx.suspicion"), ev?.SuspicionDelta ?? 0, lowerIsGood: true);

            var lines = new List<string>();
            if (o != null)
            {
                lines.Add(who != null ? DutyText("res." + task.Id + ".mate", GameText.Nick(who)) : DutyText("res." + task.Id));
                if (o.HelperTask.Length > 0) lines.Add(DutyText("res.helper", GameText.Nick(o.Helper), DutyText("task." + o.HelperTask)));
                if (o.Finished) lines.Add(DutyText("res.finished"));
                if (o.Praised) lines.Add(DutyText("res.praised", ClassDutySystem.Get(_state).streak));
                if (o.Found.Length > 0) lines.Add(DutyText("found." + o.Found, o.FoundOwner != null ? GameText.Nick(o.FoundOwner) : ""));
            }
            string work = string.Join("\n", lines);
            if (ev == null)
            {
                SfxPlayer.Play(o.Finished ? SfxId.Sparkle : SfxId.Positive);
                ShowResult(DutyText("task." + task.Id), work, tiles, onDone, who, tone: 1);
                return;
            }
            string headline = Loc.Format(ev.ResultKey, ev.Mate != null ? GameText.Nick(ev.Mate) : "", ev.Third != null ? GameText.Nick(ev.Third) : "");
            SfxPlayer.Play(ev.Tone < 0 ? SfxId.None : SfxId.Positive);
            ShowResult(DutyText("ev." + ev.Event.Id + ".title"), headline, tiles, onDone, ev.Mate, work.Length > 0 ? work : null, ev.Tone, ev.Hate > 0);
        }
    }
}
