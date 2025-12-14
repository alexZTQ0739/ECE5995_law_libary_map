using UnityEngine;
using System.Collections.Generic;

public class GridMapRenderer : MonoBehaviour
{
    public TextAsset csvFile;

    public Color freeColor = Color.white;
    public Color wallColor = Color.black;

    public bool flipY = true;

    public int targetX = -1;
    public int targetY = -1;

    public int target2X = -1;
    public int target2Y = -1;

    private int[,] grid;
    private int width;
    private int height;
    private Texture2D tex;
    private SpriteRenderer sr;

    // pathMask[x, y] = true means this cell is on the blue path
    private bool[,] pathMask;

    // ===== 新增：给外面看的宽高属性 =====
    public int Width => width;
    public int Height => height;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = gameObject.AddComponent<SpriteRenderer>();
    }

    void Start()
    {
        if (csvFile == null)
        {
            Debug.LogError("csvFile not assigned.");
            return;
        }

        string[] lines = csvFile.text.Split('\n');
        if (lines.Length > 0 && string.IsNullOrWhiteSpace(lines[lines.Length - 1]))
        {
            System.Array.Resize(ref lines, lines.Length - 1);
        }

        height = lines.Length;
        string[] firstRow = lines[0].Trim().Split(',');
        width = firstRow.Length;

        grid = new int[width, height];

        for (int y = 0; y < height; y++)
        {
            string[] cells = lines[y].Trim().Split(',');
            for (int x = 0; x < width; x++)
            {
                int value = 0;
                if (x < cells.Length)
                    int.TryParse(cells[x], out value);
                grid[x, y] = value;
            }
        }

        tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;

        pathMask = new bool[width, height];

        RedrawTexture();

        Sprite sprite = Sprite.Create(
            tex,
            new Rect(0, 0, width, height),
            new Vector2(0.5f, 0.5f),
            25f
        );

        sr.sprite = sprite;
    }

    public bool IsWall(int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height)
            return true;
        return grid[x, y] == 0;
    }

    // Set both targets and compute the shortest path between them.
    // Returns true if a path exists, false otherwise.
    public bool SetTargets(int x1, int y1, int x2, int y2)
    {
        targetX = x1;
        targetY = y1;
        target2X = x2;
        target2Y = y2;

        bool hasPath = ComputeShortestPath();
        RedrawTexture();
        return hasPath;
    }

    // ===== 新增：世界坐标 → 网格坐标 =====
    // 传入一个世界坐标，返回它对应的格子索引 (gridX, gridY)
    // return true 表示点在地图之内；false 表示在地图外（没点到）
    public bool WorldToGrid(Vector3 worldPos, out int gridX, out int gridY)
    {
        gridX = -1;
        gridY = -1;

        if (sr == null || sr.sprite == null || grid == null)
            return false;

        // 世界坐标转成本地坐标
        Vector3 localPos = transform.InverseTransformPoint(worldPos);

        // sprite 的本地包围盒
        Bounds b = sr.sprite.bounds;

        // 不在包围盒内，说明点没点到这张地图
        if (localPos.x < b.min.x || localPos.x > b.max.x ||
            localPos.y < b.min.y || localPos.y > b.max.y)
        {
            return false;
        }

        // 映射到 0~1 的归一化坐标
        float nx = (localPos.x - b.min.x) / b.size.x; // 0..1
        float ny = (localPos.y - b.min.y) / b.size.y; // 0..1

        // 转成整数格子索引
        int x = Mathf.FloorToInt(nx * width);
        int y = Mathf.FloorToInt(ny * height);

        x = Mathf.Clamp(x, 0, width - 1);
        y = Mathf.Clamp(y, 0, height - 1);

        // 如果你在画图时 flipY = true，需要这里把 y 翻转回来
        if (flipY)
        {
            y = height - 1 - y;
        }

        gridX = x;
        gridY = y;
        return true;
    }

    // BFS shortest path on 4-connected grid, avoiding walls (0).
    private bool ComputeShortestPath()
    {
        if (grid == null)
            return false;

        if (targetX < 0 || targetY < 0 || target2X < 0 || target2Y < 0)
        {
            pathMask = new bool[width, height];
            return false;
        }

        if (IsWall(targetX, targetY) || IsWall(target2X, target2Y))
        {
            pathMask = new bool[width, height];
            return false;
        }

        bool[,] visited = new bool[width, height];
        int[,] prevX = new int[width, height];
        int[,] prevY = new int[width, height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                prevX[x, y] = -1;
                prevY[x, y] = -1;
            }
        }

        Queue<Vector2Int> q = new Queue<Vector2Int>();
        q.Enqueue(new Vector2Int(targetX, targetY));
        visited[targetX, targetY] = true;

        int[] dx = { 1, -1, 0, 0 };
        int[] dy = { 0, 0, 1, -1 };

        bool reached = false;

        while (q.Count > 0)
        {
            Vector2Int cur = q.Dequeue();
            if (cur.x == target2X && cur.y == target2Y)
            {
                reached = true;
                break;
            }

            for (int dir = 0; dir < 4; dir++)
            {
                int nx = cur.x + dx[dir];
                int ny = cur.y + dy[dir];

                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    continue;
                if (visited[nx, ny])
                    continue;
                if (grid[nx, ny] == 0)
                    continue;

                visited[nx, ny] = true;
                prevX[nx, ny] = cur.x;
                prevY[nx, ny] = cur.y;
                q.Enqueue(new Vector2Int(nx, ny));
            }
        }

        pathMask = new bool[width, height];

        if (!reached)
        {
            return false;
        }

        int cx = target2X;
        int cy = target2Y;

        while (!(cx == targetX && cy == targetY))
        {
            if (!((cx == targetX && cy == targetY) || (cx == target2X && cy == target2Y)))
            {
                pathMask[cx, cy] = true;
            }

            int pcx = prevX[cx, cy];
            int pcy = prevY[cx, cy];

            if (pcx == -1 && pcy == -1)
                break;

            cx = pcx;
            cy = pcy;
        }

        return true;
    }

    private void RedrawTexture()
    {
        if (tex == null || grid == null) return;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int value = grid[x, y];
                Color c = (value == 1) ? freeColor : wallColor;

                if (pathMask != null && pathMask[x, y])
                    c = Color.blue;

                if (x == targetX && y == targetY)
                    c = Color.red;
                else if (x == target2X && y == target2Y)
                    c = Color.green;

                int texY = flipY ? (height - 1 - y) : y;
                tex.SetPixel(x, texY, c);
            }
        }

        tex.Apply();
    }
}
