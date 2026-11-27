# F### — <Feature name>: Technical Specification

| | |
|---|---|
| Status | Spec |
| Plan | [plan.md](plan.md) (approved YYYY-MM-DD) |
| Date | YYYY-MM-DD |

## 1. Overview
What is being built, in one paragraph, and how it fits the existing system.

## 2. Architecture
Components and their responsibilities; a diagram if it helps.

## 3. Detailed design
One subsection per component (S-1, S-2, …): responsibilities, public interface, behaviour, edge cases. PRD requirements reference these IDs.

## 4. Data
Models, persistence, schema changes and migration.

## 5. Threading and concurrency
Which threads touch what, locks, ordering rules, what must never block.

## 6. Error handling and logging
What can fail, how it is detected, reported, logged and recovered.

## 7. Configuration
New settings, defaults, where they are stored.

## 8. Compatibility and migration
Effect on existing data, users and the other projects.

## 9. Test strategy
Unit, integration and manual tests; what each covers.

## 10. Alternatives considered
Designs rejected during specification and why.
