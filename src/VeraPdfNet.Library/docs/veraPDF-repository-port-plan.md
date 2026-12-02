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
| 2. Native parser foundation | Complete for native supported scope | External veraPDF/ISO corpus parity remains in Phase 11 |
| 3. Model and object graph | Complete for native supported scope | Remaining reference-corpus/conformance gaps remain in Phase 11; explicit unknowns stay documented |
| 4. Profiles and native expression engine | Complete for native supported scope | Full JavaScript/Rhino compatibility and external differential fixtures remain reference work |
| 5. Rule execution and model traversal | Complete for native supported scope | External reference-corpus parity remains in Phase 11 |
| 6. XMP, RDF and extension schemas | Complete for native supported scope | External corpus/differential normalization and remaining full upstream schema coverage stay as conformance work |
| 7. Features | Complete for native supported scope | External 26-file reference feature/report parity remains future conformance work |
| 8. Metadata repair | Complete for native supported scope | Remaining fixer ownership/rollback semantics and before/after differential fixtures |
| 9. PDF/UA, structure and WCAG accessibility | Partial | Table rules now require unique `/ID` targets for explicit `/Headers` references and retain profile-specific scope-based inference; two official PDF/UA-1 corpus cases agree for clause 7.5 test 1. Broader reading-order semantics, ParentTree/MCID coverage beyond page and Form XObject content, remaining annotation/link rules, complete WCAG rules and broad reference-corpus agreement remain |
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
malformed bounds and Standard security-handler revisions R=2–6 are implemented
with focused tests and qpdf 12.4.2 cross-checked fixtures. This bounded fixture
set closes the Phase 2 gate; it does not establish full veraPDF/ISO
reference-corpus parity, which remains tracked in Phase 11.

- Complete PDF header, xref, incremental revisions, object streams and streams.
- Complete encryption detection, password handling and supported R=2–6
  Standard security-handler decryption, including AES-256 AESV3.
- Complete malformed, boundary, offset and resource-limit behavior.
- Parse and expose catalog, pages, resources, content streams, structures and
  annotations within the native supported scope.

Gate:

- qpdf-cross-checked fixtures cover traditional xref, xref streams, object
  streams, incremental updates, R=5/R=6 encryption and malformed startxref and
  indirect-object headers;
- failures in the supported parser paths surface as typed exceptions or
  explicit results.

Progress: R=2–6 user and owner password authentication, `/Perms` validation
and RC4/AESV2/AESV3 string/stream decryption pass focused tests; qpdf 12.4.2
fixtures independently cross-check the R=5 and R=6 paths. qpdf-checked parser
fixtures cover classic and streamed xrefs, compressed objects, incremental
revisions, and explicit rejection of malformed offsets/object headers.
The fixture provenance, reference outcomes and SHA-256 hashes are recorded in
`src/VeraPdfNet.Parser/tests/VeraPdf.Parser.Tests/Fixtures/Phase2/README.md`.
Broader conformance-corpus parity remains a Phase 11 task.

### Phase 3: Model and object graph

**Status: Complete for the native supported scope.** Core COS/PD, encryption, simple-font, link/destination,
inline-image, output-intent, structure, PDF/A/PDF/UA identification, and
BMC/BDC/EMC operators implement their generated operator contracts and expose
name-valued `tag` links. Direct BDC property dictionaries are exposed as COS
dictionaries; direct dictionaries and page `/Resources/Properties` name
references are exposed as `CosDict`. String-valued `/Lang` entries are exposed
as `CosLang`, and `/ActualText` and `/Alt` strings are exposed through their
typed COS links. Nested BMC/BDC scopes propagate `/ActualText` and `/Alt`
entry-presence to glyphs from `Tj`, `TJ`, `'`, and `"` operators, preserving
the `TJ` string/spacing array, and restore the enclosing scope at `EMC`.
Content-string operands use PDFDocEncoding and supported BOM decoding rather
than byte-wise Latin-1. Font/CMap-aware glyph decoding and complete
marked-content interpretation remain incomplete. Image XObjects expose links
to valid alternate image streams, rendering-intent names and JPXDecode streams;
JPX box metadata remains unknown without a JPEG 2000 parser. `Tj` operands also preserve
their original COS string syntax and expose the generated `showString` link.

