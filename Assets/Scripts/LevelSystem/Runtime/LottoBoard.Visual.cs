using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    public partial class LottoBoard : MonoBehaviour
    {
        public void EnsureBoardExists()
        {
            Transform existing = transform.Find("LottoVisual");
            if (existing != null)
            {
                visualRoot = existing.gameObject;
                ApplyProjectFontToBoard();
                ApplySlotSprites();
                EnsurePayPanel();
                if (Application.isPlaying)
                    RebindVisual();
                return;
            }

            BuildVisual();
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
        }

        private void EnsureVisual()
        {
            EnsureBoardExists();
        }

        private void BuildVisual()
        {
            Sprite sprite = GetRoundedSprite();

            visualRoot = CreateUiObject("LottoVisual", transform);
            Stretch(visualRoot.GetComponent<RectTransform>());
            var backdrop = visualRoot.AddComponent<Image>();
            backdrop.color = new Color(0.04f, 0.06f, 0.18f, 0.94f);
            backdrop.raycastTarget = true;
            WireBackdropClose(visualRoot, backdrop);

            var board = CreateUiObject("Board", visualRoot.transform);
            RectTransform boardRect = board.GetComponent<RectTransform>();
            boardRect.anchorMin = new Vector2(0.5f, 0.5f);
            boardRect.anchorMax = new Vector2(0.5f, 0.5f);
            boardRect.pivot = new Vector2(0.5f, 0.5f);
            boardRect.anchoredPosition = new Vector2(160f, 0f);
            boardRect.sizeDelta = new Vector2(700f, 980f);

            var boardImage = board.AddComponent<Image>();
            boardImage.sprite = sprite;
            boardImage.type = Image.Type.Sliced;
            boardImage.color = new Color(0.10f, 0.34f, 0.82f, 1f);

            var layout = board.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(36, 36, 28, 28);
            layout.spacing = 18f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateCloseButton(visualRoot.transform, sprite);
            CreateTitle(board.transform);
            CreateHeaderRow(board.transform, sprite);
            CreateBulbRow(board.transform);
            CreateSlotGrid(board.transform, sprite);
            CreateTimer(board.transform);

            RollHeaderNumbers();
            EnsurePayPanel();
        }

        private void CreateTitle(Transform parent)
        {
            var titleGo = CreateUiObject("Title", parent);
            var title = titleGo.AddComponent<TextMeshProUGUI>();
            title.text = "LOTTO";
            title.fontSize = 72f;
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.Center;
            title.color = Color.white;
            ApplyProjectFont(title);
            var le = titleGo.AddComponent<LayoutElement>();
            le.preferredHeight = 90f;
        }

        private void CreateHeaderRow(Transform parent, Sprite sprite)
        {
            var row = CreateUiObject("HeaderNumbers", parent);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 92f;

            headerLabels = new TMP_Text[headerCount];
            for (int i = 0; i < headerCount; i++)
            {
                var ticket = CreateUiObject($"Header_{i}", row.transform);
                var frame = ticket.AddComponent<Image>();
                frame.sprite = sprite;
                frame.type = Image.Type.Sliced;
                frame.color = headerColor;

                var inner = CreateUiObject("Face", ticket.transform);
                Stretch(inner.GetComponent<RectTransform>(), 8f);
                var face = inner.AddComponent<Image>();
                face.sprite = sprite;
                face.type = Image.Type.Sliced;
                face.color = headerInner;
                face.raycastTarget = false;

                var textGo = CreateUiObject("Number", inner.transform);
                Stretch(textGo.GetComponent<RectTransform>());
                var label = textGo.AddComponent<TextMeshProUGUI>();
                label.text = "00";
                label.fontSize = 32f;
                label.fontStyle = FontStyles.Bold;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color(0.85f, 0.95f, 1f, 1f);
                label.raycastTarget = false;
                ApplyProjectFont(label);
                headerLabels[i] = label;
            }
        }

        private void CreateBulbRow(Transform parent)
        {
            var row = CreateUiObject("Bulbs", parent);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            var le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 28f;

            for (int i = 0; i < 7; i++)
            {
                var bulb = CreateUiObject($"Bulb_{i}", row.transform);
                var rect = bulb.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(22f, 22f);
                var image = bulb.AddComponent<Image>();
                image.sprite = GetRoundedSprite();
                image.type = Image.Type.Sliced;
                image.color = new Color(1f, 0.86f, 0.25f, 1f);
                image.raycastTarget = false;
            }
        }

        private void CreateSlotGrid(Transform parent, Sprite sprite)
        {
            int count = Mathf.Max(1, columns * rows);
            slotOpen = new bool[count];
            slotFaces = new Image[count];
            slotLabels = new TMP_Text[count];

            var gridGo = CreateUiObject("Slots", parent);
            var grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Mathf.Max(1, columns);
            grid.cellSize = new Vector2(210f, 150f);
            grid.spacing = new Vector2(16f, 16f);
            grid.childAlignment = TextAnchor.MiddleCenter;
            var le = gridGo.AddComponent<LayoutElement>();
            le.preferredHeight = rows * 150f + (rows - 1) * 16f;

            for (int i = 0; i < count; i++)
            {
                var slot = CreateUiObject($"Slot_{i}", gridGo.transform);
                var frame = slot.AddComponent<Image>();
                Sprite buttonSprite = SlotSprite();
                frame.sprite = buttonSprite != null ? buttonSprite : sprite;
                frame.type = buttonSprite != null ? Image.Type.Simple : Image.Type.Sliced;
                frame.color = buttonSprite != null ? Color.white : closedColor;
                frame.raycastTarget = true;
                WireSlotClick(slot, frame, i);

                var inner = CreateUiObject("Face", slot.transform);
                Stretch(inner.GetComponent<RectTransform>(), 10f);
                var face = inner.AddComponent<Image>();
                face.enabled = false;
                face.raycastTarget = false;
                slotFaces[i] = face;

                var textGo = CreateUiObject("Label", inner.transform);
                Stretch(textGo.GetComponent<RectTransform>());
                var label = textGo.AddComponent<TextMeshProUGUI>();
                label.text = ClosedLabel;
                label.fontSize = 28f;
                label.fontStyle = FontStyles.Bold;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                label.raycastTarget = false;
                ApplyProjectFont(label);
                slotLabels[i] = label;
            }
        }

        private void CreateTimer(Transform parent)
        {
            var timerGo = CreateUiObject("Timer", parent);
            var label = timerGo.AddComponent<TextMeshProUGUI>();
            label.text = "00:00";
            label.fontSize = 42f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            ApplyProjectFont(label);
            var le = timerGo.AddComponent<LayoutElement>();
            le.preferredHeight = 56f;
            timerLabel = label;
        }

        private int CountOpenMatches()
        {
            if (slotOpen == null || slotNumbers == null) return 0;

            int matches = 0;
            for (int i = 0; i < slotOpen.Length; i++)
            {
                if (!slotOpen[i] || i >= slotNumbers.Length) continue;
                if (NumberIsInHeader(slotNumbers[i]))
                    matches++;
            }

            return matches;
        }

        private void CachePrizeMatchLabels()
        {
            if (prizeMatchLabels != null || visualRoot == null) return;

            Transform panel = visualRoot.transform.Find("LottoPrizesPanel");
            if (panel == null) return;

            string[] rows = { "Match2", "Match3", "Match4", "Match5", "Match6" };
            prizeMatchLabels = new TMP_Text[rows.Length];
            prizeMatchLabelRestColors = new Color[rows.Length];

            for (int i = 0; i < rows.Length; i++)
            {
                Transform label = panel.Find(rows[i] + "/Label");
                if (label == null) continue;

                var text = label.GetComponent<TMP_Text>();
                if (text == null) continue;

                prizeMatchLabels[i] = text;
                prizeMatchLabelRestColors[i] = text.color;
            }
        }

        private void RefreshPrizeMatchLabels()
        {
            CachePrizeMatchLabels();
            if (prizeMatchLabels == null) return;

            int matches = CountOpenMatches();
            for (int i = 0; i < prizeMatchLabels.Length; i++)
            {
                if (prizeMatchLabels[i] == null) continue;

                int tier = i + 2;
                prizeMatchLabels[i].color = matches >= tier
                    ? PrizeMatchLabelColor
                    : prizeMatchLabelRestColors[i];
            }
        }

        private void TryAwardMatchPrizes()
        {
            int matches = CountOpenMatches();
            bool awarded = false;

            if (matches >= 2 && ClaimPrizeTier(2))
            {
                GrantCoins(200);
                awarded = true;
            }

            if (matches >= 3 && ClaimPrizeTier(3))
            {
                GrantFreezeCharges(3);
                awarded = true;
            }

            if (matches >= 4 && ClaimPrizeTier(4))
            {
                GrantHammerCharges(3);
                awarded = true;
            }

            if (matches >= 5 && ClaimPrizeTier(5))
            {
                GrantCoins(1000);
                awarded = true;
            }

            if (matches >= 6 && ClaimPrizeTier(6))
            {
                GrantFreezeCharges(5);
                GrantHammerCharges(5);
                awarded = true;
            }

            if (awarded)
                SaveLottoState();
        }

        private bool ClaimPrizeTier(int matchCount)
        {
            int bit = 1 << matchCount;
            if ((claimedPrizeMask & bit) != 0) return false;
            claimedPrizeMask |= bit;
            return true;
        }

        private static void GrantCoins(int amount)
        {
            if (amount <= 0) return;
            if (CoinManager.HasInstance)
                CoinManager.Instance.AddCoins(amount);
            else if (SaveDataService.HasInstance && SaveDataService.Instance.Data != null)
            {
                SaveDataService.Instance.Data.coins += amount;
                SaveDataService.Instance.Save();
            }
        }

        private static void GrantHammerCharges(int amount)
        {
            if (amount <= 0) return;
            HammerBooster hammer = FindAnyObjectByType<HammerBooster>(FindObjectsInactive.Include);
            if (hammer != null)
            {
                hammer.AddCharges(amount);
                return;
            }

            if (SaveDataService.HasInstance && SaveDataService.Instance.Data != null)
            {
                SaveDataService.Instance.Data.hammerCharges += amount;
                SaveDataService.Instance.Save();
            }
        }

        private static void GrantFreezeCharges(int amount)
        {
            if (amount <= 0) return;
            TimeFreezeBooster freeze = FindAnyObjectByType<TimeFreezeBooster>(FindObjectsInactive.Include);
            if (freeze != null)
            {
                freeze.AddCharges(amount);
                return;
            }

            if (SaveDataService.HasInstance && SaveDataService.Instance.Data != null)
            {
                SaveDataService.Instance.Data.freezeCharges += amount;
                SaveDataService.Instance.Save();
            }
        }

        private void CreateCloseButton(Transform parent, Sprite sprite)
        {
            var closeGo = CreateUiObject("LottoCloseButton", parent);
            var rect = closeGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(72f, 72f);

            var image = closeGo.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.20f, 0.55f, 0.95f, 1f);

            var button = closeGo.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(HideBoard);

            var textGo = CreateUiObject("X", closeGo.transform);
            Stretch(textGo.GetComponent<RectTransform>());
            var label = textGo.AddComponent<TextMeshProUGUI>();
            label.text = "X";
            label.fontSize = 36f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            ApplyProjectFont(label);
        }

        private static TMP_FontAsset gameFont;

        private static void ApplyProjectFont(TMP_Text text)
        {
            if (text == null) return;

            TMP_FontAsset font = GameFont();
            if (font == null || text.font == font) return;

            text.font = font;
        }

        private static TMP_FontAsset GameFont()
        {
            if (gameFont != null) return gameFont;

            gameFont = Resources.Load<TMP_FontAsset>("Fonts/rimouski sb SDF");
#if UNITY_EDITOR
            if (gameFont == null)
                gameFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/rimouski sb SDF.asset");
#endif
            return gameFont;
        }

        public bool ApplyProjectFontToBoard()
        {
            bool changed = false;
            TMP_FontAsset font = GameFont();
            if (font == null) return false;

            TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] == null || texts[i].font == font) continue;
                if (IsUnderPrizesPanel(texts[i].transform))
                    continue;
                texts[i].font = font;
                changed = true;
            }

            return changed;
        }

        private static bool IsUnderPrizesPanel(Transform t)
        {
            while (t != null)
            {
                if (t.name == "LottoPrizesPanel")
                    return true;
                t = t.parent;
            }

            return false;
        }

        public bool ApplySlotSprites()
        {
            Sprite closedSprite = SlotSprite();
            Sprite openedSprite = OpenSlotSprite();
            if (visualRoot == null) return false;
            if (closedSprite == null && openedSprite == null) return false;

            Transform slots = visualRoot.transform.Find("Board/Slots");
            if (slots == null) return false;

            bool changed = false;
            for (int i = 0; i < slots.childCount; i++)
            {
                Transform slot = slots.GetChild(i);
                var frame = slot.GetComponent<Image>();
                Transform labelTr = slot.Find("Face/Label");
                TMP_Text label = labelTr != null ? labelTr.GetComponent<TMP_Text>() : null;
                int number = 0;
                bool opened = label != null && int.TryParse(label.text, out number);

                if (frame != null)
                {
                    if (!opened)
                    {
                        if (closedSprite != null && (frame.sprite != closedSprite || frame.type != Image.Type.Simple))
                        {
                            frame.sprite = closedSprite;
                            frame.type = Image.Type.Simple;
                            changed = true;
                        }

                        if (frame.color != Color.white)
                        {
                            frame.color = Color.white;
                            changed = true;
                        }
                    }
                    else
                    {
                        // Keep every opened miss on the open sprite. Replacing it with the
                        // closed button made earlier misses look gray while later ones stayed brown.
                        Sprite use = openedSprite != null ? openedSprite : closedSprite;
                        if (use != null && (frame.sprite != use || frame.type != Image.Type.Simple))
                        {
                            frame.sprite = use;
                            frame.type = Image.Type.Simple;
                            changed = true;
                        }

                        Color tint = NumberIsInHeader(number) ? openColor : missColor;
                        if (frame.color != tint)
                        {
                            frame.color = tint;
                            changed = true;
                        }
                    }
                }

                Transform face = slot.Find("Face");
                var faceImage = face != null ? face.GetComponent<Image>() : null;
                if (faceImage != null && faceImage.enabled)
                {
                    faceImage.enabled = false;
                    changed = true;
                }
            }

#if UNITY_EDITOR
            if (changed && !Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
            return changed;
        }

        private Sprite SlotSprite()
        {
            if (slotSprite != null) return slotSprite;
            slotSprite = LoadKitSprite("UI-pack_Sprite_1_37");
            return slotSprite;
        }

        private Sprite OpenSlotSprite()
        {
            if (openSlotSprite != null) return openSlotSprite;
            openSlotSprite = LoadKitSprite("UI-pack_Sprite_1_46");
            return openSlotSprite;
        }

        private static Sprite LoadKitSprite(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return null;

#if UNITY_EDITOR
            UnityEngine.Object[] assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(
                "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_1.png");
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite found && found.name == spriteName)
                    return found;
            }
