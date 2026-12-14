# XML comments

This file is the same in every repository that copies `.claude`. A fact specific to one repository lives in another rule file.

An XML comment is documentation. Its reader is a programmer who uses a type or a member, and who does not have its code in view.

The reader may work on another program. A type may move to a library, or serve a task it was not written for. So write for a reader who has the type, and nothing else of the program it was written in.

The reader meets the comment in the editor, at the place where the member is used, or on a page of an API reference. The comment is there so that the reader need not open the file of the member.

The same holds for an internal type or member. Its reader can open the code, and still reads the comment at the place of use.

## Which members get a comment

A public or protected member of a public type gets a comment.

An internal member needs none, and a private member gets none.

A candidate for a library is the exception. It is code that may move to a library one day, and its internal types get comments as public types do.

`architecture.md` names the candidates of the repository. When it names none, the repository has none.

When an internal member has a comment, the comment follows every rule of this file.

## What a comment holds

A comment answers the questions of a caller, and holds nothing else. The questions are these:

- what the type is, or what the member does;
- what the caller passes;
- what comes back;
- what can go wrong, and what the caller sees then;
- what the caller must do before the call, or after it.

The code of a member holds many more facts than these answers. A fact that answers none of the questions stays out of the comment, even when no rule below names it.

Find the answers before you write, in the code of the member and in the code it calls. Do not go through the body of the member and describe each step.

The rules below name what a writer most often adds to the answers.

- A comment says what a member does, and not how. How belongs in a code comment, and only when "Code comments" in `csharp-style-guide.md` calls for one.
- A fact about how stays in the comment when a caller needs it to use the member correctly. An example is the algorithm of a hash that code outside the project computes again.
- A comment says what its own type or member is or does. It does not say what another type or member is or does, because the reader finds that in the documentation of the other one.
- A comment does not name another type, unless the caller needs that type to use the member. A type that the caller creates in order to call the member is an example. Every other name sends the reader to another comment, and after a few of them the reader has forgotten the question.
- A comment does not say who calls the member, or which task the member was written for. Other code may call the member later, for another task.
- A comment states a requirement as what the caller must do, and what the caller sees otherwise. It does not say which type checks the requirement, or when. Write "The name must be unique. Otherwise, the application fails at startup." Do not write "The registry rejects a duplicate name during discovery."
- A comment does not explain terminology. The documentation explains it.
- A comment names each thing as `terminology.md` does, with one name per thing.

## Where a fact goes

A fact goes in the element that describes its subject, and in no other element.

- A fact about a parameter goes in its `<param>` element.
- A fact about a return value goes in `<returns>`, or in the comment of the returned type. It does not go in the remarks of the type that declares the member.
- The comment of a type does not repeat a fact from the comment of one of its members. The syntax of a string that a parameter accepts is an example.
- An `<exception>` element lists each case a caller can produce, in the caller's terms.
- One check in the code may cover several cases. `length > text.Length - start` rejects a `start` after the end of the text, and a range that ends after it. The comment lists both.

## A fact that belongs elsewhere

A caller may need a fact that no element of the comment can hold, because the fact is about another type or member.

The comment does not state such a fact. A `<seealso>` element sends the reader to the comment that states it.

The element has the form `<seealso cref="..."/>`, and names the type or the member.

Before you add an element, name the question of the caller that its target answers. An element without such a question is a name that sends the reader away for nothing.

"What a comment holds" decides for an element as it does for a sentence. A type that the caller does not need gets no element, and neither do the callers of the member.

## The order of the elements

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

## Partial classes and extension blocks

Two kinds of declaration have a rule about where a comment goes.

The XML comment of a partial class goes in the main file only. "Partial classes" in `csharp-style-guide.md` says which file is the main one.

An extension block carries the comment of its receiver. "Extension blocks" in `csharp-style-guide.md` holds the other rules for a block.

- The XML comment of the receiver goes on the block, as `<param name="this">`. So does the `<typeparam>` comment of each type parameter of the block. The members refer to them with `<paramref name="this"/>` and `<typeparamref>`.
- When a class has several blocks for one receiver, every block carries these comments. The compiler reports nothing when a block has none.

## The length of a comment

The rules below limit what each element of a comment holds. A caller does not need a full account of what the member does, even when every sentence of the account says what and not how.

- A `<summary>` says what the type is, or what the member does. Every other fact goes in another element.
- The guidelines add a fixed sentence to some summaries. The sentence ends the first paragraph of the summary, and gets no paragraph of its own. "The most frequent shapes" below lists the fixed sentences.
- Most members need no `<remarks>` element. Write one for a fact that changes how a caller uses the member, and that fits no other element. The thread safety of a type is an example.
- A paragraph states one fact, in every element. A reader who skims a comment reads the start of each paragraph, and misses a second fact in the same paragraph.
- A statement that holds under two conditions is two facts, and takes two paragraphs. Write "The method skips a hidden file." and "The method also skips a file whose name starts with a dot.", each in its paragraph. Do not write "The method skips a file when it is hidden, or when its name starts with a dot."
- A sentence that says what follows from a fact states no second fact. It stays in the paragraph of the fact, where the reader needs it. Write "The value is a copy of the list. A later change to the list does not show in the value." in one paragraph.
- A statement about a condition and its opposite is one fact, because the reader needs both cases to know what the thing means. Write "When the value is `true`, exit code 1 means that a file would change. Otherwise, exit code 1 is a failure." in one paragraph.
- An element that states several facts holds one `<para>` element per fact. An element that states one fact needs no `<para>` element.
- A `<remarks>` element is the exception. It holds its text in a `<para>` element also when it states one fact.
- For each sentence of a comment, name what a caller would get wrong without it. Delete a sentence that has no answer.
- When a member seems to need more than these rules allow, say so. The rest belongs in the documentation, or the member does too much.

## The wording of a comment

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

## The lines of a comment

A line of an XML comment is at most 140 characters, including indentation. "Line length" in `csharp-style-guide.md` holds the rest of the rule, such as the case of a URL.
