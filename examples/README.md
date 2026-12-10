# Examples

`UiToolkitExample.cs` is a standalone consumer of the ModKit UI toolkit. Copy it
into another MelonLoader mod project and add the `TrainGoesRight.ModKit`
reference; it is excluded from the ModKit assembly itself.

The full example mod lives in a companion repository:

https://github.com/DauphinDM/train-goes-right-mods

It demonstrates registering commands, proxying game commands, and installing a
runtime Harmony patch after the ModKit runtime is ready.