#endif
            return null;
        }

        private void RebindVisual()
        {
            headerLabels = new TMP_Text[headerCount];
            Transform header = visualRoot.transform.Find("Board/HeaderNumbers");
            if (header != null)
            {
                int count = Mathf.Min(headerCount, header.childCount);
                headerLabels = new TMP_Text[headerCount];
                for (int i = 0; i < count; i++)
                {
                    Transform number = header.GetChild(i).Find("Face/Number");
                    if (number != null)
                        headerLabels[i] = number.GetComponent<TMP_Text>();
                }
            }

            Transform slots = visualRoot.transform.Find("Board/Slots");
            int slotCount = slots != null ? slots.childCount : columns * rows;
            slotFaces = new Image[slotCount];
            slotLabels = new TMP_Text[slotCount];
            if (slotOpen == null || slotOpen.Length != slotCount)
                slotOpen = new bool[slotCount];

            for (int i = 0; i < slotCount; i++)
            {
                Transform slot = slots.GetChild(i);
                Transform face = slot.Find("Face");
                Transform label = slot.Find("Face/Label");
                if (face != null) slotFaces[i] = face.GetComponent<Image>();
                if (label != null) slotLabels[i] = label.GetComponent<TMP_Text>();
                int parsedNumber;
                slotOpen[i] = slotLabels[i] != null && int.TryParse(slotLabels[i].text, out parsedNumber);
                if (!slotOpen[i] && slotLabels[i] != null)
                    slotLabels[i].text = ClosedLabel;

                var frame = slot.GetComponent<Image>();
                if (frame != null)
                {
                    frame.raycastTarget = true;
                    WireSlotClick(slot.gameObject, frame, i);
                    if (slotOpen[i])
                    {
                        var slotButton = slot.GetComponent<Button>();
                        if (slotButton != null)
                            slotButton.interactable = false;
                    }
                }
            }

            Transform timer = visualRoot.transform.Find("Board/Timer");
            if (timer != null)
                timerLabel = timer.GetComponent<TMP_Text>();

            Transform close = visualRoot.transform.Find("LottoCloseButton");
            if (close != null)
            {
                var button = close.GetComponent<Button>();
                if (button != null)
                {
                    button.onClick.RemoveListener(HideBoard);
                    button.onClick.AddListener(HideBoard);
                }
            }

            var visualImage = visualRoot.GetComponent<Image>();
            if (visualImage != null)
                WireBackdropClose(visualRoot, visualImage);

            prizeMatchLabels = null;
            prizeMatchLabelRestColors = null;
            RefreshPrizeMatchLabels();
        }

        private void WireBackdropClose(GameObject root, Image backdropImage)
        {
            if (root == null || backdropImage == null) return;

            backdropImage.raycastTarget = true;
            var backdropButton = root.GetComponent<Button>();
            if (backdropButton == null)
                backdropButton = root.AddComponent<Button>();

            backdropButton.targetGraphic = backdropImage;
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.RemoveListener(HideBoard);
            backdropButton.onClick.AddListener(HideBoard);
        }

        private void WireSlotClick(GameObject slot, Image frame, int index)
        {
            var button = slot.GetComponent<Button>();
            if (button == null)
                button = slot.AddComponent<Button>();

            button.targetGraphic = frame;
            KeepSlotOpaque(button);
            button.onClick.RemoveAllListeners();
            int captured = index;
            button.onClick.AddListener(() => AskToOpenSlot(captured));
        }

    }
}
