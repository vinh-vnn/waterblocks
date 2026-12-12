using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WaterBlocks.Blocks;
using WaterBlocks.Board;
using WaterBlocks.Game;
using WaterBlocks.Input;
using WaterBlocks.Puzzle;

namespace WaterBlocks.UI.Editor
{
    /// <summary>
    /// Editor utility for Task 08 visual polish, HUD Portrait 1080x1920 layout, and Audio setup.
    /// Safe and idempotent when executed multiple times.
    /// </summary>
    public static class HUDLayoutSetupTool
    {
        private const string SpriteFolder = "Assets/Art/Sprites";
        private const string BackgroundAssetPath = "Assets/Art/Backgrounds/GameBackground.png";
        private const string BlockPrefabPath = "Assets/Prefabs/Blocks/BlockViewPrefab.prefab";
        private const string SfxFolder = "Assets/Audio/SFX";
        private const string BgmFolder = "Assets/Audio/BGM";

        [MenuItem("Water Blocks/Apply Full Visual Polish (Task 08)")]
        public static void ApplyFullVisualPolish()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Exit Play Mode First",
                    "Please stop Play Mode before applying visual polish so changes persist to Assets and Scene.",
                    "OK");
                return;
            }

            ConfigureSpriteImporters();
            WireBlockViewPrefab();
            WireSceneVisuals();
            AutoLayoutHUD();
            SetupAudioSystem();

            AssetDatabase.SaveAssets();
            Debug.Log("[HUDLayoutSetupTool] Task 08 visual polish & Audio system applied! Save GameScene (Ctrl+S).");
        }

        [MenuItem("Water Blocks/Auto Layout HUD UI")]
        public static void AutoLayoutHUD()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Exit Play Mode First",
                    "Please stop Play Mode before running Auto Layout HUD UI so changes are saved to the Scene.",
                    "OK");
                return;
            }

            Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("[HUDLayoutSetupTool] No Canvas found in the active scene.");
                return;
            }

            Sprite roundedButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/UIButtonRounded.png");

            Undo.RecordObject(canvas.gameObject, "Auto Layout HUD UI");

            // 1. Canvas Scaler (1080x1920 Portrait)
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = Undo.AddComponent<CanvasScaler>(canvas.gameObject);
            }
            Undo.RecordObject(scaler, "Configure CanvasScaler");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // 2. Camera background to deep navy matching reference style
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                Undo.RecordObject(mainCam, "Set Camera Background");
                mainCam.backgroundColor = new Color(0.08f, 0.13f, 0.29f, 1f);
            }

            // 3. LevelLabel (Top Center)
            Transform levelLabelTf = FindChildByTrimmedName(canvas.transform, "LevelLabel");
            if (levelLabelTf != null)
            {
                levelLabelTf.name = "LevelLabel";
                ConfigureRect(levelLabelTf, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -85f), new Vector2(540f, 95f));
                StyleAnyText(levelLabelTf, "Level 1", 58, Color.white);
            }

            // 4. ResetButton (Top Right)
            Transform resetBtnTf = FindChildByTrimmedName(canvas.transform, "ResetButton");
            if (resetBtnTf != null)
            {
                resetBtnTf.name = "ResetButton";
                ConfigureRect(resetBtnTf, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-44f, -80f), new Vector2(180f, 92f));
                StyleButton(resetBtnTf.GetComponent<Button>(), resetBtnTf.GetComponent<Image>(), roundedButtonSprite,
                    new Color(0.22f, 0.32f, 0.56f, 1f), new Color(0.30f, 0.42f, 0.70f, 1f), new Color(0.16f, 0.24f, 0.42f, 1f));
                StyleAnyTextInChildren(resetBtnTf, "RESET", 32, Color.white);
            }

            // 5. TutorialText (Below LevelLabel, above Board)
            Transform tutorialTf = FindChildByTrimmedName(canvas.transform, "TutorialText");
            if (tutorialTf != null)
            {
                tutorialTf.name = "TutorialText";
                tutorialTf.gameObject.SetActive(true);
                ConfigureRect(tutorialTf, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -215f), new Vector2(920f, 130f));
                StyleAnyText(tutorialTf, "Drag to move the blocks.", 44, new Color(0.95f, 0.97f, 1f, 1f));
            }

            // 6. SuccessPanel (Full-screen dark overlay, hidden by default until win)
            Transform successPanelTf = FindChildByTrimmedName(canvas.transform, "SuccessPanel");
            Text successTitleLegacy = null;
            if (successPanelTf != null)
            {
                successPanelTf.name = "SuccessPanel";
                RectTransform panelRect = successPanelTf.GetComponent<RectTransform>();
                if (panelRect != null)
                {
                    Undo.RecordObject(panelRect, "Stretch SuccessPanel");
                    panelRect.anchorMin = Vector2.zero;
                    panelRect.anchorMax = Vector2.one;
                    panelRect.pivot = new Vector2(0.5f, 0.5f);
                    panelRect.offsetMin = Vector2.zero;
                    panelRect.offsetMax = Vector2.zero;
                }

                if (successPanelTf.GetComponent<CanvasGroup>() == null)
                {
                    Undo.AddComponent<CanvasGroup>(successPanelTf.gameObject);
                }

                StyleImage(successPanelTf.GetComponent<Image>(), new Color(0.04f, 0.07f, 0.16f, 0.78f), null);
                successPanelTf.SetAsLastSibling();

                // SUCCESS title
                Transform successTextTf = FindChildByTrimmedName(successPanelTf, "SUCCESS");
                if (successTextTf != null)
                {
                    successTextTf.name = "SUCCESS";
                    ConfigureRect(successTextTf, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 220f), new Vector2(880f, 180f));
                    StyleAnyText(successTextTf, "SUCCESS", 112, new Color(1f, 0.75f, 0.16f, 1f));
                    successTitleLegacy = successTextTf.GetComponent<Text>();
                }

                // ContinueButton (Green casual button)
                Transform continueBtnTf = FindChildByTrimmedName(successPanelTf, "ContinueButton");
                if (continueBtnTf != null)
                {
                    continueBtnTf.name = "ContinueButton";
                    ConfigureRect(continueBtnTf, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(0f, -240f), new Vector2(500f, 136f));
                    StyleButton(continueBtnTf.GetComponent<Button>(), continueBtnTf.GetComponent<Image>(), roundedButtonSprite,
                        new Color(0.36f, 0.84f, 0.16f, 1f), new Color(0.45f, 0.92f, 0.24f, 1f), new Color(0.26f, 0.66f, 0.11f, 1f));
                    StyleAnyTextInChildren(continueBtnTf, "CONTINUE", 48, Color.white);
                }

                successPanelTf.gameObject.SetActive(false);
            }

            // 7. Wire HUDController's successTitleText and SoundButton (Top Left)
            Transform successPanelBefore = FindChildByTrimmedName(canvas.transform, "SuccessPanel");
            Transform soundBtnTf = EnsureSoundButton(canvas.transform, resetBtnTf, levelLabelTf, roundedButtonSprite, successPanelBefore);
            Button soundBtnComp = soundBtnTf != null ? soundBtnTf.GetComponent<Button>() : null;
            Text soundLabelComp = soundBtnTf != null ? soundBtnTf.GetComponentInChildren<Text>(true) : null;

            HUDController hud = canvas.GetComponent<HUDController>();
            if (hud != null)
            {
                var so = new SerializedObject(hud);
                SerializedProperty prop = so.FindProperty("successTitleText");
                if (prop != null && successTitleLegacy != null && prop.objectReferenceValue == null)
                {
                    prop.objectReferenceValue = successTitleLegacy;
                }

                SerializedProperty soundBtnProp = so.FindProperty("soundToggleButton");
                if (soundBtnProp != null && soundBtnComp != null)
                {
                    soundBtnProp.objectReferenceValue = soundBtnComp;
                }

                SerializedProperty soundLabelProp = so.FindProperty("soundToggleLabel");
                if (soundLabelProp != null && soundLabelComp != null)
                {
                    soundLabelProp.objectReferenceValue = soundLabelComp;
                }

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(hud);
            }

            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Debug.Log("[HUDLayoutSetupTool] Applied 1080x1920 Portrait HUD layout. Save scene (Ctrl+S).");
        }

        [MenuItem("Water Blocks/Setup Audio System")]
        public static void SetupAudioSystem()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Exit Play Mode First",
                    "Please stop Play Mode before setting up Audio System so changes persist to the Scene.",
                    "OK");
                return;
            }

            AssetDatabase.Refresh();

            Camera mainCam = Camera.main;
            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null && mainCam != null)
            {
                Undo.AddComponent<AudioListener>(mainCam.gameObject);
            }

            AudioManager audioMgr = UnityEngine.Object.FindFirstObjectByType<AudioManager>(FindObjectsInactive.Include);
            if (audioMgr == null)
            {
                var audioGo = new GameObject("AudioManager");
                Undo.RegisterCreatedObjectUndo(audioGo, "Create AudioManager");
                audioMgr = audioGo.AddComponent<AudioManager>();
            }

            var so = new SerializedObject(audioMgr);
            AssignSceneRef(so, "gameManager", UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include));
            AssignSceneRef(so, "inputController", UnityEngine.Object.FindFirstObjectByType<BlockInputController>(FindObjectsInactive.Include));
            AssignSceneRef(so, "waterTransferRunner", UnityEngine.Object.FindFirstObjectByType<WaterTransferRunner>(FindObjectsInactive.Include));
            AssignSceneRef(so, "hudController", UnityEngine.Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include));

            AssignAudioClip(so, "selectClip", $"{SfxFolder}/sfx_block_select.wav");
            AssignAudioClip(so, "moveClip", $"{SfxFolder}/sfx_block_move.wav");
            AssignAudioClip(so, "invalidMoveClip", $"{SfxFolder}/sfx_block_invalid.wav");
            AssignAudioClip(so, "waterTransferClip", $"{SfxFolder}/sfx_water_transfer.wav");
            AssignAudioClip(so, "storageRemoveClip", $"{SfxFolder}/sfx_storage_remove.wav");
            AssignAudioClip(so, "receiverCompleteClip", $"{SfxFolder}/sfx_receiver_complete.wav");
            AssignAudioClip(so, "levelSuccessClip", $"{SfxFolder}/sfx_level_success.wav");
            AssignAudioClip(so, "uiClickClip", $"{SfxFolder}/sfx_ui_click.wav");
            AssignAudioClip(so, "bgmClip", $"{BgmFolder}/bgm_puzzle_loop.wav");

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(audioMgr);
            EditorSceneManager.MarkSceneDirty(audioMgr.gameObject.scene);
            Debug.Log("[HUDLayoutSetupTool] AudioManager wired with SFX & BGM clips! Save scene (Ctrl+S).");
        }

        private static Transform EnsureSoundButton(
            Transform canvasTransform,
            Transform resetBtnTf,
            Transform levelLabelTf,
            Sprite roundedButtonSprite,
            Transform successPanelTf)
        {
            Transform soundBtnTf = FindChildByTrimmedName(canvasTransform, "SoundButton");
            if (soundBtnTf == null)
            {
                var btnGo = new GameObject("SoundButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                Undo.RegisterCreatedObjectUndo(btnGo, "Create SoundButton");
                btnGo.transform.SetParent(canvasTransform, false);

                var labelGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                labelGo.transform.SetParent(btnGo.transform, false);
                var labelRt = labelGo.GetComponent<RectTransform>();
                labelRt.anchorMin = Vector2.zero;
                labelRt.anchorMax = Vector2.one;
                labelRt.pivot = new Vector2(0.5f, 0.5f);
                labelRt.offsetMin = Vector2.zero;
                labelRt.offsetMax = Vector2.zero;

                Text labelText = labelGo.GetComponent<Text>();
                Font inheritedFont = resetBtnTf != null ? resetBtnTf.GetComponentInChildren<Text>(true)?.font : null;
                if (inheritedFont == null && levelLabelTf != null)
                {
                    inheritedFont = levelLabelTf.GetComponent<Text>()?.font;
                }
                if (inheritedFont == null)
                {
                    inheritedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }

                labelText.font = inheritedFont;
                soundBtnTf = btnGo.transform;
            }

            if (successPanelTf != null && soundBtnTf.GetSiblingIndex() > successPanelTf.GetSiblingIndex())
            {
                soundBtnTf.SetSiblingIndex(successPanelTf.GetSiblingIndex());
            }

            ConfigureRect(soundBtnTf, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -80f), new Vector2(180f, 92f));
            StyleButton(soundBtnTf.GetComponent<Button>(), soundBtnTf.GetComponent<Image>(), roundedButtonSprite,
                new Color(0.22f, 0.32f, 0.56f, 1f), new Color(0.30f, 0.42f, 0.70f, 1f), new Color(0.16f, 0.24f, 0.42f, 1f));
            StyleAnyTextInChildren(soundBtnTf, "SOUND", 32, Color.white);
            return soundBtnTf;
        }

        private static void AssignSceneRef(SerializedObject so, string propName, UnityEngine.Object target)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && target != null)
            {
                prop.objectReferenceValue = target;
            }
        }

        private static void AssignAudioClip(SerializedObject so, string propName, string assetPath)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null)
            {
                Debug.LogWarning($"[HUDLayoutSetupTool] AudioClip not found at '{assetPath}'.");
                return;
            }

            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = clip;
            }
        }

        private static void ConfigureSpriteImporters()
        {
            AssetDatabase.Refresh();
            ConfigureSingleSprite(BackgroundAssetPath, 100f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/BoardFrame.png", 256f, new Vector4(48f, 48f, 48f, 48f));
            ConfigureSingleSprite($"{SpriteFolder}/BoardCell.png", 128f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/BlockContainer.png", 128f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/BlockReceiverFrame.png", 128f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/BlockSelectionOutline.png", 128f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/WaterFill.png", 128f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/ArrowHorizontal.png", 128f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/ArrowVertical.png", 128f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/WaterDropStream.png", 64f, Vector4.zero);
            ConfigureSingleSprite($"{SpriteFolder}/UIButtonRounded.png", 128f, new Vector4(40f, 40f, 40f, 40f));
        }

        private static void ConfigureSingleSprite(string assetPath, float ppu, Vector4 border)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }

        private static void WireBlockViewPrefab()
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(BlockPrefabPath);
            if (prefabRoot == null)
            {
                Debug.LogWarning($"[HUDLayoutSetupTool] Could not load prefab at '{BlockPrefabPath}'.");
                return;
            }

            try
            {
                Sprite storageSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/BlockContainer.png");
                Sprite receiverSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/BlockReceiverFrame.png");
                Sprite outlineSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/BlockSelectionOutline.png");
                Sprite waterSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/WaterFill.png");
                Sprite horizArrow = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ArrowHorizontal.png");
                Sprite vertArrow = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/ArrowVertical.png");

                BlockView blockView = prefabRoot.GetComponent<BlockView>();
                if (blockView != null)
                {
                    blockView.ConfigureArtSprites(storageSprite, receiverSprite, waterSprite, horizArrow, vertArrow, outlineSprite);
                    EditorUtility.SetDirty(blockView);
                }

                WaterView waterView = prefabRoot.GetComponentInChildren<WaterView>(true);
                if (waterView != null)
                {
                    var so = new SerializedObject(waterView);
                    SerializedProperty spriteProp = so.FindProperty("waterSprite");
                    if (spriteProp != null)
                    {
                        spriteProp.objectReferenceValue = waterSprite;
                    }

                    SerializedProperty colorProp = so.FindProperty("sharedWaterColor");
                    if (colorProp != null)
                    {
                        colorProp.colorValue = WaterData.SharedWaterColor;
                    }

                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(waterView);
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, BlockPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void WireSceneVisuals()
        {
            Sprite bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundAssetPath);
            Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/BoardFrame.png");
            Sprite cellSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/BoardCell.png");
            Sprite streamSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/WaterDropStream.png");

            if (bgSprite != null)
            {
                GameObject bgGo = GameObject.Find("Background");
                if (bgGo == null)
                {
                    bgGo = new GameObject("Background");
                    Undo.RegisterCreatedObjectUndo(bgGo, "Create Background");
                }

                Undo.RecordObject(bgGo.transform, "Position Background");
                bgGo.transform.position = new Vector3(0f, 0f, 5f);
                bgGo.transform.localScale = new Vector3(2.8f, 2.8f, 1f);

                SpriteRenderer bgSr = bgGo.GetComponent<SpriteRenderer>();
                if (bgSr == null)
                {
                    bgSr = Undo.AddComponent<SpriteRenderer>(bgGo);
                }
                Undo.RecordObject(bgSr, "Configure Background Sprite");
                bgSr.sprite = bgSprite;
                bgSr.color = Color.white;
                bgSr.sortingOrder = -50;
            }

            BoardView boardView = UnityEngine.Object.FindFirstObjectByType<BoardView>();
            if (boardView != null)
            {
                Undo.RecordObject(boardView, "Configure BoardView Visuals");
                boardView.ConfigureVisuals(frameSprite, cellSprite, centerBoard: true, fitCamera: true);
                EditorUtility.SetDirty(boardView);
            }

            WaterTransferRunner runner = UnityEngine.Object.FindFirstObjectByType<WaterTransferRunner>();
            if (runner != null)
            {
                var so = new SerializedObject(runner);
                SerializedProperty streamProp = so.FindProperty("waterStreamSprite");
                if (streamProp != null && streamSprite != null)
                {
                    streamProp.objectReferenceValue = streamSprite;
                }

                SerializedProperty transferDurProp = so.FindProperty("transferAnimationDuration");
                if (transferDurProp != null)
                {
                    transferDurProp.floatValue = 0.55f;
                }

                SerializedProperty removeDurProp = so.FindProperty("removalAnimationDuration");
                if (removeDurProp != null)
                {
                    removeDurProp.floatValue = 0.22f;
                }

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(runner);
            }
        }

        private static Transform FindChildByTrimmedName(Transform root, string targetName)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Trim().Equals(targetName, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }

            return null;
        }

        private static void ConfigureRect(
            Transform target,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            RectTransform rt = target.GetComponent<RectTransform>();
            if (rt == null)
            {
                return;
            }

            Undo.RecordObject(rt, $"Layout {target.name}");
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            rt.localScale = Vector3.one;
        }

        private static void StyleAnyText(Transform target, string content, int fontSize, Color color)
        {
            Text legacy = target.GetComponent<Text>();
            if (legacy != null)
            {
                Undo.RecordObject(legacy, $"Style {target.name}");
                legacy.text = content;
                legacy.fontSize = fontSize;
                legacy.fontStyle = FontStyle.Bold;
                legacy.color = color;
                legacy.alignment = TextAnchor.MiddleCenter;
                legacy.horizontalOverflow = HorizontalWrapMode.Wrap;
                legacy.verticalOverflow = VerticalWrapMode.Overflow;
                EnsureTextShadow(legacy.gameObject);
            }

            TMP_Text tmp = target.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                Undo.RecordObject(tmp, $"Style {target.name}");
                tmp.text = content;
                tmp.fontSize = fontSize;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = color;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.Normal;
            }
        }

        private static void EnsureTextShadow(GameObject go)
        {
            Shadow shadow = go.GetComponent<Shadow>();
            if (shadow == null)
            {
                shadow = Undo.AddComponent<Shadow>(go);
            }

            Undo.RecordObject(shadow, "Configure Text Shadow");
            shadow.effectColor = new Color(0f, 0f, 0f, 0.48f);
            shadow.effectDistance = new Vector2(0f, -3f);
            shadow.useGraphicAlpha = true;
        }

        private static void StyleAnyTextInChildren(Transform root, string content, int fontSize, Color color)
        {
            Text legacy = root.GetComponentInChildren<Text>(true);
            if (legacy != null)
            {
                StyleAnyText(legacy.transform, content, fontSize, color);
            }

            TMP_Text tmp = root.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                StyleAnyText(tmp.transform, content, fontSize, color);
            }
        }

        private static void StyleButton(Button btn, Image img, Sprite sprite, Color normal, Color highlighted, Color pressed)
        {
            StyleImage(img, Color.white, sprite);
            if (btn == null)
            {
                return;
            }

            Undo.RecordObject(btn, $"Style {btn.name}");
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = normal;
            cb.highlightedColor = highlighted;
            cb.pressedColor = pressed;
            cb.selectedColor = normal;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        private static void StyleImage(Image img, Color color, Sprite sprite)
        {
            if (img == null)
            {
                return;
            }

            Undo.RecordObject(img, $"Style {img.name}");
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            }
        }
    }
}
