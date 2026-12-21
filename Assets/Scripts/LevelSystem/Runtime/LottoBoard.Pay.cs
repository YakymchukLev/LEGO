using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    public partial class LottoBoard : MonoBehaviour
    {
        private void AskToOpenSlot(int index)
        {
            if (slotOpen == null || index < 0 || index >= slotOpen.Length || slotOpen[index])
                return;

            pendingSlot = index;
            EnsurePayPanel();
            if (payPanel == null)
            {
                RevealSlot(index);
                return;
            }

            if (payGemCostLabel != null)
                payGemCostLabel.text = slotGemCost.ToString();
            if (payGemIcon != null && payGemIcon.sprite == null)
                payGemIcon.sprite = GemSprite();
            if (payMessage != null)
                payMessage.text = "";

            payPanel.SetActive(true);
            payPanel.transform.SetAsLastSibling();
        }

        private void OnPayWithAd()
        {
            if (pendingSlot < 0) return;
            int index = pendingSlot;
            HidePayPanel();
            RevealSlot(index);
        }

        private void OnPayWithGems()
        {
            if (pendingSlot < 0) return;

            GemManager gems = GemManager.Instance;
            if (gems == null || !gems.SpendGems(slotGemCost))
            {
                OpenShopLikeBalance();
                return;
            }

            int index = pendingSlot;
            HidePayPanel();
            RevealSlot(index);
        }

        private void OnPayCancel()
        {
            HidePayPanel();
        }

        private void OpenShopLikeBalance()
        {
            if (MenuShopVideoPanel.IsShopOpen) return;

            HidePayPanel();
            HideBoard(true);

            if (GameSettingsManager.HasInstance)
            {
                GameSettingsManager.Instance.PlayClickSound();
                GameSettingsManager.Instance.TriggerHaptic();
            }

            MenuShopVideoPanel.OpenShop();
        }

        private void HidePayPanel()
        {
            pendingSlot = -1;
            if (payGemButtonRect != null)
                payGemButtonRect.anchoredPosition = new Vector2(0f, 28f);
            if (payPanel != null)
                payPanel.SetActive(false);
        }

        private bool EnsurePayPanel()
        {
            if (visualRoot == null) return false;

            Transform existing = visualRoot.transform.Find("LottoPayPanel");
            if (existing != null)
            {
                BindPayPanel(existing);
                return false;
            }

            Sprite sprite = GetRoundedSprite();
            var root = CreateUiObject("LottoPayPanel", visualRoot.transform);
            Stretch(root.GetComponent<RectTransform>());

            var dim = root.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.04f, 0.12f, 0.72f);
            var dimButton = root.AddComponent<Button>();
            dimButton.targetGraphic = dim;
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(OnPayCancel);

            var card = CreateUiObject("Card", root.transform);
            var cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(560f, 420f);
            var cardImage = card.AddComponent<Image>();
            cardImage.sprite = sprite;
            cardImage.type = Image.Type.Sliced;
            cardImage.color = new Color(0.10f, 0.28f, 0.72f, 1f);

            var title = CreateLabel(card.transform, "Title", "OPEN SLOT", 40f, new Vector2(0f, 150f), new Vector2(480f, 56f));
            title.color = Color.white;

            var gemButton = CreateChoiceButton(card.transform, "GemButton", new Vector2(0f, 28f), new Vector2(460f, 92f), new Color(0.14f, 0.72f, 0.35f, 1f));
            payGemButtonRect = gemButton.GetComponent<RectTransform>();
            var gemIconGo = CreateUiObject("GemIcon", gemButton.transform);
            var gemIconRect = gemIconGo.GetComponent<RectTransform>();
            gemIconRect.anchorMin = new Vector2(0.5f, 0.5f);
            gemIconRect.anchorMax = new Vector2(0.5f, 0.5f);
            gemIconRect.pivot = new Vector2(1f, 0.5f);
            gemIconRect.anchoredPosition = new Vector2(-8f, 0f);
            gemIconRect.sizeDelta = new Vector2(58f, 58f);
            payGemIcon = gemIconGo.AddComponent<Image>();
            payGemIcon.sprite = GemSprite();
            payGemIcon.preserveAspect = true;
            payGemIcon.raycastTarget = false;

            var costGo = CreateUiObject("Cost", gemButton.transform);
            var costRect = costGo.GetComponent<RectTransform>();
            costRect.anchorMin = new Vector2(0.5f, 0.5f);
            costRect.anchorMax = new Vector2(0.5f, 0.5f);
            costRect.pivot = new Vector2(0f, 0.5f);
            costRect.anchoredPosition = new Vector2(8f, 0f);
            costRect.sizeDelta = new Vector2(140f, 70f);
            payGemCostLabel = costGo.AddComponent<TextMeshProUGUI>();
            payGemCostLabel.text = slotGemCost.ToString();
            payGemCostLabel.fontSize = 42f;
            payGemCostLabel.fontStyle = FontStyles.Bold;
            payGemCostLabel.alignment = TextAlignmentOptions.MidlineLeft;
            payGemCostLabel.color = Color.white;
            payGemCostLabel.raycastTarget = false;
            ApplyProjectFont(payGemCostLabel);
            gemButton.onClick.AddListener(OnPayWithGems);

            var adButton = CreateChoiceButton(card.transform, "AdButton", new Vector2(0f, -84f), new Vector2(460f, 84f), new Color(0.38f, 0.32f, 0.88f, 1f));
            var adLabel = CreateLabel(adButton.transform, "Label", "WATCH AD", 32f, Vector2.zero, new Vector2(420f, 70f));
            adLabel.color = Color.white;
            adButton.onClick.AddListener(OnPayWithAd);

            var closeGo = CreateUiObject("PayClose", card.transform);
            var closeRect = closeGo.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-16f, -16f);
            closeRect.sizeDelta = new Vector2(56f, 56f);
            var closeImage = closeGo.AddComponent<Image>();
            closeImage.sprite = sprite;
            closeImage.type = Image.Type.Sliced;
            closeImage.color = new Color(0.20f, 0.55f, 0.95f, 1f);
            var closeButton = closeGo.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.onClick.AddListener(OnPayCancel);
            var closeLabel = CreateLabel(closeGo.transform, "X", "X", 28f, Vector2.zero, new Vector2(56f, 56f));
            closeLabel.color = Color.white;

            payMessage = CreateLabel(card.transform, "Message", "", 24f, new Vector2(0f, -168f), new Vector2(480f, 40f));
            payMessage.color = new Color(1f, 0.35f, 0.35f, 1f);

            payPanel = root;
            payPanel.SetActive(false);

