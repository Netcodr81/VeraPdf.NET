# VeraPdf Library Integration .NET Port Inventory

## Reference baseline

- Reference snapshot: `1190d874f084864fd23dc145fc44e55e36b20c52`
- Reference Java inventory: 299 `core` files, 52 `xmp-core` files, 15 bundled
  profile XML files, and additional XML, schema, properties and stylesheet resources.
- Additional integration modules identified by the reference inventory:
  312 validation-model, 26 feature-reporting, 10 metadata-fixer and 102
  WCAG-validation Java files.
- These counts are source-classification evidence, not a completion percentage.
- The Java tree is not a build or runtime dependency. It remains a behavior
  reference only.

## Inventory and status

Status values:

- **Complete**: native implementation and focused tests cover the declared API behavior.
- **Partial**: useful implementation exists with explicit reference gaps.
- **Missing**: no implementation exists yet.
- **Intentionally different**: behavior is not part of the port or differs by
  platform or licensing constraints.

| Area | Status | .NET scope and evidence | Remaining dependency |
|---|---|---|---|
| Exceptions and core values | Complete | Core exception hierarchy, semantic versions, directories and registries are ported for the declared Phase 3 scope. | Remaining reference factories and exception mappings need later compatibility inventory. |
| Components and audit | Complete | Component details, audit duration and XML adapters are represented with lifecycle contracts and tests. | Broader component lifecycle integrations remain future validation work. |
| Logging and output | Partial | Formatters, filters, temporary log handler and file-output mapper strategies are ported. | Java logging configuration, rotation and platform configuration. |
| Release metadata | Complete | Immutable details, registry lookup, basic properties and XML serialization are ported for the declared scope. | Java properties escaping, continuations and exact date formatting. |
| XML serialization | Complete | Typed and collection XML string/file/stream and basic XSD operations exist for the declared scope. | Automatic polymorphic collection discovery and broader serialization behavior. |
| Bundled profiles | Complete | All 15 profile XML resources load and represented fields read/write/round-trip. | XML-Schema validation and unknown XML retention are not preserved. |
| Validation results/configuration | Complete | Result, assertion, progress and configuration data contracts exist for the Phase 3 scope. | Rule execution and real validator integration. |
| COS model adapters | Partial | Name, bool, null, number, string, array, dictionary, indirect, stream and metadata/XMP adapters exist. | Remaining COS/document/model adapters and malformed lifecycle semantics. |
| PDF document model | Complete for native supported scope | Native document, catalog, page, resources, content stream, BMC/BDC/EMC/TJ/quote/`Tj` contract adapters and tag-name links, direct and named BDC property dictionaries, `/Lang`, `/ActualText` and `/Alt` string links, nested marked-content entry-presence for text-show glyphs, PDFDocEncoding/BOM content-string decoding, preserved `Tj.showString` COS string metadata and `TJ` string/spacing arrays, inline image, link/destination, output intent, Type 1/TrueType/Type 3/Type 0/CID font, soft-mask/image-mask, alternate-image, rendering-intent, JPX and `imageCS` links, standard/calibrated/Lab/Indexed/Separation/DeviceN/ICCBased/Pattern color-space adapters with resource-alias resolution and indexed-base/separation-alternate/DeviceN-alternate/colorant-name/tint-transform/ICC-profile links, ICCBased `/N`, selected ICC header evidence and raw-stream MD5, typed markup/file-attachment/ink/rubber-stamp/widget/link/3D/movie/popup/printer-mark/rich-media/screen/sound/trap-net/watermark annotation adapters with selected evidence-backed properties, typed output-intent `ICCOutputProfile` links with validated header fields, typed action and additional-action links with cycle-safe `Next` traversal, R=2–6 Standard security and structure-root adapters are implemented. ICC conformance and unparsed profile facts, and JPX box-derived facts, remain unknown. qpdf-cross-checked Phase 2 fixtures cover xrefs, object streams, incremental revisions, R=5/R=6 encryption and malformed inputs. | Font/CMap-aware glyph decoding, complete marked-content interpretation, remaining color-space/ICC semantics, JPEG2000 box metadata, broader XObject behavior, remaining annotation semantics, malformed lifecycle semantics and broader reference-corpus parity. |
| XMP core | Complete for native supported scope | Registry, alias resolution, paths, dates, scalar conversion, bounded RDF packet read/write, discovery/recovery, lookup, iteration, localized text and composite mutations are ported. | External RDF-corpus/differential normalization and remaining full upstream serializers stay as conformance work. |
| XMP extension schemas | Complete for native supported scope | Common schema/property/value-type/field definitions and scalar, structure and choice validation are ported. | Remaining profile-specific/predefined structured types stay as reference-corpus work. |
| Rule engine | Complete for native supported scope | A native safe expression evaluator executes supported booleans, values, arithmetic, bitwise operators, strict equality, ternary, regex, variables, arrays and lambdas with operation budgets and regex timeouts. | Full JavaScript/Rhino expression compatibility and external reference differential coverage. |
| Validation processing | Complete for native supported scope | Real PDFs execute supported Cos/PD profile contexts and return assertions/results; all 15 profiles traverse bounded native contexts with tags, deferred rules, fail limits and location normalization. | External profile-corpus parity and reference-rule conformance remain future tasks. |
| Features | Complete for native supported scope | Native document/page/catalog/font/image/annotation/structure feature extraction and XML/JSON output are implemented. | Remaining 26-file reference feature modules and exact upstream report formats stay as conformance work. |
| Metadata repair | Partial | Native XMP packet repair, missing-packet creation and stream output are implemented. | In-place PDF stream replacement, ownership and the remaining fixer module behavior. |
| Processing and policy | Partial | Native single-file/directory/batch processing, policy decisions, plugin hooks and XML/JSON reports exist. | Reference policy behavior, XSLT/report transformations and complete upstream processing formats. |
| Signature appearance graphic rules | Partial | PDF/UA-2 and both WTPDF 1.0 profiles scan inherited `/FT /Sig` widget appearance Forms and nested Forms for text, images, painted paths and shadings; `/MCID` links resolve through `/MCR /Stm` to structure `/Alt`, with unresolved appearance/association evidence reported Unknown. | Broader profile-rule coverage and independent corpus parity; complete PDF graphic-operator semantics. |
| PDF/UA and WCAG | Partial | Native validation traverses ordered, cycle-safe `/K` structure, `/P` ancestry and catalog/ancestor language. Structure-node content-item facts distinguish integer MCIDs and `/MCR` or `/OBJR` entries from nested structure elements. Page content MCIDs are checked bidirectionally against `/StructParents` ParentTree arrays, including direct/nested number trees, integer and `/MCR` kids, and explicit `/Pg` links; repeated MCIDs fail rather than collapsing into a set. Form XObject content checks its `/StructParents` array against `/MCR /Stm` links and rejects repeated MCIDs. Annotation `/AP` `/N`, `/D` and `/R` entries expose Form XObjects, including appearance state dictionaries; their content, resources and nested Forms are traversed, inherited page/Form resources are honored, and references contribute to unique semantic-parent checks. Malformed or unresolved appearance evidence is Unknown. Both ParentTree/MCID facts are exercised through generated test profiles. Annotation validation resolves singular `/StructParent` through direct/nested ParentTree number trees, rejects malformed, unsorted and duplicate number entries, applies role mapping, reads `/Alt`, scans the structure tree for `/OBJR /Obj` links, requires a unique match owned by the ParentTree-selected structure element, verifies every resolved `/OBJR /Obj` target occurs in a page `/Annots` array, and evaluates valid rectangles against CropBox; malformed or unresolved annotation evidence is Unknown. Bundled PDF/UA-1 annotation rules consume this evidence. The PDF/UA-1 Form XObject rule detects MCIDs in direct/named property dictionaries and counts `/Do` invocations through nested form resources. PDF/UA-1 clause 7.4.2 test 1 checks initial H1 and non-skipping H1-H6 sequence semantics in depth-first structure reading order, including role-mapped headings; malformed/repeated/unreachable evidence is Unknown. PDF/UA-1 clause 7.9 tests 1-2 read Note `/ID`, detect duplicate IDs across nested structure elements in reading order, and include role-mapped Note tags; malformed IDs and unreliable tree evidence are Unknown. PDF/UA-2 and WTPDF 1.0 clause 8.2.4 test 3 reject explicit `/RoleMapNS` mappings to a different tag in the same namespace. PDF/UA-1 table rule 7.2 test 15 and the corresponding PDF/UA-2/WTPDF test detect intersections across spanned cells and mark both cells; PDF/UA-1 tests 41-43 analyze row/column grids with row/column spans. PDF/UA-2 and WTPDF 1.0 clause 8.2.5.26 test 2 also checks row-span regularity across the table and independently within `THead`, `TBody` and `TFoot`, resetting row-span occupancy at group boundaries; regressions include group irregularities that cancel in whole-table totals. PDF/UA-1 clause 7.18.4 test 2 validates Form Role attributes and single direct widget object references; PDF/UA-2/WTPDF clause 8.10.1 test 2 counts direct widget object references and rejects more than one, with unresolved targets remaining Unknown. Regression fixtures cover valid and intersecting spans in PDF/UA-1, PDF/UA-2 and both WTPDF profiles. Table rules 7.5 tests 1-2 and corresponding PDF/UA-2/WTPDF 1.0 rules resolve `/Headers` strings against top-level `/ID` strings on `TH` descendants. PDF/UA-2/WTPDF infer row/column associations using `/Scope` and table position, while PDF/UA-1 does not. Two attributed veraPDF-corpus cases agree for PDF/UA-1 clause 7.5 test 1 only. A tested standalone WCAG sRGB luminance/contrast API handles explicit colors only. Generated fixtures cover positive, negative and boundary behavior and document ISO 32000 / ISO 14289 rule provenance. | Complete PDF/UA-1/PDF/UA-2/WTPDF rules, full ParentTree/MCID integrity beyond page and Form XObject content, broader table semantics, broader linked-structure/reading-order semantics, renderer-derived contrast and broad independent reference-corpus agreement remain outstanding; PDF/UA-1, PDF/UA-2 and WTPDF/WCAG stay distinct. |
| External XML transforms | Missing | Basic XML serialization only. | XSLT/report dependencies and native deployment decision. |

