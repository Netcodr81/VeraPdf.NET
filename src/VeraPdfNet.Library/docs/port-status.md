# Integration port status

## Phase 1 gate

Phase 1 inventory and compatibility baseline are complete:

- `port-inventory.md` classifies APIs, resources, dependencies and licensing.
- `compatibility-baseline.md` records the reproducible local test command,
  fixture scope and boundary-input policy.
- Static XMP TSV fixtures and focused .NET tests replace Java-runtime execution
  for the established baseline.
- Remaining work is dependency-ordered in `port-phases.md`.

The revised overall estimate is **25-30% complete**, low confidence. The
increase reflects substantial native profile, core, COS metadata and XMP work;
it does not represent validation capability. The baseline had 825 passing
library tests and no failures at its Phase 1 checkpoint.

## Phase 2 gate

Phase 2 is complete for the native supported scope:

- XMP namespaces, standard aliases, paths, partial dates, fixed-offset
  conversion, scalar values and raw RDF packet parsing are implemented.
- Immutable mutation, localized text, array operations, iteration and a
  restricted RDF/XML writer are implemented.
- PDF/A extension containers, profile-relevant property declarations and
  supported built-in scalar/structured/choice checks are implemented.
- `phase2-xmp-reference.tsv` adds representative packet, round-trip,
  malformed RDF and extension-schema baseline coverage.
- The baseline remains native-only and does not require Java or Maven.

The revised overall estimate is **35-40% complete**, low confidence. This is
not a claim that full upstream XMP or validation parity exists. Unsupported
RDF constructs, complete RDF normalization, remaining predefined type checks
and flavour-dependent answers remain explicitly documented as intentional
limitations or future work.

## Phase 3 gate

Phase 3 is complete for the native supported scope:

- 15 bundled validation profiles are manifest resources and load through
  `BuiltInProfiles`.
- Custom profile read/write round-trips represented fields and leaves streams open.
- Component details, audit duration, logs, release details and XML adapters are
  implemented with focused tests.
- Configuration, logging, file-output mapping, XML serialization and utility
  behavior are represented in the native library.
- The release properties resource and all GPL/MPL/BSD-XMP license texts are
  retained locally and included by package project settings.
- A resource baseline test verifies manifest profile/release resources and local
  license/package documentation entries.

The revised overall estimate is **45-50% complete**, low confidence. This does
not represent PDF validation or rule execution. Java logging configuration,
rotation, profile XML-Schema validation and unknown-element round-trip retention
remain documented limitations.

## Phase 4 gate

Phase 4 is complete for the native supported scope:

- Parser-backed `PDDocument`, `PDPage`, `PDResources`, `PDContentStream`,
  `PDAnnot`, `PDFont`, catalog, metadata and structure-root adapters are available.
- Document, page, resource, annotation and font properties expose parser-backed
  values and links without fabricating missing data.
- Representative PDF fixtures cover media-box orientation, catalog flags,
  pages, resources, content streams, annotations and a Type 1 font.
- Null, malformed and missing data stay null or empty as appropriate; indirect
  resolution follows the supplied `PdfDocumentReader`.
- Native `PDEncryption` exposes `/P`; simple-font adapters expose
  `/FirstChar`, `/LastChar`, `/Widths`, encoding and Differences evidence.
- Native `PDLinkAnnot` exposes `/Dest` and action-destination links; named and
  array destinations provide a bounded `PDDestination` adapter.
- Native content streams expose inline `BI`/`ID`/`EI` images with parameters,
  raw data length and `PDInlineImage` evidence.
- `BMC` and `BDC` operators expose a name-valued `tag` link; non-name or missing
  operands produce no link. Direct `BDC` property dictionaries are parsed as
  COS dictionaries and exposed through `properties`; named properties resolve
  through inherited page resource dictionaries. String-valued `/Lang` entries
  are exposed as `CosLang`; missing names and non-dictionary property resources
  produce no links. BMC/BDC/EMC instances implement their generated operator
  contracts, and string-valued `/ActualText` and `/Alt` entries expose their
  typed COS links. Nested BMC/BDC scopes propagate `/ActualText` and `/Alt`
  entry-presence to `Tj` glyphs and restore the enclosing scope at `EMC`;
  MCID interpretation, other text-show operators and full marked-content
  semantics remain unsupported.
- Catalog and document adapters expose native `OutputIntents` and
  `PDOutputIntent` identity, subtype, identifier and ICC-reference evidence.
- Known model declarations outside specialized adapters use native dictionary/
  scalar property providers; unknown object names remain Unknown, never fabricated.
- Remaining images, XObjects, structure traversal, specialized font and
  annotation types, and content interpretation are not claimed complete.

The revised overall estimate is **55-60% complete**, low confidence. This is
still not end-to-end PDF/A validation or rule execution.

## Phase 5 gate

Phase 5 is complete for the native supported scope:

- `VeraPdfValidator` opens a real PDF stream, reads parser-backed document data,
  evaluates profile rules and returns `ValidationResult` assertions.
- `RuleExpressionEvaluator` supports native boolean/number/string expressions,
  null comparisons, arithmetic, comparisons, ternary expressions and regex
  `.test(...)` calls, plus `contains()` and `length()` for profile-used strings
  and collections, with short-circuit boolean evaluation.
- `CosDocument` and `CosTrailer` adapters expose document header, EOF, indirect
  count, linearization, catalog and encryption facts used by the first native
  validation slice.
- Profile variables are resolved per rule object and COS scalar/array/dictionary/
  stream/indirect contexts are traversed natively for supported object families.
- Deferred rules execute after immediate rules; tag filtering and failed-check/
  displayed-check limits are preserved for the native supported scope.
- Unsupported object types and unsupported expression syntax return Unknown
  assertions. They cannot be counted as Passed or create compliance success.
- Representative pass/failure/unsupported/malformed PDF tests are included.

The revised overall estimate is **65-70% complete**, low confidence. This is
not a claim of PDF/A corpus parity, complete JavaScript/Rhino compatibility,
or validation coverage for the 1200-rule reference profiles.

## Phase 6 gate

Phase 6 is complete for the native supported scope:

- `PdfFeatureReport.Extract` provides native document, page, catalog, font and
  annotation feature data and XML reporting.
- `MetadataRepair.Repair` supports missing/malformed packet fallback, explicit
  strict options and repaired XMP packet output without closing streams.
- Missing metadata creates an empty repaired packet; malformed metadata is
  replaced only in opt-in mode and can instead fail strictly.
- Corrected DC-language repair now preserves and normalizes existing alternate-
  language array items instead of replacing the property with a synthetic item.
- Native PDF rewrite can create or replace the catalog metadata stream and
  reopen the repaired document in focused tests.
