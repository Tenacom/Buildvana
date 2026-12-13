// Copyright (C) Tenacom and contributors. Licensed under the MIT license.
// See the LICENSE file in the project root for full license information.

using JetBrains.Annotations;

namespace Buildvana.Runtime;

// 'Event' is reserved in Visual Basic, but hooks are C# file-based apps by construction,
// so no other-language implementation of this interface can exist.
#pragma warning disable CA1716 // Identifiers should not match keywords

/// <summary>
/// Defines the context and the event that name a hook.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public interface IHookEvent
{
    /// <summary>
    /// Gets the context of the hook, such as <c>release</c>.
    /// </summary>
    static abstract string Context { get; }

    /// <summary>
    /// Gets the event of the hook, such as <c>post-pack</c>.
    /// </summary>
    static abstract string Event { get; }
}
