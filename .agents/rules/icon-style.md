---
description: Standard icon and logo art direction for SchoolStateProject — Duolingo-inspired Cozy Flat Solid Vector style.
---

# Icon & Logo Design Standard (Duolingo Cozy Flat Solid Vector)

Whenever adding a **new icon, badge, or logo** to this project (in `unity/Assets/Scripts/UI/LineIcon.cs`, `unity/Assets/Scripts/Creation/GuidanceIcon.cs`, or any new `Painter2D` / UI vector component), you MUST follow this visual standard so all icons stay cohesive with the game's Cozy Flat Vector characters (`ChibiView.cs`).

## 1. Visual Style Rules (Mandatory)
- **Duolingo-inspired Cozy Flat Vector**: Plump, friendly, toy-like silhouettes with generous corner rounding and soft curves. Never draw sharp geometric spikes or thin hollow wireframes (`Stroke = 2f` outlines).
- **100% Solid Color — NO Gradients**: Use flat, crisp, solid-color shapes layered on top of each other (base body + lighter solid secondary facet/highlight + crisp solid interior cutout + darker solid anchor/base). Never use color gradients, drop shadows, or blurry glows.
- **Zero Thin Outlines**: Prefer filled solid primitives (`FillRoundRect`, `FillCircle`, `FillEllipse`, `FillPlumpPoly`) and chunky rounded pills (`FillPill`, `LineCap.Round`, `LineJoin.Round`, `width >= 2.2f * k` for primary strokes / `>= 1.4f * k` for inner details).
- **Consistent 24×24 Grid (`LineIcon.cs`)**: Keep artwork comfortably centered inside `2.0..22.0` safe bounds with generous rounded corners (`r = 1.6..4.8`).

## 2. Color & Theme Integration (`DuoTone`)
- Derive all solid shades from `resolvedStyle.color` via `MakeDuoTone(resolvedStyle.color, _emphasized)` so USS design tokens (`Tokens.uss`, `Game.uss`) automatically control semantic colors (stat rings, warn/crit states, selected tabs, dark/colored buttons):
  - `t.Main` — Primary solid body color (`resolvedStyle.color`).
  - `t.Light` — Solid lighter flat tint (for overlapping back elements, secondary surfaces, and flat specular pills).
  - `t.Soft` — High-contrast solid interior cutout/detail color (eyes, faces, screens, dots, symbols, cracks). Automatically switches to dark slate when `resolvedStyle.color` is light/white (`luminance >= 0.72`) so interior details never disappear on white-on-dark buttons.
  - `t.Deep` — Solid darker shade (for roofs, stems, handles, book spines, bases, wheels).
- Never hardcode raw colors inside `LineIcon.cs` unless a component explicitly defines a standalone multi-color brand logo.

## 3. No OS Emoji Icons & ChibiView Fade Rule
- **NEVER render raw OS emoji fonts** for icons, subject badges, activities, moods, or event popups. Always use `LineIcon` (`LineIconKind`) or `CcWidgets.EmojiGlyph(...)` (which renders Duolingo Cozy Flat Solid vectors via `LineIcon.AttachEmoji`). When introducing a new emoji key, add a dedicated `DrawEmoji*` or `DrawDuo*` solid vector case in `LineIcon.cs`.
- **NEVER apply CSS `opacity < 1` directly to a container holding `ChibiView`** (Unity UI Toolkit multiplies alpha per vector layer, causing hair/ears/neck X-ray bleed-through). Instead, dim sibling text/chips in USS and let `ChibiView`'s built-in Layer 15 surface veil (`DimFade` or ancestor `.disabled`/`.refused`/`.off`) fade the composited character cleanly.

## 4. Unity 6 `Painter2D` Implementation Rules
- **NEVER use `QuadraticCurveTo`** (causes the Unity 6 `(0,0)` spike bug). Always use `BezierCurveTo`, `Arc`, `LineTo`, and `MoveTo`.
- Reuse the existing solid helpers in `unity/Assets/Scripts/UI/LineIcon.cs`:
  - `MakeDuoTone`, `FillRoundRect`, `FillCircle`, `FillEllipse`, `FillPill`, `FillPlumpPoly`, `FillTorso`.
- Name every new icon renderer `DrawDuo<Name>(Painter2D p, System.Func<float, float, Vector2> P, float k, DuoTone t)` and dispatch it from `Draw()`'s `switch (_kind)`.