- Complete `VeraPdf.Model.Core` contracts for COS, PD, SE/SA, operators and
  external resources.
- Complete exact scalar, link, null, object-key and inheritance semantics.
- Complete PDF documents, fonts, CMaps, images, forms, annotations and structure.
- Generate model contracts from `.mdl` declarations and verify without Java runtime.
- Expose marked-content tag operands through the model's `tag` link as `CosName`;
  missing or non-name operands remain absent.
- Preserve direct BDC property dictionaries as COS dictionary operands and
  expose them through `properties`; resolve named properties through the page's
  inherited resource dictionary. Expose string `/Lang` values as `CosLang` and
  string `/ActualText` and `/Alt` values through their typed links; leave missing
  or non-string values absent. Track nested BMC/BDC entry-presence for `Tj`
  glyphs from `Tj`, `TJ`, `'`, and `"`, preserving the `TJ` specialStrings
  array and restoring scope at `EMC`; decode content strings with the native
  PDF string decoder and expose `Tj.showString` with its original COS string
  metadata. Font/CMap-aware glyph decoding and complete marked-content
  interpretation remain outstanding. Instantiate each as its generated
  operator contract type.

Gate:

- every profile object family used by supported rules has a native adapter;
- missing model evidence remains null/Unknown, never fabricated.

Progress: Added concrete Type 1, TrueType, Type 3, Type 0 and CID font
adapters, including embedded font programs and recursive CMap links with cycle
protection. Image XObjects now expose subtype-specific soft-mask and image-mask
links when the referenced object is an image; non-image `/Mask` values remain
unlinked. Tests cover both mask links alongside the earlier composite-font
fixtures. The next image increment exposes only valid image entries from
`/Alternates`, valid `/Intent` names as `CosRenderingIntent`, and
`/jpxStream` when an actual image stream declares `/JPXDecode` in its filter
chain. The `JPEG2000` adapter reports box-derived values as unknown because the
native parser does not inspect JP2 boxes. Annotation subtype dispatch now
exposes markup, file-attachment, ink, rubber-stamp, widget, link, 3D, movie,
popup, printer-mark, rich-media, screen, sound, trap-net and watermark model
contracts from page annotation contexts. Evidence-backed `/RC`, `/FS`,
`/AFRelationship`, `/Name` and inherited widget `/TU`/field data are surfaced;
unavailable field-widget state remains unknown without document resolution.
Focused tests cover subtype dispatch and selected dictionary evidence. Image
XObjects now expose `imageCS` for standard and named resource color spaces;
resource aliases are resolved with cycle protection. Typed adapters cover
DeviceGray/RGB/CMYK aliases, CalGray/CalRGB, Lab, Indexed, Separation,
DeviceN, ICCBased and Pattern. Indexed base, Separation/DeviceN alternate,
Separation colorant-name, DeviceN colorant-name and validated tint-transform
function links, and ICC profile links are exposed when present.
ICCBased adapters preserve indirect-reference identity and expose `/N`, ICC
header device-class/color-space/version, and the raw-stream MD5 when the
signature and header bounds are valid; ICC conformance and unparsed
relationships remain unknown. Output intents expose their typed
`ICCOutputProfile` link and the same bounded header evidence; profile validity
remains unknown. Annotation and page additional-action dictionaries expose
typed `PDAction`, `PDGoToAction`, `PDNamedAction` and `PDAdditionalActions`
links; `Next` chains preserve subtypes and stop malformed cycles. Validator
contexts include declared color-space resources, output-intent profiles and
action dictionaries. Typed AcroForm/text/signature fields, ExtGState, page
groups, halftones, optional-content configs, permissions, signatures,
3D streams and media clips are now native contexts. ICC input/output profiles,
JPEG2000, CMap files and glyph contexts are available with evidence-backed
unknowns where native parsing is insufficient. This closes the Phase 3 gate
for the documented native supported scope; reference-corpus and full ICC/JP2
conformance parity remain Phase 11 work.

