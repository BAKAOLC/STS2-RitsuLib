# Contributing to RitsuLib

[中文](CONTRIBUTING.zh.md)

Bug reports, fixes, reusable APIs, documentation, and translations are all welcome. Keep each contribution focused on
a single clear problem or use case.

## Issues and feature requests

Search existing issues first, then use the repository's issue templates. For bugs, include the game and RitsuLib versions, relevant mods, reproduction steps, expected behavior, and logs.
Runtime logs are in `logs/godot.log` under the game's user data directory:

- Windows: `%AppData%\SlayTheSpire2\logs\godot.log`
- macOS: `~/Library/Application Support/SlayTheSpire2/logs/godot.log`
- Linux: `~/.local/share/SlayTheSpire2/logs/godot.log`

Remove sensitive information before sharing them.

Before adding an API or making substantial changes, describe the consuming mod's needs and discuss the proposed
behavior with maintainers.

## Development setup

You'll need:

- a .NET SDK supporting `net9.0`;
- Node.js and npm, for the bundled log viewer;
- uv, for the Python resource packer used by normal builds;
- game assemblies matching the API target.

Open `STS2-RitsuLib.sln` in Rider (or Visual Studio with ReSharper) to use the repository's formatting and
inspections.

The project finds local game installations automatically. To point it at specific paths, create a `local.props` based
on [local.props.template](local.props.template):

- `Sts2Dir`: game installation directory for local testing.
- `Sts2ApiSignatureRoot`: root for versioned API signatures. Each selected target and the shared baseline target
  require `sts2.dll`, `0Harmony.dll`, and `SmartFormat.dll` under `<root>/<api-version>/`. Use this for reproducible
  compatibility builds. Omitting it references the installed game and does not establish compatibility with older APIs.

Close the game, then run the following from the repository root:

```powershell
dotnet build STS2-RitsuLib.sln
```

The default build generates the manifest, builds the viewer, and installs RitsuLib into
`<Sts2Dir>/mods/STS2-RitsuLib/`, replacing an existing variant pack with the local single-API build. RitsuLib is a
DLL-only mod and does not require PCK export.

Use `Debug` for development and `Release` for distributable builds. The solution and every component share these two
configurations; the old Godot export configurations and project files have been removed. Build settings and output
paths are centralized in `build/RitsuLib.Build.props`, with explicit GodotSharp/source-generator references in
`Directory.Build.targets`.

```powershell
uv run python scripts/build_cli.py build
uv run python scripts/build_cli.py build --compat-targets all
uv run python scripts/build_cli.py pack --compat-targets 0.109.0
uv run python scripts/build_cli.py bundle
```

`build` defaults to Debug and the latest target; `pack` defaults to Release and the latest target; `bundle` defaults to
Release and every declared target. All accept `--configuration`, `--compat-targets`, `--signature-root`, and `--game-dir`.
Builds retain normal copy-to-game behavior for the latest target. Pack and bundle produce distribution artifacts without
installing them. Compatibility targets run sequentially.

| Output | Location |
| --- | --- |
| Facade and resolved compile dependencies | `artifacts/bin/<configuration>/<api>/` |
| Component build outputs | `artifacts/modules/<configuration>/shared/<project>/` and `compat/<api>/` |
| Intermediate files | `artifacts/obj/<project>/<configuration>/<api>/` |
| Complete single-target installation | `artifacts/runtime/<configuration>/<api>/` |
| Complete combined installation | `artifacts/bundle/<configuration>/` |
| NuGet and symbol packages | `artifacts/packages/<configuration>/nuget/` |
| Single-target and bundle ZIPs | `artifacts/packages/<configuration>/github/` |

Single-target outputs survive builds of other targets. Shared modules always use the baseline API; the combined
installation stores them once. Compile-output DLLs and the installation-root loader have different roles: use NuGet or
the installation's `RitsuLib.References.props` for consumers, and install the complete runtime directory for players.

Bundled resources live in `assets/images/`, `assets/localization/<category>/`, and `assets/themes/`.
Debug and Release installations and NuGet packages contain one `assets.rpak`, shared by every compatibility target.
The Python packer writes the openly documented RPAK v1 resource format, with no embedded ZIP or other archive.
Its front index maps case-sensitive UTF-8 paths to resource offsets and lengths. Payloads are clustered by parent
directory and file extension; each cluster starts on a 4 KiB boundary. Stored payloads smaller than 64 KiB come first,
aligned to 16 bytes; larger resources start on 4 KiB boundaries. Names break ties ordinally. This keeps related small
resources together and permits direct reads of individual resources without extracting files to disk.
Resources are stored directly by default. Optional automatic compression uses zlib only for entries that become
smaller; each entry remains independently readable. The pack is not encrypted.
Output is deterministic and contains no timestamps. The reader retains the index, not the resource contents.

RPAK v1 uses little-endian integers. The 32-byte header contains `RITSUPK\0` (8 bytes), version (uint32), entry count
(uint32), index byte length (uint64), and the page-aligned data start (uint64). The index immediately follows, sorted
by path; each entry stores path byte length (uint32), codec (uint32: 0 = stored, 1 = zlib), absolute file offset
(uint64), stored byte length (uint64), decoded byte length (uint64), then the UTF-8 path bytes.
Unknown codecs are rejected; stored entries must have equal stored and decoded lengths. Padding is zero-filled.
Limits are 100,000 entries, a 16 MiB index, and 4,096 UTF-8 bytes
per path. Paths must use forward slashes without empty or dot segments, colons, or null characters; duplicates are
rejected. Source symlinks are not supported.

The reusable `ResourcePack` API accepts RPAK files, ZIP files, or directories; it does not assume this asset layout.
Pack files open on first use and stay open until disposal. Resource bytes are not cached by the pack.

