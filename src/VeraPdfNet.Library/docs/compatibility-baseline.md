# VeraPdf Library Compatibility Baseline

## Reproduce the baseline

From `src\VeraPdfNet.Library`:

```powershell
dotnet test .\tests\VeraPdf.Library.Tests\VeraPdf.Library.Tests.csproj --configuration Release --no-restore
```

Or from the repository root:

```powershell
dotnet test .\src\VeraPdfNet.Library\tests\VeraPdf.Library.Tests\VeraPdf.Library.Tests.csproj --configuration Release --no-restore
```

The baseline is native .NET only: it restores no Java dependencies and does not
run Maven or a Java runtime.

## Baseline scope

The baseline currently verifies:

- the pinned reference snapshot, profile/object families and remaining
  workstreams through `FullPortInventory.ToJson()`;
- explicit owner and exit criteria for each full-port workstream;
- bundled profile discovery and Profile XML reading/writing;
- core components, exception values, logging, mapping and XML behavior;
- COS model adapters and catalog/XMP metadata behavior;
- XMP registry, paths, dates, scalar conversion, packet parsing/writing,
  lookup, mutation, arrays, iteration and recovery;
- extension-schema and predefined XMP property validation represented by the
  current native adapter;
- bounded native rule expressions, including arithmetic, comparisons, ternary,
  regex test/search, string/array methods and short-circuit booleans;
- object-scoped profile variables and native COS object-context traversal;
- deferred-rule ordering, profile tag filtering and fail/display limits;
- malformed and boundary inputs documented by focused tests and static TSV fixtures.
- native R=2, R=3 RC4 and R=4 AESV2 encrypted-string known-password tests,
  plus R=5/6 AESV3 user/owner string and stream tests;
- qpdf 12.4.2 cross-checked parser fixtures cover traditional and streamed
  xrefs, object streams, incremental revisions, R=5/R=6 encryption, malformed
  startxref offsets and mismatched indirect-object headers; see the fixture
  README for reference outcomes and SHA-256 hashes;
- the full-port corpus manifest is valid and native-only; external Java
  differential result provenance is not inferred from these fixtures.

The baseline now includes bounded real-PDF rule execution, feature extraction,
XMP repair, policy and processing/report behavior. It does **not** claim
PDF/A, PDF/UA or WTPDF/WCAG reference-corpus parity. Unsupported rules/model
objects remain Unknown and unsupported PDF/UA/WCAG integrations are not inferred
from profile availability.

## Static fixtures

`tests\reference` contains 18 TSV fixture families. `VeraPdf.Library.Tests.csproj`
copies all fixture files to the test output and each focused test reads them
without Java.

For a compatibility change, add or update:

1. the smallest static TSV fixture row or focused unit case;
2. the native test that consumes it;
3. the declared status/limitation in `port-status.md`;
4. `port-resume.md` only when the checkpoint or next dependency changes.

Keep fixture provenance and expected behavior traceable. Do not infer Java
parity from source similarity when a fixture or test is absent.
