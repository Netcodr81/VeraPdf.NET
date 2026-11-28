# veraPDF Repository to C# Library Port Plan

## Goal

Produce a native, embeddable .NET library that applications can call directly.
The result is **not** an application, REST service, GUI or CLI wrapper. The
existing applications and web services remain reference consumers only.

The primary public product is a set of NuGet packages that can validate PDF/A,
PDF/UA, WTPDF and WCAG inputs, return structured results, expose supported
features and metadata repair operations, and preserve native .NET lifecycle,
async and dependency-injection conventions.

Important constraints:
- Be mindful of the tokens used. I want to avoid unnecessary token consumption.
- When possible, use existing open source .NET libraries rather than porting Java code. Only port Java code when there is no suitable alternative.

## Repository inventory

| veraPDF repository | Role | C# port handling |
|---|---|---|
| `veraPDF-library` | Integration library and versioned library assembly | Primary behavior and API reference; do not copy CLI or GUI behavior into the package |
| `veraPDF-parser` | Native PDF parser | Port into `VeraPdf.Parser.Core` |
| `veraPDF-validation` | Validation execution, feature reporting and metadata repair | Port into `VeraPdf.Validation.Core`, `VeraPdf.Features.Core` and `VeraPdf.MetadataRepair.Core` |
| `veraPDF-model` | Validation model DSL | Model declarations become .NET contracts in `VeraPdf.Model.Core`; maintain generated and checked-in output |
| `veraPDF-pdfbox-validation` | PDFBox-backed validation adapters | Use as behavior and adapter reference; do not add a PDFBox or Java runtime dependency |
| `veraPDF-pdfbox` | PDFBox source mirror | Fork/reference source only; prefer native C# implementation or an approved native parser dependency |
| `veraPDF-xmp` | Adobe XMP implementation | Port supported behavior into `VeraPdf.Xmp.Core` |
| `veraPDF-validation-profiles` | Profile and rule source | Bundle reviewed profiles/resources locally and expose immutable profile APIs |
| `veraPDF-wcag-algs` | Structure and contrast heuristics | Port native algorithms as optional accessibility components |
| `veraPDF-corpus` | PDF/A, PDF/UA and ISO corpus | Differential test evidence only; do not ship corpus PDFs in runtime packages |
| `veraPDF-regression-tests` | Regression expectations | Convert selected expectations into native test fixtures |
| `veraPDF-integration-tests` | Cross-module integration tests | Source for .NET integration-test scenarios |
| `veraPDF-arlington-tools` | Arlington model conversion tooling | Optional generator/reference input for model gaps |
| `veraPDF-apps` | GUI/CLI | Reference consumer only |
| `veraPDF-rest` / `verapdf-webapp-*` | HTTP services and web UI | Reference consumers only; never port as runtime dependencies |
| `veraPDF-plugins` | Plugin behavior | Port supported plugin contracts, not Java plugin loading |
| `veraPDF-tools` / `veraPDF-parent-pom` | Development/build tooling | Development reference only |

## Product shape

The library must be usable without Maven, Java, a process boundary or a
reference app. Recommended package boundaries:

| Package | Responsibility |
|---|---|
| `VeraPdf.Model.Core` | Generated model contracts and model metadata |
| `VeraPdf.Parser.Core` | PDF parser, COS objects, streams, pages and security metadata |
| `VeraPdf.Xmp.Core` | XMP parsing, mutation, RDF and profile-aware value types |
| `VeraPdf.Library.Core` | Profiles, components, results, configuration and public composition types |
| `VeraPdf.Validation.Core` | Native rule execution, model traversal and PDF/A/PDF/UA/WTPDF validation |
| `VeraPdf.Features.Core` | Feature extraction and reporting |
| `VeraPdf.MetadataRepair.Core` | Supported metadata repair and stream ownership |
| `VeraPdf.Accessibility.Core` | Structure/reading-order/contrast algorithms |
| `VeraPdf.Cli` | Optional demo host only; not the primary product |

