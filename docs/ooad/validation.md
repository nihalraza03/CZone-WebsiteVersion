# OOAD validation record — 9 November 2026

Reviewed implementation baseline: `a7601c00d39053c0afbd3bb03baf488ca023454a`. Changes in this work are academic documentation, diagrams and selected synthetic interface captures. The original proposal DOCX, legacy project and application source remain unchanged.

## Checks performed for this package

| Check | Result and scope |
| --- | --- |
| Proposal coverage | All seven Section 8 model types and Section 11 deliverable categories mapped in report.md. Fourteen detailed use cases include actors, preconditions, main/alternative flows and success/failure guarantees. |
| Source consistency | Reviewed roles/ownership, actual selected class members, local versus cross-service relationships, stock/payment rules, durable intent, state transitions and the actual local deployment. Conceptual Customer and optional report-output inheritance are explicitly qualified. |
| Official draw.io schema | All seven uncompressed native draw.io files validated against the draw.io mxfile XSD: 20 pages, 677 cells. No duplicate page-local cell IDs or missing parent/source/target references. |
| Direct editor links | All 20 gallery URL payloads decompress and parse back to mxGraphModel XML. This verifies payload structure, not an automated interactive editor session. |
| Diagram rendering | All 20 SVG companions rendered through isolated headless Edge. All views visually inspected; corrected floating class endpoints/multiplicities, sequence label placement, activity merge/rollback flow and component routing. Final changed views re-rendered and inspected. |
| Owner opening check | Owner initially reported no response in diagrams.net, then confirmed 01-use-cases.drawio opened. The agent's browser/native UI connection was unavailable. No all-file interactive edit/save/export claim. |
| Historical interface evidence | Three selected 6 November synthetic screenshots reviewed and copied unchanged; date-boundary fixtures and full synthetic phone on authorized detail are explicitly labeled. No credentials or private key material included. |
| Report structure and links | Combined HTML has eight chapters, 20 diagram images and three UI images. All 216 local document/image/anchor references checked at this stage resolve in the repository; selected image hashes match their original captures. |
| Report rendering | Report opening views at 1366 and 768 pixels and gallery opening view inspected. Headless deep-fragment captures were blank even after a paint-delay retry and are not counted as interactive navigation verification. Diagram views were inspected separately at full size. No physical-print or all-viewport report certification claimed. |
| Application correctness | Prior results mapped to representative test cases and their recorded limits. No app build, SQL probe, migration or business test suite was rerun for this documentation-only change. |

Schema source: [official mxfile.xsd](https://github.com/jgraph/drawio-mcp/blob/main/shared/mxfile.xsd); downloaded schema SHA-256 `905DB85D4E8EBEC0E91518CDD62982E0AFB3F09EBDCAF9E6B1952957A606639A`. Format/editor references: [diagram generation](https://www.drawio.com/docs/reference/diagram-generation/) and [opening a diagram](https://www.drawio.com/docs/manual/open-diagram-file/).

Local review evidence is ignored under `.local/ooad-preview/`; the final full render pass is `060f2b8e30654a759f8b36e6e5301e5a`. The committed deliverables are the editable draw.io files and readable SVGs, not a requirement to keep local render tooling. SVGs were generated from the same model/layout data as the draw.io files; they are not exports from an interactive draw.io session. Editor connector rendering may differ slightly.

Report rendering resumed after an automatic approval-review usage-limit failure and the owner's reset confirmation. Successful opening-page captures are under `.local/ooad-report-preview/cbf7e4547319487fa44fcd3c3e630665/`. The design chapter was also rendered as an isolated excerpt with identical HTML/styles and visually inspected (`.local/ooad-fragment-preview/design.png`); this checks table/text layout, not live navigation. The blocked action had not executed; no approval bypass was used. All owned render processes exited.

## Acceptance meaning

AT-28's proposal-scoped model/source/traceability review is complete. That is not instructor approval, a new application test run, full UML-tool conformance certification or completion of all release milestones. The supplied proposal is the agreed scope; an additional submission template/rubric has not been supplied. A presentation outline and viva answers are prepared; an actual presentation is still the students' work.

No DOCX/PDF report or physical print-layout verification is claimed. The HTML report and gallery are intended for browser reading; the diagrams can be exported from draw.io if the instructor later requests PDF. Markdown source links to application/evidence files resolve in the full repository. In the separate academic archive, use the self-contained report/gallery; repository-only source references are shown as paths in that report.

Earlier historical statements that OOAD is deferred or incomplete are superseded by this record and the current progress/roadmap entry. Separate cross-Windows key recovery, precise IDE acceptance and future hosting remain scoped in the project roadmap. The minimal Visual Studio source archive does not need regeneration for these academic-only additions.
