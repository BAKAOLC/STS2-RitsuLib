# Contributing to RitsuLib

[中文](CONTRIBUTING.zh.md)

Bug reports, fixes, reusable APIs, documentation, and translations are welcome. Keep each contribution focused on a single clear problem or use case.

## Issues and Feature Requests

Search existing issues first, then open a new issue using the repository's issue templates.

- **Bug reports**: include the game and RitsuLib versions, relevant mods, reproduction steps, expected vs. actual behavior, and the **original `godot.log`** (or a RitsuLib self-check `.zip` archive). Do **not** replace raw logs with AI-generated summaries, which drop stack traces and context needed for diagnosis.
- **API proposals and major changes**: open an issue first to describe the consuming mod's use case and align on the design before implementing.

Runtime logs are stored under the game's user data directory:

- Windows: `%AppData%\SlayTheSpire2\logs\godot.log`
- macOS: `~/Library/Application Support/SlayTheSpire2/logs/godot.log`
- Linux: `~/.local/share/SlayTheSpire2/logs/godot.log`

Remove any sensitive personal information before sharing logs.

## Development Setup

### Prerequisites

- .NET SDK supporting `net9.0`
- Node.js and npm (for building the bundled log viewer)
- `uv` (for Python build, packaging, and asset scripts)
- Slay the Spire 2 assemblies matching your target API version

Open `STS2-RitsuLib.sln` in Rider (or Visual Studio with ReSharper) to use the repository's formatting and inspection rules.

### Local Paths (`local.props`)

The build auto-discovers standard Steam installations. To override paths locally, copy [local.props.template](local.props.template) to `local.props` (git-ignored):

- `Sts2Dir`: local Slay the Spire 2 installation directory used for testing and deployment.
- `Sts2ApiSignatureRoot`: root directory for versioned API reference assemblies (`<root>/<api-version>/` containing `sts2.dll`, `0Harmony.dll`, and `SmartFormat.dll`). Required for reproducible multi-version compatibility builds; omitting it falls back to the local game installation.

## Building and Packaging

Close the game before building so deployment files are not locked, then run from the repository root:

```powershell
dotnet build STS2-RitsuLib.sln
```

The default `Debug` build targets the latest API baseline, generates the manifest, builds the log viewer and `assets.rpak`, and installs the complete single-target runtime into `<Sts2Dir>/mods/STS2-RitsuLib/`.

Use `Debug` for local development and `Release` for distributable builds. Common CLI workflows:

```powershell
uv run python scripts/build_cli.py build
uv run python scripts/build_cli.py build --compat-targets all
uv run python scripts/build_cli.py pack --compat-targets <api-version>
uv run python scripts/build_cli.py bundle
```

- `build` defaults to `Debug` and the latest API target, copying the latest target into `<Sts2Dir>/mods/STS2-RitsuLib/`.
- `pack` defaults to `Release` and the latest target; `bundle` defaults to `Release` and all declared targets. Neither installs into the game directory.
- All commands accept `--configuration`, `--compat-targets`, `--signature-root`, and `--game-dir`. Compatibility targets are always built sequentially.

### Bundled Assets (`assets/`)

Bundled images, localization files, and themes live under `assets/` (`images/`, `localization/`, `themes/`) and are packed into a shared `assets.rpak` during normal builds.

To rebuild or inspect `assets.rpak` without a .NET build:

```powershell
# Rebuild from repository assets/
uv run python scripts/build_cli.py assets

# Extract an existing assets.rpak to an empty directory, edit, and repack
uv run python scripts/build_cli.py assets --extract /path/to/assets.rpak --output /path/to/editable-assets
uv run python scripts/build_cli.py assets --source /path/to/editable-assets --output /path/to/assets.rpak
```

Pass `--configuration Debug` to write to the Debug output directory, or `--compression auto` (or `/p:RitsuLibAssetCompression=auto` on normal builds) to enable per-entry compression.

### Build Outputs

