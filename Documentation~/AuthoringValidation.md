# Scene Loading 0.6.0 authoring validation

Baseline: Commandments **0.44.5**, authoritative remote main `941af865661c71c928ba3442b9f713576b99eeb7`; Editor Appearance **0.1.0**. The isolated marked Windows fixture used Unity **6000.6.3f1**, God **0.33.0** at `2aef855a42603fdeadfd182d9fe6c024fa355c4f`, licensed Odin **4.0.2.4**, Quantum Console **2.6.7**, Input System **1.20.0**, uGUI **2.6.0** and Test Framework **1.8.0**. No vendor source or live consumer was changed.

## Source and results

Native UPM installed this owner's pushed immutable candidate `c9b8fa0e46a4fe83efda55479c58175e7a1ebc83`. Integrated peers were published Pooling **0.6.0** at `3e50267f7e9a879b7ad191b29186cc1352f54091` and Diagnostics **0.8.0** at `da8ed21ffb544847c48cfe41b0009b6c1f05d2b3`. Final documentation-only changes preserve the tested Runtime, Editor, Tests and manifest trees.

- Complete Scene Loading native Editor assembly: **136 selected, 135 passed, 0 failed, 1 skipped**. The existing symbolic-link fixture needs Windows privilege 1314 and remains unverified.
- God-embedded authoring workflow: **10/10 passed** at `0b4770f769ecd0829dc400e296d6cf85303a45c0`, whose production and manifest trees are identical to the final candidate. The final candidate adds one regression test only.
- Actual native Editor Play integration: **34/34 passed**, captured exit **0**, domain reload disabled.
- Windows x64 Mono, Low stripping: build **0 errors / 13 warnings**; actual player **34/34 passed**, captured exit **0**.
- Windows x64 IL2CPP, High stripping: build **0 errors / 16 warnings**; actual player **34/34 passed**, captured exit **0**.

The six added regressions cover independent hidden settings errors, closed sections retaining controls/results and silent invalid Save, shared destination collection/first-failure/no-mutation, direct-template precedence and disabled resource applicability, actual selected action data, and a real native multi-object inspector's owner-context refresh, Undo and cache disposal. Existing runtime admission, presentation, public action, orchestration and Editor scene-preservation checks remain in the complete assembly.

The embedded workflow checks independent standalone/embedded views, pinned Back navigation outside owner scrolling, retained Save/Reload/Validate, a closed settings severity summary, results outside the collapsed section, and disposal on Back without closing the standalone window. These are supported native control and navigation checks, not a rendered appearance review.

The integration probe exercises real destination replacement/readiness, local and persistent public pooling APIs, ordinary bootstrap ownership while content is active, Diagnostics capture and configured console, retained service hosts, pool generation/return semantics, disable/re-enable cleanup, Scene Loading draining, and rejection without a retained bootstrap. Native fixture creation uses public authoring and Unity serialization. No scene YAML or installed package cache was patched.

## Behavior and limits

Runtime and authoring share pure structural destination/presentation rules. Runtime keeps first-failure admission, loadability checks and protected-session policy sequencing. Editor adapters collect every applicable finding against actual selected data and project scenes/resources. Save and build validation share the same collected settings rules, with build-list checks applicable to build validation. Rule evaluation never writes settings or fixes assets.

Boxed collapsible Odin sections and the native settings window expose descendant severity text/icons before opening. Selected-object caches refresh for authored edits, Undo, selection, object/project changes, saved settings and active Build Profile context; views release subscriptions when closed. The draft remains separate from saved settings, survives window closure/script reload within the Editor session, and retains explicit Save and Reload consent. Routine invalid authoring explains corrections inline; genuine unexpected exceptions retain ForgeLog. Custom extension implementations are explicitly **Not checked** by generic rules.

New asset filename suggestions follow Naming. Existing GUIDs, serialized fields, saved destination identifiers, interfaces and chosen asset paths remain supported. Legacy project destination identifiers receive naming advice without being rewritten. The package still requires no peer implementation dependency.

Full rendered normal/narrow, floating/docked, light/dark, normal/high-scale appearance, long messages, scrolling/focus and physical input/device acceptance remain **unverified**. In an isolated licensed project, select one and multiple assets, introduce/correct a required value with sections closed, exercise Undo and scene/resource/Build Profile changes, close/reopen a draft, inspect standalone and God-embedded views, and review the complete matrix. Programmatic control/layout tests do not establish physical visual acceptance. Concrete networking adapters and end-to-end multiplayer remain game-owned deferred work.

Raw evidence remains in the programme-owned fixture under `C:\gf\cmp\p\Evidence`: `SceneAuthoringTests.xml`, `SceneAuthoringTestsV2.xml`, `SceneEmbeddedGodProbe.json`, `SceneAuthoringEditorProbe.json`, `SceneAuthoringPeersMono` and `SceneAuthoringPeersIL2CPP`, with logs, build reports and captured exits. Fixture-only helpers remain under `C:\gf\cmp\Audit`. Exact result/check lists, selected revisions and application code SHA-256 identities are retained in [AuthoringValidationEvidence.json](AuthoringValidationEvidence.json). The Mono identity hashes this owner's runtime assembly; the IL2CPP identity hashes `GameAssembly.dll`.

This scoped release does not certify the complete framework or FMOD vendor lifetime compliance. Consumers retain current immutable pins until the user manually installs the published packages and required God update.
