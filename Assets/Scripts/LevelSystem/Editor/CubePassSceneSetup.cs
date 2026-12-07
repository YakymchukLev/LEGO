#if UNITY_EDITOR
using LegoPuzzle.Runtime;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Creates Cube Pass button + panel once in the Menu scene (Edit Mode only).
    /// Runtime never creates or rebuilds these objects — only refreshes claim state.
    /// </summary>
    [InitializeOnLoad]
    public static class CubePassSceneSetup
    {
        private const string ButtonName = "CubePassButton";
        private const string PanelName = "CubePassPanel";
        private const string ChestPath = "Assets/Sprites/Mirrored LEGO-Style Treasure Chest-Photoroom.png";
        private const string ChestResourcesPath = "Assets/Resources/Sprites/mirrored_lego_treasure_chest.png";

        static CubePassSceneSetup()
        {
            EditorApplication.delayCall += EnsureDelay;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened -= OnSceneOpened;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += EnsureDelay;
        }

        private static void OnSceneOpened(UnityEngine.SceneManagement.Scene scene, UnityEditor.SceneManagement.OpenSceneMode mode)
        {
            EditorApplication.delayCall += EnsureDelay;
        }

        private static void EnsureDelay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            EnsureInScene(selectCreated: false, forceLog: false);
        }

        [MenuItem("LEGO/Create Cube Pass Panel")]
        public static void CreateFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogWarning("[CubePass] Cannot edit scene during Play Mode.");
                return;
            }

            EnsureInScene(selectCreated: true, forceLog: true);
        }

        /// <summary>Batch / CI: open Menu, create panel if missing, save scene.</summary>
        public static void BakeCubePassIntoMenuScene()
        {
            string menuPath = "Assets/Scenes/Menu.unity";
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                menuPath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            EnsureInScene(selectCreated: false, forceLog: true);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log("[CubePass] Menu.unity saved with CubePassPanel.");
        }

        [MenuItem("LEGO/Recreate Cube Pass Panel")]
        public static void RecreateFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogWarning("[CubePass] Cannot edit scene during Play Mode.");
                return;
            }

            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                Transform panel = FindNamed(canvas.transform, PanelName);
                if (panel != null) Undo.DestroyObjectImmediate(panel.gameObject);
                Transform btn = FindNamed(canvas.transform, ButtonName);
                if (btn == null)
                {
                    // Also try under DownPanel / children
                    btn = FindNamedDeep(canvas.transform, ButtonName);
                }
                if (btn != null) Undo.DestroyObjectImmediate(btn.gameObject);
            }

            EnsureInScene(selectCreated: true, forceLog: true);
        }

        private static void EnsureInScene(bool selectCreated, bool forceLog)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
                return;

            var activeScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (!activeScene.isLoaded) return;

            bool isMenuScene = activeScene.name.IndexOf("Menu", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                               Object.FindAnyObjectByType<MenuButtonController>() != null;
            if (!isMenuScene) return;

            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                if (forceLog) Debug.LogWarning("[CubePass] No Canvas found.");
                return;
            }

            bool alreadyPresent =
                FindNamed(canvas.transform, PanelName) != null
                && Object.FindAnyObjectByType<CubePassPanel>(FindObjectsInactive.Include) != null
                && Object.FindAnyObjectByType<CubePassButton>(FindObjectsInactive.Include) != null;

            // Refresh Header layout/sprite when it drifts from the authored target.
            if (alreadyPresent && !forceLog)
            {
                Sprite headerSprite = FindSprite("UI-pack_Sprite_1_53")
                                      ?? FindSprite("UI-pack_Sprite_1_01")
                                      ?? FindSprite("UI-pack_Sprite_1_37");
                Transform panelTr = FindNamed(canvas.transform, PanelName);
                if (ApplyHeaderSettings(panelTr, headerSprite))
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
                return;
            }

            BuildOrWire(canvas, activeScene, selectCreated, forceLog || !alreadyPresent);
        }

        private static void BuildOrWire(
            Canvas canvas,
            UnityEngine.SceneManagement.Scene activeScene,
            bool selectCreated,
            bool log)
        {
            Sprite rounded = FindSprite("UI-pack_Sprite_1_01") ?? FindSprite("UI-pack_Sprite_1_37");
            Sprite cardSprite = FindSprite("UI-pack_Sprite_2_2") ?? rounded;
            Sprite headerSprite = FindSprite("UI-pack_Sprite_1_53") ?? rounded;
            Sprite coin = FindSprite("Golden LEGO-Style Coin Icon")
                           ?? FindSprite("UI-pack_Sprite_1_11")
                           ?? FindSprite("UI-pack_Sprite_1_16");
            Sprite hammer = FindSprite("LEGO Brick-Built Hammer Render")
                            ?? FindSprite("image-removebg-preview");
            Sprite freeze = FindSprite("LEGO Ice Crystal with Golden Core")
                             ?? FindSprite("freeze")
                             ?? FindSprite("TimeFreeze")
                             ?? FindSprite("image-removebg-preview(1)");
            Sprite gem = FindSprite("UI-pack_Sprite_1_22") ?? FindSprite("gem_icon") ?? FindSprite("gem") ?? coin;
            Sprite claimCheck = FindSprite("UI-pack_Sprite_1_5");
            Sprite chest = AssetDatabase.LoadAssetAtPath<Sprite>(ChestPath)
                           ?? AssetDatabase.LoadAssetAtPath<Sprite>(ChestResourcesPath)
                           ?? FindSprite("Mirrored LEGO-Style Treasure Chest")
                           ?? FindSprite("mirrored_lego_treasure_chest");

            // Button
            Transform buttonTr = FindNamedDeep(canvas.transform, ButtonName);
            if (buttonTr == null)
            {
                Transform down = FindNamed(canvas.transform, "DownPanel");
                Transform parent = down != null ? down : canvas.transform;
                Transform daily = FindNamedDeep(canvas.transform, "Daily Rewards Button")
                                  ?? FindNamedDeep(canvas.transform, "DailyRewardsButton");

                var buttonGo = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CubePassButton));
                buttonGo.transform.SetParent(parent, false);
                var rect = buttonGo.GetComponent<RectTransform>();
                if (daily != null)
                {
                    var dailyRect = daily as RectTransform;
                    rect.anchorMin = dailyRect.anchorMin;
                    rect.anchorMax = dailyRect.anchorMax;
                    rect.pivot = dailyRect.pivot;
                    rect.sizeDelta = dailyRect.sizeDelta;
                    rect.anchoredPosition = dailyRect.anchoredPosition + new Vector2(0f, 200f);
                    buttonGo.transform.SetSiblingIndex(daily.GetSiblingIndex());
                }
                else
                {
                    rect.anchorMin = new Vector2(0f, 0.5f);
                    rect.anchorMax = new Vector2(0f, 0.5f);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = new Vector2(100f, 120f);
                    rect.sizeDelta = new Vector2(170f, 170f);
                }

                var img = buttonGo.GetComponent<Image>();
                img.color = Color.white;
                img.preserveAspect = true;
                Sprite passIcon = FindSprite("Golden Crown Ticket Badge");
                if (passIcon != null)
                {
                    img.sprite = passIcon;
                    img.type = Image.Type.Simple;
                }
                else if (rounded != null)
                {
                    img.sprite = rounded;
                    img.type = Image.Type.Sliced;
                }

                Undo.RegisterCreatedObjectUndo(buttonGo, "Create CubePassButton");
                buttonTr = buttonGo.transform;
            }

            var passBtn = buttonTr.GetComponent<CubePassButton>();
            if (passBtn == null)
                passBtn = Undo.AddComponent<CubePassButton>(buttonTr.gameObject);

            // Panel
            Transform panelTr = FindNamed(canvas.transform, PanelName);
            CubePassPanel panel;
            if (panelTr == null)
            {
                panel = BuildPanel(canvas.transform, cardSprite, rounded, headerSprite, coin, hammer, freeze, gem, chest, claimCheck);
                panelTr = panel.transform;
                Undo.RegisterCreatedObjectUndo(panel.gameObject, "Create CubePassPanel");
            }
            else
            {
                panel = panelTr.GetComponent<CubePassPanel>();
                if (panel == null)
                    panel = Undo.AddComponent<CubePassPanel>(panelTr.gameObject);
            }

            ApplyHeaderSettings(panelTr, headerSprite);

            SerializedObject soBtn = new SerializedObject(passBtn);
            soBtn.FindProperty("targetPanel").objectReferenceValue = panel;
            soBtn.ApplyModifiedPropertiesWithoutUndo();

            WirePanelSprites(panel, coin, hammer, freeze, gem, chest);

            var cg = panel.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                EditorUtility.SetDirty(cg);
            }

            EditorUtility.SetDirty(buttonTr.gameObject);
            EditorUtility.SetDirty(panel.gameObject);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
            if (selectCreated)
                Selection.activeGameObject = panel.gameObject;
            if (log)
                Debug.Log("<color=green>[CubePass] Button + panel ready in Menu hierarchy. Save the scene — runtime will not rebuild it.</color>");
        }

        private static void WirePanelSprites(CubePassPanel panel, Sprite coin, Sprite hammer, Sprite freeze, Sprite gem, Sprite chest)
        {
            SerializedObject so = new SerializedObject(panel);
            if (so.FindProperty("coinSprite").objectReferenceValue == null)
                so.FindProperty("coinSprite").objectReferenceValue = coin;
            // Always refresh hammer — keep LEGO Brick-Built Hammer Render in sync.
            if (hammer != null)
                so.FindProperty("hammerSprite").objectReferenceValue = hammer;
            if (so.FindProperty("freezeSprite").objectReferenceValue == null)
                so.FindProperty("freezeSprite").objectReferenceValue = freeze;
            so.FindProperty("gemSprite").objectReferenceValue = gem;
            if (so.FindProperty("chestSprite").objectReferenceValue == null)
                so.FindProperty("chestSprite").objectReferenceValue = chest;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Header banner: top-stretch, Left/Right 90, Pos Y 20, Height 210,
        /// sprite UI-pack_Sprite_1_53, white, Simple, raycast + maskable.
        /// Returns true if anything changed.
        /// </summary>
        private static bool ApplyHeaderSettings(Transform panelRoot, Sprite headerSprite)
        {
            if (panelRoot == null) return false;

            Transform card = FindNamed(panelRoot, "Card") ?? FindNamedDeep(panelRoot, "Card") ?? panelRoot;
            Transform headerTr = FindNamed(card, "Header") ?? FindNamedDeep(panelRoot, "Header");
            if (headerTr == null) return false;

            var headerRt = headerTr as RectTransform ?? headerTr.GetComponent<RectTransform>();
            if (headerRt == null) return false;

            Vector2 targetAnchorMin = new Vector2(0f, 1f);
            Vector2 targetAnchorMax = new Vector2(1f, 1f);
            Vector2 targetPivot = new Vector2(0.5f, 1f);
            Vector2 targetPos = new Vector2(0f, 20f);
            // Left 90 + Right 90 under horizontal stretch → sizeDelta.x = -180
            Vector2 targetSize = new Vector2(-180f, 210f);

            bool changed = false;
            if (headerRt.anchorMin != targetAnchorMin
                || headerRt.anchorMax != targetAnchorMax
                || headerRt.pivot != targetPivot
                || headerRt.anchoredPosition != targetPos
                || headerRt.sizeDelta != targetSize
                || headerRt.localRotation != Quaternion.identity
                || headerRt.localScale != Vector3.one)
            {
                Undo.RecordObject(headerRt, "CubePass Header layout");
                headerRt.anchorMin = targetAnchorMin;
                headerRt.anchorMax = targetAnchorMax;
                headerRt.pivot = targetPivot;
                headerRt.anchoredPosition = targetPos;
                headerRt.sizeDelta = targetSize;
                headerRt.localRotation = Quaternion.identity;
                headerRt.localScale = Vector3.one;
                EditorUtility.SetDirty(headerRt);
                changed = true;
            }

            var headerImg = headerTr.GetComponent<Image>();
            if (headerImg == null)
            {
                headerImg = Undo.AddComponent<Image>(headerTr.gameObject);
                changed = true;
            }

            bool imageNeedsUpdate =
                (headerSprite != null && headerImg.sprite != headerSprite)
                || headerImg.color != Color.white
                || headerImg.material != null
                || !headerImg.raycastTarget
                || !headerImg.maskable
                || headerImg.type != Image.Type.Simple
                || headerImg.useSpriteMesh
                || headerImg.preserveAspect;

            if (imageNeedsUpdate)
            {
                Undo.RecordObject(headerImg, "CubePass Header image");
                if (headerSprite != null)
                    headerImg.sprite = headerSprite;
                headerImg.color = Color.white;
                headerImg.material = null;
                headerImg.raycastTarget = true;
                headerImg.maskable = true;
                headerImg.type = Image.Type.Simple;
                headerImg.useSpriteMesh = false;
                headerImg.preserveAspect = false;
                EditorUtility.SetDirty(headerImg);
                changed = true;
            }

            return changed;
        }

        private static CubePassPanel BuildPanel(
            Transform canvas,
            Sprite cardSprite,
            Sprite rounded,
            Sprite headerSprite,
            Sprite coin,
            Sprite hammer,
            Sprite freeze,
            Sprite gem,
            Sprite chest,
            Sprite claimCheck)
        {
            var root = new GameObject(PanelName, typeof(RectTransform), typeof(CanvasGroup), typeof(CubePassPanel));
            root.transform.SetParent(canvas, false);
            Stretch(root.GetComponent<RectTransform>());
            var cg = root.GetComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.blocksRaycasts = true;

            // Backdrop
            var backdrop = CreateUi("Backdrop", root.transform);
            Stretch(backdrop.GetComponent<RectTransform>());
            var backdropImg = backdrop.AddComponent<Image>();
            backdropImg.color = new Color(0.92f, 0.94f, 0.98f, 0.55f);
            var backdropBtn = backdrop.AddComponent<Button>();
            backdropBtn.targetGraphic = backdropImg;
            backdropBtn.transition = Selectable.Transition.None;

            // Card
            var card = CreateUi("Card", root.transform);
            var cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(980f, 1480f);
            cardRect.anchoredPosition = Vector2.zero;
            var cardImg = card.AddComponent<Image>();
            cardImg.color = Color.white;
            if (cardSprite != null)
            {
                cardImg.sprite = cardSprite;
                cardImg.type = Image.Type.Simple;
            }
            else if (rounded != null)
            {
                cardImg.sprite = rounded;
                cardImg.type = Image.Type.Sliced;
            }

            // Header banner (Left/Right 90, Pos Y 20, Height 210, UI-pack_Sprite_1_53)
            var header = CreateUi("Header", card.transform);
            header.AddComponent<Image>();
            ApplyHeaderSettings(root.transform, headerSprite);

            var title = CreateLabel(header.transform, "Title", "CUBE PASS", 52f, new Vector2(0f, 0f), new Vector2(600f, 64f));
            title.color = Color.white;
            ApplyTitleFont(title);

            var season = CreateLabel(header.transform, "SeasonTimer", "SEASON ENDS IN: 30d 0h", 24f, new Vector2(0f, -110f), new Vector2(700f, 40f));
            season.color = new Color(1f, 1f, 1f, 0.95f);

            // Progress row
            var progressRow = CreateUi("ProgressRow", card.transform);
            var progRt = progressRow.GetComponent<RectTransform>();
            progRt.anchorMin = new Vector2(0f, 1f);
            progRt.anchorMax = new Vector2(1f, 1f);
            progRt.pivot = new Vector2(0.5f, 1f);
            progRt.anchoredPosition = new Vector2(0f, -230f);
            progRt.sizeDelta = new Vector2(-100f, 110f);

            var stepBadge = CreateUi("ProgressStepBadge", progressRow.transform);
            var stepBadgeRt = stepBadge.GetComponent<RectTransform>();
            stepBadgeRt.anchorMin = new Vector2(0f, 0.5f);
            stepBadgeRt.anchorMax = new Vector2(0f, 0.5f);
            stepBadgeRt.pivot = new Vector2(0.5f, 0.5f);
            stepBadgeRt.anchoredPosition = new Vector2(70f, 0f);
            stepBadgeRt.sizeDelta = new Vector2(78f, 78f);
            var stepBadgeImg = stepBadge.AddComponent<Image>();
            stepBadgeImg.color = new Color(0.35f, 0.85f, 0.45f, 1f);
            if (rounded != null)
            {
                stepBadgeImg.sprite = rounded;
                stepBadgeImg.type = Image.Type.Sliced;
            }
            var stepNum = CreateLabel(stepBadge.transform, "ProgressStepText", "1", 36f, Vector2.zero, new Vector2(78f, 78f));
            stepNum.color = Color.white;

            var barTrack = CreateUi("ProgressTrack", progressRow.transform);
            var barTrackRt = barTrack.GetComponent<RectTransform>();
            barTrackRt.anchorMin = new Vector2(0f, 0.5f);
            barTrackRt.anchorMax = new Vector2(0f, 0.5f);
            barTrackRt.pivot = new Vector2(0f, 0.5f);
            barTrackRt.anchoredPosition = new Vector2(130f, -8f);
            barTrackRt.sizeDelta = new Vector2(320f, 28f);
            var trackImg = barTrack.AddComponent<Image>();
            trackImg.color = new Color(0.82f, 0.88f, 0.95f, 1f);
            if (rounded != null)
            {
                trackImg.sprite = rounded;
                trackImg.type = Image.Type.Sliced;
            }

            var barFill = CreateUi("ProgressFill", barTrack.transform);
            Stretch(barFill.GetComponent<RectTransform>());
            var fillImg = barFill.AddComponent<Image>();
            fillImg.color = new Color(0.25f, 0.7f, 1f, 1f);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;
            if (rounded != null)
            {
                fillImg.sprite = rounded;
            }

            var frac = CreateLabel(progressRow.transform, "ProgressFraction", "0 / 2", 26f, new Vector2(290f, 28f), new Vector2(200f, 36f));
            frac.color = Color.white;
            var fracRt = frac.rectTransform;
            fracRt.anchorMin = new Vector2(0f, 0.5f);
            fracRt.anchorMax = new Vector2(0f, 0.5f);
            fracRt.pivot = new Vector2(0.5f, 0.5f);

            var buyRoot = CreateUi("BuyPassButtonRoot", progressRow.transform);
            var buyRootRt = buyRoot.GetComponent<RectTransform>();
            buyRootRt.anchorMin = new Vector2(1f, 0.5f);
            buyRootRt.anchorMax = new Vector2(1f, 0.5f);
            buyRootRt.pivot = new Vector2(1f, 0.5f);
            buyRootRt.anchoredPosition = new Vector2(-40f, 0f);
            buyRootRt.sizeDelta = new Vector2(360f, 88f);

            var buy = CreateUi("BuyPassButton", buyRoot.transform);
            Stretch(buy.GetComponent<RectTransform>());
            var buyImg = buy.AddComponent<Image>();
            buyImg.color = new Color(1f, 0.86f, 0.2f, 1f);
            if (rounded != null)
            {
                buyImg.sprite = rounded;
                buyImg.type = Image.Type.Sliced;
            }
            var buyBtn = buy.AddComponent<Button>();
            buyBtn.targetGraphic = buyImg;
            var buyLabel = CreateLabel(buy.transform, "Label", "Cube Pass", 26f, Vector2.zero, new Vector2(340f, 80f));
            buyLabel.color = new Color(0.25f, 0.18f, 0.05f, 1f);

            // Column headers
            var cols = CreateUi("ColumnsHeader", card.transform);
            var colsRt = cols.GetComponent<RectTransform>();
            colsRt.anchorMin = new Vector2(0f, 1f);
            colsRt.anchorMax = new Vector2(1f, 1f);
            colsRt.pivot = new Vector2(0.5f, 1f);
            colsRt.anchoredPosition = new Vector2(0f, -350f);
            colsRt.sizeDelta = new Vector2(-40f, 56f);

            var freeHdr = CreateLabel(cols.transform, "FreeHeader", "FREE", 30f, new Vector2(-280f, 0f), new Vector2(240f, 50f));
            freeHdr.color = new Color(1f, 0.55f, 0.2f, 1f);
            var premHdr = CreateLabel(cols.transform, "PremiumHeader", "Cube Pass", 30f, new Vector2(280f, 0f), new Vector2(280f, 50f));
            premHdr.color = new Color(0.55f, 0.35f, 0.95f, 1f);

            // Scroll
            var scrollGo = CreateUi("ScrollView", card.transform);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(20f, 160f);
            scrollRt.offsetMax = new Vector2(-20f, -420f);
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.inertia = true;
            scroll.decelerationRate = 0.135f;
            scroll.scrollSensitivity = 45f;

            var viewport = CreateUi("Viewport", scrollGo.transform);
            Stretch(viewport.GetComponent<RectTransform>());
            var vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.01f);
            var mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var content = CreateUi("Content", viewport.transform);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, CubePassCatalog.StepCount * 170f);

            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 56);
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = contentRt;

            var panel = root.GetComponent<CubePassPanel>();
            var slots = new CubePassStepSlot[CubePassCatalog.StepCount];

            for (int i = 0; i < CubePassCatalog.StepCount; i++)
            {
                slots[i] = BuildStepRow(content.transform, i + 1, rounded, coin, hammer, freeze, gem, chest, claimCheck);
            }

            // Wire serialized refs
            SerializedObject so = new SerializedObject(panel);
            so.FindProperty("canvasGroup").objectReferenceValue = cg;
            so.FindProperty("cardRect").objectReferenceValue = cardRect;
            so.FindProperty("scrollRect").objectReferenceValue = scroll;
            so.FindProperty("closeButton").objectReferenceValue = null;
            so.FindProperty("backdropButton").objectReferenceValue = backdropBtn;
            so.FindProperty("buyPassButton").objectReferenceValue = buyBtn;
            so.FindProperty("seasonTimerText").objectReferenceValue = season;
            so.FindProperty("progressFractionText").objectReferenceValue = frac;
            so.FindProperty("progressStepText").objectReferenceValue = stepNum;
            so.FindProperty("progressFill").objectReferenceValue = fillImg;
            so.FindProperty("buyPassButtonRoot").objectReferenceValue = buyRoot;
            so.FindProperty("coinSprite").objectReferenceValue = coin;
            so.FindProperty("gemSprite").objectReferenceValue = gem;
            so.FindProperty("hammerSprite").objectReferenceValue = hammer;
            so.FindProperty("freezeSprite").objectReferenceValue = freeze;
            so.FindProperty("chestSprite").objectReferenceValue = chest;

            SerializedProperty stepsProp = so.FindProperty("steps");
            stepsProp.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++)
            {
                SerializedProperty el = stepsProp.GetArrayElementAtIndex(i);
                CubePassStepSlot s = slots[i];
                el.FindPropertyRelative("root").objectReferenceValue = s.root;
                el.FindPropertyRelative("stepNumberText").objectReferenceValue = s.stepNumberText;
                el.FindPropertyRelative("stepBadgeBg").objectReferenceValue = s.stepBadgeBg;
                el.FindPropertyRelative("freeButton").objectReferenceValue = s.freeButton;
                el.FindPropertyRelative("freeBg").objectReferenceValue = s.freeBg;
                AssignArray(el.FindPropertyRelative("freeIcons"), s.freeIcons);
                AssignArray(el.FindPropertyRelative("freeAmountLabels"), s.freeAmountLabels);
                el.FindPropertyRelative("freeClaimedOverlay").objectReferenceValue = s.freeClaimedOverlay;
                el.FindPropertyRelative("freeReadyBadge").objectReferenceValue = s.freeReadyBadge;
                el.FindPropertyRelative("premiumButton").objectReferenceValue = s.premiumButton;
                el.FindPropertyRelative("premiumBg").objectReferenceValue = s.premiumBg;
                AssignArray(el.FindPropertyRelative("premiumIcons"), s.premiumIcons);
                AssignArray(el.FindPropertyRelative("premiumAmountLabels"), s.premiumAmountLabels);
                el.FindPropertyRelative("premiumClaimedOverlay").objectReferenceValue = s.premiumClaimedOverlay;
                el.FindPropertyRelative("premiumLockOverlay").objectReferenceValue = s.premiumLockOverlay;
                el.FindPropertyRelative("premiumChestLabel").objectReferenceValue = s.premiumChestLabel;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        private static CubePassStepSlot BuildStepRow(
            Transform content,
            int stepIndex,
            Sprite rounded,
            Sprite coin,
            Sprite hammer,
            Sprite freeze,
            Sprite gem,
            Sprite chest,
            Sprite claimCheck)
        {
            var def = CubePassCatalog.GetStep(stepIndex);

            var row = CreateUi($"StepRow_{stepIndex:00}", content);
            var rowRt = row.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, 156f);
            var le = row.AddComponent<LayoutElement>();
            le.minHeight = 156f;
            le.preferredHeight = 156f;

            // Soft free-column wash (light orange lane)
            var freeLane = CreateUi("FreeLane", row.transform);
            var freeLaneRt = freeLane.GetComponent<RectTransform>();
            freeLaneRt.anchorMin = new Vector2(0f, 0f);
            freeLaneRt.anchorMax = new Vector2(0.46f, 1f);
            freeLaneRt.offsetMin = Vector2.zero;
            freeLaneRt.offsetMax = Vector2.zero;
            var freeLaneImg = freeLane.AddComponent<Image>();
            freeLaneImg.color = new Color(1f, 0.78f, 0.52f, 0.55f);
            freeLaneImg.raycastTarget = false;

            var premLane = CreateUi("PremiumLane", row.transform);
            var premLaneRt = premLane.GetComponent<RectTransform>();
            premLaneRt.anchorMin = new Vector2(0.54f, 0f);
            premLaneRt.anchorMax = new Vector2(1f, 1f);
            premLaneRt.offsetMin = Vector2.zero;
            premLaneRt.offsetMax = Vector2.zero;
            var premLaneImg = premLane.AddComponent<Image>();
            premLaneImg.color = new Color(0.72f, 0.62f, 0.95f, 0.45f);
            premLaneImg.raycastTarget = false;

            // Free column bg
            var freeCol = CreateUi("FreeSlot", row.transform);
            var freeRt = freeCol.GetComponent<RectTransform>();
            freeRt.anchorMin = new Vector2(0f, 0f);
            freeRt.anchorMax = new Vector2(0.42f, 1f);
            freeRt.offsetMin = new Vector2(8f, 6f);
            freeRt.offsetMax = new Vector2(-8f, -6f);
            var freeBg = freeCol.AddComponent<Image>();
            freeBg.color = new Color(0.40f, 0.78f, 1f, 1f);
            if (rounded != null)
            {
                freeBg.sprite = rounded;
                freeBg.type = Image.Type.Sliced;
            }
            var freeBtn = freeCol.AddComponent<Button>();
            freeBtn.targetGraphic = freeBg;
            freeBtn.transition = Selectable.Transition.None;

            var freeIcons = new Image[3];
            var freeLabels = new TMP_Text[3];
            BuildRewardIcons(freeCol.transform, def.freeRewards, false, rounded, coin, hammer, freeze, gem, chest, freeIcons, freeLabels);

            var freeClaimed = CreateClaimedOverlay(freeCol.transform, claimCheck);
            freeClaimed.SetActive(false);
            var freeReady = CreateOverlay(freeCol.transform, "ReadyBadge", new Color(0.2f, 0.9f, 0.4f, 0.0f), "FREE");
            var readyLabel = freeReady.GetComponentInChildren<TMP_Text>();
            if (readyLabel != null)
            {
                readyLabel.fontSize = 22f;
                readyLabel.color = new Color(0.15f, 0.85f, 0.35f, 1f);
            }
            var readyRt = freeReady.GetComponent<RectTransform>();
            readyRt.anchorMin = new Vector2(0f, 0f);
            readyRt.anchorMax = new Vector2(1f, 0f);
            readyRt.pivot = new Vector2(0.5f, 0f);
            readyRt.anchoredPosition = new Vector2(0f, 4f);
            readyRt.sizeDelta = new Vector2(0f, 28f);
            freeReady.SetActive(false);

            // Center badge
            var badge = CreateUi("StepBadge", row.transform);
            var badgeRt = badge.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.5f, 0.5f);
            badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
            badgeRt.pivot = new Vector2(0.5f, 0.5f);
            badgeRt.anchoredPosition = Vector2.zero;
            badgeRt.sizeDelta = new Vector2(64f, 64f);
            var badgeBg = badge.AddComponent<Image>();
            badgeBg.color = new Color(0.92f, 0.22f, 0.22f, 1f);
            if (rounded != null)
            {
                badgeBg.sprite = rounded;
                badgeBg.type = Image.Type.Sliced;
            }
            var badgeText = CreateLabel(badge.transform, "StepNumber", stepIndex.ToString(), 30f, Vector2.zero, new Vector2(64f, 64f));
            badgeText.color = Color.white;

            // Premium column
            var premCol = CreateUi("PremiumSlot", row.transform);
            var premRt = premCol.GetComponent<RectTransform>();
            premRt.anchorMin = new Vector2(0.58f, 0f);
            premRt.anchorMax = new Vector2(1f, 1f);
            premRt.offsetMin = new Vector2(8f, 6f);
            premRt.offsetMax = new Vector2(-8f, -6f);
            var premBg = premCol.AddComponent<Image>();
            premBg.color = new Color(1f, 0.88f, 0.28f, 1f);
            if (rounded != null)
            {
                premBg.sprite = rounded;
                premBg.type = Image.Type.Sliced;
            }
            var premBtn = premCol.AddComponent<Button>();
            premBtn.targetGraphic = premBg;
            premBtn.transition = Selectable.Transition.None;

            var premIcons = new Image[4];
            var premLabels = new TMP_Text[4];
            BuildRewardIcons(premCol.transform, def.premiumRewards, def.isChest, rounded, coin, hammer, freeze, gem, chest, premIcons, premLabels);

            var chestLabelGo = CreateUi("ChestLabel", premCol.transform);
            var chestLabelRt = chestLabelGo.GetComponent<RectTransform>();
            chestLabelRt.anchorMin = new Vector2(0f, 0f);
            chestLabelRt.anchorMax = new Vector2(1f, 0f);
            chestLabelRt.pivot = new Vector2(0.5f, 0f);
            chestLabelRt.anchoredPosition = new Vector2(0f, 6f);
            chestLabelRt.sizeDelta = new Vector2(0f, 30f);
            var chestTmp = chestLabelGo.AddComponent<TextMeshProUGUI>();
            ApplyFont(chestTmp);
            chestTmp.text = "SUPER BOX";
            chestTmp.fontSize = 20f;
            chestTmp.fontStyle = FontStyles.Bold;
            chestTmp.alignment = TextAlignmentOptions.Center;
            chestTmp.color = new Color(0.35f, 0.2f, 0.55f, 1f);
            chestTmp.raycastTarget = false;
            chestLabelGo.SetActive(def.isChest);

            var premClaimed = CreateClaimedOverlay(premCol.transform, claimCheck);
            premClaimed.SetActive(false);
            var premLock = CreateUi("LockOverlay", premCol.transform);
            Stretch(premLock.GetComponent<RectTransform>());
            var premLockImg = premLock.AddComponent<Image>();
            premLockImg.color = new Color(0f, 0f, 0f, 0.28f);
            premLockImg.raycastTarget = false;

            return new CubePassStepSlot
            {
                root = rowRt,
                stepNumberText = badgeText,
                stepBadgeBg = badgeBg,
                freeButton = freeBtn,
                freeBg = freeBg,
                freeIcons = freeIcons,
                freeAmountLabels = freeLabels,
                freeClaimedOverlay = freeClaimed,
                freeReadyBadge = freeReady,
                premiumButton = premBtn,
                premiumBg = premBg,
                premiumIcons = premIcons,
                premiumAmountLabels = premLabels,
                premiumClaimedOverlay = premClaimed,
                premiumLockOverlay = premLock,
                premiumChestLabel = chestLabelGo
            };
        }

        private static void BuildRewardIcons(
            Transform parent,
            CubePassRewardItem[] rewards,
            bool isChest,
            Sprite rounded,
            Sprite coin,
            Sprite hammer,
            Sprite freeze,
            Sprite gem,
            Sprite chest,
            Image[] iconsOut,
            TMP_Text[] labelsOut)
        {
            int count = isChest ? 1 : (rewards != null ? Mathf.Min(rewards.Length, iconsOut.Length) : 0);
            float spacing = 70f;
            float startX = -((count - 1) * spacing) * 0.5f;

            for (int i = 0; i < iconsOut.Length; i++)
            {
                var iconGo = CreateUi($"Icon_{i}", parent);
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.55f);
                iconRt.anchorMax = new Vector2(0.5f, 0.55f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.sizeDelta = isChest ? new Vector2(92f, 92f) : new Vector2(56f, 56f);
                iconRt.anchoredPosition = new Vector2(startX + i * spacing, 8f);
                var img = iconGo.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                iconsOut[i] = img;

                var amtGo = CreateUi($"Amount_{i}", parent);
                var amtRt = amtGo.GetComponent<RectTransform>();
                amtRt.anchorMin = new Vector2(0.5f, 0.55f);
                amtRt.anchorMax = new Vector2(0.5f, 0.55f);
                amtRt.pivot = new Vector2(0.5f, 0.5f);
                amtRt.sizeDelta = new Vector2(70f, 28f);
                amtRt.anchoredPosition = new Vector2(startX + i * spacing, -36f);
                var tmp = amtGo.AddComponent<TextMeshProUGUI>();
                ApplyFont(tmp);
                tmp.fontSize = 22f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(0.15f, 0.2f, 0.28f, 1f);
                tmp.raycastTarget = false;
                labelsOut[i] = tmp;

                bool on = i < count;
                iconGo.SetActive(on);
                amtGo.SetActive(on && !isChest);

                if (!on) continue;

                if (isChest)
                {
                    img.sprite = chest != null ? chest : coin;
                }
                else
                {
                    img.sprite = SpriteFor(rewards[i].kind, coin, gem, hammer, freeze);
                    tmp.text = FormatAmount(rewards[i]);
                }
            }
        }

        private static Sprite SpriteFor(CubePassRewardKind kind, Sprite coin, Sprite gem, Sprite hammer, Sprite freeze)
        {
            return kind switch
            {
                CubePassRewardKind.Coins => coin,
                CubePassRewardKind.Gems => gem,
                CubePassRewardKind.Hammer => hammer,
                CubePassRewardKind.Freeze => freeze,
                _ => coin
            };
        }

        private static string FormatAmount(CubePassRewardItem item)
        {
            return item.kind switch
            {
                CubePassRewardKind.Coins => item.amount >= 1000 ? $"{item.amount / 1000f:0.#}k" : item.amount.ToString(),
                CubePassRewardKind.Gems => item.amount.ToString(),
                _ => $"x{item.amount}"
            };
        }

        private static GameObject CreateOverlay(Transform parent, string name, Color color, string text)
        {
            var go = CreateUi(name, parent);
            Stretch(go.GetComponent<RectTransform>());
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var label = CreateLabel(go.transform, "Text", text, 40f, Vector2.zero, new Vector2(120f, 60f));
            label.color = Color.white;
            return go;
        }

        private static GameObject CreateClaimedOverlay(Transform parent, Sprite checkSprite)
        {
            var go = CreateUi("ClaimedOverlay", parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(72f, 72f);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.color = Color.white;
            if (checkSprite != null)
                img.sprite = checkSprite;
            return go;
        }

        private static void AssignArray(SerializedProperty prop, Object[] values)
        {
            if (prop == null) return;
            prop.arraySize = values != null ? values.Length : 0;
            if (values == null) return;
            for (int i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static GameObject CreateUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string name, string text, float size, Vector2 pos, Vector2 sizeDelta)
        {
            var go = CreateUi(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            ApplyFont(tmp);
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ApplyFont(TMP_Text tmp)
        {
            if (tmp == null) return;
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/rimouski sb SDF");
#if UNITY_EDITOR
            if (font == null)
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/rimouski sb SDF.asset");
#endif
            if (font != null) tmp.font = font;
        }

        private static void ApplyTitleFont(TMP_Text tmp)
        {
            if (tmp == null) return;
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Player2FreeRegular-6ROG1 SDF");
#if UNITY_EDITOR
            if (font == null)
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Player2FreeRegular-6ROG1 SDF.asset");
#endif
            if (font != null) tmp.font = font;
        }

        private static Sprite FindSprite(string nameHint)
        {
            string[] guids = AssetDatabase.FindAssets($"{nameHint} t:Sprite");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int s = 0; s < sprites.Length; s++)
                {
                    if (sprites[s] is Sprite sp && sp.name.IndexOf(nameHint, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return sp;
                }

                var direct = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (direct != null) return direct;
            }

            // Atlas sub-sprite search
            string[] atlasQueries = { "UI-pack_Sprite_1 t:Texture2D", "UI-pack_Sprite_2 t:Texture2D" };
            for (int q = 0; q < atlasQueries.Length; q++)
            {
                guids = AssetDatabase.FindAssets(atlasQueries[q]);
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    var all = AssetDatabase.LoadAllAssetsAtPath(path);
                    for (int s = 0; s < all.Length; s++)
                    {
                        if (all[s] is Sprite sp && sp.name == nameHint)
                            return sp;
                    }
                }
            }

            return null;
        }

        private static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == name) return c;
            }
            return null;
        }

        private static Transform FindNamedDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindNamedDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
