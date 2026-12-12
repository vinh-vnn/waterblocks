using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WaterBlocks.UI
{
    /// <summary>
    /// HUD controller for Water Blocks: level label, tutorial text, reset button,
    /// safe-area awareness, and animated SUCCESS / TEST COMPLETE popup.
    /// </summary>
    public sealed class HUDController : MonoBehaviour
    {
        [Header("Top HUD")]
        [SerializeField] private Text levelLabelText;
        [SerializeField] private Text tutorialText;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button soundToggleButton;
        [SerializeField] private Text soundToggleLabel;
        [SerializeField] private RectTransform topHudSafeAreaContainer;

        [Header("Completion UI")]
        [SerializeField] private GameObject successPanel;
        [SerializeField] private Text successTitleText;
        [SerializeField] private Button continueButton;
        [SerializeField] private GameObject allLevelsCompletePanel;
        [SerializeField] private Text allLevelsCompleteTitleText;
        [SerializeField, Min(0f)] private float popupAnimDuration = 0.18f;

        private Coroutine _popupCoroutine;

        public event Action OnResetClicked;
        public event Action OnContinueClicked;
        public event Action OnSoundToggleClicked;

        public bool IsSuccessVisible => successPanel != null && successPanel.activeSelf;

        private void Awake()
        {
            ApplyTopSafeArea();
        }

        private void OnEnable()
        {
            SubscribeButtons();
        }

        private void OnDisable()
        {
            UnsubscribeButtons();
        }

        public void ConfigureReferences(
            Text levelLabel,
            Text tutorial,
            Button reset,
            GameObject successRoot,
            Button continueBtn,
            GameObject allCompleteRoot = null,
            Button soundBtn = null,
            Text soundLabel = null)
        {
            UnsubscribeButtons();

            levelLabelText = levelLabel;
            tutorialText = tutorial;
            resetButton = reset;
            successPanel = successRoot;
            continueButton = continueBtn;
            allLevelsCompletePanel = allCompleteRoot;
            if (soundBtn != null)
            {
                soundToggleButton = soundBtn;
            }

            if (soundLabel != null)
            {
                soundToggleLabel = soundLabel;
            }

            if (isActiveAndEnabled)
            {
                SubscribeButtons();
            }
        }

        private void SubscribeButtons()
        {
            if (resetButton != null)
            {
                resetButton.onClick.RemoveListener(HandleResetClicked);
                resetButton.onClick.AddListener(HandleResetClicked);
            }

            if (continueButton != null)
            {
                continueButton.onClick.RemoveListener(HandleContinueClicked);
                continueButton.onClick.AddListener(HandleContinueClicked);
            }

            if (soundToggleButton != null)
            {
                soundToggleButton.onClick.RemoveListener(HandleSoundToggleClicked);
                soundToggleButton.onClick.AddListener(HandleSoundToggleClicked);
            }
        }

        private void UnsubscribeButtons()
        {
            if (resetButton != null)
            {
                resetButton.onClick.RemoveListener(HandleResetClicked);
            }

            if (continueButton != null)
            {
                continueButton.onClick.RemoveListener(HandleContinueClicked);
            }

            if (soundToggleButton != null)
            {
                soundToggleButton.onClick.RemoveListener(HandleSoundToggleClicked);
            }
        }

        public void SetSoundMuted(bool muted)
        {
            if (soundToggleLabel != null)
            {
                soundToggleLabel.text = muted ? "MUTE" : "SOUND";
            }
        }

        public void ShowLevelInfo(string levelTitle, string tutorial)
        {
            if (levelLabelText != null)
            {
                levelLabelText.text = levelTitle ?? string.Empty;
            }

            if (tutorialText != null)
            {
                tutorialText.text = tutorial ?? string.Empty;
                tutorialText.gameObject.SetActive(!string.IsNullOrEmpty(tutorial));
            }

            HideSuccess();
            if (allLevelsCompletePanel != null)
            {
                allLevelsCompletePanel.SetActive(false);
            }
        }

        public void ShowSuccess()
        {
            if (successTitleText != null)
            {
                successTitleText.text = "SUCCESS";
            }

            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
            }

            ShowPanelWithTransition(successPanel);
        }

        public void HideSuccess()
        {
            StopPopupCoroutine();
            if (successPanel != null)
            {
                successPanel.SetActive(false);
            }
        }

        public void ShowAllLevelsComplete()
        {
            if (allLevelsCompletePanel != null)
            {
                HideSuccess();
                ShowPanelWithTransition(allLevelsCompletePanel);
                return;
            }

            // Fallback when no separate allLevelsCompletePanel is assigned:
            // reuse successPanel to display a clear "TEST COMPLETE" state without CONTINUE.
            if (successTitleText != null)
            {
                successTitleText.text = "TEST COMPLETE";
            }

            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(false);
            }

            ShowPanelWithTransition(successPanel);
        }

        private void ShowPanelWithTransition(GameObject panel)
        {
            if (panel == null)
            {
                return;
            }

            StopPopupCoroutine();
            panel.SetActive(true);
            Transform titleTarget = ResolvePopupTitleTransform(panel);

            if (!Application.isPlaying || popupAnimDuration <= 0f || !gameObject.activeInHierarchy)
            {
                ResetPanelVisualState(panel, titleTarget);
                return;
            }

            _popupCoroutine = StartCoroutine(AnimatePopupRoutine(panel, titleTarget));
        }

        private Transform ResolvePopupTitleTransform(GameObject panel)
        {
            if (panel == null)
            {
                return null;
            }

            if (panel == successPanel && successTitleText != null)
            {
                return successTitleText.transform;
            }

            if (panel == allLevelsCompletePanel && allLevelsCompleteTitleText != null)
            {
                return allLevelsCompleteTitleText.transform;
            }

            Text[] texts = panel.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].GetComponentInParent<Button>() == null)
                {
                    return texts[i].transform;
                }
            }

            return panel.transform;
        }

        private IEnumerator AnimatePopupRoutine(GameObject panel, Transform titleTarget)
        {
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = panel.AddComponent<CanvasGroup>();
            }

            Transform contentTarget = titleTarget != null ? titleTarget : panel.transform;
            Vector3 targetScale = Vector3.one;
            float elapsed = 0f;
            group.alpha = 0f;

            while (elapsed < popupAnimDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / popupAnimDuration);
                group.alpha = t;

                // Subtle bounce pop on title
                float pop = t < 0.7f
                    ? Mathf.Lerp(0.86f, 1.05f, t / 0.7f)
                    : Mathf.Lerp(1.05f, 1f, (t - 0.7f) / 0.3f);
                if (contentTarget != panel.transform)
                {
                    contentTarget.localScale = targetScale * pop;
                }

                yield return null;
            }

            group.alpha = 1f;
            if (contentTarget != panel.transform)
            {
                contentTarget.localScale = targetScale;
            }

            _popupCoroutine = null;
        }

        private static void ResetPanelVisualState(GameObject panel, Transform titleTarget)
        {
            CanvasGroup group = panel.GetComponent<CanvasGroup>();
            if (group != null)
            {
                group.alpha = 1f;
            }

            if (titleTarget != null && titleTarget != panel.transform)
            {
                titleTarget.localScale = Vector3.one;
            }
        }

        private void ApplyTopSafeArea()
        {
            if (topHudSafeAreaContainer == null || Screen.height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            float topInsetRatio = Mathf.Max(0f, (Screen.height - (safeArea.y + safeArea.height)) / Screen.height);
            if (topInsetRatio > 0.001f)
            {
                topHudSafeAreaContainer.anchorMax = new Vector2(topHudSafeAreaContainer.anchorMax.x, 1f - topInsetRatio);
            }
        }

        private void StopPopupCoroutine()
        {
            if (_popupCoroutine != null)
            {
                StopCoroutine(_popupCoroutine);
                _popupCoroutine = null;
            }
        }

        private void HandleResetClicked()
        {
            OnResetClicked?.Invoke();
        }

        private void HandleContinueClicked()
        {
            OnContinueClicked?.Invoke();
        }

        private void HandleSoundToggleClicked()
        {
            OnSoundToggleClicked?.Invoke();
        }
    }
}
