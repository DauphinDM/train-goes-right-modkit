using System;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace TrainGoesRight.ModKit.Ui
{
    public static class UiRoot
    {
        private const string RootName = "ModKit_UiRoot";
        private static GameObject _root;

        public static Transform Get()
        {
            if (UiUtil.Alive(_root))
            {
                return _root.transform;
            }

            try
            {
                var existing = GameObject.Find(RootName);
                if (existing != null)
                {
                    UnityEngine.Object.Destroy(existing);
                }

                _root = new GameObject(RootName, Il2CppType.From(typeof(RectTransform)));
                UnityEngine.Object.DontDestroyOnLoad(_root);

                var canvas = _root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 300;

                var scaler = _root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                _root.AddComponent<GraphicRaycaster>();
                MelonLogger.Msg("ModKit UI: overlay canvas created");
                return _root.transform;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: overlay canvas creation failed: " + ex);
                _root = null;
                return null;
            }
        }

        public static void Destroy()
        {
            try
            {
                if (UiUtil.Alive(_root))
                {
                    UnityEngine.Object.Destroy(_root);
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: overlay canvas destroy failed: " + ex.Message);
            }

            _root = null;
            UiText.ClearCache();
        }
    }
}
