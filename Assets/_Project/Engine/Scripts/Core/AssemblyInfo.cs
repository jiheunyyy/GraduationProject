using System.Runtime.CompilerServices;

// The verifications and the tests reach non-public members directly, so the compiler checks what they touch.
[assembly: InternalsVisibleTo("ArHunt.Engine.Editor")]
[assembly: InternalsVisibleTo("ArHunt.Tests")]
