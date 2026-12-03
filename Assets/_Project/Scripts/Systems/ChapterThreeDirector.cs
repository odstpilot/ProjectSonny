using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// runs chapter 3, from the reactor down to sonny
public class ChapterThreeDirector : MonoBehaviour
{
    public PlayerController player;
    [Tooltip("The rooms with a TV on the wall (StationTV), by their markers in the layout: Sonny's eyes, and its voice.")]
    public string tvRooms = "hkbmcdgro";
    [Tooltip("Across the top of the screen as the chapter starts.")]
    public string heading = "Chapter 3";
    public float headingSeconds = 3f;
    [Tooltip("The reactor core's marker in the layout: walking in from Chapter 2, or straight from this scene, it starts there.")]
    public char reactorRoom = 'r';
    [Tooltip("What Sonny's units in the last fight are made from (Prefabs/Characters/PlaceholderRobot).")]
    public GameObject botPrefab;
    [Tooltip("Puts a second workbench in the hallway outside Sonny's room, with parts for whatever's not made yet.")]
    public bool benchBeforeSonny = true;
    [Tooltip("The technician, first walking up to it.")]
    public string benchSeen = "A workbench... okay, whatever I can make, I'm making it before I go in there";

    static readonly Dictionary<Inventory.Material, string> PartLines = new Dictionary<Inventory.Material, string>
    {
        { Inventory.Material.MetalSheet, "Metal sheet, good" },
        { Inventory.Material.Circuit, "A circuit board, still clean" },
        { Inventory.Material.Battery, "Battery, and it's charged" },
        { Inventory.Material.Wire, "Wire... I'll take it" },
    };

    IEnumerator Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        SonnyFight fight = FindAnyObjectByType<SonnyFight>();
        if (fight == null) fight = gameObject.AddComponent<SonnyFight>();
        if (fight.botPrefab == null) fight.botPrefab = botPrefab;
        if (fight.player == null) fight.player = player;
        ChapterTwoDirector.DressStation(gameObject, tvRooms);
        TutorialHud hud = TutorialHud.Get();
        hud.SetFade(1f);
        player.SetScriptedInput(Vector2.zero, false);
        yield return null;

        bool resuming = SaveGame.ResumePending;
        SaveGame.Checkpoint checkpoint = resuming ? SaveGame.Resuming : null;
        Vector2? walkedIn = Teleporter.TakeArrival();
        if (resuming && !string.IsNullOrEmpty(checkpoint.stage)) FillStage(checkpoint);
        if (resuming) Inventory.Load(checkpoint.inventory);
        else if (walkedIn == null) Inventory.Reset();
        if (benchBeforeSonny) PlaceFrontBench();

        var comms = FindAnyObjectByType<CommsRing>();
        string next = resuming ? checkpoint.nextObjective : comms != null ? comms.afterObjective : "";
        if (string.IsNullOrEmpty(next) && comms != null) next = comms.afterObjective;
        SonnyFight.Step fightStep = SonnyFight.Step.Waiting;
        bool inFight = resuming && fight.Owns(next, out fightStep);
        BlockedWay control = ControlArrival();
        BlockedWay passed = ChapterTwoDirector.CatchUp(inFight && control != null ? control.objective : next);
        bool atVents = passed != null && passed.stage == ControlRoomCrawl.Stage;
        if (atVents || (passed != null && passed.arriveInRoom != '\0' && IsSonnysRoom(passed.arriveInRoom)))
        {
            var lockdown = FindAnyObjectByType<ReactorLockdown>();
            if (lockdown != null) lockdown.SkipToCleared();
            else SuitHelper.Wear = SuitHelper.Condition.Gone;
            if (atVents && ReactorArrival() is BlockedWay reactor)
            {
                reactor.ResumePassed();
                passed.ResumePassed();
            }
        }
        else if (resuming && ReactorArrival() is BlockedWay arrived) arrived.ResumePassed();

        if (resuming) SaveGame.PlacePlayer(checkpoint);
        else if (walkedIn is Vector2 at) Place(at);
        else if (ReactorArrival() is BlockedWay inside) Place(inside.standAt);
        if (SuitHelper.Wear != SuitHelper.Condition.Gone) SuitHelper.Get().ComeOnline();
        else StartCoroutine(SuitHelper.Get().GoOffline(true));
        if (resuming) SaveGame.DoneResuming();
        if (inFight) fight.ResumeAt(fightStep);

