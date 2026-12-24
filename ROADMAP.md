# TopG-Parser Roadmap

Status snapshot as of 2026-12-24. The project today is a **grammar-definition
parser + static analyzer pipeline**: it reads an EBNF-like DSL (`Rule -> 'lit' & <Other>+`)
into a `Grammar` AST, then runs a chain of analyzers (`AnalyzerDispatcher`) that catch
undefined references, pure aliases, left recursion, and First-Set conflicts between
`|` alternatives. There is no component yet that turns a validated grammar into
anything runnable — that's the biggest gap before this is a "parser generator" rather
than a "grammar linter".

**End goal (confirmed):** given a grammar file, generate C# source code — AST record
types for every rule plus a recursive-descent `Parser` class that builds those records
from input text. Delivery is a **CLI tool first** (`metaparser gen grammar.mp -o ./out`,
emitting plain `.cs` files to check in and extend by hand), with a thin Roslyn
incremental-source-generator wrapper around the same generation logic as a later,
optional step. The parser strategy is **recursive descent with backtracking (PEG-style
ordered choice)** — `|` tries alternatives in declaration order and takes the first
that succeeds, matching the specificity heuristic `FirstSetAnalyzer` already leans on,
rather than strict table-driven LL(1) dispatch.

## Phase 0 — Fix what's already broken or half-done
These are correctness bugs in checked-in or in-flight code, not new features.

- [x] **Fix `LeftRecursionAnalyzer` silently missing real left recursion — done.**
  `BuildLeftDependencyGraph` looped over a rule's dependency list with "if the
  dependency's definition is nullable, check the next one too; otherwise stop" — logic
  that's only valid for a sequential `&`-chain (operand *i+1* is reachable in leftmost
  position only if operand *i* could be skipped). The dependency list for a rule whose
  body is a top-level `|` contains **every** alternative unconditionally (each one is an
  independent leftmost start, with no sequential gating), but the loop applied the same
  "stop at first non-nullable" rule to it regardless. Concretely, `Expression`'s
  dependency list is `[FunCall, ParenthesisExpression, UnaryOperation, BinaryOperation,
  Identifier, Number, Bool]`; `FunCall` (index 0) isn't nullable, so the loop registered
  it and **stopped**, never examining `BinaryOperation` at index 3 — silently missing
  that `Expression -> BinaryOperation -> Expression` is genuine immediate left recursion
  (confirmed: running the analyzer against `fullGrammar` before the fix reported no
  error at all; after the fix it correctly reports `Left recursion found: Expression,
  Path: FunCall -> Expression -> BinaryOperation -> Expression`). Fix: the dependency
  list is already fully gated by `ExtractReferences`, so `BuildLeftDependencyGraph` just
  registers an edge for every entry — no further nullability check is needed or correct.
  **Why:** this is the analyzer Phase 3 hard-requires to pass before codegen runs; a
  grammar it wrongly clears would generate a recursive-descent parser that overflows the
  stack on any input reaching that rule, not just malformed input.
- [x] **Fix `IsNullable`'s `Identifier` case — done.** [SyntaxNodeExt.cs:48](MetaParser/Analyzers/SyntaxNodeExt.cs#L48)
  had `case Identifier id: result = InnerLoop(id);` — recursing on the identifier *atom*
  itself instead of looking up the rule it references. Since the enclosing `InnerLoop`
  seeds `cache[node] = false` before descending into any node, and `id` here is the same
  object already seeded, this immediately hit that cache entry and returned `false` —
  meaning `IsNullable` silently returned `false` for *every* identifier reference,
  regardless of whether the referenced rule was actually nullable. Fixed to recurse into
  `context.Grammar.Rules[id.Value]` instead.
  **Why:** this quietly broke nullability for the one case that matters most — a bare
  `<Rule>` reference — in every consumer (`LeftRecursionAnalyzer`'s sequential gating,
  `FirstSetAnalyzer.FirstOf`'s `&`-chain traversal, and the new nullable-quantifier
  analyzer below, which initially failed to flag `X -> <Empty>*` at all until this was
  fixed).
- [x] **Add a severity model to `SyntaxAnalyzerError` — done.** Added
  `AnalyzerSeverity { Warning, Error }`; `SyntaxAnalyzerError.Severity` defaults to
  `Error` (every pre-existing error type is unaffected). `AnalyzerDispatcher` now runs
  every analyzer group and collects all results, but only **stops** the pipeline early
  when a group contains an `Error`-severity result (a group with only `Warning`s doesn't
  block later groups from running). `CompoundError` aggregates severity as `Error` if
  any child is `Error`, else `Warning`.
  **Why:** not every grammar hazard is equally fatal. Left recursion genuinely can't be
  worked around in naive recursive descent — no amount of cleverness in the *generated*
  parser fixes a call that recurses before consuming input — so it must stay a hard
  `Error` that blocks codegen. A nullable-quantifier loop (`<Rule>*` where `Rule` can
  match empty) is different: the *generated parser* can defend itself at runtime (stop
  the loop the moment an iteration consumes nothing) without the grammar needing to
  change at all, so disallowing it outright would be overreach — flagging it as a
  `Warning` (loop still only ever runs once productively, almost certainly not what was
  intended) without blocking generation is the honest signal. Also fixes the pre-existing
  gating bug where a single group finding anything at all — even in principle a
  warning — would stop every later analyzer group from running, including ones checking
  for actual blocking errors.
