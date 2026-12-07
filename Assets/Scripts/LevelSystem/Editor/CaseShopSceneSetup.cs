#if UNITY_EDITOR
using LegoPuzzle.Runtime;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Builds the Case Shop (menu button + shop panel + opening stage) ONCE as ordinary objects in the
    /// Menu scene (Edit Mode only). The game never creates this UI at runtime — everything can be
    /// moved / restyled by hand in the scene afterwards.
    /// </summary>
    [InitializeOnLoad]
    public static class CaseShopSceneSetup
    {
        private const string ButtonName = "CaseShopButton";
        private const string PanelName = "CaseShopPanel";
        private const string MenuScenePath = "Assets/Scenes/Menu.unity";

        private const string SpriteDir = "Assets/Sprites/CaseShop/";
        private const string ChestDir = "Assets/Sprites/Chest/";
        private const string UiKit1 = "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_1.png";
        private const string BadgePath = "Assets/Sprites/Icon/Glossy Treasure Chest Reward Badge.png";
        private const string OutlineMatPath = SpriteDir + "CaseShopTextOutline.mat";

        // ---- palette ----
        private static readonly Color Cream = new Color(1f, 0.93f, 0.68f, 1f);
        private static readonly Color DarkText = new Color(0.13f, 0.2f, 0.32f, 1f);
        private static readonly Color Green = new Color(0.22f, 0.78f, 0.32f, 1f);
        private static readonly Color Orange = new Color(1f, 0.55f, 0.15f, 1f);
        private static readonly Color Gold = new Color(1f, 0.76f, 0.14f, 1f);
        private static readonly Color Blue = new Color(0.25f, 0.55f, 0.95f, 1f);

        // ---- shared assets for one build ----
        private static Sprite sPanel, sRing, sButton, sPill, sGlow, sRays, sStar;
        private static Sprite sCoin, sAd, sClose;
        private static Sprite sHammer, sFreeze, sHint;
        private static Sprite sSilverClosed, sSilverOpen, sGoldClosed, sGoldOpen;
        private static TMP_FontAsset sFont;
        private static Material sOutlineMat;

        static CaseShopSceneSetup()
        {
            EditorApplication.delayCall += EnsureDelay;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += EnsureDelay;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            EditorApplication.delayCall += EnsureDelay;
        }

        private static void EnsureDelay()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += EnsureDelay;
                return;
            }

            EnsureInActiveMenuScene(false);
        }

        // ------------------------------------------------------------------ menu items

        [MenuItem("LEGO/Create Case Shop (Menu scene)")]
        public static void CreateFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogWarning("[CaseShop] Cannot edit scene during Play Mode.");
                return;
            }

            if (!EnsureMenuSceneIsActive()) return;
            EnsureInActiveMenuScene(true);
        }

        [MenuItem("LEGO/Rebuild Case Shop (Menu scene) - overwrites manual edits")]
        public static void RebuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                Debug.LogWarning("[CaseShop] Cannot edit scene during Play Mode.");
                return;
            }

            if (!EnsureMenuSceneIsActive()) return;

            Canvas canvas = FindMenuCanvas();
            if (canvas != null)
            {
                Transform panel = FindNamed(canvas.transform, PanelName);
                if (panel != null) Object.DestroyImmediate(panel.gameObject);
                Transform btn = FindNamed(canvas.transform, ButtonName);
                if (btn != null) Object.DestroyImmediate(btn.gameObject);
            }

            EnsureInActiveMenuScene(true);
        }

        /// <summary>Batch / CI: open Menu, build the Case Shop if missing, save scene.</summary>
        public static void BakeCaseShopIntoMenuScene()
        {
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            EnsureInActiveMenuScene(false);
        }

        private static bool EnsureMenuSceneIsActive()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path == MenuScenePath) return true;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            return true;
        }

        // ------------------------------------------------------------------ ensure

        private static void EnsureInActiveMenuScene(bool log)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded) return;
            if (scene.path != MenuScenePath) return;

            Canvas canvas = FindMenuCanvas();
            if (canvas == null)
            {
                if (log) Debug.LogWarning("[CaseShop] No Canvas found in Menu scene.");
                return;
            }

            bool panelPresent = FindNamed(canvas.transform, PanelName) != null
                                && Object.FindAnyObjectByType<CaseShopPanel>(FindObjectsInactive.Include) != null;
            bool buttonPresent = FindNamed(canvas.transform, ButtonName) != null
                                 && Object.FindAnyObjectByType<CaseShopButton>(FindObjectsInactive.Include) != null;
            if (panelPresent && buttonPresent) return;

            if (!LoadAssets())
            {
                if (log) Debug.LogWarning("[CaseShop] Required sprites are not imported yet. Run LEGO > Create Case Shop (Menu scene) again.");
                return;
            }

            CaseShopPanel panel;
            Transform panelTr = FindNamed(canvas.transform, PanelName);
            if (panelTr != null && panelPresent)
            {
                panel = panelTr.GetComponent<CaseShopPanel>();
            }
            else
            {
                if (panelTr != null) Object.DestroyImmediate(panelTr.gameObject);
                panel = BuildPanel(canvas.transform);
                Undo.RegisterCreatedObjectUndo(panel.gameObject, "Create CaseShopPanel");
            }

            if (!buttonPresent)
            {
                Transform oldBtn = FindNamed(canvas.transform, ButtonName);
                if (oldBtn != null) Object.DestroyImmediate(oldBtn.gameObject);
                BuildMenuButton(canvas.transform, panel);
            }

            // Panel stays inactive in the saved scene (opened by the menu button).
            panel.gameObject.SetActive(false);

            EditorUtility.SetDirty(panel.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("<color=green>[CaseShop] Case Shop button + panel created in Menu scene and the scene was saved.</color>");
        }

        private static Canvas FindMenuCanvas()
        {
            Canvas best = null;
            Canvas[] all = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Canvas c = all[i];
                if (c == null || !c.isRootCanvas || c.name.Contains("Dev")) continue;
                if (c.name == "Canvas") return c;
                if (best == null) best = c;
            }

            return best;
        }

        // ------------------------------------------------------------------ assets

        private static bool LoadAssets()
        {
            AssetDatabase.Refresh();

            sPanel = LoadSprite(SpriteDir + "cs_panel.png");
            sRing = LoadSprite(SpriteDir + "cs_ring.png");
            sButton = LoadSprite(SpriteDir + "cs_button.png");
            sPill = LoadSprite(SpriteDir + "cs_pill.png");
            sGlow = LoadSprite(SpriteDir + "cs_glow.png");
            sRays = LoadSprite(SpriteDir + "cs_rays.png");
            sStar = LoadSprite(SpriteDir + "cs_star.png");

            sCoin = LoadSprite("Assets/Sprites/Golden LEGO-Style Coin Icon.png")
                    ?? LoadKitSprite("UI-pack_Sprite_1_16");
            sAd = LoadKitSprite("UI-pack_Sprite_1_61");
            sClose = LoadKitSprite("UI-pack_Sprite_1_79");

            sHammer = LoadSprite("Assets/Sprites/LEGO Brick-Built Hammer Render.png")
                      ?? LoadSprite("Assets/Sprites/Busters/image-removebg-preview.png");
            sFreeze = LoadSprite("Assets/Sprites/Busters/LEGO Ice Crystal with Golden Core.png");
            sHint = LoadSprite("Assets/Sprites/Busters/Glowing LEGO Amber Lightbulb.png");

            sSilverClosed = LoadSprite(ChestDir + "LEGO-Style Treasure Chest Cutout.png");
            sSilverOpen = LoadSprite(ChestDir + "LEGO-Style Silver and Brown Treasure Chest.png");
            sGoldClosed = LoadSprite(ChestDir + "Mirrored LEGO-Style Treasure Chest-Photoroom.png");
            sGoldOpen = LoadSprite(ChestDir + "Open LEGO Treasure Chest.png");

            sFont = Resources.Load<TMP_FontAsset>("Fonts/rimouski sb SDF")
                    ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/rimouski sb SDF.asset");
            sOutlineMat = GetOrCreateOutlineMaterial();

            bool ok = true;
            ok &= Require(sPanel, "cs_panel");
            ok &= Require(sRing, "cs_ring");
            ok &= Require(sButton, "cs_button");
            ok &= Require(sPill, "cs_pill");
            ok &= Require(sGlow, "cs_glow");
            ok &= Require(sRays, "cs_rays");
            ok &= Require(sStar, "cs_star");
            ok &= Require(sSilverClosed, "silver closed chest");
            ok &= Require(sSilverOpen, "silver open chest");
            ok &= Require(sGoldClosed, "gold closed chest");
            ok &= Require(sGoldOpen, "gold open chest");
            return ok;
        }

        private static bool Require(Object asset, string label)
        {
            if (asset != null) return true;
            Debug.LogWarning($"[CaseShop] Missing asset: {label}");
            return false;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;

            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
                if (all[i] is Sprite sp) return sp;
            return null;
        }

        private static Sprite LoadKitSprite(string spriteName)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(UiKit1);
            for (int i = 0; i < all.Length; i++)
                if (all[i] is Sprite sp && sp.name == spriteName) return sp;
            return null;
        }

        private static Material GetOrCreateOutlineMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(OutlineMatPath);
            if (mat != null || sFont == null || sFont.material == null) return mat;

            mat = new Material(sFont.material) { name = "CaseShopTextOutline" };
            mat.EnableKeyword("OUTLINE_ON");
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.2f);
            if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.1f, 0.06f, 0.03f, 1f));
            AssetDatabase.CreateAsset(mat, OutlineMatPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        // ------------------------------------------------------------------ menu button

        private static void BuildMenuButton(Transform canvas, CaseShopPanel panel)
        {
            Transform lotto = FindNamed(canvas, "LottoButton");
            Sprite badge = LoadSprite(BadgePath);

            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CaseShopButton));
            Undo.RegisterCreatedObjectUndo(go, "Create CaseShopButton");
            go.transform.SetParent(canvas, false);

            var rt = (RectTransform)go.transform;
            if (lotto != null)
            {
                var lr = (RectTransform)lotto;
                rt.anchorMin = lr.anchorMin;
                rt.anchorMax = lr.anchorMax;
                rt.pivot = lr.pivot;
                rt.sizeDelta = lr.sizeDelta;
                rt.anchoredPosition = lr.anchoredPosition + new Vector2(0f, -200f);
                go.transform.SetSiblingIndex(lotto.GetSiblingIndex() + 1);
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(89.5f, -200f);
                rt.sizeDelta = new Vector2(180f, 180f);
            }

            var img = go.GetComponent<Image>();
            img.sprite = badge;
            img.preserveAspect = true;
            img.color = Color.white;

            // "free case ready" dot
            RectTransform dot = Rect("ReadyBadge", go.transform, new Vector2(1f, 1f), new Vector2(-22f, -22f), new Vector2(56f, 56f));
            Image dotImg = Img(dot, sPanel, new Color(0.95f, 0.15f, 0.2f, 1f), true);
            dotImg.raycastTarget = false;
            Image dotRing = Img(Rect("Ring", dot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f)), sRing, Color.white, true);
            dotRing.raycastTarget = false;
            Text("Bang", dot, "!", 40f, Color.white, Vector2.zero, new Vector2(56f, 56f), true);

            var script = go.GetComponent<CaseShopButton>();
            var so = new SerializedObject(script);
            so.FindProperty("targetPanel").objectReferenceValue = panel;
            so.FindProperty("readyBadge").objectReferenceValue = dot.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ panel

        private static CaseShopPanel BuildPanel(Transform canvas)
        {
            var root = new GameObject(PanelName, typeof(RectTransform), typeof(CanvasGroup), typeof(CaseShopPanel));
            root.transform.SetParent(canvas, false);
            var rootRt = (RectTransform)root.transform;
            StretchRect(rootRt);
            var cg = root.GetComponent<CanvasGroup>();
            cg.alpha = 1f;

            // ----- backdrop -----
            RectTransform backdrop = Stretch("Backdrop", root.transform);
            Image backdropImg = Img(backdrop, null, new Color(0.02f, 0.04f, 0.12f, 0.78f), false);
            Button backdropBtn = backdrop.gameObject.AddComponent<Button>();
            backdropBtn.targetGraphic = backdropImg;
            backdropBtn.transition = Selectable.Transition.None;

            // ----- card -----
            RectTransform card = Rect("Card", root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 1500f));
            Image cardBg = Img(card, sPanel, new Color(0.80f, 0.87f, 0.95f, 0.98f), true);
            Image cardRing = Img(Stretch("Ring", card), sRing, new Color(0.35f, 0.5f, 0.75f, 1f), true);
            cardRing.raycastTarget = false;

            TMP_Text title = Text("Title", card, "CASE SHOP", 72f, Cream, new Vector2(40f, 692f), new Vector2(440f, 110f), true);

            // coins pill (top-left)
            RectTransform coinsPill = Rect("CoinsPill", card, new Vector2(0.5f, 0.5f), new Vector2(-345f, 692f), new Vector2(220f, 76f));
            Img(coinsPill, sPill, new Color(0.16f, 0.24f, 0.38f, 0.95f), true).raycastTarget = false;
            Image coinIcon = Img(Rect("CoinIcon", coinsPill, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(60f, 60f)), sCoin, Color.white, false);
            coinIcon.preserveAspect = true;
            coinIcon.raycastTarget = false;
            TMP_Text coinsLabel = Text("CoinsLabel", coinsPill, "0", 42f, Color.white, new Vector2(30f, 0f), new Vector2(150f, 60f), true);

            // close button (top-right)
            RectTransform closeRt = Rect("CloseButton", card, new Vector2(0.5f, 0.5f), new Vector2(420f, 692f), new Vector2(96f, 96f));
            Image closeImg = Img(closeRt, sClose, Color.white, false);
            closeImg.preserveAspect = true;
            Button closeBtn = closeRt.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            UIButtonPressEffect.AttachTo(closeRt.gameObject);

            // ----- bonus bar -----
            TMP_Text bonusLabel = Text("BonusLabel", card, "OPEN 5 MORE CASES - GET EPIC CASE FREE!", 34f, DarkText, new Vector2(-30f, 602f), new Vector2(800f, 50f), false);
            bonusLabel.enableAutoSizing = true;
            bonusLabel.fontSizeMin = 20f;
            bonusLabel.fontSizeMax = 34f;

            RectTransform bar = Rect("BonusBar", card, new Vector2(0.5f, 0.5f), new Vector2(-30f, 548f), new Vector2(780f, 44f));
            Img(bar, sPill, new Color(0.16f, 0.24f, 0.38f, 0.65f), true).raycastTarget = false;
            RectTransform fill = Stretch("Fill", bar);
            fill.offsetMin = new Vector2(4f, 4f);
            fill.offsetMax = new Vector2(-4f, -4f);
            fill.anchorMax = new Vector2(0.4f, 1f);
            Image fillImg = Img(fill, sPill, new Color(0.25f, 0.8f, 0.4f, 1f), true);
            fillImg.raycastTarget = false;
            TMP_Text countLabel = Text("CountLabel", bar, "2/5", 30f, Color.white, Vector2.zero, new Vector2(200f, 44f), true);

            RectTransform bonusChest = Rect("BonusChest", card, new Vector2(0.5f, 0.5f), new Vector2(395f, 556f), new Vector2(112f, 112f));
            Image bonusChestImg = Img(bonusChest, sGoldClosed, Color.white, false);
            bonusChestImg.preserveAspect = true;
            bonusChestImg.raycastTarget = false;

            // ----- offers -----
            CaseOfferRefs common = BuildOffer(card, "CommonOffer", CaseTier.Common, 190f);
            CaseOfferRefs epic = BuildOffer(card, "EpicOffer", CaseTier.Epic, -414f);

            // ----- toast -----
            RectTransform toast = Rect("Toast", card, new Vector2(0.5f, 0.5f), new Vector2(0f, -716f), new Vector2(560f, 70f));
            Img(toast, sPill, new Color(0.12f, 0.16f, 0.26f, 0.96f), true).raycastTarget = false;
            var toastCg = toast.gameObject.AddComponent<CanvasGroup>();
            toastCg.alpha = 0f;
            toastCg.blocksRaycasts = false;
            TMP_Text toastLabel = Text("Label", toast, "NOT ENOUGH COINS!", 36f, Color.white, Vector2.zero, new Vector2(540f, 60f), true);
            toast.gameObject.SetActive(false);

            // ----- opening stage -----
            StageRefs stage = BuildStage(root.transform);

            // ----- wire panel -----
            var panel = root.GetComponent<CaseShopPanel>();
            var so = new SerializedObject(panel);

            Set(so, "canvasGroup", cg);
            Set(so, "card", card);
            Set(so, "closeButton", closeBtn);
            Set(so, "backdropButton", backdropBtn);
            Set(so, "coinsPill", coinsPill);
            Set(so, "coinsLabel", coinsLabel);
            Set(so, "bonusLabel", bonusLabel);
            Set(so, "bonusCountLabel", countLabel);
            Set(so, "bonusFill", fill);
            Set(so, "bonusFillImage", fillImg);
            Set(so, "bonusChestIcon", bonusChest);
            Set(so, "toastGroup", toastCg);
            Set(so, "toastLabel", toastLabel);
            Set(so, "hammerSprite", sHammer);
            Set(so, "freezeSprite", sFreeze);
            Set(so, "hintSprite", sHint);

            WriteOffer(so.FindProperty("commonOffer"), common);
            WriteOffer(so.FindProperty("epicOffer"), epic);

            Set(so, "stageRoot", stage.root.gameObject);
            Set(so, "stageTapButton", stage.tapButton);
            Set(so, "stageTitle", stage.title);
            Set(so, "stageChest", stage.chest);
            Set(so, "stageChestImage", stage.chestImage);
            Set(so, "stageGlow", stage.glow);
            Set(so, "stageRays", stage.rays);
            Set(so, "stageRaysImage", stage.raysImage);
            Set(so, "stageFlash", stage.flash);
            Set(so, "tapHint", stage.tapHint);
            SetArray(so.FindProperty("stageSparks"), stage.sparks);
            SetArray(so.FindProperty("flyIcons"), stage.flyIcons);
            Set(so, "rewardsPanel", stage.rewardsPanel);
            Set(so, "rewardsGroup", stage.rewardsGroup);
            Set(so, "rewardsRow", stage.rewardsRow);
            Set(so, "rewardsTitle", stage.rewardsTitle);
            Set(so, "rareLabel", stage.rareLabel);

            SerializedProperty slots = so.FindProperty("rewardSlots");
            slots.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                SerializedProperty s = slots.GetArrayElementAtIndex(i);
                SetRel(s, "root", stage.slotRoots[i]);
                SetRel(s, "icon", stage.slotIcons[i]);
                SetRel(s, "amountLabel", stage.slotAmounts[i]);
            }

            Set(so, "buttonsArea", stage.buttonsArea);
            Set(so, "buttonsGroup", stage.buttonsGroup);
            Set(so, "doubleButton", stage.doubleButton);
            Set(so, "openMoreButton", stage.openMoreButton);
            Set(so, "openMoreCoinIcon", stage.openMoreCoin);
            Set(so, "openMorePriceLabel", stage.openMorePrice);
            Set(so, "collectButton", stage.collectButton);

            SerializedProperty cc = so.FindProperty("commonConfig");
            SetRel(cc, "closedSprite", sSilverClosed);
            SetRel(cc, "openSprite", sSilverOpen);
            SerializedProperty ec = so.FindProperty("epicConfig");
            SetRel(ec, "closedSprite", sGoldClosed);
            SetRel(ec, "openSprite", sGoldOpen);

            so.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        // ------------------------------------------------------------------ offers

        private class CaseOfferRefs
        {
            public RectTransform root, chestRect;
            public Image chestImage, glowImage, freeBg;
            public Image[] sparkles = new Image[0];
            public TMP_Text nameLabel, rangeLabel, buyLabel, freeLabel;
            public Button buyButton, freeButton;
            public GameObject buyCoin, rareHint;
        }

        private static CaseOfferRefs BuildOffer(RectTransform card, string name, CaseTier tier, float y)
        {
            bool epic = tier == CaseTier.Epic;
            var r = new CaseOfferRefs();

            Color fill = epic ? new Color(0.93f, 0.82f, 0.60f, 1f) : new Color(0.68f, 0.77f, 0.87f, 1f);
            Color ring = epic ? new Color(0.85f, 0.58f, 0.15f, 1f) : new Color(0.42f, 0.54f, 0.68f, 1f);
            Color stageFill = epic ? new Color(0.70f, 0.50f, 0.28f, 0.85f) : new Color(0.38f, 0.50f, 0.64f, 0.85f);
            Color pillFill = epic ? new Color(0.45f, 0.28f, 0.12f, 1f) : new Color(0.25f, 0.36f, 0.50f, 1f);

            r.root = Rect(name, card, new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(900f, 580f));
            Img(r.root, sPanel, fill, true);
            Img(Stretch("Ring", r.root), sRing, ring, true).raycastTarget = false;

            // chest "stage"
            RectTransform stageBg = Rect("ChestStage", r.root, new Vector2(0.5f, 0.5f), new Vector2(-250f, 0f), new Vector2(380f, 520f));
            Img(stageBg, sPanel, stageFill, true).raycastTarget = false;

            if (epic)
            {
                RectTransform glow = Rect("Glow", r.root, new Vector2(0.5f, 0.5f), new Vector2(-250f, 10f), new Vector2(520f, 520f));
                r.glowImage = Img(glow, sGlow, new Color(1f, 0.85f, 0.35f, 0.7f), false);
                r.glowImage.raycastTarget = false;
            }

            Vector2 chestSize = epic ? new Vector2(370f, 370f) : new Vector2(330f, 330f);
            r.chestRect = Rect("Chest", r.root, new Vector2(0.5f, 0.5f), new Vector2(-250f, 10f), chestSize);
            r.chestImage = Img(r.chestRect, epic ? sGoldClosed : sSilverClosed, Color.white, false);
            r.chestImage.preserveAspect = true;
            r.chestImage.raycastTarget = false;

            if (epic)
            {
                Vector2[] pos = { new Vector2(-375f, 160f), new Vector2(-125f, 190f), new Vector2(-340f, -150f) };
                float[] sz = { 64f, 80f, 56f };
                r.sparkles = new Image[3];
                for (int i = 0; i < 3; i++)
                {
                    RectTransform sp = Rect($"Sparkle_{i}", r.root, new Vector2(0.5f, 0.5f), pos[i], new Vector2(sz[i], sz[i]));
                    r.sparkles[i] = Img(sp, sStar, new Color(1f, 0.95f, 0.6f, 1f), false);
                    r.sparkles[i].raycastTarget = false;
                }
            }

            // right column
            const float colX = 235f;

            RectTransform namePill = Rect("NamePill", r.root, new Vector2(0.5f, 0.5f), new Vector2(colX, 225f), new Vector2(420f, 74f));
            Img(namePill, sPill, pillFill, true).raycastTarget = false;
            r.nameLabel = Text("NameLabel", namePill, epic ? "EPIC CASE" : "COMMON CASE", 44f, epic ? Cream : Color.white, Vector2.zero, new Vector2(400f, 66f), true);

            r.rangeLabel = Text("RangeLabel", r.root, epic ? "4-6 BOOSTERS" : "1-2 BOOSTERS", 44f, DarkText, new Vector2(colX, 150f), new Vector2(420f, 60f), false);

            // booster icons row
            RectTransform iconsRow = Rect("BoosterIcons", r.root, new Vector2(0.5f, 0.5f), new Vector2(colX, 78f), new Vector2(330f, 84f));
            Sprite[] icons = { sFreeze, sHammer, sHint };
            for (int i = 0; i < 3; i++)
            {
                RectTransform slot = Rect($"Icon_{i}", iconsRow, new Vector2(0.5f, 0.5f), new Vector2(-110f + 110f * i, 0f), new Vector2(84f, 84f));
                Img(slot, sPanel, new Color(1f, 1f, 1f, 0.5f), true).raycastTarget = false;
                Image ic = Img(Rect("Icon", slot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66f, 66f)), icons[i], Color.white, false);
                ic.preserveAspect = true;
                ic.raycastTarget = false;
            }

            if (!epic)
            {
                // buy
                r.buyButton = BigButton("BuyButton", r.root, new Vector2(colX, -42f), new Vector2(420f, 112f), Green, out RectTransform buyContent);
                r.buyCoin = LayoutIcon("CoinIcon", buyContent, sCoin, 62f).gameObject;
                r.buyLabel = LayoutText("PriceLabel", buyContent, "200", 56f, Color.white);

                // free for ad
                r.freeButton = BigButton("FreeAdButton", r.root, new Vector2(colX, -170f), new Vector2(420f, 100f), Orange, out RectTransform freeContent);
                r.freeBg = r.freeButton.GetComponent<Image>();
                LayoutIcon("AdIcon", freeContent, sAd, 60f);
                r.freeLabel = LayoutText("FreeLabel", freeContent, "FREE", 44f, Color.white);
            }
            else
            {
                RectTransform rare = Rect("RareHint", r.root, new Vector2(0.5f, 0.5f), new Vector2(colX, -50f), new Vector2(420f, 52f));
                Img(rare, sPill, new Color(0.55f, 0.16f, 0.7f, 0.95f), true).raycastTarget = false;
                Text("Label", rare, "CHANCE FOR RARE!", 32f, Color.white, Vector2.zero, new Vector2(400f, 50f), true);
                r.rareHint = rare.gameObject;

                r.buyButton = BigButton("BuyButton", r.root, new Vector2(colX, -160f), new Vector2(420f, 122f), Gold, out RectTransform buyContent);
                r.buyCoin = LayoutIcon("CoinIcon", buyContent, sCoin, 66f).gameObject;
                r.buyLabel = LayoutText("PriceLabel", buyContent, "500", 60f, Color.white);
            }

            return r;
        }

        private static void WriteOffer(SerializedProperty p, CaseOfferRefs r)
        {
            SetRel(p, "root", r.root);
            SetRel(p, "chestRect", r.chestRect);
            SetRel(p, "chestImage", r.chestImage);
            SetRel(p, "glowImage", r.glowImage);
            SetArray(p.FindPropertyRelative("sparkles"), r.sparkles);
            SetRel(p, "nameLabel", r.nameLabel);
            SetRel(p, "rangeLabel", r.rangeLabel);
            SetRel(p, "buyButton", r.buyButton);
            SetRel(p, "buyCoinIcon", r.buyCoin);
            SetRel(p, "buyLabel", r.buyLabel);
            SetRel(p, "freeAdButton", r.freeButton);
            SetRel(p, "freeAdBackground", r.freeBg);
            SetRel(p, "freeAdLabel", r.freeLabel);
            SetRel(p, "rareHint", r.rareHint);
        }

        // ------------------------------------------------------------------ opening stage

        private class StageRefs
        {
            public RectTransform root, chest, rays, rewardsPanel, rewardsRow, buttonsArea;
            public Button tapButton, doubleButton, openMoreButton, collectButton;
            public TMP_Text title, tapHint, rewardsTitle, openMorePrice;
            public Image chestImage, glow, raysImage, flash;
            public Image[] sparks, flyIcons;
            public CanvasGroup rewardsGroup, buttonsGroup;
            public GameObject rareLabel, openMoreCoin;
            public RectTransform[] slotRoots = new RectTransform[3];
            public Image[] slotIcons = new Image[3];
            public TMP_Text[] slotAmounts = new TMP_Text[3];
        }

        private static StageRefs BuildStage(Transform panelRoot)
        {
            var s = new StageRefs();
            s.root = Stretch("OpeningStage", panelRoot);

            // dim + tap catcher
            RectTransform dim = Stretch("Dim", s.root);
            Image dimImg = Img(dim, null, new Color(0.02f, 0.03f, 0.09f, 0.93f), false);
            s.tapButton = dim.gameObject.AddComponent<Button>();
            s.tapButton.targetGraphic = dimImg;
            s.tapButton.transition = Selectable.Transition.None;

            Vector2 chestPos = new Vector2(0f, 170f);

            // rays + glow behind the chest
            s.rays = Rect("Rays", s.root, new Vector2(0.5f, 0.5f), chestPos, new Vector2(1500f, 1500f));
            s.raysImage = Img(s.rays, sRays, new Color(1f, 0.85f, 0.4f, 0f), false);
            s.raysImage.raycastTarget = false;
            s.rays.gameObject.SetActive(false);

            RectTransform glow = Rect("Glow", s.root, new Vector2(0.5f, 0.5f), chestPos, new Vector2(1150f, 1150f));
            s.glow = Img(glow, sGlow, new Color(1f, 0.85f, 0.4f, 0.3f), false);
            s.glow.raycastTarget = false;

            s.title = Text("StageTitle", s.root, "COMMON CASE", 86f, Cream, new Vector2(0f, 640f), new Vector2(900f, 120f), true);

            s.chest = Rect("StageChest", s.root, new Vector2(0.5f, 0.5f), chestPos, new Vector2(640f, 640f));
            s.chestImage = Img(s.chest, sSilverClosed, Color.white, false);
            s.chestImage.preserveAspect = true;
            s.chestImage.raycastTarget = false;

            // burst sparks
            s.sparks = new Image[8];
            for (int i = 0; i < s.sparks.Length; i++)
            {
                RectTransform sp = Rect($"Spark_{i}", s.root, new Vector2(0.5f, 0.5f), chestPos, new Vector2(96f, 96f));
                s.sparks[i] = Img(sp, sStar, new Color(1f, 0.95f, 0.65f, 1f), false);
                s.sparks[i].raycastTarget = false;
                sp.gameObject.SetActive(false);
            }

            s.tapHint = Text("TapHint", s.root, "TAP TO OPEN", 64f, Color.white, new Vector2(0f, -250f), new Vector2(800f, 90f), true);

            // rewards panel (bottom)
            s.rewardsPanel = Rect("RewardsPanel", s.root, new Vector2(0.5f, 0.5f), new Vector2(0f, -420f), new Vector2(960f, 350f));
            Img(s.rewardsPanel, sPanel, new Color(0.09f, 0.15f, 0.30f, 0.92f), true).raycastTarget = false;
            Img(Stretch("Ring", s.rewardsPanel), sRing, new Color(0.45f, 0.68f, 1f, 0.9f), true).raycastTarget = false;
            s.rewardsGroup = s.rewardsPanel.gameObject.AddComponent<CanvasGroup>();
            s.rewardsGroup.blocksRaycasts = false;

            s.rewardsTitle = Text("RewardsTitle", s.rewardsPanel, "REWARDS", 44f, Cream, new Vector2(0f, 142f), new Vector2(520f, 60f), true);

            RectTransform rare = Rect("RareLabel", s.rewardsPanel, new Vector2(0.5f, 0.5f), new Vector2(340f, 142f), new Vector2(240f, 52f));
            Img(rare, sPill, new Color(0.62f, 0.2f, 0.8f, 1f), true).raycastTarget = false;
            Text("Label", rare, "RARE DROP!", 30f, Color.white, Vector2.zero, new Vector2(230f, 48f), true);
            s.rareLabel = rare.gameObject;
            rare.gameObject.SetActive(false);

            s.rewardsRow = Rect("RewardsRow", s.rewardsPanel, new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(920f, 240f));
            var rowLayout = s.rewardsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowLayout.childAlignment = TextAnchor.MiddleCenter;
            rowLayout.spacing = 40f;
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = false;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            string[] names = { "Hammer", "Freeze", "Hint" };
            Sprite[] icons = { sHammer, sFreeze, sHint };
            for (int i = 0; i < 3; i++)
            {
                RectTransform slot = Rect($"Slot_{names[i]}", s.rewardsRow, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250f, 236f));
                Img(slot, sPanel, new Color(1f, 1f, 1f, 0.14f), true).raycastTarget = false;
                Img(Stretch("Ring", slot), sRing, new Color(1f, 1f, 1f, 0.35f), true).raycastTarget = false;
                Image ic = Img(Rect("Icon", slot, new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(150f, 150f)), icons[i], Color.white, false);
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                TMP_Text amount = Text("Amount", slot, "x1", 62f, Color.white, new Vector2(0f, -82f), new Vector2(230f, 76f), true);

                s.slotRoots[i] = slot;
                s.slotIcons[i] = ic;
                s.slotAmounts[i] = amount;
                slot.gameObject.SetActive(i < 2);
            }

            // buttons
            s.buttonsArea = Rect("ButtonsArea", s.root, new Vector2(0.5f, 0.5f), new Vector2(0f, -768f), new Vector2(960f, 270f));
            s.buttonsGroup = s.buttonsArea.gameObject.AddComponent<CanvasGroup>();
            var vlg = s.buttonsArea.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.spacing = 20f;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            RectTransform row = Rect("ButtonsRow", s.buttonsArea, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 130f));
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 30f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            s.doubleButton = BigButton("DoubleButton", row, Vector2.zero, new Vector2(460f, 130f), Orange, out RectTransform dblContent);
            LayoutIcon("AdIcon", dblContent, sAd, 64f);
            LayoutText("Label", dblContent, "x2 REWARDS", 42f, Color.white);

            s.openMoreButton = BigButton("OpenMoreButton", row, Vector2.zero, new Vector2(460f, 130f), Green, out RectTransform moreContent);
            LayoutText("Label", moreContent, "OPEN MORE", 38f, Color.white);
            s.openMoreCoin = LayoutIcon("CoinIcon", moreContent, sCoin, 54f).gameObject;
            s.openMorePrice = LayoutText("PriceLabel", moreContent, "200", 44f, Color.white);

            s.collectButton = BigButton("CollectButton", s.buttonsArea, Vector2.zero, new Vector2(460f, 104f), Blue, out RectTransform colContent);
            LayoutText("Label", colContent, "COLLECT", 50f, Color.white);

            // flying icons + flash (top-most)
            s.flyIcons = new Image[6];
            for (int i = 0; i < s.flyIcons.Length; i++)
            {
                RectTransform f = Rect($"FlyIcon_{i}", s.root, new Vector2(0.5f, 0.5f), chestPos, new Vector2(150f, 150f));
                s.flyIcons[i] = Img(f, sHammer, Color.white, false);
                s.flyIcons[i].preserveAspect = true;
                s.flyIcons[i].raycastTarget = false;
                f.gameObject.SetActive(false);
            }

            RectTransform flash = Stretch("Flash", s.root);
            s.flash = Img(flash, null, new Color(1f, 1f, 1f, 0f), false);
            s.flash.raycastTarget = false;

            s.root.gameObject.SetActive(false);
            return s;
        }

        // ------------------------------------------------------------------ builders

        private static Button BigButton(string name, Transform parent, Vector2 pos, Vector2 size, Color color, out RectTransform content)
        {
            RectTransform rt = Rect(name, parent, new Vector2(0.5f, 0.5f), pos, size);
            Image img = Img(rt, sButton, color, true);
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            UIButtonPressEffect.AttachTo(rt.gameObject, 1.06f, 0.08f);

            content = Stretch("Content", rt);
            content.offsetMin = new Vector2(14f, 18f);
            content.offsetMax = new Vector2(-14f, -6f);
            var hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            return btn;
        }

        private static Image LayoutIcon(string name, RectTransform parent, Sprite sprite, float size)
        {
            RectTransform rt = Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            Image img = Img(rt, sprite, Color.white, false);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;
            le.minWidth = size;
            le.minHeight = size;
            return img;
        }

        private static TMP_Text LayoutText(string name, RectTransform parent, string text, float size, Color color)
        {
            TMP_Text t = Text(name, parent, text, size, color, Vector2.zero, new Vector2(200f, size * 1.2f), true);
            t.enableAutoSizing = false;
            t.alignment = TextAlignmentOptions.Center;
            return t;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            StretchRect(rt);
            return rt;
        }

        private static void StretchRect(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        private static Image Img(RectTransform rt, Sprite sprite, Color color, bool sliced)
        {
            var img = rt.gameObject.GetComponent<Image>();
            if (img == null) img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sprite != null && sliced ? Image.Type.Sliced : Image.Type.Simple;
            return img;
        }

        private static TMP_Text Text(string name, Transform parent, string text, float size, Color color, Vector2 pos, Vector2 sz, bool outline)
        {
            RectTransform rt = Rect(name, parent, new Vector2(0.5f, 0.5f), pos, sz);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (sFont != null) t.font = sFont;
            if (outline && sOutlineMat != null) t.fontSharedMaterial = sOutlineMat;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // ------------------------------------------------------------------ serialization helpers

        private static void Set(SerializedObject so, string field, Object value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogWarning($"[CaseShop] Field not found: {field}");
                return;
            }

            p.objectReferenceValue = value;
        }

        private static void SetRel(SerializedProperty parent, string field, Object value)
        {
            SerializedProperty p = parent.FindPropertyRelative(field);
            if (p == null)
            {
                Debug.LogWarning($"[CaseShop] Field not found: {field}");
                return;
            }

            p.objectReferenceValue = value;
        }

        private static void SetArray(SerializedProperty p, Object[] values)
        {
            p.arraySize = values != null ? values.Length : 0;
            for (int i = 0; i < p.arraySize; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindNamed(root.GetChild(i), name);
                if (found != null) return found;
            }

            return null;
        }
    }
}
#endif
