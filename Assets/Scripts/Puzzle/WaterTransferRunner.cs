using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using WaterBlocks.Blocks;

[assembly: InternalsVisibleTo("WaterBlocks.Tests.EditMode")]

namespace WaterBlocks.Puzzle
{
    /// <summary>
    /// Coordinates player-triggered water transfers for directly edge-adjacent Storage tanks.
    /// Transfers multiple Storage tanks touching the same Receiver concurrently with flow-stream
    /// and level animations, removes emptied Storage tanks, and removes full Receivers.
    /// </summary>
    public sealed class WaterTransferRunner : MonoBehaviour
    {
        private sealed class ActiveTransfer
        {
            public BlockController Storage;
            public BlockController Receiver;
            public BlockView StorageView;
            public WaterView StorageWaterView;
            public BlockView ReceiverView;
            public WaterView ReceiverWaterView;
            public float Amount;
            public float SourceStartFill;
            public float Elapsed;
            public float Duration;
            public GameObject StreamGo;
            public SpriteRenderer StreamRenderer;
        }

        private sealed class RemovingBlock
        {
            public int BlockId;
            public BlockController Block;
            public BlockView View;
            public bool IsCompletedReceiver;
            public float Elapsed;
            public float Duration;
        }

        private const float FillEpsilon = 0.0001f;

        [Header("Scene References")]
        [SerializeField] private BlockManager blockManager;

        [Header("Transfer Animation")]
        [SerializeField, Min(0f)] private float transferAnimationDuration = 0.55f;
        [SerializeField, Min(0f)] private float removalAnimationDuration = 0.22f;
        [SerializeField] private Sprite waterStreamSprite;
        [SerializeField, Min(0.02f)] private float streamThickness = 0.20f;

        private readonly WaterReceiverRegistry _registry = new WaterReceiverRegistry();
        private readonly WaterChainResolver _chainResolver = new WaterChainResolver();
        private readonly List<BlockController> _receiversBuffer = new List<BlockController>();
        private readonly List<GameObject> _activeStreams = new List<GameObject>();
        private readonly List<ActiveTransfer> _activeTransfers = new List<ActiveTransfer>();
        private readonly HashSet<int> _activeStorageIds = new HashSet<int>();
        private readonly List<RemovingBlock> _removingBlocks = new List<RemovingBlock>();
        private readonly HashSet<int> _removingBlockIds = new HashSet<int>();
        private readonly HashSet<BlockController> _touchedReceiversBuffer = new HashSet<BlockController>();

        private WaterSystem _waterSystem;
        private Coroutine _activeChainCoroutine;
        private bool _isResolvingChain;
        private bool _suppressImmediateWaterVisuals;

        public event Action OnChainStarted;
        public event Action OnChainCompleted;
        public event Action OnTransferTriggered;
        public event Action<int> OnStorageRemoved;
        public event Action<int> OnReceiverCompleted;

        public bool IsResolvingChain => _isResolvingChain;
        public WaterSystem WaterSystem => _waterSystem;
        public WaterReceiverRegistry Registry => _registry;

        public void StopActiveTransfers()
        {
            if (_activeChainCoroutine != null)
            {
                StopCoroutine(_activeChainCoroutine);
                _activeChainCoroutine = null;
            }

            CleanupActiveStreams();
            _activeTransfers.Clear();
            _activeStorageIds.Clear();
            _removingBlocks.Clear();
            _removingBlockIds.Clear();
            _touchedReceiversBuffer.Clear();
            _suppressImmediateWaterVisuals = false;
            _isResolvingChain = false;
        }

        public void ResetRunner()
        {
            StopActiveTransfers();
            Initialize();
            RefreshReceivers();
        }

        private void Awake()
        {
            Initialize();
        }

        public void Configure(BlockManager manager, float animationDuration = 0.55f, bool enableDiagnostics = true)
        {
            if (_waterSystem != null)
            {
                _waterSystem.OnWaterChanged -= HandleWaterChanged;
                _waterSystem = null;
            }

            blockManager = manager;
            transferAnimationDuration = Mathf.Max(0f, animationDuration);
            if (animationDuration <= 0f)
            {
                removalAnimationDuration = 0f;
            }

            Initialize(enableDiagnostics);
        }

