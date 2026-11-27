# Spec-Driven Development

Every feature, fix or redesign in this repository follows the same lifecycle. Nothing is specified or built until its plan is approved, and nothing is called done until its acceptance criteria are checked.

## Lifecycle

| # | Phase | Document | Purpose | Exit |
|---|-------|----------|---------|------|
| 1 | Study | `study.md` | Understand the problem: evidence, current state, root causes, options with trade-offs, recommendation. | Findings written up |
| 2 | Plan | `plan.md` | Proposed scope (in / out), approach, phases, risks, effort, decisions the owner must make. | **Gate A: Approval** |
| 3 | Spec | `spec.md` | Technical specification: design, components, interfaces, data, threading, error handling, test strategy. The *how*. | Spec complete |
| 4 | PRD | `prd.md` | Product requirements: user stories, numbered requirements (FR-x, NFR-x) with acceptance criteria, traced to spec sections, release criteria. The *what*, and how we know it's done. | **Gate B: Ready for development** |
| 5 | Tasks | `tasks.md` | Work breakdown: task IDs (T-xx), each linked to requirements, with done criteria and how it is verified. | Tasks agreed |
| 6 | Develop & track | `TRACKING.md`, `tasks.md` | Implement task by task; update status as work moves; commits reference IDs. | All tasks done |
| 7 | Verify & close | `tasks.md` (verification section) | Check every acceptance criterion, update the user guide, record results. | **Gate C: Acceptance** |

### Gates

- **Gate A — Approval.** The owner reviews the study and plan and approves, rejects or asks for changes. Approval is recorded in the plan's *Approval* block (who, date, decisions taken). No spec, PRD, tasks or production code before this gate.
- **Gate B — Ready for development.** Spec and PRD are reviewed together; every requirement is traceable to the spec and testable. This is a completeness check, not a second approval. If the spec stays inside the approved plan, development starts. If it changes the approved scope or a decision, the plan goes back to Gate A.
- **Gate C — Acceptance.** Every acceptance criterion in the PRD is checked and the result recorded. Only then is the feature *Done*.

Investigation spikes (throwaway code to answer a question in a study) are allowed before Gate A; they are never merged.

## Statuses

`Study` → `Plan` → `Awaiting approval` → `Approved` → `Spec` → `PRD` → `Ready` → `In progress` → `Verifying` → `Done`

Side states: `On hold`, `Rejected`, `Proposed` (registered in a roadmap, study not started).

## Rules

1. **One folder per feature:** `specs/F###-short-name/`, numbered in order of registration. Templates live in [`_templates/`](_templates/).
2. **Tracking is the single source of truth:** [`TRACKING.md`](TRACKING.md) is updated at every status change, with the date.
3. **Traceability:** each task names the requirement(s) it satisfies; each requirement names the spec section that delivers it.
4. **Commits reference IDs:** for example `F001 T-03: root the snap7 event callback`.
5. **Changing an approved plan:** record it in the plan's *Change log*. If the scope grows or a decision changes, the plan goes back through Gate A.
6. **Decisions are explicit:** open questions are listed as `D#` items in the plan, each with options and a recommendation, and resolved at Gate A.
7. **Verification is recorded, not assumed:** if something could not be verified (for example, a build that couldn't run), say so in the verification section.

## Layout

```
specs/
├── README.md              # this process
├── TRACKING.md            # feature register and status board
├── _templates/            # study, plan, spec, prd, tasks
└── F###-short-name/
    ├── study.md
    ├── plan.md
    ├── spec.md            # after Gate A
    ├── prd.md             # after Gate A
    └── tasks.md           # after Gate A
```