- Existing PDF metadata-stream replacement and full reference feature modules
  remain unsupported and are not represented as successful repair.

The revised overall estimate is **70-75% complete**, low confidence. This is
not full 26-module feature parity or in-place PDF metadata rewrite.

## Phase 7 gate

Phase 7 is complete for the native supported scope:

- `VeraPdfProcessor` processes one file, an explicit file set or a directory.
- Processing uses real PDF parsing, the native validator and optional feature
  extraction. Malformed and missing inputs remain explicit errors.
- `ValidationPolicy` provides compliant-only, no-failures and all-recorded policy
  modes with Allow, Deny and ManualReview decisions.
- `IProcessingPlugin` provides bounded post-processing hooks.
- `ProcessingReportWriter` writes XML or JSON batch reports and leaves caller
  streams open.
- XSLT, upstream policy implementations and the full reference report format
  set remain explicit future work.

The revised overall estimate is **80-85% complete**, low confidence. This does
not claim complete batch/report equivalence or reference-corpus policy parity.

## Phase 8 gate

Phase 8 is complete for the explicitly declared release scope:

- PDF/UA-1, PDF/UA-2 and WTPDF profiles are bundled, readable and covered by
  profile-discovery tests.
- Unsupported PDF/UA/WCAG/WTPDF object types return Unknown and cannot be
  treated as compliance success.
- Native structure traversal covers role mapping, language, alternate text,
  actual text, table/list semantics and marked content for the bounded scope.
- Full solution build and test suites pass locally.
- The local Parser and Library NuGet preview packages build and contain their
  native assemblies and declared license/documentation resources.
- Native R=2, R=3 RC4, R=4 AESV2, and R=5/6 AESV3 known-password fixtures pass
  for supported string/stream paths, including AES-256 user/owner
  authentication and incorrect-password outcomes.
- NuGet package project entries retain licenses and Phase 1–8 documentation.
- No complete WCAG, PDF/UA or reference-corpus implementation is claimed.

## Phase 9 accessibility increment

**Status: Partial; exit criteria not met.** This increment extends native
structure and annotation validation paths and adds a bounded WCAG contrast API:

- Structure `/K` rule contexts retain depth-first reading order, deduplicate
  repeated and cyclic structure-element references, and do not misclassify
  `/MCR` dictionaries as structure elements.
- The structure-node content-item fact recognizes integer MCIDs and `/MCR` or
  `/OBJR` children, including `/MCR` dictionaries without `/Type`, while
  excluding nested structure elements.
- `SEMarkedContent.parentStructureElementObjectKey` reports the owning
  structure element's indirect object key; direct dictionaries remain unknown.
- Content-item artifact classification follows nested structure ancestry and
  reports unknown for cyclic or unresolved parent links.
- Parent semantics follow explicit `/P` references (with containing-tree
  fallback); inherited language walks nested structure parents and falls back
  to the catalog `/Lang` value.
- `VeraPdf.Library.Accessibility.WcagContrast` calculates sRGB relative
  luminance and contrast ratios, applies WCAG 2.1 text thresholds (4.5:1 normal,
  3:1 large), and rejects non-finite/out-of-range components.
- Annotation `/StructParent` resolves through direct or nested ParentTree
  number trees. Resolution rejects malformed, unsorted or duplicate number
  entries rather than accepting a first matching key. The native annotation
  adapter exposes parent role-map type, object key and `/Alt`, scans the
  structure tree for `/OBJR /Obj` references, requires one match owned by the
  ParentTree-selected element, and classifies valid annotation rectangles
  against the page CropBox. Duplicate matching `/OBJR` entries anywhere in
  the tree fail the association check. Bundled
  PDF/UA-1 annotation rules consume the matching-OBJR fact; a missing `/F`
  annotation flag uses its PDF default value of zero.
- The bundled PDF/UA-1 Form XObject rule detects MCIDs in direct or named
  property dictionaries and follows `/Do` references through nested form
  resources. Tagged forms invoked more than once fail; forms without MCIDs do
  not fail this rule; unresolved/malformed evidence cannot produce a passing
  result.
- `PDPage` exposes a bidirectional page-content MCID/ParentTree consistency
  fact. It checks `/StructParents` against the ParentTree array, direct integer
  and `/MCR` structure kids, reverse array entries, nested number-tree nodes and
  explicit `/Pg` links. Repeated MCIDs fail the consistency check instead of
  being collapsed into a set. A generated test profile exercises the fact; no
  official profile rule was added.
- `PDXForm` exposes a bidirectional form-content MCID/ParentTree consistency
  fact. It checks the form `/StructParents` array and requires matching
  structure `/MCR /Stm` links. Repeated MCIDs fail this check. Generated
  test-profile cases cover matching and mismatched MCIDs, ParentTree keys and
  absent mappings; no official profile rule was added.
- The PDF/UA-2 and WTPDF 1.0 accessibility rule for clause 8.2.4 test 3 now
  detects explicit namespace `/RoleMapNS` mappings to a different tag in that
  namespace. Built-in profile tests cover illegal remapping, identity mapping
  and a mapping for another tag.
- General standard-type resolution follows the namespace on each structure
  element, including direct `/RoleMapNS` mappings to the standard structure
  namespace and `[tag, namespace-reference]` mappings across namespaces.
  Parent/child traversal preserves each element's namespace context; PDF 1.7
  and PDF 2.0 namespace types resolve to standard roles, and namespace cycles
  are exposed by the circular-mapping fact. Built-in clause 8.2.4 tests cover
  direct, cross-namespace, absent and unresolved mappings, with generated
  traversal-context and cycle tests.
- PDF/UA-2 and WTPDF 1.0 clause 8.2.5.2 tests 1-2 now validate that the
  structure-tree root has exactly one Document child and that it uses the PDF
  2.0 namespace. Child order/multiplicity is preserved; unresolved children
  remain Unknown.
- PDF/UA-2 and WTPDF 1.0 annotation `isArtifact` now checks the ParentTree-
  selected element and its `/P` ancestry, including direct, indirect and
  role-mapped `/Artifact` ancestors. Malformed or cyclic ancestry remains
  Unknown; built-in tests cover both invisible-annotation rules' regular,
  direct-artifact and indirect-artifact outcomes. Built-in clause 8.9.4.2
  tests for both profiles verify matching/mismatching annotation `/Contents`
  and enclosing `/Alt`, plus cases where either entry is absent.
- PDF/UA-2 and WTPDF 1.0 clause 8.9.2.3 test 2 now has built-in profile cases
  for markup annotation `/RC` versus `/Contents`: equal values pass, unequal
  values fail, and a missing value on either side passes.