        public void Initialize(bool enableDiagnostics = true)
        {
            if (blockManager == null)
            {
                return;
            }

            if (_waterSystem == null)
            {
                _waterSystem = new WaterSystem(blockManager, new WaterValidator(), enableDiagnostics: enableDiagnostics);
                _waterSystem.OnWaterChanged += HandleWaterChanged;
            }

            RefreshReceivers();
        }

        private void OnDestroy()
        {
            CleanupActiveStreams();
            if (_waterSystem != null)
            {
                _waterSystem.OnWaterChanged -= HandleWaterChanged;
            }
        }

        public bool RefreshReceivers()
        {
            if (blockManager == null)
            {
                return false;
            }

            bool valid = _registry.TryRegisterAllFromBlocks(blockManager.ActiveBlocks.Values);
            if (!valid)
            {
                Debug.LogError("[WaterTransferRunner] Duplicate Receiver detected for the same block color.");
            }

            return valid;
        }

        /// <summary>
        /// Immediately starts water transfer for any newly touching same-color Storage and Receiver.
        /// Safely enqueues new concurrent transfers even when another transfer is already animating.
        /// </summary>
        public bool TryTriggerConnectedTransfers()
        {
            if (blockManager == null)
            {
                return false;
            }

            Initialize();
            if (!RefreshReceivers())
            {
                return false;
            }

            int newlyStarted = EnqueueDirectlyAdjacentTransfers();
            if (newlyStarted == 0)
            {
                return false;
            }

            if (!_isResolvingChain)
            {
                _isResolvingChain = true;
                _activeChainCoroutine = StartCoroutine(ResolveTransfersCoroutine());
            }

            OnTransferTriggered?.Invoke();
            return true;
        }

        /// <summary>
        /// Internal entry point allowing EditMode tests to step through transfer execution.
        /// </summary>
        internal IEnumerator CreateSequentialChainEnumerator()
        {
            if (_isResolvingChain || blockManager == null)
            {
                yield break;
            }

            Initialize(enableDiagnostics: false);
            if (!RefreshReceivers() || EnqueueDirectlyAdjacentTransfers() == 0)
            {
                yield break;
            }

            OnTransferTriggered?.Invoke();
            _isResolvingChain = true;
            IEnumerator enumerator = ResolveTransfersCoroutine();
            while (enumerator.MoveNext())
            {
                yield return enumerator.Current;
            }
        }

        private int EnqueueDirectlyAdjacentTransfers()
        {
            int started = 0;
            _suppressImmediateWaterVisuals = true;
            try
            {
                CollectActiveReceivers();
                for (int i = 0; i < _receiversBuffer.Count; i++)
                {
                    BlockController receiver = _receiversBuffer[i];
                    if (receiver == null ||
                        _removingBlockIds.Contains(receiver.Id) ||
                        !blockManager.TryGetBlock(receiver.Id, out _))
                    {
                        continue;
                    }

                    // Only Storage tanks directly edge-adjacent to this Receiver transfer
                    List<BlockController> adjacentStorages = _chainResolver.GetDirectlyAdjacentStorageTanks(
                        receiver,
                        blockManager.ActiveBlocks,
                        blockManager.Occupancy);

                    if (adjacentStorages.Count == 0)
                    {
                        continue;
                    }

                    blockManager.TryGetBlockView(receiver.Id, out BlockView receiverView);
                    WaterView receiverWaterView = receiverView != null ? receiverView.WaterView : GetWaterView(receiver.Id);

                    for (int j = 0; j < adjacentStorages.Count; j++)
                    {
                        BlockController storage = adjacentStorages[j];
                        if (storage == null ||
                            _activeStorageIds.Contains(storage.Id) ||
                            _removingBlockIds.Contains(storage.Id) ||
                            !blockManager.TryGetBlock(storage.Id, out _))
                        {
                            continue;
                        }

                        float sourceStartFill = storage.Water.NormalizedFill;
                        if (!_waterSystem.TryCommitValidatedChainStep(
                            storage.Id,
                            _registry,
                            out WaterTransferResult stepResult,
                            removeSourceImmediately: false))
                        {
                            continue;
                        }

                        blockManager.TryGetBlockView(storage.Id, out BlockView storageView);
                        WaterView storageWaterView = storageView != null ? storageView.WaterView : GetWaterView(storage.Id);

                        var transfer = new ActiveTransfer
                        {
                            Storage = storage,
                            Receiver = receiver,
                            StorageView = storageView,
                            StorageWaterView = storageWaterView,
                            ReceiverView = receiverView,
                            ReceiverWaterView = receiverWaterView,
                            Amount = stepResult.TransferredAmount,
                            SourceStartFill = sourceStartFill,
                            Elapsed = 0f,
                            Duration = Application.isPlaying ? transferAnimationDuration : 0f
                        };

                        if (Application.isPlaying && transferAnimationDuration > 0f)
                        {
                            SpawnStreamForTransfer(transfer);
                        }

                        _activeTransfers.Add(transfer);
                        _activeStorageIds.Add(storage.Id);
                        started++;
                    }
                }
            }
            finally
            {
                _suppressImmediateWaterVisuals = false;
            }

            return started;
        }

