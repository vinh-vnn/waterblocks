using System.Collections.Generic;
using UnityEngine;

namespace WaterBlocks.Blocks
{
    /// <summary>
    /// Visual representation of a block's water fill level using one shared water color.
    /// Supports both standalone 1x1 fill and seamless SpriteMask-clipped multi-cell / L-shaped containers.
    /// </summary>
    public sealed class WaterView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer fillRenderer;
        [SerializeField] private Transform fillTransform;
        [SerializeField] private Sprite waterSprite;
        [SerializeField] private Color sharedWaterColor = new Color(0.24f, 0.78f, 1f, 0.62f);
        [SerializeField] private float fullHeight = 0.82f;
        [SerializeField] private bool hideWhenEmpty = true;

        private static Texture2D _fallbackTexture;
        private static Sprite _fallbackSprite;

        private Transform _masksContainer;
        private float _fillWidth = 1f;
        private float _fillHeight = 0.82f;
        private Vector2 _fillCenterOffset = Vector2.zero;
        private bool _hasShapeConfiguration;
        private int _maskCount;
        private int _bridgeMaskCount;

        public Color DisplayedColor { get; private set; }
        public float DisplayedFill { get; private set; }
        public bool IsEmptyVisual => DisplayedFill <= 0f;
        public bool IsFullVisual => DisplayedFill >= 1f;
        public int MaskCount => _maskCount;
        public int BridgeMaskCount => _bridgeMaskCount;

        private void Awake()
        {
            EnsureRendererInitialized();
        }

