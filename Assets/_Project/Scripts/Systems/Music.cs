using UnityEngine;
using UnityEngine.SceneManagement;

// the soundtrack: one track at a time, crossfaded, and silence for the scary parts
public class Music : MonoBehaviour
{
    public enum Track { None, Title, Station, Fight, Boss, Ending }

    // clips live in Audio/Music/Resources/Music
    static readonly string[] Files = { "", "Music/Title", "Music/Station", "Music/Fight", "Music/Boss", "Music/Ending" };
    static readonly float[] Levels = { 0f, 0.55f, 0.4f, 0.5f, 0.55f, 0.55f };

    static Music instance;

    private readonly AudioSource[] sources = new AudioSource[2];
    private readonly float[] fade = new float[2], target = new float[2], speed = new float[2], level = new float[2];
    private int on;
    private Track playing;
    private float dim = 1f, dimTarget = 1f, dimSpeed;
    private readonly System.Collections.Generic.HashSet<Track> missing = new System.Collections.Generic.HashSet<Track>();

    public static Track Playing => instance != null ? instance.playing : Track.None;

    public static void Play(Track track, float seconds = 2f) => Get().Switch(track, seconds);

    public static void Stop(float seconds = 1.5f)
    {
        if (instance != null) instance.Switch(Track.None, seconds);
    }

    // lower whatever's on without losing its place, 1 is back to normal
    public static void Dim(float to, float seconds)
    {
        Music music = Get();
        music.dimTarget = Mathf.Clamp01(to);
        music.dimSpeed = seconds > 0f ? 1f / seconds : float.MaxValue;
    }

    static Music Get()
    {
        if (instance == null)
        {
            var holder = new GameObject("Music");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<Music>();
        }
        return instance;
    }

    void Awake()
    {
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.bypassReverbZones = true;
            source.volume = 0f;
            sources[i] = source;
        }
        SceneManager.sceneLoaded += OnLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        if (instance == this) instance = null;
    }

    // a new scene starts quiet unless its director asks for a track
    void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        Switch(Track.None, 1.2f);
        dimTarget = dim = 1f;
    }

    void Switch(Track track, float seconds)
    {
        float rate = seconds > 0f ? 1f / seconds : float.MaxValue;
        AudioClip clip = track == Track.None ? null : Clip(track);
        if (track != Track.None && clip == null) track = Track.None;
        playing = track;

        int keep = -1;
        if (clip != null)
            for (int i = 0; i < sources.Length; i++)
                if (sources[i].clip == clip && sources[i].isPlaying && fade[i] > 0f) keep = i;
        if (clip != null && keep < 0)
        {
            keep = fade[on] <= 0f || !sources[on].isPlaying ? on : 1 - on;
            if (sources[keep].isPlaying && fade[keep] > 0f) keep = fade[0] <= fade[1] ? 0 : 1;
            sources[keep].Stop();
            sources[keep].clip = clip;
            sources[keep].time = 0f;
            sources[keep].Play();
            fade[keep] = 0f;
        }
        for (int i = 0; i < sources.Length; i++)
        {
            target[i] = i == keep ? 1f : 0f;
            speed[i] = rate;
        }
        if (keep >= 0)
        {
            on = keep;
            level[keep] = Levels[(int)track];
        }
    }

    AudioClip Clip(Track track)
    {
        AudioClip clip = Resources.Load<AudioClip>(Files[(int)track]);
        if (clip == null && missing.Add(track)) Debug.LogWarning($"Music: there's no clip at Resources/{Files[(int)track]}, so it stays quiet.");
        return clip;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        dim = Mathf.MoveTowards(dim, dimTarget, dimSpeed * dt);
        for (int i = 0; i < sources.Length; i++)
        {
            fade[i] = Mathf.MoveTowards(fade[i], target[i], speed[i] * dt);
            float eased = fade[i] * fade[i] * (3f - 2f * fade[i]);
            sources[i].volume = eased * level[i] * dim * GameSettings.MusicVolume * SoundManager.Ducked;
            if (fade[i] <= 0f && target[i] <= 0f && sources[i].isPlaying) sources[i].Stop();
        }
    }
}
