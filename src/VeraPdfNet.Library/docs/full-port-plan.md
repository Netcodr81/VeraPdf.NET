# VeraPDF Library Full-Port Completion Plan

## Objective

Complete the native .NET 10 port of
`veraPDF-library-integration` snapshot `1190d874f084864fd23dc145fc44e55e36b20c52`
for the declared PDF/A, PDF/UA, WTPDF and WCAG supported scope.

“Complete” means:

- the Java runtime and Java source tree are not build or runtime dependencies;
- every implemented public API has native behavior and focused tests;
- reference behavior is differential-tested with static fixtures or a native
  reproducible corpus;
- malformed, encrypted and boundary inputs have explicit behavior;
- no capability remains described as preview-only or successful without coverage;
- package contents, licenses, platforms and documentation pass release gates.

Partial implementations are not counted as complete merely because a profile,
class, fixture or source count exists.

## Completion workstreams

### 1. Freeze compatibility inventory

- Produce a machine-readable inventory of all Java classes, public methods,
  model DSL declarations, profile rules, resources and tests in the pinned snapshot.
- Map each item to C#, package or test coverage.
- Mark every item `complete`, `partial`, `missing`, or `intentionally-different`.
- Remove source-count estimates from completion decisions.

Exit:

- every inventory item has an owner/workstream and a testable exit criterion;
- no remaining item is unexplained or only described by a percentage estimate.

### 2. Complete parser and security behavior

- Close parser limitations that block validation: object streams, xref streams,
  incremental updates, encryption/password cases, malformed xref/trailer/object
  handling and stream decoding.
- Complete fonts, CMaps, embedded font programs, ToUnicode data, images,
  inline images, annotations, content streams, page resources and structure.
- Preserve byte offsets, object keys, absent values, malformed values and
  lifecycle semantics.

Exit:

- parser differential and malformed fixtures cover all validation-blocking
  object and stream categories;
- parser tests pass on the selected corpus and intentionally unsupported cases
  are explicit.

### 3. Complete model-contract adapters

- Complete COS, PD, structure/semantic-analysis, operator and external-model
  adapters for every model type used by bundled profiles.
- Add exact scalar, link, null, key, object-key and context behavior.
- Implement document and page traversal, inherited resources, content, fonts,
  images, annotations and structure links.
- Add model-only tests independent of rule execution.

Exit:

- every model property/link used by the bundled profiles has an adapter;
- no profile traversal silently creates a fake object or converts Unknown to
  false/zero/empty.

### 4. Replace the bounded expression evaluator

- Inventory every expression construct used by PDF/A, PDF/UA, WTPDF and WCAG
  profiles.
- Choose a native, licensing-compatible JavaScript-compatible execution approach
  or implement a formally bounded parser for the complete declared grammar.
- Support variables, regex, ternary, arithmetic, comparisons, functions,
  `null`, missing values and reference error behavior.
- Add an execution budget, deterministic failures and fail-fast/timeout handling.
- Add profile-expression differential fixtures for every construct family.

Exit:

- every bundled profile expression can execute or is explicitly outside the
  release-supported scope;
- unsupported syntax cannot report Passed or compliant;
- expression behavior agrees with captured reference fixtures.

### 5. Complete profile and rule processing

- Implement profile selection for PDF/A flavours and PDF/UA/WTPDF variants.
- Traverse the complete model graph per rule object.
- Implement variables, deferred rules, tags, include/exclude semantics,
  assertion filtering, failed-check limits, pass recording and contexts.
- Implement encrypted, missing-password and malformed-document outcomes.

Exit:

- every supported bundled profile rule has a model path and execution test;
- no rule reports Pass without an executed expression and model context.

### 6. Complete XMP and extension schemas

- Port full supported RDF normalization, aliases, mutation and serialization
  gaps identified in the inventory.
- Complete profile-specific and extension-schema type registration.
- Add representative packets, malformed packets, round trips and prefix/encoding
  interoperability tests.
- Keep unsupported RDF constructs explicit until native support exists.

Exit:

