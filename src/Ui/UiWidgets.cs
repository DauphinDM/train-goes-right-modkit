using System;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrainGoesRight.ModKit.Ui
{
    public static class UiWidgets
    {
        private static TMP_FontAsset _font;
        private static bool _fontWarned;

        public static GameObject Label(Transform parent, string name, string text,
            Vector2 position, Vector2 size)
        {
            try
            {
                var go = UiUtil.Create(name, parent);
                var label = go.AddComponent<TextMeshProUGUI>();
                label.text = text ?? string.Empty;
                label.fontSize = 28f;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.color = new Color(1f, 1f, 1f, 0.9f);
                label.raycastTarget = false;
                label.enableWordWrapping = false;
                ApplyFont(label, null);
                UiUtil.Center(go, position, size);
                return go;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: label creation failed: " + ex);
                return null;
            }
        }

        public static GameObject Button(Transform parent, GameObject template, string name, string text,
            Vector2 position, Vector2 size, Action onClick)
        {
            if (template == null)
            {
                MelonLogger.Warning("ModKit UI: no native button template for '" + name + "'");
                return null;
            }

            try
            {
                var go = UiClone.NativeButton(template, parent, name, text, onClick);
                if (go == null)
                {
                    return null;
                }

                UiUtil.Center(go, position, size);
                if (UiUtil.FindLabel(go) == null)
                {
                    AddButtonLabel(go, text, template);
                }

                return go;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: button creation failed: " + ex);
                return null;
            }
        }

        public static TMP_InputField Input(Transform parent, GameObject template, string name,
            string placeholder, Vector2 position, Vector2 size)
        {
            GameObject go = null;
            try
            {
                go = UiUtil.Create(name, parent);
                go.SetActive(false);
                UiUtil.Center(go, position, size);

                var image = go.AddComponent<Image>();
                image.color = new Color(0.12f, 0.10f, 0.08f, 0.92f);
                image.raycastTarget = true;

                var mask = go.AddComponent<RectMask2D>();
                mask.padding = new Vector4(10f, 4f, 10f, 4f);

                var input = go.AddComponent<TMP_InputField>();
                input.lineType = TMP_InputField.LineType.SingleLine;
                input.contentType = TMP_InputField.ContentType.Standard;
                input.textViewport = UiUtil.Rect(go);

                var textObject = UiUtil.Create("Text", go.transform);
                UiUtil.Stretch(textObject, 14f, 4f, 14f, 4f);
                var text = textObject.AddComponent<TextMeshProUGUI>();
                text.text = string.Empty;
                text.fontSize = 28f;
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.raycastTarget = false;
                text.enableWordWrapping = false;
                ApplyFont(text, template);

                var placeholderObject = UiUtil.Create("Placeholder", go.transform);
                UiUtil.Stretch(placeholderObject, 14f, 4f, 14f, 4f);
                var hint = placeholderObject.AddComponent<TextMeshProUGUI>();
                hint.text = placeholder ?? string.Empty;
                hint.fontSize = 26f;
                hint.alignment = TextAlignmentOptions.MidlineLeft;
                hint.raycastTarget = false;
                hint.enableWordWrapping = false;
                hint.color = new Color(1f, 1f, 1f, 0.35f);
                ApplyFont(hint, template);

                input.textComponent = text;
                input.placeholder = hint;
                input.caretColor = Color.white;
                input.selectionColor = new Color(0.85f, 0.65f, 0.3f, 0.35f);
                go.SetActive(true);
                return input;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: input creation failed: " + ex);
                if (go != null)
                {
                    UnityEngine.Object.Destroy(go);
                }

                return null;
            }
        }

        public static GameObject Panel(Transform parent, string name, Vector2 position, Vector2 size)
        {
            try
            {
                var go = UiUtil.Create(name, parent);
                UiUtil.Center(go, position, size);

                var image = go.AddComponent<Image>();
                image.color = new Color(0.08f, 0.065f, 0.05f, 0.95f);
                image.raycastTarget = true;

                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(0.62f, 0.52f, 0.32f, 0.9f);
                outline.effectDistance = new Vector2(1f, -1f);
                return go;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: panel creation failed: " + ex);
                return null;
            }
        }

        public static TextMeshProUGUI Status(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = Label(parent, name, string.Empty, position, size);
            if (go == null)
            {
                return null;
            }

            var label = go.GetComponent<TextMeshProUGUI>();
            if (label != null)
            {
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = 24f;
                label.color = new Color(1f, 1f, 1f, 0.85f);
            }

            return label;
        }

        public static void SetStatus(TMP_Text label, string text, bool isError)
        {
            if (label == null)
            {
                return;
            }

            UiText.Apply(label, text);
            try
            {
                label.color = isError
                    ? new Color(0.95f, 0.4f, 0.3f)
                    : new Color(1f, 1f, 1f, 0.85f);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: status update failed: " + ex.Message);
            }
        }

        private static void AddButtonLabel(GameObject button, string text, GameObject template)
        {
            var go = UiUtil.Create("Label", button.transform);
            UiUtil.Stretch(go, 12f, 4f, 12f, 4f);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.text = text ?? string.Empty;
            label.fontSize = 24f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(1f, 1f, 1f, 0.95f);
            label.raycastTarget = false;
            label.enableWordWrapping = false;
            ApplyFont(label, template);
        }

        private static void ApplyFont(TMP_Text label, GameObject template)
        {
            if (label == null)
            {
                return;
            }

            var font = ResolveFont(template);
            if (font != null)
            {
                label.font = font;
            }
        }

        private static TMP_FontAsset ResolveFont(GameObject template)
        {
            var source = UiUtil.FindLabel(template);
            if (source != null)
            {
                try
                {
                    var font = source.font;
                    if (font != null)
                    {
                        _font = font;
                        _fontWarned = false;
                        return font;
                    }
                }
                catch
                {
                }
            }

            if (_font != null)
            {
                return _font;
            }

            try
            {
                _font = TMP_Settings.defaultFontAsset;
            }
            catch
            {
            }

            if (_font == null)
            {
                try
                {
                    var scene = SceneManager.GetActiveScene();
                    if (scene.isLoaded)
                    {
                        var label = UiScene.FindComponent<TMP_Text>(scene.name);
                        if (label != null)
                        {
                            _font = label.font;
                        }
                    }
                }
                catch
                {
                }
            }

            if (_font == null && !_fontWarned)
            {
                _fontWarned = true;
                MelonLogger.Warning("ModKit UI: no TMP font asset found; text may not render");
            }

            return _font;
        }
    }
}
