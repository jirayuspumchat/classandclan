# คู่มือทำงานร่วมกัน SchoolState

อ่านไฟล์นี้ก่อนเริ่มงานครั้งแรก ใช้เวลาประมาณ 5 นาที

## 1. ติดตั้งก่อนเริ่ม

| โปรแกรม | หมายเหตุ |
|---|---|
| Git for Windows หรือ GitHub Desktop | มี Git LFS มาให้ในตัวแล้ว |
| Unity Hub + **Unity 6000.6.3f1** | ต้องตรงเวอร์ชันนี้เป๊ะ ห้ามอัปเกรดเอง |
| Code editor (VS Code หรือ Rider) | ใช้แก้ C# |

## 2. ดึงโปรเจกต์ครั้งแรก

```powershell
git lfs install
git clone https://github.com/jirayuspumchat/classandclan.git
```

จากนั้นเปิด Unity Hub แล้วกด Add เลือกโฟลเดอร์ **`unity/`** (ไม่ใช่โฟลเดอร์นอกสุด) เปิดครั้งแรกจะนานหน่อยเพราะ Unity ต้องสร้างโฟลเดอร์ `Library/` ใหม่

ถ้าเปิดแล้วฟอนต์หรือรูปเสีย แปลว่าไฟล์ LFS ยังไม่มา ให้รัน `git lfs pull`

## 3. หาของในโปรเจกต์

- **`AGENTS.md`** แผนที่โค้ด กติกาไฟล์แปลภาษา และกติกาไอคอน ถ้าใช้ AI ช่วยเขียนโค้ด AI จะอ่านไฟล์นี้เอง
- **`docs/GDD.md`** ภาพรวมเกม และ `docs/decisions-log.md` บันทึกการตัดสินใจทั้งหมด
- **`unity/Assets/Scripts/`** โค้ดเกมทั้งหมด UI สร้างด้วย UI Toolkit จากโค้ด ไม่ได้ลากวางใน Scene
- **`unity/Assets/Resources/Localization/`** ข้อความในเกม 5 ภาษา

## 4. ขั้นตอนทำงานทุกครั้ง

1. ดึงของล่าสุด
   ```powershell
   git checkout main
   git pull
   ```
2. แตก branch ใหม่ ตั้งชื่อบอกว่าทำอะไร เช่น `feature/club-ranking` หรือ `fix/romance-crash`
   ```powershell
   git checkout -b feature/ชื่องาน
   ```
3. ทำงาน แล้ว commit เป็นก้อนเล็กๆ เขียนข้อความบอกว่าเปลี่ยนอะไร
4. push branch ขึ้น GitHub แล้วเปิด **Pull Request** เข้า `main`
5. ให้อีกคนเปิดดูก่อน แล้วค่อยกด Merge
6. ลบ branch ที่ merge แล้ว และกลับไปข้อ 1

**ห้าม push เข้า `main` ตรงๆ** ทุกอย่างต้องผ่าน Pull Request

## 5. กติกากันงานชนกัน

- **บอกกันก่อนว่าใครทำส่วนไหน** ถ้าสองคนแก้ไฟล์เดียวกันพร้อมกันจะเกิด merge conflict
- **ไฟล์ที่ชนกันง่าย** คุยกันก่อนแก้:
  - ไฟล์แปลภาษา `Localization/{ภาษา}/*.json`
  - สไตล์ `Resources/UI/CharacterCreation.uss` และ `Game.uss`
  - `GameScreen.cs`, `GameState.cs`, `TurnEngine.cs`
  - `ProjectSettings/` ทั้งโฟลเดอร์
- **ไฟล์ฟอนต์ `*SDF.asset`** Unity จะแก้ให้เองบ่อยครั้ง ถ้าไม่ได้ตั้งใจแก้ฟอนต์ ไม่ต้อง commit ไฟล์พวกนี้ ให้ย้อนกลับด้วย `git restore "<ชื่อไฟล์>"`
- **ทุกไฟล์ใน `Assets/` มีไฟล์ `.meta` คู่กัน** ต้อง commit ไปด้วยกันเสมอ ถ้าลืม อีกฝั่งจะเห็นของหายหรือการอ้างอิงพัง
- **Pull บ่อยๆ** อย่างน้อยวันละครั้ง ถ้า branch ทิ้งไว้นานจะชนกันเยอะ

## 6. กติกาข้อความในเกม

- ไฟล์แปลภาษาต้องเป็น JSON ชั้นเดียว `"key": "value"` เท่านั้น
- ทั้ง 5 ภาษา (th, en, id, zh-TW, fil) ต้องมี key ชุดเดียวกัน เพิ่ม key ใหม่ต้องเพิ่มครบทุกภาษา
- ห้ามใช้จุดกลาง (U+00B7) ในข้อความเกม

## 7. ห้ามขึ้น Git

ไฟล์เหล่านี้ถูกตั้งให้ Git ข้ามไปแล้ว ไม่ต้องทำอะไร แต่ถ้าเห็นโผล่มาให้แจ้ง:

- `unity/Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Build/`
- ไฟล์ zip และ mp4 ที่ root, `unity/ClubStoriesArchive/`
- `.claude/settings.local.json` และรหัสหรือ API key ใดๆ

## 8. ไฟล์ใหญ่ (Git LFS)

รูป ฟอนต์ เสียง วิดีโอ และ PDF ถูกเก็บด้วย Git LFS ตามที่ตั้งไว้ใน `.gitattributes` ใช้งานเหมือน Git ปกติทุกอย่าง แค่ต้องรัน `git lfs install` ครั้งแรกครั้งเดียว
