# C# style guide

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in another rule file.

`.editorconfig` and `.globalconfig` configure most of the coding style. The editor and the build both enforce it, and every style warning is an error.

The rules below are the ones those files cannot express.

## One type per file

Every type goes in its own file, delegates included.

## File names

- Non-generic types: `TypeName.cs`.
- Generic types: ``TypeName`{N}.cs``, where `{N}` is the generic type arity. Example: `Foo<T, U>` goes in `Foo`2.cs`.
- Embedded types: `OuterTypeName.InnerTypeName.cs`.
- Generic embedded types: ``OuterTypeName.InnerTypeName`{N}.cs``, ``OuterTypeName`{M}.InnerTypeName`{N}.cs``.

## Modern C# features

Use the latest C# features. Among them:

- Collection expressions
- `field` keyword
- Primary constructors
- Extension blocks
- Pattern matching (see below)

The same holds for a feature of the BCL, of a library, or of a tool such as the test framework. Use a feature when it saves code or makes the code clearer. That the existing code does not use the feature is not a convention against it. A feature is forbidden only when a rule file says so.

## Pattern matching

Prefer pattern matching over an equivalent chain of comparisons, type checks, and casts. A pattern states the shape of the data. A chain of checks makes the reader reassemble it. In particular:

- List patterns over count checks + indexed comparisons:

  ```csharp
  // This is wrong
  var isPinPath = propertyPath.Count == 2 && propertyPath[0] == PropertyName && propertyPath[1] == PackageId;

  // This is correct
  var isPinPath = propertyPath is [PropertyName, PackageId];
  ```

- `is T x` over `as` + null check, and over `is` check + cast.
- Property patterns over chains of dotted comparisons: `result is { ExitCode: 0, StandardError.Length: 0 }`.
- `is null` / `is not null` over `== null` / `!= null`.
- Switch expressions over `if`/`else if` chains or switch statements whose branches produce a value.

Semantic differences to keep in mind when converting:

- List, property, and recursive patterns imply a null test. `propertyPath is [PropertyName, PackageId]` is `false` when `propertyPath` is null, where `propertyPath.Count == 2` would throw. That is usually an improvement, but it is a behavior change, not a pure rewrite.
- Constant patterns never use the type's `==` operator. A non-null constant compares with `Equals`. `null` is a plain reference test, or a `HasValue` check for a nullable value type. With `float` and `double` the pattern is what you want: `x is double.NaN` matches NaN, while `x == double.NaN` is always `false`. Exception: when a type overloads `==` so that `x == null` and `x is null` disagree, keep the operator form.

## The null-forgiving operator

Do not write the null-forgiving operator, `!`. The operator tells the compiler that a value is not null, and the compiler stops checking it. The fact behind the operator then lives in no type, and a reader has to rebuild it from code elsewhere. `Nullable.Extended.Analyzer` reports every operator as NX0001 to NX0004, and every warning is an error here.

Remove the cause of the operator instead. Try these fixes in order:

1. Let a type state the fact. Make the member non-nullable, or return a type that carries the non-null value next to the rest. A method that filters items on a nullable member returns each item with its non-null value.
2. Keep a value the code built. Do not read it back through a nullable API.
3. Write a check that flow analysis follows: a pattern such as `is { } value` or `is JsonObject obj`, or a call to a `[NotNullWhen]` method inside the condition. Flow analysis does not follow a `bool` local that records the outcome of a check.
4. When no type and no check removes the operator, check the value at run time with `SelfCheck`. "Checks with `SelfCheck`" below says how.

Do not suppress the analyzer with its justification comment, a `// !` line above the statement. The comment states the fact where no tool checks it. `SelfCheck` checks it every time the code runs.

### Checks with `SelfCheck`

