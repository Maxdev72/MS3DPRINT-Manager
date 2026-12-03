using System.Runtime.CompilerServices;

namespace MS3DPRINT.Manager.Core.Tests;

internal static class TestEnvironment
{
    /// <summary>Errors raised on purpose by the tests go to a temporary log, never into the user's real erreurs.log.</summary>
#pragma warning disable CA2255 // a test assembly is the intended use of a module initializer
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void IsolateErrorLog() =>
        Environment.SetEnvironmentVariable("MS3DPRINT_ERROR_LOG", Path.Combine(Path.GetTempPath(), "ms3dprint-tests", "erreurs.log"));
}
