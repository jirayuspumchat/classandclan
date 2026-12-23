# -*- coding: utf-8 -*-
# ตารางสิ่งของโซน 2 กับ 3 : id|zone|kind|weight|icon|wear[:repair]|extra[:repair]|care|use|th|en|id|zh|fil
ITEMS = """
# cafeteria
caf_stall_curry|CafStalls|S|5|ItemFoodStall|grease|motor:stove_service|wipe|note|ร้านข้าวแกง|Curry rice stall|Kios nasi kari|咖哩飯攤|Tindahan ng curry rice
caf_stall_noodle|CafStalls|S|5|ItemNoodle|grease|spill|wipe|note|ร้านก๋วยเตี๋ยว|Noodle stall|Kios mi|麵攤|Tindahan ng noodles
caf_stall_order|CafStalls|S|4|ItemFoodStall|grease|motor:stove_service|wipe|note|ร้านตามสั่ง|Cook-to-order stall|Kios masakan pesanan|現炒攤|Tindahan ng luto kaagad
caf_drink_stall|CafDrinks|S|4|ItemDrink|dirt|leak|wipe|note|ร้านน้ำหวาน|Sweet drinks stall|Kios minuman manis|飲料攤|Tindahan ng inumin
caf_fridge|CafDrinks|S|3|ItemTrFridge|filter|warm|wipe|cool|ตู้แช่น้ำ|Drinks fridge|Kulkas minuman|飲料冰箱|Ref ng inumin
caf_fruit_case|CafDrinks|U|3|ItemFruit|dirt|ants|wipe|note|ตู้ผลไม้|Fruit case|Etalase buah|水果櫃|Lalagyan ng prutas
caf_icecream|CafDrinks|S|2|ItemIceCream|filter|warm|wipe|cool|ตู้ไอศกรีม|Ice cream freezer|Freezer es krim|冰淇淋櫃|Freezer ng sorbetes
caf_coupon_booth|CafCounter|S|4|ItemTrCounter|loose|jam|screw||ช่องแลกคูปอง|Coupon counter|Loket kupon|餐券櫃檯|Bilihan ng kupon
caf_free_water|CafCounter|S|4|ItemWaterTap|scale|leak|wipe|cool|ตู้น้ำดื่มฟรี|Free water dispenser|Dispenser air gratis|免費飲水機|Libreng inuman ng tubig
caf_cutlery_pot|CafCounter|U|4|Utensils|dirt|taken:restock_goods|rinse||ถาดช้อนส้อม|Cutlery tray|Wadah sendok garpu|餐具盒|Lagayan ng kubyertos
caf_free_rice|CafCounter|C|3|ItemPlate|low:restock_food|taken:restock_food|refill||หม้อข้าวสวัสดิการ|Free rice pot|Panci nasi gratis|免費白飯鍋|Libreng kaldero ng kanin
caf_table_long|CafTables|S|4|ItemDiningTable|loose|wobble|screw||โต๊ะยาว|Long tables|Meja panjang|長桌|Mahahabang mesa
caf_benches|CafTables|S|4|Seat|loose|broken|screw|rest|ม้านั่งยาว|Benches|Bangku panjang|長椅|Mahahabang upuan
caf_floor|CafTables|U|4|ItemFloor|floor|spill|sweep||พื้นโรงอาหาร|Cafeteria floor|Lantai kantin|餐廳地板|Sahig ng kantina
caf_table_garden|CafTables|S|3|ItemPlant|paint|wobble|wipe||โต๊ะริมสวน|Garden table|Meja tepi taman|花園邊的桌子|Mesa sa hardin
caf_table_corner|CafTables|S|3|ItemDiningTable|loose|carve|screw|rest|โต๊ะมุมเสา|Table behind the pillar|Meja di balik tiang|柱子旁的桌子|Mesa sa likod ng haligi
caf_tray_rack|CafWash|U|4|ItemTray|mess|broken|tidy||ชั้นคืนจาน|Tray return|Rak pengembalian nampan|餐盤回收架|Balikan ng tray
caf_scrap_bin|CafWash|C|4|ItemTrashBin|full|smell|empty||ถังเศษอาหาร|Food scrap bin|Tong sisa makanan|廚餘桶|Basurahan ng tira
caf_hand_sink|CafWash|C|3|ItemWaterTap|low:restock_hygiene|clog|refill||อ่างล้างมือหน้าโรงอาหาร|Handwashing sinks|Wastafel cuci tangan|洗手台|Hugasan ng kamay
caf_big_fans|CafAir|S|4|ItemFan|motor|motorx|oil|cool|พัดลมตัวใหญ่|Big ceiling fans|Kipas angin besar|大吊扇|Malalaking bentilador
caf_exhaust|CafAir|S|4|ItemLabHood|filter|motorx|oil||พัดลมดูดควัน|Exhaust fans|Kipas penyedot asap|抽油煙機|Tagahigop ng usok
caf_lights|CafAir|S|3|ItemCeilingLight|bulb|short|wire||ไฟโรงอาหาร|Cafeteria lights|Lampu kantin|餐廳燈|Ilaw ng kantina
# coop
cop_cashier|CoopCounter|S|5|ItemTrCounter|loose|jam|screw||เคาน์เตอร์คิดเงิน|Checkout counter|Meja kasir|結帳櫃檯|Kahera
cop_register|CoopCounter|S|4|ItemCashier|dust|jam:tr_queue_fix|wipe||เครื่องคิดเงิน|Cash register|Mesin kasir|收銀機|Makina ng kaha
cop_share_book|CoopCounter|U|3|Book|mess:ledger_check|lost:ledger_check|tidy||สมุดหุ้นสหกรณ์|Share ledger|Buku saham koperasi|合作社股金簿|Talaan ng sapi
cop_notebooks|CoopStationery|C|4|Book|low:restock_goods|damp:restock_goods|refill||ชั้นสมุด|Notebook shelf|Rak buku tulis|筆記本架|Estante ng kuwaderno
cop_pens|CoopStationery|C|4|Pencil|low:tr_restock_pens|taken:tr_restock_pens|refill||ชั้นปากกาดินสอ|Pens and pencils|Rak alat tulis|筆類架|Estante ng bolpen at lapis
cop_project_board|CoopStationery|C|4|ItemNoticeBoard|low:restock_goods|broken|refill||วัสดุทำโครงงาน|Project supplies|Bahan proyek|專題材料|Gamit para sa proyekto
cop_copier|CoopStationery|S|4|ItemTrCopier|jamwear:tr_copier_jam|drum:tr_copier_service|wipe||เครื่องถ่ายเอกสาร|Copier|Mesin fotokopi|影印機|Photocopier
cop_badges|CoopUniform|C|4|Star|low:restock_goods|taken:restock_goods|refill||เข็มและป้ายชื่อ|Badges and name tags|Lencana dan papan nama|校徽和名牌|Badge at name tag
cop_socks_belts|CoopUniform|C|3|ItemUniform|low:restock_goods|mess|refill||ถุงเท้าและเข็มขัด|Socks and belts|Kaus kaki dan sabuk|襪子和皮帶|Medyas at sinturon
cop_pe_shirts|CoopUniform|C|3|ItemUniform|low:restock_goods|mess|refill||เสื้อพละ|PE shirts|Kaus olahraga|體育服|PE shirt
cop_milk_fridge|CoopSnacks|S|4|ItemTrFridge|filter|warm|wipe|cool|ตู้แช่นม|Milk fridge|Kulkas susu|牛奶冰箱|Ref ng gatas
cop_bakery_rack|CoopSnacks|C|4|ItemTrSnacks|low:tr_restock_snacks|ants|refill||ชั้นขนมปัง|Bakery rack|Rak roti|麵包架|Estante ng tinapay
cop_snack_shelf|CoopSnacks|C|3|ItemTrSnacks|low:tr_restock_snacks|taken:tr_restock_snacks|refill||ชั้นขนมถุง|Snack shelf|Rak camilan|零食架|Estante ng sitsirya
cop_keychains|CoopGifts|C|3|ItemKeychain|low:restock_goods|mess|refill||แผงพวงกุญแจ|Keychain stand|Rak gantungan kunci|鑰匙圈架|Lagayan ng keychain
cop_plush_gifts|CoopGifts|C|3|Gift|low:restock_goods|damp:clean_dust|refill||ชั้นตุ๊กตาและของขวัญ|Plush toys and gifts|Boneka dan kado|玩偶和禮物|Stuffed toy at regalo
cop_cards|CoopGifts|C|2|ItemPoster|low:restock_goods|mess|refill||ชั้นการ์ดอวยพร|Greeting cards|Kartu ucapan|賀卡架|Mga kard na pambati
cop_back_shelf|CoopStock|S|4|ItemCrate|loose|mess|screw||ชั้นเก็บของหลังร้าน|Back room shelves|Rak gudang|倉庫層架|Estante sa bodega
cop_ac|CoopStock|S|4|ItemAc|filter|leak:ac_service|oil|cool|แอร์สหกรณ์|Shop air conditioner|AC koperasi|合作社冷氣|Aircon ng tindahan
cop_sliding_door|CoopStock|S|3|ItemDoor|hinge|jam|oil||ประตูบานเลื่อน|Sliding door|Pintu geser|拉門|Sliding door
# infirmary
inf_nurse_desk|InfDesk|S|4|ItemTeacherDesk|loose|mess|tidy||โต๊ะครูพยาบาล|Nurse's desk|Meja guru UKS|護理師的桌子|Mesa ng nars
inf_thermometer|InfDesk|S|4|ItemLabThermometer|dust:clock_battery|lost:restock_meds|wipe||เครื่องวัดไข้|Thermometer|Termometer|體溫計|Thermometer
inf_scale_height|InfDesk|S|4|ItemHeightScale|loose:lab_calibrate|jam|wipe||ที่ชั่งน้ำหนักวัดส่วนสูง|Height and weight scale|Alat ukur tinggi dan berat|身高體重計|Panukat ng tangkad at timbang
inf_beds_boy|InfBeds|S|5|ItemBed|loose|wobble|screw|rest|เตียงฝั่งชาย|Boys' beds|Ranjang putra|男生病床|Kama ng lalaki
inf_beds_girl|InfBeds|S|5|ItemBed|loose|wobble|screw|rest|เตียงฝั่งหญิง|Girls' beds|Ranjang putri|女生病床|Kama ng babae
inf_bedding|InfBeds|U|4|ItemPillow|dirt:wash_linen|torn|rinse||หมอนกับผ้าห่ม|Pillows and blankets|Bantal dan selimut|枕頭和棉被|Unan at kumot
inf_med_cabinet|InfMeds|S|5|ItemFirstAid|hinge|expired:restock_meds|tidy||ตู้ยา|Medicine cabinet|Lemari obat|藥櫃|Kabinet ng gamot
inf_wound_kit|InfMeds|C|4|ItemPlaster|low:restock_meds|mess|refill||ชุดทำแผล|Wound care kit|Perlengkapan luka|傷口處理組|Gamit sa sugat
inf_cold_hot_pack|InfMeds|C|4|ItemHygieneKit|low:restock_meds|leak:restock_meds|refill||ถุงประคบร้อนเย็น|Hot and cold packs|Kompres panas dan dingin|冷熱敷袋|Hot at cold pack
inf_dress_bed|InfCare|S|4|ItemBed|dirt|torn|wipe||เตียงทำแผล|Treatment bed|Ranjang perawatan luka|處置床|Kama para sa gamutan
inf_wash_sink|InfCare|C|3|ItemLabSink|low:restock_hygiene|clog|refill||อ่างล้างแผล|Wound washing sink|Wastafel cuci luka|傷口清洗台|Hugasan ng sugat
inf_med_cart|InfCare|S|3|ItemLibBookCart|wheel:replace_caster|mess|tidy||รถเข็นยา|Medicine cart|Troli obat|藥品推車|Kariton ng gamot
inf_wait_sofa|InfCalm|S|3|ItemLibSofa|fabric|spill|sew|rest|โซฟานั่งรอ|Waiting sofa|Sofa tunggu|等候沙發|Sopa sa paghihintay
inf_warm_water|InfCalm|S|3|ItemTrKettle|scale|leak|rinse||กาน้ำอุ่น|Warm water pot|Teko air hangat|溫水壺|Takure ng maligamgam
inf_pamphlets|InfCalm|C|2|ItemTrFormRack|low:remake_display|mess|refill||แผ่นพับสุขภาพ|Health leaflets|Brosur kesehatan|健康小冊子|Polyeto ng kalusugan
inf_ac|InfAir|S|5|ItemAc|filter|leak:ac_service|oil|cool|แอร์ห้องพยาบาล|Infirmary air conditioner|AC UKS|保健室冷氣|Aircon ng klinika
inf_clean_floor|InfAir|U|4|ItemFloor|floor|spill|sweep||พื้นห้องพยาบาล|Infirmary floor|Lantai UKS|保健室地板|Sahig ng klinika
inf_purifier|InfAir|S|3|ItemPurifier|filter|motorx|oil|cool|เครื่องฟอกอากาศ|Air purifier|Pembersih udara|空氣清淨機|Air purifier
# toilets
toi_sinks|ToiSinks|S|5|ItemLabSink|dirt|clog|wipe||อ่างล้างมือ|Wash basins|Wastafel|洗手槽|Mga lababo
toi_faucets|ToiSinks|S|4|ItemWaterTap|scale|leak|screw||ก๊อกน้ำ|Taps|Keran air|水龍頭|Mga gripo
toi_long_mirror|ToiSinks|S|4|ItemMirror|dirt:mirror_polish|crack:glass_replace|wipe||กระจกยาว|Long mirror|Cermin panjang|長鏡子|Mahabang salamin
toi_soap|ToiSinks|C|3|ItemHygieneKit|low:restock_hygiene|taken:restock_hygiene|refill||สบู่เหลว|Soap dispensers|Sabun cair|洗手乳|Likidong sabon
toi_bowls|ToiStalls|S|5|ItemToilet|dirt|clog|wipe||ชักโครก|Toilets|Kloset|馬桶|Mga inidoro
toi_bidet_hose|ToiStalls|S|5|ItemPipe|scale|leak|screw||สายฉีดชำระ|Bidet hoses|Selang bidet|沖洗噴槍|Mga bidet
toi_stall_locks|ToiStalls|S|4|Lock|loose|broken:door_lock_replace|screw||กลอนประตูห้องน้ำ|Stall locks|Kunci bilik|廁所門鎖|Mga kandado ng cubicle
toi_roll_paper|ToiStalls|C|4|ItemPaperRoll|low:restock_hygiene|taken:restock_hygiene|refill||กระดาษชำระ|Toilet paper|Tisu toilet|衛生紙|Tisyu
toi_partitions|ToiWalls|U|3|ItemTrDivider|dirt|carve|wipe||ผนังกั้นห้อง|Stall walls|Dinding bilik|隔間牆|Mga dingding ng cubicle
toi_stall_doors|ToiWalls|S|3|ItemDoor|hinge|carve|oil||ประตูห้องน้ำ|Stall doors|Pintu bilik|廁所門|Mga pinto ng cubicle
toi_back_corner|ToiWalls|U|3|ItemNoticeBoard|dirt|carve|wipe|note|มุมหลังสุด|Far back corner|Sudut paling belakang|最裡面的角落|Dulong sulok
toi_flush_valves|ToiPlumbing|S|5|ItemPipe|loose|leak|screw||วาล์วกดน้ำ|Flush valves|Katup siram|沖水閥|Balbula ng flush
toi_floor_drain|ToiPlumbing|U|4|ItemPipe|hair:pipe_unclog|clog|rinse||ท่อระบายน้ำพื้น|Floor drains|Saluran lantai|地板排水孔|Kanal sa sahig
toi_odor_trap|ToiPlumbing|S|4|ItemPipe|scale|smell|rinse||ท่อกันกลิ่น|Odor traps|Perangkap bau|防臭彎管|Panghuli ng amoy
toi_tiles|ToiPlumbing|U|4|ItemFloor|floor|puddle:pipe_unclog|sweep||พื้นกระเบื้อง|Tiled floor|Lantai ubin|磁磚地板|Naka-tile na sahig
toi_exhaust_fan|ToiAir|S|5|ItemFan|motor|motorx|oil||พัดลมดูดอากาศ|Exhaust fan|Kipas penyedot udara|抽風扇|Exhaust fan
toi_deodorizer|ToiAir|C|4|ItemHygieneKit|low:restock_hygiene|taken:restock_hygiene|refill||ก้อนดับกลิ่น|Deodorizer blocks|Penghilang bau|芳香劑|Pampabango
toi_louvers|ToiAir|S|3|ItemWindow|dust|jam|wipe|cool|บานเกล็ด|Louvre windows|Jendela nako|百葉窗|Bintanang jalousie
toi_main_bin|ToiEntry|C|3|ItemTrashBin|full|smell|empty||ถังขยะหน้าห้องน้ำ|Bin by the door|Tempat sampah depan|門口垃圾桶|Basurahan sa pinto
toi_janitor_closet|ToiEntry|C|3|ItemMop|low:restock_cleaning|mess|refill||ตู้ไม้กวาดและน้ำยา|Cleaning closet|Lemari alat kebersihan|清潔用具櫃|Kabinet ng panlinis
toi_entry_door|ToiEntry|S|3|ItemDoor|hinge|jam|oil||ประตูทางเข้า|Entrance door|Pintu masuk|入口的門|Pinto sa pasukan
# sports
spo_pitch|SpoField|S|5|ItemPitch|grass:turf_patch|puddle:turf_patch|sweep||สนามหญ้า|Grass pitch|Lapangan rumput|草地球場|Damuhang palaruan
spo_track|SpoField|S|5|ItemPitch|floor|crack:floor_tile_replace|sweep||ลู่วิ่ง|Running track|Lintasan lari|跑道|Takbuhan
spo_goals|SpoField|S|4|ItemNet|loose|torn:restring_net|screw|note|ประตูฟุตบอล|Goalposts|Gawang|球門|Mga goal
spo_gym_floor|SpoGym|S|5|ItemFloor|floor|crack:court_resurface|sweep||พื้นโรงยิม|Gym floor|Lantai gedung olahraga|體育館地板|Sahig ng gym
spo_hoops|SpoGym|S|4|ItemHoop|loose|broken:restring_net|screw||ห่วงบาส|Basketball hoops|Ring basket|籃框|Mga ring ng basketball
spo_volley_net|SpoGym|S|4|ItemNet|loose:restring_net|torn:restring_net|sew||เน็ตวอลเลย์|Volleyball net|Net voli|排球網|Net ng volleyball
spo_gym_fans|SpoGym|S|4|ItemFan|motor|motorx|oil|cool|พัดลมโรงยิม|Gym fans|Kipas gedung olahraga|體育館風扇|Bentilador ng gym
spo_balls_cage|SpoGear|C|4|ItemBall|flat:pump_balls|taken:restock_sport|refill||ตะกร้าลูกบอล|Ball cage|Keranjang bola|球籃|Lalagyan ng bola
spo_rackets|SpoGear|C|3|ItemRacket|loose:restring_net|broken:restock_sport|tidy||ไม้แบดกับไม้ปิงปอง|Rackets and paddles|Raket dan bet|球拍|Mga raketa
spo_team_bibs|SpoGear|U|2|ItemUniform|dirt:wash_linen|lost:restock_sport|rinse||เสื้อเอี๊ยมแบ่งทีม|Team bibs|Rompi tim|分隊背心|Bib ng koponan
spo_pull_bar|SpoFit|S|4|ItemDumbbell|paint|rust|screw||ราวโหน|Pull-up bars|Palang gantung|單槓|Pull-up bar
spo_dumbbells|SpoFit|S|4|ItemDumbbell|mess|rust|tidy||ชั้นดัมบ์เบล|Dumbbell rack|Rak dumbel|啞鈴架|Lagayan ng dumbbell
spo_mats|SpoFit|U|3|ItemMat|dirt|torn|wipe||เบาะยืดเส้น|Exercise mats|Matras|運動墊|Mga banig pang-ehersisyo
spo_bleachers|SpoStands|S|4|Seat|paint|broken|screw||อัฒจันทร์|Bleachers|Tribun|看台|Bleachers
spo_cooler|SpoStands|S|4|ItemWaterTap|scale|leak|rinse||ถังน้ำเย็น|Water cooler|Dispenser air dingin|冰水桶|Palamigan ng tubig
spo_stand_roof|SpoStands|S|3|ItemUmbrella|paint|rust|oil|cool|หลังคาอัฒจันทร์|Stand roof|Atap tribun|看台遮棚|Bubong ng bleachers
spo_showers|SpoLocker|S|4|ItemShower|scale|leak|wipe||ฝักบัว|Showers|Pancuran|淋浴間|Mga dutsa
spo_lockers|SpoLocker|S|3|ItemLibLockers|hinge|broken:door_lock_replace|oil|rest|ล็อกเกอร์|Lockers|Loker|置物櫃|Mga locker
spo_nonslip_floor|SpoLocker|U|3|ItemFloor|floor|puddle:pipe_unclog|sweep||พื้นกันลื่น|Non-slip floor|Lantai antiselip|防滑地板|Sahig na di madulas
# clubs
clb_directory|ClbHall|U|4|ItemNoticeBoard|print|mess|tidy||ป้ายรวมชมรม|Club directory|Papan daftar klub|社團總表|Talaan ng mga club
clb_trophy_case|ClbHall|S|3|Trophy|dust|crack:glass_replace|wipe||ตู้ถ้วยรางวัล|Trophy case|Lemari piala|獎盃櫃|Kabinet ng tropeo
clb_room_chart|ClbHall|U|3|Calendar|print|mess|tidy|note|ตารางใช้ห้อง|Room booking chart|Jadwal ruangan|教室借用表|Iskedyul ng silid
clb_drum_amp|ClbMusic|S|5|ItemDrum|loose:tune_instrument|torn:tune_instrument|screw||กลองกับแอมป์|Drums and amps|Drum dan ampli|鼓組和音箱|Drums at amplifier
clb_sound_wall|ClbMusic|S|4|ItemTrDivider|fabric|torn|sew||ผนังซับเสียง|Soundproof panels|Panel kedap suara|隔音牆板|Panel na pampigil-ingay
clb_mic_stand|ClbMusic|S|4|ItemAudioMic|cable|short:speaker_repair|wire||ไมค์กับขาตั้ง|Mics and stands|Mik dan tiang|麥克風和架子|Mikropono at stand
clb_draft_tables|ClbArt|S|4|ItemLabBench|loose|carve|screw||โต๊ะเขียนแบบ|Drafting tables|Meja gambar|繪圖桌|Mesang pangguhit
clb_paints|ClbArt|C|4|Palette|low:restock_goods|spill|refill||สีและพู่กัน|Paints and brushes|Cat dan kuas|顏料和畫筆|Pintura at brush
clb_media_pc|ClbArt|S|4|ItemLibPcs|dust:lib_pc_clean|short:lib_pc_parts|wipe||คอมตัดต่อ|Editing computer|Komputer edit|剪輯電腦|Computer pang-edit
clb_group_tables|ClbMind|S|4|ItemLibTutorRoom|loose|wobble|screw|rest|โต๊ะประชุมกลุ่ม|Group tables|Meja kelompok|小組討論桌|Mesang panggrupo
clb_boardgames|ClbMind|C|3|Dice|mess|lost:restock_goods|tidy||บอร์ดเกม|Board games|Permainan papan|桌遊|Board games
clb_plan_board|ClbMind|S|3|ItemLibMagRack|print|carve|wipe||กระดานวางแผน|Planning board|Papan rencana|企劃白板|Planning board
clb_club_crates|ClbStorage|S|4|ItemCrate|mess|broken|tidy||ลังอุปกรณ์ชมรม|Club gear crates|Peti alat klub|社團器材箱|Mga kahon ng club
clb_craft_tools|ClbStorage|C|4|Scissors|low:restock_goods|taken:restock_goods|refill||อุปกรณ์ทำป้าย|Sign-making tools|Alat membuat papan|做看板的工具|Gamit sa paggawa ng karatula
clb_megaphone|ClbStorage|C|3|Megaphone|battery:clock_battery|broken:speaker_repair|wire||โทรโข่ง|Megaphones|Pengeras suara|大聲公|Megaphone
clb_corridor_bench|ClbLounge|S|3|Seat|loose|carve|screw|rest|ม้านั่งทางเดิน|Corridor bench|Bangku koridor|走廊長椅|Bangko sa pasilyo
clb_water_cooler|ClbLounge|S|3|ItemWaterTap|scale|leak|rinse|cool|ตู้กดน้ำเย็น|Water cooler|Dispenser air|冰水機|Water cooler
clb_floor|ClbLounge|U|3|ItemFloor|floor|spill|sweep||พื้นทางเดินชมรม|Clubhouse floor|Lantai gedung klub|社團大樓地板|Sahig ng gusali
# auditorium
aud_stage_floor|AudStage|S|5|ItemStage|floor|crack:floor_tile_replace|sweep||พื้นเวที|Stage floor|Lantai panggung|舞台地板|Sahig ng entablado
aud_main_curtain|AudStage|S|4|ItemCurtain|dust|torn|sew||ม่านเวที|Main curtain|Tirai utama|舞台大幕|Kurtina ng entablado
aud_podium|AudStage|S|4|ItemPodium|loose|jam|screw||โพเดียม|Podium|Podium|講台|Podium
aud_backdrop|AudStage|S|4|ItemAvDisplay|print|torn|sew|note|ฉากหลังเวที|Backdrop|Latar panggung|舞台背景|Backdrop
aud_sound_mixer|AudBooth|S|5|ItemMixer|dust|short:pa_amplifier|wire||แผงคุมเสียง|Sound mixer|Mixer suara|混音器|Sound mixer
aud_wireless_mics|AudBooth|C|5|Mic|battery:clock_battery|short:mic_cable|wire||ไมค์ลอย|Wireless mics|Mik nirkabel|無線麥克風|Wireless na mikropono
aud_pa_towers|AudBooth|S|5|ItemPaSpeaker|dust|cablex:speaker_repair|wire|note|ลำโพงใหญ่|Main speakers|Pengeras suara utama|大型喇叭|Malalaking speaker
aud_main_seats|AudSeats|S|5|ItemTheaterSeat|fabric:seat_fix|broken:seat_fix|screw|rest|เก้าอี้ผู้ชม|Audience seats|Kursi penonton|觀眾席|Upuan ng manonood
aud_hall_carpet|AudSeats|U|4|ItemDoormat|floor|spill|sweep||พรมทางเดิน|Aisle carpet|Karpet lorong|走道地毯|Karpet sa daanan
aud_vip_row|AudSeats|S|3|ItemTheaterSeat|fabric:seat_fix|spill|wipe|rest|แถวหน้าแขกผู้ใหญ่|Front guest row|Baris tamu depan|前排貴賓席|Unahang hilera ng bisita
aud_vanity_mirror|AudBackstage|S|3|ItemMirror|bulb|crack:glass_replace|wipe||โต๊ะแต่งหน้า|Dressing mirror|Meja rias|化妝鏡|Salamin sa bihisan
aud_costume_rack|AudBackstage|S|3|ItemUniform|fabric|mess|sew||ราวชุดแสดง|Costume rack|Rak kostum|戲服架|Sabitan ng costume
aud_prop_table|AudBackstage|U|3|ItemCrate|mess|lost|tidy||โต๊ะพร็อพ|Prop table|Meja properti|道具桌|Mesa ng props
aud_double_doors|AudFoyer|S|4|ItemDoor|hinge|jam|oil||ประตูใหญ่|Main doors|Pintu utama|大門|Malaking pinto
aud_checkin_desk|AudFoyer|S|3|ItemTrCounter|loose|mess|tidy||โต๊ะลงทะเบียน|Check-in desk|Meja registrasi|報到桌|Mesa ng rehistro
aud_photo_arch|AudFoyer|U|3|ItemPhotoArch|dust:remake_display|broken:remake_display|wipe||ซุ้มถ่ายรูป|Photo arch|Gerbang foto|拍照拱門|Arko para sa litrato
aud_chiller_ac|AudAir|S|5|ItemAc|filter|leak:ac_service|oil|cool|แอร์หอประชุม|Hall air conditioning|AC aula|禮堂冷氣|Aircon ng bulwagan
aud_hall_lights|AudAir|S|4|ItemSpotlight|bulb|cablex:rig_service|wire||ไฟหอประชุม|Hall lights|Lampu aula|禮堂燈光|Ilaw ng bulwagan
aud_air_ducts|AudAir|S|3|ItemPipe|dust|motorx|oil||ท่อลมแอร์|Air ducts|Saluran udara|通風管|Mga air duct
"""