#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
            return true;
        }

        private void BindPayPanel(Transform root)
        {
            payPanel = root.gameObject;
            var dimButton = root.GetComponent<Button>();
            if (dimButton != null)
            {
                dimButton.onClick.RemoveListener(OnPayCancel);
                dimButton.onClick.AddListener(OnPayCancel);
            }

            Transform gem = root.Find("Card/GemButton");
            if (gem != null)
            {
                payGemButtonRect = gem as RectTransform;
                payGemIcon = gem.Find("GemIcon") != null ? gem.Find("GemIcon").GetComponent<Image>() : null;
                payGemCostLabel = gem.Find("Cost") != null ? gem.Find("Cost").GetComponent<TMP_Text>() : null;
                var gemButton = gem.GetComponent<Button>();
                if (gemButton != null)
                {
                    gemButton.onClick.RemoveListener(OnPayWithGems);
                    gemButton.onClick.AddListener(OnPayWithGems);
                }
            }

            Transform ad = root.Find("Card/AdButton");
            if (ad != null)
            {
                var adButton = ad.GetComponent<Button>();
                if (adButton != null)
                {
                    adButton.onClick.RemoveListener(OnPayWithAd);
                    adButton.onClick.AddListener(OnPayWithAd);
                }
            }

            Transform close = root.Find("Card/PayClose");
            if (close != null)
            {
                var closeButton = close.GetComponent<Button>();
                if (closeButton != null)
                {
                    closeButton.onClick.RemoveListener(OnPayCancel);
                    closeButton.onClick.AddListener(OnPayCancel);
                }
            }

            Transform message = root.Find("Card/Message");
            if (message != null)
                payMessage = message.GetComponent<TMP_Text>();

            Transform title = root.Find("Card/Title");
            if (title != null)
            {
                TMP_Text titleLabel = title.GetComponent<TMP_Text>();
                if (titleLabel != null)
                    titleLabel.text = "OPEN SLOT";
            }

            Transform adLabel = root.Find("Card/AdButton/Label");
            if (adLabel != null)
            {
                TMP_Text adText = adLabel.GetComponent<TMP_Text>();
                if (adText != null)
                    adText.text = "WATCH AD";
            }
        }

        private Button CreateChoiceButton(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var buttonGo = CreateUiObject(name, parent);
            var rect = buttonGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = buttonGo.AddComponent<Image>();
            image.sprite = GetRoundedSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            var button = buttonGo.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private TMP_Text CreateLabel(Transform parent, string name, string text, float fontSize, Vector2 position, Vector2 size)
        {
            var labelGo = CreateUiObject(name, parent);
            var rect = labelGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            ApplyProjectFont(label);
            return label;
        }

        private static Sprite GemSprite()
        {
            if (gemSprite != null) return gemSprite;

            gemSprite = Resources.Load<Sprite>("Sprites/gem_icon");
#if UNITY_EDITOR
            if (gemSprite == null)
                gemSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Sprites/gem_icon.png");
#endif
            if (gemSprite != null) return gemSprite;

            Image[] images = FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null && images[i].name == "GemIcon" && images[i].sprite != null)
                {
                    gemSprite = images[i].sprite;
                    return gemSprite;
                }
            }

            return null;
        }

        private static void KeepSlotOpaque(Button button)
        {
            button.transition = Selectable.Transition.None;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static Sprite GetRoundedSprite()
        {
            if (roundedSprite != null) return roundedSprite;

            const int size = 64;
            const int radius = 18;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var fill = new Color32(255, 255, 255, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inside = IsInsideRoundRect(x, y, size, radius);
                    pixels[y * size + x] = inside ? fill : new Color32(255, 255, 255, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            roundedSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            roundedSprite.name = "LottoRounded";
            return roundedSprite;
        }

        private static bool IsInsideRoundRect(int x, int y, int size, int radius)
        {
            int left = radius;
            int right = size - 1 - radius;
            int bottom = radius;
            int top = size - 1 - radius;
            if (x >= left && x <= right) return true;
            if (y >= bottom && y <= top) return true;

            int cx = x < left ? left : right;
            int cy = y < bottom ? bottom : top;
            int dx = x - cx;
            int dy = y - cy;
            return dx * dx + dy * dy <= radius * radius;
        }
    }
}
