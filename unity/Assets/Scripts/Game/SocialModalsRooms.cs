using System;
using System.Collections.Generic;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;

namespace ClassAndClan.Game
{
    /// <summary>
    /// อีเวนต์ตอนเดินเข้าห้องคนอื่น (SchoolRoomsSystem.Encounter): ใช้กรอบเดียวกับการ์ดคำชวน
    /// คำพูดของคนในห้องในกล่องเทา แล้วตัวเลือก 2 ปุ่ม (ตอบรับพร้อมพลังงานที่ใช้ กับปุ่มปฏิเสธ)
    /// ตอบแล้วการ์ดเปลี่ยนเป็นประโยคสรุปตัวหนากับกล่องผล (กติกาการ์ดผลลัพธ์)
    /// </summary>
    public static partial class SocialModals
    {
        public static void OpenRoomEncounter(VisualElement host, GameState state, SchoolRoomsSystem.Encounter enc, Action onDone)
        {
            var s = SchoolRoomsSystem.StudentOf(state, enc);
            if (host == null || s == null || enc == null) { onDone?.Invoke(); return; }
            string nick = GameText.Nick(s);
            string room = GameText.RoomLabel(state.world.rooms[enc.RoomIndex]);
            string thing = SchoolRoomsSystem.EncounterThing(enc);
            bool edgy = enc.Kind == "taunt" || enc.Kind == "suspicious";

            var (scrim, _, body) = OpenCenterDialog(host, Loc.Format("game.rooms.enc.title." + enc.Kind, nick, thing, room), "",
                null, allowScrimClose: false);
            InteractionDialog.Mount(body.parent, state, s, enc.Reaction ? SceneTone.Mystery : edgy ? SceneTone.Conflict : SceneTone.Friend);

            var say = Box("st-quiz-box");
            say.Add(Text(Loc.Format("game.rooms.enc.say." + enc.Kind, thing, room, nick), "st-quiz-q", "medium"));
            body.Add(say);

            // ห้องที่ยังไม่รู้จักใคร: คนในห้องแค่ทัก ไม่มีตัวเลือกให้ตอบ กดเดินดูต่อแล้วปิด
            if (enc.Reaction)
            {
                var go = ChoiceButton(Loc.Get("game.rooms.enc.ok"), "sea");
                body.Add(go);
                Tap(go, () => { scrim.RemoveFromHierarchy(); onDone?.Invoke(); });
                return;
            }

            string tone = edgy ? "hot" : "mint";
            int energy = SchoolRoomsSystem.EncounterEnergy(enc);
            var costs = new List<(LineIconKind, string)>();
            if (energy > 0) costs.Add((LineIconKind.Bolt, GameText.Number(energy)));
            string block = SchoolRoomsSystem.EncounterBlocker(state, enc);
            var yes = ChoiceButton(Loc.Get("game.rooms.enc.yes." + enc.Kind), tone, costs, null, block);
            body.Add(yes);
            var no = ChoiceButton(Loc.Get("game.rooms.enc.no." + enc.Kind), tone);
            body.Add(no);

            bool done = false;
            Tap(no, () =>
            {
                if (done) return;
                done = true;
                var res = SchoolRoomsSystem.Resolve(state, enc, false);
                SaveQuiet(state);
                Respond(scrim, enc.Kind == "taunt" ? 0 : -1, b => FillInviteResult(b, state, res), onDone, res.Effects,
                    declined: enc.Kind != "taunt");
            });
            if (block != null) return;
            Tap(yes, () =>
            {
                if (done) return;
                var res = SchoolRoomsSystem.Resolve(state, enc, true);
                if (!res.Ok) return;
                done = true;
                SaveQuiet(state);
                bool good = res.Effects.Exists(e => e.delta > 0 && e.dim != "energy");
                if (good) SfxPlayer.Play(SfxId.Positive);
                Respond(scrim, good ? 1 : -1, b => FillInviteResult(b, state, res), onDone, res.Effects);
            });
        }
    }
}
