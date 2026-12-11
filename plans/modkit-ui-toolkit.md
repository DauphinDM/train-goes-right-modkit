# ModKit UI toolkit

## Goal

Add a reusable UI layer to Train Goes Right ModKit so mods can clone the game's
native menus, build panels, and manage overlays without repeating the retail
lobby UI code or reintroducing its performance bugs.

The layer is a library addition. It does not implement lobby logic and does not
replace ModKit's command, reflection, or networking APIs.

## Findings from the retail lobby UI

Source: `/home/snobbledev/src/train-goes-right-multiplayer` at
`feature/full-multiplayer` (historical source `de63a26`).

Reusable techniques:

- Native main-menu button replacement must clone the **WishlistButton
  container**, not its `Button` child. The TMP label lives outside the child, so
  cloning only the child leaves the `WISHLIST` label.
- Clone into the same parent, copy the `RectTransform`, hide the original
  container, strip cloned scripts, remove all listeners, rebuild the `Button`
  component, then bind the mod action.
- `UnityEngine.Object.FindObjectOfType<T>(true)` can throw
  `NotSupportedException: Method unstripping failed` on the retail IL2CPP build.
  Use a scene-root scan plus `GetComponentInChildren<T>(true)` and cache the
  result.
- Do not call `GameObject.Find` with a path that may be inactive; the generic
  ModKit fallback scans every GameObject in the scene (~O(N)) and freezes the
  menu. Use direct scene-root traversal, throttled retries, and cached
  transforms.
- A static TMP text cache is required. `SetText` plus `ForceMeshUpdate` every
  frame is expensive; skip unchanged text and invalidate on scene change.
- A mod overlay needs its own `DontDestroyOnLoad` canvas with
  `CanvasScaler` 1920x1080 and `GraphicRaycaster`.
- Keep native panels usable by hiding the stock tab content, cloning the
  Settings parchment panel, and building a content root inside
  `OuterContainer/InnerContainer`.
- TMP input fields need the font asset from an existing native TMP label; do
  not rely on a default font.
- Reset all cached UI objects on scene unload and guard against destroyed
  interop wrappers.
- Prefer `StopServer()` / `Disconnect()` semantics in callers; the UI layer
  only owns presentation.

## Scope

In scope:

- `TrainGoesRight.ModKit.Ui` namespace under `src/Ui`.
- Screen-space root canvas and overlay helper.
- Scene-safe native object lookup with caches and throttled retry.
- TMP text helper with cache and invalidation.
- Native clone helpers: clone container, copy rect, strip scripts, clear
  listeners, rebuild button, set labels.
- Main-menu button helper that replaces a named slot and resets on scene change.
- Native Settings-panel clone helper with content root.
- Small widget factory: label, button from native template, TMP input field,
  panel/background, status line.
- Documentation and one usage example in the README.

Out of scope:

- Lobby, Steam, networking, save, or scene-loading logic.
- Rewriting ModKit's reflection, command, patch, or remote APIs.
- Changing the demo target or adding a new dependency.
- Replacing the existing demo mods.

## API sketch

```csharp
namespace TrainGoesRight.ModKit.Ui
{
    public static class UiRoot
    {
        public static Transform Get();
        public static void Destroy();
    }

    public static class UiScene
    {
        public static event Action<string> SceneChanged;
        public static Transform FindRoot(string sceneName, string objectName);
        public static T FindComponent<T>(string sceneName) where T : Component;
        public static void ClearCache();
    }

    public static class UiText
    {
        public static void Set(GameObject root, string text);
        public static void SetAll(GameObject root, string text);
        public static void ClearCache();
    }

    public static class UiClone
    {
        public static GameObject Container(GameObject source, string name);
        public static void CopyRect(GameObject source, GameObject target);
        public static void StripScripts(GameObject root);
        public static void ClearListeners(GameObject root);
        public static Button RebuildButton(GameObject root);
        public static GameObject NativeButton(GameObject template, Transform parent,
            string name, string label, Action onClick);
        public static GameObject NativePanel(GameObject template, string name);
    }

    public sealed class MenuButtonSlot
    {
        public MenuButtonSlot(string sceneName, string canvasPath, string slotPath,
            string label, Action onClick);
        public void Tick();
        public void Reset();
    }

    public static class UiWidgets
    {
        public static GameObject Label(Transform parent, string name, string text,
            Vector2 position, Vector2 size);
        public static GameObject Button(Transform parent, GameObject template,
            string name, string text, Vector2 position, Vector2 size, Action onClick);
        public static TMP_InputField Input(Transform parent, GameObject template,
            string name, string placeholder, Vector2 position, Vector2 size);
    }
}
```

