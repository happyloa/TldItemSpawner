using System;

// Unity's generated CoreModule exposes a constructorless type with this name.
// Provide the standard metadata shape so the compiler can emit nullable annotations.
namespace System.Runtime.CompilerServices;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Event | AttributeTargets.Field |
    AttributeTargets.GenericParameter | AttributeTargets.Parameter | AttributeTargets.Property |
    AttributeTargets.ReturnValue | AttributeTargets.Struct)]
internal sealed class NullableAttribute : Attribute
{
    public readonly byte[] NullableFlags;

    public NullableAttribute(byte flag) => NullableFlags = new[] { flag };
    public NullableAttribute(byte[] flags) => NullableFlags = flags;
}
