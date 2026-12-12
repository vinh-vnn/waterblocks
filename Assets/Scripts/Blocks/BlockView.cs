using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
using WaterBlocks.Board;

namespace WaterBlocks.Blocks
{
    /// <summary>
    /// Visual representation of a multi-cell block with glossy container sprites,
    /// seamless multi-cell bridges, SortingGroup isolation, Level 5 movement arrows,
    /// selection highlight, invalid-move shake, and coroutine-driven movement.
    /// </summary>
    public sealed class BlockView : MonoBehaviour
    {
        [Header("Container Art")]
        [FormerlySerializedAs("cellSprite")]
        [SerializeField] private Sprite storageCellSprite;
        [SerializeField] private Sprite receiverCellSprite;
        [SerializeField] private Sprite selectionOutlineSprite;
        [SerializeField] private Sprite waterFillSprite;
        [SerializeField, Range(0.1f, 1f)] private float cellVisualScale = 0.96f;
        [SerializeField, Range(0.02f, 0.25f)] private float selectionOutlineThickness = 0.10f;
        [SerializeField] private int sortingOrder = 1;
        [SerializeField] private bool renderShadows = true;
        [SerializeField] private Color shadowColor = new Color(0.03f, 0.05f, 0.14f, 0.45f);
        [SerializeField] private Vector2 shadowOffset = new Vector2(0.04f, -0.06f);

        [Header("Movement Indicators (Level 5)")]
        [SerializeField] private Sprite horizontalArrowSprite;
        [SerializeField] private Sprite verticalArrowSprite;
        [SerializeField, Range(0.2f, 1f)] private float arrowScale = 0.58f;

        [Header("Animation & Feedback")]
        [SerializeField, Min(0.01f)] private float moveDuration = 0.08f;
        [SerializeField] private float selectedScale = 1.04f;
        [SerializeField] private Color selectionTintMultiplier = new Color(1.18f, 1.18f, 1.18f, 1f);

        private readonly List<SpriteRenderer> _cellRenderers = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _bridgeRenderers = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _interiorRenderers = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _shadowRenderers = new List<SpriteRenderer>();

        private static Texture2D _fallbackTexture;
        private static Sprite _fallbackSprite;
        private static Sprite _fallbackHorizArrow;
        private static Sprite _fallbackVertArrow;

        private Transform _visualRoot;
        private GameObject _selectionOutlineRoot;
        private SortingGroup _sortingGroup;
        private SpriteRenderer _arrowRenderer;
        private WaterView _cachedWaterView;
        private float _cellSize = 1f;
        private Coroutine _moveCoroutine;
        private Coroutine _feedbackCoroutine;
        private Vector3 _removalStartScale = Vector3.one;

        public BlockController Controller { get; private set; }
        public WaterView WaterView => _cachedWaterView;
        public bool IsAnimating { get; private set; }
        public bool IsRemoving { get; private set; }
        public bool IsSelected { get; private set; }
        public bool IsSelectionOutlineVisible => _selectionOutlineRoot != null && _selectionOutlineRoot.activeSelf;
        public bool IsArrowIndicatorVisible => _arrowRenderer != null && _arrowRenderer.enabled;
        public MovementAxis DisplayedArrowAxis { get; private set; } = MovementAxis.Both;
        public IReadOnlyList<SpriteRenderer> CellRenderers => _cellRenderers;

        /// <summary>
        /// Initializes or rebuilds the visual cells, water mask, and axis arrows for the BlockController.
        /// </summary>
        public void Initialize(BlockController controller, BoardGrid grid, Sprite overrideSprite = null)
        {
            Controller = controller;
            StopMoveCoroutine();
            IsAnimating = false;
            IsRemoving = false;
            IsSelected = false;

            if (overrideSprite != null)
            {
                storageCellSprite = overrideSprite;
            }

            if (controller == null || grid == null)
            {
                return;
            }

            _cellSize = grid.CellSize;
            EnsureVisualHierarchy();
            SyncPosition(grid);
            RebuildCellRenderers(controller, grid);
            ConfigureWaterView(controller, grid);
            UpdateMovementArrow(controller, grid);
            ApplySelectionVisuals(false);
        }

