using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClassAndClan.Creation;
using UnityEngine;

namespace ClassAndClan.Game
{
    /// <summary>
    /// ข้อมูลย่อของเซฟ 1 อัน ใช้แสดงในหน้าโหลดเกมโดยไม่ต้องอ่านโลกทั้งใบ
    /// เก็บเป็นไฟล์คู่กับเซฟ (game.json → game.head.json) · ห้องและตำแหน่งเก็บเป็นตัวเลขกับคีย์ แปลภาษาตอนแสดง
    /// </summary>
    [Serializable]
    public class SaveHeader
    {
        public string file = "";               // ชื่อไฟล์เซฟ (อัตโนมัติ = game.json ใน persistentDataPath · ที่เหลืออยู่ใน saves/)
        public int version;                    // GameState.version ของเซฟ (0 = เซฟจากก่อนมีช่องนี้) ไม่ตรงรุ่นปัจจุบันไม่แสดงในหน้าโหลด
        public bool auto;
        public long savedTicks;                // เวลาที่บันทึก (UTC ticks)
        public CharacterData character;
        public bool placed;                    // ยังไม่จัดห้อง = รู้แค่ระดับชั้น
        public int grade, room;
        public string role = "role.student";   // คีย์ตำแหน่งในโรงเรียน

        public DateTime SavedLocal => new DateTime(savedTicks, DateTimeKind.Utc).ToLocalTime();
    }

    /// <summary>
    /// เซฟหลายช่อง (ผู้ออกแบบเลือก 2026-11-14): เซฟอัตโนมัติช่องเดียวเขียนทับทุกเทิร์น (GameSave)
    /// + กดบันทึกในเกมได้ ทุกครั้งเป็นไฟล์ใหม่ใน persistentDataPath/saves/
    /// </summary>
    public static class SaveSlots
    {
        const string HeadSuffix = ".head.json";

        static string Dir => Path.Combine(Application.persistentDataPath, "saves");

        public static string HeadPathOf(string dataPath) => Path.ChangeExtension(dataPath, null) + HeadSuffix;

        /// <summary>บันทึกเป็นไฟล์ใหม่ทุกครั้ง</summary>
        public static SaveHeader SaveManual(GameState state)
        {
            Directory.CreateDirectory(Dir);
            string file = "save-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".json";
            string path = Path.Combine(Dir, file);
            WriteAtomicCompressed(path, JsonUtility.ToJson(state));
            return WriteHeader(path, file, false, state);
        }

        /// <summary>เขียนไฟล์ข้อมูลย่อคู่กับเซฟ</summary>
        public static SaveHeader WriteHeader(string dataPath, string file, bool auto, GameState state, long? ticks = null)
        {
            var head = Describe(state);
            head.file = file;
            head.auto = auto;
            head.savedTicks = ticks ?? DateTime.UtcNow.Ticks;
            WriteAtomic(HeadPathOf(dataPath), JsonUtility.ToJson(head));
            return head;
        }

        /// <summary>เซฟทั้งหมด ใหม่สุดก่อน · อ่านไม่ได้ข้ามไป</summary>
        public static List<SaveHeader> List()
        {
            FlushPendingWrites();
            var list = new List<SaveHeader>();

            if (GameSave.Exists)
            {
                var head = ReadHeader(HeadPathOf(GameSave.PathOf));
                if (head == null)
                {
                    // เซฟอัตโนมัติจากก่อนมีไฟล์ข้อมูลย่อ อ่านเต็มครั้งเดียวแล้วเขียนเก็บไว้
                    var state = GameSave.Load();
                    if (state != null)
                        head = TryWriteHeader(GameSave.PathOf, GameSave.FileName, true, state,
                            File.GetLastWriteTimeUtc(GameSave.PathOf).Ticks);
                }
                if (head != null)
                {
                    head.auto = true;
                    head.file = GameSave.FileName;
                    list.Add(head);
                }
            }

            if (Directory.Exists(Dir))
            {
                foreach (string headPath in Directory.GetFiles(Dir, "*" + HeadSuffix))
                {
                    var head = ReadHeader(headPath);
                    if (head == null || !File.Exists(Path.Combine(Dir, head.file))) continue;
                    head.auto = false;
                    list.Add(head);
                }
            }

            list.Sort((a, b) => b.savedTicks.CompareTo(a.savedTicks));
            return list;
        }