- PDF/UA-2 and WTPDF 1.0 clause 8.9.2.2 test 2 now covers NoView and
  ToggleNoView flags: a NoView annotation fails unless it is an artifact or
  ToggleNoView is set.
- PDF/UA-2 and WTPDF 1.0 clause 8.9.2.4.8 now has built-in Ink annotation
  regression cases: missing `/Contents` fails and supplied author-intent text
  passes.
- Clause 8.9.2.4.7 now has built-in PDF/UA-2 and WTPDF RubberStamp cases:
  missing both `/Name` and `/Contents` fails; either entry satisfies the rule.
- Screen, 3D and RichMedia annotation rules now have built-in PDF/UA-2 and
  WTPDF pass/fail cases for required `/Contents` descriptions.
- Clause 8.9.2.4.13 now has built-in PDF/UA-2 and WTPDF Widget tests for
  zero-size artifact status and non-zero-size controls.
- Clause 8.9.2.4.9 now has built-in PDF/UA-2 and WTPDF cases that reject a
  Popup annotation associated with the structure tree.
- Clauses 8.9.2.4.14 and 8.9.2.4.16 now have built-in PDF/UA-2 and WTPDF
  coverage for PrinterMark artifact-only and Watermark Annot/artifact rules.
- Clause 8.9.2.4.10 now validates FileAttachment `/FS` and `/AFRelationship`;
  unresolved file specifications and malformed relationship values yield
  Unknown rather than a false failure.
- Clause 8.9.3.3 now validates annotation-page `/Tabs` values against A/W/S
  for PDF/UA-2 and WTPDF, while pages without annotations pass.
- Clauses 8.9.2.4.11 and 8.9.2.4.15 now have PDF/UA-2 and WTPDF built-in
  cases rejecting Sound, Movie and TrapNet annotations.
- Structure grouping classification now resolves `/S` through the element's
  standard type, including classic `/RoleMap` and namespace `/RoleMapNS`
  mappings. Unmapped custom types remain Unknown instead of being treated as
  non-grouping; generated rule cases cover grouping, non-grouping, and
  namespaced mappings.
- PDF/UA-2 and WTPDF 1.0 clause 8.8 destination rules now distinguish an
  explicit structure-element destination from a page destination. GoTo actions
  honor `/SD` over `/D`; unresolved structure targets produce Unknown.
- PDF/UA-2 and WTPDF 1.0 clause 8.2.5.20 test 2 now detects Link annotations
  associated with the same structure element but targeting different indirect
  objects; matching destinations pass and unresolved target evidence is Unknown.
- The bundled PDF/UA-1 clause 7.4.2 test 1 now checks numbered heading sequence
  semantics in depth-first `/K` reading order: the first heading must be H1 and
  deeper transitions cannot skip a level. The H1-H6 filter honors `/RoleMap`;
  malformed, cyclic/repeated or unreachable structure evidence remains Unknown,
  including unresolved structure references surfaced through the model getter.
- PDF/UA-1 clause 7.9 Note rules now expose `/ID` and detect duplicate IDs
  across nested structure elements in reading order. Role-mapped Note tags are
  included; invalid IDs or unreliable structure traversal produce Unknown.
- Built-in PDF/UA-1 clause 7.2 tests 17-20 now cover list-item/list-body parent
  relationships and valid/invalid `L` and `LI` children, including a nested
  list whose roles map to standard structure types. Empty `/K` is treated as an
  empty child sequence, while unresolved or malformed references remain Unknown.
- PDF/UA-1 test 15 and the corresponding PDF/UA-2/WTPDF table test now inspect
  cell intersections; tests cover PDF/UA-1, PDF/UA-2 and both WTPDF profiles.
  Intersection checks preserve the first free starting column, check the full
  span, and flag both cells on overlap. PDF/UA-1 table rules 7.2 tests 41-43
  inspect row/column grids with `RowSpan` and `ColSpan`, including row-width and
  column-height mismatches. PDF/UA-2 and WTPDF 1.0 clause 8.2.5.26 test 2 also
  checks equal column row-span totals across `THead`, `TBody` and `TFoot`
  groups, resetting row-span occupancy at each group boundary. Regressions
  cover valid grouped spans and group-level irregularities that cancel in the
  whole-table totals.
  PDF/UA-1 clause 7.18.4 test 2 checks that a `Form` structure element has a
  Role attribute or exactly one direct widget object reference. PDF/UA-2 and
  WTPDF 1.0 clause 8.10.1 test 2 count direct widget object references and
  reject more than one; unresolved object targets remain Unknown.
  PDF/UA-1 table rules 7.5 tests 1-2 and corresponding PDF/UA-2 and WTPDF 1.0
  rules resolve `/Headers` strings against top-level `/ID` strings on `TH`
  descendants in the containing table. PDF/UA-2/WTPDF infer row/column
  associations using `/Scope` and table position; PDF/UA-1 does not. Generated
  structures exercise valid, undefined, missing, malformed and ambiguous
  duplicate header IDs, plus profile-specific inference. The attributed veraPDF-corpus
  `7.5-t01-pass-a.pdf`/`7.5-t01-fail-a.pdf` cases agree on PDF/UA-1 clause 7.5
  test 1 outcomes.
- Generated tests cover reading order, a cyclic tree, nested and catalog
  language inheritance, known contrast vectors and invalid color inputs, direct
  and nested ParentTree mappings, unmatched/mismatched associations, built-in
  PDF/UA-1 Annot/Widget/Link rule pass/fail behavior, structure-node content
  item classification and owning object keys, CropBox edge cases, explicit namespace role-map
  outcomes in PDF/UA-2 and WTPDF rules, PDF/UA-1 table span/intersection-rule
  outcomes, PDF/UA-2/WTPDF row-group regularity, PDF/UA-1 Form role/widget
  relationships, and PDF/UA-2/WTPDF widget-count boundaries and unresolved
  references, plus ambiguous duplicate header IDs,
  PDF/UA-1 initial/skipped/nested/role-mapped heading sequences,
  PDF/UA-1 missing/duplicate/nested/role-mapped Note IDs,
  Form XObject invocation counts including nested forms and named property-list
  MCIDs, annotation appearance Form links for direct and state-dictionary
  `/N`/`/D`/`/R` entries, repeated appearance references, inherited resource
  resolution, ParentTree/MCID consistency and unresolved appearance evidence,
  page/form-level
  ParentTree/MCID forward and reverse mappings, duplicate MCIDs, malformed,
  unsorted and duplicate annotation ParentTree keys, orphaned `/OBJR` targets
  absent from page `/Annots`, and malformed page-annotation entries yielding
  Unknown.