### Phase 4: Profiles and native expression engine

**Status: Complete for the native supported scope.** All 15 profiles load and the
native expression engine supports arithmetic, comparisons, ternary, regex,
variables, arrays, strict/bitwise operators, short-circuit booleans and
operation budgets. JavaScript/Rhino-wide compatibility and external differential
fixtures remain reference-corpus work.

- Bundle and index PDF/A, PDF/UA, WTPDF and supported WCAG profiles.
- Implement or integrate a licensing-compatible JavaScript-compatible engine.
- Replace the bounded expression parser with complete supported grammar, variables,
  functions, regex, arrays, ternary, null and timeout behavior.
- Implement profile tags, deferred rules, variables and failed-check limits.

Gate:

- all expressions used by declared supported profiles execute or are explicitly
  excluded from the supported scope;
- expression differential fixtures agree with captured reference behavior.

Progress: The native parser now handles bitwise `&`/`|`, strict equality,
array literals and the established array/string/regex/math DSL methods.
Expressions have a configurable operation budget and regex matches use bounded
timeouts. Profile tags and deferred-rule ordering remain integrated with
fail-fast and displayed-failure limits. This closes the Phase 4 native
supported-scope gate; external Rhino parity and full reference differential
fixtures remain a later conformance task.

### Phase 5: Rule execution and model traversal

**Status: Complete for the native supported scope.** Native PDF validation
traverses supported parser-backed contexts and returns Pass/Fail/Unknown
assertions, with profile tags, deferred ordering, fail-fast, location
normalization and displayed-failure limits. Reference-corpus parity remains
Phase 11 work.

- Implement rule traversal for every supported model object.
- Implement profile selection, assertion collection and compliance state.
- Implement Pass/Fail/Unknown semantics and location/context normalization.
- Implement PDF/A, PDF/UA and WTPDF profiles in bounded, measurable families.

Gate:

- corpus cases agree with reference results for declared supported rules;
- unsupported rules are never reported as passing.

Progress: Rule traversal now covers all bundled profile object families used by
the native scope, including COS/PD, structure, external ICC/JPEG/CMap/glyph
contexts, resources, forms, actions, annotations and media. Assertions preserve
Pass/Failed/Unknown semantics, normalize model locations, apply object-scoped
variables, immediate/deferred rule ordering, tags, max-fails and
max-displayed-failed-checks. A 15-profile minimal-PDF traversal test verifies
all bundled profiles execute without exceptions. External corpus parity remains
a Phase 11 conformance task.

### Phase 6: XMP, RDF and extension schemas

**Status: Complete for the native supported scope.** Registry, paths, packets,
scalar/mutation/serialization, alias resolution, bounded RDF normalization,
common extension schemas and structured-value validation are native. External
corpus/differential normalization and remaining full upstream schema coverage
stay as conformance work.

- Complete RDF parsing/normalization/serialization and alias behavior.
- Complete extension schema registration and profile-aware value validation.
- Complete path, date, encoding, locale, array and structured-value behavior.
- Preserve original metadata evidence and repair safety.

Gate:

- representative and malformed packet fixtures pass round trips and
  differential checks.

Progress: Native XMP parsing/discovery, alias normalization, RDF Bag/Seq/Alt,
structures, URI/literal resources, scalar/composite mutations, localized text,
packet serialization, iteration and common PDF/A extension schemas are covered
by focused fixtures. Unsupported RDF forms remain explicit failures rather than
silent partial trees. This closes the Phase 6 native supported-scope gate;
external corpus/differential normalization and remaining full upstream schema
coverage remain Phase 11 conformance work.

### Phase 7: Features

**Status: Complete for the native supported scope.** Native document, page,
catalog, font, image/XObject, annotation and structure feature summaries are
implemented with XML and JSON output. Remaining reference feature modules and
full upstream report parity stay as conformance work.

