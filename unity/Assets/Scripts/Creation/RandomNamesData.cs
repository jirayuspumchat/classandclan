using System;
using System.Collections.Generic;

namespace ClassAndClan.Creation
{
    /// <summary>
    /// ข้อมูลสุ่มชื่อชุดขยาย (สร้าง 2026-11-13) · รูปแบบ "ไทย=โรมัน|" · ไม่ซ้ำภายในชุดและไม่ซ้ำกับชุดเดิมใน RandomNames/SchoolSettingsCatalog
    /// ชื่อจริงรวมชุดเดิม 300 ต่อเพศ · ชื่อเล่นรวมชุดเดิม 500 ต่อเพศ · นามสกุลทั่วไป 312 · นามสกุลดัง 31 · โรงเรียนเพิ่ม 150 · ชื่อกลางเพิ่ม 20
    /// </summary>
    public static class RandomNamesData
    {
        const string MaleFirstRaw =
            "สมชาย=Somchai|สมศักดิ์=Somsak|สมพงษ์=Sompong|สมบัติ=Sombat|สมคิด=Somkid|สมเกียรติ=Somkiat|" +
            "สมนึก=Somnuek|สมยศ=Somyot|สมภพ=Somphop|สมโภชน์=Somphot|สุรศักดิ์=Surasak|สุรพล=Surapon|" +
            "สุเทพ=Suthep|สุพจน์=Supot|สุวิทย์=Suwit|สุรินทร์=Surin|สุเมธ=Sumet|สุภาพ=Suphap|" +
            "สุกิจ=Sukit|สุนทร=Sunthon|สุริยา=Suriya|สุรเชษฐ์=Surachet|สุธิพงษ์=Suthipong|สุพัฒน์=Suphat|" +
            "วิชัย=Wichai|วิรัช=Wirat|วิโรจน์=Wirot|วิเชียร=Wichian|วีระ=Weera|วีรพงษ์=Weerapong|" +
            "วรพล=Worapon|วรกฤต=Woragrit|วรากร=Worakon|วัชระ=Watchara|วัชรพล=Watcharapon|วิทวัส=Witthawat|" +
            "วุฒิพงษ์=Wutthipong|วุฒิชัย=Wutthichai|วศิน=Wasin|วิษณุ=Wisanu|วิศรุต=Wisarut|วิวัฒน์=Wiwat|" +
            "วีรภัทร=Weeraphat|วีรยุทธ=Weerayut|วริทธิ์=Warit|ประเสริฐ=Prasert|ประยุทธ=Prayut|ประพันธ์=Praphan|" +
            "ประวิทย์=Prawit|ประกอบ=Prakob|ประทีป=Prathip|ประจวบ=Prajuab|ประเทือง=Prathueang|ปรเมศวร์=Poramet|" +
            "ปราโมทย์=Pramote|ปริญญา=Parinya|ปิยพงษ์=Piyapong|ปิยะพันธ์=Piyaphan|ปัญญา=Panya|ปฏิพล=Patiphon|" +
            "ปภังกร=Paphangkorn|ปรัชญา=Pratchaya|ปุณณวิช=Punnawit|ชาติชาย=Chatchai|ชัยวัฒน์=Chaiwat|ชัยยุทธ=Chaiyut|" +
            "ชนินทร์=Chanin|ชนาธิป=Chanathip|ชลธี=Chonlathi|ชัยรัตน์=Chairat|ชานนท์=Chanon|ชัยณรงค์=Chainarong|" +
            "ชนะ=Chana|ชนม์=Chon|ชวิน=Chawin|ชยุต=Chayut|ชโลธร=Chalotorn|ณรงค์=Narong|" +
            "ณัฐพงษ์=Nattapong|ณัฐดนัย=Nattadanai|ณัฐนนท์=Nattanon|ณัฐกิตติ์=Nattakit|ณัฐภัทร=Nattaphat|ณภัทร=Naphat|" +
            "ณัฐสิทธิ์=Nattasit|ณัฐธนนท์=Natthanon|ณัฏฐกิตติ์=Natthakit|ธนวัฒน์=Thanawat|ธนพล=Thanaphon|ธนภัทร=Thanaphat|" +
            "ธนากร=Thanakon|ธนเดช=Thanadet|ธนชัย=Thanachai|ธนบดี=Thanabodi|ธีรพงษ์=Theerapong|ธีรศักดิ์=Theerasak|" +
            "ธีรวัฒน์=Theerawat|ธีธัช=Theethat|ธีรยุทธ=Theerayut|ธวัชชัย=Thawatchai|ธนิน=Thanin|ธาม=Tham|" +
            "ธัญ=Than|ธารา=Thara|ธนา=Thana|ธนัท=Thanat|ธิติ=Thiti|ธีรภาพ=Theeraphap|" +
            "ธรรมนูญ=Thammanoon|ธนทัต=Thanathat|กรณ์=Korn|กฤษณะ=Kritsana|กิตติ=Kitti|กิตติศักดิ์=Kittisak|" +
            "กิตติพงษ์=Kittiphong|เกรียงไกร=Kriangkrai|เกษม=Kasem|เกียรติศักดิ์=Kiattisak|กรวิชญ์=Korawit|กษิดิ์เดช=Kasitdet|" +
            "กันตพงศ์=Kantaphong|กิติพัฒน์=Kitiphat|กำพล=Kamphon|กมล=Kamon|กฤตธี=Krittathi|กิตติธัช=Kittithat|" +
            "คมสัน=Khomsan|คณิน=Khanin|ครรชิต=Khanchit|คมกริช=Khomkrit|คุณากร=Khunakorn|จักรพงษ์=Chakkraphong|" +
            "จักรกฤษณ์=Chakkrit|จิรายุ=Chirayu|จิรวัฒน์=Chirawat|จิรัฏฐ์=Chirat|เจษฎา=Chetsada|จตุพล=Chatuphon|" +
            "จตุรงค์=Chaturong|จรัส=Charat|จิตติพัฒน์=Chittiphat|จิรภัทร=Chiraphat|เจริญ=Charoen|ฉลอง=Chalong|" +
            "ฉัตรมงคล=Chatmongkol|ดนัย=Danai|ดิเรก=Direk|เดชา=Decha|เดชาธร=Dechathon|ดำรง=Damrong|" +
            "ดำรงค์=Damrongk|เดชอนันต์=Dechanan|ตรีเพชร=Triphet|ต่อศักดิ์=Tosak|เตชินท์=Tachin|ถาวร=Thawon|" +
            "ถิรวัฒน์=Thirawat|ทศพล=Thotsaphon|ทวีศักดิ์=Thaweesak|ทวี=Thawee|ทวีชัย=Thaweechai|เทพ=Thep|" +
            "ทัศนัย=Thatsanai|ทิวา=Thiwa|ทรงศักดิ์=Songsak|นพพร=Nopphon|นพรัตน์=Noppharat|นิพนธ์=Niphon|" +
            "นิกร=Nikorn|นิติพงษ์=Nitiphong|นิติ=Niti|นเรศ=Naret|นเรนทร์=Narain|นพวิชญ์=Nopphawit|" +
            "นันทพงศ์=Nanthaphong|นนทพัทธ์=Nonthaphat|นนท์=Non|นฤเบศ=Narubet|บุญชู=Bunchu|บุญเลิศ=Bunlert|" +
            "บุญส่ง=Bunsong|บุญมี=Bunmee|บัณฑิต=Bandit|บรรจง=Banjong|บดินทร์=Bodin|เบญจพล=Benchaphon|" +
            "พงศกร=Phongsakorn|พงศธร=Phongsathon|พงศ์พัฒน์=Phongphat|พิชิต=Phichit|พิพัฒน์=Phiphat|พีรวัส=Peerawat|" +
            "พีรภัทร=Peeraphat|พีรพัฒน์=Peeraphat|พิทักษ์=Phithak|พิสิษฐ์=Phisit|พัฒนพงษ์=Phattanaphong|พัสกร=Phatsakorn|" +
            "พัชรพล=Phatcharaphon|พลพิพัฒน์=Phonphiphat|พศวัต=Phasawat|พุทธิพงษ์=Phutthiphong|พรหมพิริยะ=Phromphiriya|ไพโรจน์=Phairot|" +
            "ไพบูลย์=Phaiboon|ไพรัช=Phairat|ภัทรพล=Phattharaphon|ภัทรกร=Phattharakorn|ภูวนาท=Phuwanat|ภูวดล=Phuwadon|" +
            "ภูวเดช=Phuwadet|ภาณุวัฒน์=Phanuwat|ภูมิพัฒน์=Phumiphat|ภูมิพัท=Phumiphat|ภาสกร=Phatsakorn|ภานุ=Phanu|" +
            "ภควัต=Phakawat|ภูเบศ=Phubet|มานะ=Mana|มานิต=Manit|มงคล=Mongkhon|มนตรี=Montri|" +
            "มนัส=Manat|มาโนช=Manot|เมธัส=Methat|เมธี=Methee|มิตร=Mit|ยุทธนา=Yutthana|" +
            "ยุทธ=Yut|ยศพล=Yotsaphon|ยงยุทธ=Yongyut|ยุทธพงษ์=Yutthaphong|ยอดชาย=Yodchai|รัชพล=Ratchaphon|" +
            "รณกร=Ronnakorn|รพีภัทร=Raphiphat|ราเชนทร์=Rachen|ราชันย์=Rachan|รังสรรค์=Rangsan|รุ่งโรจน์=Rungroj|" +
            "รุ่งเรือง=Rungruang|ฤทธิ์=Rit|ลือชัย=Luechai|ลิขิต=Likhit|ศักดิ์ชัย=Sakchai|ศุภชัย=Suphachai|" +
            "ศุภวัฒน์=Suphawat|ศุภณัฐ=Suphanat|ศรัณย์=Saran|ศิวกร=Siwakorn|ศิวัช=Siwat|ศิริชัย=Sirichai|" +
            "ศิรสิทธิ์=Sirasit|ศตวรรษ=Satawat|สิทธิชัย=Sitthichai|สิทธิศักดิ์=Sitthisak|สหรัฐ=Saharat|สรวิศ=Sarawit|" +
            "สันติ=Santi|สมพร=Somphon|สมัย=Samai|สาโรจน์=Saroj|สุวัฒน์=Suwat|สกล=Sakon|" +
            "เสริมศักดิ์=Semsak|เสรี=Seri|โสภณ=Sophon|อนุชิต=Anuchit|อนุพงษ์=Anuphong|อนันต์=Anan|" +
            "อรรถพล=Atthaphon|อรรถวิท=Atthawit|อัครพล=Akkharaphon|อานนท์=Anon|อภิชาติ=Aphichat|อภิสิทธิ์=Aphisit|" +
            "อภิวัฒน์=Aphiwat|อดิศักดิ์=Adisak|อดิศร=Adisorn|อมรเทพ=Amorathep|อัษฎา=Atsada|อติวิชญ์=Atiwit|" +
            "อิทธิพล=Itthiphon|อิศรา=Isara|อุดม=Udom|เอกชัย=Ekkachai|เอกพล=Ekkaphon|เอกพงษ์=Ekkaphong|";

