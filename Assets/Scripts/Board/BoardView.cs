using UnityEngine;

namespace WaterBlocks.Board
{
    /// <summary>
    /// Scene-facing MonoBehaviour that configures a BoardGrid in the Inspector,
    /// renders Scene View Gizmos, and builds clean 2D Board visuals (rounded frame + inset cells).
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [Header("Grid Configuration")]
        [SerializeField, Min(1)] private int width = 5;
        [SerializeField, Min(1)] private int height = 8;
        [SerializeField, Min(0.01f)] private float cellSize = 1f;
        [SerializeField] private bool useTransformPositionAsOrigin = true;
        [SerializeField] private Vector2 customWorldOrigin = Vector2.zero;

        [Header("Board Visuals")]
        [SerializeField] private bool renderBoardVisuals = true;
        [SerializeField] private Sprite boardFrameSprite;
        [SerializeField] private Sprite boardCellSprite;
        [SerializeField, Min(0f)] private float framePadding = 0.35f;
        [SerializeField, Range(0.5f, 1f)] private float cellVisualScale = 0.92f;
        [SerializeField] private Color frameTint = Color.white;
        [SerializeField] private Color cellTint = new Color(0.95f, 0.97f, 1f, 1f);

        [Header("Portrait Auto-Center & Camera Fit")]
        [SerializeField] private bool autoCenterBoard = false;
        [SerializeField] private Vector2 boardCenterOffset = new Vector2(0f, -0.35f);
        [SerializeField] private bool autoFitCamera = false;
        [SerializeField, Min(0f)] private float horizontalMarginCells = 1.2f;
        [SerializeField, Min(0f)] private float verticalMarginCells = 3.2f;

        [Header("Gizmos")]
        [SerializeField] private bool showGizmos = true;
        [SerializeField] private Color gridLineColor = new Color(0.2f, 0.8f, 1f, 0.7f);
        [SerializeField] private Color originCellColor = new Color(1f, 0.85f, 0.2f, 0.35f);

        private static Texture2D _fallbackTexture;
        private static Sprite _fallbackSprite;

        private BoardGrid _grid;
        private GridOccupancy _occupancy;
        private Transform _visualsContainer;
        private int _renderedCellCount;
        private bool _hasFrameVisual;

        public BoardGrid Grid
        {
            get
            {
                EnsureInitialized();
                return _grid;
            }
        }

        public GridOccupancy Occupancy
        {
            get
            {
                EnsureInitialized();
                return _occupancy;
            }
        }

        public int RenderedCellCount => _renderedCellCount;
        public bool HasFrameVisual => _hasFrameVisual;

        private void Awake()
        {
            InitializeGrid();
        }

        /// <summary>
        /// Configures board dimensions and rebuilds the logical BoardGrid, GridOccupancy, and visuals.
        /// </summary>
        public void Configure(int newWidth, int newHeight, float newCellSize)
        {
            width = Mathf.Max(1, newWidth);
            height = Mathf.Max(1, newHeight);
            cellSize = Mathf.Max(0.01f, newCellSize);
            InitializeGrid();
        }

        /// <summary>
        /// Configures board visual sprites and responsive portrait layout options.
        /// </summary>
        public void ConfigureVisuals(Sprite frameSprite, Sprite cellSprite, bool centerBoard, bool fitCamera)
        {
            boardFrameSprite = frameSprite;
            boardCellSprite = cellSprite;
            autoCenterBoard = centerBoard;
            autoFitCamera = fitCamera;
            InitializeGrid();
        }

        /// <summary>
        /// Rebuilds the logical BoardGrid and GridOccupancy from Inspector settings and refreshes visuals.
        /// </summary>
        public void InitializeGrid()
        {
            Vector2 origin = ResolveWorldOrigin();
            _grid = new BoardGrid(width, height, cellSize, origin);
            _occupancy = new GridOccupancy(_grid);

            if (renderBoardVisuals)
            {
                RebuildBoardVisuals();
            }

            if (autoFitCamera && Application.isPlaying)
            {
                FitMainCameraToBoard();
            }
        }