- [ ] **Re-enable or delete `RecursionAnalyzer`.** [AnalyzerDispatcher.cs:24](MetaParser/Analyzers/AnalyzerDispatcher.cs#L24)
  filters out every analyzer with `AnalyzerOrder < 0`, which silently drops
  `RecursionAnalyzer` (order `-1`). As written, `RecursionAnalyzer` flags *any* cycle in
  the reference graph as an error, including ordinary right-recursion that every
  non-trivial grammar needs (e.g. `Program -> <Function>+`, `Function -> ... & <Program>`).
  It's dead code that would break every useful grammar if it ever ran.
  **Why:** either it's superseded by `LeftRecursionAnalyzer` and should be deleted, or it
  was meant to catch something `LeftRecursionAnalyzer` doesn't (e.g. unbounded indirect
  recursion with no base case) and needs its condition narrowed. Leaving it as unreachable
  dead code is the worst of both — decide and act.
- [ ] **Finish `DirectRecursionAnalyzer` / `DirectRecursiveRuleError`.** Both files exist
  as empty stubs (not implementing `ISyntaxAnalyzer`, no `[AnalyzerOrder]`), so they're
  invisible to the dispatcher. Clarify what "direct" recursion means here vs. what
  `AliasAnalyzer` (pure `A -> <B>` chains) and `LeftRecursionAnalyzer` (left-recursive
  through nullable prefixes) already cover — likely the missing case is a rule whose
  body directly contains itself without going through aliasing or needing the
  nullable-prefix logic (e.g. `A -> <A> & 'x'` with no base case at all).
  **Why:** it's the one analyzer you started and didn't land; finishing it closes out
  the current uncommitted change set cleanly instead of leaving two dangling files.