        const string FemaleFirstRaw =
            "สมหญิง=Somying|สมใจ=Somjai|สมศรี=Somsri|สมสวย=Somsuay|สมฤดี=Somruedee|สุภาพร=Supaporn|" +
            "สุจิตรา=Sujitra|สุนิสา=Sunisa|สุกัญญา=Sukanya|สุดารัตน์=Sudarat|สุทธิดา=Sutthida|สุภัสสร=Supatsorn|" +
            "สุพัตรา=Suphattra|สุวรรณา=Suwanna|สุวิมล=Suwimon|สุมาลี=Sumalee|สุขุมาล=Sukhumal|สุทิน=Suthin|" +
            "สุนีย์=Sunee|สุปราณี=Supranee|วิภา=Wipa|วิภาวี=Wipawee|วิไลวรรณ=Wilaiwan|วิไล=Wilai|" +
            "วิลาวัลย์=Wilawan|วรรณา=Wanna|วรรณี=Wannee|วรางคณา=Warangkana|วริศรา=Warisara|วรินทร=Warinthon|" +
            "วรนุช=Woranuch|วราภรณ์=Waraporn|วันดี=Wandee|วันเพ็ญ=Wanphen|วนิดา=Wanida|วีรยา=Weeraya|" +
            "ประภา=Prapa|ประภัสสร=Praphatsorn|ประนอม=Pranom|ประณีต=Praneet|ปราณี=Pranee|ปรียา=Priya|" +
            "ปริศนา=Prisana|ปวันรัตน์=Pawanrat|ปาลิตา=Palita|ปิยะดา=Piyada|ปิยนุช=Piyanuch|ปิยะวรรณ=Piyawan|" +
            "ปนัดดา=Panadda|ปภาวี=Paphawee|ปณิตา=Panita|ปุณยนุช=Punyanuch|ปาณิสรา=Panisara|ชนิตา=Chanita|" +
            "ชนัญชิดา=Chananchida|ชญาภา=Chayapha|ชุติมา=Chutima|ชุติพร=Chutiporn|ชัญญา=Chanya|ชวัลรัตน์=Chawanrat|" +
            "ชไมพร=Chamaiporn|ชาลิสา=Chalisa|ณัฐชา=Nattacha|ณัฏฐณิชา=Natthanicha|ณัฐกานต์=Nattakan|ณัฐริกา=Nattarika|" +
            "ณิชกานต์=Nichakan|ณัฐณิชา=Natnicha|ณัฐนิชา=Natthanicha|ณัฐวดี=Nattawadee|ณัฐรินทร์=Nattarin|ณริศา=Narisa|" +
            "ธัญญารัตน์=Thanyarat|ธัญชนก=Thanchanok|ธัญญาลักษณ์=Thanyaluck|ธัญวรัตน์=Thanwarat|ธัญสุตา=Thansuta|ธนิษฐา=Thanitta|" +
            "ธนัญญา=Thananya|ธนภรณ์=Thanaporn|ธมลวรรณ=Thamonwan|ธาราทิพย์=Tharathip|ธิติมา=Thitima|ธิติยา=Thitiya|" +
            "ธวัลรัตน์=Thawanrat|กนกวรรณ=Kanokwan|กนกพร=Kanokporn|กนิษฐา=Kanittha|กัญญาณัฐ=Kanyanat|กัญญาวีร์=Kanyawee|" +
            "กาญจนา=Kanchana|กาญจนาภา=Kanchanapha|กุลสตรี=Kulsatree|กุลนันท์=Kulanan|กิ่งกาญจน์=Kingkan|กิตติยา=Kittiya|" +
            "เกศรา=Kesara|เกวลิน=Kewalin|ครองขวัญ=Khrongkhwan|คัทลียา=Khattaleeya|แคทรียา=Khaetreeya|จันทร์จิรา=Chanchira|" +
            "จุฑามาศ=Jutamas|จุฑารัตน์=Jutarat|จิรัชญา=Jiratchaya|จิรา=Jira|จินตนา=Jintana|จินตหรา=Jintara|" +
            "จิณห์=Jin|เจนนี่=Jenny|เจนสุดา=Jensuda|ฉัตรสุดา=Chatsuda|ฉวีวรรณ=Chaweewan|ดวงใจ=Duangjai|" +
            "ดวงพร=Duangporn|ดาวประกาย=Daoprakai|ดารณี=Daranee|ดารินทร์=Darin|ดวงกมล=Duangkamol|ดรุณี=Darunee|" +
            "ดลพร=Donlaporn|ตรีรัตน์=Treerat|ตรียา=Triya|ทิพย์สุดา=Thipsuda|ทิพยาภรณ์=Thipyaporn|ทรัพย์สิริ=Sapsiri|" +
            "ทัศนีย์=Thatsanee|ทักษพร=Thaksaporn|ทิชา=Thicha|นภัทร=Naphat|นภา=Napa|นงลักษณ์=Nongluck|" +
            "นงนุช=Nongnuch|นฤมล=Narumon|นริสา=Narisa|นลินทิพย์=Nalinthip|นวพร=Nawaphon|นวลจันทร์=Nuanchan|" +
            "นวลใย=Nuanyai|นัทธมน=Natthamon|นัฐนรี=Natthanaree|นันทิกา=Nanthika|นันทิยา=Nanthiya|นิภาพร=Nipaporn|" +
            "นิตยา=Nittaya|นิสา=Nisa|นุชจรี=Nuchjaree|นุชนารถ=Nuchnart|บุษบา=Busaba|บุษยา=Busaya|" +
            "บัวบูชา=Buaboocha|บุญเรือน=Bunruean|บุญญิสา=Bunyisa|เบญจมาศ=Benjamas|เบญญาภา=Benyapa|เบญจพร=Benchaporn|" +
            "พิมพ์ลดา=Pimlada|พิมพ์ใจ=Pimjai|พิมพ์พิศา=Pimphisa|พิมพ์นารา=Pimnara|พิมพ์วิภา=Pimwipa|พิมพ์ชนา=Pimchana|" +
            "พัชรี=Phatcharee|พัชรินทร์=Phatcharin|พัชรวรรณ=Phatcharawan|พรรณี=Phannee|พรทิพย์=Phonthip|พรรณพร=Phanphon|" +
            "พรพิมล=Phonphimon|พรชนก=Phonchanok|พิศมัย=Phitsamai|พิชญา=Phitchaya|พิมลรัตน์=Phimonrat|พิมพกานต์=Phimphakan|" +
            "พุทธชาด=Phutthachat|พลอยชมพู=Phloichomphu|พลอยนภัส=Phloinaphat|พิรุณพร=Phirunporn|เพ็ญนภา=Phennapha|เพชรา=Phetchara|" +
            "เพลินพิศ=Phloenphit|แพรวา=Phraewa|แพรพรรณ=Phraephan|ไพจิตร=Phaijit|ไพรินทร์=Phairin|ภัทราภรณ์=Phattharaporn|" +
            "ภัทรวดี=Phattharawadee|ภัทรสุดา=Phattharasuda|ภัสราภรณ์=Phatsaraporn|ภาวินี=Phawinee|ภิรมย์พร=Phirom|ภาณุมาศ=Phanumat|" +
            "มณีรัตน์=Maneerat|มณีรัตนา=Maneeratana|มณีวรรณ=Maneewan|มนัสนันท์=Manatsanan|มัลลิกา=Mallika|มาลี=Malee|" +
            "มาลินี=Malinee|มาริสา=Marisa|มาริษา=Marisa|เมทินี=Methinee|แมนสรวง=Maensuang|มธุรส=Mathuros|" +
            "ยุพา=Yupa|ยุพิน=Yupin|ยุวดี=Yuwadee|ยลดา=Yonlada|ยศวดี=Yotsawadee|รัชนีกร=Ratchaneekorn|" +
            "รัตนา=Rattana|รัตติกาล=Rattikan|รัญชนา=Ranchana|รุ่งทิวา=Rungthiwa|รุ่งนภา=Rungnapa|รุ่งฤดี=Rungruedee|" +
            "รพีพรรณ=Raphiphan|รสสุคนธ์=Rotsukhon|รสิตา=Rasita|ราตรี=Ratree|เรณู=Renu|เรไร=Renrai|" +
            "โรจนา=Rotjana|ลลิตา=Lalita|ลลนา=Lalana|ลัดดา=Ladda|ลดาวัลย์=Ladawan|ละมัย=Lamai|" +
            "ลิลลี่=Lily|ลภัสรดา=Lapatrada|ศิริลักษณ์=Siriluck|ศศิวิมล=Sasiwimon|ศศิธร=Sasithon|ศิริวรรณ=Siriwan|" +
            "ศิรประภา=Siraprapa|ศุภรัตน์=Suphrat|ศรีสุดา=Srisuda|ศรีไพร=Sripai|ศตพร=Sataporn|ศรินทิพย์=Sarinthip|" +
            "สิริพร=Siriporn|สิริกานต์=Sirikan|สิริยากร=Siriyakon|สิริญา=Siriya|สไบทิพย์=Sabaithip|สายใจ=Saijai|" +
            "สายชล=Saichon|สายสมร=Saisamon|สาวิตรี=Sawitree|สาลินี=Salinee|สมาพร=Samaporn|สรรพัชญา=Sappatchaya|" +
            "สรญา=Sorraya|เสาวลักษณ์=Saowaluck|เสาวภา=Saowapha|เสาวรส=Saowarot|โสภา=Sopha|โสภี=Sophee|" +
            "หทัยรัตน์=Hathairat|หัทยา=Hatthaya|อรทัย=Orathai|อรพรรณ=Oraphan|อรนุช=Oranuch|อรอนงค์=Oranong|" +
            "อรุณี=Arunee|อรสา=Orasa|อรพิน=Orapin|อัจฉราพร=Atcharaporn|อัญชลี=Anchalee|อัญชนา=Anchana|" +
            "อัญญา=Anya|อัญมณี=Anyamanee|อาทิตยา=Arthitya|อารีรัตน์=Areerat|อารียา=Areeya|อาภา=Apha|" +
            "อาภัสรา=Aphatsara|อภิชญา=Aphichaya|อมรรัตน์=Amornrat|อมรา=Amara|อมรวรรณ์=Amornwan|อุไรวรรณ=Uraiwan|" +
            "อุษา=Usa|อุทุมพร=Uthumphon|อิงอร=Ingorn|อินทิรา=Inthira|เอมิกา=Emika|เอื้อมพร=Euamporn|";

