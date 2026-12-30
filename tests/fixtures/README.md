# Regression fixtures

Reserved for curated, versioned regression test data derived from validated
observations. The raw recorder output is a diagnostic format, not yet the
fixture contract.

Keep inputs separate from expected results so that a test cannot accidentally
use the expected answer as an input. Document the source and timing convention
of each fixture, and validate continuity before using a recording.

The fixture schema and the C# test runner have not yet been defined.
