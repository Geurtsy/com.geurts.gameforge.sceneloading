# Settings label layout validation — 0.1.4

Validated in an isolated Windows Unity 6000.3.24f1 project with God 0.14.0, Odin Inspector 4.0.2.4 and Quantum Console 2.6.7. Unity Package Manager resolved the local Scene Loading package as 0.1.4; the live Unity project was not used.

## Change and authoring checks

The settings view uses Odin's supported `InlineProperty(LabelWidth = 250)` to widen the label column for every child, including nested scene overrides. Odin scopes and restores this width. The runtime settings models, serialized identities, scene pickers, shared window sizing and assembly dependencies are unchanged.

- Compilation and all **16 focused Editor authoring tests passed**, with no failures or skips.
- The disposable authoring fixture passed **22 checks**, covering the existing scene-picker drawers, Undo/Redo, the God settings-store JSON round-trip, reopening the settings window and preservation of the open scene setup.
- No runtime or player tests were rerun for this Editor layout change; earlier results remain historical evidence.

## Rendered review

Six captures from the actual window's own framebuffer were inspected at **940 × 920** and **560 × 920** pixels, covering the top, middle and bottom of the settings. The narrow width matches the current supported minimum. Custom transition fields were expanded in both defaults and overrides.

The complete Operation Timeout Seconds, Loading Screen Delay Seconds, Custom Transition Resource, Custom Loading Screen Resource and Custom Input Blocker Resource labels remain visible, including nested overrides. Inputs, scene browse buttons and scrolling remain accessible. Long path values retain normal editable text-field scrolling.

Representative captures:

- [Normal window](LabelLayoutNormal.png)
- [Minimum-width window](LabelLayoutNarrow.png)
- [Minimum-width nested overrides and destinations](LabelLayoutOverrides.png)

The available environment used Unity's dark skin, normal display scaling and a floating window. Docked layouts, light skin, high display scaling and physical pointer/keyboard interaction were not exercised. The label-width change preserves the existing Odin controls; the evidence does not claim a new native file-dialog interaction test.