- Annotation PDF fixtures are generated from small synthetic COS object graphs.
  Their structure and ParentTree/OBJR expectations follow ISO 32000; PDF/UA-1
  rule expectations follow the bundled ISO 14289-1:2014 clause 7.18.1 rule.
  These are explicit local behavior oracles, not independently captured
  upstream-corpus outcomes.
- These two corpus fixtures establish agreement only for PDF/UA-1 clause 7.5
  test 1, not broad reference-corpus agreement or full profile conformance.
  The contrast API only evaluates caller-supplied sRGB colors and does not
  render PDF paint state.
- PDF/UA-2 and both WTPDF 1.0 profiles now evaluate signature graphic
  appearance content from inherited `/FT /Sig` widget fields. The scanner
  recognizes text-showing, inline/XObject image, painted-path and shading
  operators across nested Forms, associates `/MCR /Stm` and `/MCID` entries
  with their structure element, and reads inherited `/Alt`. Non-signature
  widgets pass without a signature-graphic assertion; unresolved appearance
  or association evidence yields Unknown. Tests cover missing `/Alt`, nested
  Forms, text, line art and unresolved appearances.

  The current rough estimate is **about 57% of Phase 9 remaining**, with low
  confidence, based on the uncompleted profile-wide rule coverage and broad
  independent corpus gate.

Remaining Phase 9 work: broader ParentTree/MCID consistency; wider table
semantics; broader linked-structure and reading-order
semantics; complete PDF/UA-1/PDF/UA-2/WTPDF/WCAG rule support; rendered
contrast evidence; and broad independent reference-corpus fixtures across the
declared rule scope. PDF/UA-1, PDF/UA-2 and WTPDF/WCAG scopes remain separate;
unsupported evidence does not produce a compliance pass.

The revised overall estimate is **85-90% complete**, low confidence. The
remaining 10-15% is the complete reference rule/model traversal, WCAG/PDF/UA
semantics, full XMP/RDF, in-place metadata repair, reference report transforms
and differential reference-corpus parity.

## Full-port execution checkpoint

Workstream 1 has started with a runtime compatibility inventory:

- `FullPortInventory.Build()` enumerates all 15 bundled profiles, every rule
  object family and rule/variable counts.
- `FullPortInventory.ToJson()` exports the manifest as machine-readable JSON.
- The inventory test verifies profile/rule totals and complete, partial and
  missing object classifications without inferring implementation parity.

Next bounded increment: parser xref/object-stream and encryption boundary
inventory, before model-adapter expansion.

## veraPDF repository integration plan

The upstream repository inventory and dependency-ordered, library-first C# port
plan are recorded in `veraPDF-repository-port-plan.md`. Applications, REST
services and GUIs are consumers/reference integrations, not runtime dependencies
of the .NET library.

Workstream 2 bounded increment completed:

- xref-stream field widths and `/Index` values reject negative/oversized fields;
- object-stream `/N`, `/First`, header offsets and object offsets are bounded;
- compressed indirect objects resolve through native object streams.
- Parser suite passes 35 tests, including the new xref/object-stream cases.

Expression increment completed:

- native expression support now covers string `split`, array `filter`, `slice`,
  `findIndex` and `toString`, array `.length`, and arrow-lambda predicates;
- the evaluator uses bounded native parsing and remains deterministic;
- a real `PDPage`/`Tabs` profile fixture verifies split, filter, findIndex,
  slice and tostring behavior.

Semantic structure increment completed:

- native `PDStructElem`/`PDStructTreeRoot` traversal exposes type, role-mapped
  standard type, language, Alt/ActualText, parent and child structure links;
- `PDStructElem`, semantic SE variants and table/list base facts share one
  explicit native adapter without HTML/XML tag conversion;
- validator traversal now executes `PDStructElem` rules across root and child
  structure elements;
- compound OR and structure fixture tests pass.

Semantic table/list increment completed:

- `PDStructElem` and structure roots now support native child traversal and
  subtype-filtered rule contexts.
- Document, section, table, list and table-cell structure facts include
  standard type, Alt/ActualText/Lang, list numbering, table Scope/ID/Headers
  foundations and heading/list nesting facts.
- Remaining visual/table/marked-content and full semantic analysis behavior is
  classified as partial, not complete.

Rule-object coverage checkpoint completed:

- machine-readable inventory now reports executable object contexts and missing
  profile object families;
- current executable contexts include COS document/trailer, PD document/page,
  resources/content/annotations and structure roots/elements;
- remaining object families are measured rather than hidden behind a broad
  Unknown fallback.

Catalog metadata context increment completed:

- `MainXMPPackage` and `XMPPackage` profile rules now receive catalog metadata
  package contexts when catalog metadata exists;
- serialization status is exposed explicitly and tested against a native PDF;
- PDF/A and PDF/UA identification objects remain separate follow-up contexts.

Identification context increment completed:

- PDF/A and PDF/UA identification objects now resolve native catalog-XMP
  `part`, conformance/revision and prefix properties.
- Missing values remain null; namespace presence and values are not
  fabricated.
- Representative PDF/A-2 B and PDF/UA-2 2024 fixtures pass.

Marked-content increment completed:

- `SEMarkedContent` contexts now include structure elements with integer or
  dictionary/K content evidence;
- tagged state, parent tags, language inheritance and Artifact classification
  are preserved rather than inferred from visual content;
- BMC/BDC/EMC operators are parsed and adapted; nested `/ActualText` and `/Alt`
  presence propagates to `Tj`, `TJ`, `'` and `"` glyphs and restores at `EMC`;
- `TJ` preserves its heterogeneous string/spacing array in `specialStrings`;
- content-string operands use native PDFDocEncoding and supported BOM decoding;
- `Tj` implements its generated interface and exposes `showString` as a COS
  string, retaining literal/hex syntax metadata;
- complete marked-content semantics remain unsupported.

CMap/glyph increment completed:

- CMap parser retains code spaces, CID and Unicode mappings/ranges.
- Native glyph adapter preserves widths, presence, decoded Unicode, PUA and
  ActualText/Alt/real-content evidence as nullable values.
- Missing mappings remain unknown rather than zero or invented text.

Differential corpus baseline completed:

- `full-port-corpus.tsv` defines PDF/A, PDF/UA, XMP, security and structure
  cases with expected valid/passed/failed/unknown outcomes;
- the test suite verifies manifest shape, categories and unique IDs;
- native generated fixtures are used; no Java runtime or Java-source corpus is
  required for this baseline.

Corpus evaluator checkpoint completed:

- `CorpusEvaluator` maps processing errors, compliant results, failed assertions
  and Unknown assertions to deterministic corpus outcomes;
