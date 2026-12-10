using System;
using Il2CppInterop.Runtime;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrainGoesRight.ModKit.Ui
{
    internal static class UiUtil
    {
        public static GameObject Create(string name, Transform parent)
        {
            var go = new GameObject(name, Il2CppType.From(typeof(RectTransform)));
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }

            return go;
        }

        public static RectTransform Rect(GameObject go)
        {
            return go != null ? go.GetComponent<RectTransform>() : null;
        }

        public static void SetRect(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            var rect = Rect(go);
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static void Center(GameObject go, Vector2 position, Vector2 size)
        {
            var half = new Vector2(0.5f, 0.5f);
            SetRect(go, half, half, half, position, size);
        }

        public static void Stretch(GameObject go, float left, float bottom, float right, float top)
        {
            var rect = Rect(go);
            if (rect == null)
            {
                return;
            }

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        public static bool Alive(UnityEngine.Object obj)
        {
            try
            {
                return obj != null;
            }
            catch
            {
                return false;
            }
        }

        public static Transform FindNamed(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name))
            {
                return null;
            }

            try
            {
                if (root.name == name)
                {
                    return root;
                }

                for (var i = 0; i < root.childCount; i++)
                {
                    var found = FindNamed(root.GetChild(i), name);
                    if (found != null)
                    {
                        return found;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        public static GameObject FindPath(GameObject root, string path)
        {            if (root == null)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(path))
            {
                return root;
            }

            try
            {
                var current = root.transform;
                foreach (var part in path.Split('/'))
                {
                    if (string.IsNullOrEmpty(part))
                    {
                        continue;
                    }

                    Transform next = null;
                    for (var i = 0; i < current.childCount; i++)
                    {
                        var child = current.GetChild(i);
                        if (child.name == part)
                        {
                            next = child;
                            break;
                        }
                    }

                    if (next == null)
                    {
                        return null;
                    }

                    current = next;
                }

                return current.gameObject;
            }
            catch
            {
                return null;
            }
        }

        public static GameObject FindPathFromNamed(Transform root, string firstName, string rest)
        {
            if (root == null || string.IsNullOrEmpty(firstName))
            {
                return null;
            }

            try
            {
                if (root.name == firstName)
                {
                    var hit = FindPath(root.gameObject, rest);
                    if (hit != null)
                    {
                        return hit;
                    }
                }

                for (var i = 0; i < root.childCount; i++)
                {
                    var found = FindPathFromNamed(root.GetChild(i), firstName, rest);
                    if (found != null)
                    {
                        return found;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        public static TMP_Text FindLabel(GameObject root)        {
            if (root == null)
            {
                return null;
            }

            try
            {
                var labels = root.GetComponentsInChildren<TMP_Text>(true);
                return labels.Length > 0 ? labels[0] : null;
            }
            catch
            {
                return null;
            }
        }

        public static Button FindButton(GameObject root)
        {
            if (root == null)
            {
                return null;
            }

            try
            {
                return root.GetComponentInChildren<Button>(true);
            }
            catch
            {
                return null;
            }
        }
    }
}
