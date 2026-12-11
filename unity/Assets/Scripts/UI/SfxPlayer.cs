using System.Collections.Generic;
using UnityEngine;

namespace ClassAndClan.UI
{
    /// <summary>รายการเสียงเอฟเฟกต์ (SFX) ที่คัดเลือกให้เข้ากับธีมสมุดโน้ตโรงเรียนของเกม</summary>
    public enum SfxId
    {
        None = 0,
        PageFlip,
        PageShuffle,
        SheetOpen,
        SheetClose,
        Positive,
        Sparkle,
        Money,
        CameraShutter,
        Victory,
        ConflictHit,
        FailEnding,
        /// <summary>เสียงคลิกปุ่มทั่วไป เบาและสั้น เล่นอัตโนมัติเมื่อปุ่มไม่มีเสียงของตัวเอง</summary>
        Click,
        /// <summary>เลือกตัวเลือก เช่น ชิป ช่องตาราง ปุ่มแบ่งส่วน แถวในรายการ</summary>
        Select,
        /// <summary>สลับแท็บหรือตัวกรอง</summary>
        Tab,
    }

    /// <summary>
    /// ตัวเล่นเสียงเอฟเฟกต์ (SFX) ส่วนกลาง อยู่ข้ามทุกฉากคู่กับ MusicPlayer
    /// ไฟล์เสียงอยู่ที่ Resources/Audio/Sfx/ และระดับเสียงเก็บใน PlayerPrefs คีย์ "sfx_volume" (0–1)
    /// ใช้พูล AudioSource หลายช่องเพื่อให้สุ่ม Pitch ได้โดยไม่กระทบเสียงที่กำลังดังค้างอยู่
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        const string VolumeKey = "sfx_volume";
        const float DefaultVolume = 0.75f;
        const int VoiceCount = 4;

        readonly struct Spec
        {
            public readonly string Path;
            public readonly float BaseVolume;
            public readonly float BasePitch;
            public readonly float PitchJitter;
            public readonly float Cooldown;

            public Spec(string path, float baseVolume, float pitchJitter, float cooldown, float basePitch = 1f)
            {
                Path = path;
                BaseVolume = baseVolume;
                BasePitch = basePitch;
                PitchJitter = pitchJitter;
                Cooldown = cooldown;
            }
        }

        static readonly Dictionary<SfxId, Spec> Specs = new Dictionary<SfxId, Spec>
        {
            { SfxId.PageFlip,      new Spec("Audio/Sfx/page_flip",         0.45f, 0.04f,  0.08f)  },
            { SfxId.PageShuffle,   new Spec("Audio/Sfx/page_shuffle",      0.45f, 0.03f,  0.12f)  },
            { SfxId.SheetOpen,     new Spec("Audio/Sfx/sheet_open",        0.38f, 0.02f,  0.06f)  },
            { SfxId.SheetClose,    new Spec("Audio/Sfx/sheet_close",       0.35f, 0.02f,  0.06f)  },
            { SfxId.Positive,      new Spec("Audio/Sfx/fx_positive",       0.55f, 0.02f,  0.06f)  },
            { SfxId.Sparkle,       new Spec("Audio/Sfx/fx_sparkle",        0.55f, 0.02f,  0.10f)  },
            { SfxId.Money,         new Spec("Audio/Sfx/fx_money",          0.50f, 0.02f,  0.10f)  },
            { SfxId.CameraShutter, new Spec("Audio/Sfx/fx_camera_shutter", 0.60f, 0.01f,  0.10f)  },
            { SfxId.Victory,       new Spec("Audio/Sfx/fx_victory",        0.50f, 0.0f,   0.25f)  },
            { SfxId.ConflictHit,   new Spec("Audio/Sfx/fx_conflict_hit",   0.40f, 0.03f,  0.12f)  },
            { SfxId.FailEnding,    new Spec("Audio/Sfx/fx_fail_ending",    0.45f, 0.0f,   0.25f)  },
            { SfxId.Click,         new Spec("Audio/Sfx/ui_click",          0.30f, 0.04f,  0.04f)  },
            { SfxId.Select,        new Spec("Audio/Sfx/ui_select",         0.22f, 0.04f,  0.05f)  },
            { SfxId.Tab,           new Spec("Audio/Sfx/ui_tab",            0.28f, 0.03f,  0.05f)  },
        };

