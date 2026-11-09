# CZone OOAD package — course 120751

**Proposal-scoped work completed and reviewed on 9 November 2026.** Start with [report.html](report.html) in a browser. It collects the requirements, design, interface evidence, test mapping and viva notes with all 20 diagram previews. Use [diagrams.html](diagrams.html) for the focused gallery and direct draw.io editor links. Both work offline for reading; the online editor requires internet.

## Editable diagrams

| Proposal model | Editable source | Pages |
| --- | --- | --- |
| Use cases | [01-use-cases.drawio](diagrams/01-use-cases.drawio) | Common staff, inventory, sales, administration |
| Classes | [02-class-models.drawio](diagrams/02-class-models.drawio) | Conceptual domain, Inventory design, Orders design, Identity/MVC abstractions |
| Activities | [03-activity-diagrams.drawio](diagrams/03-activity-diagrams.drawio) | Checkout and stock adjustment |
| Sequences | [04-sequence-diagrams.drawio](diagrams/04-sequence-diagrams.drawio) | Successful checkout, lost reply/restart recovery, Pending cancellation, cash payment/replay |
| States | [05-state-diagrams.drawio](diagrams/05-state-diagrams.drawio) | Order lifecycle, reservation lifecycle, derived payment status |
| Components | [06-component-diagrams.drawio](diagrams/06-component-diagrams.drawio) | Business/data ownership and observability/mail |
| Deployment | [07-deployment-diagram.drawio](diagrams/07-deployment-diagram.drawio) | Actual local Windows/four-process/SQL deployment, optional Docker operations |

In diagrams.net select **File → Open From → Device** and choose a `.drawio` file. Use the bottom page tabs for its other views. Each source contains native editable shapes/connectors, not a flattened picture. If file selection seems unresponsive, use the gallery's **Edit this page in draw.io** link and save a new local file after editing. The owner confirmed the use-case file opens.

SVG companions are readable previews generated from the same layout/model data. After manual draw.io edits, re-export the affected SVG and update its report/gallery preview so source and evidence stay synchronized. Class members are intentionally selected, not a full code dump. Notes distinguish conceptual relationships, physical FKs and state-dependent cardinalities.

## Supporting documents

- [Report overview](report.md): problem, objectives, scope and proposal Section 11 delivery map.
- [Proposal review](proposal-review.md): refinements from the submitted proposal; original DOCX preserved.
- [Use-case specifications](use-cases.md): role matrix, 16 business rules and 14 detailed workflows.
- [Design and database](design-and-database.md): responsibility/collaboration cards, owned tables, keys, constraints, transactions and actual OOP examples.
- [Interface evidence](interface-evidence.md): three implemented MVC screens with synthetic-fixture provenance.
- [Traceability and tests](traceability.md): requirement/model/code/test mapping and 17 representative cases with recorded results.
- [Viva and demonstration](viva-and-demo.md): ten-minute explanation, safe run/stop steps and likely questions.
- [Validation](validation.md): checks performed for these artifacts and exact limits.

## Completion checklist

- [x] Read and assess the proposal against current requirements and code.
- [x] Document actors, scope and detailed use-case specifications.
- [x] Produce all seven requested UML model types in editable draw.io format: 20 readable pages.
- [x] Explain conceptual/design distinctions, physical database ownership and real OOP choices.
- [x] Cover validation, reserve/commit, uncertainty/recovery, cancellation and cash balance behavior.
- [x] Include representative final-interface evidence, test cases and prior results without inventing new runs.
- [x] Prepare setup/source pointers and presentation/viva explanation.
- [x] Review source consistency, schema, references and rendered views; record AT-28's scoped completion.

## Delivery and remaining scope

The academic ZIP contains this OOAD folder, its HTML/Markdown documents, draw.io/SVG diagrams and synthetic screenshots. Extract it fully and open **report.html**. The working application and its setup guide remain the separate minimal Visual Studio source archive. Do not add academic files, legacy binaries, secrets, databases or local render tooling to that minimal app archive.

Markdown source/evidence links outside this folder are repository-relative and need the full repository. The standalone HTML report shows those references as repository paths while keeping its own chapters/images/diagrams local. No source code or secret files are embedded in the academic report.

This completes the agreed proposal-document/model scope, not instructor grading or every project release gate. No extra rubric or required Word/slide format was supplied. The original proposal remains unchanged; actual student contribution allocation and the presentation should reflect what each student genuinely did. Existing cross-Windows recovery/precise IDE checks and later hosting are tracked separately. This documentation does **not** require resending the app archive to your friend.
