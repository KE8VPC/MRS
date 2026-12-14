using System.Reflection;
namespace MRS;
// The version shown in the header comes from the csproj <Version> (informational version without the "+commit" suffix).
internal static class AppVersion
{
    internal static string Short { get; } = Trim(typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "");
    internal static string Trim(string version) { int plus = version.IndexOf('+'); return plus >= 0 ? version[..plus] : version; }
}
