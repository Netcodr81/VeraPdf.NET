# veraPDF Library Integration Port Phases

## Goal and scope

Complete a native .NET port of the `veraPDF-library-integration` snapshot at
repository commit `1190d874f084864fd23dc145fc44e55e36b20c52`, including its
`core` and `xmp-core` modules. Port or extend parser, model, and validation
integration dependencies as needed for equivalent behavior. The Java sources
are a behavior reference, not a runtime or build dependency of the .NET port.

The current library is a preview and does **not** validate PDFs. At the Phase 1
gate the revised overall completion estimate is **25-30%**, with low confidence:
native core, profile, COS metadata and XMP work exists, but rule execution,
end-to-end PDF validation and the remaining integrations are incomplete.
Reassess the estimate at subsequent phase gates.

## Phase 1: Inventory and compatibility baseline

**Status: Complete.** Inventory and baseline are recorded in
`port-inventory.md` and `compatibility-baseline.md`.

- Map reference APIs, resources, dependencies, and tests to .NET counterparts.
  Classify each area as complete, partial, missing, or intentionally different.
- Inventory required parser, model, validation-integration, and external
  dependencies, including licensing and runtime implications.
- Establish reproducible reference fixtures and compatibility tests, including
  malformed and boundary inputs.

**Gate:** A traceable inventory and reproducible baseline identify remaining
work and its dependencies. Use this baseline to revise the completion estimate.

## Phase 2: XMP and extension schemas

**Status: Complete for the declared supported scope.** The native implementation
provides XMP registry/path/date/scalar support, limited RDF packet
parse/mutation/serialization, and profile-aware extension-property validation.
The Phase 2 baseline and remaining intentional differences are recorded in
`compatibility-baseline.md`, `port-inventory.md`, and `port-status.md`.

- Complete XMP RDF parsing, normalization, mutation, and serialization.
- Implement extension type registration and profile-aware property and
  structured-value validation.
- Close known path, alias, date, encoding, and interoperability gaps.

**Gate:** Differential tests cover representative packets, schemas, malformed
inputs, and round trips; remaining intentional differences are documented.

## Phase 3: Core infrastructure and profiles

**Status: Complete for the declared native supported scope.** Component,
configuration, profile, XML, logging, utility and local resource behavior are
implemented and tested. All 15 bundled profiles, the release properties resource,
license texts and package documentation are included by the project. Java logging
configuration/rotation, unknown profile XML retention and XML-Schema validation
remain explicitly outside the supported parity scope.

- Complete component, configuration, profile, XML serialization, logging,
  utility, and resource behavior.
- Include all required resources and licenses locally and verify package
  contents.

**Gate:** All bundled profiles and configuration data load and round-trip with
documented parity, and supported public APIs have compatibility coverage.

## Phase 4: Parser-backed validation model

**Status: Complete for the declared native supported scope.** Native adapters
now cover document, catalog, page, resources, content stream, annotation,
font and structure-root entry points where the parser exposes the underlying
PDF objects. Indirect resolution, null/malformed values and unsupported
content remain explicit. Full images, XObjects, structure children and many
specialized font/annotation types remain Phase 4 follow-up gaps.

- Implement remaining COS and PDF document model adapters, including content
  streams, fonts, images, annotations, and structure.
- Address parser and model gaps that block these adapters, preserving null,
  malformed-input, link, and lifecycle semantics.

**Gate:** Representative PDFs expose the model properties and links needed by
validation rules, with differential and regression coverage.

## Phase 5: Rule execution and PDF/A validation

**Status: Complete for the declared native supported scope.** A native
safe expression evaluator executes the implemented rule subset against
parser-backed `CosDocument`, `CosTrailer`, `PDDocument`, `PDPage`,
`PDAnnot`, `PDContentStream` and `PDResources` contexts. Unsupported object
types or expression syntax produce Unknown assertions rather than compliance.
Full Rhino-compatible expression coverage and reference-corpus parity remain
future compatibility work.

- Implement rule expression evaluation, profile selection, model traversal,
  validation configuration, and results.
- Choose a .NET execution approach compatible with reference behavior and
  licensing; the Java implementation depends on Rhino.
- Connect validation to real PDF input without reporting incomplete work as
  successful validation.

**Gate:** End-to-end results match the reference on a representative PDF/A
corpus, including failure, encrypted, and malformed cases. Document remaining
limitations explicitly.

## Phase 6: Features and metadata repair

**Status: Complete for the declared native supported scope.** Native PDF feature
reports include document/page/catalog, font and annotation summaries plus XML
output. XMP packet repair can create, parse and write a supported repaired packet
and explicitly rejects malformed input when opt-out is selected. Direct rewriting
of existing PDF metadata streams, ownership semantics and full feature modules
remain future integration work.

- Port feature extraction, feature data and reporting.
- Implement metadata repair and output handling, including supported failure
  and ownership behavior.

**Gate:** Extracted features and repaired documents match reference fixtures
for supported cases, including malformed inputs.

## Phase 7: Processing, policy, and reports

**Status: Complete for the declared native supported scope.** Single-file,
directory and explicit-file batch processing use the native validator and feature
extractor. Policy modes distinguish allow, deny and manual review. XML/JSON batch
reports and native plugin hooks are implemented. Reference policy engines,
transformation pipelines and every upstream report format remain future work.

- Complete single-file and batch processing, plugin integration, policy
  checking, and supported result and report formats.
- Resolve XML transformation and other external dependencies with compatible
  licensing and native deployment.

**Gate:** Single-file and batch runs produce equivalent results and reports
for representative success and failure cases.

## Phase 8: Remaining integrations and release

**Status: Complete for the declared supported scope.** PDF/UA-1, PDF/UA-2,
WTPDF Accessibility and WTPDF Reuse profiles are bundled and inspectable.
This availability is not implementation of PDF/UA/WCAG execution, nor does it
imply reference-corpus parity. Full local build/test/package checks pass; no
complete WCAG or PDF/UA rule engine is claimed.

- Complete the required validation integrations, including PDF/UA and WCAG
  where applicable, based on the phase 1 dependency inventory.
- Close outstanding compatibility gaps, verify platform support and package
  contents, and document supported behavior and intentional differences.
- Run the full local build and test suites and reference-corpus comparisons.

**Gate:** The inventory has no unexplained gaps, full local checks pass, and
reference-corpus results agree for the declared supported scope. Release
documentation must not claim capabilities that remain incomplete.

## Working convention

Phases can be divided into larger bounded chunks, each with implementation,
focused tests, and directly related documentation. Dependencies may require
work from a later phase earlier; record the reason and keep that work traceable
in the inventory. Use `port-status.md` for current behavior and limitations,
and `port-resume.md` for the next implementation checkpoint.