        /// <summary>
        /// Configures SpriteMasks (per cell + connecting bridges) and fill bounding box
        /// so water fills continuously across 1x1, rectangular, and L-shaped blocks.
        /// </summary>
        public void ConfigureForShape(
            IReadOnlyList<Vector2Int> cellOffsets,
            float cellSize,
            Sprite overrideWaterSprite = null,
            Sprite maskSprite = null,
            float innerCellRatio = 0.78f)
        {
            if (overrideWaterSprite != null)
            {
                waterSprite = overrideWaterSprite;
            }

            EnsureRendererInitialized();

            if (cellOffsets == null || cellOffsets.Count == 0)
            {
                return;
            }

            if (_masksContainer == null)
            {
                Transform existing = transform.Find("WaterMasks");
                if (existing != null)
                {
                    _masksContainer = existing;
                }
                else
                {
                    var masksGo = new GameObject("WaterMasks");
                    masksGo.transform.SetParent(transform, false);
                    _masksContainer = masksGo.transform;
                }
            }

            for (int i = _masksContainer.childCount - 1; i >= 0; i--)
            {
                DestroySafe(_masksContainer.GetChild(i).gameObject);
            }

            Sprite maskSpriteToUse = maskSprite != null ? maskSprite : GetOrCreateFallbackSprite();
            float clampedRatio = Mathf.Clamp(innerCellRatio, 0.4f, 0.96f);
            float innerCellSize = cellSize * clampedRatio;

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;

            var offsetSet = new HashSet<Vector2Int>();
            _maskCount = 0;
            _bridgeMaskCount = 0;

            for (int i = 0; i < cellOffsets.Count; i++)
            {
                Vector2Int offset = cellOffsets[i];
                offsetSet.Add(offset);
                float cx = offset.x * cellSize;
                float cy = offset.y * cellSize;

                minX = Mathf.Min(minX, cx - innerCellSize * 0.5f);
                maxX = Mathf.Max(maxX, cx + innerCellSize * 0.5f);
                minY = Mathf.Min(minY, cy - innerCellSize * 0.5f);
                maxY = Mathf.Max(maxY, cy + innerCellSize * 0.5f);

                CreateMaskQuad($"Mask_{offset.x}_{offset.y}", new Vector3(cx, cy, 0f),
                    new Vector3(innerCellSize, innerCellSize, 1f), maskSpriteToUse);
                _maskCount++;
            }

            // Connect adjacent cells of the same block so water flows continuously without internal gaps
            foreach (Vector2Int offset in offsetSet)
            {
                float cx = offset.x * cellSize;
                float cy = offset.y * cellSize;

                if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)))
                {
                    CreateMaskQuad($"BridgeH_{offset.x}_{offset.y}",
                        new Vector3(cx + cellSize * 0.5f, cy, 0f),
                        new Vector3(cellSize, innerCellSize, 1f),
                        maskSpriteToUse);
                    _bridgeMaskCount++;
                }

                if (offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)))
                {
                    CreateMaskQuad($"BridgeV_{offset.x}_{offset.y}",
                        new Vector3(cx, cy + cellSize * 0.5f, 0f),
                        new Vector3(innerCellSize, cellSize, 1f),
                        maskSpriteToUse);
                    _bridgeMaskCount++;
                }

                if (offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y)) &&
                    offsetSet.Contains(new Vector2Int(offset.x, offset.y + 1)) &&
                    offsetSet.Contains(new Vector2Int(offset.x + 1, offset.y + 1)))
                {
                    float cornerSize = cellSize * 0.65f;
                    CreateMaskQuad($"CornerMask_{offset.x}_{offset.y}",
                        new Vector3(cx + cellSize * 0.5f, cy + cellSize * 0.5f, 0f),
                        new Vector3(cornerSize, cornerSize, 1f),
                        maskSpriteToUse);
                }
            }

            _fillWidth = Mathf.Max(0.01f, maxX - minX);
            _fillHeight = Mathf.Max(0.01f, maxY - minY);
            _fillCenterOffset = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            _hasShapeConfiguration = true;

            if (fillRenderer != null)
            {
                fillRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                if (waterSprite != null)
                {
                    fillRenderer.sprite = waterSprite;
                }
            }

            UpdateVisual(DisplayedFill);
        }

        private void CreateMaskQuad(string maskName, Vector3 localPos, Vector3 localScale, Sprite sprite)
        {
            var maskGo = new GameObject(maskName);
            maskGo.transform.SetParent(_masksContainer, false);
            maskGo.transform.localPosition = localPos;
            maskGo.transform.localScale = localScale;

            var mask = maskGo.AddComponent<SpriteMask>();
            mask.sprite = sprite;
        }

        /// <summary>
        /// Updates the water visual from a WaterData instance using the single shared water color.
        /// </summary>
        public void UpdateVisual(WaterData waterData)
        {
            if (waterData == null)
            {
                UpdateVisual(0f);
                return;
            }

            UpdateVisual(waterData.NormalizedFill);
        }

        /// <summary>
        /// Updates the displayed normalized fill [0, 1] using the single shared water color.
        /// </summary>
        public void UpdateVisual(float normalizedFill)
        {
            EnsureRendererInitialized();

            DisplayedColor = sharedWaterColor;
            DisplayedFill = Mathf.Clamp01(normalizedFill);

            if (fillRenderer != null)
            {
                fillRenderer.color = DisplayedColor;
                fillRenderer.enabled = !hideWhenEmpty || DisplayedFill > 0f;
            }

            if (fillTransform != null)
            {
                float targetHeight = _hasShapeConfiguration ? _fillHeight : fullHeight;
                float targetWidth = _hasShapeConfiguration ? _fillWidth : fullHeight;
                Vector2 centerOffset = _hasShapeConfiguration ? _fillCenterOffset : Vector2.zero;

                Vector3 scale = fillTransform.localScale;
                scale.x = targetWidth;
                scale.y = targetHeight * DisplayedFill;
                fillTransform.localScale = scale;

                // Keep the fill anchored to the bottom of the container bounds
                Vector3 localPos = fillTransform.localPosition;
                localPos.x = centerOffset.x;
                localPos.y = centerOffset.y - 0.5f * targetHeight * (1f - DisplayedFill);
                fillTransform.localPosition = localPos;
            }
        }

        private void EnsureRendererInitialized()
        {
            if (fillRenderer == null)
            {
                Transform existingFill = transform.Find("WaterFill");
                if (existingFill != null)
                {
                    fillRenderer = existingFill.GetComponent<SpriteRenderer>();
                }
            }

            if (fillRenderer == null)
            {
                var fillGo = new GameObject("WaterFill");
                fillGo.transform.SetParent(transform, false);
                fillRenderer = fillGo.AddComponent<SpriteRenderer>();
                fillRenderer.sortingOrder = 3;
            }

            if (fillTransform == null && fillRenderer != null)
            {
                fillTransform = fillRenderer.transform;
            }

            if (fillRenderer != null)
            {
                if (waterSprite != null)
                {
                    fillRenderer.sprite = waterSprite;
                }
                else if (fillRenderer.sprite == null)
                {
                    fillRenderer.sprite = GetOrCreateFallbackSprite();
                }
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
                name = "WaterBlocks_WaterPlaceholderTexture",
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
            _fallbackSprite.name = "WaterBlocks_WaterPlaceholderSprite";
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
