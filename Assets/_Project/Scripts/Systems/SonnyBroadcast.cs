using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// sonny talking through the screens
public static class SonnyBroadcast
{
    const float TvWidth = 1.45f, TvHeight = 1.1f;
    const float Apart = 3.5f;
    const float WallLift = 1.5f;
    const float NearPlayer = 14f;

    public static bool IsSonny(string speaker) =>
        !string.IsNullOrEmpty(speaker) && speaker.Trim().Equals("Sonny", System.StringComparison.OrdinalIgnoreCase);

    // a line whose coroutine got stopped stops counting after a few seconds
    public static bool Speaking => speaking && Time.unscaledTime - heardAt < 3f;

    static bool speaking;
    static float heardAt;
    static int lineNumber;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        speaking = false;
        spoken.Clear();
    }

    public static IEnumerator Say(string line, float holdSeconds = 2f, bool slip = false)
    {
        string[] words = (line ?? "").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) yield break;
        bool hostile = slip || FindChapterOne() == null;
        List<StationTV> tvs = TVsNearPlayer();
        var screens = new List<SonnyScreen>();
        foreach (SonnyScreen monitor in SonnyScreen.All)
            if (monitor != null && monitor.IsOn) screens.Add(monitor);

        int mine = ++lineNumber;
        speaking = true;
        heardAt = Time.unscaledTime;
        TutorialHud hud = TutorialHud.Get();
        string caption = string.Join(" ", words).ToUpperInvariant();
        int captioned = 0;
        foreach (StationTV tv in tvs) tv.BeginBroadcast();
        yield return Wait(0.35f);

        for (int i = 0; i < words.Length; i++)
        {
            if (mine != lineNumber) yield break;
            string shown = words[i].ToUpperInvariant();
            captioned += (i > 0 ? 1 : 0) + shown.Length;
            if (hud != null) hud.SonnyCaption(caption, captioned, hostile);
            foreach (StationTV tv in tvs) tv.ShowWord(shown, hostile);
            foreach (SonnyScreen monitor in screens) monitor.ShowWord(shown);
            Speak(shown, hostile);
            bool stop = shown.EndsWith(".") || shown.EndsWith("?") || shown.EndsWith("!");
            yield return Wait(0.4f + 0.04f * shown.Length + (stop ? 0.35f : 0f));
            foreach (StationTV tv in tvs) tv.BetweenWords();
            foreach (SonnyScreen monitor in screens) monitor.ShowWord("");
            yield return Wait(0.1f);
        }

        if (mine != lineNumber) yield break;
        foreach (StationTV tv in tvs) tv.EndBroadcast(holdSeconds + 1.5f);
        TutorialHud.EndSonnyCaption(holdSeconds);
        yield return Wait(holdSeconds);
        if (mine == lineNumber) speaking = false;
    }

    public static void Cancel()
    {
        lineNumber++;
        speaking = false;
        foreach (StationTV tv in StationTV.All)
            if (tv != null && tv.Broadcasting) tv.EndBroadcast(0.5f);
        foreach (SonnyScreen monitor in SonnyScreen.All)
            if (monitor != null) monitor.ShowWord("");
        TutorialHud.EndSonnyCaption(0f);
    }

    static Object FindChapterOne() => Object.FindAnyObjectByType<ChapterOneDirector>();

    static List<StationTV> TVsNearPlayer()
    {
        var near = new List<StationTV>();
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null) return near;
        Vector2 at = player.transform.position;
        StationMap map = StationMap.Current;
        if (map != null && map.Locate(at, out _, out StationMap.Room here))
            foreach (StationTV tv in StationTV.All)
                if (tv.room == here.marker) near.Add(tv);
        if (near.Count > 0) return near;
        foreach (StationTV tv in StationTV.All)
            if (Vector2.Distance(at, tv.transform.position) <= NearPlayer) near.Add(tv);
        return near;
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += PauseMenu.IsPaused ? 0f : Time.unscaledDeltaTime)
        {
            heardAt = Time.unscaledTime;
            yield return null;
        }
    }

    // its voice: a flat synth, a blip of sound per syllable
    const int VoiceRate = 22050;
    const float VoiceVolume = 0.6f;
    const string Vowels = "aeiouy";
    static AudioSource voice;
    static readonly Dictionary<string, AudioClip> spoken = new Dictionary<string, AudioClip>();

    static void Speak(string word, bool hostile)
    {
        if (voice == null)
        {
            voice = new GameObject("Sonny Voice").AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
        }
        AudioClip clip = VoiceClip(word, hostile);
        if (clip != null) voice.PlayOneShot(clip, VoiceVolume * GameSettings.EffectsVolume);
    }

    static AudioClip VoiceClip(string word, bool hostile)
    {
        string key = (hostile ? "!" : "") + word;
        if (spoken.TryGetValue(key, out AudioClip made) && made != null) return made;

        var syllables = new List<string>();
        var part = new System.Text.StringBuilder();
        bool inVowel = false;
        foreach (char c in word.ToLowerInvariant())
        {
            if (!char.IsLetterOrDigit(c)) continue;
            bool vowel = IsVowel(c);
            if (!vowel && inVowel)
            {
                syllables.Add(part.ToString());
                part.Clear();
            }
            part.Append(c);
            inVowel = vowel;
        }
        if (part.Length > 0)
        {
            if (!inVowel && syllables.Count > 0) syllables[syllables.Count - 1] += part.ToString();
            else syllables.Add(part.ToString());
        }
        if (syllables.Count == 0) return null;
        if (syllables.Count > 5) syllables.RemoveRange(5, syllables.Count - 5);

        char end = word[word.Length - 1];
        float bend = end == '?' ? 1.25f : end == '.' || end == '!' ? 0.82f : 1f;
        float pitch = hostile ? 96f : 132f;
        float[] steps = { 1f, 1.06f, 0.96f, 1.03f };
        var random = new System.Random(key.GetHashCode());
        var samples = new List<float>();
        float phase = 0f;

        void Voiced(float seconds, float f1, float f2, float from, float to, float loud)
        {
            int n = Mathf.CeilToInt(seconds * VoiceRate);
            for (int i = 0; i < n; i++)
            {
                float hz = Mathf.Lerp(from, to, i / (float)n);
                phase = Mathf.Repeat(phase + hz / VoiceRate, 1f);
                float wave = 0f;
                for (int h = 1; h * hz < 3800f; h++)
                {
                    float f = h * hz;
                    wave += (Peak(f, f1, 90f) + 0.7f * Peak(f, f2, 120f) + 0.25f * Peak(f, 2600f, 200f)) * Mathf.Sin(2f * Mathf.PI * h * phase);
                }
                if (hostile && random.NextDouble() > 0.0015) wave += phase < 0.5f ? 0.3f : -0.3f;
                float envelope = Mathf.Clamp01(i / (0.006f * VoiceRate)) * Mathf.Clamp01((n - i) / (0.02f * VoiceRate));
                samples.Add(wave * envelope * loud);
            }
        }

        void Hiss(float seconds, float loud, bool sharp)
        {
            int n = Mathf.CeilToInt(seconds * VoiceRate);
            float last = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                float sound = sharp ? white - last : white * 0.6f;
                last = white;
                samples.Add(sound * Mathf.Sin(Mathf.PI * i / n) * loud);
            }
        }

        void Gap(float seconds)
        {
            for (int i = Mathf.CeilToInt(seconds * VoiceRate); i > 0; i--) samples.Add(0f);
        }

        void Consonant(char c, float hz, bool after)
        {
            float shorter = after ? 0.7f : 1f;
            if ("ptkbdgqc".IndexOf(c) >= 0)
            {
                Gap(0.012f * shorter);
                Hiss(0.016f, 0.55f, false);
            }
            else if ("szxj".IndexOf(c) >= 0) Hiss(0.06f * shorter, 0.3f, true);
            else if ("fhv".IndexOf(c) >= 0) Hiss(0.035f * shorter, 0.22f, false);
            else Voiced(0.035f * shorter, 300f, 1100f, hz, hz, 0.45f);
        }

        for (int s = 0; s < syllables.Count; s++)
        {
            string syllable = syllables[s];
            float hz = pitch * steps[(s + syllable.Length) % steps.Length];
            bool last = s == syllables.Count - 1;
            int vowelAt = -1, vowels = 0;
            for (int i = 0; i < syllable.Length; i++)
            {
                if (!IsVowel(syllable[i])) continue;
                if (vowelAt < 0) vowelAt = i;
                vowels++;
            }
            for (int i = 0; i < syllable.Length; i++)
            {
                if (i == vowelAt)
                {
                    Vector2 formants = Formants(syllable[i]);
                    Voiced(Mathf.Min(0.07f + 0.015f * vowels, 0.12f), formants.x, formants.y, hz, last ? hz * bend : hz, 1f);
                    i += vowels - 1;
                }
                else Consonant(syllable[i], hz, vowelAt >= 0 && i > vowelAt);
            }
            Gap(0.02f);
        }

        float peak = 0.0001f;
        foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
        float levels = hostile ? 10f : 24f;
        var data = new float[samples.Count];
        for (int i = 0; i < data.Length; i++)
        {
            float sample = samples[i] / peak * 0.6f;
            if (hostile) sample *= 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 35f * i / VoiceRate);
            data[i] = Mathf.Round(sample * levels) / levels;
        }
        AudioClip clip = AudioClip.Create("Sonny Voice", data.Length, 1, VoiceRate, false);
        clip.SetData(data, 0);
        spoken[key] = clip;
        return clip;
    }

    static bool IsVowel(char c) => Vowels.IndexOf(c) >= 0 || char.IsDigit(c);

    static float Peak(float frequency, float center, float width)
    {
        float off = (frequency - center) / width;
        return 1f / (1f + off * off);
    }

    static Vector2 Formants(char vowel) => vowel switch
    {
        'a' => new Vector2(730f, 1090f),
        'e' => new Vector2(530f, 1840f),
        'i' => new Vector2(300f, 2250f),
        'o' => new Vector2(570f, 840f),
        'u' => new Vector2(320f, 880f),
        'y' => new Vector2(400f, 1900f),
        _ => new Vector2(550f, 1200f),
    };

    public static void PlaceTVs(string rooms, bool rogue)
    {
        var taken = new List<Bounds>();
        foreach (SpriteRenderer drawn in Object.FindObjectsByType<SpriteRenderer>())
            if (drawn.enabled && drawn.bounds.size.x < 6f && drawn.bounds.size.y < 6f) taken.Add(drawn.bounds);

        foreach (StationMap map in Object.FindObjectsByType<StationMap>())
            foreach (StationMap.Room room in map.rooms)
            {
                if (rooms.IndexOf(room.marker) < 0) continue;
                Rect floor = room.World;
                if (floor.width < 6f) continue;
                float y = floor.yMax + WallLift;
                float[] aims = floor.width >= 24f ? new[] { 0.3f, 0.7f } : new[] { 0.35f };
                var hung = new List<float>();
                foreach (float aim in aims)
                {
                    float? spot = ClearSpot(floor, y, floor.xMin + floor.width * aim, taken, hung);
                    if (spot == null) continue;
                    hung.Add(spot.Value);
                    var set = new GameObject($"TV ({room.name})").AddComponent<StationTV>();
                    set.transform.position = new Vector3(spot.Value, y, 0f);
                    set.room = room.marker;
                    set.rogue = rogue;
                    taken.Add(new Bounds(set.transform.position, new Vector3(TvWidth, TvHeight, 1f)));
                }
            }
    }

    static float? ClearSpot(Rect floor, float y, float wanted, List<Bounds> taken, List<float> hung)
    {
        float? best = null;
        float closest = float.MaxValue;
        for (float x = floor.xMin + 1.2f; x <= floor.xMax - 1.2f; x += 0.5f)
        {
            var box = new Bounds(new Vector3(x, y, 0f), new Vector3(TvWidth + 0.3f, TvHeight + 0.2f, 100f));
            bool clear = true;
            foreach (Bounds other in taken)
            {
                var flat = new Bounds(new Vector3(other.center.x, other.center.y, 0f), new Vector3(other.size.x, other.size.y, 100f));
                if (box.Intersects(flat))
                {
                    clear = false;
                    break;
                }
            }
            foreach (float other in hung)
                if (Mathf.Abs(other - x) < Apart) clear = false;
            foreach (StationTV set in StationTV.All)
                if (Vector2.Distance(set.transform.position, new Vector2(x, y)) < Apart) clear = false;
            if (!clear || Mathf.Abs(x - wanted) >= closest) continue;
            closest = Mathf.Abs(x - wanted);
            best = x;
        }
        return best;
    }
}