Packages may be merged where dependency size warrants it, but public API
boundaries must remain discoverable and testable.

## Public integration API

The library should be service-oriented but not host-oriented:

```csharp
await using var validator = VeraPdfValidator.Create(options);

ValidationReport report = await validator.ValidateAsync(
    pdfStream,
    ValidationProfile.PdfA_2B,
    cancellationToken);
```

Optional usage forms:

- `Validate(Stream, profile, options)` for synchronous callers;
- `ValidateAsync(Stream, profile, options, CancellationToken)` for apps/services;
- `ValidateFile` as a convenience, with caller-owned stream APIs preferred;
- dependency-injection registration such as `services.AddVeraPdf(options)`;
- profile discovery through a profile provider and embedded/resource providers;
- feature extraction and repair as separate operations, not hidden side effects;
- structured result types for compliance, assertions, locations, failures,
  model objects and termination status.

Every public operation must declare ownership, supported scope and malformed/encrypted
behavior. It must not return `compliant=true` after an unsupported rule or
incomplete model traversal.

## License strategy

- Preserve GPL/MPL notices for derived core and validation code.
- Preserve BSD/XMP notices for XMP-derived code.
- Do not hide the dual-license/composition implications in a package README.
- Add license, notice and provenance files to every package that distributes
  derived resources.
- Review third-party native or .NET dependencies before adding runtime packages.
- Keep test dependencies out of runtime packages.

## Implementation phases

### Phase status summary

| Phase | Status | Remaining work |
|---|---|---|
| 1. Contract and package baseline | Complete for native supported scope | Public NuGet publication and external consumer validation |
| 2. Native parser foundation | Complete for native supported scope | R=5/6 and differential reference-corpus coverage |
| 3. Model and object graph | Partial | Specialized font, image, annotation, structure and external-model adapters |
| 4. Profiles and native expression engine | Partial | Complete JavaScript-compatible grammar, execution budgets and expression differential fixtures |
| 5. Rule execution and model traversal | Partial | Complete profile traversal, all bundled rules and reference-corpus parity |
| 6. XMP, RDF and extension schemas | Partial | Full RDF normalization, remaining serializers and profile-specific type gaps |
| 7. Features | Partial | Remaining 26 reference feature modules and report parity |
| 8. Metadata repair | Complete for native supported scope | Remaining fixer ownership/rollback semantics and before/after differential fixtures |
| 9. PDF/UA, structure and WCAG accessibility | Partial | Complete reading order, linked structure, WCAG rules and reference corpus |
| 10. Batch, policy and reports | Complete for native supported scope | XSLT and complete upstream report/policy formats |
| 11. Reference-corpus validation | Partial | External PDF/A, PDF/UA, malformed, encrypted and ISO 32000 differential corpora |
| 12. Package and application integration | Partial | NuGet signing/publishing, platform matrix and consumer examples |

“Complete for native supported scope” means native behavior and focused tests exist
for the documented bounded scope. It is not a conformance claim and does not
include reference-corpus, upstream module or publication parity.

### Phase 1: Contract and package baseline

**Status: Complete for the native supported scope.** Public contracts, immutable
validation/profile/result models, package projects, pinned snapshot inventory,
license resources and local NuGet generation are implemented.

- Establish public API contracts and semantic versioning.
- Define immutable validation options, profile identifiers and result models.
- Define stream ownership, async cancellation, max size and fail-fast behavior.
- Keep Java and Maven outside build/runtime dependencies.
- Freeze the pinned veraPDF snapshot and reference branch.

Gate:

- a consumer can add one NuGet package and validate a minimal PDF through a
  public API;
- no CLI executable or Java process is required.

### Phase 2: Native parser foundation

**Status: Complete for the native supported scope.** Native PDF header, xref,
xref streams, object streams, incremental revisions, stream decoding,
malformed bounds and R=2–4 Standard security behavior are implemented with
focused tests.

