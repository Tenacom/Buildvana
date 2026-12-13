// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Buildvana.Tool.CommandLine;

/// <summary>
/// Declares a positional argument of a <c>bv</c> command, on a public property of the settings type of the command.
/// </summary>
/// <remarks>
/// <para>The command accepts a positional token only for an argument that it declares. A command line with an extra
/// positional token, or without a required argument, fails with a usage error. The help of the command shows the
/// template of each argument. The attribute does not assign the property. The settings type must assign it.</para>
/// <para>The arguments take the positional tokens in the order of their declaration. Declare each required
/// argument before every optional one, and a variadic argument last. Otherwise, <c>bv</c> fails before it runs
/// any command.</para>
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class BvArgumentAttribute : Attribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BvArgumentAttribute"/> class with the specified template.
    /// </summary>
    /// <param name="template">
    /// The template of the argument, such as <c>"&lt;NAME&gt;"</c> or <c>"[NAME]"</c>. Angle brackets make the
    /// argument required, and square brackets make it optional. A <c>...</c> after the name, as in
    /// <c>"[NAME...]"</c>, makes the argument variadic.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="template"/> does not enclose a name in angle brackets or in square
    /// brackets.</exception>
    public BvArgumentAttribute(string template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        Template = template;

        var trimmed = template.Trim();
        var required = trimmed.StartsWith('<') && trimmed.EndsWith('>');
        var optional = trimmed.StartsWith('[') && trimmed.EndsWith(']');
        var inner = required || optional ? trimmed[1..^1].Trim() : string.Empty;
        var variadic = inner.EndsWith("...", StringComparison.Ordinal);
        var name = (variadic ? inner[..^3] : inner).TrimEnd();
        if (name.Length == 0)
        {
            throw new ArgumentException(
                $"Argument template '{template}' must be of the form '<NAME>' (required argument) or '[NAME]' (optional argument), "
                + "with an optional '...' after the name for a variadic argument.",
                nameof(template));
        }

        Name = name;
        Required = required;
        Variadic = variadic;
    }

    /// <summary>
    /// Gets the template passed to the constructor.
    /// </summary>
    public string Template { get; }

    /// <summary>
    /// Gets the name of the argument, without brackets and without <c>...</c>.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets a value indicating whether a command line must give the argument.
    /// </summary>
    public bool Required { get; }

    /// <summary>
    /// Gets a value indicating whether the argument takes every positional token left by the arguments before it.
    /// </summary>
    public bool Variadic { get; }
}