        /// <summary>ลบเซฟที่เลือกถาวร (ทั้งไฟล์ข้อมูลและไฟล์ข้อมูลย่อ)</summary>
        public static bool Delete(SaveHeader head)
        {
            if (head == null) return false;
            try
            {
                FlushPendingWrites();
                if (head.auto) { GameSave.Delete(); return true; }
                string path = Path.Combine(Dir, Path.GetFileName(head.file));
                string headPath = HeadPathOf(path);
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(headPath)) File.Delete(headPath);
                return true;
            }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        /// <summary>โหลดเกมจากเซฟที่เลือก · เซฟเสียหรือรุ่นเก่าเกินคืน null</summary>
        public static GameState Load(SaveHeader head)
        {
            if (head == null) return null;
            if (head.auto) return GameSave.Load();
            string name = Path.GetFileName(head.file);
            return GameSave.LoadFrom(Path.Combine(Dir, name));
        }

        /// <summary>ตำแหน่งในโรงเรียนของผู้เล่น (คีย์ภาษา)</summary>
        public static string RoleOf(GameState s)
        {
            if (!s.placed) return "role.student";
            int me = s.player.studentId;
            var w = s.world;
            if (w.actingPresidentId == me) return "role.acting_president";
            foreach (var party in w.parties)
                if (party.leader == me) return "role.party_leader";
            if (w.playerRoom >= 0 && w.playerRoom < w.rooms.Count && w.rooms[w.playerRoom].head == me) return "role.room_head";
            return "role.student";
        }

        static SaveHeader Describe(GameState s)
        {
            var head = new SaveHeader { character = s.character, placed = s.placed, role = RoleOf(s), version = s.version };
            if (s.placed)
            {
                var room = s.MyRoom;
                head.grade = room.grade;
                head.room = room.number;
            }
            else
            {
                head.grade = s.character != null ? s.character.grade : 1;
            }
            return head;
        }