# สาเหตุที่ใช้ร่วมกัน: id|kind|chance|min|max|repair|th|en|id|zh|fil   (kind wear: ช่วงความเสียหายคิดจากชนิดของ)
CAUSES = """
dust|wear||||clean_dust|ฝุ่นจับ|Dust has settled on it|Berdebu|積了灰塵|Naalikabukan na
dirt|wear||||wash_scrub|เลอะจากคนใช้ทั้งวัน|Grubby from a full day of use|Kotor karena dipakai seharian|整天使用變髒了|Marumi sa buong araw na gamit
floor|wear||||sweep_mop|ฝุ่นกับรอยรองเท้า|Dust and shoe prints|Debu dan jejak sepatu|灰塵和鞋印|Alikabok at bakas ng sapatos
grease|wear||||wash_scrub|คราบมันเกาะ|A film of grease|Lapisan minyak menempel|沾了一層油垢|May nakakapit na mantika
loose|wear||||tighten_screws|น็อตเริ่มหลวม|The bolts are working loose|Bautnya mulai longgar|螺絲開始鬆了|Lumuluwag ang mga turnilyo
hinge|wear||||fix_hinge_latch|บานพับฝืด|Stiff hinges|Engselnya seret|鉸鏈卡卡的|Matigas ang bisagra
paint|wear||||repaint_patch|สีลอกเป็นจุด|The paint is flaking|Catnya mengelupas|油漆剝落|Natutuklap ang pintura
low|wear||||restock_goods|ใกล้หมดแล้ว|Running low|Hampir habis|快用完了|Paubos na
full|wear||||empty_trash|ใกล้เต็มแล้ว|Nearly full|Hampir penuh|快滿了|Malapit nang mapuno
motor|wear||||fan_clean_oil|มอเตอร์มีฝุ่นเกาะ|Dust in the motor|Motornya berdebu|馬達積灰|Maalikabok ang motor
filter|wear||||ac_clean_filter|แผ่นกรองเริ่มตัน|The filter is clogging up|Filternya mulai tersumbat|濾網開始堵塞|Nagbabara ang filter
bulb|wear||||replace_bulb|หลอดเริ่มหรี่|The bulbs are getting dim|Lampunya mulai redup|燈泡變暗了|Lumalabo ang mga ilaw
cable|wear||||mic_cable|สายเริ่มหลวม|The cable is loose|Kabelnya mulai longgar|線路鬆了|Maluwag ang kable
fabric|wear||||sew_fabric|ผ้าเริ่มเปื่อย|The fabric is wearing thin|Kainnya mulai menipis|布料磨薄了|Numinipis ang tela
print|wear||||remake_display|ตัวหนังสือจางลง|The writing is fading|Tulisannya memudar|字跡變淡了|Kumukupas ang sulat
scale|wear||||wash_scrub|คราบตะกรันเกาะ|Limescale build-up|Kerak air menempel|積了水垢|May naipong latak ng tubig
mess|wear||||tidy_shelf|ของวางปนกัน|Things are jumbled together|Barang-barangnya bercampur|東西放得亂七八糟|Halo-halo ang mga gamit
jamwear|wear||||tr_copier_jam|กระดาษติดบ่อย|Paper keeps jamming|Kertas sering macet|常常卡紙|Laging naiipit ang papel
wheel|wear||||replace_caster|ล้อฝืด|A stiff wheel|Rodanya seret|輪子不順|Matigas ang gulong
hair|wear||||pipe_unclog|เศษผมอุดตะแกรง|Hair is blocking the grate|Rambut menyumbat saringan|頭髮堵住濾網|May buhok na nakabara
grass|wear||||turf_patch|หญ้าแหว่งเป็นหย่อม|Bald patches in the grass|Rumputnya botak di beberapa tempat|草皮禿了幾塊|May mga kalbong bahagi ang damo
flat|wear||||pump_balls|ลมอ่อน|They have gone soft|Kurang angin|氣不夠了|Kulang sa hangin
battery|wear||||clock_battery|ถ่านอ่อน|The batteries are weak|Baterainya lemah|電池快沒電了|Mahina na ang baterya
spill|accident|6|8|14|wash_scrub|มีคนทำหกเลอะ|Someone spilled something|Ada yang menumpahkan sesuatu|有人打翻東西|May natapon
broken|misuse|6|8|14|glue_plastic|มีคนทำหัก|Someone snapped a part|Ada yang mematahkan bagiannya|有人弄斷了一塊|May nakabali ng parte
carve|vandal|7|8|14|repaint_patch|มีคนขีดเขียน|Someone scribbled on it|Ada yang mencorat-coretnya|被人亂塗亂畫|May nagsulat-sulat dito
wobble|misuse|5|8|14|replace_leg|ขาโยก|The legs wobble|Kakinya goyang|腳架會晃|Umuuga ang mga paa
leak|env|6|8|14|faucet_fix|น้ำรั่ว|It leaks|Bocor|漏水了|Tumutulo
clog|misuse|7|8|14|pipe_unclog|ท่อตัน|The drain is blocked|Salurannya tersumbat|排水堵住了|Barado ang tubo
short|env|4|10|16|wiring_fix|ไฟเดินไม่ดี|The wiring is faulty|Kabel listriknya bermasalah|線路接觸不良|May sira ang kuryente
cablex|env|4|10|16|wiring_fix|สายไฟชำรุด|A damaged power cable|Kabel dayanya rusak|電線破損|Sira ang kable ng kuryente
motorx|env|5|8|14|fan_capacitor|มอเตอร์ร้องเสียงดัง|The motor is whining|Motornya berisik|馬達聲音很大|Maingay ang motor
warm|env|5|10|16|ac_service|ไม่ค่อยเย็นแล้ว|It barely cools any more|Sudah kurang dingin|不太冷了|Halos hindi na lumalamig
ants|env|8|8|14|sweep_mop|มดขึ้น|Ants have found it|Didatangi semut|有螞蟻|Nilanggam
taken|misuse|7|8|14|restock_goods|มีคนหยิบไปไม่บอก|Someone took some without asking|Ada yang mengambil tanpa bilang|有人沒說就拿走|May kumuha nang walang paalam
torn|accident|5|8|14|sew_fabric|ขาดเป็นรู|There is a tear in it|Ada yang sobek|破了一個洞|May punit
jam|misuse|6|8|14|fix_hinge_latch|ติดกลางทาง|It jams halfway|Macet di tengah jalan|推到一半會卡住|Naiipit sa kalagitnaan
damp|env|6|8|14|restock_goods|ความชื้นเข้า|Damp has got in|Kemasukan lembap|受潮了|Nabasa ng halumigmig
crack|accident|4|10|16|floor_tile_replace|แตกร้าว|It has cracked|Ada yang retak|裂開了|May basag
smell|env|7|8|14|wash_scrub|เริ่มมีกลิ่น|It is starting to smell|Mulai berbau|開始有味道|Nangangamoy na
lost|misuse|6|8|14|tidy_shelf|ชิ้นส่วนหาย|Pieces have gone missing|Ada bagian yang hilang|少了幾樣|May nawawalang piraso
rust|env|5|8|14|repaint_patch|สนิมขึ้น|Rust is spreading|Mulai berkarat|生鏽了|Kinakalawang na
puddle|env|6|8|14|pipe_unclog|น้ำขังเป็นแอ่ง|Water is pooling|Air menggenang|積水了|May naiipong tubig
expired|env|5|8|14|restock_meds|ยาบางตัวหมดอายุ|Some medicine has expired|Beberapa obat kedaluwarsa|有些藥過期了|May mga gamot na expired
drum|env|4|10|16|tr_copier_service|พิมพ์แล้วมีเส้นดำ|Copies come out with black lines|Hasilnya bergaris hitam|印出來有黑線|May itim na guhit ang kopya
"""

