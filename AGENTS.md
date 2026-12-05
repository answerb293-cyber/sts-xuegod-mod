# AGENTS.md

Slay the Spire 2 (`v0.114.0`, Godot 4.5.1 / .NET 9.0) custom character mod **学神 (XueGod)** (`Frisk239/sts-xuegod-mod`) — Chinese high-school themed deckbuilder built on pure `BaseLib` around a **Pressure Overdraft** core mechanic.

## Setup commands

- Restore deps: `dotnet restore src/XueGod.csproj` (requires `.NET SDK 9.0`, matching the game runtime)
- Build DLL:    `dotnet build src/XueGod.csproj -c Release` (auto-deploys to `<GameRoot>/mods/XueGod`; add `-p:SkipDeploy=true` to skip)
- Path setup:   copy `src/local.props.example` → `src/local.props` only if auto-discovery fails (it reads the Steam registry / `steamapps` and the Workshop `BaseLib/BaseLib.dll`)
- Pack `.pck`:  `Godot_v4.5.1-stable_mono_win64_console.exe --headless --export-pack ...` *(still M3 — `has_pck` is `false` for now)*
- Test:         `dotnet test` *(unit tests for Pressure / Meltdown / deterministic RNG rules — not wired yet)*
- Deploy local: handled by the `DeployToGame` MSBuild target; manual fallback is copying `<mod_id>.json`, `<mod_id>.dll`, `localization/`, and `custom_portraits/README.txt` into `<GameRoot>/mods/XueGod/`
- Upload:       `ModUploader.exe upload -w <workspace>` (via `megacrit/sts2-mod-uploader`)

## Project layout

- `GLOSSARY.md` — canonical domain language (`学神`, `压力`, `透支`, `破防`, `走神`, `甩锅`, `占位卡面`, `自定义覆写目录`)
- `docs/adr/` — accepted architectural decision records (`0001` pure BaseLib + `.pck`, `0002` Pressure Overdraft core mechanic, `0003` `.pck` placeholders + runtime portrait override)
- `docs/` — design & reference specs (`sts2-modding-guide.md`, `reference-catalog.md`, `character-design-benchmark.md`, `m1-card-design.md`, `m2-card-expansion.md`, `m3-watcher-benchmark-expansion.md`, `m4-scaling-and-infinite.md`, `build-and-pack.md`)
- `reference/` — *(gitignored)* shallow-cloned reference mods & official tools (`BaseLib-StS2`, `BaseLib-Wiki`, `ModTemplate-StS2`, `WatcherMod`, `Minty-Spire-2`, `STS2-RitsuLib`, `sts2-mod-uploader`)
- `src/` — pure-BaseLib C# `.NET 9.0` project: `XueGod.csproj` + path-discovery `.props`, `XueGod.json`, `ModEntry.cs`, `Character/`, `Pools/`, `Cards/`, `Powers/`, `Core/` (Pressure system), `Relics/`, `localization/{zhs,eng}/`, `custom_portraits/`

## Code style & architecture rules

- **Single dependency**: use pure `BaseLib` + standard Godot `.pck` (ADR-0001); never mix `STS2-RitsuLib` or patch internal framework classes.
- **Canonical domain terms**: follow `GLOSSARY.md`; use `XueGod` identifiers everywhere (never legacy `Whale` names or `Graft`).
- **Standard STS2 models**: use `CanonicalVars` / `DynamicVars`, `EnergyCost.UpgradeBy()`, and JSON localization (`zhs` + `eng` fallback) — no reflection hacks into `LocString._variables` or backing fields.
- **Multiplayer safety**: all Power hooks must check `player == Owner.Player`; all randomness must use deterministic run/combat RNG streams (never `Random.Shared`).
- **BaseLib pitfalls**: `CardModel.OnPlay` is `protected override`; retrieve pools via `ModelDb.CardPool<T>()`; instantiate fresh `DynamicVar`s per `CanonicalVars` read; clone starter cards via `ModelDb.Card<T>().CreateClone()`.
- **Portrait override**: `.pck` ships neutral placeholder art; optional user portraits load at runtime from `<ModDir>/custom_portraits/` with automatic center-crop/resize and single texture caching (ADR-0003).
- **No hardcoded paths**: discover game/Workshop paths via MSBuild `.props` with untracked local overrides (`local.props`).

## Testing instructions

- Unit tests: verify Pressure cap (`6`), Meltdown breakdown (`1` Vulnerable + `走神`), next-turn energy drain & remainder carry-over, and stack-scaled Powers.
- Compile verification: `dotnet build -c Release` must succeed with zero errors against installed `v0.114.0` `sts2.dll`.
- In-game smoke test: deploy into `<GameRoot>/mods/<ModDir>/` (not `%APPDATA%`), launch `SlayTheSpire2.exe`, verify `Loaded` status, full rarity/type reward pools (no black screens), `custom_portraits/` override loading, and clean `godot.log`.

## PR & commit conventions

- Default branch: `main`; use Conventional Commits (`feat:`, `fix:`, `docs:`, `refactor:`, `chore:`).
- Keep `AGENTS.md`, `GLOSSARY.md`, and `docs/adr/` in sync whenever mechanics, build commands, or target game version (`release_info.json`) change.

## Security & privacy

- **Never commit personal classmate photos or memes** (keep `custom_portraits/` and `local-portraits/` gitignored — ADR-0003).
- Never commit game binaries (`sts2.dll`, `SlayTheSpire2.pck`), Steam credentials, player saves, or local override files (`.env`, `*.user`, `local.props`).
- Keep `affects_gameplay: true` in `<mod_id>.json` so multiplayer clients validate mod compatibility properly.
