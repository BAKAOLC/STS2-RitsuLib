from __future__ import annotations

import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path


DEFAULT_WORKSHOP_TITLE = "RitsuLib"
DEFAULT_WORKSHOP_TAGS = ("Tools & APIs",)

WORKSHOP_CONFIG_NAME = "workshop.json"
WORKSHOP_CONTENT_DIR_NAME = "content"
WORKSHOP_PREVIEW_IMAGE_NAME = "image.png"
WORKSHOP_MOD_ID_NAME = "mod_id.txt"
WORKSHOP_CHANGE_NOTE_MAX_UTF8_BYTES = 6000
_WORKSHOP_CHANGE_NOTE_TRUNCATION_MARKER = "\n\n…"
_REPO_ROOT = Path(__file__).resolve().parents[2]
_DEFAULT_MARKDOWN_STEAM_BBCODE_PROJECT = (
    _REPO_ROOT / "tools" / "MarkdownSteamBbCode" / "MarkdownSteamBbCode.csproj"
)
_SECTION_DIVIDER_RE = re.compile(r"\r?\n---(?:\r?\n|$)")
_LEADING_ENGLISH_HEADING_RE = re.compile(r"^\s*#{1,6}[ \t]+english[ \t]*#*[ \t]*(?:\r?\n|$)", re.IGNORECASE)


def read_workshop_change_note(
    release_notes: Path | None,
    *,
    fallback: str,
    converter_exe: Path | None = None,
) -> str:
    if release_notes is None or not release_notes.is_file():
        return fallback

    text = release_notes.read_text(encoding="utf-8").strip()
    if not text:
        return fallback

    english = extract_english_release_notes(text)
    if not english:
        return fallback

    return _markdown_to_bounded_workshop_change_note(english, converter_exe=converter_exe)


def extract_english_release_notes(text: str) -> str:
    normalized = text.strip()
    if not normalized:
        return ""

    english = _SECTION_DIVIDER_RE.split(normalized, maxsplit=1)[0].strip()
    if not english:
        return ""

    stripped = _LEADING_ENGLISH_HEADING_RE.sub("", english, count=1).lstrip("\r\n").strip()
    return stripped


def _markdown_to_bounded_workshop_change_note(
    markdown: str,
    *,
    converter_exe: Path | None = None,
) -> str:
    resolved_exe = _resolve_markdown_converter_exe(converter_exe)
    if resolved_exe is not None:
        return _run_converter_exe_md2bb(
            resolved_exe,
            markdown,
            max_utf8_bytes=WORKSHOP_CHANGE_NOTE_MAX_UTF8_BYTES,
        )

    converted = markdown_to_steam_bbcode(markdown, converter_exe=None)
    if _utf8_size(converted) <= WORKSHOP_CHANGE_NOTE_MAX_UTF8_BYTES:
        return converted

    lines = markdown.splitlines()
    low = 1
    high = len(lines)
    best = ""
    kept_lines = 0
    while low <= high:
        middle = (low + high) // 2
        candidate = _convert_truncated_markdown("\n".join(lines[:middle]))
        if _utf8_size(candidate) <= WORKSHOP_CHANGE_NOTE_MAX_UTF8_BYTES:
            best = candidate
            kept_lines = middle
            low = middle + 1
        else:
            high = middle - 1

    if not best:
        first_line = lines[0] if lines else markdown
        best = _truncate_single_markdown_line(first_line)
        kept_lines = 1 if best else 0

    print(
        "[release] warning: Steam Workshop change note exceeded "
        f"{WORKSHOP_CHANGE_NOTE_MAX_UTF8_BYTES} UTF-8 bytes; "
        f"kept the first {kept_lines} complete line(s).",
        file=sys.stderr,
        flush=True,
    )
    return best or "…"