# งานซ่อมใหม่: id|skill|min|safe|parts|labor|turns|energy|restore|fail|self|th|en|id|zh|fil
REPAIRS = """
tidy_shelf|-1|0|0|0|0|1|2|45|0|1|จัดของเข้าที่|Put things back in place|Rapikan ke tempatnya|把東西歸位|Ibalik sa ayos ang gamit
restock_goods|-1|0|0|45|0|1|1|65|0|1|สั่งของมาเติม|Order more stock|Pesan stok baru|補貨|Umorder ng bagong stock
restock_food|-1|0|0|40|0|1|1|65|0|1|เติมวัตถุดิบ|Restock the ingredients|Isi ulang bahan makanan|補充食材|Magdagdag ng sangkap
restock_meds|-1|0|0|60|0|1|1|65|0|1|เบิกยามาเติม|Restock the medicine|Isi ulang obat|補充藥品|Magdagdag ng gamot
restock_sport|-1|0|0|60|0|1|1|65|0|1|ซื้ออุปกรณ์กีฬามาเติม|Buy new sports gear|Beli alat olahraga baru|添購運動用品|Bumili ng bagong gamit pang-isports
pipe_unclog|2|20|45|25|70|1|3|50|8|1|ทะลวงท่อ|Unblock the drain|Lancarkan saluran|疏通水管|Alisin ang bara sa tubo
faucet_fix|2|15|40|40|60|1|2|50|6|1|เปลี่ยนซีลกันรั่ว|Fit a new seal|Ganti karet penyegel|更換止漏墊圈|Palitan ang selyo
stove_service|-1|0|0|150|200|2|0|70|0|0|ให้ช่างเช็กเตาและแก๊ส|Have the stove and gas checked|Panggil teknisi kompor dan gas|請師傅檢查爐具和瓦斯|Ipasuri ang kalan at gas
turf_patch|-1|0|0|40|0|1|4|50|0|1|ปลูกหญ้าและกลบหลุม|Re-turf and fill the holes|Tanam rumput dan timbun lubang|補草皮填坑洞|Taniman ng damo at tabunan ang butas
court_resurface|-1|0|0|500|700|2|0|75|0|0|ให้ช่างขัดเคลือบพื้น|Have the floor resurfaced|Panggil tukang poles lantai|請師傅重新打磨地板|Ipakinis muli ang sahig
pump_balls|-1|0|0|15|0|1|2|60|0|1|สูบลมให้ครบทุกลูก|Pump them all up|Pompa semuanya|全部打滿氣|Hanginan lahat
restring_net|3|15|40|40|60|1|2|50|6|1|เย็บและขึงใหม่|Mend and restring it|Jahit dan pasang ulang|修補後重新拉好|Tahiin at ikabit muli
tune_instrument|2|20|50|40|90|1|2|45|8|1|ตั้งเสียงและเปลี่ยนหนังกลอง|Tune it and change the drum skin|Setel dan ganti kulit drum|調音並更換鼓皮|Itono at palitan ang balat ng drum
seat_fix|0|20|45|30|70|1|3|45|8|1|ซ่อมเบาะและพนัก|Fix the seats and backs|Perbaiki bantalan dan sandaran|修理椅墊和椅背|Ayusin ang upuan at sandalan
rig_service|-1|0|0|300|400|2|0|75|0|0|ให้ช่างเช็กไฟบนราว|Have the lighting rig checked|Panggil teknisi rangka lampu|請師傅檢查燈架|Ipasuri ang kabitan ng ilaw
wash_linen|-1|0|0|20|0|1|2|55|0|1|ซักและตากให้แห้ง|Wash and dry them|Cuci lalu jemur|洗好晾乾|Labhan at patuyuin
mirror_polish|-1|0|0|10|0|1|2|50|0|1|ขัดกระจกให้ใส|Polish the glass clear|Gosok sampai bening|把鏡子擦亮|Pakintabin ang salamin
"""

