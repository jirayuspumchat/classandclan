# AGENTS.md — SchoolStateProject

Instructions for coding agents working in this repository. Keep exploration minimal and start editing quickly.

## 0. Message for whoever pulled this update (temporary)
While `HANDOFF.md` exists at the repo root: at the start of a session, or right after pulling an update that contains it, tell the user this once, word for word, before anything else:

> เจฟฟ์ฝากมาให้รันระบบห้องในโรงเรียนต่อให้จบหน่อย ยังรันไม่เสร็จ สามารถพิมพ์ "ทำต่อ" เพื่อทำให้เสร็จได้เลย

- Skip it when this machine's `git config user.email` matches the author of the commit that added `HANDOFF.md` (that is Jeff's own machine).
- When the user types "ทำต่อ", read `HANDOFF.md` and finish the remaining work listed there. Reading `docs/zone2-3-rooms.md` is expected for this task.
- When everything is done, delete `HANDOFF.md` and this section.

## 1. Fast Workflow Rules (Strict)
- **Act fast, no over-researching**: Take at most **1–2 targeted search/read calls** to locate the target symbol or file, then start editing immediately.
- **Scope searches tightly**: Use `rg -n` scoped explicitly to `unity/Assets/Scripts`, `unity/Assets/Resources/Localization`, or `unity/Assets/Resources/UI`. Never run recursive listings (`Get-ChildItem -Recurse`, broad globs) from repo root or `unity/`.
- **Read line ranges**: Use line ranges (`StartLine`/`EndLine`) on large files instead of reading entire files.
- **Skip out-of-scope files by default**: Do **not** read `docs/`, `git log`, `unity/build/*.log`, `unity/Assets/Scripts/Dev/DevScreenshot.cs`, `unity/Assets/Editor/*Checks.cs`, or unrelated C#/USS files unless explicitly asked to verify specs, run Unity validation, or capture screenshots.
- **No unsolicited web search or process checks**: Do **not** run web searches or check running processes (`Unity.exe`) unless explicitly asked.

## 2. Never Inspect or Recurse Into
- `unity/Library/`, `unity/Temp/`, `unity/Obj/`, `unity/Logs/`, `unity/UserSettings/`, `unity/.utmp/`
- `unity/build/` (logs and nested validation projects)
- `SchoolState ต้นแบบ/`, `prototype/`, `unity/Assets/Fonts/`
- `*.meta`, `*.zip`, `*.mp4`

## 3. Active Project Map (`unity/Assets/`)
The active game lives in the Unity project under `unity/`.

### Scripts (`unity/Assets/Scripts/`)
- `Creation/` — Character creation UI & matching (`CharacterCreationScreen.cs`, `CreationCatalog.cs`, `CharacterData.cs`, `CreationMatch.cs`, `CreationRules.cs`, `CcWidgets.cs`)
- `School/` — School settings flow (`SchoolSettingsCatalog.cs`, `SchoolSettingsScreen.cs`)
- `Game/` — Gameplay & world generation (`WorldGenerator.cs`, etc.)
- `Localization/` — Runtime flat-JSON loader & binders (`Loc.cs`, `LocBinder.cs`)
- `UI/` — Menus, popups, and vector icons (`MainMenuController.cs`, `LanguagePopup.cs`, `WelcomeCard.cs`, `LineIcon.cs`)
- `Dev/` — Dev screenshot/CLI harness (`DevScreenshot.cs`)

### UI Styles & Vector Icons
- `unity/Assets/Resources/UI/CharacterCreation.uss` — Stylesheet for character creation and school settings screens.
- `unity/Assets/UI/Tokens.uss` — Shared design tokens (colors, spacing, font sizes).
- `unity/Assets/Scripts/UI/LineIcon.cs` — Vector icons (`enum LineIconKind`); check here directly when adding or reusing icons.
- **Mandatory Icon & Logo Style (`.agents/rules/icon-style.md`)**: Every new icon/logo MUST use the **Duolingo Cozy Flat Solid Vector** theme — plump, generously rounded shapes, **100% Solid Color (no gradients, no thin wireframe strokes)**, built with `MakeDuoTone` + `FillRoundRect`/`FillCircle`/`FillEllipse`/`FillPill`/`FillPlumpPoly` in `LineIcon.cs` (never use `QuadraticCurveTo` in Unity 6 `Painter2D`).

### Editor Validation (`unity/Assets/Editor/`)
- `MatchingChecks.cs`, `PersonalityGuidanceChecks.cs`, `PersonalityQuizChecks.cs`, `SchoolSettingsChecks.cs`, `GameWorldChecks.cs`

## 4. Localization Rules (`unity/Assets/Resources/Localization/`)
- Supported languages (`languages.json`): `th`, `en`, `id`, `zh-TW`, `fil` (5 languages).
- Root string tables: `{code}.json` (`th.json`, `en.json`, `id.json`, `zh-TW.json`, `fil.json`).
- Screen-specific tables (`{code}/`):
  - `creation.json` — Character creation UI, traits, LGBTQ+, religions, jobs, 16-personality quiz, ideology
  - `school.json` — School settings flow
  - `game.json` — Core game text
- **Hard constraints**:
  1. **Flat JSON only**: Must be single-level `"key": "value"` strings (parsed by `FlatJson.Parse` in `unity/Assets/Scripts/Localization/Loc.cs`).
  2. **Key parity**: Keep identical key sets across all 5 languages (`th`, `en`, `id`, `zh-TW`, `fil`).
  3. **No middle dot `·`**: Never use `·` inside localization values (checked by `PersonalityQuizChecks.cs` and `SchoolSettingsChecks.cs`).
  4. **Copy/translation workflow**: Edit `unity/Assets/Resources/Localization/` directly and validate JSON syntax, key parity, and no `·` in one Python command — do not read C#, USS, or `docs/`.

## 5. Design Docs (`docs/`)
Consult **only** when changing game design/rules or verifying specs:
- `GDD.md`, `B-player.md`, `decisions-log.md`, `system-map.md`, `vertical-slice.md`, `creation-matching.md`, `personality-quiz.md`, `school-settings.md`
