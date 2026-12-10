using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TrainGoesRight.ModKit.Ui
{
    public static class UiClone
    {
        public static GameObject Container(GameObject source, string name)
        {
            if (source == null)
            {
                MelonLogger.Warning("ModKit UI: clone source is missing");
                return null;
            }

            return Clone(source, source.transform.parent, name);
        }

        public static void CopyRect(GameObject source, GameObject target)
        {
            if (source == null || target == null)
            {
                return;
            }

            try
            {
                var src = UiUtil.Rect(source);
                var dst = UiUtil.Rect(target);
                if (src == null || dst == null)
                {
                    return;
                }

                dst.anchorMin = src.anchorMin;
                dst.anchorMax = src.anchorMax;
                dst.pivot = src.pivot;
                dst.anchoredPosition = src.anchoredPosition;
                dst.sizeDelta = src.sizeDelta;
                dst.localScale = src.localScale;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: rect copy failed: " + ex.Message);
            }
        }

        public static void StripScripts(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                foreach (var behaviour in root.GetComponentsInChildren<Behaviour>(true))
                {
                    if (behaviour == null || IsKept(behaviour))
                    {
                        continue;
                    }

                    try
                    {
                        behaviour.enabled = false;
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: cloned script disable failed: " + ex.Message);
            }
        }

        public static void ClearListeners(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                {
                    ClearButton(button);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: listener reset failed: " + ex.Message);
            }
        }

        public static Button RebuildButton(GameObject root)
        {
            if (root == null)
            {
                MelonLogger.Warning("ModKit UI: cannot rebuild a button on a missing object");
                return null;
            }

            Button old = null;
            try
            {
                var buttons = root.GetComponentsInChildren<Button>(true);
                if (buttons.Length > 0)
                {
                    old = buttons[0];
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: button lookup failed: " + ex.Message);
                return null;
            }

            if (old == null)
            {
                MelonLogger.Warning("ModKit UI: cloned object has no Button component");
                return null;
            }

            try
            {
                var target = old.targetGraphic;
                var transition = old.transition;
                var colors = old.colors;
                var sprites = old.spriteState;
                var animation = old.animationTriggers;
                var navigation = old.navigation;
                var host = old.gameObject;

                var keep = new HashSet<IntPtr>();
                foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
                {
                    if (graphic != null)
                    {
                        keep.Add(graphic.Pointer);
                    }
                }

                foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (label != null)
                    {
                        keep.Add(label.Pointer);
                    }
                }

                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null || keep.Contains(behaviour.Pointer))
                    {
                        continue;
                    }

                    UnityEngine.Object.DestroyImmediate(behaviour);
                }

                var button = host.AddComponent<Button>();
                button.targetGraphic = target;
                button.transition = transition;
                button.colors = colors;
                button.spriteState = sprites;
                button.animationTriggers = animation;
                button.navigation = navigation;
                return button;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: button rebuild failed: " + ex);
                return null;
            }
        }

        public static GameObject NativeButton(GameObject template, Transform parent,
            string name, string label, Action onClick)
        {
            var clone = Clone(template, parent, name);
            if (clone == null)
            {
                return null;
            }

            CopyRect(template, clone);
            StripScripts(clone);
            ClearListeners(clone);
            UiText.SetAll(clone, label);
            KeepVisible(clone);

            var button = RebuildButton(clone);
            if (button == null)
            {
                MelonLogger.Warning("ModKit UI: cloned button '" + name + "' cannot be rebuilt");
                UnityEngine.Object.Destroy(clone);
                return null;
            }

            KeepVisible(clone);
            UiText.SetAll(clone, label);
            button.enabled = true;
            button.interactable = true;
            if (onClick != null)
            {
                AddClick(button, onClick);
            }

            return clone;
        }

        public static GameObject NativePanel(GameObject template, string name, string title = null)
        {
            if (template == null)
            {
                MelonLogger.Warning("ModKit UI: settings panel template is missing");
                return null;
            }

            var root = UiRoot.Get();
            if (root == null)
            {
                return null;
            }

            var panel = Clone(template, root, name);
            if (panel == null)
            {
                return null;
            }

            try
            {
                UiUtil.Center(panel, Vector2.zero, new Vector2(800f, 640f));
                StripScripts(panel);

                var panelImage = panel.GetComponent<Image>();
                if (panelImage != null)
                {
                    panelImage.enabled = false;
                }

                var titleLabel = UiUtil.FindPath(panel, "OuterContainer/InnerContainer/Header/SettingsText");
                var titleText = titleLabel != null ? titleLabel.GetComponent<TMP_Text>() : UiUtil.FindLabel(panel);
                if (titleText != null && !string.IsNullOrEmpty(title))
                {
                    UiText.Apply(titleText, title);
                }

                Hide(panel, "OuterContainer/InnerContainer/TabView");
                Hide(panel, "OuterContainer/InnerContainer/Buttons");

                var outer = UiUtil.FindPath(panel, "OuterContainer");
                var inner = outer != null ? UiUtil.FindPath(outer, "InnerContainer") : null;
                HideOtherChildren(panel.transform, "OuterContainer");
                if (outer != null)
                {
                    HideOtherChildren(outer.transform, "InnerContainer");
                }

                if (inner != null)
                {
                    HideOtherChildren(inner.transform, "Header");
                }

                var background = UiUtil.Create("PanelBackground", panel.transform);
                background.transform.SetAsFirstSibling();
                UiUtil.Stretch(background, 0f, 0f, 0f, 0f);
                var backgroundImage = background.AddComponent<Image>();
                backgroundImage.color = new Color(0.94f, 0.89f, 0.78f, 1f);
                backgroundImage.raycastTarget = true;

                var contentParent = inner != null ? inner.transform : panel.transform;
                var content = UiUtil.Create("Content", contentParent);
                UiUtil.Stretch(content, 40f, 28f, 40f, 84f);
                return panel;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: panel build failed: " + ex);
                UnityEngine.Object.Destroy(panel);
                return null;
            }
        }

        public static GameObject Content(GameObject panel)
        {
            if (panel == null)
            {
                return null;
            }

            return UiUtil.FindPath(panel, "OuterContainer/InnerContainer/Content") ??
                   UiUtil.FindPath(panel, "Content");
        }

        public static GameObject ButtonTemplate(GameObject root)
        {
            var button = UiUtil.FindButton(root);
            if (button == null)
            {
                return null;
            }

            var current = button.transform;
            for (var depth = 0; depth < 3 && current != null; depth++)
            {
                if (UiUtil.FindLabel(current.gameObject) != null)
                {
                    return current.gameObject;
                }

                current = current.parent;
            }

            return button.gameObject;
        }

        internal static void KeepVisible(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                {
                    if (button != null)
                    {
                        button.enabled = true;
                    }
                }

                foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
                {
                    if (graphic != null)
                    {
                        graphic.enabled = true;
                    }
                }

                foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (label != null)
                    {
                        label.enabled = true;
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: cloned object visibility failed: " + ex.Message);
            }
        }

        internal static void ClearButton(Button button)
        {
            if (button == null)
            {
                return;
            }

            try
            {
                var clicks = button.onClick;
                var count = clicks.GetPersistentEventCount();
                for (var i = 0; i < count; i++)
                {
                    clicks.SetPersistentListenerState(i, UnityEventCallState.Off);
                }

                clicks.RemoveAllListeners();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: persistent listener reset failed: " + ex.Message);
            }
        }

        private static GameObject Clone(GameObject source, Transform parent, string name)
        {
            if (source == null)
            {
                MelonLogger.Warning("ModKit UI: clone source is missing");
                return null;
            }

            try
            {
                var clone = UnityEngine.Object.Instantiate(source, parent);
                var go = clone != null ? clone.TryCast<GameObject>() : null;
                if (go == null)
                {
                    MelonLogger.Warning("ModKit UI: clone failed for '" + source.name + "'");
                    return null;
                }

                if (!string.IsNullOrEmpty(name))
                {
                    go.name = name;
                }

                go.SetActive(true);
                return go;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: clone failed for '" + source.name + "': " + ex);
                return null;
            }
        }

        private static void AddClick(Button button, Action action)
        {
            if (button == null || action == null)
            {
                return;
            }

            try
            {
                ClearButton(button);
                button.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(action));
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: button binding failed: " + ex);
            }
        }

        private static bool IsKept(Behaviour behaviour)
        {
            try
            {
                return behaviour.TryCast<Button>() != null ||
                       behaviour.TryCast<Graphic>() != null ||
                       behaviour.TryCast<TMP_Text>() != null;
            }
            catch
            {
                return false;
            }
        }

        private static void Hide(GameObject root, string path)
        {
            var target = UiUtil.FindPath(root, path);
            if (target != null)
            {
                target.SetActive(false);
            }
        }

        private static void HideOtherChildren(Transform parent, string keep)
        {
            if (parent == null)
            {
                return;
            }

            try
            {
                for (var i = 0; i < parent.childCount; i++)
                {
                    var child = parent.GetChild(i);
                    if (child.name != keep)
                    {
                        child.gameObject.SetActive(false);
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: panel cleanup failed: " + ex.Message);
            }
        }
    }
}