- representative and boundary differential fixtures pass;
- the reader/writer supports the packet forms required by the validation
  corpus and repair modules.

### 7. Complete feature extraction

- Port the 26 reference feature-reporting modules in bounded groups.
- Add model, XML and result types for each supported feature.
- Cover malformed PDFs and unsupported/unknown feature values.
- Add XML output and serialization parity fixtures.

Exit:

- each supported feature module has implementation, focused tests and fixtures;
- unsupported modules are absent from claims until implemented.

### 8. Complete metadata repair

- Implement in-place or stream-owned metadata updates using the parser document
  and catalog APIs.
- Port remaining fixer behavior and ownership/failure semantics.
- Preserve original stream evidence and explicit refusal on unrepairable input.
- Add before/after differential fixtures.

Exit:

- repair cases have success, malformed, ownership and no-change outcomes;
- repaired documents can be reopened and revalidated.

### 9. Complete PDF/UA and WTPDF/WCAG validation

- Complete structure, role-map, language, reading-order, alternate text,
  annotations, accessibility, table and linked-structure model traversal.
- Port or implement the WCAG rule scope identified by the Phase 1 inventory.
- Keep PDF/UA-1, PDF/UA-2 and WTPDF variants separate unless a fixture proves
  shared behavior.

Current native baseline is partial: ordered/cycle-safe structure `/K`
traversal, `/P` ancestry and language inheritance are wired into validation.
Structure-node `/K` content-item facts distinguish integer MCIDs and `/MCR` or
`/OBJR` entries from nested structure elements, including MCR dictionaries with
no `/Type` entry.
Annotation validation resolves singular `/StructParent` through direct or
nested ParentTree number trees, applies role mapping, exposes parent `/Alt`,
checks `/OBJR /Obj` identity and evaluates valid annotation rectangles against
CropBox; bundled PDF/UA-1 annotation rules consume that evidence. Generated
success/failure and boundary PDFs document ISO 32000 structure semantics and
the bundled ISO 14289-1:2014 rules as behavior oracles, not independently
captured veraPDF corpus outcomes. The bundled PDF/UA-1 Form XObject rule checks
MCID-bearing form invocation counts, including nested `/Do` references and
named marked-content properties.

Page content MCIDs are also checked in both directions against the page
`/StructParents` ParentTree array, including nested number-tree nodes, integer
and `/MCR` structure kids and explicit `/Pg` links. This is exposed as a native
`PDPage` fact and exercised through generated test profiles; no additional
official profile rule was introduced. Form XObject MCIDs are also checked in
both directions against the form `/StructParents` ParentTree array and matching
`/MCR /Stm` links. This is exposed as a native `PDXForm` fact and has generated
positive and negative test-profile coverage; no official profile rule was
introduced. Annotation content-array associations remain unsupported.

ParentTree/MCID consistency beyond page and Form XObject content, broader
reading-order and linked-structure semantics, complete profile/WCAG rules,
renderer-derived contrast and independent reference-corpus agreement remain
out of scope until implemented and tested. PDF/UA-1, PDF/UA-2 and WTPDF/WCAG
must not be conflated.

The PDF/UA-2 and WTPDF 1.0 accessibility clause 8.2.4 test 3 is now wired to
the native `roleMapToSameNamespaceTag` fact. It detects explicit namespace
`/RoleMapNS` entries mapping a structure type to a different type in the same
namespace; the bundled rules have regression cases for offending, identity and
unrelated mappings. Broader profile-rule coverage remains outstanding.
The `SEMarkedContent.parentStructureElementObjectKey` fact resolves the
owning indirect structure-element key and leaves direct dictionaries unknown.
The content-item artifact fact now follows nested `/P` ancestry and remains
unknown if the parent chain cycles or cannot be resolved.