        public void RebuildBoardVisuals()
        {
            EnsureInitializedNoRebuild();

            if (_visualsContainer == null)
            {
                Transform existing = transform.Find("BoardVisuals");
                if (existing != null)
                {
                    _visualsContainer = existing;
                }
                else
                {
                    var containerGo = new GameObject("BoardVisuals");
                    containerGo.transform.SetParent(transform, false);
                    _visualsContainer = containerGo.transform;
                }
            }

            for (int i = _visualsContainer.childCount - 1; i >= 0; i--)
            {
                DestroySafe(_visualsContainer.GetChild(i).gameObject);
            }

            _renderedCellCount = 0;
            _hasFrameVisual = false;

            Vector3 centerWorld = GetBoardCenterWorld();
            float boardWorldWidth = width * cellSize;
            float boardWorldHeight = height * cellSize;

            // Outer frame
            var frameGo = new GameObject("BoardFrame");
            frameGo.transform.SetParent(_visualsContainer, true);
            frameGo.transform.position = centerWorld;
            var frameSr = frameGo.AddComponent<SpriteRenderer>();
            frameSr.sortingOrder = -10;
            if (boardFrameSprite != null)
            {
                frameSr.sprite = boardFrameSprite;
                frameSr.color = frameTint;
                if (boardFrameSprite.border != Vector4.zero)
                {
                    frameSr.drawMode = SpriteDrawMode.Sliced;
                    frameSr.size = new Vector2(boardWorldWidth + framePadding * 2f, boardWorldHeight + framePadding * 2f);
                }
                else
                {
                    frameGo.transform.localScale = new Vector3(boardWorldWidth + framePadding * 2f, boardWorldHeight + framePadding * 2f, 1f);
                }
            }
            else
            {
                frameSr.sprite = GetOrCreateFallbackSprite();
                frameSr.color = new Color(0.16f, 0.23f, 0.42f, 1f);
                frameGo.transform.localScale = new Vector3(boardWorldWidth + framePadding * 2f, boardWorldHeight + framePadding * 2f, 1f);
            }
            _hasFrameVisual = true;

            // Inset Grid cells
            Sprite cellSpriteToUse = boardCellSprite != null ? boardCellSprite : GetOrCreateFallbackSprite();
            Color resolvedCellColor = boardCellSprite != null ? cellTint : new Color(0.10f, 0.15f, 0.30f, 1f);
            float cellVisualSize = cellSize * cellVisualScale;

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    var cellGo = new GameObject($"BoardCell_{x}_{y}");
                    cellGo.transform.SetParent(_visualsContainer, true);
                    cellGo.transform.position = _grid.GridToWorld(new Vector2Int(x, y));
                    cellGo.transform.localScale = new Vector3(cellVisualSize, cellVisualSize, 1f);

                    var sr = cellGo.AddComponent<SpriteRenderer>();
                    sr.sprite = cellSpriteToUse;
                    sr.color = resolvedCellColor;
                    sr.sortingOrder = -5;
                    _renderedCellCount++;
                }
            }
        }

        private void EnsureInitialized()
        {
            if (_grid == null || _occupancy == null)
            {
                InitializeGrid();
            }
        }

        private void EnsureInitializedNoRebuild()
        {
            if (_grid == null || _occupancy == null)
            {
                Vector2 origin = ResolveWorldOrigin();
                _grid = new BoardGrid(width, height, cellSize, origin);
                _occupancy = new GridOccupancy(_grid);
            }
        }

        private Vector2 ResolveWorldOrigin()
        {
            if (autoCenterBoard)
            {
                float halfW = (width - 1) * cellSize * 0.5f;
                float halfH = (height - 1) * cellSize * 0.5f;
                return boardCenterOffset - new Vector2(halfW, halfH);
            }

            if (useTransformPositionAsOrigin)
            {
                Vector3 pos = transform.position;
                return new Vector2(pos.x, pos.y);
            }

            return customWorldOrigin;
        }

        private Vector3 GetBoardCenterWorld()
        {
            Vector3 minCenter = _grid.GridToWorld(Vector2Int.zero);
            Vector3 maxCenter = _grid.GridToWorld(new Vector2Int(width - 1, height - 1));
            return (minCenter + maxCenter) * 0.5f;
        }

        private void FitMainCameraToBoard()
        {
            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic)
            {
                return;
            }

            float totalW = (width + horizontalMarginCells) * cellSize;
            float totalH = (height + verticalMarginCells) * cellSize;
            float aspect = cam.aspect > 0.01f ? cam.aspect : (1080f / 1920f);

            float reqHalfH = totalH * 0.5f;
            float reqHalfW = (totalW * 0.5f) / aspect;
            cam.orthographicSize = Mathf.Max(5f, reqHalfH, reqHalfW);

            Vector3 boardCenter = GetBoardCenterWorld();
            Vector3 camPos = cam.transform.position;
            cam.transform.position = new Vector3(boardCenter.x, boardCenter.y - boardCenterOffset.y, camPos.z);
        }

        private void OnValidate()
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            cellSize = Mathf.Max(0.01f, cellSize);
        }

        private void OnDrawGizmos()
        {
            if (!showGizmos)
            {
                return;
            }

            Vector2 origin = ResolveWorldOrigin();
            var previewGrid = new BoardGrid(width, height, cellSize, origin);

            Gizmos.color = originCellColor;
            Gizmos.DrawCube(previewGrid.GridToWorld(Vector2Int.zero), new Vector3(cellSize, cellSize, 0.01f));

            Gizmos.color = gridLineColor;
            float halfCell = cellSize * 0.5f;
            float minX = origin.x - halfCell;
            float minY = origin.y - halfCell;
            float maxX = minX + width * cellSize;
            float maxY = minY + height * cellSize;

            for (int x = 0; x <= width; x++)
            {
                float worldX = minX + x * cellSize;
                Gizmos.DrawLine(new Vector3(worldX, minY, 0f), new Vector3(worldX, maxY, 0f));
            }

            for (int y = 0; y <= height; y++)
            {
                float worldY = minY + y * cellSize;
                Gizmos.DrawLine(new Vector3(minX, worldY, 0f), new Vector3(maxX, worldY, 0f));
            }
        }

        private static Sprite GetOrCreateFallbackSprite()
        {
            if (_fallbackSprite != null)
            {
                return _fallbackSprite;
            }

            _fallbackTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                name = "WaterBlocks_BoardPlaceholderTexture",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            _fallbackTexture.SetPixel(0, 0, Color.white);
            _fallbackTexture.Apply(false, true);

            _fallbackSprite = Sprite.Create(
                _fallbackTexture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f);
            _fallbackSprite.name = "WaterBlocks_BoardPlaceholderSprite";
            _fallbackSprite.hideFlags = HideFlags.HideAndDontSave;

            return _fallbackSprite;
        }

        private static void DestroySafe(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(go);
            }
            else
            {
                DestroyImmediate(go);
            }
        }
    }
}
