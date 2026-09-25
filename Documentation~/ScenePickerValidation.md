# Scene picker validation — 0.1.2

Validated in an isolated Windows Unity 6000.3.24f1 project with God 0.10.0, Odin Inspector 4.0.2.4 and Quantum Console 2.6.7. Unity Package Manager resolved this standalone package as 0.1.2. The live Unity project was not used.

## Authoring checks

- Compilation and the existing focused Editor authoring suite passed: **16 tests, zero failures or skips**.
- A disposable Editor fixture passed **22 checks**, including actual Odin drawer resolution for the bootstrap path, destination list elements, destination main scene and presentation override scene.
- Every affected field uses Odin's `FilePathAttributeDrawer` with the `unity` extension filter, project-relative paths, forward slashes and retained file extensions.
- Native Undo/Redo, saving through God's settings store, complete JSON round-trip, reopening the real authoring window and preservation of the open scene setup passed.
- Serialized field names and types are unchanged. All 43 existing asset metadata files are unchanged; runtime loading behavior and assembly dependencies are unchanged.

These checks exercise the real settings window, Odin property tree and Unity authoring APIs. They do not claim physical mouse/keyboard selection or cancellation in the Windows file dialog. The existing setup validator still rejects invalid or non-scene paths before saving.

## Rendered window review

The actual Unity/Odin settings window was captured from its own framebuffer and visually inspected at 940 × 920 and 420 × 920 pixels. The new browse buttons remain visible beside bootstrap and override paths at both widths. Scrolling the narrow window exposes the destination list and main-scene browse buttons. Guidance wraps within the window and existing scroll access is retained; long paths use the existing text-field clipping behavior.

- [Normal window](ScenePickerNormal.png)
- [Narrow window](ScenePickerNarrow.png)
- [Narrow window, scrolled to destinations](ScenePickerNarrowScrolled.png)

## Scope

This release adds authoring attributes, guidance and version metadata. The earlier runtime and IL2CPP results in the package README remain historical; no new player or multiplayer validation is claimed for this Editor-only change. The available native environment uses Unity's dark skin at normal display scaling; light skin, high scaling and docking interactions are not covered by this run.
