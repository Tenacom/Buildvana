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
4. When no type and no check removes the operator, state the fact with `Debug.Assert(value is not null, "<reason>")`. The message says why the value cannot be null. Store the value in a local first, when it has none.

Do not suppress the analyzer with its justification comment, a `// !` line above the statement. The comment states the fact where no tool checks it. `Debug.Assert` checks it in every Debug build, tests included.

### In tests

A test checks the null with the test framework, so that a null fails the test instead of throwing:

- `await Assert.That(value).IsNotNull()` returns the value, non-null.
- A comparison through `?.` fails on a null: `await Assert.That(slash["type"]?.GetValue<string>()).IsEqualTo("string")`.
- A test that asserts a value reached through `?.` is null first asserts the parent non-null. Otherwise a missing parent passes the test.
- Chain `WithMessage` or `WithMessageContaining` onto `Throws<T>()`, instead of reading `Message` from the exception it returns.
- To read another member of the exception, use `Assert.Throws<T>(Action)` for a synchronous act, which returns the exception non-null. After an awaited `Throws<T>()`, write `Debug.Assert(exception is not null, "Throws returns null only inside Assert.Multiple.")`.

A synchronous helper cannot await an assertion. When the null comes from the code under test, the helper throws `InvalidOperationException`. When the fact does not depend on the code under test, such as `Path.GetDirectoryName` of a file path, the helper uses `Debug.Assert`. Keep `Debug.Assert` for such facts, because a failed `Debug.Assert` ends the test process through `Environment.FailFast`.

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

The XML comment of the class goes in the main file only.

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
- The XML comment of the receiver goes on the block, as `<param name="this">`. So does the `<typeparam>` comment of each type parameter of the block. The members refer to them with `<paramref name="this"/>` and `<typeparamref>`.
- When a class has several blocks for one receiver, every block carries these comments. The compiler reports nothing when a block has none.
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

An XML comment is documentation. Its reader is a programmer who uses a type or a member, and who does not have its code in view.

The reader may work on another program. A type may move to a library, or serve a task it was not written for. So write for a reader who has the type, and nothing else of the program it was written in.

The reader meets the comment in the editor, at the place where the member is used, or on a page of an API reference. The comment is there so that the reader need not open the file of the member.

The same holds for an internal type or member. Its reader can open the code, and still reads the comment at the place of use.

#### Which members get a comment

A public or protected member of a public type gets a comment.

An internal member needs none, and a private member gets none.

A candidate for a library is the exception. It is code that may move to a library one day, and its internal types get comments as public types do.

`architecture.md` names the candidates of the repository. When it names none, the repository has none.

When an internal member has a comment, the comment follows every rule of "XML comments".

#### What a comment holds

A comment answers the questions of a caller, and holds nothing else. The questions are these:

- what the type is, or what the member does;
- what the caller passes;
- what comes back;
- what can go wrong, and what the caller sees then;
- what the caller must do before the call, or after it.

The code of a member holds many more facts than these answers. A fact that answers none of the questions stays out of the comment, even when no rule below names it.

Find the answers before you write, in the code of the member and in the code it calls. Do not go through the body of the member and describe each step.

The rules below name what a writer most often adds to the answers.

- A comment says what a member does, and not how. How belongs in a code comment, and only when "Code comments" calls for one.
- A fact about how stays in the comment when a caller needs it to use the member correctly. An example is the algorithm of a hash that code outside the project computes again.
- A comment says what its own type or member is or does. It does not say what another type or member is or does, because the reader finds that in the documentation of the other one.
- A comment does not name another type, unless the caller needs that type to use the member. A type that the caller creates in order to call the member is an example. Every other name sends the reader to another comment, and after a few of them the reader has forgotten the question.
- A comment does not say who calls the member, or which task the member was written for. Other code may call the member later, for another task.
- A comment states a requirement as what the caller must do, and what the caller sees otherwise. It does not say which type checks the requirement, or when. Write "The name must be unique. Otherwise, the application fails at startup." Do not write "The registry rejects a duplicate name during discovery."
- A comment does not explain terminology. The documentation explains it.
- A comment names each thing as `terminology.md` does, with one name per thing.

#### Where a fact goes

A fact goes in the element that describes its subject, and in no other element.

