using System;
using System.Collections;
using System.IO;
using ClassAndClan.Localization;
using ClassAndClan.Creation;
using ClassAndClan.School;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Dev
{
    /// <summary>Run the built player with -cc-schooltest output-folder. Does not write the player's save.</summary>
    public sealed class DevSchoolTest : MonoBehaviour
    {
        string _output;
        int _errors, _checks;
        bool _ok = true;
        RenderTexture _target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-cc-schooltest");
            if (index < 0 || index + 1 >= args.Length) return;
            Application.runInBackground = true;
            var test = new GameObject("DevSchoolTest").AddComponent<DevSchoolTest>();
            test._output = args[index + 1];
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;
        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors++;
        }
        void Check(bool condition, string message)
        {
            _checks++;
            _ok &= condition;
            if (!condition) Debug.Log("[SCHOOLTEST] FAIL " + message);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var texture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(_output, name + ".png"), texture.EncodeToPNG());
            RenderTexture.active = previous;
            Destroy(texture);
            yield return null;
        }

        void Activate(VisualElement element)
        {
            element.Focus();
            using (var e = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return }))
            {
                e.target = element;
                element.SendEvent(e);
            }
        }

        void CheckLayout(SchoolSettingsScreen school)
        {
            var stage = school.Root.Q(className: "school-stage");
            var point = school.Root.Q("school-checkpoint-" + school.CurrentIndex);
            float distance = Mathf.Abs(stage.worldBound.center.y - point.worldBound.center.y);
            Check(distance < 3, "Active checkpoint aligned: " + distance);
            var next = school.Root.Q("school-next");
            Check(next.worldBound.height >= 44 && next.worldBound.yMax <= school.Root.worldBound.yMax + 1, "Next button visible and large enough");
            Check(school.Root.Q<ScrollView>("school-choices").contentViewport.worldBound.height >= 100, "Choice tray has usable height");
            foreach (var label in school.Root.Query<Label>().ToList())
                Check(!label.text.StartsWith("school."), "Translated label: " + label.text);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(_output);
            string oldLanguage = Loc.Current;
            Loc.SetLanguage("th");
            yield return new WaitForSecondsRealtime(0.8f);
            var source = FindAnyObjectByType<MainMenuController>().GetComponent<UIDocument>();
            _target = new RenderTexture(Screen.width, Screen.height, 24); _target.Create();
            var panel = Instantiate(source.panelSettings);
            panel.targetTexture = _target;
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            var document = new GameObject("Isolated school QA").AddComponent<UIDocument>();
            document.panelSettings = panel;
            var host = document.rootVisualElement;
            host.style.width = Screen.width; host.style.height = Screen.height;
            for (int i = 0; i < source.rootVisualElement.styleSheets.count; i++)
                host.styleSheets.Add(source.rootVisualElement.styleSheets[i]);
            CharacterData completedCharacter = null;
            var creation = new CharacterCreationScreen(host, () => { }, c => completedCharacter = c);
            creation.DevRandomize();
            creation.DevSummary();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("01-student-record");
            creation.DevSchool();
            yield return new WaitForSecondsRealtime(0.9f);
            var school = creation.SchoolScreen;
            Check(school != null && !school.Settings.Complete, "Student record opens a blank school");
            Check(!school.Root.Q("school-next").enabledSelf, "Next disabled before choosing name");
            CheckLayout(school);
            yield return Shot("02-country");
            var countryTimeline = school.Root.Q<ScrollView>("school-timeline");
            float countryOffset = countryTimeline.scrollOffset.y;
            countryTimeline.scrollOffset = new Vector2(0, 10000);
            Check(Mathf.Abs(countryTimeline.scrollOffset.y - countryOffset) < 2, "Unchosen country blocks scrolling");
            school.Select("thailand"); school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("02-school-name");
            var timeline = school.Root.Q<ScrollView>("school-timeline");
            float firstOffset = timeline.scrollOffset.y;
            timeline.scrollOffset = new Vector2(0, 10000);
            Check(Mathf.Abs(timeline.scrollOffset.y - firstOffset) < 2, "Unchosen name blocks scrolling ahead");
            school.Select("   "); school.Advance();
            Check(school.CurrentIndex == 1, "Whitespace name cannot advance");
            school.Select("โรงเรียนของเรา");
            timeline.scrollOffset = new Vector2(0, 10000);
            Check(Mathf.Abs(timeline.scrollOffset.y - firstOffset) < 2, "Choosing without Next does not unlock scrolling");
            school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            Check(school.CurrentIndex == 2 && !school.Root.Q("school-next").enabledSelf, "Affiliation has no preselection");
            float affiliationOffset = timeline.scrollOffset.y;
            timeline.scrollOffset = new Vector2(0, 10000);
            Check(Mathf.Abs(timeline.scrollOffset.y - affiliationOffset) < 2, "Next unlocks only the next checkpoint");
            timeline.scrollOffset = Vector2.zero;
            Check(timeline.scrollOffset.y < affiliationOffset, "Completed checkpoints remain scrollable");
            timeline.scrollOffset = new Vector2(0, affiliationOffset);
            CheckLayout(school);
            yield return Shot("03-affiliation");
            school.Select("private");
            Activate(school.Root.Q("school-back"));
            Check(creation.Root.resolvedStyle.display == DisplayStyle.Flex && school.Root.resolvedStyle.display == DisplayStyle.None, "Back restores student record");
            creation.DevSchool();
            yield return new WaitForSecondsRealtime(0.2f);
            Check(creation.SchoolScreen == school && school.Settings.affiliation == "private", "Reopening preserves choices");
            school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            Check(school.CurrentIndex == 5, "Locked student and religion points skipped");
            float locationOffset = timeline.scrollOffset.y;
            timeline.scrollOffset = new Vector2(0, 10000);
            Check(Mathf.Abs(timeline.scrollOffset.y - locationOffset) < 2, "Skipping locked checkpoints preserves forward boundary");
            CheckLayout(school);
            yield return Shot("04-location");
            school.Select("rural");
            Check(!school.Root.Q("school-next").enabledSelf, "Only Bangkok is available");
            school.Select("bangkok"); school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("05-buildings");
            school.Select("renovated"); school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            CheckLayout(school);
            Check(school.Settings.Get("focus") == "balanced", "School focus locked to balanced");
            Check(school.Root.Q("school-checkpoint-7").ClassListContains("locked"), "Focus checkpoint displays lock");
            Check(school.CurrentIndex == 9, "Locked extra building skipped");
            yield return Shot("07-difficulty");
            school.Select("hard"); school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            // ความรักในวัยเรียน เปิด/ปิด (Romances.md #272) อยู่ท้ายกลุ่มกติกาของรอบการเล่น
            yield return Shot("07b-romance");
            school.Select("off"); school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            Check(school.AtEnd && school.Settings.Complete && school.Settings.romance == "off", "All choices reach review");
            CheckLayout(school);
            yield return Shot("08-ready");
            Activate(school.Root.Q("school-checkpoint-2"));
            yield return new WaitForSecondsRealtime(0.6f);
            Check(school.CurrentIndex == 2 && school.Settings.affiliation == "private", "Completed checkpoint can be edited");
            school.Select("demonstration"); school.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            Check(school.AtEnd && school.Settings.affiliation == "demonstration", "Edited checkpoint returns to review");
            foreach (string language in new[] { "en", "id", "zh-TW", "fil" })
            {
                Loc.SetLanguage(language);
                yield return new WaitForSecondsRealtime(0.2f);
                CheckLayout(school);
                yield return Shot("09-ready-" + language);
            }
            Loc.SetLanguage("th");

            // An isolated screen checks defaults and completion without invoking CharacterSave.Save.
            school.Root.style.display = DisplayStyle.None;
            SchoolSettings result = null;
            var isolated = new SchoolSettingsScreen(host, creation.Data, () => { }, settings => result = settings);
            yield return new WaitForSecondsRealtime(0.8f);
            isolated.Select("thailand"); isolated.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            isolated.Select("โรงเรียนทดสอบ"); isolated.Advance();
            yield return new WaitForSecondsRealtime(0.6f);
            isolated.Select("private"); isolated.UseDefaults();
            yield return new WaitForSecondsRealtime(1.6f);
            Check(isolated.AtEnd && isolated.Settings.affiliation == "private" && isolated.Settings.schoolName == "โรงเรียนทดสอบ", "Use defaults preserves existing choices");
            CheckLayout(isolated);
            isolated.Advance(); isolated.Advance();
            Check(result != null && result.Complete && result.affiliation == "private", "Complete returns school settings");
            isolated.Root.RemoveFromHierarchy();
            school.Root.style.display = DisplayStyle.Flex;
            school.Advance();
            yield return new WaitForSecondsRealtime(0.4f);
            Check(completedCharacter != null && completedCharacter.school.affiliation == "demonstration", "Character completion includes the chosen school");
            Loc.SetLanguage(oldLanguage);
            Debug.Log($"[SCHOOLTEST] {(_ok && _errors == 0 ? "PASS" : "FAIL")}: {_checks} checks; {_errors} runtime errors; no player save written.");
            Application.Quit(_ok && _errors == 0 ? 0 : 1);
        }
    }
}
