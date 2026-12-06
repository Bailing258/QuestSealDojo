using UnityEngine;

namespace QuestSealDojo
{
    public sealed class GiantBossDefinition : ScriptableObject
    {
        public string title;
        public GameObject model;
        public AnimationClip idle, approach, strike, heavy, hurt, death;
        public float scale, groundOffset, height, radius, attackReach, speed;
        public bool serpent;
    }
}
