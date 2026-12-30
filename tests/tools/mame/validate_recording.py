"""Validate interactive observation JSONL structure without interpreting gameplay.

Optionally export a standard JSON array for inspection. Observations are preserved
as recorded; neither operation creates a regression fixture.
"""

import argparse
import json
import math
import sys
from pathlib import Path


class RecordingError(ValueError):
    """Invalid or incomplete observation recording."""


def unique_object(pairs):
    """Do not silently discard duplicate JSON keys."""
    result = {}
    for key, value in pairs:
        if key in result:
            raise RecordingError(f"Duplicate JSON key: {key}")
        result[key] = value
    return result


def reject_constant(value):
    raise RecordingError(f"Invalid JSON number: {value}")


def finite_float(value):
    number = float(value)
    if not math.isfinite(number):
        raise RecordingError(f"JSON number outside finite floating-point range: {value}")
    return number


def read_records(path):
    """Read one JSON object per line, reporting errors with their line number."""
    with path.open("r", encoding="utf-8-sig") as stream:
        for line_number, line in enumerate(stream, 1):
            try:
                record = json.loads(
                    line, object_pairs_hook=unique_object,
                    parse_constant=reject_constant, parse_float=finite_float,
                )
                if not isinstance(record, dict):
                    raise RecordingError("Expected a JSON object")
            except ValueError as exc:
                raise RecordingError(f"Line {line_number}: {exc}") from exc
            yield line_number, record


def require_object(record, key, line_number):
    value = record.get(key)
    if not isinstance(value, dict):
        raise RecordingError(f"Line {line_number}: missing or invalid {key}")
    return value


def require_int(record, key, line_number):
    value = record.get(key)
    # bool is a subclass of int in Python, but not an observation index.
    if type(value) is not int or value < 0:
        raise RecordingError(f"Line {line_number}: invalid {key}")
    return value


def check_sample(sample, tick, frame, line_number):
    """Enforce observation continuity, not game-logic timing."""
    actual_tick = require_int(sample, "tick", line_number)
    actual_frame = require_int(sample, "mameFrame", line_number)
    if actual_tick != tick:
        raise RecordingError(
            f"Line {line_number}: expected tick {tick}, got {actual_tick}"
        )
    if actual_frame != frame:
        raise RecordingError(
            f"Line {line_number}: expected video frame {frame}, got {actual_frame}"
        )


def validate(path, save_records=False):
    """Return a structural summary; optionally retain records for JSON export."""
    records = [] if save_records else None
    start_frame = None
    sample_count = 0
    stop_reason = None

    for line_number, record in read_records(path):
        if records is not None:
            records.append(record)
        kind = record.get("type")
        if stop_reason is not None:
            raise RecordingError(f"Line {line_number}: unexpected record after end")

        if line_number == 1:
            if kind != "start":
                raise RecordingError("Line 1: expected start record")
            if record.get("schema") != "mame-interactive-observation-v1":
                raise RecordingError("Line 1: unsupported recording schema")
            initial = require_object(record, "initial", line_number)
            sample = require_object(initial, "tick0", line_number)
            start_frame = require_int(sample, "mameFrame", line_number)
            check_sample(sample, 0, start_frame, line_number)
            sample_count = 1
        elif kind == "frame":
            sample = require_object(record, "data", line_number)
            check_sample(sample, sample_count, start_frame + sample_count, line_number)
            sample_count += 1
        elif kind == "end":
            declared = require_int(record, "samples", line_number)
            if declared != sample_count:
                raise RecordingError(
                    f"Line {line_number}: end declares {declared} samples, "
                    f"but {sample_count} were observed"
                )
            reason = record.get("reason")
            if not isinstance(reason, str) or not reason.strip():
                raise RecordingError(f"Line {line_number}: missing stop reason")
            stop_reason = reason
        else:
            raise RecordingError(f"Line {line_number}: unexpected record type {kind!r}")

    if stop_reason is None:
        raise RecordingError("Missing end record: recording is incomplete")

    warnings = []
    if stop_reason != "key":
        warnings.append(f"Recording ended with reason {stop_reason!r}; review before use.")
    if sample_count == 1:
        warnings.append("Recording contains only the initial observation.")
    return {
        "samples": sample_count,
        "first_frame": start_frame,
        "last_frame": start_frame + sample_count - 1,
        "reason": stop_reason,
        "warnings": warnings,
    }, records


def export_json(path, records):
    """Write an equivalent JSON array without replacing an existing file."""
    # Exclusive creation also prevents accidental overwrite of the raw recording.
    with path.open("x", encoding="utf-8", newline="\n") as stream:
        json.dump(records, stream, indent=2, ensure_ascii=False, allow_nan=False)
        stream.write("\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("recording", type=Path, nargs="+", help="JSONL recording(s)")
    parser.add_argument("--export-json", type=Path, metavar="OUTPUT",
                        help="write an ordinary JSON array (one input only)")
    args = parser.parse_args()
    if args.export_json and len(args.recording) != 1:
        parser.error("--export-json requires exactly one input recording")

    failed = False
    for path in args.recording:
        try:
            summary, records = validate(path, save_records=args.export_json is not None)
            if args.export_json:
                export_json(args.export_json, records)
            print(f"OK: {path.name} ({summary['samples']} observations, "
                  f"frames {summary['first_frame']}..{summary['last_frame']}, "
                  f"stop: {summary['reason']})")
            for warning in summary["warnings"]:
                print(f"  WARNING: {warning}")
            if args.export_json:
                print(f"  Exported: {args.export_json}")
        except (OSError, UnicodeError, ValueError) as exc:
            print(f"ERROR: {path}: {exc}", file=sys.stderr)
            failed = True
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
