using Emulator.Core.Modules;

namespace Emulator.Tests;

public class SplitMix64Tests
{
    [Fact]
    public void Next01_IsInRange()
    {
        for (ulong n = 0; n < 1000; n++)
        {
            double v = SplitMix64.Next01(42, n);
            Assert.InRange(v, 0.0, 1.0);
        }
    }

    [Fact]
    public void MatchesReferenceValues()
    {
        ulong[] expected = { 6457827717110365317UL, 3203168211198807973UL,
            9817491932198370423UL, 4593380528125082431UL, 16408922859458223821UL };
        for (ulong n = 0; n < 5; n++)
        {
            double want = (expected[n] >> 11) * (1.0 / (1UL << 53));
            Assert.Equal(want, SplitMix64.Next01(1234567, n));
        }
    }
}
