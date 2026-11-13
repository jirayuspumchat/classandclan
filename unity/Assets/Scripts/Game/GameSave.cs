using System;
using System.IO;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// เซฟอัตโนมัติช่องเดียว (ผู้ออกแบบเลือก 2026-11-13) ที่ persistentDataPath/game.json
    /// เขียนลงไฟล์ชั่วคราวก่อนแล้วค่อยแทนไฟล์เดิม แอปปิดกลางทางเซฟเก่าจะไม่พัง
    /// โครงแยกเป็นฟังก์ชันตามชื่อไฟล์ไว้ เผื่อเพิ่มหลายช่องภายหลัง
    /// </summary>
    public static class GameSave
    {
        const string FileName = "game.json";

        static string PathOf => Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists => File.Exists(PathOf);

        public static void Save(GameState state)
        {
            string path = PathOf, temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(state));
            File.Copy(temp, path, true);
            File.Delete(temp);
        }

        public static GameState Load()
        {
            if (!Exists) return null;
            try
            {
                var state = JsonUtility.FromJson<GameState>(File.ReadAllText(PathOf));
                if (!Valid(state)) return null;
                state.character.Migrate();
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
            if (Exists) File.Delete(PathOf);
        }

        /// <summary>เซฟที่ใช้ต่อไม่ได้ (รุ่นเก่ากว่า ข้อมูลขาด) ถือว่าไม่มีเซฟ</summary>
        public static bool Valid(GameState state) =>
            state != null && state.version == GameState.CurrentVersion && state.character != null &&
            state.world?.students != null && state.world.rooms != null && state.world.students.Count > 0 &&
            (!state.placed || state.player.studentId >= 0 && state.player.studentId < state.world.students.Count &&
                              state.world.playerRoom >= 0 && state.world.playerRoom < state.world.rooms.Count);
    }
}
