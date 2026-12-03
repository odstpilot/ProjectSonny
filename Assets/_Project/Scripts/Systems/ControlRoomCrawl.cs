using UnityEngine;

// the vents round the buried control room door
public class ControlRoomCrawl : MonoBehaviour
{
    public const string Stage = "control-vents";
    const float HoldAtMost = 20f;
    const float CrawlLineAfter = 2.5f;

    public PlayerController player;
    [Tooltip("The door into the control room, buried.")]
    public Teleporter door;
    public BlockedWay shut;
    public BlockedWay arrival;
    public VentGrate hallGrate;
    public VentGrate roomGrate;
    [Tooltip("The technician, a little way into the ducts.")]
    public string crawlLine = "Just me in here this time... okay, keep crawling";
    [Tooltip("Under the objective to get in there, once they're down the stairs.")]
    public string downstairsStep = "It's just down the hallway. Follow the arrows";

    private ReactorLockdown lockdown;
    private PlayerHealthHandler handler;
    private StationMap hallFloor;
    private StationMap.Room hall;
    private float pipTalk, sincePip, inHall, inVents;
    private bool hallSet, wasInside, wasDown, crawled, said;

    void Awake()
    {
        if (shut != null) shut.Held = true;
    }

    void OnEnable() => PlayerHealthHandler.Returning += OnReturning;

    void OnDisable() => PlayerHealthHandler.Returning -= OnReturning;

    void Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player != null) handler = player.GetComponent<PlayerHealthHandler>();
        lockdown = FindAnyObjectByType<ReactorLockdown>();
        if (hallGrate != null) StationMap.Find(hallGrate.transform.position, out hallFloor, out hall);
    }

    void Update()
    {
        if (player == null || hallGrate == null || roomGrate == null || shut == null || arrival == null) return;
        bool here = hall != null && hall.World.Contains(player.transform.position);
        if (here) inHall += Time.deltaTime;
        shut.Held = VentNetwork.IsPlayerInside || (PipStillGoing() && inHall < HoldAtMost);

        string objective = TutorialHud.Get().Objective;
        bool down = hallFloor != null && StationMap.Current == hallFloor && objective == shut.afterObjective;
        if (down != wasDown && objective == shut.afterObjective)
            TutorialHud.Get().SetStep(down ? downstairsStep : ObjectiveGuide.StepFor(objective));
        wasDown = down;

        // dying down here shouldn't mean the whole reactor again
        if (!hallSet && here && handler != null && !handler.IsDying && objective == shut.afterObjective)
        {
            hallSet = true;
            handler.RespawnPoint = new Vector3(shut.respawnAt.x, shut.respawnAt.y, player.transform.position.z);
        }

        hallGrate.ShutDoor = shut.Reached || arrival.Reached || crawled ? null : door;
        // no crawling out on sonny
        SonnyFight fight = SonnyFight.Instance;
        roomGrate.enabled = !Teleporter.Held && (fight == null || fight.Current == SonnyFight.Step.Waiting);

        bool inside = VentNetwork.IsPlayerInside && hallGrate.Network.InUse;
        if (!inside) return;
        crawled = true;
        inVents += Time.deltaTime;
        if (said || inVents < CrawlLineAfter || SuitHelper.Wear != SuitHelper.Condition.Gone) return;
        said = true;
        TechnicianVoice.Say(crawlLine);
    }

    // the two grates are a long way apart
    void LateUpdate()
    {
        bool inside = VentNetwork.IsPlayerInside;
        if (wasInside && !inside && Camera.main != null && Camera.main.TryGetComponent(out CameraFallow follow)) follow.SnapToPlayer();
        wasInside = inside;
    }

    // waking up right by sonny would start the meeting too soon
    void OnReturning()
    {
        SonnyFight fight = SonnyFight.Instance;
        if (handler == null || arrival == null || handler.HeldRespawn == null || Teleporter.Held) return;
        if (fight != null && fight.Current != SonnyFight.Step.Waiting) return;
        handler.HeldRespawn = new Vector3(arrival.respawnAt.x, arrival.respawnAt.y, player.transform.position.z);
    }

    // gone, and the technician's had a moment
    bool PipStillGoing()
    {
        if (SuitHelper.Wear != SuitHelper.Condition.Gone)
        {
            pipTalk = 0.8f;
            if (lockdown == null) return true;
            foreach (string line in lockdown.technicianPipGone) pipTalk += TechnicianVoice.HoldFor(line) + 0.2f;
            foreach (string line in lockdown.technicianCleared) pipTalk += TechnicianVoice.HoldFor(line) + 0.2f;
            return true;
        }
        sincePip += Time.deltaTime;
        return sincePip < pipTalk;
    }
}