        static int _lastRequestFrame = -1;

        /// <summary>เฟรมนี้มีการสั่งเล่นเสียงไปแล้วหรือยัง (ใช้กันเสียงคลิกซ้อนกับเสียงของการกระทำ)</summary>
        public static bool PlayedThisFrame => _lastRequestFrame == Time.frameCount;

        /// <summary>
        /// เสียงตอบรับการแตะปุ่ม: เรียกหลังทำงานของปุ่มเสร็จ ถ้างานนั้นเล่นเสียงของตัวเองไปแล้วจะไม่เล่นซ้ำ
        /// ไม่ระบุเสียง (None) จะใช้เสียงคลิกปกติ
        /// </summary>
        public static void PlayTapFeedback(SfxId preferred = SfxId.None)
        {
            if (PlayedThisFrame) return;
            Play(preferred == SfxId.None ? SfxId.Click : preferred);
        }

        public static SfxPlayer Instance { get; private set; }

        readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>();
        readonly Dictionary<SfxId, float> _lastPlayedAt = new Dictionary<SfxId, float>();
        AudioSource[] _voices;
        int _nextVoice;
        float _volume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() => Ensure();

        static SfxPlayer Ensure()
        {
            if (!Application.isPlaying) return null;
            if (Instance != null) return Instance;

            var go = new GameObject("SfxPlayer");
            DontDestroyOnLoad(go);
            if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
            return go.AddComponent<SfxPlayer>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _volume = PlayerPrefs.GetFloat(VolumeKey, DefaultVolume);
            _voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                _voices[i] = src;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>ระดับเสียงเอฟเฟกต์ 0–1 ตั้งแล้วจำไว้ข้ามรอบเล่น</summary>
        public float Volume
        {
            get => _volume;
            set
            {
                _volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, _volume);
            }
        }

        /// <summary>ระดับเสียง SFX ที่จำไว้ ใช้ได้แม้ตัวเล่นยังไม่ถูกสร้าง</summary>
        public static float SavedVolume
        {
            get => Instance != null ? Instance.Volume : PlayerPrefs.GetFloat(VolumeKey, DefaultVolume);
            set
            {
                if (Instance != null) Instance.Volume = value;
                else PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
            }
        }

        /// <summary>เล่นเสียง SFX ตามรหัสที่กำหนด (ปลอดภัยใน EditMode และมีกันสแปมอัตโนมัติ)</summary>
        public static void Play(SfxId id, float volumeScale = 1f)
        {
            if (id == SfxId.None || !Application.isPlaying) return;
            _lastRequestFrame = Time.frameCount;
            var player = Ensure();
            if (player != null) player.PlayInternal(id, volumeScale);
        }

        void PlayInternal(SfxId id, float volumeScale)
        {
            if (_volume <= 0.001f || volumeScale <= 0.001f) return;
            if (!Specs.TryGetValue(id, out var spec)) return;

            float now = Time.unscaledTime;
            if (_lastPlayedAt.TryGetValue(id, out float prev) && now - prev < spec.Cooldown) return;
            _lastPlayedAt[id] = now;

            if (!_clips.TryGetValue(id, out var clip))
            {
                clip = Resources.Load<AudioClip>(spec.Path);
                _clips[id] = clip;
                if (clip == null)
                {
                    Debug.LogWarning($"[SfxPlayer] ไม่พบไฟล์เสียงที่ Resources/{spec.Path}");
                    return;
                }
            }
            if (clip == null) return;

            var voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.pitch = spec.BasePitch + (spec.PitchJitter > 0f ? Random.Range(-spec.PitchJitter, spec.PitchJitter) : 0f);
            voice.PlayOneShot(clip, Mathf.Clamp01(_volume * spec.BaseVolume * volumeScale));
        }
    }
}
