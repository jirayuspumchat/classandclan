using System;
using System.IO;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// เซฟอัตโนมัติช่องเดียว (ผู้ออกแบบเลือก 2026-11-13) ที่ persistentDataPath/game.json
    /// เขียนลงไฟล์ชั่วคราวก่อนแล้วค่อยแทนไฟล์เดิม แอปปิดกลางทางเซฟเก่าจะไม่พัง
    /// เซฟที่กดบันทึกเองอยู่ใน SaveSlots
    /// </summary>
    public static class GameSave
    {
        public const string FileName = "game.json";

        public static string PathOf => Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists => SaveSlots.HasPendingOrFile(PathOf);

        /// <summary>เขียนเซฟอัตโนมัติพร้อมไฟล์ข้อมูลย่อสำหรับหน้าโหลดเกม (บีบอัดและเขียนดิสก์บน Background Thread)</summary>
        public static void Save(GameState state)
        {
            string dataJson = JsonUtility.ToJson(state);
            string headJson = null;
            try
            {
                var head = SaveSlots.BuildHeader(FileName, true, state);
                headJson = JsonUtility.ToJson(head);
            }
            catch (Exception e) { Debug.LogWarning("[GameSave] " + e.Message); }
            SaveSlots.EnqueueCompressedSave(PathOf, dataJson, SaveSlots.HeadPathOf(PathOf), headJson);
        }

        public static GameState Load() => LoadFrom(PathOf);

        /// <summary>อ่านเซฟจากไฟล์ใดก็ได้ (เซฟอัตโนมัติหรือเซฟที่กดบันทึกเอง)</summary>
        public static GameState LoadFrom(string path)
        {
            SaveSlots.FlushPendingWrites();
            if (!File.Exists(path)) return null;
            try
            {
                var state = JsonUtility.FromJson<GameState>(SaveSlots.ReadSaveText(path));
                if (!Valid(state)) return null;
                state.character.Migrate();
                PlaceSystem.Ensure(state);
                RoomItemSystem.ComputeRoomCondition(state);
                GrowthSystem.InitializeSchool(state, loading: true);
                WorldGenerator.EnsureTeacherStaff(state); // เซฟเก่าที่มีครูวิชาละ 1 คน ย้ายเป็นครูประจำชั้นแบบใหม่ (2026-12-02)
                return state;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GameSave] " + e.Message);
                return null;
            }
        }

        public static void Delete()
        {
            SaveSlots.FlushPendingWrites();
            if (File.Exists(PathOf)) File.Delete(PathOf);
            string head = SaveSlots.HeadPathOf(PathOf);
            if (File.Exists(head)) File.Delete(head);
        }

        /// <summary>เซฟที่ใช้ต่อไม่ได้ (รุ่นเก่ากว่า ข้อมูลขาด) ถือว่าไม่มีเซฟ</summary>
        public static bool Valid(GameState state) =>
            state != null && state.version == GameState.CurrentVersion && state.character != null &&
            state.world?.students != null && state.world.rooms != null && state.world.students.Count > 0 &&
            (!state.placed || state.player.studentId >= 0 && state.player.studentId < state.world.students.Count &&
                              state.world.playerRoom >= 0 && state.world.playerRoom < state.world.rooms.Count);
    }
}
