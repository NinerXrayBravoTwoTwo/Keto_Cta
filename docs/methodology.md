# Development Methodology

This is a scientific research tool, not a typical mass-production business project, and it requires substantially more mathematical rigor and research. The underlying mathematics is well-documented and has been in use since before the 1960s, alongside newer statistical measures and visualization modes such as stacked regressions and stereo-regression displays.

Data mining and data dredging here are neither unique nor random processes. They are systematic research tools that exhaustively search the dataset under study for interesting *X predicts Y* relationships, expressed as `Y vs. X` (dependent vs. independent, or dependent vs. regressor).

To keep that rigor practical, this repository uses a formal-methods-inspired workflow made possible by AI: the human specifies the design and verifies the results; the AI implements the code. Formal specification used to be too slow for solo or small-team research software. With AI handling the implementation legwork, writing the math down precisely first—and verifying it before touching code—becomes the fastest way to get reliable software.

## 1. Design before code

Before any bot writes code, Jill writes a design document that specifies the math precisely. Each design document lays out:

- The mathematical approach and exact definitions.
- The options considered.
- The chosen approach and the rationale behind it.

Implementation follows the design, not the other way around.

## 2. Verification gates

Every step has a verification gate before moving on:

- Bots must verify that the math is correct—by deriving or cross-checking it—before writing implementation code.
- Build and run the test suite before claiming anything works.
- State plainly when something is untested. Never paper over a gap or guess that a build passes.

## 3. One change per topic

Keep each branch focused on a single topic. Only trivial, directly related edits on the same topic belong together in one branch.

## 4. Transparency

Everything stays open: change history, design decisions, and errors alike.

- Default to GitHub compare URLs (`master...branch`), not pull requests, unless Jill asks for a PR.
- Never merge, publish, or push to `master`. Jill reviews and merges to `master` herself.

## 5. Delete obsolete code

Delete obsolete code instead of archiving it, commenting it out, or stashing copies in backup folders. Old versions live in git history.

## 6. Git identity

Commits use Jill's git identity:

`Jillian England, @Firefox_Xb9r - Citizen Jill`

## 7. Working shorthand

`"Check"` from Jill means `"understood."`
