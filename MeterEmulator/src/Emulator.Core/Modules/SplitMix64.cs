namespace Emulator.Core.Modules;

/// https://rosettacode.org/wiki/Pseudo-random_numbers/Splitmix64
public static class SplitMix64
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;

    private const ulong MixMultiplier1 = 0xBF58476D1CE4E5B9UL;
    private const ulong MixMultiplier2 = 0x94D049BB133111EBUL;

    public static double Next01(ulong seed, ulong n)
    {
        unchecked
        {
            ulong z = seed + (n + 1) * GoldenGamma;
            z = (z ^ (z >> 30)) * MixMultiplier1;
            z = (z ^ (z >> 27)) * MixMultiplier2;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }
    }
}
