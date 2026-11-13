using System;
using System.Collections;
using ClassAndClan.Localization;
using ClassAndClan.UI;
using UnityEngine;

namespace ClassAndClan.Dev
{
    /// <summary>
    /// ตรวจเร็วโดยไม่ถ่ายภาพ: เปิดเกมด้วย -cc-selftest แล้วเกมจะลองเปิด ปิด หน้าต่างภาษา และเปลี่ยนภาษา
    /// พิมพ์ผล [SELFTEST] PASS หรือ FAIL ลง log แล้วปิดตัวเอง · ถ้าไม่ใส่อาร์กิวเมนต์นี้ จะไม่ทำอะไรเลย
    /// </summary>
    public class DevSelfTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cc-selftest") < 0) return;
            Application.runInBackground = true;
            var go = new GameObject("DevSelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<DevSelfTest>();
        }

        int _errors;

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) _errors++;
        }

        IEnumerator Start()
        {
            var menu = FindAnyObjectByType<MainMenuController>();
            Loc.SetLanguage("th");
            yield return new WaitForSecondsRealtime(1.5f);

            bool ok = true;
            void Check(bool cond, string what)
            {
                Debug.Log($"[SELFTEST] {(cond ? "ok  " : "FAIL")} {what}");
                ok &= cond;
            }

            // เปิดแล้วปิด 2 รอบ (รอบสองเคยพังเพราะแอนิเมชันถูกคืนกลับคลัง)
            for (int round = 1; round <= 2; round++)
            {
                menu.OpenLanguagePopup();
                yield return new WaitForSecondsRealtime(0.6f);
                Check(menu.LanguagePopupVisible, $"round {round}: popup visible after open");
                menu.CloseLanguagePopup();
                yield return new WaitForSecondsRealtime(0.4f);
                Check(!menu.LanguagePopupVisible, $"round {round}: popup hidden after close");
            }

            // ปิดกลางแอนิเมชันเปิด
            menu.OpenLanguagePopup();
            yield return new WaitForSecondsRealtime(0.1f);
            menu.CloseLanguagePopup();
            yield return new WaitForSecondsRealtime(0.4f);
            Check(!menu.LanguagePopupVisible, "close during open animation");

            // เปลี่ยนภาษาไปมา
            foreach (var lang in Loc.Languages)
            {
                Loc.SetLanguage(lang.code);
                yield return null;
                Check(Loc.Current == lang.code && Loc.Get("menu.start") != "menu.start", $"switch to {lang.code}");
            }
            Loc.SetLanguage("th");
            yield return new WaitForSecondsRealtime(0.2f);

            Check(_errors == 0, $"no errors in log ({_errors})");
            Debug.Log(ok ? "[SELFTEST] PASS" : "[SELFTEST] FAIL");
            Application.Quit();
        }
    }
}