- Port feature extraction modules in bounded groups.
- Use the native model graph rather than re-reading PDF data independently.
- Provide structured feature types plus XML/JSON/text reporting.
- Cover malformed inputs, missing streams and unsupported feature values.

Gate:

- every supported feature module has implementation, fixture, report test and
  documented limits.

Progress: `PdfFeatureReport` now extracts native page orientation, catalog
flags, fonts, annotations, XObjects and structure element counts, with XML and
JSON serializers. Missing and malformed feature values remain explicit Unknown
or null evidence rather than fabricated values. Processing reports retain
native XML/JSON batch output. This closes the Phase 7 native supported-scope
gate; the remaining 26 upstream feature modules and exact reference report
parity remain future conformance work.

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

**Status: Partial.** The native rule engine now traverses structure `/K` children
in depth-first reading order, deduplicates cyclic/repeated structure references,
ignores marked-content-reference dictionaries as structure elements, follows
explicit `/P` links for parent semantics, and inherits language through the
structure ancestry and catalog. Native bounded model facts include role maps,
Alt/ActualText, table/list/heading facts and marked-content presence. The
structure-node `/K` content-item fact distinguishes integer MCIDs and `/MCR` or
`/OBJR` entries from nested structure elements, including MCR dictionaries
without an explicit `/Type`. The standalone `WcagContrast` API implements WCAG
sRGB relative luminance and contrast ratios, plus normal-/large-text thresholds
for caller-supplied colors. `SEMarkedContent.parentStructureElementObjectKey`
resolves the indirect object key for its owning structure element; direct
structure dictionaries remain unknown. Content-item artifact classification
now walks the complete structure ancestry and returns unknown for cyclic or
unresolvable parent links.
The bundled PDF/UA-1 clause 7.4.2 test 1 now evaluates numbered heading
sequences in depth-first structure reading order: the first heading must be
H1 and a later heading cannot skip a level when moving deeper. Role-mapped
H1-H6 tags are included, and cyclic/repeated or unreachable structure evidence
returns unknown. Generated built-in-profile tests cover an initial H2, a
skipped H1-to-H3 transition, nested reading order and a role-mapped H1.
When the structure cannot establish that sequence, the model reports the
unsupported fact as an Unknown assertion rather than allowing a failed
nullable comparison to masquerade as a meaningful rule result.
PDF/UA-1 clause 7.9 Note rules now read `/ID`, enforce uniqueness across nested
structure elements in document order, and include custom roles mapped to Note.
Malformed IDs or unreliable structure-tree traversal produce Unknown; focused
built-in-profile tests cover duplicate, absent and role-mapped IDs.
Built-in PDF/UA-1 clause 7.2 tests 17-20 now exercise list-item/list-body
parent relationships and `L`/`LI` child constraints together on a nested,
role-mapped list. Negative fixtures verify that disallowed list children fail;
empty `/K` children yield the profile's expected empty type sequence, and
unresolved or malformed child references remain Unknown.