The PDF/UA-1 table rules 7.2 tests 41-43 now evaluate table grids with row and
column spans. Generated fixtures cover matching layouts and mismatched row
widths/column heights. PDF/UA-1 table rules 7.5 tests 1-2 and corresponding
PDF/UA-2 and WTPDF 1.0 rules resolve `/Headers` strings against top-level `/ID`
strings on `TH` descendants in the containing table. PDF/UA-2 and WTPDF also
infer row/column associations using `/Scope` and table position; PDF/UA-1 does
not apply that inference. Generated fixtures cover valid, undefined, missing
and malformed references and profile-specific inference. Two attributed
veraPDF-corpus PDF/UA-1 samples agree for clause 7.5 test 1. Complete table
semantics remain unsupported.

The corpus cases are `7.5-t01-pass-a.pdf` and `7.5-t01-fail-a.pdf` from
`veraPDF-corpus` revision `377728596647e40edf16003d68d620773ce96ec5` under
`PDF_UA-1/7.5 Tables` (CC BY 4.0). Their outcomes are evidence only for that
single rule and do not establish broad accessibility parity.

Exit:

- all supported PDF/UA/WTPDF/WCAG profiles execute through the native engine;
- corpus results agree for the declared scope;
- unsupported accessibility rules are not omitted silently.

### 10. Complete processing, policy and reports

- Add policy definitions and plugin lifecycle matching the declared scope.
- Add all supported result/report formats and XML transformations.
- Implement single-file and batch lifecycle, output mapping, timeouts,
  cancellation and partial/batch failure behavior.
- Choose native deployment and licensing for XSLT or replace it with equivalent
  native serializers.

Exit:

- single-file and batch differential fixtures pass;
- output ownership, overwrite and failure behavior are tested;
- package contents include all required resources and transforms.

## Dependency order

1. Freeze and automate inventory.
2. Complete parser and encoding/security behavior.
3. Complete model adapters over parser types.
4. Complete expression execution.
5. Complete profile traversal and rule processing.
6. Complete XMP and repair dependencies.
7. Complete PDF/UA/WCAG model traversal and rules.
8. Complete feature/report/processing integrations.
9. Run corpus and release gates.

Parser and model work are blocking; XMP/repair and feature/report work may
progress in parallel after their required model surfaces exist. Expression
execution may proceed behind a feature flag or isolated test API, but it must
not be called a validator until profile traversal and model contexts are complete.

## Increment convention

Each increment must be bounded to one compatibility family:

- one model type family;
- one expression construct family;
- one profile/object-family rule set;
- one feature module;
- one repair operation;
- one report format or policy behavior.

Each increment requires:

1. a reference fixture or explicit behavior oracle;
2. focused implementation and tests;
3. malformed/boundary coverage;
4. inventory and status updates;
5. a resume checkpoint;
6. no Java runtime or Java source-tree runtime dependency.

Token conservation:

- inspect only the pinned symbol/API/resource set needed for the increment;
- avoid repository-wide source dumps and generated-file dumps;
- use symbol/search first and a file read only for exact implementation context;
- stop after focused verification and update the checkpoint;
- do not mix unrelated cleanup or implementation into the increment.

## Release gates

### Code gate

- full solution build passes on every declared supported platform;
- all test projects pass;
- no known secret/credential or accidental Java dependency is added;
- package and symbol packages build without missing resources.

### Compatibility gate

- differential result agreement is recorded for the declared corpus;
- failure, encrypted, malformed and boundary PDFs have explicit expected results;
- no Unknown assertion is introduced solely to hide a missing implementation;
- remaining intentional differences are documented and excluded from parity claims.

### Coverage gate

- `port-inventory.md` has no unexplained `Missing` or `Partial` item within the
  declared supported scope;
- profile inventory has no unexecuted rule category;
- model inventory has no unimplemented property/link used by executed rules;
- fixture provenance is documented and fixtures contain no Java runtime dependency.

### Package gate

- NuGet packages contain assembly, README, status/inventory/resume documentation,
  GPL/MPL/BSD license texts and third-party notices;
- license and provenance metadata are correct for runtime dependencies;
- package contents are deterministic and reproducible.

### Claim gate

Full-port completion is allowed only when:

- reference-corpus equivalence is demonstrated for the declared supported scope;
- unsupported scope is explicitly named;
- public documentation no longer describes the port as preview/bounded;
- estimated completion is 100% only after all inventory and corpus gates pass.
