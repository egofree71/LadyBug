"""Structural tests using synthetic observations, independent of MAME."""

import json
import tempfile
import unittest
from pathlib import Path

from validate_recording import RecordingError, export_json, validate


def sample_recording():
    return [
        {"type": "start", "schema": "mame-interactive-observation-v1",
         "initial": {"tick0": {"tick": 0, "mameFrame": 100}}},
        {"type": "frame", "data": {"tick": 1, "mameFrame": 101, "extra": ["A", 7]}},
        {"type": "frame", "data": {"tick": 2, "mameFrame": 102}},
        {"type": "end", "samples": 3, "reason": "key"},
    ]


class ValidateRecordingTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.path = Path(self.directory.name) / "trace.jsonl"

    def write(self, records):
        self.path.write_text("".join(json.dumps(r) + "\n" for r in records),
                             encoding="utf-8")

    def test_valid(self):
        self.write(sample_recording())
        summary, _ = validate(self.path)
        self.assertEqual(summary["samples"], 3)
        self.assertEqual(summary["last_frame"], 102)
        self.assertFalse(summary["warnings"])

    def test_missing_end(self):
        self.write(sample_recording()[:-1])
        with self.assertRaisesRegex(RecordingError, "Missing end"):
            validate(self.path)

    def test_frame_gap(self):
        records = sample_recording()
        records[2]["data"]["mameFrame"] = 103
        self.write(records)
        with self.assertRaisesRegex(RecordingError, "expected video frame"):
            validate(self.path)

    def test_duplicate_tick(self):
        records = sample_recording()
        records[2]["data"]["tick"] = 1
        self.write(records)
        with self.assertRaisesRegex(RecordingError, "expected tick"):
            validate(self.path)

    def test_wrong_count(self):
        records = sample_recording()
        records[-1]["samples"] = 5
        self.write(records)
        with self.assertRaisesRegex(RecordingError, "end declares"):
            validate(self.path)

    def test_non_key_stop(self):
        records = sample_recording()
        records[-1]["reason"] = "reset"
        self.write(records)
        self.assertTrue(validate(self.path)[0]["warnings"])

    def test_trailing_record(self):
        records = sample_recording()
        self.write(records + [records[1]])
        with self.assertRaisesRegex(RecordingError, "after end"):
            validate(self.path)

    def test_invalid_json(self):
        self.path.write_text("{not JSON}\n", encoding="utf-8")
        with self.assertRaisesRegex(RecordingError, "Line 1"):
            validate(self.path)

    def test_duplicate_key(self):
        self.path.write_text('{"type":"start","type":"frame"}\n', encoding="utf-8")
        with self.assertRaisesRegex(RecordingError, "Duplicate JSON key"):
            validate(self.path)

    def test_non_finite_number(self):
        self.path.write_text('{"type":"start","extra":1e999}\n', encoding="utf-8")
        with self.assertRaisesRegex(RecordingError, "finite"):
            validate(self.path)

    def test_json_export_preserves_data(self):
        original = sample_recording()
        self.write(original)
        _, records = validate(self.path, save_records=True)
        destination = self.path.with_suffix(".json")
        export_json(destination, records)
        self.assertEqual(json.loads(destination.read_text(encoding="utf-8")), original)
        with self.assertRaises(FileExistsError):
            export_json(destination, records)


if __name__ == "__main__":
    unittest.main()
