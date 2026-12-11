namespace EarMerge.Core;

/// <summary>Windows mínimo (regra do CLAUDE.md): Windows 10 build 20348 ou superior, ou Windows 11.</summary>
public static class WindowsVersionCheck
{
    public const int MinWindows10Build = 20348;
    public const int Windows11FirstBuild = 22000;

    public static bool IsSupported(Version version) =>
        version.Major > 10 || (version.Major == 10 && version.Build >= MinWindows10Build);

    /// <summary>O Mica só existe a partir do Windows 11.</summary>
    public static bool IsWindows11(Version version) =>
        version.Major > 10 || (version.Major == 10 && version.Build >= Windows11FirstBuild);
}