        const string MaleNickRaw =
            "แบงค์=Bank|ปั้น=Pan|เต้ย=Toey|เติ้ล=Tern|ออฟ=Off|อาร์ม=Arm|" +
            "ไอซ์=Ice|แจ็ค=Jack|จอห์น=John|เจมส์=James|เจ=Jay|เจย์=Jay|" +
            "ชิน=Chin|ชิต=Chit|ซี=Zee|ต้น=Ton|ตั้ม=Tum|ตั้ง=Tang|" +
            "ต่อ=To|ตุ้ย=Tui|โตโต้=Toto|ต๊อบ=Top|ทอย=Toy|ทอม=Tom|" +
            "ทัพ=Thap|ทีโอ=Teo|เท็น=Ten|ธีร์=Thee|ธาม=Tham|นิว=New|" +
            "นุ๊ก=Nook|บีม=Beam|บิ๊ก=Big|เบส=Bass|เบนซ์=Benz|เบน=Ben|" +
            "โบ๊ท=Boat|ปอ=Po|ปอนด์=Pond|ปิง=Ping|ปุ๊=Pu|ปาย=Pai|" +
            "ป้อม=Pom|เป๊ก=Peck|เปา=Pao|ฟิล์ม=Film|ฟลุ๊ค=Fluke|ฟอร์ม=Form|" +
            "ฟิวส์=Fuse|ภพ=Phop|ภีม=Pheem|ภูผา=Phupha|ม่อน=Mon|มาร์ค=Mark|" +
            "เมฆ=Mek|เมษ=Mes|โมส=Mos|ยิม=Yim|เยล=Yale|โย=Yo|" +
            "เอ=A|เอก=Ek|เอิร์ธ=Earth|เอิร์น=Earn|เอฟ=F|แอ๊ด=Ad|" +
            "แอม=Am|แอน=Ann|โอเว่น=Owen|โอ๊ค=Oak|โอ๋=Oh|อ๊อฟ=Of|" +
            "อ๊อป=Op|ออม=Aom|อั้ม=Am|อาร์ต=Art|อาทิตย์=Arthit|อุ้ม=Um|" +
            "อุ๋ย=Ui|อ้วน=Uan|อิน=In|อิ๊ด=Id|อัพ=Up|เก๋=Ke|" +
            "เก่า=Kao|เกมส์=Games|เกด=Ket|เกียร์=Gear|เกรท=Great|กันต์=Kan|" +
            "กั้ง=Kang|กอล์ฟ=Golf|กาย=Kai|กิ๊ฟ=Gift|กิตติ=Kitti|กุ๊ก=Kuk|" +
            "กุ๋ย=Kui|เก้ง=Keng|แก้ว=Kaeo|โก้=Ko|โกโก้=Coco|ไกด์=Guide|" +
            "ขวัญ=Khwan|ข้าวฟ่าง=Khaofang|ข้าวปั้น=Khaopan|ขิง=Khing|เข้ม=Khem|แข=Khae|" +
            "คิม=Kim|คิง=King|ครีม=Cream|เครื่อง=Khrueang|แค้ม=Kham|แคป=Cap|" +
            "โคล่า=Cola|ไคล์=Kai|งุ่น=Ngun|จุ้ย=Jui|จ๊อบ=Job|จ๊อก=Jok|" +
            "จอย=Joy|จัสติน=Justin|จั๊ม=Jum|จิม=Jim|จิน=Jin|จูน=June|" +
            "จ้อน=Jon|เจ็ท=Jet|เจตริน=Jetrin|เจษ=Jet|เจริญ=Charoen|แจ๊ก=Jack|" +
            "แจ๊คกี้=Jackie|โจ้=Jo|โจโจ้=Jojo|โจนัส=Jonas|โจเซฟ=Joseph|ใจ=Jai|" +
            "ใจดี=Jaidee|ฉลาม=Chalam|ฉัตร=Chat|ชาร์ป=Sharp|ชาร์ลี=Charlie|ชัช=Chat|" +
            "ชิ=Chi|ชิล=Chill|ชิลล์=Chill|ชุบ=Chub|เชน=Chain|เชอรี่=Cherry|" +
            "เช้า=Chao|เชฟ=Chef|แช่ม=Cham|โชติ=Chot|โชว์=Show|ไชโย=Chaiyo|" +
            "เซฟ=Save|เซน=Zen|แซง=Saeng|แซ่=Sae|โซนิค=Sonic|ไซร์=Size|" +
            "ไซ=Sai|ด้วง=Duang|ดอม=Dom|ด็อก=Dog|ดีน=Dean|ดีเจ=DJ|" +
            "เด่น=Den|เดฟ=Dave|เดี่ยว=Diao|เดียร์=Deer|แดง=Daeng|โดม=Dome|" +
            "โดนัท=Donut|ตาล=Tan|ตาว=Tao|ติ๊ง=Ting|ติ่ง=Ting|ตี๋=Tee|" +
            "ตุ้ม=Tum|ตู่=Tu|เต=Te|เต๋อ=Toe|เตย=Toei|เต้น=Ten|" +
            "เตอร์=Ter|แตงโม=Taengmo|แตงกวา=Taengkwa|แต๊ก=Taek|แต่ง=Taeng|โต้ง=Tong|" +
            "ไตเติ้ล=Title|ไทม์=Time|ไทเกอร์=Tiger|ทับทิม=Thapthim|ทะเล=Thale|ทอง=Thong|" +
            "ทอป=Top|ทิว=Thio|ทีน=Teen|ทีเจ=TJ|เท่ห์=The|เทอร์โบ=Turbo|" +
            "เทียม=Thiam|เท็นนิส=Tennis|แทน=Thaen|แทนไท=Thaentai|แท็กซี่=Taxi|โทนี่=Tony|" +
            "โท=Tho|โทนิค=Tonic|ธีร=Thira|ธันว์=Than|ธันย์=Than|ธนา=Thana|" +
            "ธีรพล=Theeraphon|นภ=Nop|น้ำ=Nam|น้ำตาล=Namtan|น้ำผึ้ง=Namphueng|น้ำฝน=Namfon|" +
            "นัน=Nan|น้อง=Nong|น้อย=Noi|นิ้ง=Ning|นิวตัน=Newton|นีโอ=Neo|" +
            "นุ=Nu|เน=Ne|เนส=Nes|เน็ท=Net|เนวิน=Nevin|แน็ต=Nat|" +
            "แนท=Nat|โนบิ=Nobi|โนอา=Noah|ไนท์=Night|ไนซ์=Nice|บ๊อบ=Bob|" +
            "บ๊อบบี้=Bobby|บัง=Bang|บัญชา=Banchar|บั๊ม=Bum|บาส=Bas|บาล=Ban|" +
            "บิว=Bew|บี=Bee|บีน=Bean|บุ๊ค=Book|บู=Bu|บูม=Boom|" +
            "เบ๊=Be|เบ=Be|เบสท์=Best|เบนจ์=Benj|เบียร์=Beer|แบ๊งค์=Bank|" +
            "แบ๊ว=Bao|แบ็ค=Back|แบงก์=Bank|โบ=Bo|โบนัส=Bonus|โบอิ้ง=Boeing|" +
            "ไบค์=Bike|ไบโอ=Bio|ปลาทู=Platu|ปลาย=Plai|ป่าน=Pan|ปอปอ=Popo|" +
            "ปุ้ม=Pum|ปุ้ย=Pui|ปู=Pu|ปูม=Pum|เป=Pe|เปิ้ล=Apple|" +
            "เป้ย=Poei|เป๋า=Pao|แป๊ะ=Pae|แป๋ว=Paeo|แป๊ป=Pep|โปรด=Prod|" +
            "โป้ง=Pong|โปเต้=Pote|โป๊ะ=Po|ไปป์=Pipe|ฟลุค=Fluke|ฟ้า=Fah|" +
            "ฟาร์ม=Farm|ฟิต=Fit|ฟุตบอล=Football|ฟอด=Fod|เฟรม=Frame|เฟรช=Fresh|" +
            "เฟิร์ส=First|เฟรดดี้=Freddy|แฟรงค์=Frank|แฟร์=Fair|โฟกัส=Focus|โฟล์ค=Folk|" +
            "โฟลด์=Fold|ไฟ=Fai|ไฟว์=Five|ภาม=Pham|ภู=Phu|ภูมิใจ=Phumjai|" +
            "มะนาว=Manao|มะขาม=Makham|มด=Mot|มังกร=Mangkon|มังคุด=Mangkhut|มัทฉะ=Matcha|" +
            "มาโนช=Manot|มาริโอ้=Mario|มาจิค=Magic|มิก=Mick|มิน=Min|มินท์=Mint|" +
            "มิลค์=Milk|มิกกี้=Mickey|มิว=Mew|มีน=Meen|มี=Mee|มุ้ย=Mui|" +
            "มุ้ง=Mung|มุกดา=Mukda|มูน=Moon|มูฟ=Move|มูซา=Musa|เมธ=Met|" +
            "เมธา=Metha|เม=Me|เมจิ=Meiji|เมลอน=Melon|เมจิก=Magic|เมาส์=Mouse|" +
            "แมน=Man|แมค=Mac|แมทธิว=Matthew|แม็ค=Mack|แมกซ์=Max|โมฬี=Molee|" +
            "โมโน=Mono|โมนา=Mona|โมเดล=Model|โมจิ=Mochi|ไมโล=Milo|ไมตรี=Maitri|" +
            "ยอดรัก=Yodrak|ยัง=Yang|ยูโด=Judo|ยูกิ=Yuki|เย=Ye|เย็น=Yen|" +
            "แยม=Yam|แย็ก=Yaek|โย่ง=Yong|รวี=Rawi|รอน=Ron|รักษ์=Rak|" +
            "ร็อค=Rock|ราม=Ram|ราฟา=Rafa|รีโม=Remo|รุจ=Ruj|รุ้ง=Rung|" +
            "รู=Ru|เรย์=Ray|เรียม=Riam|เรน=Rain|เรนโบว์=Rainbow|แรม=Ram|" +
            "แรงค์=Rank|แรลลี่=Rally|โรบิน=Robin|โรม=Rome|โร=Ro|ไรอัน=Ryan|" +
            "ไรท์=Write|ลอย=Loy|ลักกี้=Lucky|ลิโอ=Leo|ลิ=Li|ลุค=Look|" +
            "ลู=Lu|ลูกน้ำ=Luknam|ลูกปลา=Lukpla|เล็ก=Lek|เลโอ=Leo|เล้ง=Leng|" +
            "เลน=Lane|เลี้ยง=Liang|แล็ค=Lack|แล็ป=Lab|โล=Lo|โลมา=Loma|" +
            "ไลท์=Light|ไลค์=Like|วิน=Win|วินัย=Winai|วิทย์=Wit|วี=Vee|" +
            "วีโก้=Vigo|วีรชน=Weerachon|วู=Woo|วูดดี้=Woody|เวส=Wes|เวียร์=Weir|" +
            "เวสป้า=Vespa|แวน=Van|แว่น=Waen|โวลต์=Volt|ไวท์=White|ไวน์=Wine|" +
            "ศร=Son|ศิลป์=Sin|ศิษย์=Sit|ศิริ=Siri|สกอร์=Score|สร=Son|" +
            "สโตน=Stone|สตีฟ=Steve|สนุ๊ก=Snook|สปีด=Speed|สไปรท์=Sprite|สายลม=Sailom|" +
            "สายน้ำ=Sainam|สิงห์=Sing|สิงโต=Singto|สิน=Sin|สีฟ้า=Sifa|สุดยอด=Sudyod|" +
            "สุพรรณ=Suphan|สุรัตน์=Surat|สูง=Sung|เสือ=Suea|เสน=Sen|เสก=Sek|" +
            "เสียง=Siang|เสาร์=Sao|แสง=Saeng|แสนดี=Saendee|แสน=Saen|แสนสุข=Saensuk|" +
            "โสดา=Soda|โสฬส=Solot|ไซเรน=Siren|หมี=Mee|หมาป่า=Mapa|หม่อง=Mong|" +
            "หนึ่ง=Nueng|หนูนา=Nuna|หนุ่ม=Num|หลิน=Lin|หลวง=Luang|หวาน=Wan|" +
            "หวิว=Wio|หาญ=Han|เหม่ง=Meng|เหมา=Mao|แหม่ม=Maem|แหวน=Waen|" +
            "โหลด=Load|ใหม่=Mai|ไหมพรม=Maiphrom|อนันต์=Anan|อรรถ=At|อ๋อง=Ong|" +
            "อ๊อก=Ok|อินดี้=Indy|อินทร์=In|อี๊ด=Eed|อี๋=Ee|อุ้ย=Ui|" +
            "อุ๊=U|อู้=U|เอฟเฟค=Effect|เอกราช=Ekarat|เอเชีย=Asia|เอ็น=N|" +
            "เอ๊กซ์=X|เอ๊ะ=E|แอลวิน=Alvin|แอ๊บ=Ab|แอบ=Ap|โอปอ=Opal|" +
            "โอสถ=Osot|โอปป้า=Oppa|โอเค=Ok|ไอที=IT|ไอร่า=Aira|ไอ=I|";

