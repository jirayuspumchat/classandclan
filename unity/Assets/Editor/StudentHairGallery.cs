using System;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Localization;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using C = ClassAndClan.Creation.CreationCatalog;

namespace ClassAndClan.EditorTools
{
    /// <summary>Visual QA for the ten short hairstyles without changing the scene or player save.</summary>
    public class StudentHairGallery : EditorWindow
    {
        float _tune = 0.5f;
        float _face = 0.5f;
        bool _mixed;

        [MenuItem("Class and Clan/Student Hair Gallery")]
        static void Open()
        {
            ValidateData();
            var window = GetWindow<StudentHairGallery>("Student Hair Gallery");
            window.minSize = new Vector2(1000, 620);
            window.Show();
        }

        public void CreateGUI() => Rebuild();

        void Rebuild()
        {
            rootVisualElement.Clear();
            rootVisualElement.style.backgroundColor = new Color(0.93f, 0.94f, 0.96f);
            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.height = 32;
            rootVisualElement.Add(bar);
            void Choice(string name, Action action) => bar.Add(new Button(() => { action(); Rebuild(); }) { text = name });
            Choice("Default", () => { _tune = 0.5f; _mixed = false; _face = 0.5f; });
            Choice("Minimum", () => { _tune = 0; _mixed = false; });
            Choice("Maximum", () => { _tune = 1; _mixed = false; });
            Choice("Mixed extremes", () => _mixed = true);
            Choice("Narrow face", () => _face = 0);
            Choice("Wide face", () => _face = 1);
            bar.Add(new Label($"  Tune: {(_mixed ? "mixed" : _tune.ToString("0.0"))} | Face: {_face:0.0}"));
            var scroll = new ScrollView();
            rootVisualElement.Add(scroll);
            scroll.style.flexGrow = 1;
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            scroll.Add(grid);
            foreach (string id in C.ShortStudentHair)
            {
                var data = CharacterData.CreateDefault();
                data.hair = id;
                data.hairColor = "blue";
                data.looks.Set("faceWidth", _face);
                int i = 0;
                foreach (string key in C.HairSliders[id])
                    data.SetHairTune(key, _mixed ? (i++ % 2 == 0 ? 0 : 1) : _tune);
                var card = new VisualElement();
                card.style.width = Length.Percent(20);
                card.style.height = 245;
                card.style.alignItems = Align.Center;
                grid.Add(card);
                card.Add(new Label(Loc.Get("cc.hair." + id)) { style = { color = Color.black } });
                card.Add(new Label(id) { style = { color = Color.gray, fontSize = 10 } });
                card.Add(new ChibiView { Data = data, Animate = false, style = { width = 210, height = 210 } });
            }
        }

        public static void ValidateData()
        {
            void Check(bool condition, string message)
            {
                if (!condition) throw new InvalidOperationException("[StudentHair] " + message);
            }
            Check(C.ShortStudentHair.Length == 10 && C.ShortStudentHair.Distinct().Count() == 10, "Expected ten unique styles");
            var data = CharacterData.CreateDefault();
            foreach (string id in C.ShortStudentHair)
            {
                Check(C.HairStyles.Count(h => h.id == id) == 1, "Missing or duplicate catalog style: " + id);
                data.hair = id;
                Check(!CreationRules.HairTooLong(data), "Default exceeds school length: " + id);
                int i = 0;
                foreach (string key in C.HairSliders[id]) data.SetHairTune(key, i++ % 2 == 0 ? 0.17f : 0.83f);
                foreach (var language in Loc.Languages)
                {
                    Check(Loc.TryGetIn(language.code, "cc.hair." + id, out _), "Missing translated name: " + id);
                    foreach (string key in C.HairSliders[id])
                        Check(Loc.TryGetIn(language.code, "cc.hairSlider." + key, out _), "Missing slider translation: " + key);
                }
            }
            var restored = JsonUtility.FromJson<CharacterData>(JsonUtility.ToJson(data));
            foreach (string id in C.ShortStudentHair)
            {
                data.hair = restored.hair = id;
                foreach (string key in C.HairSliders[id])
                    Check(Mathf.Approximately(data.HairTune(key), restored.HairTune(key)), "Lost saved customization: " + id + "." + key);
                restored.SetHairTune("length", 1);
                Check(CreationRules.HairTooLong(restored), "Length limit not applied: " + id);
            }
            var random = new System.Random(20261109);
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 400; i++)
            {
                CreationRules.Randomize(restored, random, 2, true);
                Check(!CreationRules.HairTooLong(restored), "Randomization exceeded school length");
                seen.Add(restored.hair);
            }
            Check(C.ShortStudentHair.All(seen.Contains), "Randomization did not include every new style");
            Debug.Log("[StudentHair] PASS: 10 styles, 5 languages, per-style save roundtrip, school length, and 400 randomized outfits.");
        }
    }
}