Names may be adjusted for consistency with existing ModKit naming, but the
capabilities above must exist.

## Implementation phases

### Phase 1: Project references

1. Add `UnityEngine.UI`, `UnityEngine.UIModule`, and `Unity.TextMeshPro`
   references to `TrainGoesRight.ModKit.csproj`.
2. Confirm `dotnet build -c Release` passes before adding code.

### Phase 2: Root and scene safety

1. Implement `UiRoot`: singleton overlay canvas, `DontDestroyOnLoad`, duplicate
   cleanup, 1920x1080 scaler, `GraphicRaycaster`.
2. Implement `UiScene`: loaded-scene root scan, component cache keyed by type and
   scene, scene unload invalidation, retry interval, no per-frame full scans.
3. Implement `UiText` cache with object-destroyed checks and `ClearCache` on
   scene change.
4. Add public `Reset()` to clear all caches; call it from scene unload.

### Phase 3: Native cloning

1. Port the proven helpers from the retail UI (`UiFactory.cs`,
   `LobbyMenuButton.cs`):
   - clone whole container,
   - copy rect transform,
   - disable cloned non-UI behaviours,
   - remove listeners and persistent listeners,
   - rebuild button component,
   - set all labels.
2. Add `MenuButtonSlot` with throttled lookup (0.5 s), scene check, reset, and
   exact-failure logging.
3. Add `NativePanel` cloning the Settings panel and hiding its tab view.
4. Ensure all helpers use safe casts (`TryCast`) and guard destroyed wrappers.

### Phase 4: Widgets

1. Implement label/button/input/status widgets.
2. Reuse a native button template for actions.
3. Clone a native TMP label's font for input fields.
4. Expose a simple `SetStatus(text, isError)` helper in the example or a
   `UiStatus` helper.

### Phase 5: Documentation and example

1. Add a README section under ModKit with a minimal menu-button + panel example.
2. Add an example class under `examples/` or `docs/` that compiles only when
   included by a consumer; do not add it to the ModKit assembly.
3. Document the retail-specific pitfalls: wishlist label location, unsupported
   `FindObjectOfType`, no per-frame `GameObject.Find`, TMP cache.

### Phase 6: Verification

1. `dotnet build -c Release` passes with 0 warnings.
2. Build target remains demo-compatible; UI code uses only Unity/TMP interop and
   ModKit types, no game-specific classes.
3. Optional live smoke: build a temporary consumer that adds a menu button and
   panel, install it, launch, screenshot. This requires a game launch and is
   approved.
4. Run one cavecrew-reviewer pass or manual review, fix real findings, rebuild.

## Acceptance criteria

- A consumer can add a native main-menu button in under 20 lines.
- A consumer can open a native Settings-panel clone without copying retail UI
  code.
- The API never performs a full-scene scan every frame.
- Cached objects reset correctly across main menu -> game -> main menu.
- Labels stop reverting to `WISHLIST`.
- ModKit build still succeeds, with no new runtime dependency.
- README documents the API and the known retail pitfalls.

## Risks

- `FindObjectOfType` is unsupported in this IL2CPP build; helpers must never use
  it.
- Interop wrappers can become invalid after scene unload; check `!= null` through
  Unity's overloaded operator and catch.
- Cloned native panels contain serialized persistent listeners; clearing
  `onClick` is not enough. Rebuilding the button component is required.
- Adding UI references to ModKit increases startup type loading; keep all UI
  code in plain classes, not a MelonMod, so MelonLoader scans nothing extra.
