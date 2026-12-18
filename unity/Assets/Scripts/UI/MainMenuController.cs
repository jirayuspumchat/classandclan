using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.Game;
using ClassAndClan.Localization;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace ClassAndClan.UI
{
    /// <summary>
    /// หน้าเปิดเกม แสดงเล่นต่อเฉพาะเมื่อโหลดเซฟตัวละครได้
    /// เริ่มเกม → สร้างตัวละคร → ตั้งค่าโรงเรียน → หน้า loading สร้างโรงเรียน → หน้าเกมหลัก
    /// เล่นต่อ → โหลดเซฟเกม (ไม่มีเซฟเกมแต่มีตัวละคร สร้างโรงเรียนให้ก่อน) → หน้าเกมหลัก
    /// ปุ่มอื่นยังแค่พิมพ์ log ไว้ก่อน จนกว่าจะมีหน้าที่ปุ่มนั้นพาไป
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainMenuController : MonoBehaviour
    {
        bool _hasSave;

        [Header("คำขวัญใต้ชื่อเกม (คีย์ slogan.* ใน Resources/Localization/*.json)")]
        [SerializeField] float sloganSeconds = 10f;

        [Header("แตะเริ่มเกมซ้ำภายในกี่วินาที")]
        [SerializeField] float armSeconds = 3f;

        const float BasePadTop = 24f;
        const float BasePadBottom = 16f;

        // เล่นแอนิเมชันเปิดตัวครั้งเดียวต่อการเปิดแอป กลับมาหน้านี้อีกจะไม่เล่นซ้ำ
        static bool s_introPlayed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ConfigureRuntimePerformance()
        {
            // Android ล็อกเฟรมเรตไว้ที่ 30 FPS โดยค่าเริ่มต้นหากไม่กำหนด targetFrameRate
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_introPlayed = false;

        VisualElement _screen;
        NotebookBackground _notebook;
        VisualElement _continue;
        VisualElement _newGame;
        Label _newGameLabel;
        Label _slogan;
        string[] _slogans = Array.Empty<string>();
        int _sloganIndex;
        bool _armed;
        IVisualElementScheduledItem _disarm;
        IVisualElementScheduledItem _sloganTick;
        Label _version;
        LanguagePopup _languagePopup;
        SettingsPopup _settingsPopup;
        CharacterCreationScreen _creation;
        CharacterData _save;
        ChibiView _saveFace;
        LoadingScreen _loading;
        GameScreen _game;
        PlacementScreen _placement;
        LoadGameScreen _loadScreen;

        /// <summary>หน้าสร้างตัวละครที่เปิดอยู่ (ใช้ตอนทดสอบ)</summary>
        public CharacterCreationScreen Creation => _creation;

        /// <summary>หน้าเกมหลักที่เปิดอยู่ (ใช้ตอนทดสอบ)</summary>
        public GameScreen ActiveGame => _game;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.style.flexGrow = 1f;
            root.style.backgroundColor = Color.white;
            root.style.overflow = Overflow.Hidden;
            _screen = root.Q("screen");
            _notebook = root.Q<NotebookBackground>("notebook-background");
            _continue = root.Q("continue");
            _newGame = root.Q("new-game");
            _newGameLabel = root.Q<Label>("new-game-label");
            _slogan = root.Q<Label>("slogan");
            _version = root.Q<Label>("version");

            // ไม่มีเซฟหรืออ่านเซฟไม่ได้ ต้องไม่แสดงการ์ดตัวอย่าง
            _save = CharacterSave.Load();
            _hasSave = _save != null;
            _saveFace = new ChibiView { HeadOnly = true };
            _saveFace.AddToClassList("avatar-chibi");
            _continue.Q(className: "avatar").Add(_saveFace);

            LocBinder.Bind(root);
            _languagePopup = new LanguagePopup(root.Q("language-popup"));
            _settingsPopup = new SettingsPopup(root.Q("settings-popup"));
            Loc.Changed += OnLanguageChanged;

            OnTap(_continue, ContinueGame);
            OnTap(_newGame, NewGame);
            OnTap(root.Q("multiplayer"), () => Debug.Log("[MainMenu] Multiplayer: not designed yet"));
            OnTap(root.Q("load"), OpenLoad, SfxId.PageFlip);
            OnTap(root.Q("language"), () => _languagePopup.Open());
            OnTap(root.Q("achievements"), () => Debug.Log("[MainMenu] Achievements: not built yet"));
            OnTap(root.Q("settings"), () => _settingsPopup.Open());
            root.Q<Button>("social-youtube").clicked += () => Application.OpenURL("https://www.youtube.com/@ClassandClan");
            root.Q<Button>("social-instagram").clicked += () => Application.OpenURL("https://www.instagram.com/ClassandClan");
            root.Q<Button>("social-x").clicked += () => Application.OpenURL("https://x.com/ClassandClan");

            _screen.RegisterCallback<GeometryChangedEvent>(_ => ApplySafeArea());

            Refresh();
            bool playIntro = !s_introPlayed;
            if (playIntro)
            {
                s_introPlayed = true;
                root.Q("actions").SetEnabled(false);
                PlayStudioSplash(root, () =>
                {
                    root.Q("actions").SetEnabled(true);
                    _notebook.StartDrawing(root.Q("brand"), root.Q("actions"), true);
                    SetupSlogans(true);
                    PlayIntro(root);
                    _screen.RemoveFromClassList("intro-pending");
                });
            }
            else
            {
                root.Q("studio-splash").style.display = DisplayStyle.None;
                _screen.RemoveFromClassList("intro-pending");
                _notebook.StartDrawing(root.Q("brand"), root.Q("actions"), false);
                SetupSlogans(false);
            }
        }

        void OnDisable()
        {
            _notebook?.SetPlaying(false);
            _sloganTick?.Pause();
            Loc.Changed -= OnLanguageChanged;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveSlots.FlushPendingWrites();
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;

            // ในหน้าเกมหลัก ปุ่มย้อนกลับของ Android และ Esc พากลับหน้าเปิดเกม (เกมเซฟไว้แล้วทุกเทิร์น)
            if (_placement != null)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) _placement.Exit();
                return;
            }

            if (_game != null)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) _game.Back();
                return;
            }

            if (_loadScreen != null)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) _loadScreen.Back();
                return;
            }

            if (_settingsPopup != null && _settingsPopup.IsOpen)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) _settingsPopup.Close();
                return;
            }

            if (_languagePopup == null || !_languagePopup.IsOpen) return;

            // ปุ่มย้อนกลับของ Android และ Esc ปิดหน้าต่าง
            if (kb != null && kb.escapeKey.wasPressedThisFrame) _languagePopup.Close();

            // ดันหน้าต่างขึ้นเหนือแป้นพิมพ์บนมือถือ
            float inset = 0f;
            if (TouchScreenKeyboard.visible && _screen.panel != null && Screen.width > 0)
                inset = TouchScreenKeyboard.area.height * _screen.panel.visualTree.layout.width / Screen.width;
            _languagePopup.SetKeyboardInset(inset);
        }

        /// <summary>ใช้ตอนทดสอบ: เปิดหน้าต่างเลือกภาษา พร้อมคำค้น</summary>
        public void OpenLanguagePopup(string search = null) => _languagePopup?.Open(search);

        public void CloseLanguagePopup() => _languagePopup?.Close();

        /// <summary>หน้าต่างเลือกภาษาแสดงอยู่บนจอหรือไม่ (รวมช่วงแอนิเมชันปิด)</summary>
        public bool LanguagePopupVisible => GetComponent<UIDocument>().rootVisualElement.Q("language-popup").resolvedStyle.display == DisplayStyle.Flex;

        void OnLanguageChanged()
        {
            Refresh();
            RestartSlogans();
        }

        void OnValidate()
        {
            if (_screen != null) Refresh();
        }

        /// <summary>ใช้ตอนทดสอบ เช่น ถ่ายภาพจอแบบไม่มีเซฟ</summary>
        public void SetHasSave(bool hasSave)
        {
            _hasSave = hasSave && _save != null;
            Refresh();
        }

        static void OnTap(VisualElement el, Action action, SfxId sfx = SfxId.None)
        {
            el.AddManipulator(new Clickable(() =>
            {
                action?.Invoke();
                SfxPlayer.PlayTapFeedback(sfx);
            }));
        }

        void Refresh()
        {
            Disarm();
            _version.text = ThaiWordWrap.Wrap(Loc.Format("menu.version", Application.version));
            _continue.EnableInClassList("hidden", !_hasSave);
            _newGame.EnableInClassList("primary", !_hasSave);

            if (!_hasSave) return;

            string name = _save.FullName;
            _continue.Q<Label>("save-name").text = ThaiWordWrap.Wrap(name);
            _continue.Q<Label>("save-class").text = ThaiWordWrap.Wrap(Loc.Format("cc.sum.class", _save.grade));
            _continue.Q<Label>("save-initial").text = "";
            _saveFace.Data = _save;
            _saveFace.style.display = _save != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------- เริ่มเกม ----------

        void NewGame()
        {
            // มีเซฟอยู่ = เริ่มใหม่จะทับตัวละครเดิม ต้องแตะ 2 ครั้ง (#236 💡)
            if (_hasSave && !_armed)
            {
                _armed = true;
                _newGame.AddToClassList("armed");
                _newGameLabel.text = ThaiWordWrap.Wrap(Loc.Get("menu.start.confirm"));
                _disarm?.Pause();
                _disarm = _newGame.schedule.Execute(Disarm).StartingIn((long)(armSeconds * 1000f));
                return;
            }

            Disarm();
            OpenCreation();
        }

        /// <summary>เปิดหน้าสร้างตัวละครทับหน้าเปิดเกม</summary>
        public void OpenCreation()
        {
            if (_creation != null) return;
            HideMenu();
            _creation = new CharacterCreationScreen(_screen.parent, () =>
            {
                _creation = null;
                ShowMenu();
            }, c =>
            {
                // ตัวละครใหม่ทับตัวเดิม เซฟเกมเก่าต้องหายไปด้วย แล้วสร้างโรงเรียนใหม่ทันที
                CharacterSave.Save(c);
                GameSave.Delete();
                _save = c;
                _hasSave = true;
                _creation = null;
                StartWorld(c);
            });
        }

        // ---------- เข้าเกม ----------

        /// <summary>เล่นต่อ: โหลดเซฟเกม ถ้ามีแค่เซฟตัวละคร (เช่นสร้างไว้ก่อนมีหน้าเกม) ให้สร้างโรงเรียนก่อน</summary>
        public void ContinueGame()
        {
            if (_game != null || _loading != null || _placement != null || _save == null) return;
            var state = GameSave.Load();
            if (state != null) OpenPlacedGame(state);
            else StartWorld(_save);
        }

        /// <summary>หน้าโหลดเกม: เลือกเซฟแล้วเข้าเกมทันที</summary>
        public void OpenLoad()
        {
            if (_game != null || _loading != null || _placement != null || _loadScreen != null || _creation != null) return;
            Disarm();
            HideMenu();
            _loadScreen = new LoadGameScreen(_screen.parent, state =>
            {
                _loadScreen = null;
                // เกมที่โหลดกลายเป็นเกมปัจจุบัน: เล่นต่อจากหน้าเปิดเกมแล้วได้เกมนี้
                try
                {
                    CharacterSave.Save(state.character);
                    GameSave.Save(state);
                }
                catch (Exception e) { Debug.LogException(e); }
                _save = state.character;
                _hasSave = true;
                OpenPlacedGame(state);
            }, () =>
            {
                _loadScreen = null;
                ShowMenu();
            });
        }

        void StartWorld(CharacterData c)
        {
            HideMenu();
            _loading = new LoadingScreen(_screen.parent, c, state =>
            {
                _loading = null;
                OpenPlacedGame(state);
            }, () =>
            {
                _loading = null;
                ShowMenu();
            });
        }

        /// <summary>ยังไม่ได้จัดห้องเรียน เปิดหน้าจัดห้องก่อน แล้วค่อยเข้าหน้าเกมหลัก</summary>
        void OpenPlacedGame(GameState state)
        {
            if (state.placed) { OpenGame(state); return; }
            HideMenu();
            _placement = new PlacementScreen(_screen.parent, state, () =>
            {
                _placement = null;
                OpenGame(state);
            }, () =>
            {
                _placement = null;
                ShowMenu();
            });
        }

        void OpenGame(GameState state)
        {
            HideMenu();
            _game = new GameScreen(_screen.parent, state, () =>
            {
                _game = null;
                ShowMenu();
            });
        }

        void HideMenu()
        {
            _notebook.SetPlaying(false);
            _sloganTick?.Pause();
            _screen.style.display = DisplayStyle.None;
        }

        void ShowMenu()
        {
            _screen.style.display = DisplayStyle.Flex;
            _notebook.SetPlaying(true);
            _sloganTick?.Resume();
            Refresh();
        }

        void Disarm()
        {
            _armed = false;
            _disarm?.Pause();
            _newGame.RemoveFromClassList("armed");
            _newGameLabel.text = ThaiWordWrap.Wrap(Loc.Get("menu.start"));
        }

        // ---------- คำขวัญ: พิมพ์ทีละตัว ค้างให้อ่าน ลบ แล้วพิมพ์ข้อถัดไป รอบละ 10 วินาที ----------

        enum TypePhase { Typing, Holding, Deleting, Gap }

        const float TypeSeconds = 1.5f;     // พิมพ์ทั้งประโยค
        const float DeleteSeconds = 0.6f;   // ลบเร็วกว่าพิมพ์ เพราะไม่ต้องอ่าน
        const float GapSeconds = 0.3f;      // เว้นว่างก่อนพิมพ์ข้อถัดไป
        const long PaperLeadMs = 450;
        const long UiRevealMs = PaperLeadMs + 1800;
        const float IntroDelaySeconds = UiRevealMs / 1000f + 0.35f;

        List<string> _clusters = new List<string>();
        int _shown;
        TypePhase _phase;
        float _phaseStart;
        bool _firstPending;

        void SetupSlogans(bool waitForIntro)
        {
            _slogans = Loc.GetList("slogan.").ToArray();
            _sloganIndex = _slogans.Length > 0 ? UnityEngine.Random.Range(0, _slogans.Length) : 0;
            BeginFirstSlogan(waitForIntro ? IntroDelaySeconds : 0f);
            _sloganTick?.Pause();
            _sloganTick = _screen.schedule.Execute(TickSlogan).Every(33);
        }

        // เปลี่ยนภาษา: ล้างข้อความแล้วเริ่มพิมพ์ข้อเดิมในภาษาใหม่
        void RestartSlogans()
        {
            _slogans = Loc.GetList("slogan.").ToArray();
            if (_slogans.Length > 0) _sloganIndex %= _slogans.Length;
            BeginFirstSlogan(0f);
        }

        void BeginFirstSlogan(float delay)
        {
            _slogan.text = "";
            _shown = 0;
            _firstPending = true;
            _clusters = _slogans.Length > 0 ? SplitThaiClusters(_slogans[_sloganIndex]) : new List<string>();
            _phase = TypePhase.Gap;
            _phaseStart = Time.realtimeSinceStartup - GapSeconds + delay;
        }

        void TickSlogan()
        {
            if (_slogans.Length == 0) return;
            float t = Time.realtimeSinceStartup - _phaseStart;
            int n = _clusters.Count;

            switch (_phase)
            {
                case TypePhase.Typing:
                    SetShown(Mathf.Min(n, Mathf.FloorToInt(t / TypeSeconds * n) + 1));
                    if (_shown >= n) Next(TypePhase.Holding);
                    break;

                case TypePhase.Holding:
                    float hold = Mathf.Max(2f, sloganSeconds - TypeSeconds - DeleteSeconds - GapSeconds);
                    if (_slogans.Length > 1 && t >= hold) Next(TypePhase.Deleting);
                    break;

                case TypePhase.Deleting:
                    SetShown(Mathf.Max(0, n - Mathf.FloorToInt(t / DeleteSeconds * n) - 1));
                    if (_shown <= 0) Next(TypePhase.Gap);
                    break;

                case TypePhase.Gap:
                    if (t < GapSeconds) break;
                    if (!_firstPending)
                    {
                        _sloganIndex = (_sloganIndex + 1) % _slogans.Length;
                        _clusters = SplitThaiClusters(_slogans[_sloganIndex]);
                    }
                    _firstPending = false;
                    Next(TypePhase.Typing);
                    break;
            }
        }

        void Next(TypePhase phase)
        {
            _phase = phase;
            _phaseStart = Time.realtimeSinceStartup;
        }

        // ประโยคเต็มอยู่ใน Label ตลอด ส่วนที่ยังไม่พิมพ์ทำให้โปร่งใส ตัวอักษรที่จัดกลางจึงไม่ขยับ
        void SetShown(int count)
        {
            if (count == _shown) return;
            _shown = count;
            if (count <= 0)
            {
                _slogan.text = "";
                return;
            }
            string visible = string.Concat(_clusters.GetRange(0, count));
            string hidden = string.Concat(_clusters.GetRange(count, _clusters.Count - count));
            _slogan.text = hidden.Length == 0 ? visible : visible + "<alpha=#00>" + hidden;
        }

        // ตัดเป็นกลุ่มที่พิมพ์พร้อมกัน: พยัญชนะพร้อมสระบน สระล่าง วรรณยุกต์ และจุดตัดคำ U+200B ที่เกาะอยู่
        static List<string> SplitThaiClusters(string s)
        {
            s = ThaiWordWrap.Wrap(s);
            var list = new List<string>();
            foreach (char c in s)
            {
                bool mark = c == 'ั' || (c >= 'ิ' && c <= 'ฺ') || (c >= '็' && c <= '๎') || c == ThaiWordWrap.Zwsp;
                if (mark && list.Count > 0) list[list.Count - 1] += c;
                else list.Add(c.ToString());
            }
            return list;
        }

        // ---------- แอนิเมชันเปิดตัว ----------

        void PlayStudioSplash(VisualElement root, Action done)
        {
            var splash = root.Q("studio-splash");
            var logo = root.Q("studio-logo");
            var edge = root.Q("paper-edge");
            // Keep the fading mark above the arriving sheet, while its white
            // backdrop stays behind the paper. Both remain visible together.
            root.Add(logo);
            logo.style.position = Position.Absolute;
            logo.style.left = new Length(50f, LengthUnit.Percent);
            logo.style.top = new Length(50f, LengthUnit.Percent);
            logo.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(-50f, LengthUnit.Percent));
            // Layered translucent strips make a soft contact shadow along the
            // leading edge, without moving or fading the paper's ruling.
            for (int i = 0; i < 14; i++)
            {
                var strip = new VisualElement { pickingMode = PickingMode.Ignore };
                strip.style.position = Position.Absolute;
                strip.style.left = strip.style.right = 0;
                strip.style.top = i * 2f;
                strip.style.height = 2f;
                strip.style.backgroundColor = new Color(0.12f, 0.10f, 0.07f, 0.12f * (1f - i / 14f));
                edge.Add(strip);
            }
            edge.BringToFront();
            // Start on the first panel update so the timed fade is visible from
            // its first frame, even when startup asset loading takes time.
            splash.schedule.Execute(() =>
                Tween.Run(logo, 0.4f, t => t, t => logo.style.opacity = t, () =>
                    splash.schedule.Execute(() =>
                        Tween.Run(logo, 1.25f, t => t, t =>
                        {
                                logo.style.opacity = 1f - t;
                                float paperProgress = Mathf.Clamp01(t * 2f);
                                float remaining = Mathf.Pow(1f - paperProgress, 4f);
                                float height = root.contentRect.height;
                                _screen.style.translate = new Translate(0f, height * remaining);
                                _screen.style.rotate = new Rotate(new Angle(-0.65f * remaining));
                                edge.style.opacity = Mathf.Sin(Mathf.PI * paperProgress) * 0.8f;
                        }, () =>
                            {
                                _screen.style.translate = new Translate(0f, 0f);
                                _screen.style.rotate = new Rotate(new Angle(0f));
                                edge.style.display = DisplayStyle.None;
                                splash.style.display = DisplayStyle.None;
                                logo.style.display = DisplayStyle.None;
                                done();
                            })
                    ).StartingIn(1350)
                )
            );
        }

        void PlayIntro(VisualElement root)
        {
            var logo = root.Q("game-logo");
            Hide(logo);
            // Wait for layout before measuring the final logo position. The
            // same element travels from the screen centre into its layout slot.
            logo.schedule.Execute(() =>
            {
                var brand = root.Q("brand");
                Vector2 destination = brand.LocalToWorld(logo.layout.center);
                Vector2 offset = _screen.worldBound.center - destination;
                logo.style.translate = new Translate(offset.x, offset.y);
                logo.style.scale = new Scale(new Vector2(1.45f, 1.45f));
                Tween.Run(logo, 0.7f, Easing.OutCubic, t => logo.style.opacity = t);
                Animate(logo, 900, 900, Easing.InOutCubic, t =>
                {
                    Vector2 position = offset * (1f - t);
                    logo.style.translate = new Translate(position.x, position.y);
                    float scale = Mathf.Lerp(1.45f, 1f, t);
                    logo.style.scale = new Scale(new Vector2(scale, scale));
                });
            }).StartingIn(PaperLeadMs);
            var title = root.Q("title");
            var slogan = root.Q("slogan-box");
            var items = new List<VisualElement>();
            root.Query(className: "intro-item").ForEach(items.Add);

            // ชื่อเกม: จางเข้า ลอยขึ้น และขยายจากเล็กนิดหน่อย
            Hide(title);
            title.style.scale = new Scale(new Vector2(0.9f, 0.9f));
            Animate(title, UiRevealMs, 450, Easing.OutCubic, t =>
            {
                title.style.opacity = t;
                title.style.translate = new Translate(new Length(0f), new Length(24f * (1f - t)));
                float s = Mathf.Lerp(0.9f, 1f, t);
                title.style.scale = new Scale(new Vector2(s, s));
            });

            Hide(slogan);
            Animate(slogan, UiRevealMs + 225, 300, Easing.OutCubic, t => slogan.style.opacity = t);

            // ปุ่มตามมาทีละแถว
            for (int i = 0; i < items.Count; i++)
            {
                var el = items[i];
                Hide(el);
                el.SetEnabled(false);
                Animate(el, UiRevealMs + 325 + i * 40, 250, Easing.OutCubic, t =>
                {
                    el.style.opacity = t;
                    el.style.translate = new Translate(new Length(0f), new Length(16f * (1f - t)));
                }, () => el.SetEnabled(true));
            }
        }

        static void Hide(VisualElement el)
        {
            el.style.opacity = 0f;
        }

        static void Animate(VisualElement el, long delayMs, int durationMs, Func<float, float> ease, Action<float> apply, Action done = null)
        {
            el.schedule.Execute(() =>
                Tween.Run(el, durationMs / 1000f, ease, apply, done)
            ).StartingIn(delayMs);
        }

        // ---------- พื้นที่ปลอดภัยของจอ ----------

        // เว้นรอยบากและแถบล่างของมือถือ (Screen.safeArea เป็นพิกเซลจอ แปลงเป็นหน่วยของ panel)
        void ApplySafeArea()
        {
            if (_screen.panel == null || Screen.width <= 0) return;

            float k = _screen.panel.visualTree.layout.width / Screen.width;
            Rect sa = Screen.safeArea;
            float top = (Screen.height - sa.yMax) * k;
            float bottom = sa.yMin * k;

            _screen.style.paddingTop = BasePadTop + top;
            _screen.style.paddingBottom = BasePadBottom + bottom;
        }
    }
}
