using System.Collections;
using UnityEngine;

// bot bursts out of the wall and grabs the player
public class WallGrab : MonoBehaviour
{
    public PlayerController player;
    [Tooltip("The bot, switched off behind the wall until it bursts out.")]
    public Health robot;
    [Tooltip("Where on the wall it bursts through.")]
    public Transform breachPoint;
    [Tooltip("Where the player sets it off: within triggerRange of here.")]
    public Vector2 triggerAt;
    public float triggerRange = 3f;
    [Tooltip("Only while this is the objective. Empty for any time.")]
    public string afterObjective = "";

    [Tooltip("Presses of E it takes to break free.")]
    public int breakFreePresses = 8;
    [Tooltip("Seconds without a press before it squeezes for a point of damage.")]
    public float squeezeEvery = 1.4f;
    [Tooltip("How far the view closes in while it has hold, as a fraction of its size: when it grabs, and by the last press.")]
    public Vector2 grabZoom = new Vector2(0.72f, 0.6f);
    [TextArea] public string[] technicianGrabbed = { "Get OFF me!" };
    [TextArea] public string[] technicianFree = { "...They're in the damn walls" };

    public static bool Holding { get; private set; }

    private bool sprung;
    private BlockedWay way;
    private bool lookedForWay;

    void OnDisable()
    {
        Holding = false;
        CameraZoom.Release(this);
        MashPrompt.Hide();
    }

    void Update()
    {
        if (sprung || player == null || robot == null) return;
        if (Time.timeScale <= 0f || DialogueBox.Busy || TutorialHud.ScreenCovered || VentNetwork.IsPlayerInside) return;
        if (!string.IsNullOrEmpty(afterObjective) && TutorialHud.Get().Objective != afterObjective && !WayReached()) return;
        if (Vector2.Distance(player.transform.position, triggerAt) > triggerRange) return;
        sprung = true;
        StartCoroutine(Grab());
    }

    // the way that sets afterObjective: once it's found, rushing ahead of pip's lines can't skip this
    bool WayReached()
    {
        if (!lookedForWay)
        {
            lookedForWay = true;
            foreach (BlockedWay candidate in FindObjectsByType<BlockedWay>())
                if (candidate.objective == afterObjective) way = candidate;
        }
        return way != null && way.Reached;
    }

    IEnumerator Grab()
    {
        Holding = true;
        if (SuitHelper.Exists) SuitHelper.Get().Hush();
        Transform target = player.transform;
        if (breachPoint != null) TutorialSetPieces.BlowInWall(breachPoint.position);
        robot.gameObject.SetActive(true);
        var brain = robot.GetComponent<PlaceholderRobot>();
        if (brain != null) brain.enabled = false;
        var body = robot.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.zero;
        player.SetScriptedInput(Vector2.zero, false);
        HitStop.Hold(0.3f, 0.25f);
        CameraZoom.Hold(this, grabZoom.x);

        Vector2 from = robot.transform.position;
        const float Leap = 0.3f;
        for (float t = 0f; t < Leap; t += Time.deltaTime)
        {
            float p = t / Leap;
            Vector2 onto = (Vector2)target.position + new Vector2(-0.35f, 0.25f);
            Vector2 at = Vector2.Lerp(from, onto, p) + Vector2.up * Mathf.Sin(p * Mathf.PI) * 0.8f;
            Move(at);
            yield return null;
        }
        CameraShake.Kick(Vector2.down, 0.25f);
        CameraShake.Shake(0.4f);
        CameraZoom.Punch(0.08f);
        Sfx.Play("Wall Grab");
        if (technicianGrabbed.Length > 0) TechnicianVoice.Say(technicianGrabbed[0], 1.4f);

        MashPrompt.Show("MASH TO BREAK FREE", "E");
        yield return null;
        int presses = 0;
        float lastPress = Time.time;
        while (presses < breakFreePresses)
        {
            if (Gone()) break;
            Vector2 onto = (Vector2)target.position + new Vector2(-0.35f, 0.25f);
            Move(onto + Random.insideUnitCircle * (0.03f + 0.02f * presses));
            player.SetScriptedInput(Vector2.zero, false);
            if (Input.GetKeyDown(KeyCode.E) && Time.timeScale > 0f)
            {
                presses++;
                lastPress = Time.time;
                CameraShake.Shake(0.12f);
                CameraShake.Kick(Random.insideUnitCircle.normalized, 0.08f);
                Sfx.Play("Grab Struggle", 0.8f, 0.9f + 0.3f * presses / breakFreePresses);
                MashPrompt.Press(presses / (float)breakFreePresses);
                CameraZoom.Hold(this, Mathf.Lerp(grabZoom.x, grabZoom.y, presses / (float)breakFreePresses));
            }
            if (Time.time - lastPress > squeezeEvery)
            {
                lastPress = Time.time;
                CameraShake.Shake(0.2f);
                Sfx.Play("Grab Squeeze");
                MashPrompt.Squeeze();
                if (target.TryGetComponent(out Health health))
                {
                    health.TakeDamage(new DamageInfo(1f, Vector2.down, 0f, robot.gameObject, target.position));
                    if (health.IsDead) break;
                }
            }
            yield return null;
        }
        MashPrompt.Hide();
        CameraZoom.Release(this);
        if (target.TryGetComponent(out Health playerHealth) && playerHealth.IsDead)
        {
            Holding = false;
            player.ClearScriptedInput();
            if (!Gone()) robot.gameObject.SetActive(false);
            yield break;
        }
        if (Gone())
        {
            player.ClearScriptedInput();
            Holding = false;
            yield return TechnicianVoice.Think(technicianFree);
            if (SuitHelper.Exists && PipManager.Lines.wallGrabFree.Length > 0) SuitHelper.Get().Tell(PipManager.Lines.wallGrabFree);
            yield break;
        }

        Sfx.Play("Break Free");
        CameraZoom.Punch(0.12f);
        CameraShake.Kick(Vector2.left, 0.35f);
        HitStop.Hold(0.4f, 0.2f);
        player.ClearScriptedInput();
        Holding = false;
        Vector2 back = breachPoint != null ? (Vector2)breachPoint.position + Vector2.down * 1.2f : (Vector2)robot.transform.position + Vector2.up;
        Vector2 start = robot.transform.position;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            Move(Vector2.Lerp(start, back, TitleUI.EaseOut(t / 0.25f)));
            yield return null;
        }
        if (body != null) body.linearVelocity = Vector2.zero;
        FallingDebris.Drop(robot.transform.position, 0f, 0.35f, 1.3f, solid: true);
        yield return new WaitForSeconds(0.45f);
        if (robot != null && !robot.IsDead) robot.Kill(gameObject);

        yield return TechnicianVoice.Think(technicianFree);
        if (SuitHelper.Exists && PipManager.Lines.wallGrabFree.Length > 0) SuitHelper.Get().Tell(PipManager.Lines.wallGrabFree);
    }

    // smashed it while it had hold: that's breaking free too
    bool Gone() => robot == null || robot.IsDead || !robot.gameObject.activeInHierarchy;

    void Move(Vector2 at)
    {
        if (robot == null) return;
        if (robot.TryGetComponent(out Rigidbody2D body)) body.MovePosition(at);
        else robot.transform.position = at;
    }
}