- aggregate runner reports passed, failed and unknown case counts;
- corpus manifest and evaluator tests pass without external Java/C# reference
  runtime dependencies.

Expression grammar checkpoint completed:

- `Math.abs`, string `indexOf`/`search`, regex `test`/`search`, array
  `split/filter/slice/findIndex/toString`, and arrow-lambda predicates execute
  natively;
- unsupported constructs remain Unknown and cannot report compliance;
- remaining full-JavaScript functions and transformations are outside the
  release-supported expression scope.

Security checkpoint completed:

- parser reader exposes explicit `IsEncrypted` and `EncryptionError` state;
- standard, null, unresolved and absent Encrypt entries have native fixtures;
- `CosTrailer.isEncrypted` uses reader state and library rules can fail
  encrypted documents explicitly;
- password, RC4 and AES stream decryption remain unimplemented and must not be
  reported as successful validation.

Font and XObject increment completed:

- `PDFont` and `PDType1Font` expose native type, subtype, encoding, width,
  standard-font and embedded-font evidence.
- `PDXObject`, `PDXImage` and `PDXForm` expose subtype, BPC, mask, interpolate,
  Alternates, OPI/SMask and form Ref evidence.
- Image/Form XObject streams are resolved from resource dictionaries.
- Full glyph, CMap, JPX, masking and semantic-parent behavior remain partial.

Content operator increment completed:

- decoded content streams expose an immutable operator list;
- BMC, BDC, EMC, BT, ET, Tf, Tj and graphics operators are native parser output;
- `PDContentStream.operators` exposes model-compatible operator objects;
- text show, font name, size and marked-content tag fields are preserved;
- glyph mapping, CMap correctness and image decoding remain separate work.

## Full-port completion plan

The dependency-ordered workstreams and release gates are recorded in
`full-port-plan.md`. It defines a native-only completion path covering parser
and model completeness, expression execution, profiles, XMP, features, repair,
PDF/UA/WCAG, processing/reports and differential corpus parity.

The source reference is the veraPDF library integration snapshot at repository
commit `1190d874f084864fd23dc145fc44e55e36b20c52`. That snapshot
contains 299 Java files in `core` and 52 in `xmp-core`. Its core resource tree
contains 15 profile XML files, other XML files, schemas, properties and
stylesheets. This is a preliminary count, not a complete API mapping.
The semantic-version utility parses three-part versions and compares major,
minor and patch values; prerelease and build metadata are ignored.
The core exception hierarchy includes the base, encrypted-PDF, profile,
validation, model-parsing and feature-parsing exceptions; each preserves
messages and inner exceptions.
Generic read-only directories and map-backed registries support lookup,
registration, update and removal operations.
The component audit-duration value supports endpoint validation, elapsed-time
formatting and aggregation of overlapping durations; XML adapters are not yet
ported.
Component details are represented as immutable values with the reference
defaults and equality behavior. `ComponentDetailsXmlAdapter` maps its XML
attributes and child elements without making the model mutable.
`AuditDurationXmlAdapter` maps the start/finish attributes and formatted
duration text without making the duration model mutable.
Component log entries and immutable log-summary snapshots are represented.
`LogsSummary.GetSummary` reads the process log file, groups identical log
messages, and preserves multiline content. `LogXmlAdapter` and
`LogsSummaryXmlAdapter` map the Java XML element, attribute and text structure
without making the model classes mutable.
Component factories expose reference default values, validated details, veraPDF
provider metadata and wall-clock audit timers.
The component contract maps Java's closeable lifecycle to `IDisposable` and
exposes immutable details.
`ValidationProgress` tracks check, failure, and processed-object counts and can
write the reference progress display to standard error.
`FileUtils` extracts and matches filename extensions and replaces or adds an
extension without mistaking dotted directory names for file extensions.
`LogsFilter` accepts source-class names using the reference's case-sensitive
`org.verapdf` prefix check.
`ConsoleLogsFilter` accepts those sources at any level and other sources only
above the Java `FINE` threshold (numeric value 500).
`LogsFormatter` formats source class, method, current process ID, level, and
message using platform line endings.
`LogsFileHandler` creates/reuses one temporary `.log` path per process, can
create or truncate that file, and attempts cleanup at process exit. Java global
logging configuration, rotation, and configurable patterns are not ported.
`IFileOutputMapper` defines prefix/suffix metadata and mapping from an input
`FileInfo` to a non-guaranteed output `FileInfo`; concrete mapping strategies
remain to be ported. `AbstractFileOutputMapper` provides the `veraPDF_`
default prefix and Java-compatible suffix placement before or after a filename
extension. `RelativeDirectoryMapper` keeps output beside the source by default
or creates a configured relative directory. `SingleOutputDirMapper` maps
outputs to one configured directory without creating it. `RelativeRootMapper`
resolves the configured source root relative to each input file's parent and
creates the resulting destination directory, matching the Java implementation.
`VersioningMapper` wraps another mapper and selects the next numeric `_(n)`
filename when the mapped output already exists. `FileOutputMappers` provides
sibling, relative-subfolder, relative-destination and single-output-directory
factories, including the versioned variants available upstream.
Release details now support immutable metadata, equality, a synchronized
registry, and parsing basic key/value properties from streams or embedded
resources. The local library resource identifies the .NET assembly and version;
its timestamp is initialized when the resource is loaded. Missing embedded
resources return the default details. Java
properties escaping/continuations and exact Java date display are not
implemented; invalid properties or dates raise format errors. XML attributes
support round-trip serialization through `XmlSerializer`.
`XmlSerialiser` supports typed string/stream deserialization and string/stream
serialization with formatting and XML-declaration controls. It prohibits DTDs;
file and text-reader/writer overloads are also available and leave caller-owned
streams open. Basic homogeneous collection serialization uses a custom wrapper
element and preserves item order; polymorphic collection handling is not yet
fully automatic: derived item types must be supplied as known types when reading.
Collection APIs also support file and text-reader/writer overloads.
`Schema` generates an XSD for a single namespace, while `SchemaDocuments`
returns separate XSD documents for each namespace in multi-namespace mappings.
`SchemaDocuments`, which returns one XSD per namespace.