        /// <summary>
        /// Assigns art sprites programmatically (e.g. from Editor polish tool or tests).
        /// </summary>
        public void ConfigureArtSprites(
            Sprite storageSprite,
            Sprite receiverSprite,
            Sprite waterSprite,
            Sprite horizArrow,
            Sprite vertArrow,
            Sprite outlineSprite = null)
        {
            storageCellSprite = storageSprite;
            receiverCellSprite = receiverSprite;
            waterFillSprite = waterSprite;
            horizontalArrowSprite = horizArrow;
            verticalArrowSprite = vertArrow;
            if (outlineSprite != null)
            {
                selectionOutlineSprite = outlineSprite;
            }
        }

        /// <summary>
        /// Immediately syncs the root transform to the world position of the controller's logical GridOrigin.
        /// </summary>
        public void SyncPosition(BoardGrid grid)
        {
            if (Controller == null || grid == null)
            {
                return;
            }

            StopMoveCoroutine();
            IsAnimating = false;
            transform.position = grid.GridToWorld(Controller.GridOrigin);
        }

        /// <summary>
        /// Smoothly animates the BlockView to the world position of Controller.GridOrigin using a coroutine.
        /// </summary>
        public void MoveToGridPosition(BoardGrid grid, bool immediate = false)
        {
            if (Controller == null || grid == null)
            {
                return;
            }

            Vector3 target = grid.GridToWorld(Controller.GridOrigin);
            if (immediate || !Application.isPlaying || moveDuration <= 0f || !gameObject.activeInHierarchy)
            {
                StopMoveCoroutine();
                IsAnimating = false;
                transform.position = target;
                return;
            }

            StopMoveCoroutine();
            IsAnimating = true;
            _moveCoroutine = StartCoroutine(MoveToTargetCoroutine(target));
        }

        /// <summary>
        /// Applies subtle visual emphasis when selected without altering logical position or water data.
        /// </summary>
        public void SetSelected(bool selected)
        {
            if (IsRemoving && selected)
            {
                return;
            }

            IsSelected = selected;
            ApplySelectionVisuals(selected);
        }

        /// <summary>
        /// Plays a brief visual-only shake on the child VisualRoot when a move is blocked.
        /// </summary>
        public void PlayInvalidMoveFeedback()
        {
            if (!Application.isPlaying || !gameObject.activeInHierarchy)
            {
                return;
            }

            EnsureVisualHierarchy();
            if (_feedbackCoroutine != null)
            {
                StopCoroutine(_feedbackCoroutine);
            }

            _feedbackCoroutine = StartCoroutine(InvalidMoveShakeCoroutine());
        }

        /// <summary>
        /// Enters visual removal state, clears any active selection visuals, and caches the starting scale.
        /// </summary>
        public void BeginRemovalVisual()
        {
            EnsureVisualHierarchy();
            SetSelected(false);
            IsRemoving = true;

            if (_feedbackCoroutine != null)
            {
                StopCoroutine(_feedbackCoroutine);
                _feedbackCoroutine = null;
            }

            if (_visualRoot != null)
            {
                _visualRoot.localPosition = Vector3.zero;
                _removalStartScale = _visualRoot.localScale;
            }
            else
            {
                _removalStartScale = Vector3.one;
            }
        }

        /// <summary>
        /// Updates the scale-out (Storage) or pop-out (completed Receiver) removal visual at progress t in [0, 1].
        /// </summary>
        public void UpdateRemovalVisual(bool isCompletedReceiver, float normalizedProgress)
        {
            if (_visualRoot == null)
            {
                return;
            }

            float t = Mathf.Clamp01(normalizedProgress);
            float scaleFactor = isCompletedReceiver
                ? (t < 0.35f ? Mathf.Lerp(1f, 1.14f, t / 0.35f) : Mathf.Lerp(1.14f, 0f, (t - 0.35f) / 0.65f))
                : Mathf.Lerp(1f, 0f, t * t);

            _visualRoot.localScale = _removalStartScale * scaleFactor;
        }

