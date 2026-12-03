// Game.Core: pure C# rules (no UnityEngine). Runs inside Unity and in tests/CoreTests (dotnet run).
using System;

namespace TypeO.Core
{
    public enum DamageType { Physical, Fire, Cold, Lightning, Poison, Shadow, Holy }
    public enum Team { Player, Enemy, Neutral }
    public enum Rarity { Common, Magic, Rare, Legendary, Unique, Relic }

    /// <summary>Deterministic xorshift RNG: same seed, same fight. Tests and replays depend on this.</summary>
    public sealed class Rng
    {
        uint _s;
        public Rng(uint seed) { _s = seed == 0 ? 0x9E3779B9u : seed; }
        public uint NextUInt() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s; }
        /// <summary>[0,1)</summary>
        public float Next01() => (NextUInt() >> 8) * (1f / 16777216f);
        public float Range(float a, float b) => a + (b - a) * Next01();
        public int Range(int a, int bExclusive) => a + (int)(NextUInt() % (uint)Math.Max(1, bExclusive - a));
        public bool Chance(float p) => Next01() < p;
    }

    public static class MathX
    {
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float MoveTowards(float cur, float target, float maxDelta)
            => Math.Abs(target - cur) <= maxDelta ? target : cur + Math.Sign(target - cur) * maxDelta;
    }
}
