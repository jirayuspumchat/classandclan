using UnityEngine;

namespace ClassAndClan.UI
{
    /// <summary>
    /// เพลงพื้นหลังของเกม เริ่มเล่นเองตอนเปิดเกม วนซ้ำ และอยู่ข้ามทุกฉาก
    /// ไฟล์เพลงอยู่ที่ Resources/Audio/Music/a_new_dawn.mp3
    /// ระดับเสียงเก็บใน PlayerPrefs คีย์ "music_volume" (0–1)
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        const string ClipPath = "Audio/Music/a_new_dawn";
        const string VolumeKey = "music_volume";
        const float DefaultVolume = 0.5f;
        const float FadeInSeconds = 2f;

        public static MusicPlayer Instance { get; private set; }

        AudioSource _source;
        float _targetVolume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Instance != null) return;
            var clip = Resources.Load<AudioClip>(ClipPath);
            if (clip == null)
            {
                Debug.LogWarning($"[MusicPlayer] ไม่พบเพลงที่ Resources/{ClipPath}");
                return;
            }

            var go = new GameObject("MusicPlayer");
            DontDestroyOnLoad(go);
            // ฉาก UI Toolkit อาจไม่มีกล้อง จึงต้องมีตัวรับเสียงอย่างน้อยหนึ่งตัว
            if (FindAnyObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();

            var player = go.AddComponent<MusicPlayer>();
            player.Play(clip);
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Play(AudioClip clip)
        {
            _targetVolume = PlayerPrefs.GetFloat(VolumeKey, DefaultVolume);
            _source = gameObject.AddComponent<AudioSource>();
            _source.clip = clip;
            _source.loop = true;
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0f;
            _source.Play();
        }

        void Update()
        {
            if (_source == null || _source.volume >= _targetVolume) return;
            _source.volume = Mathf.Min(_targetVolume, _source.volume + _targetVolume * Time.unscaledDeltaTime / FadeInSeconds);
        }

        /// <summary>ระดับเสียงเพลง 0–1 ตั้งแล้วจำไว้ข้ามรอบเล่น</summary>
        public float Volume
        {
            get => _targetVolume;
            set
            {
                _targetVolume = Mathf.Clamp01(value);
                if (_source != null) _source.volume = _targetVolume;
                PlayerPrefs.SetFloat(VolumeKey, _targetVolume);
            }
        }

        /// <summary>ระดับเสียงที่จำไว้ ใช้ได้แม้ตัวเล่นเพลงยังไม่ถูกสร้าง (เช่น หาไฟล์เพลงไม่เจอ)</summary>
        public static float SavedVolume
        {
            get => Instance != null ? Instance.Volume : PlayerPrefs.GetFloat(VolumeKey, DefaultVolume);
            set
            {
                if (Instance != null) Instance.Volume = value;
                else PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
            }
        }
    }
}