        private void CollectActiveReceivers()
        {
            _receiversBuffer.Clear();
            foreach (BlockController block in blockManager.ActiveBlocks.Values)
            {
                if (block != null && block.TankType == WaterTankType.Receiver)
                {
                    _receiversBuffer.Add(block);
                }
            }
        }

        private IEnumerator ResolveTransfersCoroutine()
        {
            OnChainStarted?.Invoke();
            try
            {
                if (!Application.isPlaying || transferAnimationDuration <= 0f)
                {
                    yield return null;

                    for (int i = 0; i < _activeTransfers.Count; i++)
                    {
                        ActiveTransfer transfer = _activeTransfers[i];
                        if (transfer.StorageWaterView != null && transfer.Storage != null)
                        {
                            transfer.StorageWaterView.UpdateVisual(transfer.Storage.Water);
                        }

                        if (transfer.ReceiverWaterView != null && transfer.Receiver != null)
                        {
                            transfer.ReceiverWaterView.UpdateVisual(transfer.Receiver.Water);
                        }

                        if (transfer.Storage != null)
                        {
                            OnStorageRemoved?.Invoke(transfer.Storage.Id);
                            blockManager.RemoveBlock(transfer.Storage.Id);
                        }
                    }

                    _activeTransfers.Clear();
                    _activeStorageIds.Clear();

                    CollectActiveReceivers();
                    for (int i = 0; i < _receiversBuffer.Count; i++)
                    {
                        BlockController receiver = _receiversBuffer[i];
                        if (receiver != null &&
                            blockManager.TryGetBlock(receiver.Id, out _) &&
                            receiver.Water.CurrentAmount + FillEpsilon >= receiver.Water.Capacity)
                        {
                            OnReceiverCompleted?.Invoke(receiver.Id);
                            blockManager.RemoveBlock(receiver.Id);
                        }
                    }

                    yield break;
                }

                while (_activeTransfers.Count > 0 || _removingBlocks.Count > 0)
                {
                    float dt = Time.deltaTime;
                    _touchedReceiversBuffer.Clear();

                    for (int i = _activeTransfers.Count - 1; i >= 0; i--)
                    {
                        ActiveTransfer transfer = _activeTransfers[i];
                        transfer.Elapsed += dt;
                        float rawT = transfer.Duration > 0f ? Mathf.Clamp01(transfer.Elapsed / transfer.Duration) : 1f;
                        float easedT = rawT * rawT * (3f - 2f * rawT);

                        if (transfer.StorageWaterView != null)
                        {
                            transfer.StorageWaterView.UpdateVisual(Mathf.Lerp(transfer.SourceStartFill, 0f, easedT));
                        }

                        UpdateTransferStreamTransform(transfer, rawT);

                        if (transfer.Receiver != null)
                        {
                            _touchedReceiversBuffer.Add(transfer.Receiver);
                        }

                        if (rawT >= 1f)
                        {
                            DestroyTransferStream(transfer);
                            if (transfer.StorageWaterView != null && transfer.Storage != null)
                            {
                                transfer.StorageWaterView.UpdateVisual(transfer.Storage.Water);
                            }

                            _activeTransfers.RemoveAt(i);
                            if (transfer.Storage != null)
                            {
                                _activeStorageIds.Remove(transfer.Storage.Id);
                                BeginBlockRemoval(transfer.Storage, transfer.StorageView, isCompletedReceiver: false);
                            }
                        }
                    }

                    foreach (BlockController receiver in _touchedReceiversBuffer)
                    {
                        if (receiver == null || _removingBlockIds.Contains(receiver.Id))
                        {
                            continue;
                        }

                        WaterView receiverWaterView = GetWaterView(receiver.Id);
                        if (receiverWaterView == null)
                        {
                            continue;
                        }

                        float pendingIncoming = 0f;
                        for (int k = 0; k < _activeTransfers.Count; k++)
                        {
                            ActiveTransfer active = _activeTransfers[k];
                            if (active.Receiver != null && active.Receiver.Id == receiver.Id)
                            {
                                float activeRawT = active.Duration > 0f ? Mathf.Clamp01(active.Elapsed / active.Duration) : 1f;
                                float activeEasedT = activeRawT * activeRawT * (3f - 2f * activeRawT);
                                pendingIncoming += active.Amount * (1f - activeEasedT);
                            }
                        }

                        float displayedFill = receiver.Water.Capacity > 0f
                            ? Mathf.Clamp01((receiver.Water.CurrentAmount - pendingIncoming) / receiver.Water.Capacity)
                            : 0f;
                        receiverWaterView.UpdateVisual(displayedFill);
                    }

                    for (int i = _removingBlocks.Count - 1; i >= 0; i--)
                    {
                        RemovingBlock rem = _removingBlocks[i];
                        rem.Elapsed += dt;
                        float remT = rem.Duration > 0f ? Mathf.Clamp01(rem.Elapsed / rem.Duration) : 1f;
                        if (rem.View != null)
                        {
                            rem.View.UpdateRemovalVisual(rem.IsCompletedReceiver, remT);
                        }

                        if (remT >= 1f)
                        {
                            _removingBlocks.RemoveAt(i);
                            _removingBlockIds.Remove(rem.BlockId);
                            if (rem.IsCompletedReceiver)
                            {
                                OnReceiverCompleted?.Invoke(rem.BlockId);
                            }
                            else
                            {
                                OnStorageRemoved?.Invoke(rem.BlockId);
                            }

                            blockManager.RemoveBlock(rem.BlockId);
                        }
                    }

                    CheckCompletedReceivers();

                    if (_activeTransfers.Count > 0 || _removingBlocks.Count > 0)
                    {
                        yield return null;
                    }
                }
            }
            finally
            {
                CleanupActiveStreams();
                _activeTransfers.Clear();
                _activeStorageIds.Clear();
                _removingBlocks.Clear();
                _removingBlockIds.Clear();
                _touchedReceiversBuffer.Clear();
                _isResolvingChain = false;
                _activeChainCoroutine = null;
                OnChainCompleted?.Invoke();
            }
        }

