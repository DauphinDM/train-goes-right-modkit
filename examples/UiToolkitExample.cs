using Il2CppTMPro;
using MelonLoader;
using TrainGoesRight.ModKit.Ui;
using UnityEngine;

public sealed class UiToolkitExample : MelonMod
{
    private MenuButtonSlot _menu;
    private GameObject _panel;
    private TMP_Text _status;
    private TMP_InputField _input;

    public override void OnInitializeMelon()
    {
        _menu = new MenuButtonSlot(
            "MainMenu",
            "Canvas",
            "AspectRatioFilter/ButtonRegion/Four/WishlistButton",
            "MY MOD",
            Toggle);
    }

    public override void OnUpdate()
    {
        _menu?.Tick();
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        if (sceneName != "MainMenu")
        {
            return;
        }

        _menu?.Reset();
        if (_panel != null)
        {
            _panel.SetActive(false);
        }
    }

    private void Toggle()
    {
        if (_panel != null)
        {
            _panel.SetActive(!_panel.activeSelf);
            return;
        }

        var template = UiClone.ButtonTemplate(_menu.Container);
        if (template == null)
        {
            MelonLogger.Warning("UI example: no native button template found");
            return;
        }

        _panel = UiWidgets.Panel(UiRoot.Get(), "ExamplePanel", Vector2.zero, new Vector2(720f, 520f));
        if (_panel == null)
        {
            return;
        }

        UiWidgets.Label(_panel.transform, "Title", "MY MOD", new Vector2(0f, 200f), new Vector2(600f, 44f));
        _input = UiWidgets.Input(_panel.transform, template, "Value", "Type a value",
            new Vector2(0f, 50f), new Vector2(420f, 52f));
        _status = UiWidgets.Status(_panel.transform, "Status", new Vector2(0f, -10f), new Vector2(620f, 40f));
        UiWidgets.Button(_panel.transform, template, "Apply", "APPLY",
            new Vector2(-110f, -100f), new Vector2(200f, 48f), Apply);
        UiWidgets.Button(_panel.transform, template, "Close", "CLOSE",
            new Vector2(110f, -100f), new Vector2(200f, 48f), Close);
        UiWidgets.SetStatus(_status, "Ready", false);
    }

    private void Apply()
    {
        var value = _input != null ? _input.text : string.Empty;
        UiWidgets.SetStatus(_status, "Value: " + value, false);
    }

    private void Close()
    {
        if (_panel != null)
        {
            _panel.SetActive(false);
        }
    }
}
