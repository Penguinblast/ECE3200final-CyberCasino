using UnityEngine;
using System.Collections.Generic;
using CyberCasino.Poker;

public sealed class CasinoNetwork : MonoBehaviour
{
    const float ConnectionTime = 0.5f;
    const string Lobby = "lobby";
    readonly Dictionary<string, CasinoAnchor> nodes = new Dictionary<string, CasinoAnchor>();
    readonly List<CasinoAnchor> tables = new List<CasinoAnchor>();
    readonly CasinoPauseMenu pauseMenu = new CasinoPauseMenu();
    readonly CasinoConsole console = new CasinoConsole();
    readonly CasinoFeedOverlay overlay = new CasinoFeedOverlay();
    [SerializeField] PokerTableView pokerViewPrefab;
    [Header("Poker guest mission markers (-1 = none, seats 0 / 1 / 2)")]
    [Range(-1, 2)] public int pokerPartnerSeat = 0;
    [Range(-1, 2)] public int pokerEscortSeat = -1;
    PokerTerminal poker;DiceTerminal dice;
    Camera feed;
    CasinoAnchor hover, destination, activeTable;
    string nextZone;
    float elapsed, connectionStarted, leftLight, rightLight;
    Vector2 startCenter;
    float startSize;
    MirrorVisitor visitor;
    bool focused = true;

    public string Zone { get; private set; } = Lobby;
    public string Panel { get; private set; } = "";
    public bool IsConnecting => nextZone != null;
    public string FocusedTarget => hover ? hover.anchorId : "";
    public CasinoSession Session { get; private set; }

    void Awake()
    {
        feed = Camera.main;
        CasinoAudioSettings.StartMusic(gameObject);
        Session = new CasinoSession();
        foreach (var node in FindObjectsOfType<CasinoAnchor>())
        {
            nodes.Add(node.anchorId, node);
            if (node.anchorId.StartsWith("table.")) tables.Add(node);
        }
        visitor = new MirrorVisitor(transform, nodes);
        if (pokerViewPrefab)
            poker = new PokerTerminal(pokerViewPrefab, transform, Session, nodes, Back);
        dice=new DiceTerminal(Session,Back);
        if(pokerViewPrefab)dice.SetArt(pokerViewPrefab.FeltSprite,new[]{nodes["npc.guest1"].GetComponent<SpriteRenderer>().sprite,nodes["npc.guest2"].GetComponent<SpriteRenderer>().sprite,nodes["npc.guard1"].GetComponent<SpriteRenderer>().sprite});
        if(nodes.ContainsKey("table.sicbo"))nodes["table.sicbo"].displayName="三骰收钱桌";
        SetLens(Lobby, 1f);
    }