# การดูแลและการใช้ที่ใช้ร่วมกัน: id|energy|tone|mincond|effects|th|en|id|zh|fil
SHARED = """
care_wipe|1|care|0|care:6|เช็ดให้สะอาด|Wipe it clean|Lap sampai bersih|擦乾淨|Punasan nang malinis
care_sweep|2|care|0|care:9,con:1|กวาดแล้วถูอีกรอบ|Sweep, then mop|Sapu lalu pel|掃完再拖一遍|Walisin saka i-mop
care_tidy|1|care|0|care:6|จัดให้เข้าที่|Tidy it up|Rapikan|整理好|Ayusin sa lugar
care_refill|1|care|0|care:8|ช่วยเติมของที่ใกล้หมด|Top up what is running low|Isi yang hampir habis|補上快用完的|Dagdagan ang paubos na
care_screw|1|craft|0|care:6,cr0:1|ขันน็อตที่หลวม|Tighten the loose bolts|Kencangkan baut yang longgar|鎖緊鬆掉的螺絲|Higpitan ang maluwag na turnilyo
care_wire|1|craft|0|care:5,cr1:1|เช็กสายกับปลั๊ก|Check the cables and plugs|Periksa kabel dan colokan|檢查線路和插頭|Suriin ang kable at saksakan
care_oil|1|craft|0|care:6,cr2:1|เป่าฝุ่นแล้วหยอดน้ำมัน|Blow out the dust and oil it|Bersihkan debu lalu beri oli|清灰塵再上油|Alisin ang alikabok at langisan
care_sew|1|craft|0|care:5,cr3:1|เย็บรอยเล็ก ๆ ที่เริ่มขาด|Stitch up the small tears|Jahit sobekan kecil|縫好小破洞|Tahiin ang maliliit na punit
care_rinse|1|care|0|care:7|ล้างแล้วคว่ำให้แห้ง|Rinse it and let it dry|Bilas lalu keringkan|沖乾淨後晾乾|Banlawan at patuyuin
care_empty|1|care|0|care:9,con:1|ยกไปทิ้งแล้วใส่ถุงใหม่|Empty it and put in a new bag|Buang isinya dan ganti kantong|拿去倒再換新袋子|Itapon at palitan ang supot
use_rest|0|rest|15|fat:-2|นั่งพักขาสักครู่|Sit down for a moment|Duduk sebentar|坐一下歇歇腳|Maupo saglit
use_cool|0|rest|35|fat:-1,hap:1|ยืนรับความเย็นให้หายร้อน|Stand there and cool off|Berdiri sebentar mendinginkan badan|站著涼快一下|Tumayo at magpalamig
use_note|0|civic|0|con:1|จดจุดที่ต้องซ่อมไปบอกครู|Note what needs fixing for the teacher|Catat yang perlu diperbaiki untuk guru|記下要修的地方告訴老師|Ilista ang kailangang ayusin para sa guro
"""