The additional veraPDF validation integration modules contain
312 validation-model, 26 feature-reporting, 10 metadata-fixer and 102
WCAG-validation Java files. These are potential prerequisites; their own
external dependencies and implementation scope still need an inventory. The
existing .NET model provides contracts, while the parser has documented
limitations in its README.
The validation-model's `RenderingMode` maps PDF text rendering modes 0 through
7, including fill/stroke classification and null results for out-of-range
numeric values.
`CosNumberModelAdapter` maps parser integer and real values to the generated COS
number model contracts, preserving type identity, real projections and
truncating integer projections. Other COS types remain to be adapted.
`CosNameModelAdapter` maps the parser's already-decoded name bytes to the COS
name contract. It preserves the Latin-1 internal representation returned by
Java `GFCosName`; the separate `COSName.getUnicodeValue` conversion is not used
by that adapter.
`CosBoolModelAdapter` maps parser booleans to the COS boolean contract and
canonicalizes true and false values to shared instances, as `GFCosBool` does.
`CosNullModelAdapter` represents explicit PDF null separately from a missing
value and exposes one canonical model instance, as `GFCosNull` does.
`CosStringModelAdapter` maps PDF string bytes and literal/hex source metadata.
Its value projection uses UTF-8 for Java's default byte-to-string behavior on
standard runtimes; PUA checks use PDFDocEncoding or the recognized UTF-16BE/UTF-8
BOM decoding used by the Java COS string implementation.
`CosIndirectModelAdapter` maps indirect-object IDs and exposes supported direct
values through the `directObject` link. References inside arrays, dictionaries,
and streams resolve when a `PdfDocumentReader` is supplied; without one they
fail explicitly. Unavailable spacing metadata is null, and unsupported
direct-value types are rejected.
`CosArrayModelAdapter` exposes array size and a read-only `elements` link for
supported COS objects, including nested arrays; unported object types fail
explicitly.
`CosDictionaryModelAdapter` exposes size, the joined key string, and read-only
key/value links for supported values. References require a `PdfDocumentReader`;
its `metadata` link exposes qualifying catalog and non-catalog XML metadata
streams and identifies catalog metadata. The metadata object's XMP package link
decodes and parses XML streams, exposes serialization status, packet-header
attributes, and raw property objects.
Extension-schema containers expose their namespace prefix and Bag validity.
Extension-schema definitions expose declared-field validation and field prefixes.
Extension-schema property definitions expose allowed-child validation,
category, simple-text checks and source prefixes. A present value type remains
unknown because PDF/A flavour context is unavailable, except common built-in
scalar and structured types and nested `bag`, `alt`, or `seq` wrappers around
them. Profile-defined types are recognized only when the current schema has a
namespace and property array. Common choice declarations use the Java
type-name normalization.
Extension-schema value type definitions expose allowed-child checks,
scalar/sequence validation and prefixes; their field definitions expose the
same value-type recognition, allowed-child checks, text validation and prefixes.
XMP properties declared in the current packet expose their
declared extension type name independently of whether that type has a validator.
Properties declared with the built-in `Text` type can also be checked for
simple values. Built-in extension choice types are normalized before value
validation. Predefined
membership and declared types are recognized for core XMP, Dublin Core, XMP
Rights, XMP Media Management, XMP Basic Job, XMP Paged Text, PDF/A identification,
Adobe PDF, Photoshop, TIFF, EXIF and EXIF Auxiliary properties. XMP Paged Text `Fonts`,
`Colorants` and `PlateNames` are PDF/A-2/3-only; the common `MaxPageSize` and
`NPages` properties are recognized for both profiles. EXIF Auxiliary `Lens`
and `SerialNumber` are PDF/A-2/3-only. Photoshop `SupplementalCategories` is
recognized in both profiles, but its profile-dependent type remains unknown.
Text or a bag of text remains unknown for validation; shapes invalid under
both types are rejected.
EXIF `GPSMeasureMode` is predefined in both profiles, but its declared type
differs between them and remains unknown without flavour context. Values `2`
and `3` validate in both profiles; other simple values remain unknown. EXIF
`ColorSpace` and `LightSource` validate choices common to both profiles;
other well-formed integers remain unknown.
EXIF `ExifVersion` and `FlashpixVersion` common choices pass; other simple
values remain unknown. PDF/A identification `conformance` accepts common
`A` and `B` choices and preserves unknown for other simple values. All
41 Camera Raw properties in the reference schema are recognized and are
PDF/A-2/3-only: `AutoBrightness`,
`AutoContrast`, `AutoExposure`, `AutoShadows`, `BlueHue`, `BlueSaturation`,
`Brightness`, `CameraProfile`, `ChromaticAberrationB`, `ChromaticAberrationR`,
`ColorNoiseReduction`, `Contrast`, `CropTop`, `CropLeft`, `CropBottom`,
`CropRight`, `CropAngle`, `CropWidth`, `CropHeight`, `CropUnits`, `Exposure`,
`GreenHue`, `GreenSaturation`, `HasCrop`, `HasSettings` and
`LuminanceSmoothing`, `RawFileName`, `RedHue`, `RedSaturation`, `Saturation`,
`Shadows`, `ShadowTint`, `Sharpness`, `Temperature`, `Tint`, `ToneCurveName`,
`Version`, `VignetteAmount`, `VignetteMidpoint`, `WhiteBalance` and `ToneCurve`.
`WhiteBalance` validates known choices; `ToneCurve` validates its ordered
sequence of point strings. Values valid only without restricted-choice checks
remain unknown. All 57 Dynamic Media properties in the
reference schema are recognized and PDF/A-2/3-only:
audio, video and production metadata properties are recognized as PDF/A-2/3-only:
`artist`, `album`, `trackNumber`, `genre`, `copyright`, `releaseDate`,
`composer`, `engineer`, `videoFrameRate`, `videoFrameSize`,
`videoPixelAspectRatio`, `videoAlphaUnityIsTransparent`,
`videoAlphaPremultipleColor`, `videoCompressor`, `audioSampleRate`, and
`audioCompressor`, `speakerPlacement`, `fileDataRate`, `tapeName`,
`altTapeName`, `startTimecode`, `altTimecode`, `duration`, `scene`, `shotName`,
`shotDate`, `shotLocation`, `logComment`, `markers`, `contributedMedia`,
`absPeakAudioFilePath`, `relativePeakAudioFilePath`, `videoModDate`,
`audioModDate`, `metadataModDate`, `tempo`, `instrument`, `introTime`,
`outCue`, `relativeTimestamp`, `loop`, `numberOfBeats`, `timeScaleParams`,
`resampleParams`, `beatSpliceParams`, `projectRef`, `videoPixelDepth`,
`videoColorSpace`, `videoAlphaMode`, `videoFieldOrder`, `pullDown`,
`audioSampleType`, `audioChannelType`, `key`, `stretchMode`, `timeSignature`,
and `scaleType`. `videoPixelDepth`, `videoColorSpace`, `videoAlphaMode`,
`videoFieldOrder`, `pullDown`, `audioSampleType`, `audioChannelType`, `key`,
`stretchMode`, `timeSignature`, and `scaleType` check known choices, retaining
unknown for unlisted simple values. Other names in the
namespace are reported as not predefined.
Predefined Boolean, Integer, Real, MIME type, and Date values are checked using
Java-compatible lexical/parsing rules. Predefined `Text` properties are checked
for literal/URI node kind, as do predefined `ProperName`, `AgentName`, `Rational`,
and `RenditionClass` values. Predefined `lang alt` properties are checked for an
alternate array with language-tagged items (empty alternate arrays are
accepted). Extension properties declared with supported built-in scalar types
use the same checks. Predefined URI/URL values require simple nodes, matching
Java's current validators without parsing the URI/URL text. Extension XPath
properties require a simple node whose expression compiles. Other predefined
array properties validate their RDF array form and recursively validate children
when the child type has a ported built-in scalar validator; unknown child types
remain unknown. TIFF `YCbCrSubSampling` and EXIF `ComponentsConfiguration`
validate their ordered integer sequences; known closed-choice values pass,
structurally valid but unlisted values remain unknown because the Java
closed-choice mode is unavailable, and malformed sequences fail. The predefined
TIFF `Compression`, `PhotometricInterpretation`, `Orientation`,
`PlanarConfiguration`, `ResolutionUnit`, and `YCbCrPositioning` integer
properties likewise validate known choices and preserve unknown for other
well-formed integers. EXIF `ExposureProgram`, `MeteringMode`,
`FocalPlaneResolutionUnit`, `SensingMethod`, `FileSource`, `SceneType`,
`CustomRendered`, `ExposureMode`, `WhiteBalance`, `SceneCaptureType`,
`GainControl`, `Contrast`, `Saturation`, `Sharpness`, `SubjectDistanceRange`,
`GPSAltitudeRef`, and `GPSDifferential` validate their integer choices, preserving
unknown for other well-formed integers. EXIF GPS status, speed, track, image
direction, destination bearing, and destination distance reference text choices
likewise preserve unknown for unlisted simple values. The predefined
`dimensions` structure checks the `w`, `h`, and
`unit` fields using their Java-declared types and rejects unknown fields or
namespaces. Other predefined value-type checks and unsupported namespaces
remain explicit limitations. Main-package membership checks use the catalog's
XMP extension declarations when a reader provides catalog context; an absent
catalog packet yields false, while unavailable or invalid context remains
unknown. Catalog XML metadata is exposed and identified separately from page
metadata. The predefined `job`
structure validates its `name`, `id`, and `url` fields in the Job namespace.
The predefined `font` structure checks its declared scalar fields and nested
`childFontFiles` sequence in the Font namespace. The predefined
`resourceevent` structure checks its `action`, `instanceID`, `parameters`,
`softwareAgent`, and `when` fields in the ResourceEvent namespace. The
predefined `version` structure checks its fields and recursively validates the
nested `event` as a ResourceEvent. The predefined `resourceref` structure checks
its URI, text, URL-like, agent-name, and rendition-class fields in the
ResourceRef namespace. Predefined thumbnails validate the RDF alternate-array
shape and profile-independent fields; non-`JPEG` `format` results remain unknown
because the Java validator's result depends on the closed-choice setting.
Composite `format` values are rejected.
The predefined Dynamic Media `time` structure validates its `value` integer and
`scale` rational fields. The predefined Dynamic Media `media` structure checks
its URI, text, time, Boolean, and web-statement fields. The predefined
`beatsplicestretch` structure checks its Boolean, Real, and nested Time fields.
The predefined `timescalestretch` structure checks its Real fields and
preserves unknown results for profile-dependent `quality` values.
The predefined `resamplestretch` structure checks its structure and known
`quality` choices, preserving unknown results for other simple-text choices.
The predefined Dynamic Media `marker` structure validates its `ANY`, text,
and URI fields and preserves unknown results for profile-dependent `type`
values.
The predefined Dynamic Media `projectlink` structure validates its URI `path`
and preserves unknown results for profile-dependent `type` values.
The predefined Dynamic Media `timecode` structure validates its
profile-independent structure shape and preserves unknown results for
profile-dependent time-value patterns and format choices. Its digit patterns,
like the Java reference, accept only ASCII digits.
The predefined XMP Graphics `colorant` structure validates scalar types and
preserves unknown results when restricted-field choices or ranges may vary by
profile.
The `locale` value type validates simple text recursively in its declared
arrays, including `dc:language`.
The EXIF `gpscoordinate` type accepts values valid under both PDF/A profile
patterns and preserves unknown results when only one profile pattern matches;
both patterns require ASCII digits.
Extension properties declared in the current package now report as defined
independently of whether their value type is supported.
The EXIF `flash` structure validates its common Boolean fields and preserves
unknown results for profile-dependent `Return` and `Mode` choices.
The EXIF `cfapattern` structure validates integer `Columns` and `Rows` fields
and recursively validates `Values` as a sequence of integers.
The EXIF `oecf/sfr` structure validates integer dimensions and recursively
validates its `Names` and `Values` sequences.
The EXIF `devicesettings` structure validates integer dimensions and
recursively validates `Settings` as a sequence of text.
Decode or XML parse failures produce an invalid package.
`CosStreamModelAdapter` exposes dictionary links, a direct numeric `/Length`,
stored raw-byte length, and ordered `CosFilter` links for name/array `/Filter`
values. Filter decode parameters classify as `Default`, `Custom`, or the
`Crypt` filter's `/Name` value; references resolve when a reader is supplied.
Malformed filter forms fail explicitly. Parsed streams retain keyword-spacing
evidence; programmatically constructed streams report unknown spacing.
External-file `F` and `FDecodeParms` fields use the reference COS string
projection, while `FFilter` names are joined in declaration order; indirect
values resolve when a reader is supplied.

