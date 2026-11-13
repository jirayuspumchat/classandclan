using ClassAndClan.Creation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.EditorTools
{
    /// <summary>Preview every head accessory with the actual character renderer.</summary>
    public class HeadwearGallery : EditorWindow
    {
        float _size = 0.5f, _face = 0.5f;
        string _color;

        [MenuItem("Class and Clan/Headwear Gallery")]
        static void Open()
        {
            var window = GetWindow<HeadwearGallery>("Headwear Gallery");
            window.minSize = new Vector2(1000, 640);
            window.Show();
        }

        public void CreateGUI() => Rebuild();

        void Rebuild()
        {
            var root = rootVisualElement;
            root.Clear();
            root.style.backgroundColor = new Color(0.94f, 0.95f, 0.97f);
            var bar = new VisualElement { style = { flexDirection = FlexDirection.Row, height = 32 } };
            root.Add(bar);
            void Choice(string label, System.Action action) => bar.Add(new Button(() => { action(); Rebuild(); }) { text = label });
            Choice("Default", () => { _size = _face = 0.5f; _color = null; });
            Choice("Small", () => _size = 0);
            Choice("Large", () => _size = 1);
            Choice("Narrow face", () => _face = 0);
            Choice("Wide face", () => _face = 1);
            Choice("White", () => _color = "#F7F7F5");
            Choice("Navy", () => _color = "#253858");
            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            root.Add(scroll);
            var grid = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            scroll.Add(grid);
            foreach (string hair in new[] { "side_part", "earbob" })
            foreach (string id in new[] { "hijab", "kopiah", "patka", "headband", "hairclip" })
            {
                var data = CharacterData.CreateDefault();
                data.hair = hair;
                data.head = id;
                data.looks.Set("faceWidth", _face);
                data.SetItemSize("head", id, _size);
                if (_color != null) data.SetItemColor("head", id, _color);
                var card = new VisualElement { style = { width = Length.Percent(20), height = 282, alignItems = Align.Center } };
                grid.Add(card);
                card.Add(new Label(id + " / " + hair) { style = { color = Color.black } });
                card.Add(new ChibiView { Data = data, Animate = false, style = { width = 190, height = 205 } });
                card.Add(new ChibiView { Data = data, Animate = false, HeadOnly = true, HairTile = true, style = { width = 62, height = 62 } });
            }
        }
    }
}