# การใช้เฉพาะชิ้น: id|item|energy|tone|mincond|effects|th|en|id|zh|fil
USES = """
caf_smell|caf_stall_curry|0|observe|40|hap:1|ดมกลิ่นแล้วเดาแกงของวันนี้|Guess today's curry by the smell|Tebak kari hari ini dari aromanya|聞香味猜今天的咖哩|Hulaan ang curry sa amoy
caf_wok|caf_stall_order|1|observe|40|sk3:1|ดูป้าผัดแล้วจำลำดับใส่เครื่อง|Watch the cook and learn the order|Perhatikan urutan bumbu si ibu|看阿姨炒菜記順序|Panoorin at tandaan ang pagluluto
caf_save_seat|caf_benches|1|social|15|mate:2,mTrust:1|จองที่ให้เพื่อน|Save a seat for a friend|Simpan tempat untuk teman|幫朋友占位子|Magtabi ng upuan sa kaibigan
caf_serve_rice|caf_free_rice|1|civic|15|con:1,repC:1|ช่วยตักข้าวให้รุ่นน้อง|Help serve rice to the juniors|Bantu menyendok nasi untuk adik kelas|幫學弟妹盛飯|Tulungang sumandok ang mas bata
caf_return_trays|caf_tray_rack|1|civic|0|care:6,con:1|เก็บจานที่คนอื่นทิ้งไว้ไปคืน|Return trays other people left|Kembalikan nampan yang ditinggal|把別人留下的餐盤收回去|Ibalik ang iniwang tray ng iba
caf_sort_scraps|caf_scrap_bin|1|civic|0|care:7,con:1|แยกเศษอาหารออกจากขวด|Sort the scraps from the bottles|Pisahkan sisa makanan dari botol|把廚餘和瓶子分開|Ihiwalay ang tira sa mga bote
caf_breeze|caf_table_garden|0|rest|15|fat:-2,hap:1|นั่งสูดลมใต้ต้นไม้|Breathe under the trees|Duduk menghirup angin di bawah pohon|在樹下吹吹風|Lumanghap ng hangin sa ilalim ng puno
caf_quiet_notes|caf_table_corner|2|study|15|stu:1|ทวนโน้ตเงียบ ๆ ระหว่างเคี้ยว|Go over notes while you chew|Baca catatan sambil mengunyah|邊吃邊看筆記|Magbasa ng notes habang kumakain
caf_queue_help|caf_coupon_booth|1|civic|15|con:1,repC:1|ช่วยจัดแถวตอนคนเยอะ|Help keep the queue in order|Bantu mengatur antrean|人多時幫忙排隊伍|Tumulong ayusin ang pila
caf_wash_hands|caf_hand_sink|0|self_care|15|hlt:1|ล้างมือก่อนกิน|Wash your hands before eating|Cuci tangan sebelum makan|吃飯前先洗手|Maghugas ng kamay bago kumain
cop_change|cop_register|1|observe|30|sk4:1|แข่งคิดเงินทอนกับเครื่อง|Race the till at making change|Adu cepat menghitung kembalian|和收銀機比誰算得快|Makipagbilisan sa pagkuwenta ng sukli
cop_flip|cop_notebooks|0|observe|15|hap:1|พลิกดูสมุดปกใหม่|Flip through the new covers|Lihat sampul buku baru|翻翻新封面的筆記本|Tingnan ang mga bagong pabalat
cop_scribble|cop_pens|0|observe|15|hap:1|ลองปากกาบนเศษกระดาษ|Try the pens on scrap paper|Coba pulpen di kertas bekas|在廢紙上試寫|Subukan ang bolpen sa scrap
cop_layout|cop_project_board|1|craft|15|cr3:1|วางแผนหน้าบอร์ดในหัว|Plan a display in your head|Rancang papan pajangan di kepala|在腦中設計展板|Planuhin ang board sa isip
cop_sizes|cop_pe_shirts|1|civic|15|con:1,repC:1|ช่วยน้องใหม่เทียบไซซ์|Help a new student find a size|Bantu adik kelas memilih ukuran|幫學弟妹比尺寸|Tulungan ang bago sa sukat
cop_dates|cop_milk_fridge|1|civic|0|care:6,con:1|เช็กวันหมดอายุทีละแถว|Check the dates row by row|Periksa tanggal kedaluwarsa tiap baris|一排一排檢查有效日期|Suriin ang expiry bawat hanay
cop_bread|cop_bakery_rack|0|observe|40|hap:1|ยืนดมขนมปังอุ่น ๆ|Smell the warm bread|Hirup aroma roti hangat|聞聞熱麵包的香味|Amuyin ang mainit na tinapay
cop_hug|cop_plush_gifts|0|self_care|15|hap:2|แอบกอดตุ๊กตาตัวโชว์|Hug the display plush|Peluk boneka pajangan diam-diam|偷抱一下展示的玩偶|Yakapin ang naka-display na stuffed toy
cop_lift|cop_back_shelf|2|civic|0|care:7,sk2:1|ช่วยยกลังเข้าหลังร้าน|Carry boxes to the back room|Angkat kardus ke gudang|幫忙搬箱子到倉庫|Tumulong magbuhat ng kahon
inf_log|inf_nurse_desk|1|teacher|15|con:1,teach:2|ช่วยกรอกสมุดคนมาใช้ห้อง|Help fill in the visitor log|Bantu mengisi buku kunjungan|幫忙登記來訪名單|Tumulong sa talaan ng bisita
inf_make_bed|inf_bedding|1|care|0|care:7,con:1|ปูเตียงใหม่ให้ตึง|Make the bed nice and tight|Rapikan seprai sampai kencang|把床單重新鋪平|Ayusin nang mabuti ang kama
inf_bandage|inf_wound_kit|1|craft|15|cr3:1|หัดพันผ้าก๊อซกับหมอน|Practise bandaging a pillow|Latihan membalut bantal|用枕頭練習包紮|Magsanay magbenda sa unan
inf_compress|inf_cold_hot_pack|0|self_care|15|fat:-2|ประคบเย็นที่ต้นคอ|Hold a cold pack on your neck|Kompres dingin di tengkuk|在後頸冰敷一下|Ilagay ang cold pack sa batok
inf_sip|inf_warm_water|0|self_care|15|hlt:1|จิบน้ำอุ่นช้า ๆ|Sip some warm water|Minum air hangat pelan-pelan|慢慢喝口溫水|Humigop ng maligamgam na tubig
inf_read_sleep|inf_pamphlets|0|observe|15|hlt:1|อ่านเรื่องนอนให้พอ|Read about getting enough sleep|Baca soal tidur cukup|讀讀睡眠充足的重要|Magbasa tungkol sa sapat na tulog
inf_push_cart|inf_med_cart|1|teacher|15|teach:2|เข็นรถยาให้ครู|Push the cart for the nurse|Dorong troli untuk guru UKS|幫護理師推車|Itulak ang kariton para sa nars
inf_check_dates|inf_med_cabinet|1|civic|0|care:7,con:1|ช่วยเช็กยาที่ใกล้หมดอายุ|Help check for old medicine|Bantu memeriksa obat lama|幫忙檢查快過期的藥|Tumulong suriin ang lumang gamot
toi_close_taps|toi_faucets|0|civic|0|care:4,con:1|ปิดก๊อกที่คนลืมไว้|Turn off taps people left on|Tutup keran yang lupa dimatikan|關掉別人忘記關的水龍頭|Isara ang naiwang bukas na gripo
toi_fix_hair|toi_long_mirror|0|self_care|15|hap:1|จัดผมให้เข้าที่|Fix your hair|Rapikan rambut|整理一下頭髮|Ayusin ang buhok
toi_sign|toi_stall_doors|1|civic|0|care:5,con:1|ติดป้ายบอกห้องที่ใช้ไม่ได้|Put a sign on the broken stall|Pasang tanda di bilik yang rusak|在壞掉的隔間貼告示|Lagyan ng karatula ang sirang cubicle
toi_scrub_old|toi_partitions|2|civic|0|care:9,con:1|ขัดรอยเขียนเก่าออก|Scrub off the old scribbles|Gosok coretan lama|把舊塗鴉刷掉|Kuskusin ang lumang sulat
toi_look_back|toi_back_corner|1|civic|0|con:1,repC:1|แวะดูว่ามีใครเป็นอะไรไหม|Check nobody is in trouble|Periksa kalau ada yang kesulitan|看看有沒有人需要幫忙|Tingnan kung may nangangailangan
toi_dry_floor|toi_tiles|1|care|0|care:7,con:1|รีดน้ำให้พื้นแห้ง|Squeegee the floor dry|Keringkan lantai dengan wiper|把地板的水刮乾|Patuyuin ang sahig
toi_count_soap|toi_janitor_closet|1|civic|0|care:6,con:1|ช่วยลุงนับน้ำยาที่เหลือ|Help count the cleaning supplies|Bantu menghitung cairan pembersih|幫工友清點清潔劑|Tumulong magbilang ng panlinis
spo_chalk|spo_pitch|2|civic|0|care:7,sk2:1|ช่วยโรยเส้นขอบสนาม|Help chalk the touchlines|Bantu menggambar garis lapangan|幫忙畫場邊線|Tumulong gumuhit ng linya
spo_shoot|spo_hoops|1|self_care|30|sk2:1,fat:1|ชู้ตคนเดียวสิบลูก|Take ten shots alone|Menembak sepuluh kali sendirian|一個人投十球|Sampung tira nang mag-isa
spo_count_balls|spo_balls_cage|1|civic|0|care:7,con:1|เดินเก็บลูกบอลกลับตะกร้า|Collect the stray balls|Kumpulkan bola yang tercecer|把散落的球撿回來|Pulutin ang mga nagkalat na bola
spo_spotter|spo_dumbbells|1|social|15|mate:2,mTrust:1|ช่วยประคองเวทให้คนข้าง ๆ|Spot someone while they lift|Bantu jaga orang yang angkat beban|幫旁邊的人護槓|Alalayan ang nagbubuhat
spo_stretch|spo_mats|0|rest|15|fat:-2|ยืดเส้นบนเบาะ|Stretch out on the mat|Peregangan di matras|在墊子上伸展|Mag-stretch sa banig
spo_chant|spo_bleachers|0|social|15|hap:1,mate:1|ซ้อมเชียร์กับคนข้าง ๆ|Practise a chant with a neighbour|Latihan yel dengan orang di sebelah|和旁邊的人練加油|Magsanay ng cheer sa katabi
spo_fill_water|spo_cooler|1|civic|0|care:7,con:1|เติมน้ำไว้ให้คนซ้อม|Refill the water for the players|Isi air untuk yang latihan|幫練習的人加水|Lagyan ng tubig para sa nag-eensayo
clb_browse|clb_directory|0|observe|15|hap:1|ไล่ดูว่าแต่ละชมรมทำอะไรกัน|See what each club gets up to|Lihat kegiatan tiap klub|看看每個社團在做什麼|Tingnan ang ginagawa ng bawat club
clb_beat|clb_drum_amp|1|self_care|30|sk3:1|ลองตีจังหวะง่าย ๆ|Try a simple beat|Coba ketukan sederhana|試打一段簡單的節奏|Subukan ang simpleng beat
clb_sing|clb_mic_stand|1|self_care|30|sk0:1|ร้องลองไมค์หนึ่งท่อน|Sing one line to test the mic|Nyanyi satu bait menguji mik|唱一句試麥|Kumanta ng isang linya sa mic
clb_sketch|clb_draft_tables|1|self_care|15|sk3:1|ร่างรูปเล่นหนึ่งแผ่น|Sketch something for fun|Buat satu sketsa|隨手畫一張草圖|Gumuhit ng isang sketch
clb_mix|clb_paints|1|craft|15|cr3:1|ผสมสีให้ได้เฉดที่อยากได้|Mix the exact shade you want|Campur cat sampai warnanya pas|調出想要的顏色|Haluin ang kulay na gusto mo
clb_play|clb_boardgames|1|social|15|mate:2,hap:1|เล่นบอร์ดเกมหนึ่งตาสั้น ๆ|Play one quick board game|Main satu ronde singkat|玩一局短短的桌遊|Maglaro ng isang mabilis na round
clb_order_plan|clb_plan_board|1|civic|15|sk1:1|ช่วยเรียงงานบนกระดาน|Help sort the plan on the board|Bantu mengurutkan rencana di papan|幫忙排好白板上的計畫|Tumulong ayusin ang plano sa board
clb_carry|clb_club_crates|2|civic|0|care:7,sk2:1|ยกลังอุปกรณ์เข้าที่|Haul the crates into place|Angkat peti ke tempatnya|把器材箱搬回原位|Buhatin ang kahon sa lugar
aud_centre|aud_stage_floor|0|observe|15|hap:1|ยืนหาจุดกลางเวที|Find centre stage|Cari titik tengah panggung|找到舞台正中央|Hanapin ang gitna ng entablado
aud_open_lines|aud_podium|1|self_care|15|sk0:1|ลองพูดเปิดงานสองประโยค|Try two opening lines|Coba dua kalimat pembuka|試講兩句開場白|Subukan ang dalawang pambungad
aud_knobs|aud_sound_mixer|1|craft|15|cr1:1|ดูว่าปุ่มไหนคุมไมค์ไหน|Learn which knob runs which mic|Pelajari tombol tiap mik|弄懂哪個鈕控制哪支麥|Alamin kung aling pihitan sa aling mic
aud_mic_check|aud_wireless_mics|1|civic|0|care:7,con:1|เช็กถ่านไมค์ทุกตัว|Check every mic battery|Periksa baterai semua mik|檢查每支麥克風的電池|Suriin ang baterya ng bawat mic
aud_pick_litter|aud_main_seats|1|civic|0|care:6,con:1|เดินเก็บขยะตามแถวที่นั่ง|Pick up litter along the rows|Punguti sampah di tiap baris|沿著座位撿垃圾|Pulutin ang kalat sa mga hilera
aud_hat|aud_prop_table|0|self_care|15|hap:1|ลองสวมหมวกประกอบฉาก|Try on a prop hat|Coba topi properti|試戴道具帽|Isukat ang sombrerong props
aud_greet|aud_checkin_desk|1|civic|15|con:1,repC:1|ช่วยเตรียมใบลงชื่อ|Help set out the sign-in sheets|Bantu menyiapkan daftar hadir|幫忙準備簽到表|Tumulong ihanda ang listahan
aud_snap|aud_photo_arch|0|social|15|hap:1,mate:1|ถ่ายรูปกับคนแถวนั้น|Take a photo with someone nearby|Foto dengan orang di dekatmu|和旁邊的人合照|Magpa-picture kasama ang iba
"""