- Complete PDF header, xref, incremental revisions, object streams and streams.
- Complete encryption detection, password handling and supported decryption.
- Complete malformed, boundary, offset and resource-limit behavior.
- Complete pages, catalog, resources, content streams, structures and annotations.

Gate:

- differential parser fixtures cover traditional xref, xref streams, object
  streams, incremental updates, encryption and malformed objects;
- every parser failure has a typed exception or explicit result.

### Phase 3: Model and object graph

**Status: Partial.** Core COS/PD, encryption, simple-font, link/destination,
inline-image, output-intent and structure adapters exist. Specialized and
external model families remain incomplete.

- Complete `VeraPdf.Model.Core` contracts for COS, PD, SE/SA, operators and
  external resources.
- Complete exact scalar, link, null, object-key and inheritance semantics.
- Complete PDF documents, fonts, CMaps, images, forms, annotations and structure.
- Generate model contracts from `.mdl` declarations and verify without Java runtime.

Gate:

- every profile object family used by supported rules has a native adapter;
- missing model evidence remains null/Unknown, never fabricated.

### Phase 4: Profiles and native expression engine

**Status: Partial.** All 15 profiles load and a bounded native expression engine
supports arithmetic, comparisons, ternary, regex, variables, arrays and
short-circuit booleans. Complete JavaScript/Rhino-compatible grammar and
differential fixtures remain.

- Bundle and index PDF/A, PDF/UA, WTPDF and supported WCAG profiles.
- Implement or integrate a licensing-compatible JavaScript-compatible engine.
- Replace the bounded expression parser with complete supported grammar, variables,
  functions, regex, arrays, ternary, null and timeout behavior.
- Implement profile tags, deferred rules, variables and failed-check limits.

Gate:

- all expressions used by declared supported profiles execute or are explicitly
  excluded from the supported scope;
- expression differential fixtures agree with captured reference behavior.

### Phase 5: Rule execution and model traversal

**Status: Partial.** Native PDF validation executes supported parser-backed
contexts and returns Pass/Fail/Unknown assertions. Complete profile traversal,
every bundled rule and reference-corpus parity remain.

- Implement rule traversal for every supported model object.
- Implement profile selection, assertion collection and compliance state.
- Implement Pass/Fail/Unknown semantics and location/context normalization.
- Implement PDF/A, PDF/UA and WTPDF profiles in bounded, measurable families.

Gate:

- corpus cases agree with reference results for declared supported rules;
- unsupported rules are never reported as passing.

### Phase 6: XMP, RDF and extension schemas

**Status: Partial.** Registry, paths, packets, scalar/mutation/serialization,
common extension schemas and bounded structured-value validation are native.
Full RDF normalization and remaining profile-specific gaps remain.

- Complete RDF parsing/normalization/serialization and alias behavior.
- Complete extension schema registration and profile-aware value validation.
- Complete path, date, encoding, locale, array and structured-value behavior.
- Preserve original metadata evidence and repair safety.

Gate:

- representative and malformed packet fixtures pass round trips and
  differential checks.

### Phase 7: Features

**Status: Partial.** Native document, page, catalog, font and annotation feature
data plus XML output are implemented. The remaining reference feature modules
and report parity are not complete.

- Port feature extraction modules in bounded groups.
- Use the native model graph rather than re-reading PDF data independently.
- Provide structured feature types plus XML/JSON/text reporting.
- Cover malformed inputs, missing streams and unsupported feature values.

Gate:

- every supported feature module has implementation, fixture, report test and
  documented limits.

### Phase 8: Metadata repair

**Status: Complete for the native supported scope.** Missing and malformed
XMP packets can be repaired or rejected, rewritten and reopened in the native
PDF rewrite path.

- Implement in-place or stream-owned repair operations.
- Preserve document ownership and original stream evidence.
- Implement supported failure, no-change and rollback behavior.
- Reopen and revalidate repaired documents in tests.

Gate:

- repair fixtures have success, malformed, ownership and no-change outcomes;
- no repair reports success if the document was not changed safely or reopened.

