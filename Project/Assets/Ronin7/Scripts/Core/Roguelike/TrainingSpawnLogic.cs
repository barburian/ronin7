namespace Ronin7.Core
{
    /// <summary>P11-03 (A17.5/A17.6): which trash entry the Training spawner rolls next. Pure.</summary>
    public static class TrainingSpawnLogic
    {
        public const int Rejected = -1;

        /// <summary>Uniform index in [0,count), never equal to <paramref name="last"/> when count &gt; 1.
        /// <see cref="Rejected"/> while an enemy is alive or there is nothing to spawn.</summary>
        public static int Next(int count, ref RunRng rng, int last, bool enemyAlive)
        {
            if (enemyAlive || count <= 0) return Rejected;
            if (count == 1) return 0;
            if (last < 0 || last >= count) return rng.NextInt(count);
            int i = rng.NextInt(count - 1);
            return i >= last ? i + 1 : i;
        }
    }
}