```csharp
using var pack = ResourcePack.FromFile("/path/to/my-content.rpak");
var imageBytes = pack.ReadAllBytes("portraits/hero.png");
var text = pack.ReadAllText("credits.txt");
var paths = pack.EnumerateFiles("portraits", recursive: true);
using var translations = I18N.FromResourcePack(pack, "languages", instanceName: "MyMod");
```

Both types are in `STS2RitsuLib.Utils`. Keep the pack alive for its consumers and dispose them before disposing the
pack. Use `ResourcePack.FromDirectory` for loose files or `FromZip` for existing ZIPs. Recreate a reader after replacing
its file; an existing RPAK reader keeps reading its original file snapshot. Missing resources fail when requested.
RPAK and directory reads support concurrency; ZIP reads remain serialized.

```csharp
var images = await Task.WhenAll(paths.Select(path => pack.ReadAllBytesAsync(path, cancellationToken)));
```

RPAK asynchronous reads use independent offsets on one handle. Compressed resources decode on worker threads; the
method only returns bytes, so create textures and other game objects on the game thread. Dispose waits for already
started reads. Each request allocates its full resource size, plus the stored size for compressed data; limit the
number of simultaneous large requests to fit the desired memory budget.

To rebuild only the resource file without compiling DLLs, run `uv run python scripts/build_cli.py assets`.
This defaults to Release and writes `artifacts/assets/Release/assets.rpak`; `--configuration Debug` selects the Debug
output directory. Close the game and copy the resource file into the installation.
Start the game again to load the replacement resources. Theme files in the user theme
directory follow the catalog's existing override and version rules.

To inspect or modify installed resources, use the existing build entry point to export them to an empty directory:

```powershell
uv run python scripts/build_cli.py assets --extract /path/to/assets.rpak --output /path/to/editable-assets
# Edit the exported images, JSON, and text using ordinary editors, then rebuild the whole resource file:
uv run python scripts/build_cli.py assets --source /path/to/editable-assets --output /path/to/assets.rpak
```

The original resource tree is also maintained in `assets/` in this repository. Custom-directory generation and
extraction only require uv/Python, not a .NET build. Add `--compression auto` to resource generation when desired;
normal builds accept `/p:RitsuLibAssetCompression=auto`. The default is `none`. Export and generation stream resource
data rather than loading the whole pack into memory. Generation writes a complete temporary file on the destination
volume, then atomically replaces the output; failed generation preserves the previous file. Existing RPAK readers can
finish against the original file while a replacement is published; create a new reader to use the replacement.
Concurrent generators targeting the same output are not coordinated: the last successful replacement wins.
Install the rebuilt file as a complete replacement with the game closed; loose exported files are for editing, not
an installation overlay. No separate resource viewer is required.

## Code and API design

Follow [.editorconfig](.editorconfig) and the surrounding code. Keep identifiers and implementation comments in
English, and use localization for translated UI text. Implement game behavior through mod-owned code, patches, and
resources; treat game files and recovered source as read-only references.

Public and protected APIs are long-term compatibility commitments. Add APIs for concrete consumer needs and preserve
existing source and binary compatibility. Provide English and Chinese XML documentation covering usage, inputs,
outputs, and any lifecycle or ownership requirements.

Validate inputs and define failure behavior. For shared APIs, account for multiple mods, repeated calls, and resource
lifetime. Make registration conflicts and callback ordering explicit.

## Validation

Format changed C# files with the repository-configured ReSharper formatter and resolve all inspection findings.
Verify the build, verify the affected behavior in the game, and check the logs. For public API changes, also build and
test a consuming mod. Bug fixes should cover the original reproduction and relevant edge cases.

Changes affecting game API compatibility or package/manifest generation require sequential builds of all
`RitsuLibCompatTargets` declared in [build/RitsuLib.Compatibility.props](build/RitsuLib.Compatibility.props). Select each target with
`/p:Sts2ApiCompat=<version>` and provide matching reference assemblies. Only the latest API target installs into the
game directory.

Module ownership is declared in [build/RitsuLib.Modules.items](build/RitsuLib.Modules.items). Shared contains stable
contracts and infrastructure; Ui depends on Shared; Settings depends on Shared and Ui; Runtime adds version-specific
game integration. The root project is a generated type-forwarding facade. Shared, Ui, Settings, and the loader compile
against `RitsuLibSharedApiCompat`, independently of the selected Runtime target. Keep version-varying calls in Runtime
behind internal host contracts, and keep reusable UI independent of settings registration.

Normal builds deploy a complete single-target module tree. Artifact builds and CI package that same tree, combine
variants only when shared modules match byte for byte, and validate manifests, hashes, and XML documentation.
Run `uv run python scripts/ci/ci_build.py --signature-root <root>` to exercise the artifact workflow locally;
it does not install into the live game directory.

For documentation changes, check links, examples, and consistency between languages. For documentation-site changes,
use the tool versions in [docs/package.json](docs/package.json) and [the docs workflow](.github/workflows/gh-pages.yml),
then run from `docs/`:

```powershell
pnpm install --frozen-lockfile
pnpm build
```

Preview the affected pages to check layout and navigation.

## Pull requests

Prefer `dev` as the PR merge target (base branch), unless maintainers specify another target.

Use [the PR template](.github/PULL_REQUEST_TEMPLATE.md) to explain the problem, the resulting behavior, and validation.
Include examples or screenshots where they help reviewers. State which game/API versions were tested and be honest
about checks you haven't finished.

Keep changes focused and update the corresponding English and Chinese documentation together. Leave local
configuration, game binaries, and generated output out of the diff. Coordinate version and release metadata changes
with maintainers.