        const string FemaleNickRaw =
            "พลอย=Ploy|พลอยใส=Ploysai|พิมพ์=Pim|ปิ่น=Pin|ปลายฟ้า=Plaifa|ปราง=Prang|" +
            "ปาย=Pai|ปุ๊กกี้=Pookie|เปรี้ยว=Priao|เปี้ยง=Piang|แป้ง=Paeng|แพร=Phrae|" +
            "แพม=Pam|แพนด้า=Panda|แพนเค้ก=Pancake|โปร=Pro|ฝน=Fon|ฝ้าย=Fai|" +
            "ฟิล์ม=Film|ฟิน=Fin|ฟาง=Fang|ฟางข้าว=Fangkhao|ฟูฟู=Fufu|เฟย์=Fay|" +
            "เฟิร์สท=First|แฟรี่=Fairy|แฟนซี=Fancy|แฟชั่น=Fashion|โฟกัส=Focus|โฟร์=Four|" +
            "ไฟ=Fai|มะนาว=Manao|มะขาม=Makham|มิ้นท์=Mint|มินนี่=Minnie|มิ้กกี้=Mickey|" +
            "มิลค์=Milk|มิกซ์=Mix|มิวสิค=Music|มิว=Mew|มีนา=Meena|มุก=Muk|" +
            "มุกดา=Mukda|มุ่ย=Mui|มุมิ=Mumi|มูมู=Mumu|มูน=Moon|เมษา=Maysa|" +
            "เมจิ=Meiji|เมลโล่=Mellow|เมโลดี้=Melody|เมรี=Meri|เมาส์=Mouse|เม็ดฟ้า=Metfa|" +
            "แมวน้ำ=Maewnam|แมกซ์=Max|แมนดี้=Mandy|โมโม่=Momo|โมจิ=Mochi|โมเดล=Model|" +
            "โมบาย=Mobile|โม=Mo|โมนิกา=Monika|ไมโล=Milo|ไอซ์=Ice|ไอริน=Irin|" +
            "ไอซี่=Icy|ไอติม=Icetim|อัญ=Anya|อัน=An|อานัส=Anas|อาย=Ai|" +
            "อาร์ม=Arm|อาทิ=Arthi|อาโป=Apo|อ้อม=Om|อ้อมใจ=Omjai|อ้อยใส=Oisai|" +
            "อ๋อ=Or|อ๊อต=Ot|อิงฟ้า=Ingfah|อิ้งค์=Ink|อิ่มเอม=Imaem|อิน=In|" +
            "อินทนิล=Inthanin|อีฟ=Eve|อีเว่น=Even|อีฟวี่=Evie|อุ้มบุญ=Umbun|อุ๋ม=Um|" +
            "อู๊ด=Ud|เอม=Aim|เอมี่=Amy|เอเลน=Elaine|เอ็มม่า=Emma|เอริน=Erin|" +
            "เอวา=Eva|เอิร์ธ=Earth|เอิ้น=Oen|เอ๋=Oe|แอน=Ann|แอนนา=Anna|" +
            "แอ๊บ=Ab|แอ๊ว=Ao|แอมป์=Amp|แอม=Am|แอบบี้=Abby|แอลิซ=Alice|" +
            "แอรี่=Airy|โอ๋=Oh|โอ๊ต=Oat|โอเล่=Ole|โอลา=Ola|โอฬาร=Olarn|" +
            "โอ้=O|ไอวี่=Ivy|เก๋ไก๋=Kekai|เกด=Ket|เกวลิน=Kewalin|เกตุ=Ket|" +
            "เกศ=Ket|เกศินี=Kesinee|เก้า=Kao|แก้มใส=Kaemsai|แกร=Kraeh|แกลลอน=Gallon|" +
            "แคท=Cat|แคนดี้=Candy|แคมปัส=Campus|แครอท=Carrot|แคตตี้=Katie|โกโก้=Coco|" +
            "โก๋=Ko|ไกด์=Guide|กอบกุล=Kopkun|กระต่าย=Kratai|กระแต=Kratae|กรีน=Green|" +
            "กริน=Krin|กลอย=Kloi|กล้วย=Kluay|กัญ=Kan|กัญญา=Kanya|กันยา=Kanya|" +
            "กัลลี=Kanlee|กานต์=Kan|กาญ=Kan|กาญจน์=Kan|กาหลง=Kalong|กิ๊ก=Gik|" +
            "กินนี=Kinnee|กีวี=Kiwi|กุ๊กไก่=Kukkai|กุหลาบ=Kulap|เกรซ=Grace|เกรซี่=Gracie|" +
            "เกลดิส=Gladys|ขวัญ=Khwan|ขวัญใจ=Khwanjai|ขวัญฟ้า=Khwanfa|ข้าวหอม=Khaohom|ข้าวฟ่าง=Khaofang|" +
            "ข้าวปั้น=Khaopan|ขิม=Khim|ขุนแผน=Khunphaen|เขียว=Khiao|เข็มทอง=Khemthong|เขมจิรา=Khemjira|" +
            "แข=Khae|ไข่มุก=Khaimuk|คริส=Chris|ครีม=Cream|ครีมมี่=Creamy|คลอเดีย=Claudia|" +
            "คลาร่า=Clara|คอสมอส=Cosmos|คัพเค้ก=Cupcake|คัทลียา=Cattleya|คุณหนู=Khunnu|คิตตี้=Kitty|" +
            "คิม=Kim|คิดดี=Khitdee|เคที=KT|แค=Khae|แคร์รอท=Carrot|โคโค่=Coco|" +
            "โคล่า=Cola|ไคล์=Kai|จ๊ะจ๋า=Jaja|จิ๊บ=Jib|จิ๋ว=Jiw|จินนี่=Ginny|" +
            "จี๊ด=Jeed|จีจี้=Gigi|จีโน่=Gino|จุ๊บ=Jub|จุ๋ม=Jum|จูน=June|" +
            "จูลี่=Julie|จูน่า=Juna|จูดี้=Judy|เจน=Jane|เจนนี่=Jenny|เจนจิ=Jenji|" +
            "เจี๊ยบ=Jiab|แจน=Jan|แจนนี่=Jannie|แจ๋ว=Jaew|แจ๊ก=Jack|โจ้=Jo|" +
            "โจโจ้=Jojo|โจแอนนา=Joanna|โจฮันนา=Johanna|ใจ=Jai|ใจเย็น=Jaiyen|ใจเพชร=Jaiphet|" +
            "ใจฟ้า=Jaifah|ไจยา=Jaiya|ฉัตร=Chat|ฉัตรชนก=Chatchanok|ฉายา=Chaya|เฉลา=Chalao|" +
            "เฉิดฉาย=Choetchai|ไฉน=Chai|ชมพู่=Chomphu|ชมพูนุท=Chomphunut|ชมชื่น=Chomchuen|ชนก=Chanok|" +
            "ชัญ=Chan|ชัยพร=Chaiphon|ชาล็อต=Charlotte|ชาร์ลี=Charlie|ชิโนบุ=Shinobu|ชิดชนก=Chitchanok|" +
            "ชิน=Shin|ชินา=China|ชินนี่=Shinny|ชีส=Cheese|ชีสเค้ก=Cheesecake|ชุดา=Chuda|" +
            "ชูใจ=Chujai|ชูศรี=Chusri|ชูตา=Chuta|เชอรีน=Cherin|เชียร์=Cheer|เช้า=Chao|" +
            "เชล=Shell|แชมเปญ=Champagne|แชมป์=Champ|โชคดี=Chokdee|โชติกา=Chotika|โชติ=Chot|" +
            "ไชย=Chai|ไชโย=Chaiyo|ซัน=Sun|ซันนี่=Sunny|ซาร่า=Sara|ซาร่าห์=Sarah|" +
            "ซาซ่า=Sasa|ซายูริ=Sayuri|ซีซ่า=Caesar|ซีนี่=Cini|ซิน=Sin|ซูซี่=Susie|" +
            "ซูมิ=Sumi|ซู=Su|ซูริ=Suri|เซเลน่า=Selena|เซ็นต์=Sent|เซรีน่า=Serena|" +
            "เซนต์=Saint|เซริน=Serin|แซนดี้=Sandy|แซม=Sam|แซนวิช=Sandwich|แซนน่า=Sanna|" +
            "โซดา=Soda|โซเฟี่ย=Sophie|ไซโล=Silo|ดอลลี่=Dolly|ดอริส=Doris|ดวงใจ=Duangjai|" +
            "ดาว=Dao|ดาราวดี=Daravadee|ดารา=Dara|ดาด้า=Dada|ดิว=Dew|ดิวา=Diwa|" +
            "ดีเจ=DJ|ดีน่า=Deena|ดี=Dee|ดีมี=Deemee|ดุสิตา=Dusita|เดือน=Duean|" +
            "เดซี่=Daisy|เดนิส=Denise|เดนนี่=Denny|เดไซร์=Desire|เดียร์=Deer|แดนซ์=Dance|" +
            "แดนนี่=Danny|แดรี่=Dairy|แดน=Dan|โดนัท=Donut|โดรีม=Dream|โดเรมี=Doremi|" +
            "ไดมอนด์=Diamond|ไดอาน่า=Diana|ไดโน=Dino|ไดรี=Diry|ตาลโตนด=Tantond|ตาตาล=Tatan|" +
            "ตั๊กแตน=Tukkataen|ตั้ม=Tum|ติ๊ก=Tik|ติ๋ว=Tio|ตุ้ม=Tum|ตูน=Toon|" +
            "ตู่=Tu|เตย=Toey|เต้ย=Toey|เต๋า=Tao|เต่าทอง=Taotong|แตงโม=Taengmo|" +
            "แตงไทย=Taengthai|แตงร้าน=Taengran|แต้ม=Taem|แต๊ก=Taek|แต้ว=Taew|โต=Toh|" +
            "โตน=Ton|โต้ง=Tong|ไตเติ้ล=Title|ไทม์=Time|ไทเกอร์=Tiger|ถ้วย=Thuay|" +
            "ถุงมือ=Thungmue|ทราย=Sai|ทีน่า=Tina|ทิวลิป=Tulip|ทอย=Toy|ทีม=Team|" +
            "แทมมี่=Tammy|ธันยา=Thanya|ธิดา=Thida|นภา=Napha|น้ำ=Nam|น้ำใส=Namsai|" +
            "น้ำตาล=Namtan|น้ำขิง=Namkhing|นุ่น=Nun|นุ้ย=Nui|นิว=New|นิน=Nin|" +
            "นีโน=Nino|เนย=Noei|แนน=Nan|แนนซี่=Nancy|โนอา=Noa|นุ๊ก=Nook|" +
            "นิสา=Nisa|นวย=Nuay|นาตาลี=Natalie|นารา=Nara|นาวา=Nawa|บีม=Beam|" +
            "เบล=Bell|เบลล่า=Bella|เบบี้=Baby|เบียร์=Beer|โบนัส=Bonus|บอล=Ball|" +
            "บุษบา=Busaba|ปอนด์=Pond|ป๊อป=Pop|ปั้น=Pan|ปุ๊ก=Puk|ปุ๋ย=Pui|" +
            "ปู=Pu|เปี๊ยก=Piak|เป็นต่อ=Pentor|แป๋ม=Paem|โป้=Po|โป๊ะ=Po|" +
            "พริม=Prim|พริมา=Prima|พริกไทย=Phrikthai|พัดชา=Phatcha|พิกุล=Phikun|พิงค์=Pink|" +
            "พิชชา=Phitcha|พีช=Peach|พีรญา=Peeraya|พุดตาน=Phuttan|พุทธ=Phut|แพทตี้=Patty|" +
            "โพ=Pho|ไพลิน=Phailin|ภัทรา=Phatra|ภาพ=Phap|ภูริ=Phuri|ภูผา=Phupha|" +
            "ภูใจ=Phujai|ยิปซี=Gypsy|ยูกิ=Yuki|ยูมิ=Yumi|ยูมี่=Yumi|ยูนิส=Eunice|" +
            "ยอดรัก=Yodrak|ยะหยา=Yaya|เยาวภา=Yaowapha|เย็นใจ=Yenjai|เย็นฤดี=Yenruedee|เยลลี่=Jelly|" +
            "เยส=Yes|แยม=Yam|แย้ม=Yaem|แย้มศรี=Yaemsri|โยโย่=Yoyo|โยธิน=Yothin|" +
            "รสริน=Rotsarin|รักษ์=Rak|รักใจ=Rakjai|รัญ=Ran|รัญชนา=Ranchana|รัศมี=Ratsami|" +
            "รัศมีแข=Ratsamikhae|ราเชล=Rachel|ราน=Ran|รินรดา=Rinrada|รินลดา=Rinlada|รินดา=Rinda|" +
            "รินรีน=Rinrin|ริสา=Risa|ริ้วรอย=Riowroi|รีน=Reen|รีม=Ream|รี=Ree|" +
            "รุ้ง=Rung|รูบี้=Ruby|รูมี่=Rumi|เรณู=Renu|เรย์=Ray|เรน=Rain|" +
            "เรนโบว์=Rainbow|เรียวใจ=Riaojai|เรือง=Rueang|เรไร=Renrai|ลลิน=Lalin|ลลิตา=Lalita|" +
            "ลภัส=Lapat|ลภัสรดา=Lapatrada|ลักกี้=Lucky|ลา=La|ลาเต้=Latte|ลาวัณย์=Lawan|" +
            "ลาวัลย์=Lawan|ลาริสา=Larisa|ลาร่า=Lara|ลำใย=Lamyai|ลำพู=Lamphu|ลิน=Lin|" +
            "ลินลา=Linla|ลินิน=Linin|ลิลา=Lila|ลิซ่า=Lisa|ลิซซี่=Lizzy|ลิป=Lip|" +
            "ลีลา=Leela|ลีน่า=Leena|ลีนา=Lina|ลูกชิ้น=Lukchin|ลูกตาล=Luktan|ลูกแก้ว=Lukkaeo|" +
            "ลูกปลา=Lukpla|ลูน่า=Luna|ลูซี่=Lucy|เลดี้=Lady|เลนส์=Lens|เล็ก=Lek|" +
            "เลาจ์=Lounge|เลียบ=Liap|แล็บ=Lab|แล=Lae|โลมา=Loma|โลชั่น=Lotion|" +
            "โลก=Lok|โล๊ะ=Lo|ไลลา=Layla|ไลท์=Light|ไลค์=Like|ไลอ้อน=Lion|";