## Dependencies and licensing

| Dependency/resource | Kind | Runtime status | License or implication |
|---|---|---|---|
| `VeraPdf.Model.Core` | Project reference | Required | GPL-3.0-or-later or MPL-2.0 |
| `VeraPdf.Parser.Core` | Project reference | Required | GPL-3.0-or-later or MPL-2.0 |
| 15 embedded profile XML files | Embedded resources | Required | GPL-3.0-or-later or MPL-2.0 |
| XMP implementations | Local .NET source | Required | BSD-3-Clause |
| License texts and notices | Package resources | Required for redistribution | GPL/MPL/BSD texts included |
| Java runtime, Java source tree, Maven | Reference tooling | **Not used** | No Java runtime/build dependency |
| xUnit/Microsoft.Test.Sdk/runner | Test dependencies | Test only | Do not ship as runtime dependencies |
| Coverlet | Test dependency, if enabled | Test only | Do not ship as runtime dependency |
| Rhino | Upstream rule dependency | Not ported | Licensing and .NET alternative are unresolved |

## Reference fixtures

The static TSV fixtures under `tests\reference` cover XMP registry mappings,
paths, dates, UTC conversion, scalar conversion, packet parsing, lookup,
arrays, typed properties, field/qualifier behavior, iteration, discovery,
control-character recovery, stream recovery and localized text. Tests copy the
fixtures beside the test assembly and do not require Java or the Java source tree.

Boundary coverage in the existing suite includes malformed or truncated paths,
partial and invalid dates, scalar limits, RDF node-identifier conflicts,
unsupported packet forms, stream filters, missing indirect references,
array bounds and invalid localized text structures.

## Phase gates and next work

Phase 1 is complete because this inventory, the embedded-resource baseline,
dependency classification and reproducible test command now identify the areas
and dependencies that remain. No fixture inventory or source count is itself
treated as evidence of feature completion.
