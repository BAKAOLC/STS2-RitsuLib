from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

_SCRIPTS_DIR = Path(__file__).resolve().parents[1]
if str(_SCRIPTS_DIR) not in sys.path:
    sys.path.insert(0, str(_SCRIPTS_DIR))

from release_lib import workshop


class WorkshopReleaseTests(unittest.TestCase):
    def test_extract_english_release_notes_strips_english_heading_and_chinese_section(self) -> None:
        source = (
            "## English\n\n"
            "### Added\n\n"
            "- Added `RitsuLib` option.\n\n"
            "---\n\n"
            "## 中文\n\n"
            "### 新增\n\n"
            "- 新增选项。\n"
        )
        extracted = workshop.extract_english_release_notes(source)
        self.assertEqual(extracted, "### Added\n\n- Added `RitsuLib` option.")

    def test_extract_english_release_notes_handles_crlf_and_preserves_other_headings(self) -> None:
        source = "### Added\r\n\r\n- Item one.\r\n\r\n---\r\n\r\n### 新增\r\n"
        extracted = workshop.extract_english_release_notes(source)
        self.assertEqual(extracted, "### Added\r\n\r\n- Item one.")

    def test_read_workshop_change_note_invokes_converter_exe_with_byte_limit(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            notes = tmp_path / "notes.md"
            notes.write_text(
                "## English\n\n### Fixed\n\n- Fixed `en_US` mapping.\n\n---\n\n## 中文\n",
                encoding="utf-8",
            )
            fake_exe = tmp_path / "STS2-WorkshopUploader.Cli.exe"
            fake_exe.write_bytes(b"")

            completed = mock.Mock(
                stdout="[h3]Fixed[/h3]\n[list]\n[*]Fixed [noparse]en_US[/noparse] mapping.\n[/list]\n",
                stderr="",
            )
            with mock.patch("release_lib.workshop.subprocess.run", return_value=completed) as run_mock:
                note = workshop.read_workshop_change_note(notes, fallback="fallback", converter_exe=fake_exe)

            self.assertEqual(
                note,
                "[h3]Fixed[/h3]\n[list]\n[*]Fixed [noparse]en_US[/noparse] mapping.\n[/list]",
            )
            cmd = run_mock.call_args.args[0]
            self.assertEqual(
                cmd,
                [
                    str(fake_exe),
                    "md2bb",
                    "--max-utf8-bytes",
                    str(workshop.WORKSHOP_CHANGE_NOTE_MAX_UTF8_BYTES),
                ],
            )
            self.assertEqual(run_mock.call_args.kwargs["input"], "### Fixed\n\n- Fixed `en_US` mapping.")

    def test_upload_workshop_workspace_passes_create_only_when_needed(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            fake_exe = tmp_path / "STS2-WorkshopUploader.Cli.exe"
            fake_exe.write_bytes(b"")
            ws = tmp_path / "ws"
            ws.mkdir()

            with mock.patch("release_lib.workshop.subprocess.run") as run_mock:
                workshop.upload_workshop_workspace(
                    uploader_exe=fake_exe,
                    workspace=ws,
                    item_id=None,
                    allow_create=True,
                )
            self.assertEqual(
                run_mock.call_args.args[0],
                [str(fake_exe), "upload", "-w", str(ws), "--create"],
            )

            (ws / "mod_id.txt").write_text("3747602295\n", encoding="utf-8")
            with mock.patch("release_lib.workshop.subprocess.run") as run_mock:
                workshop.upload_workshop_workspace(
                    uploader_exe=fake_exe,
                    workspace=ws,
                    item_id=None,
                    allow_create=True,
                )
            self.assertEqual(
                run_mock.call_args.args[0],
                [str(fake_exe), "upload", "-w", str(ws)],
            )

    def test_live_cli_converter_integration_when_present(self) -> None:
        sibling_cli = (
            Path(__file__).resolve().parents[3]
            / "sts2-workshop-uploader-mod"
            / "cli"
            / "STS2-WorkshopUploader.Cli"
            / "bin"
            / "Release"
            / "net9.0"
            / "STS2-WorkshopUploader.Cli.exe"
        )
        if not sibling_cli.is_file():
            self.skipTest("Sibling STS2-WorkshopUploader.Cli.exe is not built in this environment.")

        with tempfile.TemporaryDirectory() as tmp:
            notes = Path(tmp) / "notes.md"
            notes.write_text(
                "## English\n\n"
                "### Fixed\n\n"
                "- Fixed `RuntimeDetour` and [bracket] handling.\n\n"
                "---\n\n"
                "## 中文\n\n- 中文内容\n",
                encoding="utf-8",
            )
            bbcode = workshop.read_workshop_change_note(
                notes,
                fallback="fallback",
                converter_exe=sibling_cli,
            )

        self.assertNotIn("[h2]English[/h2]", bbcode)
        self.assertNotIn("[code]", bbcode)
        self.assertNotIn("[lb]", bbcode)
        self.assertIn("[h3]Fixed[/h3]", bbcode)
        self.assertIn("[noparse]RuntimeDetour[/noparse]", bbcode)
        self.assertIn("[bracket]", bbcode)
        self.assertNotIn("中文内容", bbcode)


if __name__ == "__main__":
    unittest.main()