- A fact about a parameter goes in its `<param>` element.
- A fact about a return value goes in `<returns>`, or in the comment of the returned type. It does not go in the remarks of the type that declares the member.
- The comment of a type does not repeat a fact from the comment of one of its members. The syntax of a string that a parameter accepts is an example.
- An `<exception>` element lists each case a caller can produce, in the caller's terms.
- One check in the code may cover several cases. `length > text.Length - start` rejects a `start` after the end of the text, and a range that ends after it. The comment lists both.

#### A fact that belongs elsewhere

A caller may need a fact that no element of the comment can hold, because the fact is about another type or member.

The comment does not state such a fact. A `<seealso>` element sends the reader to the comment that states it.

The element has the form `<seealso cref="..."/>`, and names the type or the member.

Before you add an element, name the question of the caller that its target answers. An element without such a question is a name that sends the reader away for nothing.

"What a comment holds" decides for an element as it does for a sentence. A type that the caller does not need gets no element, and neither do the callers of the member.

#### The order of the elements

The elements of a comment come in one order, for a type and for a member alike:

1. `<summary>`
2. `<typeparam>`
3. `<param>`
4. `<returns>`, or `<value>` for a property
5. `<exception>`
6. `<remarks>`
7. `<example>`
8. `<seealso>`

The generator of the API reference shows the elements in this order, whatever their order in the comment. A comment in the same order reads the same in the code and on its page.

A comment written before this rule keeps the order of its elements. Do not edit a comment for its order alone. When you edit such a comment for another reason, put its elements in this order in the same edit.

#### The length of a comment

The rules below limit what each element of a comment holds. A caller does not need a full account of what the member does, even when every sentence of the account says what and not how.

- A `<summary>` says what the type is, or what the member does. Every other fact goes in another element. The guidelines add a fixed sentence to some summaries, in the same paragraph. "The most frequent shapes" below lists them.
- Most members need no `<remarks>` element. Write one for a fact that changes how a caller uses the member, and that fits no other element. The thread safety of a type is an example.
- A paragraph states one fact, in every element. A reader who skims a comment reads the start of each paragraph, and misses a second fact in the same paragraph.
- A statement that holds under two conditions is two facts, and takes two paragraphs. Write "The method skips a hidden file." and "The method also skips a file whose name starts with a dot.", each in its paragraph. Do not write "The method skips a file when it is hidden, or when its name starts with a dot."
- An element that states several facts holds one `<para>` element per fact. An element that states one fact needs no `<para>` element.
- A `<remarks>` element is the exception. It holds its text in a `<para>` element also when it states one fact.
- For each sentence of a comment, name what a caller would get wrong without it. Delete a sentence that has no answer.
- When a member seems to need more than these rules allow, say so. The rest belongs in the documentation, or the member does too much.

#### The wording of a comment

The wording follows the [API writing guidelines](https://github.com/dotnet/dotnet-api-docs/wiki) of the .NET API reference, which give the BCL documentation its uniform sentences. The wiki has a page for each kind of summary, parameter, and return value. Read the page of an element before writing an element of a kind the code next to it does not have. The code next to a member shows the shape of an element alone. It is no model of length or of pace, because it may predate these rules. Where a sentence of the guidelines breaks a rule of `output-styles/simple-tech.md`, the guidelines win.

The most frequent shapes:

- A summary starts with a verb in the present tense and the third person, as in "Determines whether ...". It does not restate the name of the member.
- The summary of a constructor is "Initializes a new instance of the `<see cref="..."/>` class."
- The summary of a sealed class ends with "This class cannot be inherited." A sealed record is a sealed class. A static class does not get the sentence.
- The summary of a property starts with "Gets or sets", or with "Gets" when the property has no setter. For a Boolean property, "a value indicating whether ..." follows. StyleCop SA1623 requires these words, and every warning is an error here. The guidelines have "a value that indicates whether", which SA1623 rejects.
- The summary of a method that returns a task starts with "Asynchronously", then the verb.
- A parameter and a return value are noun phrases that start with an article and leave out the type.
- A Boolean parameter is "`true` to ...; otherwise, `false`." A Boolean return value is "`true` if ...; otherwise, `false`."
- Each case of an `<exception>` element is a sentence in a `<para>` of its own, with `<para>- or -</para>` between two cases.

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
