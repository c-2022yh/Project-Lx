# Project Context
- Engine: Unity 6; current version is 6000.4.0f1. Use Unity-compatible C# and APIs, not Unreal C++ rules.
- Default implementation scope: scripts. Do not edit `.unity`, `.prefab`, `.asset`, `.mat`, or `.controller` YAML directly unless explicitly requested.
- Documentation and tooling configuration may be edited when relevant to the request.
- Preserve unrelated user changes. Do not commit, push, or publish unless requested.

# Directory Map
- `Assets/Scripts/`: Runtime game logic. Focus code searches here.
  - `Player/`: Current player implementation.
  - `Player_Before/`: Legacy player implementation in `ProjectLx.Legacy`.
  - `PlayerRuntime/`: Shared player abstractions, data, and Current/Legacy compatibility adapters.
  - `Combat_System/`, `Enemy/`, `Skills/`, `Relics/`: Combat and gameplay systems.
  - `Progress/Save/`: Save data, file storage, and game session state.
  - `UI/`: UI panels, HUD, settings, dialogue, and scene flow.
  - `Field_Object/`, `Hazard/`, `Map/`: World interactions and environment logic.
  - `Audio/`, `Presentation/`, `Camera/`, `Background/`, `EnergyOrb/`: Audio and presentation systems.
- `Assets/Editor/`: Editor tooling. Keep UnityEditor dependencies here or behind `UNITY_EDITOR`.
- `Assets/ScriptableObjects/`: Data assets. Inspect only relevant definitions or assets.
- `Assets/Scenes/Game/`, `Assets/Scenes/Test/`, `Assets/Scenes/Legacy/`: Gameplay, test, and legacy scenes.
- `Docs/`: Existing local feature/setup notes; currently ignored by Git.
- Do not create an `Assets/_Project/` hierarchy or move existing scripts as incidental cleanup.

# Search Boundaries
- Use targeted `rg` searches. Do not run a full project `tree` or recursive filesystem listing.
- Do not read, search, or list generated/cache directories: `Library/`, `Temp/`, `Logs/`, `obj/`, `Build/`, `Builds/`, `UserSettings/`, `ProfilerCaptures/`, `.vs/`, `.idea/`, `Intermediate/`, `Binaries/`, `DerivedDataCache/`, or `Saved/`, unless explicitly requested for a specific investigation.
- Do not inspect `.git/` directly; use normal Git commands for status, diffs, and history.
- Read specific `Packages/manifest.json`, `Packages/packages-lock.json`, or `ProjectSettings/` files only when needed to confirm dependencies or configuration. Do not scan package contents broadly.
- Do not bulk-read binary/media assets, `.meta`, `.shadergraph`, or `.vfx` files. Read a specific `.meta` only when necessary to resolve a serialized GUID reference.
- Ignore `Assets/Plugins/` and `Assets/ThirdParty/` unless relevant to the requested integration.
- When searching ignored source or local docs, use `rg --no-ignore` with explicit directories and file filters; never apply it to the entire project.

# Notion Spec Workflow
- Apply this section only to work based on a Notion specification.
- Read only the specific page/database linked or named in the prompt and directly relevant linked requirements. Do not crawl unrelated workspace pages.
- Before implementation, extract a checklist of Inputs -> Logic -> Edge Cases -> Inspector Fields in 10 lines or less. Proceed within the authorized scope; ask only for missing requirements or explicitly required approval.
- Extract functional requirements without verbose block metadata or comments.

# Unity & C# Conventions
- Follow existing namespaces, naming, assembly boundaries, and lifecycle patterns in the affected system.
- Preserve serialized field names and script identity. Check references before changing public APIs or removing legacy code.
- Player changes must account for `Player/`, `Player_Before/`, and shared `PlayerRuntime/` adapters; do not blindly duplicate changes or delete compatibility layers.
- Prefer existing coroutine/async conventions. Use Unity `Awaitable` for new async flows when appropriate, with cancellation tied to object lifetime.
- Keep MonoBehaviour lifecycle/Inspector responsibilities separate from reusable logic where useful; avoid unnecessary abstractions.
- Do not hand-edit generated Input System C# wrappers. Change the source input action definition only within the requested scope and use the supported generation workflow.

- **Prefab & Inspector Policy:** NEVER read or edit `.prefab` or `.unity` YAML files directly.
- When a task requires attaching components or configuring Inspector fields, output a concise step-by-step Inspector checklist for me to wire manually in Unity Editor.
- Only when batch-creating or modifying 5+ prefabs/assets, write a clean Unity Editor utility script under `Assets/_Project/Scripts/Editor/` using `MenuItem` and `PrefabUtility`.

# Temporary Work & Verification
- Put disposable agent notes, scratch scripts, test harnesses, logs, and previews in the root `.codex-work/` directory, which is ignored by Git. Keep them outside `Assets/` so Unity does not import them.
- Existing root `output/` is also ignored and may hold generated previews/results.
- Keep durable game tests and shared project documentation in their appropriate project directories; do not hide required source files with broad ignore patterns.
- Do not create temporary files elsewhere or stage ignored artifacts with `git add -f`.
- Do not launch Unity Editor or a Unity CLI build/test run unless requested.
- Perform relevant static checks and inspect assembly/reference boundaries where available. Clearly distinguish static review from compilation or Play Mode verification; do not claim unrun checks passed.
- Do not add tests solely for documentation/configuration edits. For gameplay changes, use meaningful existing checks or report the required Unity validation.
- Respond concisely in Korean by default. Show changed snippets or a focused diff with file paths, plus brief reasons and verification limits when relevant. For planning/review requests, answer directly without inventing code changes.

# Image Generation & Asset Rules (Token-Saving)
- **Target Folder:** Save all generated images ONLY in `.codex-work\generated` (create folder if missing). Do NOT scatter assets across root or random folders.
- **No Visual Inspection:** NEVER read, inspect, or base64-encode generated `.png`/`.jpg` files or their auto-generated `.meta` files after creation unless I explicitly ask you to review an image.
- **Compact Prompts:** Keep image generation prompts concise (under 40 words, comma-separated keywords). Avoid verbose prose descriptions.
- **Default Specs:** Unless specified otherwise in the prompt:
  - UI Icons / Sprites: 512x512 or 1024x1024 PNG, clean background (or solid color for easy chroma/alpha).
  - Textures / Backgrounds: 1024x1024 PNG.
- **Naming Convention:** Use strict `snake_case` prefixes (`icon_`, `bg_`, `tex_`, `char_`) so C# scripts can reference paths predictably without searching directories.
- **Batching:** When multiple images are needed from a Notion spec, list all planned filenames and short prompts first (1 line each), then generate them in a single batch.