- [ ] **Fix whitespace-stripping in `ParseGrammer`.** [Parser.cs:308](MetaParser/SyntaxTree/Parser.cs#L308)
  does `line.Replace(" ", "")` on every line before parsing, which corrupts any string
  literal or regex atom that legitimately contains a space (e.g. a rule for a keyword
  with a space, or `/[a-z ]+/`).
  **Why:** this silently mangles grammars rather than failing loudly — a correctness
  bug that's easy to trip over the moment someone writes a grammar with spaces inside
  a literal.
- [ ] **Add escape handling to `ParseString`/`ParseRegex`.** The sample grammar in
  `Program.cs` writes `'\''` intending an escaped single quote, but `ParseString`
  ([Parser.cs:39](MetaParser/SyntaxTree/Parser.cs#L39)) has no escape logic — it just
  stops at the next raw `'`, so the literal it actually captures is the two characters
  `\` and nothing else (and the following `'` closes it incorrectly).
  **Why:** without escaping, no grammar can express a literal containing its own
  delimiter, which the toy-language example already needs (a `String` rule for quoted
  strings).

## Phase 1 — Harden the grammar DSL parser
- [ ] Carry source position (line/column or offset) through `Parser.cs` into every
  `TreeNode`, and through into `SyntaxAnalyzerError` messages.
  **Why:** every analyzer error currently names a *rule*, never a *location* in the
  original grammar text — fine for a 5-line demo, painful once grammars grow past a
  screenful.
- [ ] Support rule definitions spanning multiple lines / multiple rules per statement
  block, and comments in the DSL.
  **Why:** `ParseGrammer` treats each newline-split line as exactly one definition
  ([Parser.cs:313](MetaParser/SyntaxTree/Parser.cs#L313)); any real grammar will want to
  wrap long alternations across lines or annotate rules.
- [ ] Detect and report duplicate rule definitions instead of silently discarding them.
  `Grammar.TryAdd` ([SyntaxTree.cs:43](MetaParser/SyntaxTree/SyntaxTree.cs#L43)) just
  returns `false` and `ParseGrammer` ignores the result.
  **Why:** a typo'd duplicate rule name currently fails silently with no feedback —
  exactly the class of bug static analysis is supposed to catch.

## Phase 2 — Round out the analyzer suite
- [x] **Nullable-quantifier / infinite-loop analyzer — done.** Added
  `NullableQuantifierAnalyzer`, which walks each rule's structure for a `Quantification`
  (`*`/`+`) whose operand `IsNullable`, and reports a `NonProductiveLoopError`
  (`Warning` severity — see the severity-model entry in Phase 0; verified against a
  scratch `Loop -> <Empty>*` grammar, and confirmed *not* to false-positive on anything
  in `fullGrammar`, which has no such construct today).
  **Why:** this is the kind of bug that only shows up once Phase 3 (an actual runtime
  parser) exists and hangs — much cheaper to catch statically first, which is exactly
  the pattern the existing analyzers already follow. It's a `Warning`, not a blocking
  `Error`, because unlike left recursion the generated parser *can* defend itself at
  runtime (stop the loop once an iteration consumes nothing) — see Phase 0.
- [ ] Document the conflict semantics `FirstSetAnalyzer` implements, now that the
  parser strategy is decided. `ConflictExists` ([FistSetAnalyzer.cs:131](MetaParser/Analyzers/FistSetAnalyzer.cs#L131))
  uses a hand-rolled "specificity" heuristic to decide whether overlapping First-Sets
  between `|` alternatives are acceptable — this is exactly PEG-style ordered choice
  (first alternative that matches wins), which is now the confirmed semantics for the
  generated parser itself (see Phase 3), so the heuristic's job is to flag only the
  cases where ordered choice would silently pick the *wrong* alternative (the less
  specific one shadowing a more specific one later in the list).
  **Why:** this is a real design decision that now has a concrete reason to exist
  (it has to agree with how the generated parser actually resolves `|`) — worth a short
  doc comment stating that explicitly so Phase 3's codegen and this analyzer can't drift
  apart silently.
- [ ] Rename the misspelled `FistSetAnalyzer` → `FirstSetAnalyzer` (and its file) while
  touching this area.
  **Why:** purely cosmetic, but cheap to fix while the file is already open for Phase 2
  work, and it shows up in every stack trace / error message path.
- [ ] **`InlineUnionAnalyzer`** (new, driven by the AST strategy): reject a `|` that
  appears nested inside a `Sequence` operand unless it's the two-alternative
  optional-with-`Empty` pattern (`(<X> | <Empty>)`) — anything else must be its own
  named rule. Concretely, the sample grammar's
  `Statement -> (<IfStatement> | ... | <RetStatement>) & ';'` currently violates this.
  Offer **two** suggested fixes, never auto-applied: (1) extract the inline `|` into its
  own named rule (`StatementBody`), always available; (2) distribute the shared operand
  into each alternative's own body instead (`IfStatement -> ... & ';'`, etc.), offered
  only when a reference-count check confirms every alternative being mutated is used
  nowhere else in the grammar — unsound otherwise, since it would silently change the
  grammar at any other use site. See
  [docs/ast-codegen-strategy.md](docs/ast-codegen-strategy.md) Step 5 for the full
  reasoning on both, including why (2) stays a suggestion rather than an automatic
  rewrite even when the precondition holds (it's a real design choice about what the
  mutated rule *means*, not a mechanical transformation).
  **Why:** without this constraint, codegen would have to invent anonymous nested type
  names (`Statement_Operand0`) that shift when the grammar is edited; catching it as a
  grammar-validation error with concrete, reviewable fixes is much better than codegen
  silently doing something unstable.

## Phase 3 — Build the C# code generator (the missing core feature)
This is the actual point of the project: given a validated `Grammar`, emit C# source —
AST types plus a parser that builds them — not just a clean bill of health from the
analyzers.

- [x] **AST type emission — strategy decided**, see [docs/ast-codegen-strategy.md](docs/ast-codegen-strategy.md).
  Summary: every rule is classified as Epsilon/Alias/ListOf (no type — flattened at
  reference sites), Terminal (leaf record wrapping raw text), Union (marker interface,
  not a base record, since a node may belong to more than one union), or Sequence
  (record with one property per non-punctuation operand; `?`/`*`/`+` → `T?`/`IReadOnlyList<T>`).
  Implementation still TODO — the strategy doc also identifies a required grammar fix
  (`Statement`'s inline `|` needs pulling into its own rule) and a new analyzer to catch
  that case generally (added to Phase 2 below).
  **Why:** this is the "AST" half of the ask — a one-to-one, inspectable C# type per
  rule, generated once from the grammar instead of hand-written and kept in sync by hand.
- [ ] **Parser class emission.** Emit one method per rule, each implementing PEG-style
  recursive descent with backtracking over that rule's `Operation`/`Quantification`/
  `Parentheses`/`Atom` structure:
  - `&` (`Operator.And`) → parse each operand in sequence, failing (and resetting
    position) if any operand fails.
  - `|` (`Operator.Or`) → try each operand **in declaration order**, take the first
    that succeeds; this is the PEG ordered-choice behavior `FirstSetAnalyzer`'s
    specificity heuristic is designed to validate against (Phase 2).
  - `*`/`+`/`?` → loop/optionally-try the operand, same backtracking rules — and every
    generated loop must check that each iteration actually advanced the cursor, stopping
    otherwise. This is what makes a `NonProductiveLoopError` (Phase 2) survive as a
    `Warning` rather than a hard block: the grammar doesn't have to change, the
    generated loop just can't be a bare `while (TryParse(...))`.
  - `'literal'` / `/regex/` atoms → direct text/regex match against the input cursor.
  - `<Identifier>` atoms → call the generated method for that rule.
  - **Why:** this is the "parser" half of the ask — hand-rolled recursive descent is
    exactly what you'd write by hand for this grammar shape, just generated instead.
- [ ] **CLI subcommand to drive it.** `metaparser gen <grammar-file> -o <output-dir>
  [--namespace X]` — parse the grammar, run `AnalyzerDispatcher` first (see below), then
  write the generated AST + parser `.cs` files to disk.
  **Why:** this *is* the CLI deliverable agreed on — plain, checked-in, editable `.cs`
  files — and it reuses the existing `Parser.ParseGrammer` + `AnalyzerDispatcher`
  pipeline as the front half of the same tool, rather than being a separate feature.
- [ ] Wire `AnalyzerDispatcher`'s result into codegen as a hard precondition — refuse to
  generate a parser when the result's `Severity` is `Error` (left recursion, undefined
  references, alias cycles, First-Set conflicts); proceed — printing them — when it's
  only `Warning`s (currently just `NonProductiveLoopError`).
  **Why:** the existing analyzers only have value if they gate the thing they're meant
  to protect; a left-recursive or First-Set-conflicted grammar would generate C# that
  infinite-loops or silently mis-parses. Gating on severity rather than "any result at
  all" is what lets a nullable-quantifier warning through without blocking otherwise-fine
  grammars (see Phase 0's severity-model entry).

## Phase 3b — Roslyn incremental source generator (stretch, after Phase 3 ships)
- [ ] Wrap the same AST-type-emission and parser-emission logic from Phase 3 in an
  `IIncrementalGenerator` that reads the grammar from an `AdditionalFiles` MSBuild item
  (or an attribute pointing at a resource) and generates the AST + parser in-memory at
  compile time, so there's no generated `.cs` to check in or let go stale.
  **Why:** agreed to build the CLI first since it *is* the hard work (grammar → AST
  types → parser code as strings); the source generator is a thin alternative front-end
  for the same generation logic once that logic is proven out via the CLI, for projects
  that want the grammar to stay the single source of truth instead of a generated
  snapshot.

## Phase 4 — Developer experience
- [ ] Add a `README.md` documenting the DSL syntax (`&`, `|`, `?`/`*`/`+`, `'...'` literal,
  `/.../` regex, `<Name>` reference), the `metaparser gen` CLI usage from Phase 3, and
  what the generated AST/parser shape looks like for a small example grammar.
  **Why:** there's currently no documentation anywhere of what the grammar syntax means
  — it's only recoverable by reading `Parser.cs` and the commented-out grammar sketch at
  the top of [SyntaxTree.cs:12](MetaParser/SyntaxTree/SyntaxTree.cs#L12) — and once Phase 3
  exists, "what C# do I actually get out of this" needs an answer too.

## Phase 5 — Tests
- [ ] Add a test project (xUnit/NUnit) covering: `Parser.ParseGrammer` round-tripping
  each DSL construct, one test per analyzer for both the "clean" and "flagged" case,
  and — once Phase 3 lands — **golden codegen tests**: for a handful of small grammars,
  run `metaparser gen`, compile the emitted `.cs` in-memory (or via a generated test
  project), feed it sample input strings, and assert on the resulting AST shape. Include
  at least one grammar that's intentionally a bit of the toy language already in
  `Program.cs` (functions, blocks, expressions) as the realistic end-to-end case.
  **Why:** there are currently zero automated tests, and several of the bugs above
  (whitespace-stripping, escape handling, the disabled `RecursionAnalyzer`) are exactly
  the kind of regression a small test suite would have caught immediately; once Phase 3
  exists, the thing most worth pinning down is "does the generated parser actually
  parse correctly," which only a compile-and-run test can verify.

---

**Suggested order:** Phase 0 first (it's mostly finishing/fixing work already in
progress on disk), then Phase 5 partially in parallel — write tests *as* Phase 0/1 bugs
get fixed, so each fix is pinned down. Phase 2's nullable-quantifier analyzer is worth
doing just before Phase 3, since Phase 3 is exactly where that bug would otherwise
surface as a generated parser that infinite-loops. Phase 3 (CLI codegen) is the
project's actual deliverable; Phase 3b (source generator) and Phase 4 (docs) follow
once it's working end-to-end on at least the toy-language grammar.