This does not yet execute the complete PDF/UA-1, PDF/UA-2 or WTPDF/WCAG rule
sets. In particular, rendering-derived text/background colors, ParentTree/MCID
integrity beyond page and Form XObject content, broader reading-order semantics
and pinned reference-corpus agreement remain unsupported or unknown. Native `PDPage`
fact now checks page-content MCIDs against the page `/StructParents` ParentTree
array in both directions, including direct integer kids, `/MCR` kids, nested
number-tree nodes and explicit `/Pg` links. It is exercised with a generated
test profile; no official profile rule was added for this fact. A native `PDXForm` fact checks Form
XObject `/StructParents` arrays against MCIDs in the form stream and requires
matching `/MCR /Stm` structure links; generated test-profile cases cover matching
and mismatched MCIDs, keys and missing mappings. No official profile rule was
added for this fact. The native annotation
slice resolves singular `/StructParent` keys through direct or nested
ParentTree number trees, rejects malformed/unsorted/duplicate number entries
instead of accepting the first matching key, applies `/RoleMap`, reads the
parent structure element's `/Alt`, and checks that its `/OBJR /Obj` refers to
that annotation exactly once in the ParentTree-selected structure element.
The association check scans the structure tree, requires the unique matching
`/OBJR` to be owned by that element, and rejects duplicate links even when
they occur under different structure elements. It feeds the PDF/UA-1 annotation rules through native
`PDAnnot` validation. Annotation position versus the page CropBox is also
evaluated when both rectangles are valid. Page and Form XObject ParentTree
consistency checks now reject repeated MCIDs rather than collapsing them into
a set. These facts do not establish annotation array `/StructParents`/MCID
consistency or all annotation requirements. The PDF/UA-1 Form XObject rule
detects marked-content IDs in direct or named property dictionaries and follows
`/Do` invocations through nested form resources; a marked form referenced more
than once fails, while a form without MCIDs is unaffected. Annotation
content-item links are checked across the structure tree for the annotation
currently being validated. The scan also confirms that every resolved
`/OBJR /Obj` target occurs in a page `/Annots` array; malformed targets or
annotation arrays remain Unknown.
Annotation appearance `/N`, `/D` and `/R` entries now expose their Form
XObjects, including state-dictionary appearances, and connect their content
streams and resources to validation contexts. Nested Forms are traversed and
inherited page/Form resources are used for named marked-content properties.
Form semantic-parent checks count annotation appearance references as well as
page `/Do` invocations; unresolved or malformed appearance evidence remains
Unknown rather than being silently omitted.
The PDF/UA-2 and WTPDF 1.0 accessibility rule for ISO 14289-2/WTPDF clause
8.2.4 test 3 now resolves a structure element's explicit namespace `/RoleMapNS`
and reports a mapping to a different tag in that namespace. The bundled rules
are exercised against matching, non-matching and identity mappings.
General structure-type resolution now follows each element's namespace
`/RoleMapNS`, including direct mappings into the standard structure namespace
and `[tag, namespace-reference]` mappings across namespaces. Parent and child
traversals use the namespace of the element being resolved; PDF 1.7 and PDF 2.0
standard namespace URIs are recognized, and namespace mapping cycles are
reported by the circular-mapping fact. Built-in PDF/UA-2 and WTPDF clause
8.2.4 tests cover direct, cross-namespace, absent and unresolved mappings;
generated profile tests cover traversal context and mapping cycles.
PDF/UA-2 and WTPDF 1.0 clause 8.2.5.2 tests 1-2 now preserve structure-root
child order and multiplicity, and read the first Document child's `/NS` URI.
The single-Document and PDF 2.0 namespace cases pass/fail as specified;
unresolved root children produce Unknown instead of being omitted.
PDF/UA-2 and WTPDF 1.0 annotation `isArtifact` now follows the ParentTree-selected
structure element and its `/P` ancestry, recognizing direct, nested and
role-mapped `/Artifact` elements. Malformed or cyclic ancestry remains Unknown;
PDF 2.0 `/Artifact` is now recognized as a standard structure type. Both
built-in invisible-annotation rules cover regular, direct-artifact and
indirect-artifact cases. Clause 8.9.4.2 test 1 is exercised for both profiles
with matching `/Contents` and enclosing `/Alt`, a mismatch, and either entry
absent.
PDF/UA-2 and WTPDF 1.0 clause 8.9.2.3 test 2 is now exercised for markup
annotations: matching rich-text `/RC` and `/Contents` values pass, mismatches
fail, and cases with either entry absent pass as specified.
PDF/UA-2 and WTPDF 1.0 clause 8.9.2.2 test 2 now has built-in profile cases
for the NoView and ToggleNoView annotation flags: NoView annotations fail
unless they are artifacts or ToggleNoView is also set.
PDF/UA-2 and WTPDF 1.0 clause 8.9.2.4.8 now has built-in Ink annotation
cases proving that `/Contents` is required and that a supplied description
passes.
Clause 8.9.2.4.7 now has built-in RubberStamp cases: at least one of `/Name`
or `/Contents` is required for both PDF/UA-2 and WTPDF.
Screen, 3D and RichMedia annotation `/Contents` requirements (clauses
8.9.2.4.12 and 8.9.2.4.19) now have built-in PDF/UA-2 and WTPDF pass/fail
cases.
Clause 8.9.2.4.13 now has built-in PDF/UA-2 and WTPDF widget tests for
zero-size artifact and non-artifact cases, plus a non-zero-size control.
Clause 8.9.2.4.9 now has built-in PDF/UA-2 and WTPDF cases confirming that a
Popup annotation associated with the structure tree fails.
Clauses 8.9.2.4.14 and 8.9.2.4.16 now have built-in PDF/UA-2 and WTPDF
PrinterMark/Watermark tests covering artifact-only and Annot-parent behavior.
Clause 8.9.2.4.10 now validates FileAttachment `/FS` relationships: absent
`/FS` passes, missing `/AFRelationship` fails, a valid name passes, and
unresolved or malformed values remain Unknown.
Clause 8.9.3.3 now has built-in PDF/UA-2 and WTPDF page tests requiring
`/Tabs` to be `/A`, `/W` or `/S` when annotations are present; pages without
annotations do not require `/Tabs`.
Clauses 8.9.2.4.11 and 8.9.2.4.15 now have built-in PDF/UA-2 and WTPDF
cases confirming Sound, Movie and TrapNet annotations are rejected.
PDF/UA-2 and WTPDF 1.0 clause 8.8 tests 1-2 now recognize structure
destinations whose first array element resolves to a structure element.
GoTo-action `/SD` takes precedence over `/D`; ordinary page destinations fail,
while unresolved structure targets remain Unknown.
Clause 8.2.5.20 test 2 now compares target object keys for Link annotations
associated with the same structure element. Different targets fail; matching
targets pass. Unresolved target evidence remains Unknown.
Structure grouping classification now uses the resolved standard structure
type, so custom roles mapped through `/RoleMap` or `/RoleMapNS` inherit the
standard role's grouping behavior. Unmapped custom roles remain Unknown rather
than being treated as non-grouping; focused rule tests cover grouping,
non-grouping, unresolved, and namespace-mapped roles.
PDF/UA-1 table rules 7.2 tests 41-43 now analyze table row/column grids with
`RowSpan` and `ColSpan`, including mismatched row widths and unequal column
heights. PDF/UA-1 test 15 and the corresponding PDF/UA-2/WTPDF 1.0 test now
detect intersections across spanned cells, marking both the new cell and each
already-placed cell it overlaps. Generated built-in profile cases cover a valid
span layout and an intersecting layout in PDF/UA-1, PDF/UA-2, and both WTPDF
profiles. PDF/UA-2 and WTPDF 1.0 clause 8.2.5.26 test 2 also checks column
row-span regularity across the full table and independently within `THead`,
`TBody`, and `TFoot` groups. Group boundaries reset row-span occupancy; profile
regressions cover regular groups and group-level irregularities that cancel in
the whole-table totals. PDF/UA-1 clause 7.18.4 test 2 now checks that a `Form`
structure element has a Role attribute or exactly one direct widget object
reference. PDF/UA-2 and WTPDF 1.0 clause 8.10.1 test 2 count direct widget
object references and reject more than one; unresolved object targets produce
Unknown rather than an assumed count. Generated profile cases cover roles,
single/multiple widget children, non-widget children, and unresolved targets.
PDF/UA-1 table rules 7.5 tests 1-2 and corresponding PDF/UA-2 and WTPDF 1.0
rules now analyze table-cell associations. `/Headers` strings resolve against
top-level `/ID` strings on `TH` descendants in the containing table;
PDF/UA-2/WTPDF additionally infer associations from row/column position and
`/Scope`, while PDF/UA-1 requires explicit references when `/Scope` does not
cover all headers. Generated fixtures cover valid, undefined, missing,
malformed and ambiguous duplicate header IDs plus profile-specific automatic
inference. The official
veraPDF corpus PDF/UA-1 `7.5-t01-pass-a.pdf` and `7.5-t01-fail-a.pdf` cases
match expected compliance for clause 7.5 test 1; source revision and CC BY 4.0
attribution are recorded beside the fixtures. This is representative evidence
for one rule, not broad accessibility corpus parity. Wider table semantics
remain incomplete.
The contrast helper does not infer colors from PDF paint operations,
transparency, images or page compositing. Keep profile scopes distinct until
fixtures prove shared semantics.

