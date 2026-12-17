using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LevelBrowser
{
    // Mirrors the native ticket tab layout so the extra story option expands the
    // ticket, shifts TicketNumber below the final row, and cleans up on hide/unload.
    internal sealed class StoryEntry : MonoBehaviour
    {
        RectTransform panel;
        RectTransform ticket;
        GameObject spareRow;
        bool spareRowHidden;
        T17Button template;
        T17Button button;
        FrontendCampaignTabOptions menu;
        Selectable originalTop;
        T17EventSystem eventSystem;
        bool atTop;
        float extension;

        internal static int TargetSiblingIndex(int current, int insertBefore) =>
            current < insertBefore ? insertBefore - 1 : insertBefore;

        internal void Initialize(RectTransform background, T17Button source, string name, Action click)
        {
            panel = background;
            template = source;
            ticket = panel.Find("TicketNumber") as RectTransform;
            menu = GetComponent<FrontendCampaignTabOptions>();
            for (int i = source.transform.GetSiblingIndex() + 1; i < panel.childCount; i++)
            {
                var child = panel.GetChild(i);
                if (child.name != "Empty" || !child.gameObject.activeSelf || child.childCount != 0) continue;
                var text = child.GetComponent<T17Text>();
                if (text && string.IsNullOrEmpty(text.text) && !child.GetComponent<Selectable>())
                {
                    spareRow = child.gameObject;
                    break;
                }
            }
            var clone = Instantiate(source.gameObject, panel, false);
            clone.name = name;
            clone.SetActive(false);
            button = clone.GetComponent<T17Button>();
            Place(false);
            foreach (var trigger in clone.GetComponents<EventTrigger>())
                DestroyImmediate(trigger);
            button.OnButtonSelect = null;
            button.OnButtonDeselect = null;
            button.OnButtonMove = null;
            button.OnButtonPointerEnter = null;
            button.OnButtonPointerExit = null;
            button.m_bShowTooltip = false;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => click());
            button.interactable = true;
        }

        void Place(bool top)
        {
            if (!button || !panel || !template) return;
            atTop = top;
            int anchor;
            if (top)
            {
                // Continue can be inactive when there is no previous save.
                anchor = template.transform.GetSiblingIndex();
                for (int i = 0; i < panel.childCount; i++)
                {
                    var child = panel.GetChild(i);
                    if (child == button.transform || !child.GetComponent<T17Button>()) continue;
                    anchor = i;
                    break;
                }
            }
            else if (spareRow) anchor = spareRow.transform.GetSiblingIndex();
            else if (ticket) anchor = ticket.GetSiblingIndex();
            else anchor = template.transform.GetSiblingIndex() + 1;
            int target = TargetSiblingIndex(button.transform.GetSiblingIndex(), anchor);
            if (button.transform.GetSiblingIndex() != target)
            {
                button.transform.SetSiblingIndex(target);
                LayoutRebuilder.MarkLayoutForRebuild(panel);
            }
        }

        internal void SetLabel(string label)
        {
            if (!button) return;
            foreach (var text in button.GetComponentsInChildren<T17Text>(true))
            {
                text.m_NonLocalizedKeyboardText = string.Empty;
                text.SetNonLocalizedText(label);
            }
        }

        internal void Refresh(bool visible, string label, GamepadUser user, bool top)
        {
            if (!button || !panel) return;
            SetLabel(label);
            eventSystem = user == null ? null : T17EventSystemsManager.Instance.GetEventSystemForGamepadUser(user);
            button.SetEventSystem(eventSystem);
            if (!visible && eventSystem && eventSystem.currentSelectedGameObject == button.gameObject)
                eventSystem.SetSelectedGameObject(FallbackOption().gameObject);
            UnlinkNavigation();
            Place(top);
            button.gameObject.SetActive(visible);
            UpdateSpareRow(visible);
            var layout = panel.GetComponent<HorizontalOrVerticalLayoutGroup>();
            float height = ((RectTransform)template.transform).rect.height + (layout ? layout.spacing : 0f);
            Resize(visible && !spareRowHidden ? height : 0f);
            if (visible) LinkNavigation();
        }

        void UpdateSpareRow(bool visible)
        {
            if (!spareRow)
            {
                spareRowHidden = false;
                return;
            }
            if (visible && spareRow.activeSelf)
            {
                spareRowHidden = true;
                spareRow.SetActive(false);
            }
            else if (!visible && spareRowHidden)
            {
                spareRowHidden = false;
                spareRow.SetActive(true);
            }
        }

        T17Button PreviousOption()
        {
            for (int i = button.transform.GetSiblingIndex() - 1; i >= 0; i--)
            {
                var child = panel.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                var candidate = child.GetComponent<T17Button>();
                if (candidate && candidate.IsInteractable()) return candidate;
            }
            return template;
        }

        T17Button NextOption()
        {
            for (int i = button.transform.GetSiblingIndex() + 1; i < panel.childCount; i++)
            {
                var child = panel.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                var candidate = child.GetComponent<T17Button>();
                if (candidate && candidate.IsInteractable()) return candidate;
            }
            return template;
        }

        T17Button FallbackOption() => atTop ? NextOption() : PreviousOption();

        void LinkNavigation()
        {
            UnlinkNavigation();
            if (atTop)
            {
                if (menu)
                {
                    originalTop = menu.m_BorderSelectables.selectOnUp;
                    menu.m_BorderSelectables.selectOnUp = button;
                }
                var next = NextOption();
                var nextNav = next.navigation;
                var previous = nextNav.selectOnUp == button ? null : nextNav.selectOnUp;
                var nav = nextNav;
                nav.selectOnUp = previous;
                nav.selectOnDown = next;
                button.navigation = nav;
                nextNav.selectOnUp = button;
                next.navigation = nextNav;
                if (previous && previous != next)
                {
                    var prevNav = previous.navigation;
                    if (prevNav.selectOnDown == next)
                    {
                        prevNav.selectOnDown = button;
                        previous.navigation = prevNav;
                    }
                }
                return;
            }
            var above = PreviousOption();
            var aboveNav = above.navigation;
            var below = aboveNav.selectOnDown == button ? null : aboveNav.selectOnDown;
            var bottomNav = aboveNav;
            bottomNav.selectOnUp = above;
            bottomNav.selectOnDown = below;
            button.navigation = bottomNav;
            aboveNav.selectOnDown = button;
            above.navigation = aboveNav;
            if (below && below != above)
            {
                var belowNav = below.navigation;
                if (belowNav.selectOnUp == above)
                {
                    belowNav.selectOnUp = button;
                    below.navigation = belowNav;
                }
            }
        }

        void UnlinkNavigation()
        {
            if (!button) return;
            if (menu && menu.m_BorderSelectables.selectOnUp == button)
                menu.m_BorderSelectables.selectOnUp = originalTop;
            var nav = button.navigation;
            var up = nav.selectOnUp;
            var down = nav.selectOnDown;
            if (up && up != button)
            {
                var upNav = up.navigation;
                if (upNav.selectOnDown == button)
                {
                    upNav.selectOnDown = down == button ? null : down;
                    up.navigation = upNav;
                }
            }
            if (down && down != button)
            {
                var downNav = down.navigation;
                if (downNav.selectOnUp == button)
                {
                    downNav.selectOnUp = up == button ? null : up;
                    down.navigation = downNav;
                }
            }
            nav.selectOnUp = null;
            nav.selectOnDown = null;
            button.navigation = nav;
        }

        void Resize(float target)
        {
            float delta = target - extension;
            if (Mathf.Abs(delta) < 0.01f) return;
            if (panel == transform)
            {
                float height = panel.rect.height;
                float next = height + delta;
                if (next <= 0f) return;
                panel.sizeDelta += new Vector2(0f, delta);
                panel.pivot = new Vector2(panel.pivot.x, 1f - (1f - panel.pivot.y) * height / next);
            }
            else panel.offsetMin -= new Vector2(0f, delta);
            if (ticket)
            {
                var element = ticket.GetComponent<LayoutElement>();
                if (!element || element.ignoreLayout)
                    ticket.anchoredPosition -= new Vector2(0f, delta);
            }
            extension = target;
            LayoutRebuilder.MarkLayoutForRebuild(panel);
        }

        internal void Remove()
        {
            if (button && template && eventSystem && eventSystem.currentSelectedGameObject == button.gameObject)
                eventSystem.SetSelectedGameObject(FallbackOption().gameObject);
            UnlinkNavigation();
            UpdateSpareRow(false);
            if (panel) Resize(0f);
            if (button)
            {
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }
            Destroy(this);
        }
    }
}
