using UnityEngine;

namespace PirateGame
{
    [CreateAssetMenu(menuName="Pirate Game/Island vegetation")]
    public sealed class IslandFlora : ScriptableObject
    {
        [Header("Chart-wide generation")]
        public int seed=1729;
        [Range(0,2)] public float canopy=1, bushes=1, groundCover=1, debris=1;
        [Header("Habitat limits")]
        [Range(.5f,5)] public float highWater=1.65f;
        [Range(10,40)] public float maximumSlope=24;
        [Header("Exclusion zones")]
        [Tooltip("Chart metres east, north, radius. Keeps landing sites and settlements clear.")]
        public Vector3[] clearings=new Vector3[0];
        #if UNITY_EDITOR
        [System.NonSerialized] public System.Action replant;
        [System.NonSerialized] public Vector2 surveyPoint;
        [System.NonSerialized] public int treeCount;
        #endif
        [HideInInspector] public GameObject[] models;
        [HideInInspector] public Material cards;
        [HideInInspector] public float[] spans;
    }
}