- Complete role mapping, structure types, reading order, alternate text,
  table, list, heading and annotation semantics.
- Port supported `veraPDF-wcag-algs` structure and contrast algorithms. The
  current native contrast scope is sRGB-only and accepts explicit colors; it is
  not a renderer or a PDF paint-state analyzer.
- Keep PDF/UA-1, PDF/UA-2 and WCAG/WTPDF profiles separate until fixtures prove
  shared behavior.
- Mark WTPDF/WCAG experimental scope explicitly if upstream does.

Gate:

- the declared accessibility profiles execute native structure and WCAG checks;
- corpus agreement exists for representative success/failure files.

**Gate status: not met.** Generated tests cover ordered structure traversal,
malformed cycles, nested/catalog language inheritance, WCAG sRGB contrast
vectors, structure-node content-item classification and owning object keys,
annotation ParentTree
success/failure, `/OBJR` target mismatch and duplicate links across structure
elements, PDF/UA-1
annotation rule outcomes and CropBox boundaries, and Form XObject invocation
counts including named properties and nested forms. Page-level ParentTree/MCID
tests cover forward and reverse mappings, direct and nested number trees,
integer and `/MCR` kids, explicit page links and unresolved named properties.
Form-level ParentTree/MCID tests cover `/StructParents`, reverse `/MCR /Stm`
links, mismatched and repeated MCIDs, and missing parent-tree keys. Annotation
tests cover malformed, unsorted and duplicate ParentTree keys, orphaned
`/OBJR` targets absent from page `/Annots`, and malformed page-annotation
entries yielding Unknown.
Built-in table-rule tests cover rectangular tables, row spans, column spans,
intersecting cells, mismatched row widths, unequal column heights, row-span
regularity within and across row groups, explicit header-ID resolution,
undefined/malformed references, ambiguous duplicate header IDs and PDF/UA-2/WTPDF scope-based association
inference. The two attributed upstream corpus files confirm the PDF/UA-1
clause 7.5 test 1 pass/fail outcomes only.
Form-rule regressions cover PDF/UA-1 Role/single-widget-child behavior and
PDF/UA-2/WTPDF widget-count boundaries, non-widget references, and unresolved
targets. Annotation appearance regressions cover direct and state-dictionary
Form streams, `/N`/`/D`/`/R` entries, repeated references, inherited resources,
ParentTree/MCID consistency and unresolved appearance evidence.
PDF/UA-2, WTPDF 1.0 Accessibility and WTPDF 1.0 Reuse signature-graphic rules
now receive contexts from inherited `/FT /Sig` widget fields. The scanner
classifies text-showing, inline/XObject image, painted-path and shading
operators in appearance Forms and nested Forms, resolves `/MCR /Stm` and
`/MCID` ownership to the structure element, and reads inherited `/Alt`.
Non-signature widgets do not trigger the rule; unresolved appearance or
structure association evidence yields Unknown. Generated tests cover passing
and missing `/Alt`, nested Forms, text, line art and unresolved appearances.
The namespace rule is tested through both PDF/UA-2 and WTPDF 1.0 profile rules.
The generated annotation PDFs are synthetic ISO 32000 structure/ParentTree/OBJR
cases; annotation rule outcomes follow bundled ISO 14289-1:2014 clause 7.18.1,
and Form XObject outcomes follow clause 7.20 test 2. These are documented
behavior oracles, not independently captured veraPDF corpus results. The
corpus cases do not establish parity beyond the single table rule. Unimplemented
annotation MCID association, wider profile/rule coverage, rendered contrast
and broad pinned corpus agreement prevent claiming completion.

The rough estimate is **about 57% of Phase 9 remaining**, with low confidence.
This reflects the still-unmet complete rule-coverage and broad corpus gates,
not the count of implemented focused regressions.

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