        const string LastRaw =
            "สมบูรณ์=Somboon|สมบัติ=Sombat|สมศักดิ์=Somsak|สมใจ=Somjai|ศรีสุข=Srisuk|ศรีสมบัติ=Srisombat|" +
            "ศรีบุญ=Sriboon|ศรีใส=Srisai|ศรีนวล=Srinuan|ศรีเพชร=Sriphet|ศรีประเสริฐ=Sriprasert|ศรีมงคล=Srimongkhon|" +
            "ศรีดา=Srida|ศรีรัตน์=Srirat|ทองคำ=Thongkham|ทองใบ=Thongbai|ทองมา=Thongma|ทองเจริญ=Thongcharoen|" +
            "ทองประเสริฐ=Thongprasert|ทองเพ็ชร=Thongphet|ทองพูน=Thongphun|ทองเพียร=Thongphian|ทองดำ=Thongdam|แก้วมา=Kaewma|" +
            "แก้วสุข=Kaewsuk|แก้วคำ=Kaewkham|แก้วทอง=Kaewthong|แก้วพิลา=Kaewphila|แก้วจันทร์=Kaewchan|แก้วสว่าง=Kaewsawang|" +
            "แก้วดี=Kaewdee|แก้วปาน=Kaewpan|แก้วศรี=Kaewsri|แก้วรัตน์=Kaewrat|บุญเลิศ=Boonlert|บุญยืน=Boonyuen|" +
            "บุญสม=Boonsom|บุญธรรม=Boonthum|บุญล้อม=Boonlom|บุญชู=Boonchoo|บุญจันทร์=Boonchan|บุญส่ง=Boonsong|" +
            "บุญรอด=Boonrod|บุญศรี=Boonsri|บุญพา=Boonpha|สุขสบาย=Suksabai|สุขใจ=Sukjai|สุขประเสริฐ=Sukprasert|" +
            "สุขศรี=Suksri|สุขพันธ์=Sukphan|สุขทวี=Sukthawee|สุขวัฒน์=Sukwat|สุขเกิด=Sukkoet|จันทร์แจ่ม=Chanchaem|" +
            "จันทร์ทอง=Chanthong|จันทร์ดี=Chandee|จันทร์งาม=Channgam|จันทร์เจริญ=Chancharoen|จันทร์สุข=Chansuk|จันทร์โอชา=Chanocha|" +
            "จันทร์วิเศษ=Chanwiset|จันทรา=Chantra|จันทรเสน=Chantharasen|พรหมสุวรรณ=Phromsuwan|พรหมจันทร์=Phromchan|พรหมรักษ์=Phromrak|" +
            "พรหมมินทร์=Phrommin|พรหมพันธ์=Phromphan|พรหมบุตร=Phrombut|พรหมเทพ=Phromthep|พรหมนุกูล=Phromnukul|พรหมดี=Phromdee|" +
            "พรหมสุข=Phromsuk|วงศ์ไทย=Wongthai|วงศ์สว่าง=Wongsawang|วงศ์ประเสริฐ=Wongprasert|วงศ์สุริยะ=Wongsuriya|วงศ์เจริญ=Wongcharoen|" +
            "วงษ์ศรี=Wongsri|วงศ์เกียรติ=Wongkiat|วงษ์ทอง=Wongthong|วงศ์พรหม=Wongphrom|เจริญสุข=Charoensuk|เจริญชัย=Charoenchai|" +
            "เจริญวงศ์=Charoenwong|เจริญยิ่ง=Charoenying|เจริญกิจ=Charoenkit|เจริญธรรม=Charoentham|เจริญยศ=Charoenyot|เจริญพงศ์=Charoenphong|" +
            "รัตนชัย=Rattanachai|รัตนากร=Rattanakorn|รัตนประภา=Rattanaprapha|รัตนโชติ=Rattanachot|รัตนศิริ=Rattanasiri|รัตนทรัพย์=Rattanasap|" +
            "รัตนา=Rattana|รัตนวิจิตร=Rattanawijit|ใจเย็น=Jaiyen|ใจงาม=Jaingam|ใจเพชร=Jaiphet|ใจหาญ=Jaihan|" +
            "ใจดำรง=Jaidamrong|มั่นใจ=Manjai|มั่นศักดิ์=Mansak|ประเสริฐ=Prasert|ประเสริฐศักดิ์=Prasertsak|ประสพ=Prasop|" +
            "ประทุม=Prathum|ประดิษฐ์=Pradit|ประมวล=Pramuan|ประชา=Pracha|สมสุข=Somsuk|สมนึก=Somnuek|" +
            "สมภพ=Somphop|ธนพัฒน์=Thanaphat|ธนาวุฒิ=Thanawut|ธนรัตน์=Thanarat|ธนกิจ=Thanakit|ธนศักดิ์=Thanasak|" +
            "วัฒนา=Wattana|วัฒนากร=Wattanakorn|วัฒนพานิช=Wattanaphanit|วัฒนชัย=Wattanachai|วัฒนาวงศ์=Wattanawong|วัฒนธรรม=Wattanatham|" +
            "วัฒนไพบูลย์=Wattanaphaiboon|วัฒนะ=Wattana|พิพัฒน์=Phiphat|พิมพ์สวัสดิ์=Phimsawat|พิชัย=Phichai|พิริยะ=Phiriya|" +
            "พิบูลย์=Phiboon|พิทยา=Phitthaya|พิสุทธิ์=Phisut|สุวรรณรัตน์=Suwannarat|สุวรรณศรี=Suwannasri|สุวรรณะ=Suwanna|" +
            "สุวรรณคีรี=Suwannakhiri|สุวรรณประเสริฐ=Suwannaprasert|สุวรรณมาลี=Suwannamalee|ชัยชนะ=Chaichana|ชัยศรี=Chaisri|ชัยมงคล=Chaimongkhon|" +
            "ชัยพร=Chaiphon|ชัยยะ=Chaiya|ชัยรัตน์=Chairat|ชัยโชค=Chaichok|กิตติวงศ์=Kittiwong|กิตติคุณ=Kittikhun|" +
            "กิตติพงษ์=Kittiphong|กิตติสุข=Kittisuk|กิตติชัย=Kittichai|ธรรมรงค์=Thammarong|ธรรมสาร=Thammasan|ธรรมจักร=Thammachak|" +
            "ธรรมรักษ์=Thammarak|นามวงศ์=Namwong|นามเมือง=Nammueang|นาคทอง=Nakthong|นาคประเสริฐ=Nakprasert|นาคเกิด=Nakkoet|" +
            "นาคมี=Nakmee|นาคพันธ์=Nakphan|นาคสวัสดิ์=Naksawat|ขุนศรี=Khunsri|ขุนพิทักษ์=Khunphithak|คงมั่น=Khongman|" +
            "คงสุข=Khongsuk|คงสวัสดิ์=Khongsawat|คงสิน=Khongsin|คงดี=Khongdee|เกตุทอง=Kettong|เกษมศรี=Kasemsri|" +
            "เกษตรสุวรรณ=Kasetsuwan|เกียรติสุข=Kiatsuk|เกียรติกุล=Kiatikul|ไชยสิทธิ์=Chaisit|ไชยเสน=Chaisen|ไชยมงคล=Chaimongkhon|" +
            "ดวงแก้ว=Duangkaeo|ดวงดี=Duangdee|ดวงจันทร์=Duangchan|ดวงเงิน=Duangngoen|ตั้งใจ=Tangjai|ตั้งสกุล=Tangsakul|" +
            "ตั้งเจริญ=Tangcharoen|ถาวรศักดิ์=Thawonsak|ถิ่นทอง=Thinthong|ทรัพย์มี=Sapmee|ทรัพย์เจริญ=Sapcharoen|ทรัพย์ศรี=Sapsri|" +
            "นพรัตน์=Noppharat|นพเก้า=Nopphakao|นพวงศ์=Nopphawong|บรรเทา=Banthao|บุตรทอง=Butthong|บุตรสุข=Butsuk|" +
            "ปัญญาดี=Panyadee|ปัญญาทอง=Panyathong|ปานทอง=Panthong|ปานแก้ว=Pankaeo|ปานเพ็ชร=Panphet|ผลทวี=Phonthawee|" +
            "ผลเจริญ=Phoncharoen|ผลศิริ=Phonsiri|ฟูสกุล=Fusakul|ภักดีวงศ์=Phakdiwong|ภูมิพัฒน์=Phumiphat|ภูมิรัตน์=Phumirat|" +
            "ภูมิพงษ์=Phumiphong|ภู่ทอง=Phuthong|ภู่เงิน=Phungoen|มงคลชัย=Mongkhonchai|มงคลสุข=Mongkhonsuk|มณีรัตน์=Maneerat|" +
            "มณีโชติ=Maneechot|มณีทอง=Maneethong|มาลี=Malee|มีชัย=Meechai|มีทรัพย์=Meesap|มีศรี=Meesri|" +
            "มีเงิน=Meengoen|มีบุญ=Meeboon|ยอดแก้ว=Yodkaeo|ยอดสุข=Yodsuk|ยอดศรี=Yodsri|ยิ้มศรี=Yimsri|" +
            "ยุวพันธ์=Yuwaphan|รอดทอง=Rodthong|รอดศรี=Rodsri|รุ่งเรือง=Rungruang|รุ่งทิวา=Rungthiwa|รุ่งสว่าง=Rungsawang|" +
            "ลาภมี=Lapmee|ลาภศรี=Lapsri|วรรณทอง=Wanthong|วรรณสุข=Wansuk|วิเศษ=Wiset|วิเศษศรี=Wisetsri|" +
            "วิชัย=Wichai|วิริยะ=Wiriya|ศักดิ์สิทธิ์=Saksit|ศิริวงศ์=Siriwong|ศิริทรัพย์=Sirisap|ศิริรัตน์=Sirirat|" +
            "ศิลาทอง=Silathong|สนิท=Sanit|สนอง=Sanong|สายสุข=Saisuk|สายบุญ=Saiboon|สายแก้ว=Saikaeo|" +
            "สิงห์ใจ=Singjai|สิทธิชัย=Sitthichai|สิทธิศักดิ์=Sitthisak|สุริยะ=Suriya|สุริยะกุล=Suriyakul|สุทธิ=Sutthi|" +
            "สุธรรม=Suthamma|สุนทรวงศ์=Sunthonwong|สุรชัย=Surachai|สุวิทย์=Suwit|สุภาวงศ์=Suphawong|เสริมศรี=Semsri|" +
            "แสนสุข=Saensuk|แสงสว่าง=Saengsawang|แสงอรุณ=Saengarun|แสนดี=Saendee|แสนสบาย=Saensabai|โสภณ=Sophon|" +
            "หอมจันทร์=Homchan|หอมหวน=Homhuan|หอมทอง=Homthong|หาญกล้า=Hankla|หาญชนะ=Hanchana|หมั่นเพียร=Manphian|" +
            "หวังมี=Wangmee|อินทร์แก้ว=Inkaeo|อินทร์ทอง=Inthong|อินทรศรี=Inthrasri|อินทรประเสริฐ=Inthraprasert|อุดมสุข=Udomsuk|" +
            "อุดมทรัพย์=Udomsap|อุดมผล=Udomphon|อุทัย=Uthai|อุ่นใจ=Unjai|อ่อนศรี=Onsri|อ่อนละมุน=Onlamun|" +
            "อัศวิน=Atsawin|อนันตชัย=Anantachai|อนุสรณ์=Anuson|อนุกูล=Anukul|อรุณวงศ์=Arunwong|อรุณรัตน์=Arunrat|" +
            "อภัยวงศ์=Aphaiwong|อภิรักษ์=Aphirak|เอี่ยมสะอาด=Iamsa-at|เอี่ยมทอง=Iamthong|เอกชัย=Ekkachai|เอื้อสกุล=Ueasakul|";

