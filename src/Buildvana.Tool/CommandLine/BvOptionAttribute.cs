// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Declares an option of a <c>bv</c> command, on a public property of the settings type of the command.
/// </summary>
/// <remarks>
/// <para>The command accepts the option on its command line. A command line with an option that the command does not
/// declare fails with a usage error. The help of the command lists the option. The attribute does not assign the
/// property. The settings type must assign it.</para>
/// <para>Declare a value placeholder when the option takes a value. Otherwise, the command reads the value as a
/// positional token, or fails with a usage error.</para>
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class BvOptionAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BvOptionAttribute"/> class with the specified template.
    /// </summary>
    /// <param name="template">
    /// The template of the option, such as <c>"-c|--configuration &lt;NAME&gt;"</c>. It lists the names of the option,
    /// separated by <c>|</c>. A short name starts with <c>-</c>, and a long name starts with <c>--</c>. A value
    /// placeholder in angle brackets follows the names when the option takes a value.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="template"/> holds no name that starts with <c>-</c>.</exception>
    public BvOptionAttribute(string template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        Template = template;

        var namesPart = template;
        var angleStart = template.IndexOf('<', StringComparison.Ordinal);
        if (angleStart >= 0)
        {
            var angleEnd = template.IndexOf('>', angleStart);
            if (angleEnd > angleStart)
            {
                ValueName = template[(angleStart + 1)..angleEnd];
            }

            namesPart = template[..angleStart];
        }

        var shortNames = new List<string>();
        var longNames = new List<string>();
        foreach (var rawName in namesPart.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (rawName.StartsWith("--", StringComparison.Ordinal))
            {
                longNames.Add(rawName);
            }
            else if (rawName.StartsWith('-'))
            {
                shortNames.Add(rawName);
            }
        }

        if (longNames.Count == 0 && shortNames.Count == 0)
        {
            throw new ArgumentException($"Option template '{template}' declares no names.", nameof(template));
        }

        ShortNames = [..shortNames];
        LongNames = [..longNames];
    }

    /// <summary>
    /// Gets the template passed to the constructor.
    /// </summary>
    public string Template { get; }

    /// <summary>
    /// Gets the short names of the option, such as <c>"-c"</c>, or an empty list when the option has none.
    /// </summary>
    public IReadOnlyList<string> ShortNames { get; }

    /// <summary>
    /// Gets the long names of the option, such as <c>"--configuration"</c>, or an empty list when the option has none.
    /// </summary>
    public IReadOnlyList<string> LongNames { get; }

    /// <summary>
    /// Gets the value placeholder without its angle brackets, or <see langword="null"/> when the option takes no value.
    /// </summary>
    public string? ValueName { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the command also reads the option among its forwarded arguments.
    /// </summary>
    /// <remarks>
    /// <para>When the property is <see langword="true"/>, an occurrence of the option after <c>--</c> does not reach
    /// <c>dotnet</c>.</para>
    /// <para>The property has no effect on a command that does not forward arguments.</para>
    /// </remarks>
    public bool ReadFromForwardedArguments { get; set; }
}
