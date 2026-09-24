# Changelog

## 0.1.0 — Unreleased

### Added

- A God-managed Scene Loading and Bootstrap brick with retained per-brick settings, diagnostics inspection, bootstrap health reporting and classified Quantum Console state/recovery commands.
- Single-scene and grouped destinations with a designated main scene, project presentation defaults and complete main-scene overrides.
- Serialized gameplay replacement, background additive loads and individual unloads; outgoing scenes unload first while bootstrap remains available.
- Built-in fade and optional loading screen with measured current-operation progress, truthful readiness stages, configurable delay, color, placement and backdrop.
- Public asset contracts for custom transitions, loading screens and input blockers; a UI particle-burst transition, stage-card screen and readiness demonstration in the importable Custom Presentation sample.
- Asynchronous scene setup hooks, operation timeouts, native-operation draining, partial-load cleanup, local retry and configurable safe-destination recovery.
- Configured gameplay action-map blocking coordinated with God's input ownership; UI, console and unrelated input remain separate.
- Framework-independent shared-scene request/ticket/snapshot orchestration, correlated readiness barriers and joining-session behavior through God-owned adapter contracts.
- A themed Editor setup/settings window with Odin authoring and selected Build Profile validation.
- Retained authoring drafts across window closure/script reload, explicit reload choices and finite numeric configuration validation.
- Owner-lifetime cancellation for readiness components, visible startup admission errors, and cleanup that survives extension/network cancellation failures.
- A strict bootstrap-first Play experiment using generated scene copies, including dirty saved and untitled scene state, an unloaded scene entry, original active-scene restoration, and repeated domain/scene reload combinations.

### Required companion change

- Requires God 0.10.0's optional scene-startup/network contracts and shared input-suspension ownership. This God version is an unpublished coordinated source change; God has no reverse dependency on this package.

### Pending before release

- Finish production Editor Play integration and review temporary runtime scene path/identity behavior. Passing the isolated ordering experiment does not by itself complete that workflow.
- Complete final integrated validation after the Editor handler. The runtime checkpoint has 100 passing Editor cases, 24 checks in Editor and a stripped IL2CPP player, an earlier 21-check Mono player, and 24 sample asset/Undo/Redo checks.
- Select and implement a concrete networking adapter before claiming working network integration or end-to-end multiplayer support.

No release URL, catalogue installation source, publication, live-project installation or merge is claimed.