        private void BeginBlockRemoval(BlockController block, BlockView view, bool isCompletedReceiver)
        {
            if (block == null || !_removingBlockIds.Add(block.Id))
            {
                return;
            }

            if (view != null)
            {
                view.BeginRemovalVisual();
            }

            _removingBlocks.Add(new RemovingBlock
            {
                BlockId = block.Id,
                Block = block,
                View = view,
                IsCompletedReceiver = isCompletedReceiver,
                Elapsed = 0f,
                Duration = Application.isPlaying ? removalAnimationDuration : 0f
            });
        }

        private void CheckCompletedReceivers()
        {
            CollectActiveReceivers();
            for (int i = 0; i < _receiversBuffer.Count; i++)
            {
                BlockController receiver = _receiversBuffer[i];
                if (receiver == null ||
                    _removingBlockIds.Contains(receiver.Id) ||
                    !blockManager.TryGetBlock(receiver.Id, out _) ||
                    HasActiveTransferForReceiver(receiver.Id))
                {
                    continue;
                }

                if (receiver.Water.CurrentAmount + FillEpsilon >= receiver.Water.Capacity)
                {
                    blockManager.TryGetBlockView(receiver.Id, out BlockView receiverView);
                    WaterView receiverWaterView = receiverView != null ? receiverView.WaterView : GetWaterView(receiver.Id);
                    if (receiverWaterView != null)
                    {
                        receiverWaterView.UpdateVisual(receiver.Water);
                    }

                    BeginBlockRemoval(receiver, receiverView, isCompletedReceiver: true);
                }
            }
        }

