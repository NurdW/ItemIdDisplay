using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using EFT.Trading;
using EFT.UI;
using HarmonyLib;
using SPT.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ItemIdDisplay
{
    // After the inspect window is shown, add a row under the item-type text
    // (top-left of the window) with the item's TemplateId and a copy icon button.
    internal class InfoWindowShowPatch : ModulePatch
    {
        private const string RowName = "ItemIdRow";
        private const string ButtonName = "CopyIdButton";

        private const float RowHeight = 16f;
        private const float ButtonWidth = 18f;
        private const float ButtonGap = 8f;

        // Offsets relative to the type label, in px.
        private const float RowIndent = 6f;
        private const float RowDrop = 10f;
        private const float RowDropWithTag = 28f;

        private static Sprite _hollowSquare;
        private static Sprite _solid;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(InfoWindow),
                "Show",
                new[]
                {
                    typeof(ItemContext),
                    typeof(IItemOwner),
                    typeof(Trader),
                    typeof(ItemUiContext),
                    typeof(ContextInteractions<EItemInfoButton>)
                });
        }

        [PatchPostfix]
        private static void Postfix(InfoWindow __instance, ItemContext itemContext)
        {
            try
            {
                var item = itemContext?.Item;
                if (__instance == null || item == null)
                {
                    return;
                }

                // Remember open windows so pressing the toggle key can add/remove
                // the row in windows that are already on screen.
                Track(__instance, itemContext);

                if (!Plugin.IdsEnabled.Value)
                {
                    RemoveRow(__instance);
                    return;
                }

                AddRow(__instance, itemContext);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"ItemIdDisplay: could not add id row — {ex.Message}");
            }
        }

        // Builds the id row + copy button. Idempotent: re-running replaces the old row.
        private static void AddRow(InfoWindow window, ItemContext itemContext)
        {
            try
            {
                var item = itemContext.Item;
                var labels = window._itemSpecificationPanel?._itemLabels;
                var typeText = labels?._itemType;
                var typeRt = typeText?.rectTransform;
                // Parent to the type label's own container so the row is glued to
                // this window's type text and moves with it (no world coords, no
                // cross-window mixups when several inspect windows exist).
                var parent = typeRt?.parent as RectTransform;
                if (parent == null)
                {
                    return;
                }

                DestroyChild(parent, RowName);
                DestroyChild(parent, ButtonName);

                string id = item.TemplateId;
                if (string.IsNullOrEmpty(id))
                {
                    return;
                }

                int uiLayer = typeText.gameObject.layer;
                bool tagVisible = IsTagVisible(labels);
                float drop = tagVisible ? RowDropWithTag : RowDrop;
                float typeH = typeRt.rect.height > 0f ? typeRt.rect.height : 15f;
                Vector2 basePos = typeRt.anchoredPosition;

                // --- ID text: clone the type label so font/material match the game ---
                var rowGo = UnityEngine.Object.Instantiate(typeText.gameObject, parent);
                rowGo.name = RowName;
                var idText = rowGo.GetComponent<TextMeshProUGUI>();
                idText.text = "ID: " + id;
                idText.color = new Color(0.62f, 0.62f, 0.62f);
                idText.enableWordWrapping = false;
                idText.raycastTarget = false;
                if (idText.enableAutoSizing)
                {
                    idText.enableAutoSizing = false;
                }
                var rowRt = (RectTransform)rowGo.transform;
                rowRt.anchorMin = typeRt.anchorMin;
                rowRt.anchorMax = typeRt.anchorMax;
                rowRt.pivot = typeRt.pivot;
                rowRt.sizeDelta = new Vector2(320f, RowHeight);
                rowRt.anchoredPosition = basePos + new Vector2(RowIndent, -typeH - drop);
                SetLayerRecursive(rowGo, uiLayer);
                rowGo.transform.SetAsLastSibling();

                // --- Copy button, to the right of the id text ---
                float textWidth = idText.GetPreferredValues(idText.text).x;

                var btnGo = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(parent, false);
                var btnRt = (RectTransform)btnGo.transform;
                btnRt.anchorMin = typeRt.anchorMin;
                btnRt.anchorMax = typeRt.anchorMax;
                btnRt.pivot = typeRt.pivot;
                btnRt.sizeDelta = new Vector2(ButtonWidth, RowHeight);
                btnRt.anchoredPosition = rowRt.anchoredPosition + new Vector2(textWidth + ButtonGap, 0f);

                var bg = btnGo.GetComponent<Image>();
                bg.sprite = SolidSprite();
                bg.color = new Color(1f, 1f, 1f, 0.25f);
                bg.raycastTarget = true;

                var btn = btnGo.GetComponent<Button>();
                btn.targetGraphic = bg;
                btn.interactable = true;
                btn.transition = Selectable.Transition.ColorTint;
                var colors = btn.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0.2f);
                colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
                colors.pressedColor = new Color(1.8f, 1.8f, 1.8f, 1f);
                colors.selectedColor = Color.white;
                colors.fadeDuration = 0.05f;
                btn.colors = colors;

                var iconColor = new Color(0.85f, 0.85f, 0.85f);
                var back = MakeIconSquare(btnGo.transform, new Vector2(2.2f, 2.2f), new Vector2(8f, 9f), iconColor);
                var front = MakeIconSquare(btnGo.transform, new Vector2(-1.2f, -1.2f), new Vector2(8f, 9f), iconColor);
                SetLayerRecursive(btnGo, uiLayer);
                btnGo.transform.SetAsLastSibling();

                // Raise the caption above the Contents panel so the button is not
                // occluded for raycasting (Contents otherwise covers this area).
                parent.SetAsLastSibling();

                var probe = btnGo.AddComponent<ClickProbe>();
                probe.Label = "copybtn";
                probe.OnClick = () =>
                {
                    GUIUtility.systemCopyBuffer = id;
                    var bi = back.GetComponent<Image>();
                    var fi = front.GetComponent<Image>();
                    if (bi != null) bi.color = Color.green;
                    if (fi != null) fi.color = Color.green;
                    if (Plugin.Instance != null)
                    {
                        Plugin.Instance.StartCoroutine(FlashBack(bi, fi, iconColor));
                    }
                };
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"ItemIdDisplay: could not add id row — {ex.Message}");
            }
        }

        // Takes the id row + copy button back out of one window (no-op if absent).
        private static void RemoveRow(InfoWindow window)
        {
            var parent = window._itemSpecificationPanel?._itemLabels?._itemType?.rectTransform?.parent as RectTransform;
            if (parent == null)
            {
                return;
            }
            DestroyChild(parent, RowName);
            DestroyChild(parent, ButtonName);
        }

        // --- live refresh on toggle -------------------------------------------------
        // Weak refs so closed/forgotten windows can still be garbage-collected.
        private class TrackedWindow
        {
            public WeakReference<InfoWindow> Window;
            public WeakReference<ItemContext> Context;
        }

        private static readonly List<TrackedWindow> _shown = new List<TrackedWindow>();

        private static void Track(InfoWindow window, ItemContext context)
        {
            Prune();
            foreach (var t in _shown)
            {
                if (t.Window.TryGetTarget(out var w) && w == window)
                {
                    // Same window reopened (possibly with a different item) — refresh its context.
                    t.Context = new WeakReference<ItemContext>(context);
                    return;
                }
            }
            _shown.Add(new TrackedWindow
            {
                Window = new WeakReference<InfoWindow>(window),
                Context = new WeakReference<ItemContext>(context),
            });
        }

        private static void Prune()
        {
            // Unity's == treats destroyed objects as null, so closed windows drop out here.
            _shown.RemoveAll(t => !t.Window.TryGetTarget(out var w) || w == null);
        }

        // Called after the toggle flips (key press or F12 menu change): re-applies or
        // strips the row in every inspect window that is currently open.
        internal static void RefreshOpenWindows()
        {
            try
            {
                Prune();
                foreach (var t in _shown)
                {
                    if (!t.Window.TryGetTarget(out var win) || win == null)
                    {
                        continue;
                    }
                    if (!win.gameObject.activeInHierarchy)
                    {
                        continue; // window closed but not yet collected
                    }
                    if (!t.Context.TryGetTarget(out var ctx) || ctx?.Item == null)
                    {
                        continue;
                    }

                    if (Plugin.IdsEnabled.Value)
                    {
                        AddRow(win, ctx);
                    }
                    else
                    {
                        RemoveRow(win);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"ItemIdDisplay: refresh failed — {ex.Message}");
            }
        }

        // Copy on pointer-DOWN + eventData.Use() so the window drag handler cannot
        // capture the press and swallow the click.
        private class ClickProbe : MonoBehaviour, IPointerDownHandler
        {
            public string Label = "btn";
            public Action OnClick;

            public void OnPointerDown(PointerEventData eventData)
            {
                eventData.Use();
                OnClick?.Invoke();
            }
        }

        private static GameObject MakeIconSquare(Transform parent, Vector2 offset, Vector2 size, Color color)
        {
            var go = new GameObject("IconSquare", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = HollowSquareSprite();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static bool IsTagVisible(ItemInfoWindowLabels labels)
        {
            var t = labels.transform.Find("Caption Panel/TagPanel");
            if (t == null)
            {
                t = labels.transform.Find("TagPanel");
            }
            return t != null && t.gameObject.activeSelf;
        }

        private static void DestroyChild(RectTransform parent, string name)
        {
            var old = parent.Find(name);
            if (old != null)
            {
                UnityEngine.Object.Destroy(old.gameObject);
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }

        private static IEnumerator FlashBack(Image a, Image b, Color restore)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            if (a != null) a.color = restore;
            if (b != null) b.color = restore;
        }

        private static Sprite SolidSprite()
        {
            if (_solid == null)
            {
                var tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _solid = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
                _solid.hideFlags = HideFlags.HideAndDontSave;
            }
            return _solid;
        }

        private static Sprite HollowSquareSprite()
        {
            if (_hollowSquare == null)
            {
                const int s = 16;
                const int border = 2;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                var clear = new Color(0, 0, 0, 0);
                var px = new Color[s * s];
                for (int y = 0; y < s; y++)
                {
                    for (int x = 0; x < s; x++)
                    {
                        bool edge = x < border || x >= s - border || y < border || y >= s - border;
                        px[y * s + x] = edge ? Color.white : clear;
                    }
                }
                tex.SetPixels(px);
                tex.Apply();
                _hollowSquare = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                _hollowSquare.hideFlags = HideFlags.HideAndDontSave;
            }
            return _hollowSquare;
        }
    }
}