Build settings and paths are centralized in [build/RitsuLib.Build.props](build/RitsuLib.Build.props).

| Artifact | Path |
| --- | --- |
| Facade and compile-time references | `artifacts/bin/<configuration>/<api>/` |
| Individual module outputs | `artifacts/modules/<configuration>/shared/<project>/` and `compat/<api>/` |
| Intermediate build files | `artifacts/obj/<project>/<configuration>/<api>/` |
| Complete single-target installation | `artifacts/runtime/<configuration>/<api>/` |
| Complete multi-target bundle | `artifacts/bundle/<configuration>/` |
| NuGet and symbol packages | `artifacts/packages/<configuration>/nuget/` |
| GitHub release ZIPs | `artifacts/packages/<configuration>/github/` |

## Module Architecture

Module ownership is defined in [build/RitsuLib.Modules.items](build/RitsuLib.Modules.items), and API targets are declared in [build/RitsuLib.Compatibility.props](build/RitsuLib.Compatibility.props).

| Module | Responsibility |
| --- | --- |
| `Shared` | Stable public contracts, utilities, localization, and core infrastructure |
| `Ui` | Reusable UI controls, shell themes, layers, dialogs, and toasts (depends only on `Shared`) |
| `Settings` | Mod Settings registration, persistence, and submenu UI (depends on `Shared` and `Ui`) |
| `Runtime` | Version-specific Slay the Spire 2 integration, patches, and registries |
| `Loader` / Root facade | Runtime module loader at the mod root; generated type-forwarding facade for compile compatibility |

- `Shared`, `Ui`, `Settings`, and the loader compile against `RitsuLibSharedApiCompat`, independent of the selected `Runtime` target.
- Keep version-varying game API calls inside `Runtime` behind internal host contracts.
- Keep reusable UI in `Ui` decoupled from settings registration in `Settings`.

## Code and API Guidelines

- Follow [.editorconfig](.editorconfig) and match surrounding code conventions.
- Write identifiers and code comments in English; place user-facing UI text in localization files.
- Implement game behavior changes through mod code, patches, and mod-owned resources. Treat game files and recovered source strictly as read-only references.
- Treat `public` and `protected` APIs as long-term compatibility commitments: preserve source and binary compatibility, validate inputs, define failure/conflict/ordering behavior clearly, and consider multi-mod coexistence and resource lifetimes.
- Provide bilingual (English and Chinese) XML documentation comments for public and protected APIs covering usage, parameters, return values, and lifecycle expectations.

## Validation

- **C# changes**: format edited files with the repository ReSharper configuration, resolve all inspection findings, confirm the build passes, and verify the behavior and `godot.log` in-game. When modifying public APIs, also build and test a consuming mod.
- **Compatibility and packaging changes**: sequentially build all `RitsuLibCompatTargets` declared in [build/RitsuLib.Compatibility.props](build/RitsuLib.Compatibility.props) using `/p:Sts2ApiCompat=<version>` with matching signature assemblies. You can also run the full local CI packaging check (without touching your live game directory):

```powershell
uv run python scripts/ci/ci_build.py --signature-root <path-to-signatures>
```

- **Documentation changes**: verify links, code examples, and English/Chinese consistency. For the VitePress site under `docs/`, use the tool versions specified in [docs/package.json](docs/package.json) and [.github/workflows/gh-pages.yml](.github/workflows/gh-pages.yml), then run:

```powershell
cd docs
pnpm install --frozen-lockfile
pnpm build
```

Preview changed pages locally to verify layout and navigation.

## Pull Requests

- Target `dev` as the base branch unless maintainers specify otherwise.
- Use [the PR template](.github/PULL_REQUEST_TEMPLATE.md) to explain the problem, behavior changes, tested game/API versions, and any checks not yet completed. Attach screenshots for UI changes.
- Keep diffs focused and update English and Chinese documentation together.
- Do not commit `local.props`, game binaries, or generated artifacts. Coordinate version and release metadata changes with maintainers.
