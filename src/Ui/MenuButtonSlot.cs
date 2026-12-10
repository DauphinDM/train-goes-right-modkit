using System;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrainGoesRight.ModKit.Ui
{
    public sealed class MenuButtonSlot
    {
        private const float RetryInterval = 0.5f;

        private readonly string _sceneName;
        private readonly string _canvasPath;
        private readonly string _slotPath;
        private readonly string _label;
        private readonly Action _onClick;

        private GameObject _container;
        private bool _created;
        private bool _warned;
        private float _nextAttempt;

        public MenuButtonSlot(string sceneName, string canvasPath, string slotPath, string label, Action onClick)
        {
            _sceneName = sceneName;
            _canvasPath = string.IsNullOrWhiteSpace(canvasPath) ? "Canvas" : canvasPath;
            _slotPath = slotPath;
            _label = label ?? "MOD";
            _onClick = onClick;
        }

        public GameObject Container => _container;

        public void Tick()
        {
            if (_created)
            {
                if (UiUtil.Alive(_container))
                {
                    return;
                }

                _created = false;
                _container = null;
                _warned = false;
            }

            if (!IsSceneLoaded())
            {
                return;
            }

            var now = Time.realtimeSinceStartup;
            if (now < _nextAttempt)
            {
                return;
            }

            _nextAttempt = now + RetryInterval;
            TryCreate();
        }

        public void Reset()
        {
            _created = false;
            _container = null;
            _warned = false;
            _nextAttempt = 0f;
        }

        private void TryCreate()
        {
            _created = false;

            var slotPath = string.IsNullOrWhiteSpace(_canvasPath)
                ? _slotPath
                : _canvasPath + "/" + _slotPath;
            var original = UiScene.FindRoot(_sceneName, slotPath);
            if (original == null)
            {
                WarnOnce("slot '" + slotPath + "' not found in scene '" + _sceneName + "'");
                return;
            }

            var slot = original.gameObject;
            var clone = UiClone.Container(slot, "ModKit_" + _label.Replace("/", "_").Replace("\\", "_"));
            if (clone == null)
            {
                WarnOnce("clone failed for slot '" + _slotPath + "'");
                return;
            }

            try
            {
                UiClone.CopyRect(slot, clone);
                UiClone.StripScripts(clone);
                UiClone.ClearListeners(clone);
                UiText.SetAll(clone, _label);
                UiClone.KeepVisible(clone);

                var button = UiClone.RebuildButton(clone);
                if (button == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    WarnOnce("cloned slot '" + _slotPath + "' has no usable Button");
                    return;
                }

                UiClone.KeepVisible(clone);
                UiText.SetAll(clone, _label);
                button.enabled = true;
                button.interactable = true;
                button.onClick.AddListener(Il2CppInterop.Runtime.DelegateSupport
                    .ConvertDelegate<UnityEngine.Events.UnityAction>(() => _onClick?.Invoke()));

                slot.SetActive(false);
                _container = clone;
                _created = true;
                _warned = false;
                MelonLogger.Msg("ModKit UI: menu button '" + _label + "' created in " + _sceneName);
            }
            catch (Exception ex)
            {
                UnityEngine.Object.Destroy(clone);
                MelonLogger.Warning("ModKit UI: menu button creation failed: " + ex);
            }
        }

        private bool IsSceneLoaded()
        {
            try
            {
                var scene = string.IsNullOrWhiteSpace(_sceneName)
                    ? SceneManager.GetActiveScene()
                    : SceneManager.GetSceneByName(_sceneName);
                return scene.isLoaded;
            }
            catch
            {
                return false;
            }
        }

        private void WarnOnce(string message)
        {
            if (_warned)
            {
                return;
            }

            _warned = true;
            MelonLogger.Warning("ModKit UI: " + message);
        }
    }
}