def _convert_truncated_markdown(markdown: str) -> str:
    converted = markdown_to_steam_bbcode(markdown.rstrip())
    return converted.rstrip() + _WORKSHOP_CHANGE_NOTE_TRUNCATION_MARKER


def _truncate_single_markdown_line(line: str) -> str:
    low = 0
    high = len(line)
    best = ""
    while low <= high:
        middle = (low + high) // 2
        candidate = _convert_truncated_markdown(line[:middle])
        if _utf8_size(candidate) <= WORKSHOP_CHANGE_NOTE_MAX_UTF8_BYTES:
            best = candidate
            low = middle + 1
        else:
            high = middle - 1
    return best


def _utf8_size(text: str) -> int:
    return len(text.encode("utf-8"))


def markdown_to_steam_bbcode(
    markdown: str,
    *,
    converter_exe: Path | None = None,
    max_utf8_bytes: int | None = None,
) -> str:
    resolved_exe = _resolve_markdown_converter_exe(converter_exe)
    if resolved_exe is not None:
        return _run_converter_exe_md2bb(resolved_exe, markdown, max_utf8_bytes=max_utf8_bytes)

    tool_project = _resolve_markdown_steam_bbcode_project()
    try:
        result = subprocess.run(
            [
                "dotnet",
                "run",
                "--project",
                str(tool_project),
                "--",
                "md2bb",
            ],
            input=markdown,
            text=True,
            encoding="utf-8",
            capture_output=True,
            check=True,
        )
    except FileNotFoundError as e:
        msg = "dotnet was not found while converting Markdown to Steam BBCode."
        raise RuntimeError(msg) from e
    except subprocess.CalledProcessError as e:
        detail = (e.stderr or e.stdout or "").strip()
        msg = "Markdown to Steam BBCode conversion failed"
        if detail:
            msg += f": {detail}"
        raise RuntimeError(msg) from e

    return result.stdout.strip()


def _run_converter_exe_md2bb(
    converter_exe: Path,
    markdown: str,
    *,
    max_utf8_bytes: int | None = None,
) -> str:
    if not converter_exe.is_file():
        msg = f"Workshop Markdown converter executable does not exist: {converter_exe}"
        raise RuntimeError(msg)

    cmd = [str(converter_exe), "md2bb"]
    if max_utf8_bytes is not None:
        cmd.extend(["--max-utf8-bytes", str(max_utf8_bytes)])

    try:
        result = subprocess.run(
            cmd,
            input=markdown,
            text=True,
            encoding="utf-8",
            capture_output=True,
            check=True,
        )
    except FileNotFoundError as e:
        msg = f"Workshop Markdown converter executable could not be started: {converter_exe}"
        raise RuntimeError(msg) from e
    except subprocess.CalledProcessError as e:
        detail = (e.stderr or e.stdout or "").strip()
        msg = f"Markdown to Steam BBCode conversion failed ({converter_exe})"
        if detail:
            msg += f": {detail}"
        raise RuntimeError(msg) from e

    warning = (result.stderr or "").strip()
    if warning:
        print(warning, file=sys.stderr, flush=True)

    return result.stdout.strip()


def _resolve_markdown_converter_exe(explicit: Path | None) -> Path | None:
    if explicit is not None:
        return explicit

    for env_name in ("RITSLIB_MARKDOWN_STEAM_BBCODE_EXE", "RITSLIB_WORKSHOP_UPLOADER_EXE"):
        raw = os.environ.get(env_name, "").strip()
        if not raw:
            continue
        p = Path(raw).expanduser()
        return p.resolve() if p.is_absolute() else (_REPO_ROOT / p).resolve()

    return None