        player.ClearScriptedInput();
        if (resuming)
        {
            yield return hud.FadeTo(0f, 1.2f);
            yield break;
        }
        SaveGame.ChapterStarted(next);
        StartCoroutine(hud.FadeTo(0f, 0.8f));
        yield return new WaitForSeconds(0.4f);
        yield return hud.Heading(heading, headingSeconds);
    }

    void Place(Vector2 at)
    {
        player.transform.position = new Vector3(at.x, at.y, player.transform.position.z);
        if (player.TryGetComponent(out Rigidbody2D body)) body.position = at;
        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out CameraFallow follow)) follow.SnapToPlayer();
    }

    // a bench by the control room door, to stock up before the fight
    void PlaceFrontBench()
    {
        var workshop = FindAnyObjectByType<Workshop>();
        var sonny = FindAnyObjectByType<SonnyBox>();
        if (workshop == null || sonny == null || !StationMap.Find(sonny.transform.position, out _, out StationMap.Room arena)) return;
        Teleporter[] doors = FindObjectsByType<Teleporter>();
        Teleporter way = System.Array.Find(doors, d => d.teleportTarget != null && arena.World.Contains(d.teleportTarget.position) && !arena.World.Contains(d.Mouth));
        if (way == null || !StationMap.Find(way.Mouth, out _, out StationMap.Room hall) || hall == arena)
        {
            Debug.LogWarning($"{name}: couldn't find the hallway outside Sonny's room for the workbench.", this);
            return;
        }

        var clear = new List<Vector2>();
        foreach (Teleporter door in doors) clear.Add(door.Mouth);
        foreach (Stairway stairs in FindObjectsByType<Stairway>())
        {
            clear.Add(stairs.transform.position);
            if (stairs.arrival != null) clear.Add(stairs.arrival.position);
        }
        foreach (VentGrate grate in FindObjectsByType<VentGrate>())
        {
            clear.Add(grate.transform.position);
            clear.Add(grate.ExitPoint);
        }
        if (WayAt(ControlRoomCrawl.Stage) is BlockedWay shut)
        {
            clear.Add(shut.standAt);
            clear.Add(shut.respawnAt);
        }

        Rect room = hall.World;
        bool best = false;
        Vector2 feet = default;
        float score = float.MaxValue;
        for (float x = Mathf.Floor(room.xMin) + 1.5f; x <= room.xMax - 1.4f; x += 0.5f)
            for (int row = Mathf.FloorToInt(room.yMin); row < Mathf.CeilToInt(room.yMax); row++)
            {
                var at = new Vector2(x, row + 0.2f);
                if (Solid(at + new Vector2(0f, 0.35f), new Vector2(2.6f, 0.8f)) || Solid(at + new Vector2(0f, -0.9f), new Vector2(2.6f, 1.2f))) continue;
                if (clear.Exists(c => Vector2.Distance(c, at) < 2.6f) || (way.locked && Vector2.Distance(way.Mouth, at) < 4f)) continue;
                float s = Mathf.Abs(x - way.Mouth.x) + (Solid(at + new Vector2(0f, 1.1f), new Vector2(0.4f, 0.3f)) ? 0f : 50f) - row * 0.01f;
                if (s >= score) continue;
                score = s;
                feet = at;
                best = true;
            }
        if (!best)
        {
            Debug.LogWarning($"{name}: no room in the hallway outside Sonny's room for the workbench.", this);
            return;
        }

        float z = player.transform.position.z;
        var holder = new GameObject("Workbench (before Sonny)");
        holder.transform.SetParent(transform, false);
        holder.transform.position = new Vector3(feet.x, feet.y + DepthSort.FeetToCenter, z);
        var box = holder.AddComponent<BoxCollider2D>();
        box.size = new Vector2(2.4f, 0.6f);
        box.offset = new Vector2(0f, 0.3f - DepthSort.FeetToCenter);
        var bench = holder.AddComponent<CraftingBench>();
        bench.interactRange = 0.8f;
        workshop.AddBench(bench);
        PlaceParts(workshop.Missing(), room, feet, clear, z);
        StartCoroutine(NoticeBench(bench.WorkPoint));
    }

    void PlaceParts(List<Inventory.Material> parts, Rect room, Vector2 benchFeet, List<Vector2> clear, float z)
    {
        var used = new List<Vector2> { benchFeet + new Vector2(0f, -0.8f) };
        var counts = new Dictionary<Inventory.Material, int>();
        foreach (Inventory.Material material in parts)
        {
            counts.TryGetValue(material, out int n);
            counts[material] = ++n;
            string id = $"scrap-sonny-bench-{material}-{n}";
            if (Inventory.Took(id)) continue;
            Vector2? spot = null;
            float closest = float.MaxValue;
            for (float x = Mathf.Floor(room.xMin) + 0.5f; x < room.xMax; x += 1f)
                for (float y = Mathf.Floor(room.yMin) + 0.5f; y < room.yMax; y += 1f)
                {
                    var at = new Vector2(x, y);
                    float d = Vector2.Distance(at, benchFeet);
                    if (d >= closest || d < 1.4f || Solid(at, new Vector2(0.8f, 0.8f))) continue;
                    if (used.Exists(u => Vector2.Distance(u, at) < 0.9f) || clear.Exists(c => Vector2.Distance(c, at) < 1.6f)) continue;
                    closest = d;
                    spot = at;
                }
            if (spot == null) return;
            used.Add(spot.Value);
            var scrap = new GameObject($"Scrap ({Inventory.Name(material)})");
            scrap.SetActive(false);
            scrap.transform.SetParent(transform, false);
            scrap.transform.position = new Vector3(spot.Value.x, spot.Value.y, z);
            var hit = scrap.AddComponent<BoxCollider2D>();
            hit.isTrigger = true;
            hit.size = new Vector2(0.6f, 0.5f);
            var piece = scrap.AddComponent<ScrapPickup>();
            piece.id = id;
            piece.material = material;
            piece.technicianLine = n == 1 ? PartLines[material] : "";
            scrap.SetActive(true);
        }
    }

    IEnumerator NoticeBench(Vector2 at)
    {
        while (player != null && Vector2.Distance(player.transform.position, at) > 3.5f) yield return null;
        if (player == null || (SonnyFight.Instance != null && SonnyFight.Instance.Current != SonnyFight.Step.Waiting)) yield break;
        yield return TechnicianVoice.Think(benchSeen);
    }

    static bool Solid(Vector2 center, Vector2 size)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, size, 0f))
            if (!hit.isTrigger && !hit.CompareTag("Player")) return true;
        return false;
    }

    BlockedWay ReactorArrival() => System.Array.Find(FindObjectsByType<BlockedWay>(), w => w.arriveInRoom == reactorRoom);

    static BlockedWay WayAt(string stage) => System.Array.Find(FindObjectsByType<BlockedWay>(), w => w.stage == stage);

    static BlockedWay ControlArrival() => WayAt("control-room");

    static bool IsSonnysRoom(char marker)
    {
        var sonny = FindAnyObjectByType<SonnyBox>();
        return sonny != null && StationMap.Find(sonny.transform.position, out _, out StationMap.Room room) && room.marker == marker;
    }

    void FillStage(SaveGame.Checkpoint checkpoint)
    {
        var comms = FindAnyObjectByType<CommsRing>();
        var lockdown = FindAnyObjectByType<ReactorLockdown>();
        BlockedWay control = ControlArrival();
        SonnyFight fight = FindAnyObjectByType<SonnyFight>();
        Vector2? at = null;
        string next = comms != null ? comms.afterObjective : null;
        switch (checkpoint.stage)
        {
            case "reactor-lockdown":
                at = lockdown != null ? lockdown.standAt : (Vector2?)null;
                break;
            case "reactor-cleared":
                at = lockdown != null ? lockdown.clearedStandAt : (Vector2?)null;
                if (lockdown != null) lockdown.SkipToCleared();
                break;
            case ControlRoomCrawl.Stage:
                BlockedWay shut = WayAt(ControlRoomCrawl.Stage);
                next = shut != null ? shut.objective : null;
                at = shut != null ? shut.standAt : (Vector2?)null;
                break;
            case "control-room":
                next = control != null ? control.objective : null;
                at = control != null ? control.standAt : (Vector2?)null;
                break;
            case "sonny-second-wave":
            case "sonny-last-pylons":
            case "sonny-core":
            case "ending":
                SonnyFight.Step step = checkpoint.stage == "ending" ? SonnyFight.Step.Dead
                    : checkpoint.stage == "sonny-core" ? SonnyFight.Step.Core
                    : checkpoint.stage == "sonny-last-pylons" ? SonnyFight.Step.LastPylons : SonnyFight.Step.Loose;
                next = fight != null && control != null ? fight.ObjectiveFor(step) : null;
                at = control != null ? control.standAt : (Vector2?)null;
                break;
            default:
                next = null;
                break;
        }
        if (next == null) Debug.LogWarning($"{name}: there's no stage called \"{checkpoint.stage}\" in Chapter 3 (or what it needs isn't in the scene).", this);
        Inventory.Reset();
        foreach (string made in new[] { Workshop.EmpId, Workshop.CrowbarId, Workshop.BlasterId }) Inventory.Grant(made);
        checkpoint.inventory = Inventory.Save();
        checkpoint.nextObjective = next ?? "";
        checkpoint.hasPosition = at.HasValue;
        if (at.HasValue)
        {
            checkpoint.x = at.Value.x;
            checkpoint.y = at.Value.y;
        }
    }
}
