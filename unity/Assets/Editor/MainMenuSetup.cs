using System.IO;
using System.Linq;
using ClassAndClan.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace ClassAndClan.EditorTools
{
    /// <summary>
    /// สร้างของที่ต้องกดใน Editor ให้อัตโนมัติ: Font Asset ของ Google Sans · PanelSettings · ธีม · ฉาก MainMenu
    /// รันซ้ำได้ ของที่มีแล้วจะไม่สร้างใหม่ (ยกเว้นฉาก ซึ่งสร้างทับทุกครั้ง)
    /// เมนู: Class and Clan > Setup Main Menu  หรือ batchmode: -executeMethod ClassAndClan.EditorTools.MainMenuSetup.Run
    /// </summary>
    public static class MainMenuSetup
    {
        const string FontDir = "Assets/Fonts/GoogleSans";
        const string UiDir = "Assets/UI";
        const string ThemePath = UiDir + "/RuntimeTheme.tss";
        const string PanelPath = UiDir + "/PanelSettings.asset";
        const string TextSettingsPath = UiDir + "/PanelTextSettings.asset";
        const string MenuUxmlPath = UiDir + "/MainMenu/MainMenu.uxml";
        const string ScenePath = "Assets/Scenes/MainMenu.unity";
        static readonly string[] Weights = { "Regular", "Medium", "Bold" };

        // ฟอนต์สำรองสำหรับตัวจีนตัวเต็ม (Google Sans ไม่มีตัวจีน) ใช้น้ำหนักเดียวเพื่อไม่ให้แอปใหญ่เกินไป
        const string CjkDir = "Assets/Fonts/NotoSansTC";
        const string CjkName = "NotoSansTC-Medium";

        [MenuItem("Class and Clan/Setup Main Menu")]
        public static void Run()
        {
            SetupFonts();

            // ให้ USS อ่าน Font Asset ที่เพิ่งสร้าง
            AssetDatabase.ImportAsset(UiDir + "/Tokens.uss", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(UiDir + "/MainMenu/MainMenu.uss", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(MenuUxmlPath, ImportAssetOptions.ForceUpdate);

            var theme = EnsureTheme();
            var panel = EnsurePanelSettings(theme);
            BuildScene(panel);
            AddSceneToBuildFirst();

            AssetDatabase.SaveAssets();
            Debug.Log("[MainMenuSetup] Done");
        }

        /// <summary>สร้าง Font Asset ทุกตัว และตั้ง Noto Sans TC เป็นฟอนต์สำรองของ Google Sans ทุกน้ำหนัก ไม่แตะฉาก</summary>
        [MenuItem("Class and Clan/Setup Fonts")]
        public static void SetupFonts()
        {
            var cjk = EnsureFontAsset(CjkDir, CjkName);
            foreach (var w in Weights)
            {
                var fa = EnsureFontAsset(FontDir, "GoogleSans-" + w);
                if (fa == null || cjk == null) continue;
                fa.fallbackFontAssetTable ??= new System.Collections.Generic.List<FontAsset>();
                if (!fa.fallbackFontAssetTable.Contains(cjk))
                {
                    fa.fallbackFontAssetTable.Add(cjk);
                    EditorUtility.SetDirty(fa);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[MainMenuSetup] Fonts ready");
        }

        static FontAsset EnsureFontAsset(string dir, string name)
        {
            string assetPath = $"{dir}/{name} SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(assetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>($"{dir}/{name}.ttf");
            if (font == null)
            {
                Debug.LogError($"[MainMenuSetup] Missing font file {dir}/{name}.ttf");
                return null;
            }

            var fa = FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            fa.name = $"{name} SDF";
            AssetDatabase.CreateAsset(fa, assetPath);

            foreach (var tex in fa.atlasTextures.Where(t => t != null))
            {
                tex.name = fa.name + " Atlas";
                AssetDatabase.AddObjectToAsset(tex, fa);
            }
            fa.material.name = fa.name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
            return fa;
        }

        static ThemeStyleSheet EnsureTheme()
        {
            if (!File.Exists(ThemePath))
            {
                File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ThemePath);
            }
            return AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
        }

        static PanelSettings EnsurePanelSettings(ThemeStyleSheet theme)
        {
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, PanelPath);
            }

            // จอออกแบบ 390 x 844 ขยายตามความกว้างจอจริง
            ps.themeStyleSheet = theme;
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(390, 844);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0f;
            ps.clearColor = true;
            ps.colorClearValue = Color.white;
            ps.textSettings = EnsureTextSettings();
            EditorUtility.SetDirty(ps);
            return ps;
        }

        /// <summary>
        /// ให้ PanelSettings ใช้ Text Settings ของโปรเจกต์เอง แทนของในตัว Unity
        /// (ของในตัวทำให้ Console ขึ้น "Deleting invalid font reference." ทุกครั้งที่เปิด Editor) ไม่แตะฉาก
        /// </summary>
        [MenuItem("Class and Clan/Setup Text Settings")]
        public static void SetupTextSettings()
        {
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (ps == null)
            {
                Debug.LogError($"[MainMenuSetup] Missing {PanelPath}");
                return;
            }
            ps.textSettings = EnsureTextSettings();
            EditorUtility.SetDirty(ps);
            AssetDatabase.SaveAssets();
            Debug.Log("[MainMenuSetup] Text settings ready");
        }

        static PanelTextSettings EnsureTextSettings()
        {
            var ts = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(TextSettingsPath);
            if (ts == null)
            {
                ts = ScriptableObject.CreateInstance<PanelTextSettings>();
                AssetDatabase.CreateAsset(ts, TextSettingsPath);
            }

            // ฟอนต์ตั้งต้นเป็น Google Sans Regular (USS ยังกำหนดน้ำหนักเองผ่าน -unity-font-definition)
            var regular = AssetDatabase.LoadAssetAtPath<FontAsset>($"{FontDir}/GoogleSans-Regular SDF.asset");
            var so = new SerializedObject(ts);
            var def = so.FindProperty("m_DefaultFontAsset");
            if (def != null && regular != null)
            {
                def.objectReferenceValue = regular;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[MainMenuSetup] Could not set default font on text settings");
            }
            EditorUtility.SetDirty(ts);
            return ts;
        }

        static void BuildScene(PanelSettings panel)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var cam = Object.FindAnyObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.white;
            }

            var go = new GameObject("MainMenu");
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MenuUxmlPath);
            go.AddComponent<MainMenuController>();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>
        /// สร้างเกม Windows ไว้ตรวจหน้าจอ (batchmode): -executeMethod ClassAndClan.EditorTools.MainMenuSetup.BuildWindowsPreview -ccOut folder
        /// </summary>
        public static void BuildWindowsPreview()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-ccOut");
            string outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Build/WindowsPreview";

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = Path.Combine(outDir, "ClassAndClan.exe"),
                options = BuildOptions.Development,
            });
            Debug.Log($"[MainMenuSetup] Build result: {report.summary.result}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        /// <summary>
        /// สร้างไฟล์ APK ไว้ลองบนมือถือ Android (batchmode): -executeMethod ClassAndClan.EditorTools.MainMenuSetup.BuildAndroidApk -ccOut folder
        /// เซ็นด้วย debug key ของ Unity เอง ใช้ติดตั้งลองได้ แต่ส่งขึ้น Google Play ไม่ได้
        /// </summary>
        [MenuItem("Class and Clan/Build Android APK")]
        public static void BuildAndroidApk()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-ccOut");
            string outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Build/Android";

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                locationPathName = Path.Combine(outDir, "ClassAndClan.apk"),
                options = BuildOptions.None,
            });
            Debug.Log($"[MainMenuSetup] Android build result: {report.summary.result}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded && Application.isBatchMode)
                EditorApplication.Exit(1);
        }

        static void AddSceneToBuildFirst()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
