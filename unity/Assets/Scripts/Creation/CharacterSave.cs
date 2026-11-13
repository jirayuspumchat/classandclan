using System.IO;
using UnityEngine;

namespace ClassAndClan.Creation
{
    /// <summary>เซฟตัวละครช่องเดียว (ชั่วคราวจนกว่าจะมีระบบเซฟหลายช่อง) ที่ persistentDataPath/character.json</summary>
    public static class CharacterSave
    {
        static string PathOf => Path.Combine(Application.persistentDataPath, "character.json");

        public static bool Exists => File.Exists(PathOf);

        public static void Save(CharacterData c) => File.WriteAllText(PathOf, JsonUtility.ToJson(c, true));

        public static CharacterData Load()
        {
            if (!Exists) return null;
            try
            {
                var c = JsonUtility.FromJson<CharacterData>(File.ReadAllText(PathOf));
                c?.Migrate();
                return c;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[CharacterSave] " + e.Message);
                return null;
            }
        }
    }
}
