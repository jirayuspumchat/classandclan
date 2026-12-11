# Task Checklist — ปรับปรุง Card NPC 3 แถบ & ระบบกำเนิด NPC สมจริง

- [x] อ่านและวิเคราะห์โครงสร้างเดิม (`GameState`, `WorldGenerator`, `PeopleSystem`, `PeopleView`, `TurnEngine`, `LoadingScreen`, `Game.uss`, `game.json`)
- [x] จัดทำ `Plan.md` และ `Task.md`
- [x] **1. อัปเกรด Data Model (`GameState.cs`)**
  - [x] เพิ่ม `reserveStudents` และ `reserveTeachers` ใน `World`
  - [x] เพิ่ม `mbti`, `club`, `origin`, `reserveKind` ใน `Student`
  - [x] เพิ่ม `unlockedMask`, `lastTalkTurn`, `npcLogs` ใน `Relation`
- [x] **2. ปรับปรุงระบบกำเนิด NPC (`WorldGenerator.cs` & `LoadingScreen.cs`)**
  - [x] เพิ่ม `WorldGenerator.NewUniqueSeed` และอัปเดต `LoadingScreen` ให้สุ่มโลกใหม่ไม่ซ้ำทุกครั้งที่สร้างตัวละคร
  - [x] ป้องกันชื่อซ้ำทั้งโรงเรียน + ระบบ Deck Shuffle ชื่อ/ชื่อเล่น + ชื่อตามบริบทวัฒนธรรมและจังหวัด
  - [x] สุ่มนิสัย 4 อย่าง (จุดแข็ง/จุดอ่อนสมจริง) + MBTI + ชมรม ให้ครบทั้ง 3,600 คน
  - [x] สร้าง NPC สำรอง 120 นักเรียน + 6 ครู (`reserveStudents`, `reserveTeachers`) พร้อม `ActivateReserveStudent`
  - [x] ตั้งค่า `unlockedMask` เริ่มต้นสำหรับเพื่อนสนิท/คนรู้จักวันแรก
- [x] **3. ระบบจำลองชีวิต NPC, ข้อดี-ข้อเสีย, Interact และกิจกรรมรายวัน (`PeopleSystem.cs` & `TurnEngine.cs`)**
  - [x] แยกประเภทนิสัยเป็น ข้อดี (`Strengths`) และ ข้อเสีย (`Weaknesses`) พร้อมคำอธิบาย
  - [x] สร้างคำพูด/กิริยาประจำวันแบบมีชีวิตชีวา (`DailyQuoteOf`, `DailyStatusOf`)
  - [x] พัฒนาระบบ Interact จริง (`TryInteractStudent`, `TryInteractTeacher`) ปลดล็อกข้อมูลทีละด้านและบันทึกใน `npcLogs` + `feed`
  - [x] สร้างข้อมูลสรุปวันนี้และไทม์ไลน์กิจกรรม NPC (`NpcDailyStatsOf`, `BuildNpcActivityDays`)
  - [x] เพิ่ม `SimulateTurnEncounters` ใน `TurnEngine.Advance` ให้สุ่มบังเอิญค้นพบมุมใหม่ของ NPC ในแต่ละเทิร์น
- [x] **4. ปรับปรุง Card NPC UI/UX 3 แถบ (`PeopleView.cs` & `Game.uss`)**
  - [x] เอากรอบป้ายความรู้สึกออก เหลืออิโมจิ + ตัวอักษร และวางบรรทัดเดียวกับ ประเภทนักเรียน และ สถานะ
  - [x] เพิ่มแถบนำทาง 3 แถบ: `การกระทำ`, `ข้อมูลตัวละคร`, `กิจกรรม`
  - [x] สร้างเนื้อหาแต่ละแถบครบถ้วน (รวมปุ่มล็อกสำหรับแถบกิจกรรมเมื่อยังไม่ถึงระดับ `สนิท` และหน้าสรุปแบบหน้าแรกขนาดกะทัดรัดเมื่อปลดล็อกแล้ว)
- [x] **5. อัปเดต Localization ครบทั้ง 5 ภาษา (`game.json`)**
  - [x] เพิ่มคีย์ภาษา `th`, `en`, `id`, `zh-TW`, `fil` ครบทุกคีย์ ตรงกัน 100% และไม่มีอักขระ `·`
- [x] **6. ตรวจสอบความถูกต้อง**
  - [x] ตรวจไม่ให้มี `r-pill` หรือ `999` ใน `Game.uss`
  - [x] ตรวจสมดุล C#/USS, โครงสร้าง Flat JSON, ความครบถ้วนของคีย์ทั้ง 5 ภาษา และอัปเดต `Task.md`

---

## รอบปรับโฉม UI/UX แถบ "ข้อมูลตัวละคร" (ข้อดี-ข้อเสีย & อุดมการณ์)

- [x] อัปเดต `Plan.md` และ `Task.md` ตามดีไซน์ใหม่
- [x] **1. แยกกลุ่มคำอธิบายนิสัยให้ละเอียดและเห็นภาพ (`PeopleSystem.cs`)**
  - [x] แตกหมวด `pros.*` และ `cons.*` ใน `BuildTraitClassification` ให้ละเอียดขึ้นเพื่อไม่ให้ประโยคคำอธิบายซ้ำกันง่าย
- [x] **2. ปรับโครงสร้าง `ProConCard` และ `StanceRow` (`PeopleView.cs`)**
  - [x] เอาตัวเลขมุมหัวการ์ด (`.gm-procon-count`) ออก และแสดงชื่อข้อดี/ข้อเสียตัวหนา + คำอธิบายที่เห็นภาพชัดในแถบสีเขียว/แดง
  - [x] เปลี่ยนหัวข้อแรงจูงใจและจุดยืนเป็น `"อุดมการณ์ของ {ชื่อ}"` (`game.people.profile.ideology_title`) ทั้งหน้าต่างนักเรียนและครู
  - [x] ปรับ `StanceRow` / `StanceBlock` ให้แสดงหัวข้อแกนสั้นๆ + ข้อความอุดมการณ์กระชับใน 3 กรอบโค้งมน
- [x] **3. ปรับสไตล์ `Game.uss` ให้สะอาด ไร้ขีดข้าง ไร้สลอป**
  - [x] ลบ `border-left-width` ออกจาก `.gm-procon-bar` และ `.gm-stance-block` ทั้งหมด
  - [x] จัดโทนสีเขียว-แดงตัดกันชัด (`.gm-procon-*`) และจัดขนาด/ช่องไฟ 3 กรอบอุดมการณ์ (`.gm-stance-*`) ให้พอดีจอ ไม่ล้นกรอบขวา
- [x] **4. อัปเดต Localization 5 ภาษา (`game.json`) & ตรวจสอบความถูกต้อง**
  - [x] อัปเดตคำอธิบายข้อดี-ข้อเสียแบบเห็นภาพ + คีย์ `"อุดมการณ์ของ {0}"` + ข้อความแกนอุดมการณ์สั้นๆ ครบ 5 ภาษา (`th`, `en`, `id`, `zh-TW`, `fil`)
  - [x] รันสคริปต์ตรวจสอบความสมดุล C#/USS, 0 `·`, 0 `r-pill`/`999`, 0 `border-left-width` ใน `Game.uss` และติ๊กงานเสร็จทั้งหมด
