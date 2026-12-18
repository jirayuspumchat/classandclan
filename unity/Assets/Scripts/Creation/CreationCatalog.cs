using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// รายการตัวเลือกทั้งหมดของหน้าสร้างตัวละคร ชื่อที่ผู้เล่นเห็นอยู่ในไฟล์ภาษา คีย์ cc.{หมวด}.{id}
    /// ไฟล์ภาษา: Resources/Localization/{code}/creation.json
    /// </summary>
    public static class CreationCatalog
    {
        // ---------- ข้อมูลสังเขป ----------

        public static readonly string[] Regions = { "central", "north", "northeast", "east", "west", "south" };

        // จังหวัด 77 จังหวัด แบ่งตาม 6 ภาค (การแบ่งภาคของราชบัณฑิตยสถาน)
        public static readonly (string id, string region)[] Provinces =
        {
            ("bangkok","central"),("ang_thong","central"),("ayutthaya","central"),("chai_nat","central"),("lopburi","central"),
            ("nakhon_nayok","central"),("nakhon_pathom","central"),("nakhon_sawan","central"),("nonthaburi","central"),("pathum_thani","central"),
            ("phetchabun","central"),("phichit","central"),("phitsanulok","central"),("samut_prakan","central"),("samut_sakhon","central"),
            ("samut_songkhram","central"),("saraburi","central"),("sing_buri","central"),("sukhothai","central"),("suphan_buri","central"),
            ("uthai_thani","central"),("kamphaeng_phet","central"),
            ("chiang_mai","north"),("chiang_rai","north"),("lampang","north"),("lamphun","north"),("mae_hong_son","north"),
            ("nan","north"),("phayao","north"),("phrae","north"),("uttaradit","north"),
            ("amnat_charoen","northeast"),("bueng_kan","northeast"),("buri_ram","northeast"),("chaiyaphum","northeast"),("kalasin","northeast"),
            ("khon_kaen","northeast"),("loei","northeast"),("maha_sarakham","northeast"),("mukdahan","northeast"),("nakhon_phanom","northeast"),
            ("nakhon_ratchasima","northeast"),("nong_bua_lamphu","northeast"),("nong_khai","northeast"),("roi_et","northeast"),("sakon_nakhon","northeast"),
            ("si_sa_ket","northeast"),("surin","northeast"),("ubon_ratchathani","northeast"),("udon_thani","northeast"),("yasothon","northeast"),
            ("chachoengsao","east"),("chanthaburi","east"),("chonburi","east"),("prachinburi","east"),("rayong","east"),("sa_kaeo","east"),("trat","east"),
            ("kanchanaburi","west"),("phetchaburi","west"),("prachuap_khiri_khan","west"),("ratchaburi","west"),("tak","west"),
            ("chumphon","south"),("krabi","south"),("nakhon_si_thammarat","south"),("narathiwat","south"),("pattani","south"),
            ("phang_nga","south"),("phatthalung","south"),("phuket","south"),("ranong","south"),("satun","south"),
            ("songkhla","south"),("surat_thani","south"),("trang","south"),("yala","south"),
        };

        // เพศกำเนิด: เลือกได้แค่ชายหรือหญิง เลือกแล้วค่อยมีแถว LGBTQ+ ให้เลือกเพิ่ม (ไม่บังคับ)
        // ตัวละครที่เลือก LGBTQ+ นับเป็น ชาย (LGBTQ+) หรือ หญิง (LGBTQ+) ตามเพศกำเนิด (CharacterData.GenderGroup)
        public static readonly string[] Genders = { "male", "female" };
        public static readonly string[] LgbtqOptions =
        {
            "gay", "lesbian", "bisexual", "pansexual", "asexual", "trans_woman", "trans_man", "nonbinary",
            "genderfluid", "genderqueer", "agender", "bigender", "intersex", "queer", "questioning",
        };

        /// <summary>
        /// ข้อมูล LGBTQ+ ไว้ใช้กับเหตุการณ์ในอนาคต
        /// kind: orientation = รสนิยมทางเพศ · identity = เพศสภาพ · body = ลักษณะทางกาย · umbrella = คำเรียกรวม
        /// birthSex: เพศกำเนิดที่เลือกตัวเลือกนี้ได้ ("" = ได้ทั้งชายและหญิง)
        /// </summary>
        public static readonly Dictionary<string, (string kind, string birthSex)> LgbtqInfo = new Dictionary<string, (string, string)>
        {
            ["gay"] = ("orientation", "male"),
            ["lesbian"] = ("orientation", "female"),
            ["bisexual"] = ("orientation", ""),
            ["pansexual"] = ("orientation", ""),
            ["asexual"] = ("orientation", ""),
            ["trans_woman"] = ("identity", "male"),
            ["trans_man"] = ("identity", "female"),
            ["nonbinary"] = ("identity", ""),
            ["genderfluid"] = ("identity", ""),
            ["genderqueer"] = ("identity", ""),
            ["agender"] = ("identity", ""),
            ["bigender"] = ("identity", ""),
            ["intersex"] = ("body", ""),
            ["queer"] = ("umbrella", ""),
            ["questioning"] = ("umbrella", ""),
        };

        /// <summary>ตัวเลือก LGBTQ+ ที่ใช้กับเพศกำเนิดนี้ได้ เรียงตาม LgbtqOptions</summary>
        public static IEnumerable<string> LgbtqFor(string birthSex) =>
            LgbtqOptions.Where(id => LgbtqInfo[id].birthSex == "" || LgbtqInfo[id].birthSex == birthSex);
        // สีหลัก 3 สีจากธงของแต่ละเพศ เรียงบนลงล่าง (ใช้กับแถวในหน้าต่างเลือก และช่องเพศที่เลือกแล้ว)
        // queer กับ questioning ไม่มีธงที่ใช้กันเป็นมาตรฐานเดียว เป็นสีที่เลือกเองชั่วคราว
        public static readonly Dictionary<string, string[]> LgbtqFlags = new Dictionary<string, string[]>
        {
            ["gay"] = new[] { "#26CEAA", "#FFFFFF", "#5049CC" },
            ["lesbian"] = new[] { "#D52D00", "#FFFFFF", "#A30262" },
            ["bisexual"] = new[] { "#D60270", "#9B4F96", "#0038A8" },
            ["pansexual"] = new[] { "#FF218C", "#FFD800", "#21B1FF" },
            ["asexual"] = new[] { "#000000", "#A3A3A3", "#800080" },
            ["trans_woman"] = new[] { "#5BCEFA", "#FFFFFF", "#F5A9B8" },
            ["trans_man"] = new[] { "#5BCEFA", "#FFFFFF", "#F5A9B8" },
            ["nonbinary"] = new[] { "#FCF434", "#9C59D1", "#2C2C2C" },
            ["genderfluid"] = new[] { "#FF76A4", "#C011D7", "#2F3CBE" },
            ["genderqueer"] = new[] { "#B57EDC", "#FFFFFF", "#4A8123" },
            ["agender"] = new[] { "#000000", "#FFFFFF", "#B8F483" },
            ["bigender"] = new[] { "#C479A2", "#D6C7E8", "#6D82D1" },
            ["intersex"] = new[] { "#FFD800", "#7902AA", "#FFD800" },
            ["queer"] = new[] { "#00A3E8", "#B5E8B5", "#FF6F9F" },
            ["questioning"] = new[] { "#E40303", "#FFED00", "#004DFF" },
        };

        public static readonly string[] Pronouns = { "he", "she", "they" };
        // สรรพนามที่ผู้เล่นพิมพ์เอง: pronoun = "custom" แล้วเก็บคำไว้ใน CharacterData.customPronoun
        public const string CustomPronoun = "custom";
        public const int CustomPronounMax = 20;

        // ศาสนาหลัก พุทธอยู่แรกและเด่นที่สุด · ศาสนาอื่นอยู่ในหน้าต่าง "ศาสนาอื่น"
        public static readonly string[] MainReligions = { "buddhism", "christianity", "islam", "sikhism", "hinduism", "bacon", "none" };
        // สีประจำศาสนาตอนช่องนั้นถูกเลือก (ไม่มีในรายการ = น้ำเงินดำตามปกติ เช่น ไม่นับถือ และศาสนาอื่น)
        public static readonly Dictionary<string, string> ReligionColors = new Dictionary<string, string>
        {
            ["buddhism"] = "#F4B400",       // เหลืองทองแบบธงพระพุทธศาสนา
            ["christianity"] = "#6D4BA8",   // ม่วงแบบสีพิธีกรรม
            ["islam"] = "#0E8A4F",          // เขียว
            ["sikhism"] = "#1E5AA8",        // น้ำเงินแบบธงนิชานสาหิบ
            ["hinduism"] = "#F26B1D",       // หญ้าฝรั่น
            ["bacon"] = "#E06C75",          // สีเบคอน
        };

        public static readonly string[] OtherReligions =
            { "pastafarian", "jediism", "dudeism", "kopimism", "caodaism", "bahai", "tenrikyo", "rastafari", "zoroastrianism", "jainism" };

        // ศาสนากับเพศทางเลือก: คนรอบตัวที่นับถือศาสนานี้เคร่งเรื่อง LGBTQ+ แค่ไหน ไว้ใช้กับเหตุการณ์ในอนาคต
        // 0 = เปิดกว้าง · 1 = แล้วแต่คน · 2 = เคร่ง · ศาสนาที่ไม่มีในรายการ = 1
        // ค่าทั้งหมด Claude เสนอ ผู้ออกแบบให้ใช้ไปก่อน (2026-11-10 #262) ปรับได้ภายหลัง
        public const int LgbtqStrictOpen = 0;
        public const int LgbtqStrictMixed = 1;
        public const int LgbtqStrictStrict = 2;
        public static readonly Dictionary<string, int> ReligionLgbtqStrictness = new Dictionary<string, int>
        {
            ["buddhism"] = LgbtqStrictMixed,
            ["christianity"] = LgbtqStrictMixed,
            ["islam"] = LgbtqStrictStrict,
            ["sikhism"] = LgbtqStrictMixed,
            ["hinduism"] = LgbtqStrictMixed,
            ["bacon"] = LgbtqStrictOpen,
            ["none"] = LgbtqStrictOpen,
            ["pastafarian"] = LgbtqStrictOpen,
            ["jediism"] = LgbtqStrictOpen,
            ["dudeism"] = LgbtqStrictOpen,
            ["kopimism"] = LgbtqStrictOpen,
            ["caodaism"] = LgbtqStrictMixed,
            ["bahai"] = LgbtqStrictStrict,
            ["tenrikyo"] = LgbtqStrictMixed,
            ["rastafari"] = LgbtqStrictStrict,
            ["zoroastrianism"] = LgbtqStrictMixed,
            ["jainism"] = LgbtqStrictMixed,
        };

        public static int LgbtqStrictnessOf(string religion) =>
            ReligionLgbtqStrictness.TryGetValue(religion ?? "", out int v) ? v : LgbtqStrictMixed;

        public static readonly string[] FamilyMembers = { "father", "mother", "sister", "relative" };

        // อาชีพ 50 อย่าง: id กับระดับรายได้ตั้งต้น (1 น้อยมาก ถึง 5 สูงมาก · 0 = ไม่มีรายได้)
        public static readonly (string id, int income)[] Jobs =
        {
            ("teacher",3),("teacher_here",3),("business_owner",4),("merchant",2),("shop_owner",3),
            ("civil_servant",3),("police",3),("local_politician",4),("soldier",3),("doctor",5),
            ("nurse",3),("pharmacist",4),("dentist",5),("engineer",4),("programmer",4),
            ("accountant",3),("lawyer",4),("office_worker",3),("bank_staff",3),("factory_worker",2),
            ("farmer",1),("fisher",1),("laborer",1),("mechanic",2),("construction",1),
            ("rider",2),("taxi_driver",2),("motorbike_taxi",1),("store_staff",1),("cook",2),
            ("restaurant_owner",3),("barber",2),("designer",3),("artist",2),("musician",2),
            ("influencer",3),("journalist",3),("pilot",5),("flight_attendant",4),("lecturer",4),
            ("scientist",4),("architect",4),("vet",4),("tour_guide",2),("hotel_staff",2),
            ("athlete",3),("security_guard",1),("homemaker",0),("unemployed",0),("student",0),
        };

        public static int JobIncome(string id) => Jobs.FirstOrDefault(j => j.id == id).income;

        // ฐานะครอบครัว 5 ระดับ → ค่าขนมต่อสัปดาห์ (B-player #9 · ตัวเลขยังเป็นข้อเสนอ)
        public static readonly int[] Allowance = { 250, 400, 600, 1000, 2500 };

        // ---------- รูปลักษณ์: 9 ส่วน แต่ละส่วนมี Preset 3 แบบ และแถบเลื่อน ----------

        public class Part
        {
            public string id;
            public string[] sliders;          // ชื่อค่าใน Looks
            public float[][] presets;         // ค่าของแต่ละ Preset ตามลำดับ sliders
            public string[] presetIds;
        }

        public static readonly Part[] Parts =
        {
            new Part { id = "skin", sliders = new[] { "skinTone", "skinWarm" },
                presetIds = new[] { "light", "medium", "dark" },
                presets = new[] { new[] { 0.15f, 0.5f }, new[] { 0.45f, 0.55f }, new[] { 0.8f, 0.5f } } },
            new Part { id = "face", sliders = new[] { "faceWidth", "chin", "cheek" },
                presetIds = new[] { "round", "oval", "square" },
                presets = new[] { new[] { 0.6f, 0.15f, 0.8f }, new[] { 0.4f, 0.65f, 0.4f }, new[] { 0.65f, 0.3f, 0.3f } } },
            // สีตาเลือกจากแถวสี (EyeColors) ไม่ใช่แถบเลื่อน
            new Part { id = "eyes", sliders = new[] { "eyeSize", "eyeGap", "eyeOpen", "eyeTilt" },
                presetIds = new[] { "big", "narrow", "sweet" },
                presets = new[] { new[] { 0.8f, 0.5f, 0.85f, 0.5f }, new[] { 0.45f, 0.5f, 0.3f, 0.7f }, new[] { 0.65f, 0.45f, 0.6f, 0.25f } } },
            new Part { id = "brows", sliders = new[] { "browThick", "browArch", "browHeight" },
                presetIds = new[] { "bold", "thin", "arched" },
                presets = new[] { new[] { 0.85f, 0.3f, 0.5f }, new[] { 0.2f, 0.4f, 0.5f }, new[] { 0.5f, 0.9f, 0.6f } } },
            new Part { id = "nose", sliders = new[] { "noseSize", "noseHeight", "noseShape" },
                presetIds = new[] { "small", "high", "round" },
                presets = new[] { new[] { 0.3f, 0.5f, 0.1f }, new[] { 0.6f, 0.45f, 0.5f }, new[] { 0.55f, 0.55f, 0.9f } } },
            new Part { id = "mouth", sliders = new[] { "mouthWidth", "smile", "lips" },
                presetIds = new[] { "smile", "neutral", "grin" },
                presets = new[] { new[] { 0.5f, 0.6f, 0.3f }, new[] { 0.45f, 0.3f, 0.3f }, new[] { 0.7f, 0.95f, 0.4f } } },
            new Part { id = "marks", sliders = new[] { "blush", "freckles", "mole" },
                presetIds = new[] { "clean", "rosy", "freckled" },
                presets = new[] { new[] { 0f, 0f, 0f }, new[] { 0.8f, 0f, 0f }, new[] { 0.3f, 0.8f, 0f } } },
            new Part { id = "build", sliders = new[] { "shoulders", "chubby" },
                presetIds = new[] { "slim", "fit", "chubby" },
                presets = new[] { new[] { 0.3f, 0.1f }, new[] { 0.55f, 0.35f }, new[] { 0.6f, 0.9f } } },
            new Part { id = "height", sliders = new[] { "height" },
                presetIds = new[] { "short", "average", "tall" },
                presets = new[] { new[] { 0.2f }, new[] { 0.5f }, new[] { 0.85f } } },
        };

        // หน้าในเมนูแท็บรูปลักษณ์: id หน้า (ชื่อ cc.part.{id}) กับส่วนที่อยู่ในหน้านั้น
        // แต่ละส่วนเป็นกรอบแบบทรงผม: แถวภาพตัวอย่าง Preset แล้วปุ่มปรับแต่งกางแถบเลื่อน
        public static readonly (string id, string[] parts)[] LookPages =
        {
            ("skin", new[] { "skin" }),
            ("face", new[] { "face" }),
            ("features", new[] { "eyes", "brows", "nose", "mouth", "marks" }),
            ("body", new[] { "build", "height" }),   // หุ่นและส่วนสูง: หน้าเดียว 2 กรอบแยกกัน
        };

        // สีตา: สีธรรมชาติ แล้วตามด้วยสีแฟนซีที่ผิดระเบียบ (เหมือนใส่คอนแทคเลนส์สี)
        public static readonly (string id, string hex, bool breaksRule)[] EyeColors =
        {
            ("black","#2B1D16",false),("dark_brown","#4A2F20",false),("brown","#7A4E2C",false),("hazel","#8A6A35",false),
            ("green","#4E7A58",false),("gray","#6F7F8C",false),("blue","#3C78C8",false),
            ("purple","#7A4FC0",true),("red","#B3282E",true),("gold","#D4A017",true),
        };

        // สีริมฝีปาก: แถบเลื่อน "lips" คุมว่าสีชัดแค่ไหน · สีจัดผิดระเบียบ
        public static readonly (string id, string hex, bool breaksRule)[] LipColors =
        {
            ("natural","#D9777F",false),("pink","#F08BA0",false),("coral","#F2836B",false),("nude","#C98973",false),
            ("red","#D7263D",true),("berry","#8E2C5A",true),
        };

        // สีปากผิดระเบียบนับเมื่อสีชัดเกินค่านี้ (แถบ lips)
        public const float LipRuleMin = 0.15f;

        public const int HeightMinCm = 140;
        public const int HeightMaxCm = 175;

        // ---------- การแต่งกาย ----------

        // ทรงผม: id กับผิดระเบียบหรือไม่
        public static readonly (string id, bool breaksRule)[] HairStyles =
        {
            ("buzz",false),("crew",false),("twoblock",false),("earbob",false),("bangs_bob",false),
            ("ponytail",false),("braids",false),("bun",false),("curly",false),("long_loose",true),
            ("side_part",false),("side_fringe",false),("french_crop",false),("caesar",false),("ivy_league",false),
            ("short_quiff",false),("soft_spikes",false),("short_curtains",false),("short_waves",false),("cowlick",false),
        };

        public static readonly string[] ShortStudentHair =
            { "side_part", "side_fringe", "french_crop", "caesar", "ivy_league", "short_quiff", "soft_spikes", "short_curtains", "short_waves", "cowlick" };

        // แถบปรับทรงผม (กางใต้แถวทรงผม): ค่า 0–1 กลาง 0.5 = ทรงตั้งต้น · แต่ละทรงจำค่าแยกกัน
        // แถบกลาง length volume backVolume bangs part มีเฉพาะทรงที่ใช้ได้ · แถบเฉพาะทรง tieHeight bunSize braidSize curl
        // volume = ฟูรอบหัว (ยอดหัวกับข้างศีรษะ) · backVolume = ฟูด้านหลัง (ผมข้างล่างถึงหลังคอ) มีเฉพาะทรงที่มีผมห้อยด้านหลัง
        public static readonly Dictionary<string, string[]> HairSliders = new Dictionary<string, string[]>
        {
            ["buzz"] = new[] { "length", "bangs" },
            ["crew"] = new[] { "length", "volume", "bangs", "part" },
            ["twoblock"] = new[] { "length", "volume", "bangs", "part" },
            ["earbob"] = new[] { "length", "volume", "backVolume", "bangs" },
            ["bangs_bob"] = new[] { "length", "volume", "backVolume", "bangs" },
            ["ponytail"] = new[] { "length", "volume", "backVolume", "bangs", "part", "tieHeight" },
            ["braids"] = new[] { "length", "volume", "backVolume", "bangs", "braidSize" },
            ["bun"] = new[] { "volume", "bangs", "part", "bunSize" },
            ["curly"] = new[] { "length", "volume", "backVolume", "curl" },
            ["long_loose"] = new[] { "length", "volume", "backVolume", "bangs", "part" },
            ["side_part"] = new[] { "length", "sideLength", "part", "volume" },
            ["side_fringe"] = new[] { "length", "sideLength", "sweep", "bangs" },
            ["french_crop"] = new[] { "length", "sideLength", "bangs", "texture" },
            ["caesar"] = new[] { "length", "sideLength", "bangs", "fringeCurve" },
            ["ivy_league"] = new[] { "length", "sideLength", "part", "volume" },
            ["short_quiff"] = new[] { "length", "sideLength", "lift", "sweep" },
            ["soft_spikes"] = new[] { "length", "sideLength", "lift", "texture" },
            ["short_curtains"] = new[] { "length", "volume", "part", "partWidth", "bangs" },
            ["short_waves"] = new[] { "length", "sideLength", "curl", "volume" },
            ["cowlick"] = new[] { "length", "sideLength", "part", "lift", "sweep" },
        };

        // ความยาวผมเกินค่านี้ผิดระเบียบ · ทรงที่ไม่มีในรายการไม่ผิดเพราะความยาว
        // (ผมมัด หางม้า เปีย จุก ยาวได้ · ผมยาวปล่อยผิดระเบียบอยู่แล้ว · รองทรงสั้นยาวสุดก็ยังสั้น)
        public static readonly Dictionary<string, float> HairLengthLimit = new Dictionary<string, float>
        {
            ["crew"] = 0.8f, ["twoblock"] = 0.8f, ["earbob"] = 0.7f, ["bangs_bob"] = 0.8f, ["curly"] = 0.8f,
            ["side_part"] = 0.85f, ["side_fringe"] = 0.8f, ["french_crop"] = 0.9f, ["caesar"] = 0.9f,
            ["ivy_league"] = 0.9f, ["short_quiff"] = 0.85f, ["soft_spikes"] = 0.85f,
            ["short_curtains"] = 0.75f, ["short_waves"] = 0.85f, ["cowlick"] = 0.9f,
        };

        // ตัวกรองทรงผมในหน้าแต่งกาย (ทั้งหมด · ชาย · หญิง) · ทรงเดียวอยู่ได้ทั้งสองฝั่ง (ผมหยิกฟู)
        // ชุดเดียวกับที่ปุ่มสุ่มใช้ แต่ฝั่งหญิงมีผมยาวปล่อย (ผิดระเบียบ) เพิ่ม ปุ่มสุ่มไม่สุ่มทรงที่ผิดระเบียบ
        public static readonly string[] HairForMale =
            new[] { "buzz", "crew", "twoblock", "curly" }.Concat(ShortStudentHair).ToArray();
        public static readonly string[] HairForFemale =
            { "earbob", "bangs_bob", "ponytail", "braids", "bun", "curly", "long_loose" };

        public static IEnumerable<string> HairFor(string filter)
        {
            foreach (var h in HairStyles)
                if (filter == "male" ? HairForMale.Contains(h.id) : filter == "female" ? HairForFemale.Contains(h.id) : true)
                    yield return h.id;
        }

        // สีผมที่เลือกได้ในหน้าสร้างตัวละคร: 3 สีโทนดำ + กำหนดสีเอง (เก็บใน hairColor เป็นรหัสสี "#RRGGBB")
        // สีอื่นในตาราง HairColors ใช้ค้นหาสีของตัวละครที่เซฟไว้เดิมเท่านั้น
        public static readonly string[] HairPresetColors = { "black", "dark_brown", "charcoal" };

        public static readonly (string id, string hex, bool breaksRule)[] HairColors =
        {
            ("black","#1F1A17",false),("dark_brown","#3B2A20",false),("charcoal","#3C3C42",false),("brown","#5A3B28",false),
            ("blonde","#D9A441",true),("pink","#E58FB0",true),("blue","#5E8FD0",true),("silver","#B8BCC4",true),("red","#A8322D",true),
        };

        // สีผมที่กำหนดเองผิดระเบียบเมื่อสว่างเกินหรือสดเกิน (ดูตัวเลขใน CreationRules.HairColorBreaks)
        // 💡 ตัวเลขนี้ Claude ตั้งเอง ปรับได้ · ทุกสีใน HairColors ที่เคยผิดระเบียบยังผิด ที่เคยไม่ผิดยังไม่ผิด
        public const float HairRuleMaxBrightness = 0.42f;
        public const float HairRuleMaxChroma = 0.26f;

        /// <summary>รหัสสี "#RRGGBB" ของ hairColor ที่เป็น id สีในตารางหรือเป็นรหัสสีอยู่แล้ว</summary>
        public static string HairHex(string idOrHex)
        {
            if (!string.IsNullOrEmpty(idOrHex) && idOrHex[0] == '#') return idOrHex;
            foreach (var h in HairColors)
                if (h.id == idOrHex) return h.hex;
            return HairColors[0].hex;
        }

        // ช่องเครื่องประดับ: แต่ละช่องเลือกได้ทีละอย่าง ตัวแรกคือไม่มี
        public static readonly (string slot, (string id, bool breaksRule)[] items)[] AccessorySlots =
        {
            ("head", new[] { ("none",false),("hijab",false),("kopiah",false),("patka",false),("headband",false),("hairclip",false) }),
            ("glasses", new[] { ("none",false),("square",false),("round",false) }),
            ("neck", new[] { ("none",false),("amulet",false),("cross",false),("mala",false) }),
            ("ears", new[] { ("none",false),("studs",false),("hoops",true) }),
        };

        // ---------- ปรับแต่งเครื่องประดับกับเสื้อกันหนาว (#257): สี + ขนาด ----------
        // เสื้อนักเรียนไม่มีปรับแต่ง (เสื้อขาวตามระเบียบ) · สีกับขนาดไม่มีผลกับระเบียบ

        public static readonly string[] TunableSlots = { "head", "glasses", "neck", "ears", "sweater" };

        // สีที่แตะเลือกได้ (ชื่อ cc.itemColor.{id}) · สีนอกจากนี้กำหนดเองเป็นรหัสสี
        public static readonly (string id, string hex)[] ItemPalette =
        {
            ("white","#F7F7F4"),("black","#1F1F1F"),("charcoal","#6B7280"),("gray","#8E949C"),("navy","#1F2D5C"),
            ("blue","#2F6FDB"),("maroon","#7F1D1D"),("brown","#7A4E2D"),("gold","#C99A2E"),("silver","#A9AEB6"),("yellow","#F2C94C"),
        };

        // แถวสีของแต่ละช่อง (สีตั้งต้นของทุกชิ้นในช่องอยู่ในแถวนี้)
        public static readonly Dictionary<string, string[]> SlotPalette = new Dictionary<string, string[]>
        {
            ["head"] = new[] { "white", "black", "navy", "maroon", "gray", "yellow" },
            ["glasses"] = new[] { "black", "brown", "navy", "silver", "gold" },
            ["neck"] = new[] { "gold", "silver", "brown", "black" },
            ["ears"] = new[] { "gold", "silver", "black", "white" },
            ["sweater"] = new[] { "navy", "gray", "charcoal", "blue", "black", "maroon", "brown" },
        };

        // สีตั้งต้นของแต่ละชิ้น (ใกล้สีที่วาดไว้เดิม) · key "{ช่อง}.{ของ}"
        static readonly Dictionary<string, string> ItemDefaults = new Dictionary<string, string>
        {
            ["head.hijab"] = "white", ["head.kopiah"] = "white", ["head.patka"] = "navy",
            ["head.headband"] = "navy", ["head.hairclip"] = "yellow",
            ["glasses.square"] = "black", ["glasses.round"] = "black",
            ["neck.amulet"] = "gold", ["neck.cross"] = "silver", ["neck.mala"] = "brown",
            ["ears.studs"] = "gold", ["ears.hoops"] = "gold",
            ["sweater.cardigan"] = "navy", ["sweater.sweater"] = "gray", ["sweater.track_jacket"] = "blue", ["sweater.hoodie"] = "charcoal",
        };

        public static string ItemDefaultColor(string slot, string id) =>
            ItemDefaults.TryGetValue(slot + "." + id, out var c) ? c : "black";

        /// <summary>รหัสสี "#RRGGBB" ของ id ใน ItemPalette หรือรหัสสีอยู่แล้ว</summary>
        public static string ItemHex(string idOrHex)
        {
            if (!string.IsNullOrEmpty(idOrHex) && idOrHex[0] == '#') return idOrHex;
            foreach (var c in ItemPalette)
                if (c.id == idOrHex) return c.hex;
            return "#1F1F1F";
        }

        /// <summary>รหัสสีตา: id ใน EyeColors หรือรหัสสีที่กำหนดเอง</summary>
        public static string EyeHex(string idOrHex)
        {
            if (!string.IsNullOrEmpty(idOrHex) && idOrHex[0] == '#') return idOrHex;
            foreach (var e in EyeColors)
                if (e.id == idOrHex) return e.hex;
            return "#4A2F20";
        }

        // สีตาที่กำหนดเองไม่ผิดระเบียบเมื่อใกล้สีตาธรรมชาติสีใดสีหนึ่ง (ระยะ RGB 0–1 ไม่เกินค่านี้) · ไกลกว่า = เหมือนใส่คอนแทคเลนส์สี
        // 💡 ตัวเลขนี้ Claude ตั้งเอง ปรับได้
        public const float EyeRuleMaxDistance = 0.12f;

        public static readonly string[] ButtonShirts = { "shirt_short", "shirt_long" };
        public static readonly string[] SailorShirts = { "sailor_short", "sailor_long" };
        public static readonly string[] Shirts = ButtonShirts.Concat(SailorShirts).ToArray();
        public static readonly (string id, bool breaksRule)[] Sweaters =
            { ("none",false),("cardigan",false),("sweater",false),("track_jacket",false),("hoodie",true) };

        // ---------- ลักษณะนิสัย ----------

        public static readonly string[] TraitCategories = { "social", "study", "mind", "moral", "life" };

        // 100 นิสัย 5 หมวด หมวดละ 20 · 12 นิสัยแรกตาม B-player #8 มีผลเป็นตัวเลข (Core)
        public static readonly Dictionary<string, string[]> TraitsByCategory = new Dictionary<string, string[]>
        {
            ["social"] = new[] { "shy","confident","talkative","listener","loyal_bro","sociable","loner","funny","serious","considerate",
                                 "expressive","leader","follower","gossip","secret_keeper","clingy","cold","kind","competitive","compromising" },
            ["study"] = new[] { "nerd","diligent","lazy","good_memory","forgetful","observant","curious","attentive","procrastinator","planner",
                                "impulsive","short_focus","meticulous","careless","quick_witted","slow_steady","hands_on","theorist","perfectionist","team_player" },
            ["mind"] = new[] { "anxious","calm","hot_headed","good_mood","sensitive_feelings","optimist","pessimist","emotional","steady","jumpy",
                               "brave","timid","patient","easily_bored","cheerful","quiet","grumpy","easygoing","overthinker","resilient" },
            ["moral"] = new[] { "honest","sly","fair","selfish","selfless","promise_keeper","rule_follower","rule_breaker","humble","show_off",
                                "grateful","clannish","idealist","pragmatic","jealous","forgiving","grudge","thrifty","big_spender","volunteer" },
            ["life"] = new[] { "sleepyhead","hyper","good_looking","social_media","animal_lover","foodie","health_nut","gamer","bookworm","fashionista",
                               "artsy","music_lover","sporty","homebody","traveler","superstitious","series_addict","home_cook","nature_lover","techie" },
        };

        // Presentation groups only: trait IDs, category membership and gameplay rules stay unchanged.
        public static readonly Dictionary<string, (string id, string[] items)[]> TraitGroups =
            new Dictionary<string, (string id, string[] items)[]>
        {
            ["social"] = new[] {
                ("company", new[] { "shy", "confident", "sociable", "loner" }),
                ("expression", new[] { "talkative", "listener", "expressive", "funny", "serious" }),
                ("relationships", new[] { "loyal_bro", "considerate", "clingy", "cold", "kind", "gossip", "secret_keeper" }),
                ("group_role", new[] { "leader", "follower", "competitive", "compromising" })
            },
            ["study"] = new[] {
                ("motivation", new[] { "nerd", "diligent", "lazy", "attentive", "procrastinator" }),
                ("learning", new[] { "good_memory", "forgetful", "observant", "curious", "short_focus" }),
                ("work_style", new[] { "planner", "impulsive", "meticulous", "careless", "perfectionist" }),
                ("problem_solving", new[] { "quick_witted", "slow_steady", "hands_on", "theorist", "team_player" })
            },
            ["mind"] = new[] {
                ("feelings", new[] { "anxious", "calm", "hot_headed", "sensitive_feelings", "emotional", "steady" }),
                ("outlook", new[] { "optimist", "pessimist", "easygoing", "overthinker" }),
                ("courage", new[] { "jumpy", "brave", "timid", "patient", "resilient" }),
                ("mood", new[] { "good_mood", "easily_bored", "cheerful", "quiet", "grumpy" })
            },
            ["moral"] = new[] {
                ("integrity", new[] { "honest", "sly", "fair", "promise_keeper", "rule_follower", "rule_breaker" }),
                ("giving", new[] { "selfish", "selfless", "grateful", "clannish", "volunteer" }),
                ("beliefs", new[] { "humble", "show_off", "idealist", "pragmatic" }),
                ("attachment", new[] { "jealous", "forgiving", "grudge", "thrifty", "big_spender" })
            },
            ["life"] = new[] {
                ("daily_life", new[] { "sleepyhead", "hyper", "health_nut", "homebody", "traveler" }),
                ("entertainment", new[] { "social_media", "gamer", "bookworm", "series_addict", "techie" }),
                ("interests", new[] { "artsy", "music_lover", "sporty", "animal_lover", "nature_lover" }),
                ("preferences", new[] { "good_looking", "foodie", "fashionista", "superstitious", "home_cook" })
            }
        };

        public static IEnumerable<string> AllTraits => TraitCategories.SelectMany(c => TraitsByCategory[c]);

        // นิสัยที่มีผลเป็นตัวเลข (B-player #8)
        public static readonly HashSet<string> CoreTraits = new HashSet<string>
            { "sleepyhead","hyper","nerd","good_looking","talkative","shy","sly","honest","anxious","loyal_bro","social_media","good_memory" };

        // คู่ที่เลือกพร้อมกันไม่ได้
        public static readonly (string a, string b)[] Opposites =
        {
            ("shy","confident"),("shy","expressive"),("sociable","loner"),("leader","follower"),("gossip","secret_keeper"),("kind","cold"),
            ("competitive","compromising"),("diligent","lazy"),("diligent","procrastinator"),("good_memory","forgetful"),("planner","impulsive"),
            ("meticulous","careless"),("quick_witted","slow_steady"),("hands_on","theorist"),("calm","hot_headed"),("anxious","calm"),
            ("anxious","easygoing"),("optimist","pessimist"),("emotional","steady"),("brave","timid"),("patient","easily_bored"),
            ("cheerful","quiet"),("good_mood","grumpy"),("easygoing","overthinker"),("honest","sly"),("selfish","selfless"),("selfish","volunteer"),
            ("rule_follower","rule_breaker"),("humble","show_off"),("forgiving","grudge"),("thrifty","big_spender"),("sleepyhead","hyper"),
            ("homebody","traveler"),("idealist","pragmatic"),
        };

        public const int MinTraits = 3;
        public const int MaxTraits = 15;

        public static readonly string[] Zodiac =
            { "capricorn","aquarius","pisces","aries","taurus","gemini","cancer","leo","virgo","libra","scorpio","sagittarius" };

        public static readonly string[] Mbti =
            { "INTJ","INTP","ENTJ","ENTP","INFJ","INFP","ENFJ","ENFP","ISTJ","ISFJ","ESTJ","ESFJ","ISTP","ISFP","ESTP","ESFP" };

        public static readonly string[] BloodTypes = { "A", "B", "AB", "O" };

        // ชุดนิสัยตั้งต้นสำหรับแนวทางนิสัย เลือกใช้ได้ทีละแนวทาง และปรับนิสัยต่อเองได้
        public static readonly Dictionary<string, string[]> ZodiacTraits = new Dictionary<string, string[]>
        {
            // เรียงจากนิสัยเด่นที่สุดก่อน ราศีละ 12 นิสัย ไม่มีคู่ตรงข้ามในชุดเดียวกัน
            ["aries"] = new[] { "hot_headed", "brave", "leader", "competitive", "confident", "impulsive",
                                "hyper", "quick_witted", "expressive", "honest", "sporty", "easily_bored" },
            ["taurus"] = new[] { "patient", "thrifty", "foodie", "steady", "slow_steady", "calm",
                                 "pragmatic", "promise_keeper", "homebody", "home_cook", "music_lover", "nature_lover" },
            ["gemini"] = new[] { "talkative", "easily_bored", "sociable", "curious", "quick_witted", "funny",
                                 "expressive", "gossip", "social_media", "short_focus", "impulsive", "traveler" },
            ["cancer"] = new[] { "emotional", "grateful", "homebody", "sensitive_feelings", "considerate", "kind",
                                 "clingy", "loyal_bro", "listener", "home_cook", "good_memory", "clannish" },
            ["leo"] = new[] { "confident", "leader", "show_off", "expressive", "brave", "cheerful",
                              "competitive", "sociable", "good_looking", "fashionista", "loyal_bro", "big_spender" },
            ["virgo"] = new[] { "meticulous", "perfectionist", "observant", "planner", "diligent", "attentive",
                                "nerd", "overthinker", "rule_follower", "health_nut", "humble", "considerate" },
            ["libra"] = new[] { "compromising", "fair", "fashionista", "sociable", "considerate", "listener",
                                "team_player", "good_looking", "artsy", "music_lover", "overthinker", "good_mood" },
            ["scorpio"] = new[] { "secret_keeper", "grudge", "steady", "observant", "jealous", "loyal_bro",
                                  "quiet", "resilient", "brave", "serious", "diligent", "clannish" },
            ["sagittarius"] = new[] { "traveler", "optimist", "funny", "curious", "honest", "easygoing",
                                      "cheerful", "sociable", "sporty", "idealist", "impulsive", "easily_bored" },
            ["capricorn"] = new[] { "diligent", "serious", "planner", "patient", "promise_keeper", "rule_follower",
                                    "thrifty", "pragmatic", "resilient", "steady", "competitive", "leader" },
            ["aquarius"] = new[] { "idealist", "curious", "rule_breaker", "theorist", "quick_witted", "techie",
                                   "volunteer", "fair", "honest", "easygoing", "sociable", "bookworm" },
            ["pisces"] = new[] { "emotional", "artsy", "kind", "sensitive_feelings", "selfless", "forgiving",
                                 "considerate", "listener", "idealist", "music_lover", "superstitious", "sleepyhead" },
        };

        public static readonly Dictionary<char, string[]> MbtiLetterTraits = new Dictionary<char, string[]>
        {
            ['E'] = new[] { "sociable", "expressive" }, ['I'] = new[] { "loner", "quiet" },
            ['N'] = new[] { "curious", "theorist" }, ['S'] = new[] { "hands_on", "observant" },
            ['T'] = new[] { "serious", "fair" }, ['F'] = new[] { "kind", "emotional" },
            ['J'] = new[] { "planner", "rule_follower" }, ['P'] = new[] { "pragmatic", "impulsive" },
        };

        public static readonly Dictionary<string, string[]> BloodTraits = new Dictionary<string, string[]>
        {
            ["A"] = new[] { "meticulous", "anxious", "rule_follower" }, ["B"] = new[] { "impulsive", "cheerful", "curious" },
            ["O"] = new[] { "leader", "confident", "loyal_bro" }, ["AB"] = new[] { "curious", "cold", "artsy" },
        };

        // ---------- ชอบ ไม่ชอบ 6 หมวด ----------

        public static readonly string[] LikeCategories = { "food", "color", "style", "friend", "subject", "activity" };
        // Keep the category/data plumbing, but leave options and automatic results dormant
        // until the corresponding game systems and their catalogs are defined.
        public static readonly bool TasteOptionsEnabled = false;
        public const int MaxLikes = 3;

        public static readonly string[] Foods =
        {
            "chicken_rice","somtam","kaprao_pork","boat_noodles","pork_leg_rice","moo_kratha","shabu","fried_rice","fried_chicken","mango_sticky_rice",
            "bingsu","bubble_tea","spaghetti","pizza","sushi","beef_steak","mixed_veg","khao_mok_gai","roti","fruit",
        };
        public static readonly HashSet<string> PorkFoods = new HashSet<string> { "kaprao_pork", "boat_noodles", "pork_leg_rice", "moo_kratha" };
        public static readonly HashSet<string> BeefFoods = new HashSet<string> { "beef_steak" };
        public static readonly HashSet<string> VeggieFoods = new HashSet<string> { "mixed_veg", "fruit", "mango_sticky_rice", "somtam", "roti", "bingsu" };

        public static readonly (string id, string hex)[] Colors =
        {
            ("red","#E5484D"),("orange","#F08C2E"),("yellow","#F2C94C"),("green","#30A46C"),("sky","#5EB1EF"),("blue","#3E63DD"),
            ("purple","#8E4EC6"),("pink","#E93D82"),("brown","#8D6748"),("black","#1C1C1C"),("white","#FFFFFF"),("gray","#8B8D98"),
        };

        public static readonly string[] Styles =
        {
            "uniform_neat","streetwear","minimal","vintage","sporty","korean_cute","harajuku","thai_traditional","oversized","hoodie_style",
            "lots_of_jewelry","pastel","all_black","cosplay","brand_name",
        };

        public static readonly string[] Subjects =
        {
            "math","science","thai","english","social","history","health","pe","art","music",
            "dance","career","computer","chinese","guidance",
        };

        public static readonly string[] Activities =
        {
            "manga","gaming","football","basketball","swimming","drawing","singing","instrument","dancing","cooking",
            "movies","photography","making_clips","reading","gardening","pets","temple","volunteering","napping","coding",
        };

        public static string[] ItemsOf(string category)
        {
            switch (category)
            {
                case "food": return Foods;
                case "color": return Colors.Select(c => c.id).ToArray();
                case "style": return Styles;
                case "friend": return AllTraits.ToArray();
                case "subject": return Subjects;
                default: return Activities;
            }
        }

        public static string ItemKey(string category, string id) =>
            category == "friend" ? "cc.trait." + id : $"cc.{category}.{id}";

        // นิสัยที่ทำให้ระบบแนะนำของชอบ (+) และไม่ชอบ (−) · รูปแบบ หมวด.id
        public static readonly Dictionary<string, (string[] likes, string[] dislikes)> TraitTastes =
            new Dictionary<string, (string[], string[])>
        {
            ["nerd"] = (new[] { "subject.math", "subject.science", "activity.reading", "activity.coding", "style.uniform_neat" }, new[] { "subject.pe" }),
            ["sporty"] = (new[] { "subject.pe", "activity.football", "activity.basketball", "activity.swimming", "style.sporty" }, new[] { "activity.napping" }),
            ["sleepyhead"] = (new[] { "activity.napping", "color.gray" }, new[] { "subject.pe", "activity.football" }),
            ["hyper"] = (new[] { "activity.dancing", "activity.football", "color.orange" }, new[] { "activity.reading", "subject.guidance" }),
            ["foodie"] = (new[] { "food.moo_kratha", "food.shabu", "food.bingsu", "activity.cooking" }, new[] { "food.mixed_veg" }),
            ["health_nut"] = (new[] { "food.mixed_veg", "food.fruit", "activity.swimming" }, new[] { "food.fried_chicken", "food.bubble_tea" }),
            ["gamer"] = (new[] { "activity.gaming", "subject.computer", "style.hoodie_style" }, new[] { "subject.history" }),
            ["bookworm"] = (new[] { "activity.reading", "subject.thai", "subject.history" }, new[] { "activity.making_clips" }),
            ["fashionista"] = (new[] { "style.korean_cute", "style.streetwear", "style.brand_name", "color.pink" }, new[] { "style.uniform_neat" }),
            ["artsy"] = (new[] { "subject.art", "activity.drawing", "style.vintage", "color.purple" }, new[] { "subject.math" }),
            ["music_lover"] = (new[] { "subject.music", "activity.singing", "activity.instrument" }, new[] { "subject.math" }),
            ["social_media"] = (new[] { "activity.making_clips", "activity.photography", "style.korean_cute" }, new[] { "activity.reading" }),
            ["animal_lover"] = (new[] { "activity.pets", "color.brown" }, new[] { "food.beef_steak" }),
            ["home_cook"] = (new[] { "activity.cooking", "subject.career", "food.fried_rice" }, new string[0]),
            ["nature_lover"] = (new[] { "activity.gardening", "color.green", "food.fruit" }, new[] { "activity.gaming" }),
            ["techie"] = (new[] { "subject.computer", "activity.coding", "color.black" }, new[] { "subject.dance" }),
            ["series_addict"] = (new[] { "activity.movies", "food.bubble_tea" }, new[] { "activity.football" }),
            ["superstitious"] = (new[] { "activity.temple", "color.yellow" }, new string[0]),
            ["volunteer"] = (new[] { "activity.volunteering", "friend.kind" }, new[] { "friend.selfish" }),
            ["shy"] = (new[] { "activity.reading", "friend.listener", "style.minimal" }, new[] { "subject.dance", "friend.gossip" }),
            ["confident"] = (new[] { "activity.singing", "friend.expressive" }, new[] { "friend.timid" }),
            ["honest"] = (new[] { "friend.honest", "friend.promise_keeper" }, new[] { "friend.sly", "friend.gossip" }),
            ["sly"] = (new[] { "friend.quick_witted" }, new[] { "friend.rule_follower" }),
            ["loyal_bro"] = (new[] { "friend.loyal_bro", "friend.clannish" }, new[] { "friend.selfish" }),
            ["kind"] = (new[] { "friend.kind", "activity.volunteering" }, new[] { "friend.cold", "friend.show_off" }),
            ["funny"] = (new[] { "friend.funny", "activity.making_clips" }, new[] { "friend.grumpy" }),
            ["diligent"] = (new[] { "friend.diligent", "subject.math" }, new[] { "friend.lazy" }),
            ["lazy"] = (new[] { "activity.napping", "friend.easygoing" }, new[] { "friend.perfectionist", "subject.pe" }),
            ["rule_breaker"] = (new[] { "style.streetwear", "friend.rule_breaker" }, new[] { "style.uniform_neat", "friend.rule_follower" }),
            ["rule_follower"] = (new[] { "style.uniform_neat", "friend.rule_follower" }, new[] { "friend.rule_breaker" }),
            ["cheerful"] = (new[] { "color.yellow", "friend.cheerful" }, new[] { "friend.grumpy" }),
            ["quiet"] = (new[] { "style.minimal", "color.gray" }, new[] { "friend.talkative" }),
            ["show_off"] = (new[] { "style.brand_name", "style.lots_of_jewelry" }, new[] { "style.minimal" }),
            ["thrifty"] = (new[] { "food.chicken_rice", "style.minimal" }, new[] { "style.brand_name" }),
        };

        // ---------- อุดมการณ์ ----------

        public static readonly string[] Groups = { "nerd", "troll", "jock", "artist", "activist", "ordinary" };
        public const int GroupPoints = 10;

        public static readonly string[] Issues = { "clean", "safety", "fun", "grades", "freedom", "welfare" };
        public const int IssuePoints = 15;
        public const int IssueMin = 1;
        public const int IssueMax = 5;

        public const int QuizCount = 7;
        public const int QuizNeeded = 6;   // 80% ของ 7 ข้อ

        public static readonly string[] Parties = { "a", "b", "c" };
    }
}
