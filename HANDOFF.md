# ส่งต่องาน: ระบบห้องในโรงเรียน (โซน 2 และโซน 3)

> **ข้อความจากเจฟฟ์:** เจฟฟ์ฝากมาให้รันระบบห้องในโรงเรียนต่อให้จบหน่อย ยังรันไม่เสร็จ สามารถพิมพ์ "ทำต่อ" เพื่อทำให้เสร็จได้เลย

Claude ที่เปิดโปรเจกต์นี้: แจ้งข้อความด้านบนตามกติกาใน `AGENTS.md` ข้อ 0 · เมื่อผู้ใช้พิมพ์ "ทำต่อ" ให้ทำตามไฟล์นี้จนครบ · สเปกเต็มอยู่ที่ [docs/zone2-3-rooms.md](docs/zone2-3-rooms.md) (อ่านส่วนของห้องนั้นซ้ำก่อนเขียนข้อความและหน้าจอ)

## สถานะ ณ 2026-12-24

ห้องใหม่ 7 ห้องคือ โรงอาหาร สหกรณ์ ห้องพยาบาล ห้องน้ำ สนามกีฬา อาคารชมรม หอประชุม **ยังเล่นในเกมไม่ได้** และปิดไว้ด้วยสวิตช์ `CommonRoomSystem.NewRoomsOpen = false` เกมจึงทำงานเหมือนมีแค่โซน 1

**เขียนแล้ว** (อยู่ใน `unity/Assets/Scripts/Game/` ยังไม่เคยจำลองสมดุล)
- กติกาทั้ง 7 ห้อง: `CafeteriaSystem` `CoopSystem` `InfirmarySystem` `ToiletsSystem` `SportsSystem` `ClubZoneSystem` `AuditoriumSystem`
- ส่วนกลาง: `DaySlotSystem` (พักเที่ยง 1 หลังเลิกเรียน 1) `AilmentSystem` `RoomActs` `RoomSceneCatalog` `RoomSceneSystem` `SchoolIssueSystem` (14 ประเด็น) `CommonRoomProfile` `CommonRoomStates` `PlaceNpcPresenceRooms`
- ของในห้อง 136 ชิ้น 42 โซนย่อย ข้อความ 493 คีย์ × 5 ภาษาใน `rooms.json` และไอคอน 49 แบบใน `Scripts/UI/LineIconRooms.cs`
- จุดต่อกับคาบเรียน โครงงาน แล็บ พอร์ต กีฬาสี และสภา (การหาเสียงในห้องจริง ไมค์ดับ คำสัญญาของรัฐบาล)

## งานที่เหลือ (ทำตามลำดับ)