### Phase 9: PDF/UA, structure and WCAG accessibility

**Status: Partial.** Role maps, language, Alt/ActualText, table/list/heading
facts and bounded marked-content traversal are native. Complete reading order,
linked structure, WCAG algorithms and corpus agreement remain.

- Complete role mapping, structure types, reading order, alternate text,
  table, list, heading and annotation semantics.
- Port supported `veraPDF-wcag-algs` structure and contrast algorithms.
- Keep PDF/UA-1, PDF/UA-2 and WCAG/WTPDF profiles separate until fixtures prove
  shared behavior.
- Mark WTPDF/WCAG experimental scope explicitly if upstream does.

Gate:

- the declared accessibility profiles execute native structure and WCAG checks;
- corpus agreement exists for representative success/failure files.

### Phase 10: Batch, policy and reports

**Status: Complete for the native supported scope.** File, explicit-file and
directory processing, policy decisions, plugin hooks and XML/JSON reports are
implemented natively.

- Add batch APIs over streams/files without making the library a GUI or CLI.
- Add policy decisions and plugin contracts.
- Add native XML/JSON/report serializers and optional XSLT support.
- Add async, cancellation, timeouts and resource limits.

Gate:

- single-file and batch APIs are deterministic and stream-safe;
- report output is reproducible and licensed for redistribution.

### Phase 11: Reference-corpus validation

**Status: Partial.** Native generated/malformed/XMP/security/structure fixture
manifest and focused tests exist. External veraPDF corpus and reference-result
differential suites remain.

- Materialize the selected `veraPDF-corpus`, `veraPDF-regression-tests` and
  integration-test subsets locally.
- Generate expected native outcomes from pinned Java/reference releases.
- Run differential suites for PDF/A, PDF/UA, ISO 32000, malformed and encrypted
  categories.
- Do not use Java or Maven at runtime.

Gate:

- declared supported corpus categories agree;
- failures are classified, not silently downgraded;
- remaining differences are documented and excluded from conformance claims.

### Phase 12: Package and application integration

**Status: Partial.** Parser and Library NuGet preview packages build locally
with symbols and license/documentation resources. Signing, publishing, a
cross-platform matrix and clean consumer samples are not complete.

- Publish signed NuGet packages with symbols and XML documentation.
- Provide DI examples and .NET 8/10/standard compatibility decisions.
- Provide ASP.NET, worker and desktop integration samples; these are examples,
  not the core product.
- Test native AOT/trimming/platform behavior only if declared.
- Add migration documentation from Java/proxy/REST usage.

Gate:

- clean sample apps consume only NuGet APIs;
- package license/resources/platform behavior pass verification;
- no Java process or working directory dependency is required.

## Repository dependency order

1. `veraPDF-model`
2. `veraPDF-validation-profiles`
3. `veraPDF-xmp`
4. `veraPDF-parser`
5. `veraPDF-validation`
6. `veraPDF-wcag-algs`
7. `veraPDF-corpus` / integration and regression fixtures
8. `veraPDF-apps` and REST remain validation/reference consumers only

The implementation should not depend on `veraPDF-pdfbox-validation` or
`veraPDF-pdfbox` at runtime. They are behavior references while the native
parser is completed.

## Increment rules

Each implementation increment is one bounded family:

- one model object family;
- one expression family;
- one profile flavor;
- one feature module;
- one repair operation;
- one structure or WCAG algorithm;
- one report format;
- one corpus category.

Every increment includes:

- a pinned behavior oracle or reference fixture;
- focused implementation and tests;
- malformed/boundary tests;
- package/API documentation;
- status/inventory update;
- no Java runtime dependency;
- no broad cleanup or unrelated refactor.

Token conservation is a delivery constraint:

- inspect only the exact symbols, resources and tests needed for the increment;
- prefer symbol search and focused file reads over repository-wide dumps;
- stop after focused verification and resume from a documented checkpoint;
- update one inventory/status entry per increment.
