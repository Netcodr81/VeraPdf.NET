# XMP reference fixtures

These static TSV fixtures capture reference behavior for registry mappings,
paths, dates, scalar conversions, packet parsing, lookup, iteration, recovery
and localized text. The .NET tests consume the fixtures directly and do not
require a Java runtime or compiler.

`phase2-xmp-reference.tsv` adds a representative Phase 2 packet/round-trip,
malformed RDF and extension-schema baseline. It is intentionally limited to
native-supported constructs and recorded intentional differences.

`full-port-corpus.tsv` defines the native differential-corpus baseline. It
records category, expected outcome and provenance for generated or static
PDF/XMP/security/structure cases. It is not a claim of reference-corpus
agreement: native-only fixtures currently cover the implemented supported
slice, unknown outcomes and malformed boundaries.
The native security rows now include R=2, R=3 RC4 and R=4 AESV2 known-password
string-decryption fixtures.
