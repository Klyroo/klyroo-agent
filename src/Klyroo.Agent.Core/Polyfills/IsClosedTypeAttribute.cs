#if !NET11_0_OR_GREATER
namespace System.Runtime.CompilerServices;

/// <summary>
/// Polyfill enabling C# 15 <c>closed</c> type hierarchies to compile cleanly for <c>net10.0</c>
/// while using the built-in runtime attribute on <c>net11.0</c> and later.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
internal sealed class IsClosedTypeAttribute : Attribute;
#endif
