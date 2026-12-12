using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Puzzle;

[assembly: InternalsVisibleTo("WaterBlocks.Tests.EditMode")]

namespace WaterBlocks.Input
{
    /// <summary>
    /// Handles unified mouse and touch pointer input via Unity Input System
    /// to select and drag multi-cell blocks on the logical grid.
    /// </summary>
    public sealed class BlockInputController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Camera gameCamera;
        [SerializeField] private BoardView boardView;
        [SerializeField] private BlockManager blockManager;
        [SerializeField] private WaterTransferRunner waterTransferRunner;

        [Header("Input System (Optional - Defaults to <Pointer>)")]
        [SerializeField] private InputActionReference pointActionReference;
        [SerializeField] private InputActionReference pressActionReference;

        [Header("Drag Behavior")]
        [SerializeField] private bool blockInputWhileAnimating = true;
        [SerializeField] private bool stepByStepSliding = true;

        private InputAction _pointAction;
        private InputAction _pressAction;
        private bool _ownsPointAction;
        private bool _ownsPressAction;

        private BlockMovementService _movementService;
        private BlockController _selectedBlock;
        private BlockView _selectedView;
        private Vector2Int _touchedCellOffset;
        private Vector2Int _lastRequestedOrigin;
        private Vector2Int _lastRejectedOrigin;
        private bool _hasLastRejectedOrigin;
        private bool _isPointerDown;
        private bool _pendingPointerDown;
        private bool _pendingPointerUp;
        private Vector2 _pendingPointerDownPos;
        private bool _inputEnabled = true;

        internal Func<bool> IsPointerOverUiOverride { get; set; }

        public BlockController SelectedBlock => _selectedBlock;
        public bool IsDragging => _isPointerDown && _selectedBlock != null;
        public bool InputEnabled => _inputEnabled;