        const string RichLastRaw =
            "ธนาวัฒน์กุล=Thanawatkul|จิรโรจน์วงศ์=Chirarojwong|ศิริรุ่งโรจน์กุล=Sirirungrojkul|วิริยะภิรมย์=Wiriyaphirom|อมรเกษตรกุล=Amornkasetkul|ตั้งวัฒนาพานิช=Tangwattanaphanit|" +
            "เจียรวัฒนากุล=Chiarawattanakul|สุรเกียรติสกุล=Surakiatsakul|พัฒนกิจไพศาล=Phatthanakitphaisan|รุ่งเรืองสกุล=Rungruangsakul|ไพบูลย์ทรัพย์สิน=Phaiboonsapsin|อัครวิบูลย์กุล=Akkharawiboonkul|" +
            "เลิศวัฒนากุล=Lertwattanakul|มหาวงศ์พาณิชย์=Mahawongphanit|บุญรักษ์ธนกุล=Boonraksthanakul|ชัยสิริวัฒน์กุล=Chaisiriwatkul|ธรรมสถิตย์กุล=Thammasathitkul|วัฒนาภิรมย์กุล=Wattanaphiromkul|" +
            "สิริมงคลกุล=Sirimongkhonkul|ตรีรัตนไพศาล=Treeratphaisan|นันทวงศ์พาณิชย์=Nanthawongphanit|โชติพัฒน์กุล=Chotphatkul|พิพัฒน์ธนกุล=Phiphatthanakul|มงคลชัยสกุล=Mongkhonchaisakul|" +
            "ศรีวิไลธนากร=Sriwilaithanakorn|กิตติวัฒน์กุล=Kittiwatkul|ภิรมย์ศักดิ์กุล=Phiromsakkul|วิจิตรพาณิชย์=Wijitphanit|อนันตสกุลกุล=Anantasakulkul|เกษมทรัพย์กุล=Kasemsapkul|" +
            "สุขุมวิทกุล=Sukhumwitkul|";

