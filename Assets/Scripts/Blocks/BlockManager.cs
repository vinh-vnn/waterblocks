using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using WaterBlocks.Board;

[assembly: InternalsVisibleTo("WaterBlocks.Tests.EditMode")]

namespace WaterBlocks.Blocks
{
    /// <summary>
    /// Manages creation, registration, lookup, and removal of active Blocks.
    /// Coordinates GridOccupancy registration with BlockController and BlockView lifecycle.
    /// </summary>
    public sealed class BlockManager : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private BoardView boardView;
        [SerializeField] private BlockView blockViewPrefab;
        [SerializeField] private Transform blocksContainer;
        [SerializeField] private Sprite defaultCellSprite;

        private readonly Dictionary<int, BlockController> _blocks = new Dictionary<int, BlockController>();
        private readonly Dictionary<int, BlockView> _views = new Dictionary<int, BlockView>();

        private BoardGrid _grid;
        private GridOccupancy _occupancy;

        public IReadOnlyDictionary<int, BlockController> ActiveBlocks => _blocks;
        public int ActiveBlockCount => _blocks.Count;
        public GridOccupancy Occupancy => EnsureInitialized() ? _occupancy : null;

        /// <summary>
        /// Initializes the manager with explicit BoardGrid and GridOccupancy instances.
        /// </summary>
        public void Initialize(BoardGrid grid, GridOccupancy occupancy)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _occupancy = occupancy ?? throw new ArgumentNullException(nameof(occupancy));
        }

        /// <summary>
        /// Creates a block from BlockData, registers its cells in GridOccupancy, and spawns its BlockView.
        /// Rolls back occupancy registration if instantiation fails.
        /// </summary>
        public bool TryCreateBlock(BlockData data, out BlockController controller)
        {
            return TryCreateBlockInternal(data, null, out controller);
        }

        /// <summary>
        /// Internal/testable creation entry point allowing a custom view factory (e.g., to test rollback).
        /// </summary>
        internal bool TryCreateBlockInternal(
            BlockData data,
            Func<BlockController, BlockView> customViewFactory,
            out BlockController controller)
        {
            controller = null;

            if (!EnsureInitialized())
            {
                return false;
            }

            if (data == null)
            {
                return false;
            }

            if (!data.IsValid(out string error))
            {
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogWarning($"[BlockManager] Invalid BlockData: {error}");
                }
                return false;
            }

            if (_blocks.ContainsKey(data.Id))
            {
                Debug.LogWarning($"[BlockManager] Duplicate Block ID {data.Id} rejected.");
                return false;
            }

            if (!_occupancy.TryRegisterBlock(data.Id, data.GridOrigin, data.CellOffsets))
            {
                return false;
            }

            BlockView view = null;
            try
            {
                controller = new BlockController(data);
                view = customViewFactory != null ? customViewFactory(controller) : CreateBlockView(controller);
                if (view == null)
                {
                    throw new InvalidOperationException($"Failed to create BlockView for Block {data.Id}.");
                }

                view.Initialize(controller, _grid, defaultCellSprite);

                _blocks[data.Id] = controller;
                _views[data.Id] = view;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BlockManager] Block {data.Id} creation failed; rolling back occupancy. {ex.Message}");
                _occupancy.RemoveBlock(data.Id);
                if (view != null)
                {
                    DestroySafe(view.gameObject);
                }

                controller = null;
                return false;
            }
        }

        /// <summary>
        /// Removes an active block, destroys its view, and releases all occupied cells.
        /// </summary>
        public bool RemoveBlock(int blockId)
        {
            if (!_blocks.ContainsKey(blockId))
            {
                return false;
            }

            if (_views.TryGetValue(blockId, out BlockView view) && view != null)
            {
                DestroySafe(view.gameObject);
            }

            _views.Remove(blockId);
            _blocks.Remove(blockId);
            _occupancy?.RemoveBlock(blockId);
            return true;
        }

        /// <summary>
        /// Removes all active blocks and clears GridOccupancy safely.
        /// </summary>
        public void ClearAllBlocks()
        {
            foreach (KeyValuePair<int, BlockView> pair in _views)
            {
                if (pair.Value != null)
                {
                    DestroySafe(pair.Value.gameObject);
                }
            }

            _views.Clear();
            _blocks.Clear();
            _occupancy?.Clear();
        }

        public bool TryGetBlock(int blockId, out BlockController controller)
        {
            return _blocks.TryGetValue(blockId, out controller);
        }

        public bool TryGetBlockView(int blockId, out BlockView view)
        {
            return _views.TryGetValue(blockId, out view);
        }

        private bool EnsureInitialized()
        {
            if (_grid != null && _occupancy != null)
            {
                return true;
            }

            if (boardView != null)
            {
                _grid = boardView.Grid;
                _occupancy = boardView.Occupancy;
                return _grid != null && _occupancy != null;
            }

            return false;
        }

        private BlockView CreateBlockView(BlockController controller)
        {
            Transform parent = blocksContainer != null ? blocksContainer : transform;

            if (blockViewPrefab != null)
            {
                BlockView instance = Instantiate(blockViewPrefab, parent);
                instance.name = $"Block_{controller.Id}";
                return instance;
            }

            var go = new GameObject($"Block_{controller.Id}");
            go.transform.SetParent(parent, false);
            return go.AddComponent<BlockView>();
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