The library currently embeds and reads the 15 profile XML files, can write
the represented profile fields, filter by tags, and represent assertion and
validation result data. Result construction requires an explicit compliance
value instead of inferring success from a potentially incomplete list;
stripping passed assertions retains failed-check aggregates. Validator
configuration defaults are represented as data but are not yet applied to a
validator. XMP's namespace and standard-alias registry, path expansion and path
construction, partial-date parsing and rendering, Boolean, integer, long,
date and Base64 scalar conversions, and double parsing are available. An unnormalized XMP packet
reader supports a limited RDF subset and rejects unsupported forms explicitly;
it includes attribute structures, typed resources and qualified values, with
non-language qualifiers exposed separately from `xml:lang`; the legacy Dublin
Core namespace is mapped to its current URI. RDF node identities are validated
for mutual exclusion, and `rdf:ID` and `rdf:nodeID` on descriptions and nested
resources are ignored rather than retained. Read-only path lookup supports
fields, qualifiers, array selectors and alias targets on the raw tree, without
creating missing targets. Array items can be counted and accessed by index.
Immutable array-item replacement and insertion operate on existing arrays,
accept one-based indexes, and create literal items. Replacement discards the
old item's structure and qualifiers; insertion supports appending with -1.
These operations do not repair alt-text arrays and reject null values.
Immutable literal append supports existing Bag, Seq and Alt arrays and creates
a top-level array or a field of an existing structure when an explicit kind is
provided. Duplicate values are retained. Unlike the reference, an explicitly
specified kind must match an existing array, missing intermediate nodes are
not created, and null values are rejected. Alt-text arrays are not repaired.
Array-item replacement, insertion and append also support empty structure,
Bag, Seq and Alt items, which can subsequently be populated via paths. Composite
items are not valid alt-text items, and the operations do not repair alt arrays.
URI-valued array items can likewise be replaced, inserted and appended, with
the same creation and index rules. Replacement discards the old item and its
qualifiers; URI syntax is not validated and alt-text is not repaired.
Simple Bag and Seq items can be catenated with the reference's separator and
quoting behavior, including its embedded-quote quirk. Edit strings can be
separated into distinct values using the reference's quote, separator and comma
rules. An immutable append operation updates existing Bags and Seqs or creates
an array at the top level or as a field of an existing structure. It preserves
existing array items and does not create missing intermediate nodes. An explicit
form must match an existing array, rather than reproducing the reference's
inverted form check. General metadata mutation is not yet implemented.
Structure fields and qualifiers can be accessed by namespace and name.
An empty packet can be created without parsing XML, and immutable composite
creation supports structures and Bag, Seq and Alt arrays at top level or as
fields of existing structures. Existing composites of the same kind are
preserved instead of being cleared by the reference setter; different kinds
and missing intermediate nodes are rejected. Composite qualifiers and array
items cannot be created by this operation.
Immutable string-property updates support existing simple nodes and creation
of top-level properties, fields of existing structures, and qualifiers. ASCII
controls are replaced with spaces and language qualifiers are normalized.
Unlike the reference setter, missing intermediate nodes and array items are
not created, null values and composite targets are rejected, and alt-text
arrays are not normalized or synchronized.
Immutable URI-property updates share these path rules, convert existing
literal nodes to URI nodes, retain qualifiers, and reject language qualifier
targets. They do not validate URI syntax, and string updates retain URI kinds.
Named RDF/XML qualifiers remain subject to the writer's restrictions.
Typed immutable Boolean, integer, long, date and Base64 updates reuse the
string-property path rules and scalar formatting. Empty dates serialize to an
empty string, which the date getter rejects; null date and byte-array inputs
are rejected. Typed double updates use invariant shortest-round-trip digits
with Java-style decimal and exponent notation, but rare values may differ from
Java's `Double.toString`.
Immutable property removal supports expanded paths, array items, qualifiers and
aliases without pruning empty parent properties; unlike upstream it reports
invalid paths. Removing qualifiers does not normalize or repair alt-text arrays.
Qualifier lookup uses namespace URIs even where the Java parser retains an
attribute's source prefix and may fail to resolve a differently registered prefix.
Typed property getters support strings, booleans, integers, longs, doubles,
dates and Base64 values.
Read-only packet, schema and property iteration supports children-only, leaf-only,
leaf-name and qualifier-omission options. Property-, packet- and schema-scoped
cursors can skip the current subtree or the remaining siblings at the same
level. This follows the documented skip semantics, not the reference's unused
subtree-skip flag.
Iterator display paths follow Java's conventions and are not always usable for lookup.
Localized text selection supports language fallback
and applies the reference's default-item adjustments without mutating the raw
tree. Immutable localized-text updates support exact and generic matching,
x-default synchronization, creation of missing top-level arrays or fields of
existing structures, and moving x-default first. All items are validated;
null values and missing intermediate nodes are rejected, and ASCII control
characters in new values are replaced with spaces. An empty or fully
language-qualified alternative array is treated as alt-text because the raw
model does not retain the reference's alt-text flag. An opt-in discovery reader searches nested XML,
supports requiring an XMP wrapper, and preserves packet header instructions;
the original strict reader still rejects unsupported roots. String discovery
optionally retries after repairing ASCII controls and numeric control references.
Stream discovery can also opt into control repair and the reference's
mixed UTF-8/Windows-1252 fallback, buffering input for retries. The reader does
not implement full RDF or alias normalization. A restricted RDF/XML writer
supports typed-resource `rdf:type` qualifiers and the represented raw tree
except other RDF/XML named qualifiers. Optional
output settings create writable/read-only packet wrappers, use explicit padding
or an exact byte length, and omit `x:xmpmeta`. Output is UTF-8 by default;
UTF-16BE and UTF-16LE are also supported without an external byte-order mark,
and require even padding and exact byte lengths. The existing unwrapped
default is unchanged, and wrapped output defaults to zero padding. Optional
thumbnail padding adds 10,000 encoding units when `xmp:Thumbnails` is absent;
it requires a writable wrapper and cannot be combined with exact length.
Optional indentation and configurable XML-whitespace line breaks are supported.
An opt-in sort orders schemas, properties, structure fields and non-special
qualifiers without modifying the tree or reordering arrays. Generated prefixes
are assigned by namespace URI when sorting, so field and qualifier order can
differ from upstream registry-prefix ordering.
Wrapped
output is buffered, and input packet instructions are not preserved. Other
serializer options remain unimplemented. Fixed-offset
`DateTimeOffset` creation and UTC, selected-time-zone and local-time conversion
for complete valid zoned dates are available at millisecond precision. Date
comparison for this same supported subset orders instants at nanosecond
precision. Immutable factories create empty, date-only and unzoned date/time
values with component clamping and validated nanoseconds; fixed offsets can be
assigned or removed without changing local components. Lenient calendar conversion and mutable dates are not implemented. Rare
double-formatting cases can differ from Java's `Double.toString`.
Base64 decoding is intentionally permissive
like the Java reference. It has not ported
the complete upstream profile API, the rest of XMP, rule
execution, parser-backed model implementations, features, metadata repair,
policy, processing or reports. It does not include the other resources.
A Java-generated fixture covers all default XMP namespace and alias mappings;
other fixtures cover representative path expansions, path construction,
date parsing/rendering and UTC conversion, scalar conversions, raw RDF packets with qualified values,
path lookup, localized text selection, packet discovery, string and stream recovery,
and error codes. Other Java differential tests and the comprehensive compatibility inventory
remain to be established. Building and testing the port does not require Java.

Do not treat this preliminary inspection or a successful package build as
evidence of validation or full reference parity.