        public event Action<int> OnBlockSelected;
        public event Action<int> OnBlockMoved;
        public event Action<int> OnBlockMoveRejected;

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled)
            {
                ClearSelection();
            }
        }

        public void ResetInputState()
        {
            _movementService = null;
            ClearSelection();
        }

        private void Awake()
        {
            if (gameCamera == null)
            {
                gameCamera = Camera.main;
            }

            InitializeActions();
        }

        private void OnEnable()
        {
            if (_pointAction == null || _pressAction == null)
            {
                InitializeActions();
            }

            if (_pressAction != null)
            {
                _pressAction.started += OnPointerPressed;
                _pressAction.canceled += OnPointerReleased;
                _pressAction.Enable();
            }

            _pointAction?.Enable();
        }

        private void OnDisable()
        {
            if (_pressAction != null)
            {
                _pressAction.started -= OnPointerPressed;
                _pressAction.canceled -= OnPointerReleased;
                if (_ownsPressAction)
                {
                    _pressAction.Disable();
                }
            }

            if (_pointAction != null && _ownsPointAction)
            {
                _pointAction.Disable();
            }

            ClearSelection();
        }

        private void OnDestroy()
        {
            if (_ownsPointAction && _pointAction != null)
            {
                _pointAction.Dispose();
                _pointAction = null;
            }

            if (_ownsPressAction && _pressAction != null)
            {
                _pressAction.Dispose();
                _pressAction = null;
            }
        }

        private void Update()
        {
            ValidateActiveSelection();

            if (_pendingPointerDown)
            {
                _pendingPointerDown = false;
                ProcessPointerDown(_pendingPointerDownPos);
            }

            if (_isPointerDown && _selectedBlock != null)
            {
                Vector2 screenPos = ReadPointerScreenPosition();
                ProcessPointerMove(screenPos);
            }

            if (_pendingPointerUp)
            {
                _pendingPointerUp = false;
                ProcessPointerUp();
            }
        }

        /// <summary>
        /// Processes a pointer-down at screenPosition (also callable directly by tests).
        /// </summary>
        public bool ProcessPointerDown(Vector2 screenPosition)
        {
            if (!_inputEnabled || _isPointerDown || !EnsureServicesReady())
            {
                return false;
            }

            if (IsPointerOverUI())
            {
                return false;
            }

            if (!TryScreenToGrid(screenPosition, out Vector2Int touchedCell))
            {
                return false;
            }

            BoardGrid grid = boardView.Grid;
            if (!grid.IsInsideBoard(touchedCell))
            {
                return false;
            }

            if (!boardView.Occupancy.TryGetBlockAtCell(touchedCell, out int blockId))
            {
                return false;
            }

            if (!blockManager.TryGetBlock(blockId, out BlockController controller))
            {
                return false;
            }

            blockManager.TryGetBlockView(blockId, out BlockView view);
            if (view != null && view.IsRemoving)
            {
                return false;
            }

            if (blockInputWhileAnimating && view != null && view.IsAnimating)
            {
                return false;
            }

            _isPointerDown = true;
            _selectedBlock = controller;
            _selectedView = view;
            _touchedCellOffset = touchedCell - controller.GridOrigin;
            _lastRequestedOrigin = controller.GridOrigin;
            _hasLastRejectedOrigin = false;
            _selectedView?.SetSelected(true);
            OnBlockSelected?.Invoke(controller.Id);
            return true;
        }

        /// <summary>
        /// Processes a pointer-move at screenPosition while a block is selected.
        /// </summary>
        public bool ProcessPointerMove(Vector2 screenPosition)
        {
            ValidateActiveSelection();

            if (!_inputEnabled || !_isPointerDown || _selectedBlock == null || !EnsureServicesReady())
            {
                return false;
            }

            if (blockInputWhileAnimating && _selectedView != null && _selectedView.IsAnimating)
            {
                return false;
            }

            if (!TryScreenToGrid(screenPosition, out Vector2Int currentTouchedCell))
            {
                return false;
            }

            Vector2Int desiredOrigin = currentTouchedCell - _touchedCellOffset;
            if (desiredOrigin == _lastRequestedOrigin || desiredOrigin == _selectedBlock.GridOrigin)
            {
                return false;
            }

            _lastRequestedOrigin = desiredOrigin;

            if (!_movementService.TryMoveToOrigin(_selectedBlock.Id, desiredOrigin, out _, stepByStepSliding))
            {
                if (!_hasLastRejectedOrigin || _lastRejectedOrigin != desiredOrigin)
                {
                    _lastRejectedOrigin = desiredOrigin;
                    _hasLastRejectedOrigin = true;
                    _selectedView?.PlayInvalidMoveFeedback();
                    OnBlockMoveRejected?.Invoke(_selectedBlock.Id);
                }

                return false;
            }

            _hasLastRejectedOrigin = false;

            if (_selectedView != null)
            {
                _selectedView.MoveToGridPosition(boardView.Grid);
            }

            OnBlockMoved?.Invoke(_selectedBlock.Id);
            waterTransferRunner?.TryTriggerConnectedTransfers();

            return true;
        }

        /// <summary>
        /// Ends the active drag and clears selection state.
        /// </summary>
        public void ProcessPointerUp()
        {
            ClearSelection();
        }

        public void ConfigureReferences(
            Camera cam,
            BoardView board,
            BlockManager manager,
            WaterTransferRunner runner = null)
        {
            gameCamera = cam;
            boardView = board;
            blockManager = manager;
            if (runner != null)
            {
                waterTransferRunner = runner;
            }

            _movementService = null;
        }

        private void ValidateActiveSelection()
        {
            if (_selectedBlock == null)
            {
                return;
            }

            if (blockManager == null ||
                !blockManager.TryGetBlock(_selectedBlock.Id, out _) ||
                (_selectedView != null && _selectedView.IsRemoving))
            {
                ClearSelection();
            }
        }

        private void OnPointerPressed(InputAction.CallbackContext context)
        {
            _pendingPointerDownPos = ReadPointerScreenPosition();
            _pendingPointerDown = true;
            _pendingPointerUp = false;
        }

        private void OnPointerReleased(InputAction.CallbackContext context)
        {
            _pendingPointerUp = true;
        }

        private void ClearSelection()
        {
            if (_selectedView != null)
            {
                _selectedView.SetSelected(false);
            }

            _isPointerDown = false;
            _pendingPointerDown = false;
            _pendingPointerUp = false;
            _hasLastRejectedOrigin = false;
            _selectedBlock = null;
            _selectedView = null;
            _touchedCellOffset = Vector2Int.zero;
            _lastRequestedOrigin = Vector2Int.zero;
        }

        private Vector2 ReadPointerScreenPosition()
        {
            if (_pointAction != null)
            {
                return _pointAction.ReadValue<Vector2>();
            }

            return Pointer.current != null ? Pointer.current.position.ReadValue() : Vector2.zero;
        }

        private bool TryScreenToGrid(Vector2 screenPosition, out Vector2Int gridCell)
        {
            Camera cam = gameCamera != null ? gameCamera : Camera.main;
            if (cam == null || boardView == null)
            {
                gridCell = default;
                return false;
            }

            float zDistance = cam.orthographic ? 0f : Mathf.Abs(cam.transform.position.z);
            Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, zDistance));
            worldPos.z = 0f;

            gridCell = boardView.Grid.WorldToGrid(worldPos);
            return true;
        }

        private bool IsPointerOverUI()
        {
            if (IsPointerOverUiOverride != null)
            {
                return IsPointerOverUiOverride();
            }

            if (EventSystem.current == null)
            {
                return false;
            }

            if (EventSystem.current.IsPointerOverGameObject())
            {
                return true;
            }

            if (Pointer.current != null && EventSystem.current.IsPointerOverGameObject(Pointer.current.deviceId))
            {
                return true;
            }

            return false;
        }

        private bool EnsureServicesReady()
        {
            if (boardView == null || blockManager == null)
            {
                return false;
            }

            if (_movementService == null)
            {
                _movementService = new BlockMovementService(boardView.Occupancy, blockManager);
            }

            return true;
        }

        private void InitializeActions()
        {
            if (pointActionReference != null && pointActionReference.action != null)
            {
                _pointAction = pointActionReference.action;
                _ownsPointAction = false;
            }
            else if (_pointAction == null)
            {
                _pointAction = new InputAction("Point", InputActionType.PassThrough, "<Pointer>/position");
                _ownsPointAction = true;
            }

            if (pressActionReference != null && pressActionReference.action != null)
            {
                _pressAction = pressActionReference.action;
                _ownsPressAction = false;
            }
            else if (_pressAction == null)
            {
                _pressAction = new InputAction("Press", InputActionType.Button, "<Pointer>/press");
                _ownsPressAction = true;
            }
        }
    }
}
