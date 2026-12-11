# SchoolStateProject — Antigravity Workspace Guide

## 1. Speed & Search Rules (Read This First — Strict)
- **Act Fast — No Over-Researching**:
  - Take at most **1–2 targeted read/search steps** to locate where the change goes, then **start editing immediately**.
  - Do **NOT** read `docs/`, `git log`, `unity/build/*.log`, `DevScreenshot.cs`, `Editor/*Checks.cs`, or unrelated C#/USS files unless the user explicitly asks to check specs, run Unity validation, or take screenshots.
  - Do **NOT** use `search_web` or check running processes (`Unity.exe`) unless explicitly requested.
- **NEVER** run recursive search/listing (`Get-ChildItem -Recurse`, globbing, etc.) from the repository root or `unity/`.
- **NEVER** inspect or recurse into:
  - `unity/Library/`, `unity/Temp/`, `unity/Obj/`, `unity/Logs/`, `unity/UserSettings/`, `unity/.utmp/`
  - `unity/build/` (including logs and nested validation projects like `GuidanceValidationProject/`)
  - `SchoolState ต้นแบบ/`, `prototype/`, `*.meta`, `*.zip`, `*.mp4`, `unity/Assets/Fonts/`
- When searching, prefer `rg -n` scoped explicitly to `unity\Assets\Scripts`, `unity\Assets\Resources\Localization`, or `unity\Assets\Resources\UI`.
- For copy/translation tasks, edit `unity/Assets/Resources/Localization/` directly and validate JSON/key parity with a single Python one-liner — do not inspect C#, USS, or `docs/`.
- Use `StartLine`/`EndLine` with `read_file` on large files instead of reading entire files.

## 2. Active Project Map (`unity/Assets/`)
The active game is the Unity project under `unity/`.

### Localization (`unity/Assets/Resources/Localization/`)
- Languages (`languages.json`): `th`, `en`, `id`, `zh-TW`, `fil` (5 languages).
- Root string tables: `{code}.json` (`th.json`, `en.json`, `id.json`, `zh-TW.json`, `fil.json`).
- Screen-specific tables (`{code}/`):
  - `creation.json` — Character creation UI, traits, LGBTQ+, religions, jobs, 16-personality quiz, ideology
  - `school.json` — School settings flow
  - `game.json` — Core game text
- **Rules**:
  - Must be valid single-level flat JSON (`"key": "value"` strings only; parsed by `FlatJson.Parse` in `Loc.cs`).
  - Keep identical key sets across all 5 languages.
  - **Do NOT use middle dot `·`** inside localization values (checked by `PersonalityQuizChecks.cs` and `SchoolSettingsChecks.cs`).

### C# Code (`unity/Assets/Scripts/`)
- `Creation/` — Character creation screen & logic (`CharacterCreationScreen.cs`, `CreationCatalog.cs`, `CharacterData.cs`, `CreationMatch.cs`, `CreationRules.cs`, `CcWidgets.cs`)
- `Localization/` — `Loc.cs`, `LocBinder.cs`
- `School/` — `SchoolSettingsCatalog.cs`, `SchoolSettingsScreen.cs`
- `Game/` — Gameplay & world generation (`WorldGenerator.cs`, etc.)
- `UI/` — Main menu & popups (`MainMenuController.cs`, `LanguagePopup.cs`, `WelcomeCard.cs`)
- `Dev/` — Dev screenshot/CLI harness (`DevScreenshot.cs`)

### UI Styles & Icons
- `unity/Assets/Resources/UI/CharacterCreation.uss` — Stylesheet for character creation and school settings screens.
- `unity/Assets/UI/Tokens.uss` — Shared design tokens (colors, spacing, font sizes).
- `unity/Assets/Scripts/UI/LineIcon.cs` — Vector icons (`enum LineIconKind`); check here directly when adding or reusing icons.
- **Mandatory Icon & Logo Style (`.agents/rules/icon-style.md`)**: Every new icon/logo MUST use the **Duolingo Cozy Flat Solid Vector** theme — plump, generously rounded shapes, **100% Solid Color (no gradients, no thin wireframe strokes)**, built with `MakeDuoTone` + `FillRoundRect`/`FillCircle`/`FillEllipse`/`FillPill`/`FillPlumpPoly` in `LineIcon.cs` (never use `QuadraticCurveTo` in Unity 6 `Painter2D`).

### Editor Validation (`unity/Assets/Editor/`)
- `MatchingChecks.cs`, `PersonalityGuidanceChecks.cs`, `PersonalityQuizChecks.cs`, `SchoolSettingsChecks.cs`, `GameWorldChecks.cs`

## 3. Design Docs (`docs/`)
- Reference only when changing game rules/design or checking specs:
  - `GDD.md`, `B-player.md`, `decisions-log.md`, `system-map.md`, `vertical-slice.md`
  - `creation-matching.md`, `personality-quiz.md`, `school-settings.md`