# ลองทำอะไรเสี่ยง ๆ: id|item|effects|damage%|cause suffix|witness%|severity|th|en|id|zh|fil
RISKY = """
caf_cut_line|caf_coupon_booth|hap:2,fat:-1|15|x|65|1|แซงคิวตอนป้าเผลอ|Cut the line when nobody looks|Menyerobot antrean saat lengah|趁沒人注意插隊|Sumingit sa pila
caf_table_song|caf_table_long|hap:3,pop:2|40|x|80|2|ขึ้นไปร้องเพลงบนโต๊ะ|Sing standing on the table|Bernyanyi di atas meja|站到桌上唱歌|Kumanta sa ibabaw ng mesa
caf_spoon_flick|caf_cutlery_pot|hap:2,pop:1|45|x|60|1|ดีดถั่วใส่โต๊ะข้าง ๆ|Flick peas at the next table|Menjentik kacang ke meja sebelah|把豆子彈到隔壁桌|Magpitik ng gisantes sa kabilang mesa
cop_taste_first|cop_snack_shelf|hap:2,fat:-1|50|x|60|2|แกะชิมก่อนจ่ายเงิน|Open a bag before paying|Mencicipi sebelum bayar|還沒付錢就先開來吃|Tikman bago magbayad
cop_hand_copy|cop_copier|hap:2,pop:1|40|x|55|1|ถ่ายเอกสารมือตัวเอง|Photocopy your own hand|Fotokopi tanganmu sendiri|影印自己的手|I-photocopy ang sariling kamay
inf_bed_bounce|inf_beds_boy|hap:2,pop:1|45|x|70|2|กระโดดบนเตียง|Bounce on the bed|Melompat di ranjang|在床上跳|Tumalon-talon sa kama
inf_pillow_war|inf_bedding|hap:3,pop:1|50|x|65|1|ปาหมอนข้ามเตียง|Start a pillow fight|Perang bantal|打枕頭仗|Magbatuhan ng unan
toi_splash|toi_sinks|hap:3,pop:1|40|x|55|1|สาดน้ำใส่กันหน้าอ่าง|Have a water fight at the sinks|Main siram air di wastafel|在洗手台潑水|Magbasaan sa lababo
toi_swing_door|toi_stall_doors|hap:2|50|x|45|1|โหนประตูห้องน้ำเล่น|Swing on a stall door|Bergelantungan di pintu bilik|吊在廁所門上玩|Lumambitin sa pinto
spo_hang_rim|spo_hoops|hap:3,pop:2|45|x|75|2|โหนห่วงบาส|Hang from the rim|Bergelantungan di ring|吊在籃框上|Lumambitin sa ring
spo_ball_fan|spo_gym_fans|hap:2,pop:1|45|x|60|2|เตะบอลอัดพัดลม|Kick a ball at the fan|Menendang bola ke kipas|把球踢向風扇|Sipain ang bola sa bentilador
clb_drum_solo|clb_drum_amp|hap:3,pop:1|35|x|70|1|โซโล่กลองตอนห้องข้าง ๆ ซ้อม|Drum solo while others rehearse|Solo drum saat lainnya latihan|別人排練時打鼓獨奏|Mag-drum solo habang may nag-eensayo
clb_wall_paint|clb_paints|hap:2,pop:2|50|x|65|2|แอบเพนต์รูปบนกำแพง|Paint on the wall in secret|Melukis di dinding diam-diam|偷偷在牆上畫畫|Palihim na magpinta sa pader
aud_knee_slide|aud_stage_floor|hap:3,pop:1|30|x|60|1|สไลด์เข่าบนเวที|Knee slide across the stage|Meluncur dengan lutut di panggung|在舞台上滑跪|Mag-knee slide sa entablado
aud_disco|aud_hall_lights|hap:2,pop:2|45|x|75|2|เปิดปิดไฟเป็นจังหวะดิสโก้|Turn the lights into a disco|Jadikan lampu seperti disko|把燈光開成迪斯可|Gawing disco ang mga ilaw
"""
