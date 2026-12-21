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
    // The id is shown as a compact attribute tag in the bottom row of the inspect
    // window — the same row as "Cannot be listed on flea market" / "Cash balance".
    // The game builds that row from item.Attributes inside RecreateAttributeBars,
    // so we inject a temporary fake attribute while that method runs (the same
    // trick Interface10 uses for its flea-market tag) and let the game lay the tag
    // out itself. Clicking the tag copies the raw id to the clipboard.

    // Shared helpers for the id tag.
    internal static class IdTag
    {
        // Fake attribute id. Interface10 uses 7001 for its flea tag; we pick the
        // next free number to avoid colliding with it.
        internal const int AttributeId = 7002;
        internal const string AttributeName = "itemid/TemplateId";

        private static Sprite _icon;
        private static Sprite _solid;

        // 1x1 white pixel — an Image needs real geometry to be hit-tested.
        internal static Sprite SolidSprite()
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

        // Copy glyph: two overlapping square outlines, drawn once at runtime so
        // the mod ships no binary assets. 14x14 matches the other compact tags.
        internal static Sprite Icon()
        {
            if (_icon == null)
            {
                const int s = 14;
                var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
                var px = new Color[s * s];
                var clear = new Color(0, 0, 0, 0);
                var ink = Color.white;
                for (int i = 0; i < px.Length; i++)
                {
                    px[i] = clear;
                }
                // Back sheet (top-left), front sheet (bottom-right) drawn over it.
                Outline(px, s, 1, 7, 6, 12, ink);
                Outline(px, s, 5, 1, 12, 8, ink);
                tex.SetPixels(px);
                tex.Apply();
                _icon = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
                _icon.hideFlags = HideFlags.HideAndDontSave;
            }
            return _icon;
        }

        // 1px rectangular outline inside [x0..x1] x [y0..y1].
        private static void Outline(Color[] px, int s, int x0, int y0, int x1, int y1, Color c)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    bool edge = x == x0 || x == x1 || y == y0 || y == y1;
                    if (edge)
                    {
                        px[y * s + x] = c;
                    }
                }
            }
        }

        // Copy on pointer-DOWN + eventData.Use() so the window drag handler cannot
        // capture the press and swallow the click (same as the old copy button).
        internal class ClickProbe : MonoBehaviour, IPointerDownHandler
        {
            public Action OnClick;

            public void OnPointerDown(PointerEventData eventData)
            {
                eventData.Use();
                OnClick?.Invoke();
            }
        }

        internal static IEnumerator FlashBack(TextMeshProUGUI text, Color restore)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            if (text != null)
            {
                text.color = restore;
            }
        }
    }

    // Remembers open inspect windows so the toggle key can refresh their tag row.
    internal class InfoWindowShowPatch : ModulePatch
    {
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
        private static void Postfix(InfoWindow __instance)
        {
            try
            {
                Track(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"ItemIdDisplay: could not track inspect window — {ex.Message}");
            }
        }

        // Weak refs so closed/forgotten windows can still be garbage-collected.
        private static readonly List<WeakReference<InfoWindow>> _shown = new List<WeakReference<InfoWindow>>();

        private static void Track(InfoWindow window)
        {
            Prune();
            foreach (var wr in _shown)
            {
                if (wr.TryGetTarget(out var w) && w == window)
                {
                    return;
                }
            }
            _shown.Add(new WeakReference<InfoWindow>(window));
        }

        private static void Prune()
        {
            // Unity's == treats destroyed objects as null, so closed windows drop out here.
            _shown.RemoveAll(wr => !wr.TryGetTarget(out var w) || w == null);
        }

        // Called after the toggle flips (key press or F12 menu change): rebuilds the
        // tag row in every inspect window that is currently open. The attribute-bars
        // prefix decides whether the id tag goes in, so this works for both directions.
        internal static void RefreshOpenWindows()
        {
            try
            {
                Prune();
                foreach (var wr in _shown)
                {
                    if (!wr.TryGetTarget(out var win) || win == null)
                    {
                        continue;
                    }
                    if (!win.gameObject.activeInHierarchy)
                    {
                        continue; // window closed but not yet collected
                    }
                    var panel = win._itemSpecificationPanel;
                    if (panel == null)
                    {
                        continue;
                    }
                    panel.RecreateAttributeBars();
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"ItemIdDisplay: refresh failed — {ex.Message}");
            }
        }
    }

    // Injects the temporary "ID: ..." compact attribute while the game rebuilds the
    // bottom tag row. Only for inspect windows (InfoWindow), only while enabled.
    internal class AttributeBarsPatch : ModulePatch
    {
        private static readonly AccessTools.FieldRef<ItemSpecificationPanel, Item> PanelItem =
            AccessTools.FieldRefAccess<ItemSpecificationPanel, Item>("_item");

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemSpecificationPanel), "RecreateAttributeBars");
        }

        [PatchPrefix]
        private static void Prefix(ItemSpecificationPanel __instance, out ItemAttribute __state)
        {
            __state = null;
            try
            {
                if (!Plugin.IdsEnabled.Value)
                {
                    return;
                }
                // Inspect windows only — the spec panel is reused by handbook/trader views.
                if (__instance.GetComponentInParent<InfoWindow>() == null)
                {
                    return;
                }
                var item = PanelItem(__instance);
                string id = item?.TemplateId;
                if (string.IsNullOrEmpty(id) || item.Attributes == null)
                {
                    return;
                }

                var attr = new ItemAttribute((EItemAttributeId)IdTag.AttributeId)
                {
                    Name = IdTag.AttributeName,
                    DisplayNameFunc = () => "ID: " + id,
                    StringValue = () => id,
                    DisplayType = () => EItemAttributeDisplayType.Compact,
                    IsTextValueDisplayable = false,
                };
                // Appended last so the id tag lands right of the game's own tags.
                item.Attributes.Add(attr);
                __state = attr;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"ItemIdDisplay: could not add id tag — {ex.Message}");
            }
        }

        // The attribute only needs to exist while the row is being built; the panels
        // keep showing it afterwards. Removing it here keeps item.Attributes clean.
        [PatchFinalizer]
        private static void Finalizer(ItemSpecificationPanel __instance, ItemAttribute __state)
        {
            if (__state == null)
            {
                return;
            }
            try
            {
                PanelItem(__instance)?.Attributes?.Remove(__state);
            }
            catch
            {
                // Nothing sensible to do on a cleanup failure.
            }
        }
    }

    // Gives the fake attribute an icon so the tag looks like the others.
    internal class AttributeIconPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(StaticIcons), "GetAttributeIcon", new[] { typeof(Enum) });
        }

        [PatchPrefix]
        private static bool Prefix(Enum id, ref Sprite __result)
        {
            if (id is EItemAttributeId attrId && (int)attrId == IdTag.AttributeId)
            {
                __result = IdTag.Icon();
                return false;
            }
            return true;
        }
    }

    // Makes the id tag clickable: click = copy the raw id, text flashes green.
    internal class CompactTagShowPatch : ModulePatch
    {
        private static readonly AccessTools.FieldRef<CompactCharacteristicPanel, ItemAttribute> PanelAttribute =
            AccessTools.FieldRefAccess<CompactCharacteristicPanel, ItemAttribute>("ItemAttribute");

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(
                typeof(CompactCharacteristicPanel),
                "Show",
                new[] { typeof(ItemAttribute), typeof(SimpleTooltip), typeof(bool), typeof(int) });
        }

        [PatchPostfix]
        private static void Postfix(CompactCharacteristicPanel __instance)
        {
            try
            {
                var attr = PanelAttribute(__instance);
                if (attr?.Id is not EItemAttributeId attrId || (int)attrId != IdTag.AttributeId)
                {
                    return;
                }

                string id = attr.StringValue?.Invoke();
                if (string.IsNullOrEmpty(id))
                {
                    return;
                }

                var nameText = __instance.NameText;

                // Copy action, attached in two places (see below) so whichever
                // graphic the pointer actually hits bubbles the press to a handler.
                void Copy()
                {
                    GUIUtility.systemCopyBuffer = id;
                    Plugin.Log?.LogDebug($"ItemIdDisplay: id copied to clipboard ({id})");
                    if (nameText != null)
                    {
                        var restore = nameText.color;
                        nameText.color = Color.green;
                        if (Plugin.Instance != null)
                        {
                            Plugin.Instance.StartCoroutine(IdTag.FlashBack(nameText, restore));
                        }
                    }
                }

                // 1) Handler on the tag root: any press on a raycastable child
                //    (box background, icon, text) bubbles up to this.
                var rootProbe = __instance.GetComponent<IdTag.ClickProbe>();
                if (rootProbe == null)
                {
                    rootProbe = __instance.gameObject.AddComponent<IdTag.ClickProbe>();
                }
                rootProbe.OnClick = Copy;

                // 2) Invisible full-cover click layer, in case the tag's own
                //    graphics are not raycast targets. Uses a near-invisible
                //    solid sprite (a null-sprite Image can skip hit-testing).
                var old = __instance.transform.Find("IdCopyClickArea");
                if (old != null)
                {
                    UnityEngine.Object.Destroy(old.gameObject);
                }
                var go = new GameObject("IdCopyClickArea", typeof(RectTransform), typeof(Image), typeof(IdTag.ClickProbe));
                go.transform.SetParent(__instance.transform, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.sizeDelta = new Vector2(Mathf.Max(rt.sizeDelta.x, 40f), Mathf.Max(rt.sizeDelta.y, 16f));
                rt.SetAsLastSibling();
                var img = go.GetComponent<Image>();
                img.sprite = IdTag.SolidSprite();
                img.color = new Color(1f, 1f, 1f, 0.01f);
                img.raycastTarget = true;
                go.layer = __instance.gameObject.layer;
                go.GetComponent<IdTag.ClickProbe>().OnClick = Copy;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"ItemIdDisplay: could not make id tag clickable — {ex.Message}");
            }
        }
    }
}
