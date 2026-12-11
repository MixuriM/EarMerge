using EarMerge.Core;

namespace EarMerge.Tests;

public sealed class WindowsVersionCheckTests
{
    [Theory]
    [InlineData(10, 0, 20348, true)]
    [InlineData(10, 0, 20347, false)]
    [InlineData(10, 0, 19045, false)]
    [InlineData(10, 0, 22000, true)]
    [InlineData(10, 0, 26300, true)]
    [InlineData(11, 0, 1, true)]
    [InlineData(6, 3, 9600, false)]
    public void Limite_e_o_build_20348_do_windows_10(int major, int minor, int build, bool esperado)
    {
        Assert.Equal(esperado, WindowsVersionCheck.IsSupported(new Version(major, minor, build)));
    }

    [Theory]
    [InlineData(22000, true)]
    [InlineData(21999, false)]
    public void Windows_11_comeca_no_build_22000(int build, bool esperado)
    {
        Assert.Equal(esperado, WindowsVersionCheck.IsWindows11(new Version(10, 0, build)));
    }
}