def _resolve_markdown_steam_bbcode_project() -> Path:
    raw = os.environ.get("RITSLIB_MARKDOWN_STEAM_BBCODE_PROJECT", "").strip()
    if raw:
        project = Path(raw).expanduser()
        project = project.resolve() if project.is_absolute() else (_REPO_ROOT / project).resolve()
    else:
        project = _DEFAULT_MARKDOWN_STEAM_BBCODE_PROJECT

    if not project.is_file():
        msg = (
            "No Markdown-to-Steam-BBCode converter is configured. "
            "Pass --workshop-uploader-exe (or set RITSLIB_WORKSHOP_UPLOADER_EXE / "
            "RITSLIB_MARKDOWN_STEAM_BBCODE_EXE) to STS2-WorkshopUploader.Cli.exe."
        )
        raise RuntimeError(msg)

    return project


def prepare_workshop_workspace(
    *,
    bundle_staging_root: Path,
    workspace: Path,
    title: str,
    description: str | None,
    visibility: str,
    tags: list[str],
    change_note: str,
    localized: dict[str, dict[str, str]],
) -> None:
    if not bundle_staging_root.is_dir():
        msg = f"bundle staging directory does not exist: {bundle_staging_root}"
        raise RuntimeError(msg)

    workspace.mkdir(parents=True, exist_ok=True)
    preview_image = workspace / WORKSHOP_PREVIEW_IMAGE_NAME
    if not preview_image.is_file():
        msg = f"Workshop workspace missing preview image: {preview_image}"
        raise RuntimeError(msg)

    content_dir = workspace / WORKSHOP_CONTENT_DIR_NAME
    shutil.rmtree(content_dir, ignore_errors=True)
    content_dir.mkdir(parents=True, exist_ok=True)
    copy_tree_contents(bundle_staging_root, content_dir)

    write_workshop_config(
        workspace / WORKSHOP_CONFIG_NAME,
        title=title,
        description=description,
        visibility=visibility,
        tags=tags,
        change_note=change_note,
        localized=localized,
    )


def upload_workshop_workspace(
    *,
    uploader_exe: Path,
    workspace: Path,
    item_id: str | None,
    allow_create: bool,
) -> None:
    if not uploader_exe.is_file():
        msg = f"Workshop uploader executable does not exist: {uploader_exe}"
        raise RuntimeError(msg)
    if not workspace.is_dir():
        msg = f"Workshop workspace does not exist: {workspace}"
        raise RuntimeError(msg)
    has_existing_id = bool(item_id or (workspace / WORKSHOP_MOD_ID_NAME).is_file())
    if not allow_create and not has_existing_id:
        msg = (
            f"Workshop upload needs --workshop-item-id or {WORKSHOP_MOD_ID_NAME}. "
            "Pass --workshop-create to allow creating a new Steam Workshop item."
        )
        raise RuntimeError(msg)

    cmd = [str(uploader_exe), "upload", "-w", str(workspace)]
    if item_id:
        cmd.extend(["-i", item_id])
    if allow_create and not has_existing_id:
        cmd.append("--create")
    try:
        subprocess.run(cmd, cwd=uploader_exe.parent, check=True)
    except FileNotFoundError as e:
        msg = f"Workshop uploader executable could not be started: {uploader_exe}"
        raise RuntimeError(msg) from e
    except subprocess.CalledProcessError as e:
        msg = f"Workshop uploader failed with exit code {e.returncode}: {uploader_exe}"
        raise RuntimeError(msg) from e


def copy_tree_contents(source: Path, destination: Path) -> None:
    for child in source.iterdir():
        target = destination / child.name
        if child.is_dir():
            shutil.copytree(child, target)
        elif child.is_file():
            shutil.copy2(child, target)


def write_workshop_config(
    path: Path,
    *,
    title: str,
    description: str | None,
    visibility: str,
    tags: list[str],
    change_note: str,
    localized: dict[str, dict[str, str]],
) -> None:
    config = {
        "title": title,
        "visibility": visibility,
        "changeNote": change_note,
        "tags": tags,
        "dependencies": [],
    }
    if description:
        config["description"] = description
    if localized:
        config["localized"] = localized
    path.write_text(
        json.dumps(config, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