    void Update()
    {
        if (pauseMenu.IsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) pauseMenu.Back();
            return;
        }
        if (poker != null && poker.IsPaused)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) poker.ToggleSettings();
            return;
        }
        if (dice != null && dice.IsPaused)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) dice.CloseShop();
            return;
        }
        if(dice!=null&&dice.IsOpen&&focused)dice.Tick(Time.deltaTime);
        if (focused) Session.Tick(Time.deltaTime);
        visitor.Update(Session.VisitorIndex, Session.WishActive, Time.deltaTime);
        if (poker != null) {
            poker.PartnerSeat = pokerPartnerSeat;
            poker.EscortSeat = pokerEscortSeat;
            if (focused) poker.Tick(Time.deltaTime);
        }
        if (IsConnecting)
        {
            elapsed = Time.realtimeSinceStartup - connectionStarted;
            float ratio = Mathf.Clamp01(elapsed / ConnectionTime);
            SetLens(nextZone, Mathf.SmoothStep(0f, 1f, ratio));
            if (ratio >= 1f) FinishConnection();
            return;
        }

        SetLens(Zone, 1f); // Also refit immediately on window resize.
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (poker != null && poker.IsOpen) poker.ToggleSettings();
            else if (Zone == Lobby && (Panel.Length == 0 || activeTable)) OpenPauseMenu();
            else Back();
            return;
        }
        Vector2 pointer = Input.mousePosition;
        bool onMap = focused && Panel.Length == 0 && feed.pixelRect.Contains(pointer)
            && !console.OwnsPointer(Panel);
        hover = onMap ? FindTarget(feed.ScreenToWorldPoint(pointer)) : null;
        leftLight = LightLevel(leftLight, "room.restroom");
        rightLight = LightLevel(rightLight, "room.office");
        if (hover && Input.GetMouseButtonDown(0)) Connect(hover);
    }

    void OpenPauseMenu()
    {
        hover = null;
        dice?.CancelDrag();
        pauseMenu.Open(activeTable ? activeTable.anchorId : null);
    }

    float LightLevel(float previous, string id)
    {
        return Mathf.MoveTowards(previous, hover && hover.anchorId == id ? 1f : 0f, Time.unscaledDeltaTime * 7f);
    }

    public CasinoAnchor FindTarget(Vector2 worldPoint)
    {
        if (Zone == Lobby)
        {
            foreach (var table in tables)
                if (table.HitRect.Contains(worldPoint)) return table;
            if (nodes["room.restroom"].HitRect.Contains(worldPoint)) return nodes["room.restroom"];
            if (nodes["room.office"].HitRect.Contains(worldPoint)) return nodes["room.office"];
            return null;
        }
        var device = nodes[Zone == "restroom" ? "device.mirror" : "device.computer"];
        return device.HitRect.Contains(worldPoint) ? device : null;
    }

    public void Connect(CasinoAnchor target)
    {
        if (!target || pauseMenu.IsOpen || IsConnecting || Panel.Length != 0 || FindTarget(target.transform.position) != target) return;
        string id = target.anchorId;
        string zone = id.StartsWith("room.") ? id.Substring(5) : Zone;
        BeginConnection(zone, target);
    }

    void BeginConnection(string zone, CasinoAnchor target)
    {
        nextZone = zone;
        destination = target;
        hover = null;
        elapsed = 0f;
        connectionStarted = Time.realtimeSinceStartup;
        startCenter = feed.transform.position;
        startSize = feed.orthographicSize;
    }

    void FinishConnection()
    {
        Zone = nextZone;
        string id = destination ? destination.anchorId : "";
        nextZone = null;
        var target = destination;
        destination = null;
        if (id.StartsWith("table."))
        {
            activeTable = target;
            if(id=="table.sicbo"){Panel="dice";dice.Open();return;}
            if (!activeTable.RequestGame())
            {
                Panel = "table";
                if (id == "table.poker" || id == "table.vip") poker?.Open(target);
            }
        }
        else if (id == "device.mirror") Panel = "mirror";
        else if (id == "device.computer") Panel = "manager";
    }

    public void Back()
    {
        if (IsConnecting) return;
        hover = null;
        if (Panel.Length != 0)
        {
            poker?.Close();dice?.Close();
            Panel = "";
            activeTable = null;
        }
        else if (Zone != Lobby) BeginConnection(Lobby, null);
    }

    void SetLens(string zone, float progress)
    {
        float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        float top = 58f * scale / Mathf.Max(1, Screen.height);
        float bottom = 48f * scale / Mathf.Max(1, Screen.height);
        feed.rect = new Rect(0f, bottom, 1f, 1f - top - bottom);
        var frame = zone == Lobby ? new Rect(0f, -18f, 40f, 18f) : nodes["room." + zone].HitRect;
        float margin = zone == Lobby ? 0.15f : 0.38f;
        float aspect = feed.pixelWidth / (float)Mathf.Max(1, feed.pixelHeight);
        float size = Mathf.Max(frame.height * 0.5f + margin, (frame.width * 0.5f + margin) / aspect);
        Vector2 center = Vector2.Lerp(startCenter, frame.center, progress);
        feed.transform.position = new Vector3(center.x, center.y, -10f);
        feed.orthographicSize = Mathf.Lerp(startSize, size, progress);
    }

    void OnGUI()
    {
        bool enabled = GUI.enabled;
        bool paused = pauseMenu.IsOpen;
        try
        {
            GUI.enabled = enabled && !paused;
            DrawFloor();
        }
        finally
        {
            GUI.enabled = enabled;
        }
        if (paused) pauseMenu.Draw();
    }

    void DrawFloor()
    {
        if (dice != null && dice.IsOpen) { dice.Draw(OpenPauseMenu); return; }
        if (Session == null || (poker != null && poker.IsOpen)) return;
        var left = nodes["room.restroom"];
        var right = nodes["room.office"];
        string room = Zone == Lobby ? nextZone : Zone;
        if (!string.IsNullOrEmpty(room) && room != Lobby)
        {
            float t = Mathf.Clamp01(elapsed / ConnectionTime);
            float outside = !IsConnecting ? 1f : (Zone == Lobby ? t : nextZone == Lobby ? 1f - t : 1f);
            overlay.DrawOutside(feed, nodes["room." + room].HitRect, outside);
        }
        if (Zone == Lobby || nextZone == Lobby)
        {
            float transition = Mathf.Clamp01(elapsed / ConnectionTime);
            float leftFocus = nextZone == "restroom" ? transition : leftLight;
            float rightFocus = nextZone == "office" ? transition : rightLight;
            if (nextZone == Lobby && Zone == "restroom") leftFocus = 1f - transition;
            if (nextZone == Lobby && Zone == "office") rightFocus = 1f - transition;
            overlay.DrawRoomShade(feed, left, leftFocus);
            overlay.DrawRoomShade(feed, right, rightFocus);
        }
        if (Event.current.type == EventType.Repaint)
        {
            visitor.DrawCoins(feed);
            if (Zone != Lobby && Panel.Length == 0 && !IsConnecting)
            {
                var device = nodes[Zone == "restroom" ? "device.mirror" : "device.computer"];
                overlay.DrawBeacon(feed, device);
            }
            if (!IsConnecting && hover && Panel.Length == 0) overlay.DrawSelection(feed, hover);
        }
        console.Draw(Session, Panel, activeTable, Zone, Back, OpenPauseMenu);
        if (IsConnecting && Event.current.type == EventType.Repaint)
            overlay.DrawConnection(feed, destination, elapsed / ConnectionTime);
    }

    void OnApplicationPause(bool paused) { if (paused) Session?.Save(); }
    void OnApplicationFocus(bool hasFocus)
    {
        focused = hasFocus;
        if (!hasFocus) Session?.Save();
    }
    void OnApplicationQuit()
    {
        Session?.Save();
        CasinoAudioSettings.Save();
    }
}