        const string SchoolRaw =
            "โรงเรียนศรีสุขวิทยา=Srisuk Witthaya School|โรงเรียนศรีสว่างวิทยา=Srisawang Witthaya School|โรงเรียนรุ่งทิวาวิทยา=Rungthiwa Witthaya School|โรงเรียนรุ่งตะวันศึกษา=Rungtawan Suksa School|โรงเรียนรุ่งโรจน์วิทยา=Rungroj Witthaya School|โรงเรียนรุ่งเรืองวิทยาคม=Rungruang Witthayakhom School|" +
            "โรงเรียนธารทองศึกษา=Thanthong Suksa School|โรงเรียนธารน้ำใสวิทยา=Thannamsai Witthaya School|โรงเรียนธารารัตน์วิทยา=Tharart Witthaya School|โรงเรียนธารปัญญาวิทยา=Thanpanya Witthaya School|โรงเรียนบัวทองวิทยา=Buathong Witthaya School|โรงเรียนบัวแก้วศึกษา=Buakaeo Suksa School|" +
            "โรงเรียนบัวบานวิทยา=Buaban Witthaya School|โรงเรียนบัวหลวงวิทยา=Bualuang Witthaya School|โรงเรียนมะลิวัลย์วิทยา=Maliwan Witthaya School|โรงเรียนมะลิทองศึกษา=Malithong Suksa School|โรงเรียนมณีทองวิทยา=Maneethong Witthaya School|โรงเรียนมณีรัตน์ศึกษา=Maneerat Suksa School|" +
            "โรงเรียนมงคลวิทยา=Mongkhon Witthaya School|โรงเรียนมงคลศึกษา=Mongkhon Suksa School|โรงเรียนวัฒนาวิทยา=Wattana Witthaya School|โรงเรียนวัฒนาศึกษา=Wattana Suksa School|โรงเรียนวัฒนพิทยา=Wattana Phitthaya School|โรงเรียนสุขสันต์วิทยา=Suksan Witthaya School|" +
            "โรงเรียนสุขสบายวิทยา=Suksabai Witthaya School|โรงเรียนสุขเกษมศึกษา=Sukkasem Suksa School|โรงเรียนสุขใจวิทยา=Sukjai Witthaya School|โรงเรียนสุวรรณวิทยา=Suwan Witthaya School|โรงเรียนสุวรรณศึกษา=Suwan Suksa School|โรงเรียนสุวรรณภูมิวิทยา=Suwannaphum Witthaya School|" +
            "โรงเรียนสุรีย์วิทยา=Suree Witthaya School|โรงเรียนสุริยาวิทยา=Suriya Witthaya School|โรงเรียนสุริยะศึกษา=Suriya Suksa School|โรงเรียนจันทราวิทยา=Chantra Witthaya School|โรงเรียนจันทร์เพ็ญศึกษา=Chanphen Suksa School|โรงเรียนจันทร์ทองวิทยา=Chanthong Witthaya School|" +
            "โรงเรียนจันทร์สว่างวิทยา=Chansawang Witthaya School|โรงเรียนเจริญวิทยา=Charoen Witthaya School|โรงเรียนเจริญศึกษา=Charoen Suksa School|โรงเรียนเจริญธรรมวิทยา=Charoentham Witthaya School|โรงเรียนเจริญรัตน์วิทยา=Charoenrat Witthaya School|โรงเรียนชัยมงคลวิทยา=Chaimongkhon Witthaya School|" +
            "โรงเรียนชัยชนะวิทยา=Chaichana Witthaya School|โรงเรียนชัยวัฒน์ศึกษา=Chaiwat Suksa School|โรงเรียนชัยพฤกษ์วิทยา=Chaiphruek Witthaya School|โรงเรียนไชยวิทยา=Chaiya Witthaya School|โรงเรียนไชยศึกษา=Chaiya Suksa School|โรงเรียนกาญจนวิทยา=Kanchana Witthaya School|" +
            "โรงเรียนกาญจนาศึกษา=Kanchana Suksa School|โรงเรียนกัลยาณวิทยา=Kanlayana Witthaya School|โรงเรียนกัลยาศึกษา=Kanlaya Suksa School|โรงเรียนกมลวิทยา=Kamon Witthaya School|โรงเรียนกมลาศึกษา=Kamala Suksa School|โรงเรียนเกษมวิทยา=Kasem Witthaya School|" +
            "โรงเรียนเกียรติวิทยา=Kiat Witthaya School|โรงเรียนเกียรติศึกษา=Kiat Suksa School|โรงเรียนเกียรติสุขวิทยา=Kiatsuk Witthaya School|โรงเรียนแก้วกาญจน์วิทยา=Kaewkan Witthaya School|โรงเรียนแก้วมณีวิทยา=Kaewmanee Witthaya School|โรงเรียนแก้วสว่างวิทยา=Kaewsawang Witthaya School|" +
            "โรงเรียนแก้วใสศึกษา=Kaewsai Suksa School|โรงเรียนทองสุขวิทยา=Thongsuk Witthaya School|โรงเรียนทองประเสริฐวิทยา=Thongprasert Witthaya School|โรงเรียนทองใบวิทยา=Thongbai Witthaya School|โรงเรียนทองดีศึกษา=Thongdee Suksa School|โรงเรียนทิพย์วิทยา=Thip Witthaya School|" +
            "โรงเรียนทิพยรัตน์ศึกษา=Thipphayarat Suksa School|โรงเรียนทิวาวิทยา=Thiwa Witthaya School|โรงเรียนทิวทัศน์วิทยา=Thiwthat Witthaya School|โรงเรียนธรรมวิทยา=Tham Witthaya School|โรงเรียนธรรมรัตน์วิทยา=Thammarat Witthaya School|โรงเรียนธรรมโชติวิทยา=Thammachot Witthaya School|" +
            "โรงเรียนนวพรวิทยา=Nawaphon Witthaya School|โรงเรียนนวรัตน์วิทยา=Nawarat Witthaya School|โรงเรียนนวลจันทร์วิทยา=Nuanchan Witthaya School|โรงเรียนนันทวิทยา=Nantha Witthaya School|โรงเรียนนันทนาศึกษา=Nantana Suksa School|โรงเรียนนพรัตน์วิทยา=Noppharat Witthaya School|" +
            "โรงเรียนนพคุณศึกษา=Nopphakhun Suksa School|โรงเรียนประชาวิทยา=Pracha Witthaya School|โรงเรียนประชาสุขศึกษา=Prachasuk Suksa School|โรงเรียนประสิทธิ์วิทยา=Prasit Witthaya School|โรงเรียนประเสริฐวิทยา=Prasert Witthaya School|โรงเรียนปัญญาวิทยา=Panya Witthaya School|" +
            "โรงเรียนปัญญานุสรณ์=Panyanuson School|โรงเรียนปัญญาภิรมย์ศึกษา=Panyaphirom Suksa School|โรงเรียนปิยะวิทยา=Piya Witthaya School|โรงเรียนพิทักษ์วิทยา=Phithak Witthaya School|โรงเรียนพิชัยวิทยา=Phichai Witthaya School|โรงเรียนพิมลวิทยา=Phimon Witthaya School|" +
            "โรงเรียนพิมานศึกษา=Phiman Suksa School|โรงเรียนพิพัฒน์วิทยา=Phiphat Witthaya School|โรงเรียนพัฒนาวิทยา=Phatthana Witthaya School|โรงเรียนพรหมวิทยา=Phrom Witthaya School|โรงเรียนพรหมประเสริฐศึกษา=Phromprasert Suksa School|โรงเรียนพรวิทยา=Phon Witthaya School|" +
            "โรงเรียนพรพิทยา=Phon Phitthaya School|โรงเรียนภูมิวิทยา=Phum Witthaya School|โรงเรียนภูมิพัฒน์ศึกษา=Phumiphat Suksa School|โรงเรียนภูมิปัญญาวิทยา=Phumpanya Witthaya School|โรงเรียนภูผาวิทยา=Phupha Witthaya School|โรงเรียนภัทรวิทยา=Phatthara Witthaya School|" +
            "โรงเรียนภัทรศึกษา=Phatthara Suksa School|โรงเรียนรัตนวิทยา=Rattana Witthaya School|โรงเรียนรัตนศึกษา=Rattana Suksa School|โรงเรียนรัตนโกสินทร์วิทยา=Rattanakosin Witthaya School|โรงเรียนลำดวนวิทยา=Lamduan Witthaya School|โรงเรียนวิริยะวิทยา=Wiriya Witthaya School|" +
            "โรงเรียนวิริยะศึกษา=Wiriya Suksa School|โรงเรียนวิจิตรวิทยา=Wijit Witthaya School|โรงเรียนวิชชาวิทยา=Wichcha Witthaya School|โรงเรียนศิริวิทยา=Siri Witthaya School|โรงเรียนศิริศึกษา=Siri Suksa School|โรงเรียนศิริมงคลวิทยา=Sirimongkhon Witthaya School|" +
            "โรงเรียนศิลปะวิทยา=Sinlapa Witthaya School|โรงเรียนศรีนครวิทยา=Srinakhon Witthaya School|โรงเรียนศรีนครศึกษา=Srinakhon Suksa School|โรงเรียนศรีวัฒนาวิทยา=Sriwattana Witthaya School|โรงเรียนศรีประชาวิทยา=Sriphracha Witthaya School|โรงเรียนสมบูรณ์วิทยา=Somboon Witthaya School|" +
            "โรงเรียนสมบูรณ์ศึกษา=Somboon Suksa School|โรงเรียนสามัคคีวิทยา=Samakkhi Witthaya School|โรงเรียนสามัคคีศึกษา=Samakkhi Suksa School|โรงเรียนสันติวิทยา=Santi Witthaya School|โรงเรียนสันติสุขศึกษา=Santisuk Suksa School|โรงเรียนสายธารวิทยา=Saithan Witthaya School|" +
            "โรงเรียนสายใจวิทยา=Saijai Witthaya School|โรงเรียนแสงทองวิทยา=Saengthong Witthaya School|โรงเรียนแสงอรุณวิทยา=Saengarun Witthaya School|โรงเรียนแสงจันทร์ศึกษา=Saengchan Suksa School|โรงเรียนแสงสว่างวิทยา=Saengsawang Witthaya School|โรงเรียนหิรัญวิทยา=Hiran Witthaya School|" +
            "โรงเรียนหิรัญศึกษา=Hiran Suksa School|โรงเรียนอรุณวิทยา=Arun Witthaya School|โรงเรียนอรุณศึกษา=Arun Suksa School|โรงเรียนอรุณประดิษฐ์วิทยา=Arunpradit Witthaya School|โรงเรียนอนุสรณ์วิทยา=Anuson Witthaya School|โรงเรียนอนุสรณ์ศึกษา=Anuson Suksa School|" +
            "โรงเรียนอัครวิทยา=Akkhara Witthaya School|โรงเรียนอุดมวิทยา=Udom Witthaya School|โรงเรียนอุดมศึกษา=Udom Suksa School|โรงเรียนอุดมสุขวิทยา=Udomsuk Witthaya School|โรงเรียนเอกวิทยา=Ek Witthaya School|โรงเรียนเอกชัยวิทยา=Ekkachai Witthaya School|" +
            "โรงเรียนต้นกล้าศึกษา=Tonkla Suksa School|โรงเรียนตะวันใหม่วิทยา=Tawanmai Witthaya School|โรงเรียนตะวันฉายวิทยา=Tawanchai Witthaya School|โรงเรียนดวงตะวันวิทยา=Duangtawan Witthaya School|โรงเรียนดวงใจวิทยา=Duangjai Witthaya School|โรงเรียนดาวรุ่งวิทยา=Daorung Witthaya School|";

