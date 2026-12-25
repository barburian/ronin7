using System;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>N8: what the encyclopedia shows, baked by EncyclopediaBuilder from the spawn table, so the main menu needs no enemy prefab.
    /// EncyclopediaTests fails when it is out of date.</summary>
    public sealed class EncyclopediaData : ScriptableObject
    {
        public const string ResourcePath = "EncyclopediaData";

        [Serializable]
        public struct Entry
        {
            public string id;
            public Sprite picture;
            [Tooltip("0 to 1, for the bars. Enemies and bosses only.")]
            public float health, speed, damage;
            public string weakness;
        }

        public Entry[] enemies, bosses, sectors, weapons, enemyWeapons;
    }
}
