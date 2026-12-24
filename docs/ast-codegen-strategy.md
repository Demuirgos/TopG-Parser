# AST Type Emission Strategy

This is the design for the AST-emission half of [ROADMAP.md](../ROADMAP.md) Phase 3:
given a validated `Grammar` (a `Dictionary<string, TreeNode>`), decide exactly what C#
type, if any, each rule produces. The parser-emission half (how each rule is *matched*)
is a separate document — this one is only about shape.

Two things make this tractable:
- Recursive rules are **not** a problem for type emission, even though they are a
  problem for the analyzers and will be a problem for the parser. `record BinaryOperation(IExpression Left, ...)`
  is perfectly valid C# even though `IExpression` is implemented by types that include
  `BinaryOperation` itself — type references are nominal and lazily resolved, so there's
  no analogue of the infinite-loop/cycle-breaking the analyzers need for *values*
  (`FirstOf`, `CalculateSpecificity`). Resolution can be a straightforward memoized
  recursive walk over rule names.
- The grammar DSL already constrains rule names to `char.IsLetter` runs
  ([Parser.cs:261](../MetaParser/SyntaxTree/Parser.cs#L261)), so every rule name is a
  valid C# identifier already (only reserved-keyword collisions like a rule literally
  named `class` need an `@` prefix).

## Step 1 — Classify every rule's shape

Walk each rule's `TreeNode` body (stripping outer `Parentheses` first) and assign it
exactly one of these shapes. The classification is a new pass, not part of codegen
proper, so it can be unit-tested on its own against `RuleShape` output.

| Shape | When | Example from `Program.cs`'s `fullGrammar` |
|---|---|---|
| **Epsilon** | `IsTerminal(node)` and the only reachable atoms are fixed string literals with no `Regex` and no alternative text (i.e. it always matches the exact same substring, usually `''`) | `Empty -> ''` |
| **Alias** | Body is a single bare `<Identifier>` (and not a self-cycle — `AliasAnalyzer` already rejects those) | *(none in the sample grammar, but legal: `Foo -> <Bar>`)* |
| **ListOf(T)** | Body is a single bare `Quantification` over an identifier (`<Rule>+` or `<Rule>*`) with no sibling operands | `Args -> <Arg>+`, `Params -> <Param>+` |
| **Optional(T)** | Top-level `Operator.Or` with exactly two operands where one side resolves (after alias flattening) to an **Epsilon** rule | `(<Args> \| <Empty>)`, `(<Empty> \| <Params>)` |
| **Terminal** | `IsTerminal(node)` and not Epsilon — matches varying text (a regex, or an `Or` of distinct literals) | `Identifier -> /[a-zA-Z]+/`, `Bool -> 'true' \| 'false'`, `Operation -> '%' \| '+' \| ...` |
| **Union** | Top-level `Operator.Or` that isn't an Optional pattern | `Expression -> <FunCall> \| <ParenthesisExpression> \| ...` |
| **Sequence** | Top-level `Operator.And` | `Function -> 'function' & <Identifier> & ...` |

Epsilon, Alias, and ListOf rules never get their own named C# type — they're resolved
by substitution wherever they're referenced (see Step 4). Only Terminal, Union, and
Sequence rules emit an actual type.

## Step 2 — Shared infrastructure, emitted once

```csharp
public interface IAstNode { TextSpan Span { get; } }
public readonly record struct TextSpan(int Start, int Length);
public abstract record Terminal(string Text, TextSpan Span) : IAstNode;
```

Every **Terminal**-shaped rule emits a leaf record, still one named type per rule (for
IntelliSense/readability — callers see `Identifier`, `Number`, `Bool`, not a bag of
raw `Token`s), but always with this exact shape:

```csharp
public sealed record Identifier(string Text, TextSpan Span) : Terminal(Text, Span);
public sealed record Number(string Text, TextSpan Span) : Terminal(Text, Span);
public sealed record Bool(string Text, TextSpan Span) : Terminal(Text, Span);
```

*(Stretch goal, not v1: let a rule opt into a semantic value type, e.g. `Number` → `double`
and `Bool` → `bool`, via a per-rule conversion hook. v1 always captures raw text —
converting `"true"` to `true` or parsing `"3.14"` is better left to the caller than
guessed by the generator.)*

## Step 3 — Union rules → marker interfaces, not base records

A **Union** rule emits an interface, never an abstract record base — because a node can
legitimately need to belong to more than one union (e.g. if some future rule added
`Statement -> ... | <Expression>`, a node already implementing `IExpression` would also
need `IStatement`), and C# records only support single inheritance but unlimited
interfaces.

```csharp
public interface IExpression : IAstNode { }
```

For each alternative in the `Or`:
- **Bare `<Identifier>` referencing another Terminal/Union/Sequence rule** → that rule's
  generated type adds `IExpression` to its interface list. (A Union referencing another
  Union, e.g. `A -> <B> | <C>` where `B` is itself a union, just adds `IExpression` to
  *that* union's interface list too — interfaces compose fine.)
- **Anything else (an inline literal, sequence, or nested structure as an alternative)**
  → **rejected in v1** by a new constraint, not auto-synthesized into an anonymous
  nested type. See Step 5 — this keeps every generated type traceable to exactly one
  named rule, with no anonymous `RuleName_Alt3`-style types.

Applying this to the sample grammar: `Expression`'s seven alternatives are all bare
identifiers, so `FunCall`, `ParenthesisExpression`, `UnaryOperation`, `BinaryOperation`,
`Identifier`, `Number`, and `Bool` each pick up `: IExpression`.

## Step 4 — Sequence rules → records, with reference flattening

A **Sequence** rule emits a record with one property per operand that carries data.
Walk the `&`-joined operands left to right:

- **Literal `'...'` or bare `/.../` operand** → punctuation. Matched by the parser,
  never stored. Dropped entirely, even if quantified (e.g. `','?` in `Arg -> <Identifier> & ','?`).
- **`<Rule>` where `Rule` is Epsilon** → dropped (it never matches anything meaningful).
- **`<Rule>` where `Rule` is Alias or ListOf** → **flattened**: substitute the alias's
  ultimate target type, or `IReadOnlyList<T>` for a ListOf target, directly as the
  property type. No `Args` type is ever emitted; a property of grammar-type `Args`
  becomes C# type `IReadOnlyList<Arg>` at every use site. This is the same flattening
  `AliasAnalyzer`'s cycle check already walks (`Analyze(id.Value)` chases the chain) —
  codegen reuses that walk to get the resolved target instead of just erroring.
- **`<Rule>` where `Rule` is Terminal, Union, or Sequence** → property of that rule's
  generated type, named after the rule.
- **`<Rule>+` / `<Rule>*`** → property of type `IReadOnlyList<T>` (T flattened per above
  if `Rule` is itself Alias/ListOf/Epsilon).
- **`<Rule>?`, or a nested `(<Rule> | <Empty>)` Optional pattern** → property of type `T?`.
- **Name collisions** (the same resolved type appearing more than once in one sequence,
  e.g. `BinaryOperation -> <Expression> & <Operation> & <Expression>`) → disambiguate
  positionally: first occurrence keeps the plain rule name, each subsequent occurrence
  gets a numeric suffix (`Expression`, `Expression2`). This is intentionally unergonomic
  — see Open Questions below for the real fix.

Applying this to the sample grammar:

```csharp
public sealed record Function(Identifier Identifier, IReadOnlyList<Arg>? Args, Block Block) : IAstNode;
public sealed record Arg(Identifier Identifier) : IAstNode;
public sealed record BinaryOperation(IExpression Expression, Operation Operation, IExpression Expression2) : IExpression;
```

(`'function'`, `'('`, `')'` in `Function`; the trailing `','?` in `Arg` — all dropped as
punctuation. `Args`'s `+`-quantified body is flattened straight through the `Optional`
wrapper into `IReadOnlyList<Arg>?`.)

## Step 5 — New constraint: no inline unions buried inside a sequence

`Statement -> (<IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>) & ';'`
is a **Sequence** whose first operand is a parenthesized `Or` of identifiers — not the
Optional-with-`Empty` pattern, so Step 3's "rejected in v1" rule fires. This is a real
grammar change the sample grammar needs before Phase 3 can run on it, not a hypothetical:

```diff
- Statement -> (<IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>) & ';'
+ Statement -> <StatementBody> & ';'
+ StatementBody -> <IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>
```

**Why reject instead of auto-synthesizing a nested type:** the alternative is a type
named something like `Statement_Operand0`, which is both unreadable and unstable across
grammar edits (insert an operand before it and the name shifts). Forcing a pulled-out
rule name keeps every generated type's name chosen by the grammar author, not invented
by the generator. This should be its own small analyzer (Phase 2 add-on item —
`InlineUnionAnalyzer` or similar) so it's caught at grammar-validation time, before
codegen.

### Second suggested fix: distribute the shared operand into each alternative

The diff above isn't the only sound fix — `InlineUnionAnalyzer` should offer a second
one, conditionally. Concatenation distributes over alternation as a language identity:
`(A | B | C) & X ≡ (A & X) | (B & X) | (C & X)`. Applied here, instead of extracting a
new `StatementBody` rule, push `& ';'` into each alternative's *own* body and let
`Statement` collapse to a bare top-level `Or` (a plain **Union**, which Step 3 already
handles with no violation at all):

```diff
- Statement -> (<IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>) & ';'
+ Statement -> <IfStatement> | <ForStatement> | <VarDecl> | <VarAss> | <RetStatement>
- IfStatement -> 'if' & <Expression> & <Block> & 'else' & <Block>
+ IfStatement -> 'if' & <Expression> & <Block> & 'else' & <Block> & ';'
  (… and the same '& \';\'' appended to ForStatement, VarDecl, VarAss, RetStatement)
```

**This is only sound when each alternative being mutated this way is referenced from
nowhere else in the grammar.** If `IfStatement` were ever reused somewhere that doesn't
want a trailing `;`, pushing it into `IfStatement`'s own body would silently change the
grammar at that other use site too — a correctness bug, not a cosmetic one, and one
that wouldn't show up anywhere near the `Statement` rule that triggered the rewrite. So
`InlineUnionAnalyzer` must run a reference-count check first (how many places reference
each alternative, grammar-wide) and only offer this fix for alternatives that come back
as single-reference — `IfStatement`/`ForStatement`/`VarDecl`/`VarAss`/`RetStatement` all
qualify today, since `Statement` is their only caller.

Even when the precondition holds, **this is a suggestion, never an automatic rewrite**:
it's a real design choice, not a mechanical one. "Fold `;` into what an `IfStatement`
*is*" and "keep `IfStatement` reusable and give the trailing `;` its own home at the
`Statement` level" are both legitimate grammars — only the author knows which one they
meant. `InlineUnionAnalyzer`'s error should present both diffs side by side (the
extract-a-rule fix always available, this distribute-the-suffix fix only when the
reference-count check clears it) and let the author pick.

## Step 6 — Root rule gets a named wrapper, not a bare list alias

A bare top-level `ListOf` rule normally flattens away (Step 4), but the grammar's
designated entry point (`Program`, or whatever `--root` names) is the one place a
named wrapper is worth keeping, so the generated parser's public API returns a type,
not a raw `IReadOnlyList<T>`:

```csharp
public sealed record Program(IReadOnlyList<Function> Functions) : IAstNode;
```

## Step 7 — File layout

Emit a small, fixed set of files rather than one per rule, matching the CLI's
`-o <output-dir>` shape from [ROADMAP.md](../ROADMAP.md) Phase 3:

- `Tokens.g.cs` — `IAstNode`, `TextSpan`, `Terminal`.
- `Ast.g.cs` — every Terminal/Union/Sequence record and interface, in rule-declaration
  order.
- `Parser.g.cs` — the parser class (separate design doc, not this one).

## Worked example

Given the relevant slice of `fullGrammar`:

```
Empty -> ''
Identifier -> /[a-zA-Z]+/
Program -> <Function>+
Function -> 'function' & <Identifier> & '(' & (<Args> |  <Empty>) & ')' & <Block>
Args -> <Arg>+
Arg -> <Identifier> & ','?
```

classifies as: `Empty` = Epsilon (no type) · `Identifier` = Terminal · `Program` = root
ListOf (gets a wrapper, Step 6) · `Function` = Sequence · `Args` = ListOf (flattened
away) · `Arg` = Sequence — producing:

```csharp
public sealed record Identifier(string Text, TextSpan Span) : Terminal(Text, Span);
public sealed record Program(IReadOnlyList<Function> Functions) : IAstNode;
public sealed record Function(Identifier Identifier, IReadOnlyList<Arg>? Args, Block Block) : IAstNode;
public sealed record Arg(Identifier Identifier) : IAstNode;
```

## Open questions / explicitly deferred

- **Duplicate-reference naming** (`Expression`/`Expression2` in `BinaryOperation`): the
  real fix is letting the grammar author name operands, e.g. a `<Expression:Left>` /
  `<Expression:Right>` annotation syntax. Not v1 — needs its own DSL change plus a
  `Parser.cs` update, called out here so it isn't lost.
- **Semantic value types** for terminals (`Number` → `double`, `Bool` → `bool`) instead
  of always raw `Text` — deferred, needs a per-rule conversion hook design.
- **Literal operands inside a sequence that aren't pure punctuation** (none in the
  current sample grammar, but e.g. a rule that needs to capture *which* keyword out of
  several matched) — no AST implication under this strategy (literals are always
  dropped); if a future grammar needs to distinguish branches by which literal matched,
  that belongs in the Union-of-alternatives shape, not a captured literal value.