        static SaveHeader TryWriteHeader(string dataPath, string file, bool auto, GameState state, long ticks)
        {
            try { return WriteHeader(dataPath, file, auto, state, ticks); }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveSlots] " + e.Message);
                var head = Describe(state);
                head.file = file;
                head.auto = auto;
                head.savedTicks = ticks;
                return head;
            }
        }

        static SaveHeader ReadHeader(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var head = JsonUtility.FromJson<SaveHeader>(File.ReadAllText(path));
                if (head == null || head.character == null || string.IsNullOrEmpty(head.file)) return null;
                // เซฟรุ่นอื่นโหลดไม่ได้ (GameSave.Valid) จึงไม่แสดงในรายการตั้งแต่แรก
                if (head.version != GameState.CurrentVersion) return null;
                head.character.Migrate();
                return head;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveSlots] " + e.Message);
                return null;
            }
        }

        public static SaveHeader BuildHeader(string file, bool auto, GameState state, long? ticks = null)
        {
            var head = Describe(state);
            head.file = file;
            head.auto = auto;
            head.savedTicks = ticks ?? DateTime.UtcNow.Ticks;
            return head;
        }

        sealed class PendingWrite
        {
            public string DataPath;
            public string DataJson;
            public string HeadPath;
            public string HeadJson;
        }

        static readonly object s_ioLock = new object();
        static readonly List<PendingWrite> s_queue = new List<PendingWrite>();
        static Task s_worker;
        static bool s_hooksRegistered;

        static void EnsureFlushHooks()
        {
            if (s_hooksRegistered) return;
            s_hooksRegistered = true;
            Application.quitting += FlushPendingWrites;
        }

        /// <summary>
        /// ส่งงานบีบอัด GZip และเขียนไฟล์เซฟไปทำบน Background Thread เพื่อไม่ให้เฟรมค้างบนมือถือ
        /// ถ้ามีคิวเขียนทับไฟล์เดิมที่ยังไม่เริ่มทำ จะรวมเหลือเฉพาะชุดล่าสุด
        /// </summary>
        public static void EnqueueCompressedSave(string dataPath, string dataJson, string headPath, string headJson)
        {
            EnsureFlushHooks();
            lock (s_ioLock)
            {
                bool replaced = false;
                for (int i = 0; i < s_queue.Count; i++)
                {
                    if (string.Equals(s_queue[i].DataPath, dataPath, StringComparison.OrdinalIgnoreCase))
                    {
                        s_queue[i].DataJson = dataJson;
                        s_queue[i].HeadPath = headPath;
                        s_queue[i].HeadJson = headJson;
                        replaced = true;
                        break;
                    }
                }
                if (!replaced)
                {
                    s_queue.Add(new PendingWrite
                    {
                        DataPath = dataPath,
                        DataJson = dataJson,
                        HeadPath = headPath,
                        HeadJson = headJson,
                    });
                }
                if (s_worker == null || s_worker.IsCompleted)
                    s_worker = Task.Run(DrainQueue);
            }
        }

        static void DrainQueue()
        {
            while (true)
            {
                PendingWrite next;
                lock (s_ioLock)
                {
                    if (s_queue.Count == 0) return;
                    next = s_queue[0];
                    s_queue.RemoveAt(0);
                }
                try
                {
                    WriteAtomicCompressed(next.DataPath, next.DataJson);
                    if (!string.IsNullOrEmpty(next.HeadPath) && next.HeadJson != null)
                        WriteAtomic(next.HeadPath, next.HeadJson);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SaveSlots] async save failed: " + e.Message);
                }
            }
        }

        public static bool HasPendingOrFile(string path)
        {
            lock (s_ioLock)
            {
                for (int i = 0; i < s_queue.Count; i++)
                    if (string.Equals(s_queue[i].DataPath, path, StringComparison.OrdinalIgnoreCase))
                        return true;
            }
            return File.Exists(path);
        }

        /// <summary>รอให้คิวเขียนไฟล์เซฟที่ค้างอยู่เสร็จสมบูรณ์ก่อนอ่าน ลบ หรือปิดแอป</summary>
        public static void FlushPendingWrites()
        {
            Task t;
            lock (s_ioLock) { t = s_worker; }
            if (t != null && !t.IsCompleted)
            {
                try { t.Wait(); }
                catch (Exception e) { Debug.LogWarning("[SaveSlots] flush failed: " + e.Message); }
            }
        }

        /// <summary>เขียนไฟล์ชั่วคราวก่อนแล้วค่อยแทนไฟล์เดิม แอปปิดกลางทางไฟล์เก่าจะไม่พัง</summary>
        public static void WriteAtomic(string path, string text)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, text);
            File.Copy(temp, path, true);
            File.Delete(temp);
        }

        /// <summary>
        /// เขียนเซฟเกมแบบบีบอัด gzip (ผู้ออกแบบสั่ง 2026-12-02 ลดขนาดเซฟที่โตขึ้นจากชีวิต NPC ทั้งโรงเรียน)
        /// ชื่อไฟล์ยังเป็น .json เหมือนเดิม ไฟล์ข้อมูลย่อ (.head) ยังเป็นข้อความธรรมดา
        /// </summary>
        public static void WriteAtomicCompressed(string path, string text)
        {
            string temp = path + ".tmp";
            byte[] raw = System.Text.Encoding.UTF8.GetBytes(text);
            using (var fs = File.Create(temp))
            using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionLevel.Fastest))
                gz.Write(raw, 0, raw.Length);
            File.Copy(temp, path, true);
            File.Delete(temp);
        }

        /// <summary>อ่านเซฟเกม: ไฟล์ที่ขึ้นต้นด้วยรหัส gzip (1F 8B) แตกก่อน ไฟล์ข้อความแบบเดิมอ่านตรง (รองรับเซฟเก่า)</summary>
        public static string ReadSaveText(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 2 && bytes[0] == 0x1F && bytes[1] == 0x8B)
            {
                using (var input = new MemoryStream(bytes))
                using (var gz = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress))
                using (var reader = new StreamReader(gz, System.Text.Encoding.UTF8))
                    return reader.ReadToEnd();
            }
            return File.ReadAllText(path);
        }
    }
}
