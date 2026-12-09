namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// The marker the compiler asks for on an init-only property. The .NET profile Unity compiles against does not
    /// have it, so it is declared here.
    /// </summary>
    internal static class IsExternalInit { }
}