        public static readonly string[] Middle =
        {
            "Adam", "Alan", "Amy", "Anthony", "Daniel", "Edward", "Emma", "George", "Henry", "Isabel", "Jack", "Julia", "Laura", "Lily", "Mark", "Nathan", "Olivia", "Oscar", "Paul", "Sophie"
        };

        public static readonly (string th, string roman)[] MaleFirst = Parse(MaleFirstRaw);
        public static readonly (string th, string roman)[] FemaleFirst = Parse(FemaleFirstRaw);
        public static readonly (string th, string roman)[] MaleNick = Parse(MaleNickRaw);
        public static readonly (string th, string roman)[] FemaleNick = Parse(FemaleNickRaw);
        public static readonly (string th, string roman)[] Last = Parse(LastRaw);

        /// <summary>นามสกุลดัง: โอกาสสุ่มเจอ RandomNames.RichSurnameChance และมาพร้อมฐานะครอบครัวรวย</summary>
        public static readonly (string th, string roman)[] RichLast = Parse(RichLastRaw);

        public static readonly (string th, string roman)[] Schools = Parse(SchoolRaw);

        public static (string th, string roman)[] Parse(string raw)
        {
            var list = new List<(string, string)>();
            foreach (var part in raw.Split('|'))
            {
                var p = part.Trim();
                if (p.Length == 0) continue;
                int i = p.IndexOf('=');
                list.Add((p.Substring(0, i), p.Substring(i + 1)));
            }
            return list.ToArray();
        }
    }
}
