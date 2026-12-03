using System.Collections;
using UnityEngine;

// plays a scene with the skip prompt up. skipped, it's stopped where it is and the finish step sets what it would have left
public class SkippableScene : MonoBehaviour
{
    static SkippableScene current;

    private bool over;

    public static IEnumerator Play(IEnumerator scene, System.Func<IEnumerator> finish)
    {
        var playing = new GameObject("Skippable Scene").AddComponent<SkippableScene>();
        current = playing;
        playing.StartCoroutine(playing.Run(scene));
        SkipPrompt.Show();
        while (!playing.over && !SkipPrompt.Wanted) yield return null;
        SkipPrompt.Hide();
        bool skipped = !playing.over;
        playing.StopAllCoroutines();
        Destroy(playing.gameObject);
        if (!skipped) yield break;
        Quiet();
        yield return finish();
    }

    // something going on at the same time, which stops when the scene does
    public static Coroutine Alongside(IEnumerator part) => current.StartCoroutine(part);

    IEnumerator Run(IEnumerator scene)
    {
        yield return scene;
        over = true;
    }

    // everyone stops talking
    public static void Quiet()
    {
        SonnyBroadcast.Cancel();
        if (SuitHelper.Exists) SuitHelper.Get().Hush();
        DialogueBox.Shut();
        TechnicianVoice.Hush();
        foreach (CrewSpeech bubble in FindObjectsByType<CrewSpeech>()) bubble.Hide();
        TutorialHud.Get().CutAway();
    }

    // what pip didn't get to say still goes in the log
    public static void PutInPipLog(string[] lines)
    {
        foreach (string line in lines)
        {
            string said = line.TrimStart('~', '!', '^', ' ');
            if (said.Length > 0 && !SuitHelper.History.Contains(said)) SuitHelper.History.Add(said);
        }
    }
}