`SelfCheck` is a class of [Louis](https://github.com/Tenacom/Louis), in the `Louis.Diagnostics` namespace. Its methods throw an `InternalErrorException` when a check fails, in a Debug build and in a Release build alike. After the call, the compiler knows that the value is not null.

Two of its methods serve here:

- `SelfCheck.EnsureNotNull` returns the value it checks. Wrap an expression in it, such as a method call, and store the result.
- `SelfCheck.Ensure` checks a condition. Use it for a field, for a property, and for the result of an awaited assertion.

```csharp
var directory = SelfCheck.EnsureNotNull(Path.GetDirectoryName(path), $"'{path}' has no parent directory.");

SelfCheck.Ensure(entry.Version is not null, $"The entry of {entry.PackageId} has no version.");
```

The message becomes the message of the exception, so its reader is looking at a failed check. State what is wrong, as the two examples do. Do not say why the value cannot be null.

#### In a project without Louis

A project may have no reference to Louis. Suggest the reference to me when the project can have one.

Some projects cannot. A source generator is an example, because the compiler loads its DLL from the package that contains it. When that package does not contain `Louis.dll` too, the generator fails with CS8785 in the projects that use it.

In such a project, write `Debug.Assert(value is not null, "<reason>")`. Store the value in a local first, when it has none. The message says why the value cannot be null, because the reader meets it in the code. `Debug.Assert` checks nothing in a Release build.

### In tests

A test checks the null with the test framework, so that a null fails the test instead of throwing:

- `await Assert.That(value).IsNotNull()` returns the value, non-null.
- A comparison through `?.` fails on a null: `await Assert.That(slash["type"]?.GetValue<string>()).IsEqualTo("string")`.
- A test that asserts a value reached through `?.` is null first asserts the parent non-null. Otherwise a missing parent passes the test.
- Chain `WithMessage` or `WithMessageContaining` onto `Throws<T>()`, instead of reading `Message` from the exception it returns.
- To read another member of the exception, use `Assert.Throws<T>(Action)` for a synchronous act, which returns the exception non-null. After an awaited `Throws<T>()`, write `SelfCheck.Ensure(exception is not null, "The Throws assertion returned no exception.")`.

A synchronous helper cannot await an assertion. When the null comes from the code under test, the helper throws `InvalidOperationException`. When the fact does not depend on the code under test, such as `Path.GetDirectoryName` of a file path, the helper uses `SelfCheck`. The type of the exception then tells a defect of the test from a defect of the code under test.

In a test project without Louis, never use `Debug.Assert` for a null that comes from the code under test. A failed `Debug.Assert` ends the test process through `Environment.FailFast`, and the remaining tests do not run.

One case keeps the operator. When a test passes `null!` or `default!` on purpose, as the input under test, put this comment on the line above the statement:

```csharp
// ! Null on purpose: testing null detection
static GitignorePattern? Act() => GitignorePattern.TryParse(null!);
```

Use this text and no other, so that a search finds every such input.

## Partial classes

When a class exceeds 500 lines of code, or has nested types, split it into partial class files.

The main file, the one with the class declaration, is named `TypeName.cs`. The other files are named:

- `TypeName.NestedTypeName.cs` for nested types.
- `TypeName-MethodName.cs` for a file that contains all the overloads of a method.
- `TypeName-maxThreeWordDescription.cs` for a file that contains code related to a specific aspect.
- `SomeFunctionalityExtensions-ExtendedType.cs` for the extension block for `ExtendedType`, in an extension class that extends several types. See "Extension classes" below.

Use the generic type rule "TypeName`{N}" for both outer and nested generic types.

Class modifiers, such as access, `static`, and `abstract`, go in the main file only.

`xml-comments.md` says where the XML comment of the class goes.

When a class splits cleanly into two or more files, the main class block may be empty. A class with three methods of a dozen overloads each is an example.

## Member ordering

StyleCop's SA1204 and its siblings already bucket members by access and staticness. Within a single bucket, order by the call graph. A method that calls another goes above the methods it calls.

The reader then meets the high-level method first and reads down into its callees. No analyzer enforces this order. Apply it when adding methods and when reorganizing existing ones.

- The rule applies only within a bucket. SA1204 still wins across buckets: private static members stay before private instance ones, and so on.
- When adding a helper, put it below its caller, never above.
- Peer methods are methods called by the same parent, neither calling the other. Order them as the parent calls them. That order is secondary to caller-before-callee.

## Extension blocks

Declare every extension member in an extension block. "Classic extension methods" below holds the one exception.

- Name the receiver parameter `@this`.
- A block that declares static members alone names no receiver, as in `extension(DateTime)`.
- `xml-comments.md` says where the XML comment of the receiver goes.
- A member calls another extension member of its class through the receiver, as in `@this.GetEndOfWeek(culture)`. It does not call the static method the compiler generates, as in `GetEndOfWeek(@this, culture)`.
- A file that holds extension blocks holds no other member of the class. "Partial classes" above and "Extension classes" below say how to split an extension class into files.
- Add `partial` only when the class is split across files. ReSharper's `PartialTypeWithSinglePart` flags a partial class with a single part, and every warning is an error here.

Do not infer the convention from existing files. This section is the convention.

### Classic extension methods

A classic extension method is a static method whose first parameter has the `this` modifier. Write one only when a block cannot hold the member, or when a tool fails on the block. A documentation generator that gives two block members the same anchor is an example.

- Classic extension methods go in a file of their own, with no block.
- The file says why in a comment above its class declaration, after the XML comment when the declaration has one. Use this form, so that a search finds every such file:

```csharp
// Classic extension methods: <reason>.
```

## Extension classes

### Classes that extend a single type

An extension class that extends a single type is named after the extended type:

- Strip the initial "I" when the extended type is an interface.
- Use the .NET class name, not the C# keyword: "String", not "string".
- Add an "Extensions" suffix.

A class of the BCL, or of another library, with the same name is no reason for another name. Code calls an extension member through its receiver, and seldom names the class.

The name works in both directions. Where `<name>` is the name of a type, or `I<name>` the name of an interface, a class named `<name>Extensions` holds extension members for these types only:

- the type `<name>`, the interface `I<name>`, or both;
- a well-known type that derives from `<name>` or implements `I<name>`, such as `MemoryStream` for `Stream`.

A class that extends any other type says so in a comment above its declaration, after the XML comment. Use this form, so that a search finds every deviation:

```csharp
// Extension class name: also extends <type>, because <reason>.
```

Do not report the name of a class that has this comment.

**Examples:**

- `MyClass` extensions go in `MyClassExtensions`.
- `MyGenericClass<T>` extensions go in ``MyGenericClassExtensions``, because extension classes cannot be generic.
- `IMyInterface` extensions go in `MyInterfaceExtensions`.
- `MyClass` and `IMyClass` extensions go in `MyClassExtensions`.
- `Stream` and `MemoryStream` extensions go in `StreamExtensions`.

When such a class has private helper methods, do not mix them with the extension block. Make the class partial and put the private methods in a separate file, such as `MyClassExtensions-private.cs`. Do this even when the class is under the size threshold for partial classes.

### Classes that extend more than one type

An extension class may hold more than one extension block when the blocks provide related functionality to several types and share private helpers. Then the class name reflects the functionality. The main class file holds the private helpers, and each extension block goes in a separate file.

**Example:** `EmojiExtensions` provides a `StripEmojis` method for strings, read-only spans, and related types. It is split into these files:

- `EmojiExtensions.cs`: XML comment, class modifiers, private helpers.
- `EmojiExtensions-String.cs`: extension block for `string` (use the .NET class name in the file name, not the keyword).
- ``EmojiExtensions-ReadOnlySpan`1.cs``: extension block for `ReadOnlySpan<char>` (same arity convention as for inner types).
- `EmojiExtensions-StringBuilder.cs`: extension block for `StringBuilder`.
- `EmojiExtensions-Formattable.cs`: extension block for `IFormattable`.

## Disposable types

A type is disposable when it owns a resource. A type that uses a resource of another type does not dispose it, and does not implement `IDisposable` for it.

The rules below follow [How to Implement IDisposable and Finalizers: 3 Easy Rules](https://blog.stephencleary.com/2009/08/how-to-implement-idisposable-and.html), by Stephen Cleary.

- `Dispose()` disposes each object that the type owns. A second call does nothing.
- An unmanaged resource goes in a type of its own, derived from `SafeHandle`. That type owns nothing else.
- Do not write a finalizer, a `Dispose(bool)` method, or a call to `GC.SuppressFinalize`. They serve a type that has a finalizer, and `SafeHandle` already has one.
- When a derived class owns a resource of its own, make `Dispose()` virtual in the base class. The override calls `base.Dispose()`.

A base class of the BCL, or of a library, may already have a virtual `Dispose(bool)` method, as `Stream` does. Override that method, because `Dispose()` calls it.

```csharp
internal sealed class ReleaseIndex : IDisposable
{
    private readonly HttpClient _http = new();

    public void Dispose() => _http.Dispose();
}
```

## Conditionals and loops

- No multi-line conditions. When a condition does not fit in one line, put it in a local variable, or in a helper method. Reserve a helper for reusable logic, or for a condition that needs several local variables to read well. Use a local variable in every other case.
  Example:
  ```csharp
  // This is wrong
  if (foo is not null
      && bar is not null
      && baz is not null)
  {
      // ...
  }

  // This is correct
  var isValid = foo is not null
      && bar is not null
      && baz is not null;
  if (isValid)
  {
      // ...
  }
  ```

- Always use block statements, with the braces on their own lines, even for one instruction.
  Example:
  ```csharp
  // This is wrong
  if (a == 0) return;

  // This is correct
  if (a == 0)
  {
      return;
  }
  ```

- Prefer an early exit over a big `if` block. An early exit is a `return`, a `continue`, or a `throw` under the opposite condition. The code that follows it needs no block.
  Example:
  ```csharp
  // This is wrong
  if (environment is not null)
  {
      foreach (var (key, value) in environment)
      {
          result[key] = value;
      }
  }

  return result;

  // This is correct
  if (environment is null)
  {
      return result;
  }

  foreach (var (key, value) in environment)
  {
      result[key] = value;
  }

  return result;
  ```

  Keep the block when the method ends by returning an expression, as in `return string.Join(';', parts);`. The early exit would repeat the expression. A variable or a constant, as in `return result;`, is no reason to keep the block.

  No tool checks this rule. ReSharper's `InvertIf` is off, because it also reports the blocks to keep.

## Ternaries

- Multi-line ternaries are fine for assignments and computations, not for `if` / `while` conditions.
- Do not use a ternary for side effects. Use `if` instead.

Use these templates:

```csharp
// Normal ternary (fits in one line)
result = foo is not null ? ComputeSomething(foo) : ComputeSomethingElse();
```

```csharp
// Multi-line ternary
result = foo is not null
    ? ComputeSomething(firstParam, secondParam, foo)
    : ComputeSomethingElse();
```

```csharp
// Concatenated ternaries
result = foo is not null ? ComputeSomething(firstParam, secondParam, foo)
    : bar is not null ? ComputeSomething(firstParam, secondParam, bar)
    : someOtherCondition ? ComputeSomething(firstParam, secondParam, 2)
    : ComputeSomethingElse();
```

## Culture and formatting

This project is single-culture. Its diagnostics are English-only and must read identically on a developer machine and on a CI runner.

- Never give an API an `IFormatProvider` or `CultureInfo` parameter. Use `CultureInfo.InvariantCulture` inside the implementation instead.
- In particular, do not mirror the shape of `string.Format` with a nullable provider parameter. Passing `null` there resolves to `CurrentCulture`, so the parameter's only effect is locale-dependent output by accident.
- Do not propose a provider-taking overload "for flexibility". That flexibility goes unused, and the parameter only invites mistakes.

## String literals

Pick the form that shows the content most clearly. No form wins in every case, so ReSharper's `UseRawString`, `UseVerbatimString`, and `RawStringCanBeSimplified` are all suppressed. They disagree with each other by design, and the choice is one an inspection cannot make.

- **Raw** (`"""..."""`) when the content contains quotes. This is why the regexes in `SelfReferenceUpdater` are readable: `[^""]+` becomes `[^"]+`, shorter as well as clearer. Quotes decide, not backslashes. Raw and verbatim both take a `\` literally, so a backslash alone is no reason to prefer one over the other.
- **Raw, multi-line** for content that is several lines by nature: JSON documents, expected output, code templates. The indentation of the closing `"""` sets the margin stripped from every line. The literal then lines up with the code around it, and needs no `\n` and no concatenation. Prefer this form to a single-line literal joined with `\n` whenever the content is multi-line.
- **Regular, with escapes**, when the escape is the point. In a test that asserts line and column, `"{\n  \"name\": 42\n}"` keeps its newlines explicit and independent of the file's line endings. A multi-line raw literal would make them a property of the source file.
- **Verbatim** (`@"..."`) for content heavy in backslashes and free of quotes, such as Windows paths. Raw strings cover every other case it used to serve.
- Prefer **consistency with adjacent literals** over the shortest form for each. Where several literals form a group, matching forms read better than one odd member, even when that member would compile as a plain `"..."`.

### Concatenation

Do not build a string with a chain of `+`. In a chain, the quotes and the operators hide the text that the code produces.

- Use an interpolated string in place of a chain.
- Use a multi-line raw literal for content of several lines, interpolated when it holds values.
- One `+` is fine, and two at most.
- A file name, a path, and an identifier always use interpolation, even where one `+` would do.

## Comments

### Code comments

Write as few code comments as possible. The reader of a comment is a programmer at work on the code, not a student of programming.

- Write a comment only where the code would otherwise look wrong: odd, useless, or illogical.
- A comment names only what is in the code next to it, or a fact about the domain, the BCL, or a library the code uses.
- A comment does not record how the code was written: an attempt that was dropped, a diagnostic that an earlier version produced, an alternative that lost.
- A comment sits above the code it explains. Split a long comment above a method that explains several parts of the body, and put each part above its code.

The reader has the file and nothing else. A comment about code that is not in the file explains nothing.

### XML comments

`xml-comments.md` holds the rules for an XML comment.

## Line length

A line of C# is at most 140 characters, including indentation. The limit covers code, ordinary comments, and XML documentation comments. Prose files, such as Markdown, have no line-length limit.

A URL is never broken, and no line is wrapped to fit one. A line that holds a URL complies when its length without the URL is within the limit.

When the justification for a diagnostic suppression causes a line to exceed the limit, instead of shortening the justification, move it to one or more comment lines immediately above the suppression.

The limit is a review rule, not a formatter setting. `.editorconfig` has no `max_line_length` on purpose, so no tool reformats existing code on its own.

New and modified lines always comply. When you work in a file, by adding to it, reworking it, or fixing something in it, bring the whole file within the limit. Commit those extra wraps separately, so that the change under review stays readable. A mechanical sweep that touches a line or two in many files does not count as working in them. There, comply on the lines you touch and leave the rest.

Declarations have a stricter limit. See "Long parameter lists" below. Whole-file cleanup covers that limit too. A file within the general limit but with over-long declarations still owes a second sweep.

## Long parameter lists

When a parameter list makes a declaration exceed 120 characters including indentation, wrap it. A declaration has a stricter limit than the 140 characters allowed elsewhere, because a reader parses a signature in full to use the member. The rule covers methods, constructors, primary constructors included, records, delegates, indexers, and local functions.

An invocation follows the general 140-character limit, not the 120-character one. Wrap a call when it exceeds 140 characters, or when its argument list is long enough that one argument per line reads better. The mechanics below apply to parameter lists, argument lists, and base or this constructor calls (`: base(...)`, `: this(...)`) alike.

When wrapping:

- Put every parameter or argument on its own line. Do not leave one parameter next to the opening parenthesis with the rest on their own lines.
- Indent wrapped parameters or arguments one level beyond the line that contains the opening parenthesis.
- The closing parenthesis goes on the same line as the last parameter or argument, per StyleCop rule SA1111.
- Generic constraints (`where T : ...`) go on their own lines after the closing parenthesis. With several constraint clauses, each `where` goes on its own line, indented at the same level as the parameters. StyleCop SA1127 forbids two `where` clauses on one line.
- Constructor chaining (`: base(...)` or `: this(...)`) goes on its own line before the opening brace, indented at the same level as the parameters. When the chained call is itself long enough to wrap, apply the same rules to its argument list.

**Examples:**

Declaration, wrong:

```csharp
    public async Task<ProcessResult> RunAsync(string executable, IEnumerable<string> args, string? workingDirectory = null, bool throwOnNonZero = true, Action<string>? onStdout = null, CancellationToken cancellationToken = default)
    {
        // ...
    }
```

Declaration, correct:

```csharp
    public async Task<ProcessResult> RunAsync(
        string executable,
        IEnumerable<string> args,
        string? workingDirectory = null,
        bool throwOnNonZero = true,
        Action<string>? onStdout = null,
        CancellationToken cancellationToken = default)
    {
        // ...
    }
```

Invocation, wrong:

```csharp
        var result = await runner.RunAsync(executable, args, workingDirectory, throwOnNonZero: true, onStdout: line => log.WriteLine(line), cancellationToken).ConfigureAwait(false);
```

Invocation, correct:

```csharp
        var result = await runner.RunAsync(
            executable,
            args,
            workingDirectory,
            throwOnNonZero: true,
            onStdout: line => log.WriteLine(line),
            cancellationToken).ConfigureAwait(false);
```

## ReSharper suppressions

Canonical form: `// ReSharper disable once <DiagnosticId> // <justification>`. The justification comment is mandatory.
When the justification does not fit, it goes on the line above, as "Line length" says.