        private bool HasActiveTransferForReceiver(int receiverId)
        {
            for (int i = 0; i < _activeTransfers.Count; i++)
            {
                if (_activeTransfers[i].Receiver != null && _activeTransfers[i].Receiver.Id == receiverId)
                {
                    return true;
                }
            }

            return false;
        }

        private void SpawnStreamForTransfer(ActiveTransfer transfer)
        {
            if (transfer.StorageView == null || transfer.ReceiverView == null || transfer.Storage == null)
            {
                return;
            }

            Sprite streamSprite = waterStreamSprite != null ? waterStreamSprite : GetFallbackStreamSprite();
            var streamGo = new GameObject($"WaterStream_{transfer.Storage.Id}");
            var sr = streamGo.AddComponent<SpriteRenderer>();
            sr.sprite = streamSprite;
            sr.color = WaterData.SharedWaterColor;
            sr.sortingOrder = 30;

            _activeStreams.Add(streamGo);
            transfer.StreamGo = streamGo;
            transfer.StreamRenderer = sr;
            UpdateTransferStreamTransform(transfer, 0f);
        }

        private void UpdateTransferStreamTransform(ActiveTransfer transfer, float rawT)
        {
            if (transfer.StreamRenderer == null || transfer.StreamGo == null)
            {
                return;
            }

            if (transfer.StorageView == null || transfer.ReceiverView == null)
            {
                transfer.StreamRenderer.enabled = false;
                return;
            }

            Vector3 srcPos = transfer.StorageView.GetVisualCenterWorld();
            Vector3 targetPos = transfer.ReceiverView.GetVisualCenterWorld();
            Vector3 delta = targetPos - srcPos;
            float dist = delta.magnitude;
            if (dist <= 0.01f)
            {
                transfer.StreamRenderer.enabled = false;
                return;
            }

            transfer.StreamRenderer.enabled = true;
            transfer.StreamGo.transform.position = (srcPos + targetPos) * 0.5f;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            transfer.StreamGo.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            float pulse = Mathf.Sin(rawT * Mathf.PI);
            Color c = WaterData.SharedWaterColor;
            c.a = 0.85f * pulse;
            transfer.StreamRenderer.color = c;

            transfer.StreamGo.transform.localScale = new Vector3(
                dist * 0.78f,
                streamThickness * (0.6f + 0.5f * pulse),
                1f);
        }

        private void DestroyTransferStream(ActiveTransfer transfer)
        {
            if (transfer.StreamGo == null)
            {
                return;
            }

            _activeStreams.Remove(transfer.StreamGo);
            DestroyStreamObject(transfer.StreamGo);
            transfer.StreamGo = null;
            transfer.StreamRenderer = null;
        }

        private static void DestroyStreamObject(GameObject streamGo)
        {
            if (streamGo == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(streamGo);
            }
            else
            {
                DestroyImmediate(streamGo);
            }
        }

        private void CleanupActiveStreams()
        {
            for (int i = 0; i < _activeStreams.Count; i++)
            {
                DestroyStreamObject(_activeStreams[i]);
            }

            _activeStreams.Clear();
        }

        private static Sprite _fallbackStreamSprite;
        private static Sprite GetFallbackStreamSprite()
        {
            if (_fallbackStreamSprite != null)
            {
                return _fallbackStreamSprite;
            }

            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply(false, true);
            _fallbackStreamSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            _fallbackStreamSprite.hideFlags = HideFlags.HideAndDontSave;
            return _fallbackStreamSprite;
        }

        private WaterView GetWaterView(int blockId)
        {
            if (blockManager == null || !blockManager.TryGetBlockView(blockId, out BlockView view) || view == null)
            {
                return null;
            }

            return view.WaterView != null ? view.WaterView : view.GetComponentInChildren<WaterView>(true);
        }

        private void HandleWaterChanged(WaterChangedEventArgs args)
        {
            if ((_isResolvingChain || _suppressImmediateWaterVisuals) && Application.isPlaying && transferAnimationDuration > 0f)
            {
                return;
            }

            WaterView waterView = GetWaterView(args.BlockId);
            if (waterView != null)
            {
                waterView.UpdateVisual(args.NormalizedFill);
            }
        }
    }
}
