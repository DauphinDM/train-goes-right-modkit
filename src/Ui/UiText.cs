using System;
using System.Collections.Generic;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace TrainGoesRight.ModKit.Ui
{
    public static class UiText
    {
        private sealed class Entry
        {
            public TMP_Text Label;
            public string Text;
        }

        private static readonly Dictionary<int, Entry> Cache = new Dictionary<int, Entry>();

        public static void Set(GameObject root, string text)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                Apply(root.GetComponentInChildren<TMP_Text>(true), text);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: text update failed: " + ex.Message);
            }
        }

        public static void SetAll(GameObject root, string text)
        {
            if (root == null)
            {
                return;
            }

            try
            {
                foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    Apply(label, text);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: text update failed: " + ex.Message);
            }
        }

        public static void ClearCache()
        {
            Cache.Clear();
        }

        internal static void Apply(TMP_Text label, string text)
        {
            if (label == null)
            {
                return;
            }

            var value = text ?? string.Empty;
            try
            {
                var id = label.GetInstanceID();
                if (Cache.TryGetValue(id, out var entry) &&
                    entry.Label != null &&
                    entry.Text == value &&
                    label.text == value)
                {
                    return;
                }

                label.text = value;
                label.ForceMeshUpdate();
                Cache[id] = new Entry { Label = label, Text = value };
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: text update failed: " + ex.Message);
            }
        }
    }
}
