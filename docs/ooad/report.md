# CZone Computer Store Management System

## Object-Oriented Analysis and Design — course 120751

**Institution:** Karachi Institute of Economics and Technology (KIET). **Students:** Syed Muhammad Nihal Raza (66044); Muhammad Affan Mirza (66019). **Original proposal:** 26 October 2026. **Final model review:** 9 November 2026. **Implementation baseline:** `a7601c0` with documentation-only additions.

## Problem and objectives

CZone began as a legacy WinForms computer-store application. The migration provides a browser-based staff workspace for catalog management, stock, sales, cash payments, receipts and reports. The legacy source remains a reference. Its original database is unavailable; the web application uses newly defined service-owned schemas, migrations and synthetic demonstration data rather than claiming a recovered legacy database.

The objectives are to assign clear object/service responsibilities, preserve stock and money invariants under concurrent activity, control staff access, retain understandable sales history, and provide an application that can be demonstrated from Visual Studio. OOAD models explain the implemented system and its tradeoffs. They were reconciled after implementation; no claim is made that this final model set preceded all coding.

## Scope and approach

The scope is one computer store with Admin, InventoryManager and Cashier roles. Customers provide purchase/contact information but have no self-service portal. Included workflows cover accounts, catalog/images, stock corrections, checkout, pending cancellation, cash balances, receipts, reports and audit views. Payment gateways, suppliers, multiple branches, refunds and public hosting are outside the current modeled scope.

The implementation uses ASP.NET Core MVC with Bootstrap and separate Identity, Inventory and Orders APIs. Each API owns its SQL database; the four processes run on one Windows workstation for the current deployment. Orders and Inventory coordinate over authenticated HTTP using durable intent and reservation states. They do not share a cross-database transaction or foreign keys.

## Deliverables from proposal Section 11

| Deliverable | Completed material |
| --- | --- |
| Requirements and use-case specifications | use-cases.md: stakeholders, role matrix, 16 business rules, 14 detailed use cases and quality requirements |
| UML diagrams | Seven editable draw.io files, 20 pages and SVG companions; diagrams.html provides offline viewing and direct editor links |
| Database design | design-and-database.md: owned tables, keys, constraints, multiplicities, transaction boundaries and normalization/snapshot tradeoffs; migrations remain executable authority |
| Interface prototypes | interface-evidence.md: representative implemented Razor/Bootstrap screens and explanations; labeled final interface evidence, not retroactively claimed early prototypes |
| Working system source | Existing CZone.sln, src/ and scripts/ in the repository or separately delivered minimal Visual Studio source archive; no application changes for this report |
| Test cases and results | traceability.md: requirements-to-models-to-code-to-tests matrix and 17 representative cases, with existing recorded outcomes and limits |
| Setup guide | Existing START-HERE.md and docs/visual-studio.md, plus the self-contained guide in the minimal source archive; demonstration steps in viva-and-demo.md |
| Presentation explanation | viva-and-demo.md: ten-minute walkthrough, actual OOP examples, likely questions and honest limitations |

## Reading order

Read [proposal-review.md](proposal-review.md) for refinements, [use-cases.md](use-cases.md) for requirements, [design-and-database.md](design-and-database.md) for responsibilities/data, then [the diagram gallery](diagrams.html). Follow with [interface evidence](interface-evidence.md), [traceability](traceability.md), [validation](validation.md) and [viva notes](viva-and-demo.md). The browser report includes these chapters and all diagram previews; the Markdown files remain editable text sources.

## Key design conclusions

Customer details are order snapshots, staff roles are permissions, and completed sale terms are preserved independently of the catalog. Stock and cash changes use local transactional guarantees. Durable order intent makes restart recovery possible without assuming that an unanswered remote call failed. Payment status is derived separately from order and reservation state.

The proposal's requested model and explanatory-document scope is covered by this package. Instructor acceptance, actual presentation performance and any additional marking template remain external decisions. This OOAD review does not close the separate release, cloud-deployment or cross-Windows recovery checks recorded in the project roadmap.
