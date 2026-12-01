using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class CasinoWalk : MonoBehaviour
{
    public Sprite[] frames;
    public float speed = 4.3f;
    private SpriteRenderer avatar;
    private Camera view;
    private CasinoAnchor[] anchors;
    private CasinoAnchor focus;
    private bool panel;
    private static Vector3? tableReturnPosition;
    private int direction = 1;
    private float stride;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTableReturn()
    {
        tableReturnPosition = null;
    }

    void Start()
    {
        avatar = GetComponent<SpriteRenderer>();
        view = Camera.main;
        anchors = FindObjectsOfType<CasinoAnchor>();
        if (tableReturnPosition.HasValue)
        {
            transform.position = tableReturnPosition.Value;
            tableReturnPosition = null;
        }
        Follow();
    }

    void Update()
    {
        if (panel)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E)) panel = false;
            return;
        }
        Vector2 axis = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1);
        Vector2 delta = axis * speed * Mathf.Min(Time.deltaTime, 0.05f);
        Move(new Vector2(delta.x, 0));
        Move(new Vector2(0, delta.y));
        if (axis.sqrMagnitude > 0)
        {
            direction = Mathf.Abs(axis.x) > Mathf.Abs(axis.y) ? (axis.x > 0 ? 3 : 2) : (axis.y > 0 ? 0 : 1);
            stride += Time.deltaTime * 7;
        }
        int pose = axis.sqrMagnitude == 0 ? 0 : 1 + ((int)stride % 2);
        avatar.sprite = frames[direction * 3 + pose];
        avatar.sortingOrder = Mathf.RoundToInt(-Feet().y * 24);
        focus = null;
        float nearest = 1.25f;
        foreach (var anchor in anchors)
        {
            if (!anchor.dealerPosition) continue;
            float distance = Vector2.Distance(Feet(), anchor.dealerPosition.position);
            if (distance < nearest) { nearest = distance; focus = anchor; }
        }
        if (focus && Input.GetKeyDown(KeyCode.E)) InteractWithTable();
        Follow();
    }

    private void InteractWithTable()
    {
        panel = !focus.RequestGame();
        if (!panel) tableReturnPosition = transform.position;
    }

    Vector2 Feet() { return (Vector2)transform.position + Vector2.down * 0.53f; }

    void Move(Vector2 delta)
    {
        if (delta == Vector2.zero) return;
        if (!Physics2D.OverlapBox(Feet() + delta, new Vector2(0.44f, 0.24f), 0))
            transform.position += (Vector3)delta;
    }

    void Follow()
    {
        float halfHeight = Mathf.Min(5.3f, 20f / view.aspect);
        view.orthographicSize = halfHeight;
        float width = halfHeight * view.aspect;
        Vector3 p = transform.position;
        view.transform.position = new Vector3(
            Mathf.Round(Mathf.Clamp(p.x, width, 40f - width) * 24) / 24,
            Mathf.Round(Mathf.Clamp(p.y, -18f + halfHeight, -halfHeight) * 24) / 24, -10);
    }

    void OnGUI()
    {
        if (!focus) return;
        var area = new Rect(Screen.width / 2f - 130, Screen.height - 65, 260, 42);
        GUI.Box(area, panel ? focus.displayName + "\nTable reserved  |  Esc to return" : "[E]  " + focus.displayName);
    }
}
