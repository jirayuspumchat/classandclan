using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Dev
{
    /// <summary>
    /// เครื่องมือตรวจหน้าจอ: เปิดเกมด้วย -cc-screenshot path.png แล้วเกมจะถ่ายภาพจอและปิดตัวเอง
    /// -cc-delay วินาที (ค่าเริ่มต้น 3) รอก่อนถ่าย ใส่หลายค่าคั่นด้วยจุลภาคเพื่อถ่ายหลายภาพ (path_1.png, path_2.png …)
    /// -cc-nosave ดูหน้าเปิดเกมแบบไม่มีเซฟ · ถ้าไม่ใส่ -cc-screenshot จะไม่ทำอะไรเลย
    /// </summary>
    public class DevScreenshot : MonoBehaviour
    {
        string _path;
        float[] _times = { 3f };
        bool _noSave;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-cc-screenshot");
            if (i < 0 || i + 1 >= args.Length) return;

            // หน้าต่างทดสอบมักไม่ได้อยู่ด้านหน้า ถ้าไม่สั่ง เกมจะหยุดเดินและภาพจะผิดจังหวะ
            Application.runInBackground = true;

            var go = new GameObject("DevScreenshot");
            DontDestroyOnLoad(go);
            var shot = go.AddComponent<DevScreenshot>();
            shot._path = args[i + 1];
            shot._noSave = Array.IndexOf(args, "-cc-nosave") >= 0;

            int d = Array.IndexOf(args, "-cc-delay");
            if (d >= 0 && d + 1 < args.Length)
            {
                var times = args[d + 1].Split(',')
                    .Select(s => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : -1f)
                    .Where(v => v >= 0f).OrderBy(v => v).ToArray();
                if (times.Length > 0) shot._times = times;
            }
        }

        IEnumerator Start()
        {
            if (_noSave)
            {
                var menu = FindAnyObjectByType<MainMenuController>();
                if (menu != null) menu.SetHasSave(false);
            }

            // -cc-class name: เพิ่มคลาสที่ screen เพื่อถ่ายตัวเลือกเทียบ
            var args = Environment.GetCommandLineArgs();
            int c = Array.IndexOf(args, "-cc-class");
            if (c >= 0 && c + 1 < args.Length)
            {
                var doc = FindAnyObjectByType<UIDocument>();
                var screen = doc?.rootVisualElement.Q("screen");
                if (screen != null)
                    foreach (var cls in args[c + 1].Split(','))
                        screen.AddToClassList(cls);
            }

            // -cc-lang code: เปลี่ยนภาษาก่อนถ่าย (ภาษาที่เลือกจะถูกจำไว้ ใส่ -cc-lang th เพื่อกลับเป็นไทย)
            int l = Array.IndexOf(args, "-cc-lang");
            if (l >= 0 && l + 1 < args.Length) Localization.Loc.SetLanguage(args[l + 1]);

            // -cc-popup language [-cc-search คำ]: เปิดหน้าต่างเลือกภาษาหลังแอนิเมชันเปิดตัว
            int pop = Array.IndexOf(args, "-cc-popup");
            if (pop >= 0)
            {
                int q = Array.IndexOf(args, "-cc-search");
                string search = q >= 0 && q + 1 < args.Length ? args[q + 1] : null;
                var menu = FindAnyObjectByType<MainMenuController>();
                menu.StartCoroutine(OpenLater(menu, search));
            }

            // -cc-create แท็บ [-cc-part ส่วน] [-cc-random] [-cc-summary] [-cc-scroll y]: เปิดหน้าสร้างตัวละคร
            int cr = Array.IndexOf(args, "-cc-create");
            if (cr >= 0 && cr + 1 < args.Length)
            {
                var menu = FindAnyObjectByType<MainMenuController>();
                yield return new WaitForSecondsRealtime(0.3f);
                menu.OpenCreation();
                var cc = menu.Creation;
                if (Array.IndexOf(args, "-cc-random") >= 0) cc.DevRandomize();
                // -cc-looks smile=1,eyeTilt=0.9: ตั้งค่ารูปลักษณ์ก่อนถ่าย
                int lk = Array.IndexOf(args, "-cc-looks");
                if (lk >= 0)
                    foreach (var kv in args[lk + 1].Split(','))
                    {
                        var p = kv.Split('=');
                        cc.Data.looks.Set(p[0], float.Parse(p[1], CultureInfo.InvariantCulture));
                    }
                // -cc-lgbtq id: เลือกเพศใน LGBTQ+ ก่อนถ่าย
                int lg = Array.IndexOf(args, "-cc-lgbtq");
                if (lg >= 0)
                {
                    cc.Data.lgbtq = args[lg + 1];
                    if (ClassAndClan.Creation.CreationCatalog.LgbtqInfo.TryGetValue(cc.Data.lgbtq, out var lgInfo) && lgInfo.birthSex != "") cc.Data.gender = lgInfo.birthSex;
                    else if (cc.Data.gender == "") cc.Data.gender = "male";
                }
                // -cc-religion id: เลือกศาสนาก่อนถ่าย
                int rg = Array.IndexOf(args, "-cc-religion");
                if (rg >= 0) cc.Data.religion = args[rg + 1];
                int pa = Array.IndexOf(args, "-cc-part");
                int tab = int.Parse(args[cr + 1]);
                if (tab >= 0) cc.DevShowTab(tab, pa >= 0 ? args[pa + 1] : null);
                if (Array.IndexOf(args, "-cc-summary") >= 0) cc.DevSummary();
                // -cc-school [name|affiliation|location|buildings|focus|difficulty|ready]
                int school = Array.IndexOf(args, "-cc-school");
                if (school >= 0)
                {
                    cc.DevSchool();
                    yield return new WaitForSecondsRealtime(0.8f);
                    string point = school + 1 < args.Length ? args[school + 1] : "name";
                    if (point == "ready") cc.SchoolScreen.UseDefaults();
                    else
                    {
                        while (!cc.SchoolScreen.AtEnd && ClassAndClan.School.SchoolSettingsCatalog.Points[cc.SchoolScreen.CurrentIndex].Id != point)
                        {
                            var current = ClassAndClan.School.SchoolSettingsCatalog.Points[cc.SchoolScreen.CurrentIndex];
                            cc.SchoolScreen.Select(current.Default);
                            cc.SchoolScreen.Advance();
                            yield return new WaitForSecondsRealtime(0.55f);
                        }
                    }
                }
                int sc = Array.IndexOf(args, "-cc-scroll");
                if (sc >= 0) cc.DevScroll(float.Parse(args[sc + 1], CultureInfo.InvariantCulture));
                // -cc-focus n: ให้ช่องพิมพ์ช่องที่ n (เริ่ม 0) รับการพิมพ์ เพื่อดูเคอร์เซอร์
                int fo = Array.IndexOf(args, "-cc-focus");
                if (fo >= 0)
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    var fields = cc.Root.Query<TextField>().ToList();
                    int n = int.Parse(args[fo + 1]);
                    if (n < fields.Count) fields[n].Focus();
                }
                // -cc-sheet birthday: เปิดหน้าต่างวันเกิด
                int sh = Array.IndexOf(args, "-cc-sheet");
                if (sh >= 0)
                {
                    yield return new WaitForSecondsRealtime(0.4f);
                    cc.DevOpenSheet(args[sh + 1]);
                }
            }

            float start = Time.realtimeSinceStartup;
            for (int n = 0; n < _times.Length; n++)
            {
                while (Time.realtimeSinceStartup - start < _times[n]) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(_times.Length == 1 ? _path : Numbered(_path, n + 1));
            }

            for (int f = 0; f < 10; f++) yield return null;
            Application.Quit();
        }

        static IEnumerator OpenLater(MainMenuController menu, string search)
        {
            yield return new WaitForSecondsRealtime(1.5f);
            menu.OpenLanguagePopup(search);
        }

        static string Numbered(string path, int n) =>
            Path.Combine(Path.GetDirectoryName(path) ?? "", $"{Path.GetFileNameWithoutExtension(path)}_{n}{Path.GetExtension(path)}");
    }
}