        /// <summary>
        /// Plays a smooth scale-out (Storage) or pop-out (completed Receiver) visual animation.
        /// </summary>
        public IEnumerator PlayRemovalAnimation(bool isCompletedReceiver, float duration = 0.14f)
        {
            BeginRemovalVisual();
            if (!Application.isPlaying || duration <= 0f)
            {
                yield break;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                UpdateRemovalVisual(isCompletedReceiver, elapsed / duration);
                yield return null;
            }

            UpdateRemovalVisual(isCompletedReceiver, 1f);
        }

        /// <summary>
        /// Returns the world-space centroid across all occupied cells of this block.
        /// </summary>
        public Vector3 GetVisualCenterWorld()
        {
            if (Controller == null || Controller.CellOffsets == null || Controller.CellOffsets.Count == 0)
            {
                return transform.position;
            }

            Vector2 sum = Vector2.zero;
            IReadOnlyList<Vector2Int> offsets = Controller.CellOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                sum += new Vector2(offsets[i].x * _cellSize, offsets[i].y * _cellSize);
            }

            Vector2 localCentroid = sum / offsets.Count;
            return transform.position + new Vector3(localCentroid.x, localCentroid.y, 0f);
        }

        private IEnumerator MoveToTargetCoroutine(Vector3 target)
        {
            Vector3 startPos = transform.position;
            float elapsed = 0f;

            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / moveDuration);
                float eased = t * t * (3f - 2f * t);
                transform.position = Vector3.Lerp(startPos, target, eased);
                yield return null;
            }

            transform.position = target;
            IsAnimating = false;
            _moveCoroutine = null;
        }

        private void StopMoveCoroutine()
        {
            if (_moveCoroutine != null)
            {
                StopCoroutine(_moveCoroutine);
                _moveCoroutine = null;
            }
        }

        private void EnsureVisualHierarchy()
        {
            if (_sortingGroup == null)
            {
                _sortingGroup = GetComponent<SortingGroup>();
                if (_sortingGroup == null)
                {
                    _sortingGroup = gameObject.AddComponent<SortingGroup>();
                }
            }

            if (_visualRoot == null)
            {
                Transform existing = transform.Find("VisualRoot");
                if (existing != null)
                {
                    _visualRoot = existing;
                }
                else
                {
                    var rootGo = new GameObject("VisualRoot");
                    rootGo.transform.SetParent(transform, false);
                    _visualRoot = rootGo.transform;
                }
            }

            if (_cachedWaterView == null)
            {
                _cachedWaterView = GetComponentInChildren<WaterView>(true);
            }

            if (_cachedWaterView != null && _cachedWaterView.transform.parent != _visualRoot)
            {
                _cachedWaterView.transform.SetParent(_visualRoot, false);
            }
        }

        private void RebuildCellRenderers(BlockController controller, BoardGrid grid)
        {
            ClearCellRenderers();

            bool hasArtSprites = storageCellSprite != null || receiverCellSprite != null;
            Sprite spriteToUse;
            if (controller.TankType == WaterTankType.Receiver)
            {
                spriteToUse = receiverCellSprite != null
                    ? receiverCellSprite
                    : (storageCellSprite != null ? storageCellSprite : GetOrCreateFallbackSprite());
            }
            else
            {
                spriteToUse = storageCellSprite != null ? storageCellSprite : GetOrCreateFallbackSprite();
            }

            float cellSize = grid.CellSize;
            float visualSize = cellSize * cellVisualScale;
            bool shouldRenderShadow = renderShadows && hasArtSprites;

            var offsetSet = new HashSet<Vector2Int>();
            IReadOnlyList<Vector2Int> offsets = controller.CellOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                Vector2Int offset = offsets[i];
                offsetSet.Add(offset);
                Vector3 cellLocalPos = new Vector3(offset.x * cellSize, offset.y * cellSize, 0f);

                if (shouldRenderShadow)
                {
                    var shadowGo = new GameObject($"Shadow_{offset.x}_{offset.y}");
                    shadowGo.transform.SetParent(_visualRoot, false);
                    shadowGo.transform.localPosition = cellLocalPos + new Vector3(shadowOffset.x * cellSize, shadowOffset.y * cellSize, 0f);
                    shadowGo.transform.localScale = new Vector3(visualSize, visualSize, 1f);

                    var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
                    shadowSr.sprite = spriteToUse;
                    shadowSr.color = shadowColor;
                    shadowSr.sortingOrder = sortingOrder - 2;
                    _shadowRenderers.Add(shadowSr);
                }

                var cellGo = new GameObject($"Cell_{offset.x}_{offset.y}");
                cellGo.transform.SetParent(_visualRoot, false);
                cellGo.transform.localPosition = cellLocalPos;
                cellGo.transform.localScale = new Vector3(visualSize, visualSize, 1f);

                var sr = cellGo.AddComponent<SpriteRenderer>();
                sr.sprite = spriteToUse;
                sr.color = controller.BlockColor;
                sr.sortingOrder = sortingOrder;

                _cellRenderers.Add(sr);
            }

            // Unify multi-cell container outer wall with seamless bridges and filled 2x2 junctions
            if (hasArtSprites && offsetSet.Count > 1)
            {
                Sprite bridgeSprite = GetOrCreateFallbackSprite();
                float bridgeSpan = cellSize * 0.58f;
                float cornerSize = cellSize * 0.42f;

                foreach (Vector2Int offset in offsetSet)
                {
                    float cx = offset.x * cellSize;
                    float cy = offset.y * cellSize;

                    if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)))
                    {
                        CreatePartRenderer($"CellBridgeH_{offset.x}_{offset.y}",
                            new Vector3(cx + cellSize * 0.5f, cy, 0f),
                            new Vector3(bridgeSpan, visualSize, 1f),
                            bridgeSprite, controller.BlockColor, sortingOrder, _bridgeRenderers);
                    }

                    if (offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)))
                    {
                        CreatePartRenderer($"CellBridgeV_{offset.x}_{offset.y}",
                            new Vector3(cx, cy + cellSize * 0.5f, 0f),
                            new Vector3(visualSize, bridgeSpan, 1f),
                            bridgeSprite, controller.BlockColor, sortingOrder, _bridgeRenderers);
                    }

                    if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)) &&
                        offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)) &&
                        offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y + 1)))
                    {
                        CreatePartRenderer($"CellCorner_{offset.x}_{offset.y}",
                            new Vector3(cx + cellSize * 0.5f, cy + cellSize * 0.5f, 0f),
                            new Vector3(cornerSize, cornerSize, 1f),
                            bridgeSprite, controller.BlockColor, sortingOrder, _bridgeRenderers);
                    }
                }
            }

            // Layer 2: Unified recessed dark-glass interior cavity so water sits smoothly inside the vessel
            if (hasArtSprites)
            {
                float innerRatio = GetInnerRatio(controller.TankType);
                float innerSize = cellSize * innerRatio;
                Sprite innerCellSprite = storageCellSprite != null ? storageCellSprite : spriteToUse;
                Sprite innerBridgeSprite = GetOrCreateFallbackSprite();
                Color wellColor = controller.TankType == WaterTankType.Receiver
                    ? new Color(0.11f, 0.14f, 0.24f, 0.96f)
                    : Color.Lerp(new Color(0.15f, 0.19f, 0.32f, 0.96f), controller.BlockColor, 0.16f);
                int innerOrder = sortingOrder + 1;
                float innerBridgeSpan = cellSize - innerSize + cellSize * 0.38f;
                float innerCornerSize = cellSize - innerSize + cellSize * 0.18f;

                foreach (Vector2Int offset in offsetSet)
                {
                    float cx = offset.x * cellSize;
                    float cy = offset.y * cellSize;

                    CreatePartRenderer($"InnerCell_{offset.x}_{offset.y}",
                        new Vector3(cx, cy, 0f),
                        new Vector3(innerSize, innerSize, 1f),
                        innerCellSprite, wellColor, innerOrder, _interiorRenderers);

                    if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)))
                    {
                        CreatePartRenderer($"InnerBridgeH_{offset.x}_{offset.y}",
                            new Vector3(cx + cellSize * 0.5f, cy, 0f),
                            new Vector3(innerBridgeSpan, innerSize, 1f),
                            innerBridgeSprite, wellColor, innerOrder, _interiorRenderers);
                    }

                    if (offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)))
                    {
                        CreatePartRenderer($"InnerBridgeV_{offset.x}_{offset.y}",
                            new Vector3(cx, cy + cellSize * 0.5f, 0f),
                            new Vector3(innerSize, innerBridgeSpan, 1f),
                            innerBridgeSprite, wellColor, innerOrder, _interiorRenderers);
                    }

                    if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)) &&
                        offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)) &&
                        offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y + 1)))
                    {
                        CreatePartRenderer($"InnerCorner_{offset.x}_{offset.y}",
                            new Vector3(cx + cellSize * 0.5f, cy + cellSize * 0.5f, 0f),
                            new Vector3(innerCornerSize, innerCornerSize, 1f),
                            innerBridgeSprite, wellColor, innerOrder, _interiorRenderers);
                    }
                }
            }

            RebuildSelectionOutline(offsetSet, cellSize, visualSize);
        }

        private void RebuildSelectionOutline(HashSet<Vector2Int> offsetSet, float cellSize, float visualSize)
        {
            if (_selectionOutlineRoot != null)
            {
                DestroySafe(_selectionOutlineRoot);
                _selectionOutlineRoot = null;
            }

            _selectionOutlineRoot = new GameObject("SelectionOutline");
            _selectionOutlineRoot.transform.SetParent(_visualRoot, false);

            Sprite outlineSprite = selectionOutlineSprite != null
                ? selectionOutlineSprite
                : (storageCellSprite != null ? storageCellSprite : GetOrCreateFallbackSprite());
            float outlineSize = visualSize + cellSize * selectionOutlineThickness;
            int outlineOrder = sortingOrder - 1;

            foreach (Vector2Int offset in offsetSet)
            {
                float cx = offset.x * cellSize;
                float cy = offset.y * cellSize;

                CreateOutlineQuad($"Outline_{offset.x}_{offset.y}",
                    new Vector3(cx, cy, 0f),
                    new Vector3(outlineSize, outlineSize, 1f),
                    outlineSprite, outlineOrder);

                if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)))
                {
                    CreateOutlineQuad($"OutlineBridgeH_{offset.x}_{offset.y}",
                        new Vector3(cx + cellSize * 0.5f, cy, 0f),
                        new Vector3(cellSize, outlineSize, 1f),
                        GetOrCreateFallbackSprite(), outlineOrder);
                }

                if (offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)))
                {
                    CreateOutlineQuad($"OutlineBridgeV_{offset.x}_{offset.y}",
                        new Vector3(cx, cy + cellSize * 0.5f, 0f),
                        new Vector3(outlineSize, cellSize, 1f),
                        GetOrCreateFallbackSprite(), outlineOrder);
                }
            }

            _selectionOutlineRoot.SetActive(false);
        }

        private void CreateOutlineQuad(string partName, Vector3 localPos, Vector3 localScale, Sprite sprite, int order)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(_selectionOutlineRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.sortingOrder = order;
        }

        private static float GetInnerRatio(WaterTankType tankType)
        {
            return tankType == WaterTankType.Receiver ? 0.72f : 0.82f;
        }

        private void CreatePartRenderer(
            string partName,
            Vector3 localPos,
            Vector3 localScale,
            Sprite sprite,
            Color tint,
            int order,
            List<SpriteRenderer> targetList)
        {
            var partGo = new GameObject(partName);
            partGo.transform.SetParent(_visualRoot, false);
            partGo.transform.localPosition = localPos;
            partGo.transform.localScale = localScale;

            var sr = partGo.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingOrder = order;
            targetList.Add(sr);
        }

        private void ConfigureWaterView(BlockController controller, BoardGrid grid)
        {
            if (_cachedWaterView == null)
            {
                return;
            }

            float innerRatio = GetInnerRatio(controller.TankType);
            Sprite maskSprite = storageCellSprite != null ? storageCellSprite : receiverCellSprite;
            _cachedWaterView.ConfigureForShape(controller.CellOffsets, grid.CellSize, waterFillSprite, maskSprite, innerRatio);
            _cachedWaterView.UpdateVisual(controller.Water);
        }

        private void UpdateMovementArrow(BlockController controller, BoardGrid grid)
        {
            DisplayedArrowAxis = controller.AllowedMovementAxis;

            if (controller.AllowedMovementAxis != MovementAxis.Horizontal &&
                controller.AllowedMovementAxis != MovementAxis.Vertical)
            {
                if (_arrowRenderer != null)
                {
                    DestroySafe(_arrowRenderer.gameObject);
                    _arrowRenderer = null;
                }
                return;
            }

            if (_arrowRenderer == null)
            {
                Transform existing = _visualRoot.Find("ArrowIndicator");
                if (existing != null)
                {
                    _arrowRenderer = existing.GetComponent<SpriteRenderer>();
                }
                else
                {
                    var arrowGo = new GameObject("ArrowIndicator");
                    arrowGo.transform.SetParent(_visualRoot, false);
                    _arrowRenderer = arrowGo.AddComponent<SpriteRenderer>();
                }
            }

            _arrowRenderer.sortingOrder = Mathf.Max(5, sortingOrder + 4);

            Vector2 sum = Vector2.zero;
            IReadOnlyList<Vector2Int> offsets = controller.CellOffsets;
            for (int i = 0; i < offsets.Count; i++)
            {
                sum += new Vector2(offsets[i].x * grid.CellSize, offsets[i].y * grid.CellSize);
            }

            Vector2 localCentroid = offsets.Count > 0 ? sum / offsets.Count : Vector2.zero;
            _arrowRenderer.transform.localPosition = new Vector3(localCentroid.x, localCentroid.y, 0f);
            float arrowWorldSize = grid.CellSize * arrowScale;
            _arrowRenderer.transform.localScale = new Vector3(arrowWorldSize, arrowWorldSize, 1f);

            if (controller.AllowedMovementAxis == MovementAxis.Horizontal)
            {
                _arrowRenderer.sprite = horizontalArrowSprite != null ? horizontalArrowSprite : GetOrCreateFallbackArrow(true);
            }
            else
            {
                _arrowRenderer.sprite = verticalArrowSprite != null ? verticalArrowSprite : GetOrCreateFallbackArrow(false);
            }

            _arrowRenderer.color = Color.white;
            _arrowRenderer.enabled = true;
        }

        private void ApplySelectionVisuals(bool selected)
        {
            if (_sortingGroup != null)
            {
                _sortingGroup.sortingOrder = selected ? 20 : 10;
            }

            if (_selectionOutlineRoot != null)
            {
                _selectionOutlineRoot.SetActive(selected);
            }

            if (_visualRoot != null && !IsRemoving)
            {
                _visualRoot.localScale = selected ? Vector3.one * selectedScale : Vector3.one;
                if (!selected)
                {
                    _visualRoot.localPosition = Vector3.zero;
                }
            }

            if (Controller == null)
            {
                return;
            }

            Color targetColor = selected
                ? new Color(
                    Mathf.Min(1f, Controller.BlockColor.r * selectionTintMultiplier.r),
                    Mathf.Min(1f, Controller.BlockColor.g * selectionTintMultiplier.g),
                    Mathf.Min(1f, Controller.BlockColor.b * selectionTintMultiplier.b),
                    Controller.BlockColor.a)
                : Controller.BlockColor;

            for (int i = 0; i < _cellRenderers.Count; i++)
            {
                if (_cellRenderers[i] != null)
                {
                    _cellRenderers[i].color = targetColor;
                }
            }

            for (int i = 0; i < _bridgeRenderers.Count; i++)
            {
                if (_bridgeRenderers[i] != null)
                {
                    _bridgeRenderers[i].color = targetColor;
                }
            }
        }

        private IEnumerator InvalidMoveShakeCoroutine()
        {
            const float duration = 0.12f;
            float elapsed = 0f;
            float amplitude = _cellSize * 0.08f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float offset = Mathf.Sin(t * Mathf.PI * 4f) * amplitude * (1f - t);
                _visualRoot.localPosition = new Vector3(offset, 0f, 0f);
                yield return null;
            }

            _visualRoot.localPosition = Vector3.zero;
            _feedbackCoroutine = null;
        }

        private void ClearCellRenderers()
        {
            for (int i = 0; i < _cellRenderers.Count; i++)
            {
                if (_cellRenderers[i] != null)
                {
                    DestroySafe(_cellRenderers[i].gameObject);
                }
            }

            for (int i = 0; i < _bridgeRenderers.Count; i++)
            {
                if (_bridgeRenderers[i] != null)
                {
                    DestroySafe(_bridgeRenderers[i].gameObject);
                }
            }

            for (int i = 0; i < _interiorRenderers.Count; i++)
            {
                if (_interiorRenderers[i] != null)
                {
                    DestroySafe(_interiorRenderers[i].gameObject);
                }
            }

            for (int i = 0; i < _shadowRenderers.Count; i++)
            {
                if (_shadowRenderers[i] != null)
                {
                    DestroySafe(_shadowRenderers[i].gameObject);
                }
            }

            _cellRenderers.Clear();
            _bridgeRenderers.Clear();
            _interiorRenderers.Clear();
            _shadowRenderers.Clear();
        }

        private static Sprite GetOrCreateFallbackSprite()
        {
            if (_fallbackSprite != null)
            {
                return _fallbackSprite;
            }

            _fallbackTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                name = "WaterBlocks_WhitePlaceholderTexture",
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
            _fallbackSprite.name = "WaterBlocks_WhitePlaceholderSprite";
            _fallbackSprite.hideFlags = HideFlags.HideAndDontSave;

            return _fallbackSprite;
        }

        private static Sprite GetOrCreateFallbackArrow(bool horizontal)
        {
            if (horizontal && _fallbackHorizArrow != null) return _fallbackHorizArrow;
            if (!horizontal && _fallbackVertArrow != null) return _fallbackVertArrow;

            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    bool draw = horizontal
                        ? ((y >= 7 && y <= 8 && x >= 2 && x <= 13) || (x <= 4 && Mathf.Abs(y - 7.5f) <= x) || (x >= 11 && Mathf.Abs(y - 7.5f) <= (15 - x)))
                        : ((x >= 7 && x <= 8 && y >= 2 && y <= 13) || (y <= 4 && Mathf.Abs(x - 7.5f) <= y) || (y >= 11 && Mathf.Abs(x - 7.5f) <= (15 - y)));
                    tex.SetPixel(x, y, draw ? Color.white : clear);
                }
            }
            tex.Apply(false, true);

            var sprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            if (horizontal) _fallbackHorizArrow = sprite;
            else _fallbackVertArrow = sprite;
            return sprite;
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
