using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// อารมณ์สีหน้าและท่าทางของตัวละคร (ใช้ร่วมกันทั้งผู้เล่นและ NPC)
    /// Neutral = สีหน้าตั้งต้นตามแถบปรับในหน้าสร้างตัวละคร
    /// </summary>
    public enum ChibiEmotion
    {
        Neutral = 0,
        Happy,
        Excited,
        Confident,
        Smug,
        Thinking,
        Shy,
        Surprised,
        Nervous,
        Annoyed,
        Angry,
        Sad,
        Crying,
        Tired,
    }

    /// <summary>ตัวละครของผู้เล่น ทุกค่าเก็บเป็น id ชื่อที่เห็นมาจากไฟล์ภาษา · เซฟด้วย JsonUtility</summary>
    [Serializable]
    public class CharacterData
    {
        // อารมณ์แสดงผลขณะเล่น (ไม่เซฟลงไฟล์ · Neutral = ใช้ค่าแถบปรับตามปกติ)
        [NonSerialized] public ChibiEmotion emotion = ChibiEmotion.Neutral;
        // ข้อมูลสังเขป
        public string firstName = "";
        public string middleName = "";
        public string lastName = "";
        public string nickname = "";
        public string province = "bangkok";
        public string gender = "male";        // เพศกำเนิด: male · female · "" = ยังไม่ได้เลือก (ตัวละครใหม่)
        public string lgbtq = "";             // id ใน LgbtqOptions (ไม่บังคับ) · "" = ไม่ระบุ
        public string pronoun = "he";         // he · she · they · custom
        public string customPronoun = "";     // คำที่ผู้เล่นพิมพ์เองเมื่อ pronoun = custom
        public string religion = "buddhism";
        public List<FamilyMember> family = new List<FamilyMember>();

        // รูปลักษณ์: ค่า 0–1 ตามชื่อแถบเลื่อนใน CreationCatalog.Parts · presetOf เก็บ Preset ล่าสุดของแต่ละส่วน
        public Looks looks = new Looks();
        public string eyeColor = "dark_brown";   // id ใน CreationCatalog.EyeColors
        public string lipColor = "natural";      // id ใน CreationCatalog.LipColors

        // การแต่งกาย
        public string hair = "crew";
        // ค่าแถบปรับทรงผม key = "{ทรง}.{แถบ}" เช่น "ponytail.length" · แต่ละทรงจำแยก ไม่เคยปรับ = 0.5
        public Looks hairTune = new Looks();
        public string hairColor = "black";
        public string head = "none";
        public string glasses = "none";
        public string neck = "none";
        public string ears = "none";
        public string shirt = "shirt_short";
        public string sweater = "none";
        // Keep the original IDs in saves. Only sleeve length is chosen by the student.
        [NonSerialized] public bool teacherPortrait;
        public bool SailorUniform => !teacherPortrait && gender == "female" && grade <= 3;
        public bool LongSleeves => shirt == "shirt_long" || shirt == "sailor_long";
        public string[] UniformOptions => SailorUniform ? CreationCatalog.SailorShirts : CreationCatalog.ButtonShirts;
        // Old character files can contain a hidden sweater choice. Only show
        // student layers explicitly equipped in the in-game wardrobe.
        public bool layerEquipped;
        public string Outerwear => (teacherPortrait || layerEquipped) && !string.IsNullOrEmpty(sweater) ? sweater : "none";

        public void ApplySchoolUniform() => shirt = UniformOptions[LongSleeves ? 1 : 0];

        // Outfit controls mutate their tuning maps in place. A cancelled preview
        // must leave even the stored settings for unequipped items untouched.
        public CharacterData OutfitDraft()
        {
            var draft = (CharacterData)MemberwiseClone();
            draft.CopyOutfitFrom(this);
            return draft;
        }

        public void CopyOutfitFrom(CharacterData source)
        {
            hair = source.hair;
            hairColor = source.hairColor;
            head = source.head;
            glasses = source.glasses;
            neck = source.neck;
            ears = source.ears;
            shirt = source.shirt;
            SetItem("sweater", source.Outerwear);
            ApplySchoolUniform();
            hairTune = source.hairTune?.Clone() ?? new Looks();
            itemTune = source.itemTune?.Clone() ?? new Looks();
            itemColors = source.itemColors?.Clone() ?? new StringMap();
        }
        // ปรับแต่งเครื่องประดับกับเสื้อกันหนาว (#257): key = "{ช่อง}.{ของ}" เช่น "glasses.round"
        // สี = id ใน CreationCatalog.ItemPalette หรือรหัสสี "#RRGGBB" ไม่เคยตั้ง = สีตั้งต้นของชิ้นนั้น
        // ขนาด key = "{ช่อง}.{ของ}.size" ค่า 0–1 ไม่เคยปรับ = 0.5 (ขนาดเดิม)
        public StringMap itemColors = new StringMap();
        public Looks itemTune = new Looks();

        // ลักษณะนิสัย
        public int birthDay;                  // 0 = ยังไม่เลือก
        public int birthMonth;                // 1–12
        public string zodiacGuide = "";       // ราศีที่เลือกเป็นแนวทางนิสัย (ไม่ต้องระบุวันเกิด)
        public string mbti = "";
        public string blood = "";
        public List<string> traits = new List<string>();
        public List<TasteList> likes = new List<TasteList>();

        // อุดมการณ์
        public int[] groupPoints = new int[CreationCatalog.Groups.Length];
        public int[] issuePoints = Enumerable.Repeat(CreationCatalog.IssueMin, CreationCatalog.Issues.Length).ToArray();
        public int[] quiz = new int[CreationCatalog.QuizCount];   // 1 เห็นด้วย · −1 ไม่เห็นด้วย · 0 ยังไม่ตอบหรือข้าม
        public float axisLiberty;             // เสรีภาพ (+) ↔ ระเบียบ (−)
        public float axisActivity;            // กิจกรรม (+) ↔ วิชาการ (−)
        public float axisEquality;            // เท่าเทียม (+) ↔ ประเพณี (−)
        public string ideology = "";

        // ชั้นเริ่มต้นล็อกที่ ม.1 ใน Vertical Slice (#230)
        public int grade = 1;

        public School.SchoolSettings school;
        public School.SchoolProfile WorldProfile => School.SchoolProfile.Build(school, province);

        public static CharacterData CreateDefault()
        {
            var c = new CharacterData();
            c.gender = "";   // ตัวละครใหม่ยังไม่ได้เลือกเพศกำเนิด ผู้เล่นต้องเลือกชายหรือหญิงเอง
            c.family.Add(new FamilyMember { member = "father", job = "office_worker", income = 3 });
            c.family.Add(new FamilyMember { member = "mother", job = "merchant", income = 2 });
            foreach (var cat in CreationCatalog.LikeCategories) c.likes.Add(new TasteList { category = cat });
            foreach (var part in CreationCatalog.Parts) c.looks.ApplyPreset(part, 1);
            return c;
        }

        /// <summary>
        /// สำเนาตื้นที่เปลี่ยนทรงผมเป็น id นี้ ใช้วาดภาพตัวอย่างทรงผมบนตัวละครคนนี้ · ห้ามแก้ค่าในสำเนา
        /// (รายการกับค่าแถบใช้ร่วมกับตัวจริง) ค่าแถบปรับของทรงนั้นมาจาก hairTune เดียวกัน
        /// </summary>
        public CharacterData WithHair(string id)
        {
            var copy = (CharacterData)MemberwiseClone();
            copy.hair = id;
            return copy;
        }

        /// <summary>สำเนาตื้นที่ตั้งค่าอารมณ์แสดงผลขณะเล่น โดยไม่แก้ข้อมูลต้นฉบับ</summary>
        public CharacterData WithEmotion(ChibiEmotion e)
        {
            var copy = (CharacterData)MemberwiseClone();
            copy.emotion = e;
            return copy;
        }

        /// <summary>
        /// สำเนาที่ใช้ Preset นี้ของส่วนรูปลักษณ์ ใช้วาดภาพตัวอย่าง Preset บนตัวละครคนนี้
        /// looks เป็นสำเนาแยก ส่วนอื่นใช้ร่วมกับตัวจริง ห้ามแก้ค่าอื่นในสำเนา
        /// </summary>
        public CharacterData WithPreset(CreationCatalog.Part part, int index)
        {
            var copy = (CharacterData)MemberwiseClone();
            copy.looks = looks.Clone();
            copy.looks.ApplyPreset(part, index);
            return copy;
        }

        /// <summary>ของที่ใส่อยู่ในช่องนี้: head glasses neck ears shirt sweater</summary>
        public string Item(string slot)
        {
            switch (slot)
            {
                case "head": return head;
                case "glasses": return glasses;
                case "neck": return neck;
                case "ears": return ears;
                case "shirt": return shirt;
                default: return sweater;
            }
        }

        public void SetItem(string slot, string id)
        {
            switch (slot)
            {
                case "head": head = id; break;
                case "glasses": glasses = id; break;
                case "neck": neck = id; break;
                case "ears": ears = id; break;
                case "shirt": shirt = id; ApplySchoolUniform(); break;
                default: sweater = id; layerEquipped = id != "none"; break;
            }
        }

        /// <summary>สำเนาตื้นที่ใส่ของชิ้นนี้ในช่องนี้ ใช้วาดภาพตัวอย่าง · ห้ามแก้ค่าอื่นในสำเนา</summary>
        public CharacterData WithItem(string slot, string id)
        {
            var copy = (CharacterData)MemberwiseClone();
            copy.SetItem(slot, id);
            return copy;
        }

        /// <summary>สีของชิ้นนี้: id ใน ItemPalette หรือรหัสสี · ไม่เคยตั้ง = สีตั้งต้นของชิ้น</summary>
        public string ItemColor(string slot, string id) =>
            (itemColors ?? (itemColors = new StringMap())).Get(slot + "." + id) ?? CreationCatalog.ItemDefaultColor(slot, id);

        public void SetItemColor(string slot, string id, string color) =>
            (itemColors ?? (itemColors = new StringMap())).Set(slot + "." + id, color);

        /// <summary>ขนาดของชิ้นนี้ 0–1 กลาง 0.5 = ขนาดเดิม</summary>
        public float ItemSize(string slot, string id) => (itemTune ?? (itemTune = new Looks())).Get(slot + "." + id + ".size");

        public void SetItemSize(string slot, string id, float v) => (itemTune ?? (itemTune = new Looks())).Set(slot + "." + id + ".size", v);

        /// <summary>ค่าแถบปรับของทรงผมปัจจุบัน (0–1)</summary>
        public float HairTune(string slider) => hairTune.Get(hair + "." + slider);

        public void SetHairTune(string slider, float value) => hairTune.Set(hair + "." + slider, value);

        public TasteList Taste(string category)
        {
            var t = likes.FirstOrDefault(l => l.category == category);
            if (t == null)
            {
                t = new TasteList { category = category };
                likes.Add(t);
            }
            return t;
        }

        public FamilyMember Member(string id) => family.FirstOrDefault(f => f.member == id);

        // ---------- เพศ (ไว้ใช้กับเหตุการณ์ในอนาคต) ----------

        public bool IsLgbtq => !string.IsNullOrEmpty(lgbtq);

        /// <summary>กลุ่มเพศสำหรับเงื่อนไขเหตุการณ์: male · female · male_lgbtq · female_lgbtq · "" = ยังไม่ได้เลือก</summary>
        public string GenderGroup => string.IsNullOrEmpty(gender) ? "" : IsLgbtq ? gender + "_lgbtq" : gender;

        /// <summary>ศาสนาที่นับถือเคร่งเรื่อง LGBTQ+ แค่ไหน (CreationCatalog.ReligionLgbtqStrictness)</summary>
        public int ReligionLgbtqStrictness => CreationCatalog.LgbtqStrictnessOf(religion);

        /// <summary>แรงกดดันจากศาสนาต่อตัวละคร LGBTQ+ (0 = ไม่มี) · ตัวละครที่ไม่ได้เลือก LGBTQ+ เป็น 0 เสมอ</summary>
        public int LgbtqReligionPressure => IsLgbtq ? ReligionLgbtqStrictness : 0;

        /// <summary>
        /// แปลงเซฟแบบเก่า (gender = "lgbtq") เป็นเพศกำเนิดกับ LGBTQ+ · เดาเพศกำเนิดจากตัวเลือกก่อน แล้วจากสรรพนาม
        /// </summary>
        public void Migrate()
        {
            school = (school ?? School.SchoolSettings.CreateDefault()).Normalized();
            if (gender == "lgbtq")
            {
                string birth = CreationCatalog.LgbtqInfo.TryGetValue(lgbtq ?? "", out var info) ? info.birthSex : "";
                gender = birth != "" ? birth : pronoun == "she" ? "female" : "male";
            }
            ApplySchoolUniform();
        }

        public string FullName =>
            string.Join(" ", new[] { firstName, middleName, lastName }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));

        // Runtime link to the student's saved body. Keep the creation sliders intact.
        [NonSerialized] public BodyMeasurements body;
        public int HeightCm => body != null ? (int)Math.Round(body.heightCm) : StartingHeight(looks);
        public static int StartingHeight(Looks source) => (int)Math.Round(CreationCatalog.HeightMinCm +
            source.Get("height") * (CreationCatalog.HeightMaxCm - CreationCatalog.HeightMinCm));

        // Fictional character weight derived from the same build controls as the drawing.
        // Keep it derived so existing saves and preset/random changes stay consistent.
        public int WeightKg => (int)Math.Round(body?.WeightKg ??
            BodyMeasurements.Weight(HeightCm, looks.Get("chubby"), looks.Get("shoulders")));

        public string Zodiac => !string.IsNullOrEmpty(zodiacGuide) ? zodiacGuide :
            birthDay <= 0 || birthMonth <= 0 ? "" : CreationRules.ZodiacOf(birthDay, birthMonth);
    }

    [Serializable]
    public class BodyMeasurements
    {
        public float heightCm, fullness, shoulders;
        // Derived from the school calendar and the student's own growth curve.
        [NonSerialized] public float maturity;
        public float WeightKg => Weight(heightCm, fullness, shoulders);

        public static float Weight(float height, float fullness, float shoulders)
        {
            float aboveMin = height - CreationCatalog.HeightMinCm;
            return 30f + aboveMin * 0.4f + fullness * (20f + aboveMin * 0.3f) + shoulders * 3f;
        }
    }

    [Serializable]
    public class FamilyMember
    {
        public string member;   // father · mother · sister · relative
        public string job;
        public int income;      // 1–5 · 0 = ไม่มีรายได้
    }

    [Serializable]
    public class TasteList
    {
        public string category;
        public List<string> likes = new List<string>();
        public List<string> dislikes = new List<string>();
    }

    /// <summary>ตารางข้อความ key → value ที่ JsonUtility เซฟได้ · ไม่มี key = null</summary>
    [Serializable]
    public class StringMap
    {
        public StringMap Clone() => new StringMap
        {
            keys = new List<string>(keys),
            values = new List<string>(values)
        };

        public List<string> keys = new List<string>();
        public List<string> values = new List<string>();

        public string Get(string key)
        {
            int i = keys.IndexOf(key);
            return i >= 0 ? values[i] : null;
        }

        public void Set(string key, string value)
        {
            int i = keys.IndexOf(key);
            if (i >= 0) values[i] = value;
            else
            {
                keys.Add(key);
                values.Add(value);
            }
        }
    }

    [Serializable]
    public class Looks
    {
        public List<string> keys = new List<string>();
        public List<float> values = new List<float>();
        public List<string> presetParts = new List<string>();
        public List<int> presetIndex = new List<int>();

        public float Get(string key, float fallback = 0.5f)
        {
            int i = keys.IndexOf(key);
            return i >= 0 ? values[i] : fallback;
        }

        public void Set(string key, float value)
        {
            value = Math.Max(0f, Math.Min(1f, value));
            int i = keys.IndexOf(key);
            if (i >= 0) values[i] = value;
            else
            {
                keys.Add(key);
                values.Add(value);
            }
        }

        public int PresetOf(string part)
        {
            int i = presetParts.IndexOf(part);
            return i >= 0 ? presetIndex[i] : -1;
        }

        public void SetPreset(string part, int index)
        {
            int i = presetParts.IndexOf(part);
            if (i >= 0) presetIndex[i] = index;
            else
            {
                presetParts.Add(part);
                presetIndex.Add(index);
            }
        }

        public Looks Clone() => new Looks
        {
            keys = new List<string>(keys),
            values = new List<float>(values),
            presetParts = new List<string>(presetParts),
            presetIndex = new List<int>(presetIndex),
        };

        public void ApplyPreset(CreationCatalog.Part part, int index)
        {
            for (int s = 0; s < part.sliders.Length; s++) Set(part.sliders[s], part.presets[index][s]);
            SetPreset(part.id, index);
        }
    }
}
