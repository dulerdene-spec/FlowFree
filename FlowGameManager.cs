using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class FlowGameManager : MonoBehaviour
{
    public Button nextButton;
    public Button replayButton;
    public TextMeshProUGUI levelText;

    public float cellSize = 1.15f;

    private int startLevel = 0;

    private const float RefW = 348f;
    private const float RefH = 693f;
    private const float RefGridW = 345f;
    private const float RefGridCenterY = 365f;
    private float u;

    private int gridSize = 5;
    private int currentLevel = 0;
    private int moves = 0;
    private int bestMoves = 0;
    private bool levelComplete = false;
    private bool isFlipping = false;
    private int hintsLeft = 1;
    private SpriteRenderer hintIcon;
    private float camSize;
    private Coroutine winRoutine;

    private Color[,] gridColors;
    private bool[,] isEndpoint;
    private Dictionary<Color, List<Vector2Int>> paths = new Dictionary<Color, List<Vector2Int>>();
    private Dictionary<Color, LineRenderer> lineRenderers = new Dictionary<Color, LineRenderer>();
    private List<GameObject> spawnedObjects = new List<GameObject>();

    private bool isDragging = false;
    private Color activeColor;
    private Camera mainCam;
    private float lastAspect;
    private Vector3 gridOrigin;
    private Sprite circleSprite;
    private Sprite squareSprite;
    private Sprite solidSprite;

    private GameObject cursorHalo;
    private SpriteRenderer cursorHaloRenderer;

    private TextMeshPro titleText, flowsText, movesText, bestText, pipeText;
    private GameObject starObj;
    private int iconPx = 128;
    private SpriteRenderer[,] tintRenderers;

    private GameObject starOverlay;
    private GameObject dialogRoot;
    private TextMeshPro dialogTitleText, dialogBodyText, dialogNextLabel;

    private struct HudButton
    {
        public Vector3 center;
        public float radius;
        public Vector2 half;
        public Action action;
        public Func<bool> enabled;
    }
    private List<HudButton> hudButtons = new List<HudButton>();

    private Dictionary<Color, List<Vector2Int>> dragStart = new Dictionary<Color, List<Vector2Int>>();

    private struct DotPair
    {
        public Color color;
        public Vector2Int start;
        public Vector2Int end;
        public string solution;
        public DotPair(Color c, Vector2Int s, Vector2Int e, string sol)
        {
            color = c; start = s; end = e; solution = sol;
        }
    }

    private List<List<DotPair>> levels = new List<List<DotPair>>();

    void Start()
    {
        mainCam = Camera.main;
        u = (gridSize * cellSize) / RefGridW;

        CreateDefaultSprites();
        ApplyCamera();
        CreateCursorHalo();
        CreateHud();
        InitLevels();

        if (levelText != null) levelText.gameObject.SetActive(false);
        if (replayButton != null) replayButton.gameObject.SetActive(false);
        if (nextButton != null) nextButton.gameObject.SetActive(false);

        LoadLevel(startLevel);
    }

    Vector3 Ref(float px, float py)
    {
        return new Vector3((px - RefW * 0.5f) * u, (RefH * 0.5f - py) * u, 0f);
    }

    void ApplyCamera()
    {
        if (mainCam == null) return;
        mainCam.orthographic = true;
        mainCam.clearFlags = CameraClearFlags.SolidColor;
        mainCam.backgroundColor = Color.black;
        mainCam.transform.position = new Vector3(0f, 0f, -10f);
        mainCam.transform.rotation = Quaternion.identity;

        float halfW = RefW * 0.5f * u;
        float halfH = RefH * 0.5f * u;
        mainCam.orthographicSize = Mathf.Max(halfH, halfW / mainCam.aspect);
        camSize = mainCam.orthographicSize;
        lastAspect = mainCam.aspect;
    }

    void CreateDefaultSprites()
    {
        int sqSize = 64;
        Texture2D sqTex = new Texture2D(sqSize, sqSize, TextureFormat.RGBA32, false);
        Color borderCol = new Color(0.27f, 0.36f, 0.22f, 0.85f);
        Color fillCol = new Color(0f, 0f, 0f, 0.18f);
        for (int y = 0; y < sqSize; y++)
        {
            for (int x = 0; x < sqSize; x++)
            {
                bool isBorder = (x == 0 || y == 0 || x == sqSize - 1 || y == sqSize - 1);
                sqTex.SetPixel(x, y, isBorder ? borderCol : fillCol);
            }
        }
        sqTex.Apply();
        squareSprite = Sprite.Create(sqTex, new Rect(0, 0, sqSize, sqSize), new Vector2(0.5f, 0.5f), sqSize);

        int size = 128;
        Texture2D cTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(r, r));
                float alpha = Mathf.Clamp01((r - 2f - dist) * 0.5f);
                cTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        cTex.Apply();
        circleSprite = Sprite.Create(cTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);

        Texture2D solidTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                solidTex.SetPixel(x, y, Color.white);
        solidTex.Apply();
        solidSprite = Sprite.Create(solidTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
    }

    void CreateCursorHalo()
    {
        cursorHalo = new GameObject("CursorHalo");
        cursorHalo.transform.localScale = Vector3.one * (cellSize * 1.5f);
        cursorHaloRenderer = cursorHalo.AddComponent<SpriteRenderer>();
        cursorHaloRenderer.sprite = circleSprite;
        cursorHaloRenderer.sortingOrder = 5;
        cursorHalo.SetActive(false);
    }

    void CreateHud()
    {
        Color lightText = new Color(0.88f, 0.88f, 0.92f);

        titleText = CreateWorldText("Title", Ref(48f, 45f), TextAlignmentOptions.MidlineLeft, 30f, 0f);
        starObj = AddHudSprite("Star", MakeIcon(128, StarIcon), Ref(0f, 45f), 21f, 10);

        AddHudSprite("Back", MakeIcon(128, BackIcon), Ref(25f, 45f), 33f, 10);
        AddHudButton(Ref(25f, 45f), 24f, GoBack);

        flowsText = CreateWorldText("Flows", Ref(7f, 177f), TextAlignmentOptions.MidlineLeft, 14f, 0f);
        movesText = CreateWorldText("Moves", Ref(119f, 177f), TextAlignmentOptions.MidlineLeft, 14f, 0f);
        bestText = CreateWorldText("Best", Ref(193f, 177f), TextAlignmentOptions.MidlineLeft, 14f, 0f);
        pipeText = CreateWorldText("Pipe", Ref(346f, 177f), TextAlignmentOptions.MidlineRight, 14f, 1f);
        flowsText.color = movesText.color = bestText.color = pipeText.color = lightText;

        hintIcon = AddHudSprite("Hint", MakeIcon(128, BulbIcon), Ref(178f, 632f), 62f, 10).GetComponent<SpriteRenderer>();
        AddHudButton(Ref(178f, 632f), 28f, ShowHint);

        AddHudSprite("Clear", MakeIcon(128, ClearIcon), Ref(328f, 660f), 33f, 10);
        AddHudButton(Ref(328f, 660f), 24f, ClearBoard);

        CreateWinUi();
    }

    TextMeshPro CreateWorldText(string name, Vector3 pos, TextAlignmentOptions align, float pxSize, float pivotX)
    {
        GameObject go = new GameObject(name);
        var tmp = go.AddComponent<TextMeshPro>();
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(10f, pxSize * u * 3f);
        rt.pivot = new Vector2(pivotX, 0.5f);
        go.transform.position = pos;
        tmp.alignment = align;
        tmp.fontSize = pxSize * u * 10f;
        tmp.color = Color.white;
        tmp.sortingOrder = 10;
        return tmp;
    }

    GameObject AddHudSprite(string name, Sprite s, Vector3 pos, float worldPx, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * (worldPx * u);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return go;
    }

    void AddHudButton(Vector3 center, float radiusPx, Action action)
    {
        hudButtons.Add(new HudButton { center = center, radius = radiusPx * u, action = action });
    }

    void AddHudRectButton(Vector3 center, Vector2 halfPx, Action action, Func<bool> enabled)
    {
        hudButtons.Add(new HudButton { center = center, half = halfPx * u, action = action, enabled = enabled });
    }

    bool TryHudClick(Vector3 world)
    {
        foreach (var b in hudButtons)
        {
            if (b.enabled != null && !b.enabled()) continue;
            bool hit = b.half.x > 0f
                ? Mathf.Abs(world.x - b.center.x) <= b.half.x && Mathf.Abs(world.y - b.center.y) <= b.half.y
                : (world - b.center).sqrMagnitude <= b.radius * b.radius;
            if (hit)
            {
                b.action();
                return true;
            }
        }
        return false;
    }

    void SetTitle(string rich)
    {
        titleText.text = rich;
        titleText.ForceMeshUpdate();
        float widthPx = titleText.preferredWidth / u;
        starObj.transform.position = Ref(48f + widthPx + 16f, 45f);
    }

    Sprite MakeIcon(int size, Func<Vector2, Color> painter)
    {
        iconPx = size;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(((x + 0.5f) / size) * 2f - 1f, ((y + 0.5f) / size) * 2f - 1f);
                tex.SetPixel(x, y, painter(p));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    Color Cov(Color c, float d)
    {
        c.a *= Mathf.Clamp01(0.5f - d * iconPx * 0.5f);
        return c;
    }

    static float Ring(Vector2 p, float r, float w) { return Mathf.Abs(p.magnitude - r) - w; }

    static float Seg(Vector2 p, Vector2 a, Vector2 b, float w)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - w;
    }

    static float Poly(Vector2 p, Vector2[] v)
    {
        float d = Vector2.Dot(p - v[0], p - v[0]);
        float s = 1f;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            Vector2 e = v[j] - v[i];
            Vector2 w = p - v[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, Vector2.Dot(b, b));
            bool c1 = p.y >= v[i].y;
            bool c2 = p.y < v[j].y;
            bool c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
        }
        return s * Mathf.Sqrt(d);
    }

    private static readonly Vector2[] starVerts = BuildStar();
    static Vector2[] BuildStar()
    {
        var v = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float r = (i % 2 == 0) ? 0.95f : 0.4f;
            float a = (90f + i * 36f) * Mathf.Deg2Rad;
            v[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
        return v;
    }

    static float Circle(Vector2 p, float r) { return p.magnitude - r; }

    static float Box(Vector2 p, Vector2 half, float rad)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * rad;
        return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - rad;
    }

    static Color Over(Color top, Color bot)
    {
        float a = top.a + bot.a * (1f - top.a);
        if (a <= 0.0001f) return new Color(0f, 0f, 0f, 0f);
        Color c = (top * top.a + bot * bot.a * (1f - top.a)) / a;
        c.a = a;
        return c;
    }

    Color BulbIcon(Vector2 p)
    {
        Color yellow = new Color(1f, 0.85f, 0.1f);
        Color c = Cov(new Color(0f, 0f, 0f, 0.6f), Circle(p, 0.78f));
        c = Over(Cov(Color.white, Ring(p, 0.78f, 0.03f)), c);
        float[] angles = { 60f, 90f, 120f };
        foreach (float a in angles)
        {
            Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            c = Over(Cov(yellow, Seg(p, dir * 0.88f, dir * 0.99f, 0.035f)), c);
        }
        c = Over(Cov(yellow, Circle(p - new Vector2(0f, 0.08f), 0.3f)), c);
        c = Over(Cov(new Color(0.85f, 0.85f, 0.85f), Box(p - new Vector2(0f, -0.28f), new Vector2(0.14f, 0.08f), 0.03f)), c);
        return c;
    }

    private static readonly Vector2[] arrowHead = BuildArrowHead();
    static Vector2[] BuildArrowHead()
    {
        float a = 60f * Mathf.Deg2Rad;
        Vector2 n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 t = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
        Vector2 P = n * 0.42f;
        return new[] { P + t * 0.26f, P + n * 0.2f - t * 0.03f, P - n * 0.2f - t * 0.03f };
    }

    Color ClearIcon(Vector2 p)
    {
        p.x = -p.x;
        Color gray = new Color(0.78f, 0.78f, 0.8f);
        float ring = Ring(p, 0.9f, 0.04f);

        float t = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
        if (t < 0f) t += 360f;
        float arc = Mathf.Abs(p.magnitude - 0.42f) - 0.055f;
        if (t > 60f && t < 120f) arc = 1f;

        float head = Poly(p, arrowHead);
        return Cov(gray, Mathf.Min(ring, Mathf.Min(arc, head)));
    }

    Color XIcon(Vector2 p)
    {
        float d = Mathf.Min(
            Seg(p, new Vector2(-0.6f, -0.6f), new Vector2(0.6f, 0.6f), 0.1f),
            Seg(p, new Vector2(-0.6f, 0.6f), new Vector2(0.6f, -0.6f), 0.1f));
        return Cov(Color.white, d);
    }

    Color StarIcon(Vector2 p)
    {
        return Cov(Color.white, Poly(p, starVerts));
    }

    Color BackIcon(Vector2 p)
    {
        float ring = Ring(p, 0.9f, 0.045f);
        float arrow = Mathf.Min(
            Seg(p, new Vector2(-0.42f, 0f), new Vector2(0.42f, 0f), 0.06f),
            Seg(p, new Vector2(-0.42f, 0f), new Vector2(-0.08f, 0.34f), 0.06f),
            Seg(p, new Vector2(-0.42f, 0f), new Vector2(-0.08f, -0.34f), 0.06f));
        return Cov(Color.white, Mathf.Min(ring, arrow));
    }

    void InitLevels()
    {
        levels.Clear();

        Color red = new Color(0.96f, 0.08f, 0.08f);
        Color green = new Color(0.0f, 0.56f, 0.08f);
        Color blue = new Color(0.08f, 0.25f, 0.98f);
        Color yellow = new Color(0.96f, 0.92f, 0.05f);
        Color orange = new Color(1f, 0.52f, 0.0f);

        levels.Add(new List<DotPair> {
            new DotPair(red,    new Vector2Int(0, 4), new Vector2Int(4, 4), "RRRR"),
            new DotPair(orange, new Vector2Int(0, 3), new Vector2Int(4, 3), "RRRR"),
            new DotPair(yellow, new Vector2Int(0, 2), new Vector2Int(4, 2), "RRRR"),
            new DotPair(green,  new Vector2Int(0, 1), new Vector2Int(4, 1), "RRRR"),
            new DotPair(blue,   new Vector2Int(0, 0), new Vector2Int(4, 0), "RRRR")
        });

        levels.Add(new List<DotPair> {
            new DotPair(yellow, new Vector2Int(0, 4), new Vector2Int(4, 1), "RRRRDDD"),
            new DotPair(blue,   new Vector2Int(0, 1), new Vector2Int(4, 0), "UURRRDDDR"),
            new DotPair(green,  new Vector2Int(1, 1), new Vector2Int(2, 2), "UR"),
            new DotPair(red,    new Vector2Int(0, 0), new Vector2Int(2, 1), "RRU")
        });

        levels.Add(new List<DotPair> {
            new DotPair(red,    new Vector2Int(0, 4), new Vector2Int(3, 3), "RRRD"),
            new DotPair(blue,   new Vector2Int(4, 4), new Vector2Int(4, 0), "DDDD"),
            new DotPair(green,  new Vector2Int(0, 3), new Vector2Int(3, 2), "RRDR"),
            new DotPair(yellow, new Vector2Int(1, 2), new Vector2Int(3, 1), "LDDRURDRU")
        });

        levels.Add(new List<DotPair> {
            new DotPair(red,    new Vector2Int(0, 4), new Vector2Int(0, 0), "DDDD"),
            new DotPair(blue,   new Vector2Int(1, 4), new Vector2Int(4, 3), "RRRD"),
            new DotPair(green,  new Vector2Int(1, 3), new Vector2Int(4, 2), "RRDR"),
            new DotPair(orange, new Vector2Int(1, 2), new Vector2Int(1, 1), "RDL"),
            new DotPair(yellow, new Vector2Int(1, 0), new Vector2Int(4, 0), "RRURD")
        });

        levels.Add(new List<DotPair> {
            new DotPair(red,    new Vector2Int(0, 4), new Vector2Int(3, 2), "RRRDD"),
            new DotPair(blue,   new Vector2Int(4, 4), new Vector2Int(4, 0), "DDDD"),
            new DotPair(green,  new Vector2Int(0, 3), new Vector2Int(2, 1), "RRDD"),
            new DotPair(orange, new Vector2Int(0, 2), new Vector2Int(0, 0), "DD"),
            new DotPair(yellow, new Vector2Int(1, 2), new Vector2Int(3, 1), "DDRRU")
        });
    }

    void LoadLevel(int index)
    {
        foreach (var obj in spawnedObjects) Destroy(obj);
        spawnedObjects.Clear();
        paths.Clear();
        lineRenderers.Clear();
        isDragging = false;
        levelComplete = false;
        if (cursorHalo != null) cursorHalo.SetActive(false);
        HideWinUi();

        hintsLeft = 1;
        if (hintIcon != null) hintIcon.color = Color.white;

        currentLevel = Mathf.Clamp(index, 0, levels.Count - 1);
        moves = 0;
        bestMoves = levels[currentLevel].Count;

        gridColors = new Color[gridSize, gridSize];
        isEndpoint = new bool[gridSize, gridSize];
        tintRenderers = new SpriteRenderer[gridSize, gridSize];

        float totalSize = gridSize * cellSize;
        Vector3 center = Ref(RefW * 0.5f, RefGridCenterY);
        gridOrigin = center + new Vector3(-totalSize / 2f + cellSize / 2f, -totalSize / 2f + cellSize / 2f, 0f);

        SetTitle($"<color=#2BB32B>level {currentLevel + 1}</color> <size=50%><color=#C8C8C8>{gridSize}x{gridSize}</color></size>");

        for (int x = 0; x < gridSize; x++)
        {
            for (int y = 0; y < gridSize; y++)
            {
                GameObject cell = new GameObject($"Cell_{x}_{y}");
                cell.transform.position = GridToWorld(new Vector2Int(x, y));
                cell.transform.localScale = Vector3.one * cellSize;
                var sr = cell.AddComponent<SpriteRenderer>();
                sr.sprite = squareSprite;
                sr.sortingOrder = 0;
                spawnedObjects.Add(cell);

                GameObject tint = new GameObject($"Tint_{x}_{y}");
                tint.transform.position = GridToWorld(new Vector2Int(x, y));
                tint.transform.localScale = Vector3.one * (cellSize * 0.98f);
                var tsr = tint.AddComponent<SpriteRenderer>();
                tsr.sprite = solidSprite;
                tsr.sortingOrder = 1;
                tsr.color = Color.clear;
                tintRenderers[x, y] = tsr;
                spawnedObjects.Add(tint);
            }
        }

        foreach (var pair in levels[currentLevel])
        {
            SpawnDot(pair.start, pair.color);
            SpawnDot(pair.end, pair.color);
            gridColors[pair.start.x, pair.start.y] = pair.color;
            gridColors[pair.end.x, pair.end.y] = pair.color;
            isEndpoint[pair.start.x, pair.start.y] = true;
            isEndpoint[pair.end.x, pair.end.y] = true;

            paths[pair.color] = new List<Vector2Int>();

            GameObject lrObj = new GameObject("Pipe");
            var lr = lrObj.AddComponent<LineRenderer>();
            lr.positionCount = 0;
            lr.startWidth = cellSize * 0.34f;
            lr.endWidth = cellSize * 0.34f;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = pair.color;
            lr.endColor = pair.color;
            lr.numCapVertices = 12;
            lr.numCornerVertices = 12;
            lr.sortingOrder = 2;
            lineRenderers[pair.color] = lr;
            spawnedObjects.Add(lrObj);
        }

        UpdateStats();
    }

    void SpawnDot(Vector2Int pos, Color color)
    {
        GameObject dot = new GameObject("Dot");
        dot.transform.position = GridToWorld(pos);
        dot.transform.localScale = Vector3.one * (cellSize * 0.72f);
        var sr = dot.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = color;
        sr.sortingOrder = 3;
        spawnedObjects.Add(dot);
    }

    void Update()
    {
        if (mainCam == null) return;
        if (isFlipping) return;
        if (Mathf.Abs(mainCam.aspect - lastAspect) > 0.001f) ApplyCamera();

        Vector3 mouseWorld = mainCam.ScreenToWorldPoint(Input.mousePosition);
        mouseWorld.z = 0;

        if (Input.GetMouseButtonDown(0))
        {
            if (TryHudClick(mouseWorld)) return;

            if (levelComplete)
            {
                if (!DialogOpen) ShowDialog();
                return;
            }

            Vector2Int cell = WorldToGrid(mouseWorld);
            if (IsValidCell(cell))
            {
                Color c = gridColors[cell.x, cell.y];
                if (c.a > 0)
                {
                    activeColor = c;
                    isDragging = true;
                    SaveDragStart();

                    if (cursorHalo != null)
                    {
                        cursorHalo.SetActive(true);
                        cursorHalo.transform.position = mouseWorld;
                        cursorHaloRenderer.color = new Color(activeColor.r, activeColor.g, activeColor.b, 0.35f);
                    }

                    if (isEndpoint[cell.x, cell.y])
                    {
                        ClearPath(activeColor);
                        AddCellToPath(activeColor, cell);
                    }
                    else
                    {
                        int idx = paths[activeColor].IndexOf(cell);
                        if (idx >= 0) TruncatePath(activeColor, idx);
                    }
                    UpdateStats();
                }
            }
        }
        else if (Input.GetMouseButton(0) && isDragging)
        {
            if (cursorHalo != null)
                cursorHalo.transform.position = mouseWorld;

            Vector2Int cell = WorldToGrid(mouseWorld);
            if (IsValidCell(cell))
            {
                var path = paths[activeColor];
                if (path.Count > 0)
                {
                    Vector2Int last = path[path.Count - 1];
                    if (cell != last && IsAdjacent(last, cell))
                    {
                        if (path.Count >= 2 && cell == path[path.Count - 2])
                        {
                            RemoveLastFromPath(activeColor);
                        }
                        else if (!path.Contains(cell))
                        {
                            bool isEmpty = gridColors[cell.x, cell.y].a == 0;
                            bool isMatchingEnd = isEndpoint[cell.x, cell.y] && gridColors[cell.x, cell.y] == activeColor;
                            bool isOtherPath = !isEndpoint[cell.x, cell.y] && gridColors[cell.x, cell.y].a > 0 && gridColors[cell.x, cell.y] != activeColor;

                            if (isEmpty || isMatchingEnd)
                            {
                                if (path.Count >= 2 && isEndpoint[last.x, last.y]) return;
                                AddCellToPath(activeColor, cell);
                            }
                            else if (isOtherPath)
                            {
                                if (path.Count >= 2 && isEndpoint[last.x, last.y]) return;
                                Color other = gridColors[cell.x, cell.y];
                                int idx = paths[other].IndexOf(cell);
                                if (idx >= 0) TruncatePath(other, idx - 1);
                                AddCellToPath(activeColor, cell);
                            }
                        }
                        UpdateStats();
                    }
                }
            }
        }
        else if (Input.GetMouseButtonUp(0) && isDragging)
        {
            isDragging = false;
            if (cursorHalo != null) cursorHalo.SetActive(false);

            if (!SameAsDragStart()) moves++;

            UpdateStats();
            CheckWinCondition();
        }
    }

    void SaveDragStart()
    {
        dragStart.Clear();
        foreach (var kv in paths) dragStart[kv.Key] = new List<Vector2Int>(kv.Value);
    }

    bool SameAsDragStart()
    {
        foreach (var kv in dragStart)
        {
            var cur = paths[kv.Key];
            if (cur.Count != kv.Value.Count) return false;
            for (int i = 0; i < cur.Count; i++)
                if (cur[i] != kv.Value[i]) return false;
        }
        return true;
    }

    void UpdateStats()
    {
        int totalFlows = levels[currentLevel].Count;
        int completedFlows = 0;

        foreach (var pair in levels[currentLevel])
        {
            var path = paths[pair.color];
            if (path.Count >= 2)
            {
                bool connected = (path[0] == pair.start && path[path.Count - 1] == pair.end) ||
                                 (path[0] == pair.end && path[path.Count - 1] == pair.start);
                if (connected) completedFlows++;
            }
        }

        int segments = 0;
        foreach (var kv in paths) segments += Mathf.Max(0, kv.Value.Count - 1);
        int fullSegments = gridSize * gridSize - totalFlows;
        int pipePercent = Mathf.Clamp(Mathf.RoundToInt(100f * segments / fullSegments), 0, 100);

        if (flowsText != null) flowsText.text = $"flows: {completedFlows}/{totalFlows}";
        if (movesText != null) movesText.text = $"moves: {moves}";
        if (bestText != null) bestText.text = $"best: {bestMoves}";
        if (pipeText != null) pipeText.text = $"pipe: {pipePercent}%";

        RefreshTints();
    }

    void RefreshTints()
    {
        if (tintRenderers == null) return;
        for (int x = 0; x < gridSize; x++)
        {
            for (int y = 0; y < gridSize; y++)
            {
                Color c = gridColors[x, y];
                tintRenderers[x, y].color = c.a > 0f ? new Color(c.r, c.g, c.b, 0.22f) : Color.clear;
            }
        }
    }

    void ClearPath(Color c)
    {
        foreach (var p in paths[c])
        {
            if (!isEndpoint[p.x, p.y])
                gridColors[p.x, p.y] = Color.clear;
        }
        paths[c].Clear();
        UpdateLine(c);
    }

    void TruncatePath(Color c, int keepUpToIndex)
    {
        for (int i = paths[c].Count - 1; i > keepUpToIndex; i--)
        {
            Vector2Int p = paths[c][i];
            if (!isEndpoint[p.x, p.y])
                gridColors[p.x, p.y] = Color.clear;
            paths[c].RemoveAt(i);
        }
        UpdateLine(c);
    }

    void AddCellToPath(Color c, Vector2Int cell)
    {
        paths[c].Add(cell);
        gridColors[cell.x, cell.y] = c;
        UpdateLine(c);
    }

    void RemoveLastFromPath(Color c)
    {
        Vector2Int last = paths[c][paths[c].Count - 1];
        if (!isEndpoint[last.x, last.y])
            gridColors[last.x, last.y] = Color.clear;
        paths[c].RemoveAt(paths[c].Count - 1);
        UpdateLine(c);
    }

    void UpdateLine(Color c)
    {
        var lr = lineRenderers[c];
        var path = paths[c];
        lr.positionCount = path.Count;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 pos = GridToWorld(path[i]);
            pos.z = -0.1f;
            lr.SetPosition(i, pos);
        }
    }

    void ClearBoard()
    {
        if (levelComplete || isFlipping || isDragging) return;

        foreach (var pair in levels[currentLevel])
            ClearPath(pair.color);

        moves = 0;
        UpdateStats();
    }

    void ShowHint()
    {
        if (levelComplete || isFlipping || isDragging || hintsLeft <= 0) return;

        foreach (var pair in levels[currentLevel])
        {
            var path = paths[pair.color];
            bool connected = path.Count >= 2 &&
                ((path[0] == pair.start && path[path.Count - 1] == pair.end) ||
                 (path[0] == pair.end && path[path.Count - 1] == pair.start));
            if (connected) continue;

            DrawSolution(pair);
            moves++;
            hintsLeft--;
            if (hintsLeft <= 0) hintIcon.color = new Color(1f, 1f, 1f, 0.3f);
            break;
        }

        UpdateStats();
        CheckWinCondition();
    }

    void DrawSolution(DotPair pair)
    {
        Color c = pair.color;
        ClearPath(c);

        Vector2Int cell = pair.start;
        AddCellToPath(c, cell);

        foreach (char d in pair.solution)
        {
            if (d == 'U') cell.y++;
            else if (d == 'D') cell.y--;
            else if (d == 'L') cell.x--;
            else if (d == 'R') cell.x++;

            bool otherPath = !isEndpoint[cell.x, cell.y] && gridColors[cell.x, cell.y].a > 0 && gridColors[cell.x, cell.y] != c;
            if (otherPath)
            {
                Color other = gridColors[cell.x, cell.y];
                int idx = paths[other].IndexOf(cell);
                TruncatePath(other, idx - 1);
            }
            AddCellToPath(c, cell);
        }
    }

    void CheckWinCondition()
    {
        foreach (var pair in levels[currentLevel])
        {
            var path = paths[pair.color];
            if (path.Count < 2) return;
            bool connected = (path[0] == pair.start && path[path.Count - 1] == pair.end) ||
                             (path[0] == pair.end && path[path.Count - 1] == pair.start);
            if (!connected) return;
        }

        for (int x = 0; x < gridSize; x++)
            for (int y = 0; y < gridSize; y++)
                if (gridColors[x, y].a == 0) return;

        levelComplete = true;
        SetTitle($"<color=#2BB32B>level {currentLevel + 1} complete!</color>");

        winRoutine = StartCoroutine(WinSequence());
    }

    bool DialogOpen { get { return dialogRoot != null && dialogRoot.activeSelf; } }

    GameObject MakeRect(string name, Transform parent, float cx, float cy, float w, float h, Color color, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = Ref(cx, cy);
        go.transform.localScale = new Vector3(w * u, h * u, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = solidSprite;
        sr.color = color;
        sr.sortingOrder = order;
        return go;
    }

    TextMeshPro Label(string name, Transform parent, float cx, float cy, float px, string text)
    {
        var t = CreateWorldText(name, Ref(cx, cy), TextAlignmentOptions.Midline, px, 0.5f);
        t.transform.SetParent(parent, true);
        t.text = text;
        t.color = Color.white;
        t.sortingOrder = 40;
        return t;
    }

    void CreateWinUi()
    {
        starOverlay = new GameObject("WinStar");
        var ssr = starOverlay.AddComponent<SpriteRenderer>();
        ssr.sprite = MakeIcon(256, StarIcon);
        ssr.color = new Color(1f, 1f, 1f, 0.35f);
        ssr.sortingOrder = 8;
        starOverlay.transform.position = Ref(RefW * 0.5f, RefGridCenterY);
        starOverlay.SetActive(false);

        dialogRoot = new GameObject("WinDialog");
        Transform t = dialogRoot.transform;
        float cx = RefW * 0.5f;
        float cy = RefGridCenterY;
        const float W = 270f;
        const float H = 180f;
        float top = cy - H * 0.5f;
        Color edge = new Color(0.62f, 0.72f, 0.62f);

        MakeRect("Border", t, cx, cy, W, H, edge, 30);
        MakeRect("Fill", t, cx, cy, W - 3f, H - 3f, Color.black, 31);
        MakeRect("TitleBar", t, cx, top + 17f, W - 3f, 30f, new Color(0.08f, 0.36f, 0.08f), 32);
        dialogTitleText = Label("DialogTitle", t, cx, top + 17f, 17f, "Perfect!");

        GameObject x = AddHudSprite("Close", MakeIcon(64, XIcon), Ref(cx + W * 0.5f - 20f, top + 17f), 20f, 41);
        x.transform.SetParent(t, true);
        AddHudRectButton(Ref(cx + W * 0.5f - 20f, top + 17f), new Vector2(16f, 16f), CloseDialog, () => DialogOpen);

        dialogBodyText = Label("DialogBody", t, cx, top + 78f, 14f, "");

        float by1 = top + 138f;
        MakeRect("NextBorder", t, cx, by1, 232f, 38f, Color.white, 33);
        MakeRect("NextFill", t, cx, by1, 228f, 34f, Color.black, 34);
        dialogNextLabel = Label("NextLabel", t, cx, by1, 17f, "next level");
        AddHudRectButton(Ref(cx, by1), new Vector2(116f, 19f), OnNextLevelPressed, () => DialogOpen);

        dialogRoot.SetActive(false);
    }

    IEnumerator WinSequence()
    {
        starOverlay.SetActive(true);
        float target = cellSize * gridSize * 1.05f;
        float dur = 0.5f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            float eased = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
            starOverlay.transform.localScale = Vector3.one * (eased * target);
            starOverlay.transform.rotation = Quaternion.Euler(0f, 0f, (1f - k) * 72f);
            yield return null;
        }
        starOverlay.transform.localScale = Vector3.one * target;
        starOverlay.transform.rotation = Quaternion.identity;

        yield return new WaitForSeconds(0.8f);
        ShowDialog();
    }

    void ShowDialog()
    {
        bool perfect = moves <= bestMoves;
        dialogTitleText.text = perfect ? "Perfect!" : "Level complete!";
        dialogBodyText.text = $"You completed the level\nin {moves} {(moves == 1 ? "move" : "moves")}.";
        dialogNextLabel.text = currentLevel < levels.Count - 1 ? "next level" : "play again";
        dialogRoot.SetActive(true);
    }

    void CloseDialog()
    {
        dialogRoot.SetActive(false);
        starOverlay.SetActive(false);
    }

    void OnNextLevelPressed()
    {
        int next = currentLevel < levels.Count - 1 ? currentLevel + 1 : 0;
        StartCoroutine(FlipToLevel(next));
    }

    void HideWinUi()
    {
        if (winRoutine != null) StopCoroutine(winRoutine);
        if (starOverlay != null) starOverlay.SetActive(false);
        if (dialogRoot != null) dialogRoot.SetActive(false);
    }

    IEnumerator FlipToLevel(int index)
    {
        isFlipping = true;
        HideWinUi();

        mainCam.orthographic = false;
        mainCam.fieldOfView = 2f * Mathf.Atan(camSize / 10f) * Mathf.Rad2Deg;

        float dur = 0.3f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            SetOrbit(90f * k * k);
            yield return null;
        }
        SetOrbit(90f);

        LoadLevel(index);

        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            SetOrbit(-90f * (1f - k) * (1f - k));
            yield return null;
        }
        SetOrbit(0f);

        mainCam.orthographic = true;
        ApplyCamera();
        isFlipping = false;
    }

    void SetOrbit(float deg)
    {
        Quaternion q = Quaternion.Euler(0f, deg, 0f);
        mainCam.transform.position = q * new Vector3(0f, 0f, -10f);
        mainCam.transform.rotation = q;
    }

    public void GoBack()
    {
        if (currentLevel > 0)
            LoadLevel(currentLevel - 1);
    }

    bool IsValidCell(Vector2Int c) => c.x >= 0 && c.x < gridSize && c.y >= 0 && c.y < gridSize;
    bool IsAdjacent(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) == 1;

    Vector3 GridToWorld(Vector2Int g)
    {
        return gridOrigin + new Vector3(g.x * cellSize, g.y * cellSize, 0);
    }

    Vector2Int WorldToGrid(Vector3 w)
    {
        Vector3 local = w - gridOrigin;
        int x = Mathf.RoundToInt(local.x / cellSize);
        int y = Mathf.RoundToInt(local.y / cellSize);
        return new Vector2Int(x, y);
    }
}