1. **ต่อระบบให้ครบ**
   - เรื่องประจำวัน "ตรวจระเบียบวันจันทร์" ใน `Data/DailyStories/stories.txt` ใช้ `ToiletsSystem.Violations(s)` ชุดสำรองจากสหกรณ์ช่วยได้ นโยบาย uniform ลดโทษครึ่งหนึ่ง แล้วอัปเดต `DailyStoryChecks`
   - หน้าต่างให้ของขวัญแสดงเฉพาะหมวด gift กับ card และโบนัสห่อของ `CoopSystem.WrapClose` ใน `SocialSystem.TryGiveGift`
   - ปุ่มหาเสียง "คุยกับห้องนี้" ใน `SchoolRoomsView` (DoorAction) และ "ติดป้าย" ในอาคารชมรม (PosterAction)
   - ปุ่มจากแท็บชมรมและงานโรงเรียนไปห้องจริง (#322) และไอคอนห้องใหม่ใน `FeedTone` ของ `GameScreen`
   - แผ่น `SheetRally` `SheetPoster` `SheetIssue` ใน `PlaceView.GoToRoom` (ตอนนี้เปิดแค่หน้าห้อง)
   - โครงการพัฒนา 14 อย่าง (สเปกส่วนที่ 6.6) หลัง `CommonProjectSystem.Enabled = false`
2. **เรื่องราวและข้อความ 5 ภาษา**
   - สร้าง `Resources/Data/CommonRooms/scenes.txt`: `S|id|ห้อง|ชนิด|เงื่อนไข|หน้าตา` ตามด้วย `C|พลังงาน|เงิน|ผล` ชนิดคือ friends group garden corner bed stands customer event คำสั่งที่ใช้ได้ดูใน `RoomSceneSystem` ทุกเรื่องต้องมีทางเลือกที่ไม่เสียพลังงานและเงินอย่างน้อย 1 ข้อ
   - ต้องมี: โต๊ะโรงอาหาร 16 เรื่อง ข้างเตียง อัฒจันทร์ ลูกค้าสหกรณ์ และเหตุการณ์ห้องละ 3 เรื่อง · ลูกค้าสหกรณ์ต้องเพิ่มคำสั่ง `tip:N` เพื่อส่งทิปเข้า `CoopSystem.FinishShift`
   - ข้อความที่ยังขาด: `game.scene.*` `game.slot.*` `game.ail.*` `game.act.*` `game.issue.*` `game.caf.*` `game.coop.*` `game.inf.*` `game.toi.*` `game.spo.*` `game.clb.*` `game.aud.*` `game.council.at.*` `game.council.promise.*` `game.council.rally.proof` `game.soc.item.*` `game.soc.act.cafeteria_table` `game.place.{ห้อง}.title/.desc` `game.place.doing.{ห้อง}.*` ค้นคีย์จริงจากโค้ดของแต่ละไฟล์
   - แก้ข้อความเดิมใน `game.json`: `game.council.fx.canteen/sports/uniform/club` ให้ตรงผลใหม่ และ `game.council.act.speech` ไม่บอกว่าอยู่หน้าเสาธง
   - ใส่ข้อความใน `tools/common_rooms/texts/*.txt` (`คีย์|th|en|id|zh|fil`, `@คำนำหน้า.`) แล้วรัน `python -X utf8 tools/common_rooms/build.py unity/Assets` ห้ามแก้ `rooms.json` ด้วยมือ เพราะสคริปต์เขียนทับ
3. **หน้าจอ**
   - `PlaceDef` 7 แถวและเปิดโซนใน `PlaceCatalog` แถบ "วันนี้" (พักเที่ยง หลังเลิกเรียน อาการป่วย) ปุ่มข้ามไปแต่ละโซน และหน้าห้องละไฟล์ตามแบบ `PlaceLabView`
   - การ์ดเหตุการณ์ใน `PlaceView.BuildPendingEventCard` ใช้ `PlaceEventSystem.TitleKey` มีหน้าคน ราคา และขึ้นการ์ดผลลอยจาก `res.Room`
   - `RenderModalContent` ของห้องใหม่ กิ่งห้องใหม่ใน `PlaceMateView.FillMateMenu` ป้ายหน้าที่ครู และ `LibDeltas` ที่ตอนนี้แสดงเงินที่ได้เป็นติดลบ
   - ขีดความร้อน 3 ขีดใน `SchoolIssueWidgets` (ตอนนี้มีแค่คำ) และภาพพื้นหลัง 7 ห้องใน `PlaceBackdropView`
   - ซ่อนส่วน "เร็ว ๆ นี้" เมื่อทุกโซนเปิดแล้ว
4. **เปิดใช้และปรับสมดุล:** ตั้ง `NewRoomsOpen = true` และ `GameCatalog.HealthDecayPerTurn = 1` แล้วจำลองตามเกณฑ์ในสเปกส่วนที่ 9 งบใน `CommonRoomProfile` ต้องปรับ เพราะห้องหนึ่งมีของราว 19 ชิ้น ไม่ใช่ 35
5. **ตรวจ:** เพิ่มชุดตรวจห้องใหม่ (ใช้ `LabChecks` เป็นแบบ) ปรับ `PlaceSystemChecks` ให้รับห้องที่ไม่มี `PlaceActionDef` แล้วรันชุดเดิมทั้งหมด · Unity แยก Scripts กับ Editor เป็นคนละ assembly ไฟล์ตรวจจึงเรียกเมทอด `internal` ไม่ได้
6. **ปิดงาน:** อัปเดตเอกสารให้ตรงกับที่สร้างจริง ลบไฟล์นี้ และลบข้อ 0 ใน `AGENTS.md`

## เรื่องที่ตัดสินแล้ว

- ผู้ออกแบบอนุมัติ: พักเที่ยง 1 อย่างและหลังเลิกเรียน 1 อย่างต่อวัน (#330)
- Claude เลือกเอง ผู้ออกแบบยังแก้ได้: สร้างของ 136 จาก 244 ชิ้น · สุขภาพลดวันละ 1 เฉพาะส่วนที่เกิน 40 · เห็นประเด็นและล่ารายชื่อก่อนมีสภาเต็มรูปแบบ · ผลนโยบาย canteen sports uniform club ย้ายไปอยู่ในห้อง · งบแบบโซน 1 · ประเด็นที่ผ่านแล้วของในโซนดีขึ้น 8 และได้งบ 300 บาท · รูปแบบที่นั่งสภายังไม่ตัดสิน
